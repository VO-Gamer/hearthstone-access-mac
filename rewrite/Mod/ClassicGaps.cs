using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using UnityEngine;

namespace HearthstoneAccess
{
    // Build 54's calls inside game methods that the earlier slices missed (found on 20 November 2026 by comparing every
    // call build 54 added to a game method with the hooks: rewrite/tools/callsites.py). The gap-* hooks. Each is
    // optional: one a game update breaks only loses that action.
    internal static class ClassicGaps
    {
        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"classic gap {what} failed: {e}");
            }
        }

        private static void After(string id, Action<object, object[], object> handler) => Hooks.Postfix(id, (i, a, r) => Guard(id, () => handler(i, a, r)));

        private static void Before(string id, Action<object, object[]> handler) => Hooks.Prefix(id, (i, a) =>
        {
            Guard(id, () => handler(i, a));
            return false;
        });

        // Skips the game method (build 54 returned early with accessibility on)
        // Only with accessibility on, as build 54's checks were (F8 turns it off for a sighted helper: the game's
        // visual tips come back)
        private static void Skip(string id, Action<object, object[]> first = null) => Hooks.Prefix(id, (i, a) =>
        {
            if (!AccessibilityMgr.IsAccessibilityEnabled())
            {
                return false;
            }
            if (first != null)
            {
                Guard(id, () => first(i, a));
            }
            return true;
        });

        // Build 54's calls at the end of a coroutine: the prefix calls the game's own (non-virtual) method again, which
        // its prefix lets through, and returns it wrapped so atEnd runs when it has finished
        private static bool s_callingGame;

        private static void AtCoroutineEnd(string id, Type type, string method, Action<object, object[]> atEnd) =>
            WrapCoroutine(id, type, method, null, null, (i, a) => { atEnd(i, a); return null; }, null);

        // Build 54's calls at the start of a coroutine's body: they run when the game starts the coroutine, not when it
        // makes it (MulliganManager makes WaitForOpponentToFinishMulligan twice and starts only one). Without the
        // wrapper (an older bootstrap) it runs when the coroutine is made.
        internal static void AtCoroutineStart(string id, Type type, string method, Action<object, object[]> atStart) =>
            WrapCoroutine(id, type, method, null, atStart, null, atStart);

        // The general form: atStart when the game's coroutine starts, then (after it ends) the coroutine `then` returns,
        // run inside the same coroutine so whatever waits for the game's one waits for it too (build 54's code at the
        // end of a coroutine, with its own waits). `applies` decides per call (an instance of the right class, say);
        // when it says no, the game's method runs untouched. The game's method is called again by reflection to get its
        // coroutine, so `type.method` must not be overridden for the instances `applies` accepts.
        internal static void WrapCoroutine(string id, Type type, string method, Func<object, object[], bool> applies,
            Action<object, object[]> atStart, Func<object, object[], IEnumerator> then, Action<object, object[]> fallback)
        {
            Hooks.Prefix(id, (i, a) =>
            {
                if (s_callingGame)
                {
                    return false;
                }
                try
                {
                    if (applies != null && !applies(i, a))
                    {
                        return false;
                    }
                    var info = Hooks.CanSupplyResults ? type.GetMethod(method, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly) : null;
                    if (info == null)
                    {
                        if (fallback != null)
                        {
                            Guard(id, () => fallback(i, a));
                        }
                        return false;
                    }
                    IEnumerator inner;
                    s_callingGame = true;
                    try
                    {
                        inner = info.Invoke(i, a) as IEnumerator;
                    }
                    finally
                    {
                        s_callingGame = false;
                    }
                    if (inner == null)
                    {
                        return false;
                    }
                    Action start = atStart == null ? (Action)null : () => Guard(id, () => atStart(i, a));
                    Func<IEnumerator> next = then == null ? (Func<IEnumerator>)null : () =>
                    {
                        IEnumerator sequence = null;
                        Guard(id, () => sequence = then(i, a));
                        return sequence;
                    };
                    return Hooks.SkipWith(Wrapped(id, inner, start, next));
                }
                catch (Exception e)
                {
                    ModLog.Error($"classic gap {id} failed: {e}");
                    return false;
                }
            });
        }

        private static IEnumerator Wrapped(string id, IEnumerator inner, Action atStart, Func<IEnumerator> then)
        {
            try
            {
                atStart?.Invoke();
                while (inner.MoveNext())
                {
                    yield return inner.Current;
                }
            }
            finally
            {
                (inner as IDisposable)?.Dispose();
            }

            var sequence = then?.Invoke();
            try
            {
                while (sequence != null)
                {
                    bool more;
                    try
                    {
                        more = sequence.MoveNext();
                    }
                    catch (Exception e)
                    {
                        ModLog.Error($"classic gap {id} sequence failed: {e}");
                        break;
                    }
                    if (!more)
                    {
                        break;
                    }
                    yield return sequence.Current;
                }
            }
            finally
            {
                (sequence as IDisposable)?.Dispose();
            }
        }

        private static AccessibleCollectionManager CM => AccessibleCollectionManager.Get();

        // OnOptionRejected: the game says "Too late! Your turn is over." for every move the server refuses
        internal static bool RejectedWhileTurnGoing;

        internal static void Register()
        {
            // Character quotes with a voice line (PlayQuoteWithoutSound is notify-quote-silent)
            After("gap-quote-sound", (i, a, r) =>
            {
                if (a[3] is string sound && !string.IsNullOrEmpty(sound) && AssetLoader.Get().IsAssetAvailable(sound))
                {
                    AccessibleNotificationMgr.OnCreateNotificationWithSound(i.Field<Notification>("m_quote"));
                }
            });
            After("gap-quote-big", (i, a, r) => AccessibleNotificationMgr.OnCreateNotificationWithSound(i.Field<Notification>("m_quote")));

            // A deck's format changed in its options (SwitchFormat is a coroutine; build 54's call was at its end)
            AtCoroutineEnd("gap-deck-format", typeof(DeckOptionsMenu), "SwitchFormat", (i, a) => CM.OnDeckFormatChanged(i.Field<CollectionDeck>("m_deck")));

            // A move the server refused while the turn clock still runs: build 54 replaced the game's "Too late!"
            Before("gap-option-rejected", (i, a) => RejectedWhileTurnGoing = AccessibleRejectionNote.TurnStillGoing());

            // The anomaly banner at the start of a game (a coroutine): the anomalies are read when it has finished
            AtCoroutineEnd("gap-anomaly-intro", typeof(Banner), "ShowHearthstoneAnomalyIntro", (i, a) =>
            {
                if (ClassicHooks.Active)
                {
                    AccessibleGameplay.Get().ReadAnomalies(true);
                }
            });

            // Streamer mode switched with its key
            bool streamerBefore = false;
            Before("gap-streamer", (i, a) => streamerBefore = Options.Get().GetBool(Option.STREAMER_MODE));
            After("gap-streamer", (i, a, r) =>
            {
                bool now = Options.Get().GetBool(Option.STREAMER_MODE);
                if (now != streamerBefore)
                {
                    AccessibilityMgr.OutputNotification(LocalizationUtils.Get(now ? LocalizationKey.GLOBAL_STREAMER_MODE_ON : LocalizationKey.GLOBAL_STREAMER_MODE_OFF));
                }
            });

            // A page of card backs in the collection (build 54's call came when their actors had loaded, just before
            // the page gets them)
            After("gap-cardbacks-page", (i, a, r) =>
            {
                if (a[2] is CollectionUtils.ViewMode mode && mode == CollectionUtils.ViewMode.CARD_BACKS && a[0] is List<CollectionCardActors> actors)
                {
                    var pages = CollectionManager.Get()?.GetCollectibleDisplay()?.Field<CollectiblePageManager>("m_pageManager");
                    if (pages != null)
                    {
                        CM.OnCardBacksPageChanged(pages.CurrentPageNum, actors);
                    }
                }
            });

            // The popup while a deck is saved, renamed or made from a code
            Before("gap-spinner-show", (i, a) =>
            {
                if (!i.Field<bool>("m_shown"))
                {
                    AccessibilityMgr.ShowUI(AccessibleSpinnerPopup.Get().Attach(i as CollectionManagerSpinnerPopup));
                }
            });
            Before("gap-spinner-hide", (i, a) =>
            {
                if (i.Field<bool>("m_shown"))
                {
                    AccessibilityMgr.HideUI(AccessibleSpinnerPopup.Get().Attach(i as CollectionManagerSpinnerPopup));
                }
            });
            After("gap-spinner-waiting", (i, a, r) => AccessibleSpinnerPopup.Get().Attach(i as CollectionManagerSpinnerPopup).OnWaiting());
            After("gap-spinner-success", (i, a, r) => AccessibleSpinnerPopup.Get().Attach(i as CollectionManagerSpinnerPopup).OnSuccess());
            After("gap-spinner-failure", (i, a, r) => AccessibleSpinnerPopup.Get().Attach(i as CollectionManagerSpinnerPopup).OnFailure());
            After("gap-spinner-timeout", (i, a, r) => AccessibleSpinnerPopup.Get().Attach(i as CollectionManagerSpinnerPopup).OnFailure());

            // The sideboard tutorial popup (E.T.C., Zilliax...)
            After("gap-sideboard-tutorial", (i, a, r) =>
            {
                if (i.Field<Notification>("m_sideboardCardPopup") != null && !AccessibleModOptions.SkipTips)
                {
                    AccessibilityMgr.Output(null, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_ETC_TUTORIAL));
                }
            });

            // The game's status line ("Deck copied", "BattleTag copied", errors): build 54 read every message it showed
            Before("gap-status-text", (i, a) =>
            {
                var message = a[0] as string;
                var text = i.Field<UberText>("m_Text");
                if (!string.IsNullOrEmpty(message) && i.Field<bool>("m_allowMessages") && text != null
                    && (!message.Equals(text.Text) || !text.gameObject.activeSelf))
                {
                    AccessibilityMgr.Output(null, message);
                }
            });

            // A mission's turn counter changed (ClassicGame.OnTurnCounterText; build 54's MissionEntity.UpdateTurnCounterText)
            After("gap-turn-counter", (i, a, r) => ClassicGame.OnTurnCounterText(a[0] as string, a[1] as string));

            // The loading text on the splash screen
            After("gap-splash-text", (i, a, r) =>
            {
                if (a[0] is string text && !string.IsNullOrEmpty(text))
                {
                    AccessibilityMgr.OutputNotification(text);
                }
            });

            // Catch-up packs
            Before("gap-catchup-finish", (i, a) => AccessibilityMgr.HideUI(AccessiblePackOpeningDirector.Get().Attach(i as PackOpeningDirector)));
            After("gap-catchup-cards", (i, a, r) => AccessiblePackOpeningDirector.Get().Attach(i as PackOpeningDirector).ReadCards());
            // The summary after opening many packs, closed
            After("gap-mass-summary-event", (i, a, r) =>
            {
                var summary = i.Field<MassPackOpeningSummary>("m_massPackOpeningSummary");
                if (summary != null && a[0] as string == "HIDE_MPO_SUMMARY")
                {
                    AccessibilityMgr.HideUI(AccessibleMassPackOpeningSummary.For(summary));
                }
            });

            // A reward shown on its own
            After("gap-reward-show", (i, a, r) =>
            {
                // Rewrite addition: the Heroic Brawl rewards are read together once Done can be pressed
                if (!AccessibleHeroicBrawlRewardDisplay.Owns(i as Reward))
                {
                    AccessibleRewardPopup.For(i as Reward)?.ReadReward();
                }
            });
            foreach (var id in new[] { "gap-reward-hide", "gap-reward-fx-hide", "gap-reward-destroy" })
            {
                Before(id, (i, a) =>
                {
                    var popup = AccessibleRewardPopup.Existing(i as Reward);
                    if (popup != null)
                    {
                        AccessibilityMgr.HideUI(popup);
                    }
                });
            }

            // Darkmoon Faire Treasures (the roll keeps build 54's rules: free or Runestones only, never real money)
            After("gap-luckydraw-open", (i, a, r) => AccessibleLuckyDraw.Get().OnOpened(i as LuckyDrawWidget));
            After("gap-luckydraw-updated", (i, a, r) =>
            {
                if (a[0] is bool ok && ok)
                {
                    AccessibleLuckyDraw.Get().OnUpdated(i as LuckyDrawWidget);
                }
            });
            After("gap-luckydraw-rolled", (i, a, r) => AccessibleLuckyDraw.Get().OnRollDone(i as LuckyDrawWidget, a[0] is bool ok && ok));
            After("gap-luckydraw-purchase", (i, a, r) =>
            {
                if (a[0] is bool ok && !ok)
                {
                    AccessibleLuckyDraw.Get().OnRollCancelled(i as LuckyDrawWidget);
                }
            });
            Before("gap-luckydraw-close", (i, a) => AccessibleLuckyDraw.Get().OnClosed(i as LuckyDrawWidget));

            // A Battlegrounds finisher's details in the collection
            After("gap-finisher-show", (i, a, r) => AccessibleBaconFinisherDetails.Get().Attach(i as BaconFinisherCollectionDetails).ReadMenu());
            Before("gap-finisher-hide", (i, a) => AccessibilityMgr.HideUI(AccessibleBaconFinisherDetails.Get().Attach(i as BaconFinisherCollectionDetails)));

            // Recommended decks or a custom deck, when you make a new deck
            AtCoroutineEnd("gap-template-show", typeof(DeckTemplatePicker), "Show", (i, a) =>
            {
                if (a[0] is bool show && show)
                {
                    AccessibleDeckTemplatePicker.Get().Attach(i as DeckTemplatePicker).ReadDeckTemplatePicker();
                }
            });
            After("gap-template-chosen", (i, a, r) => AccessibleDeckTemplatePicker.Get().Attach(i as DeckTemplatePicker).OnAccessibleDeckTemplateChosen(false));
            After("gap-template-custom", (i, a, r) => AccessibleDeckTemplatePicker.Get().Attach(i as DeckTemplatePicker).OnAccessibleDeckTemplateChosen(true));

            // Typing in the collection search box: the keys go to the box until it closes
            After("gap-search-input", (i, a, r) => AccessibilityMgr.AllowTextInput());

            // Choosing the class for a new Tavern Brawl deck returns to the brawl screen (a coroutine; build 54's call
            // was where it finished)
            AtCoroutineEnd("gap-brawl-deck-hero", typeof(DeckPickerTrayDisplay), "SelectHeroForCollectionManagerImpl", (i, a) =>
            {
                var brawl = TavernBrawlDisplay.Get();
                if (brawl != null && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.TAVERN_BRAWL)
                {
                    AccessibilityMgr.SetScreen(AccessibleTavernBrawlDisplay.Get().Attach(brawl));
                }
            });

            // The old quest progress toast
            After("gap-quest-progress", (i, a, r) =>
            {
                var title = i.Field<UberText>("m_questTitle")?.Text;
                AccessibilityMgr.OutputNotification(LocalizationUtils.Get(LocalizationKey.TOAST_QUEST_PROGRESS_TOAST_TITLE));
                AccessibilityMgr.OutputNotification(title);
                if (a[3] is int max && max > 1 && a[2] is int progress)
                {
                    AccessibilityMgr.OutputNotification(LocalizationUtils.Format(LocalizationKey.TOAST_QUEST_PROGRESS_TOAST_PROGRESS, progress, max));
                }
            });

            // Visual-only tips and tutorials build 54 left out with accessibility on
            Skip("gap-skip-template-tips");
            Skip("gap-skip-setfilter-tutorial");
            Skip("gap-skip-craft-notification");
            // CollectionDeckTray.RemoveCardTile: build 54 took out the Deck Helper (not accessible), so pressing Enter on a
            // card the deck can't use (missing, not allowed) removes it like any other. Without this the game opened
            // the Deck Helper over the deck list and every click after it went nowhere.
            Hooks.Prefix("gap-deck-helper", (i, a) =>
            {
                if (!AccessibilityMgr.IsAccessibilityEnabled() || !(i is CollectionDeckTray tray) || !(a[0] is DeckTrayDeckTileVisual tile))
                {
                    return false;
                }
                var display = CollectionManager.Get()?.GetCollectibleDisplay();
                if (display == null || display.GetViewMode() == CollectionUtils.ViewMode.DECK_TEMPLATE || CollectionInputMgr.Get() == null || CollectionInputMgr.Get().HasHeldCard()
                    || UniversalInputManager.Get().IsTouchMode() || TavernBrawlDisplay.IsTavernBrawlViewing())
                {
                    return false;
                }
                var deck = tray.GetCurrentDeckContext();
                var slot = tile.GetSlot();
                if (deck == null || slot == null || deck.Locked || deck is SideboardDeck
                    || deck.IsValidSlot(slot, ignoreOwnership: false, ignoreGameplayEvent: false, enforceRemainingDeckRuleset: true))
                {
                    return false; // the game's own removal
                }
                Guard("gap-deck-helper", () =>
                {
                    slot.GetUnpreferredPremiumVariant(out var removePremium, out var removeVariant);
                    tray.RemoveCard(tile.GetCardID(), removePremium, removeVariant, deck.IsValidSlot(slot));
                    SoundManager.Get().LoadAndPlay("collection_manager_card_remove_from_deck_instant.prefab:bcee588ddfc73844ea3a24beb63bc53f", tray.gameObject);
                });
                return true;
            });
            Skip("gap-skip-reroll-ftue");
            // MulliganManager.DealStartingCards, an account's first mulligan: build 54 explained the mulligan (five
            // lines, queued before the starting hand is read) instead of the innkeeper's spoken tip. With no tip to wait
            // for, the game turns the confirm button on straight away, as it did in build 54.
            Hooks.Prefix("gap-first-mulligan", (i, a) =>
            {
                if (!AccessibilityMgr.IsAccessibilityEnabled() || a.Length < 4 || !(a[3] is string sound)
                    || !sound.StartsWith("VO_INNKEEPER_MULLIGAN_13", StringComparison.Ordinal))
                {
                    return false;
                }
                Guard("gap-first-mulligan", () =>
                {
                    AccessibilityMgr.NarrateAndWait(AccessibleSpeech.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME);
                    AccessibilityMgr.NarrateAndWait(AccessibleSpeech.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_B);
                    AccessibilityMgr.NarrateAndWait(AccessibleSpeech.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_C);
                    AccessibilityMgr.NarrateAndWait(AccessibleSpeech.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_D);
                    AccessibilityMgr.NarrateAndWait(AccessibleSpeech.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_E);
                });
                return Hooks.SkipWith(null);
            });
            Skip("gap-skip-track-infographic", (i, a) =>
            {
                GameSaveDataManager.Get().SaveSubkey(new GameSaveDataManager.SubkeySaveRequest(GameSaveKeyId.FTUE, GameSaveKeySubkeyId.FTUE_HAS_SEEN_REWARD_TRACK_INFOGRAPHIC, 1L));
                (a[0] as Action)?.Invoke();
            });
            // The "new Tavern Brawl" banner: build 54 said there was none
            // Box.OnStoreButtonReleased: build 54 said the shop is closed when the button can't open it
            After("gap-shop-unavailable", (i, a, r) =>
            {
                if (i is Box box && !box.IsShopButtonReadyToOpen(out _, out _))
                {
                    AccessibilityMgr.Output(AccessibleHub.Get(), GameStrings.Get("GLUE_SHOP_CLOSED_ALERT_HEADER"));
                }
            });
            Hooks.Prefix("gap-skip-brawl-banner", (i, a) => AccessibilityMgr.IsAccessibilityEnabled() && Hooks.CanSupplyResults && Hooks.SkipWith(false));
            // Game features build 54 turned off as not accessible (its edits to the game's code, not calls):
            // the tutorials' preview videos ("not accessible and they break tutorials"), the golden upgrade widget in
            // crafting (it also stops CancelCraftMode from closing the crafting screen), and the Lucky Draw popup
            Hooks.Prefix("gap-no-tutorial-videos", (i, a) => AccessibilityMgr.IsAccessibilityEnabled() && Hooks.CanSupplyResults && Hooks.SkipWith(false));
            Hooks.Prefix("gap-no-golden-upgrade", (i, a) => AccessibilityMgr.IsAccessibilityEnabled() && Hooks.CanSupplyResults && Hooks.SkipWith(false));
            Hooks.Prefix("gap-no-lucky-draw-popup", (i, a) => AccessibilityMgr.IsAccessibilityEnabled() && Hooks.CanSupplyResults && Hooks.SkipWith(false));
            // CollectionManager.ShouldShowWildToStandardTutorial: build 54 always said no ("Prevent problems when using
            // OCR"), so the tutorial for switching a deck or the collection from Wild to Standard never showed; nothing
            // reads it (7 December 2026, from audit/build54-game-logic-edits.md)
            Hooks.Prefix("gap-no-wild-to-standard", (i, a) => AccessibilityMgr.IsAccessibilityEnabled() && Hooks.CanSupplyResults && Hooks.SkipWith(false));
            // LoginManager.OnProfileProgressResponse: build 54 never played the new expansion cinematic at login
            // (marking it seen is what the game does once it has played)
            Hooks.Prefix("gap-no-login-cinematic", (i, a) =>
            {
                if (AccessibilityMgr.IsAccessibilityEnabled())
                {
                    Guard("gap-no-login-cinematic", () =>
                    {
                        if (!Options.Get().GetBool(Option.HAS_SEEN_NEW_CINEMATIC, false))
                        {
                            Options.Get().SetBool(Option.HAS_SEEN_NEW_CINEMATIC, true);
                        }
                    });
                }
                return false;
            });
            // ZilliaxDeckSideboardTray.Show: build 54 treated Zilliax's customising tutorial (tooltips that wait for
            // clicks) as seen; marking it seen is what the game does when a player finishes it
            Hooks.Prefix("gap-zilliax-ftue", (i, a) =>
            {
                if (AccessibilityMgr.IsAccessibilityEnabled())
                {
                    Guard("gap-zilliax-ftue", () =>
                    {
                        GameSaveDataManager.Get().GetSubkeyValue(GameSaveKeyId.FTUE, GameSaveKeySubkeyId.HAS_SEEN_ZILLIAX_CUSTOMIZABLE_FTUE, out long seen);
                        if (seen <= 0)
                        {
                            GameSaveDataManager.Get().SaveSubkey(new GameSaveDataManager.SubkeySaveRequest(GameSaveKeyId.FTUE, GameSaveKeySubkeyId.HAS_SEEN_ZILLIAX_CUSTOMIZABLE_FTUE, 1L));
                        }
                    });
                }
                return false;
            });
        }
    }
}
