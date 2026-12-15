using System;
using System.Collections.Generic;
using Blizzard.GameService.SDK.Client.Integration;
using Accessibility;
using Text = HearthstoneAccess.Core.Text;

namespace HearthstoneAccess
{
    // Build 54's smaller screens and popups (Classic/Popups): finding a game, loading, the fatal error screen and the
    // other popups listed in rewrite/porting-checklist.md, driven by the popup-* hooks. They're optional: one a game
    // update breaks only loses that popup.
    internal static class ClassicPopups
    {
        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"classic popup {what} failed: {e}");
            }
        }

        private static void After(string id, Action<object, object[], object> handler) => Hooks.Postfix(id, (i, a, r) => Guard(id, () => handler(i, a, r)));

        private static void Before(string id, Action<object, object[]> handler) => Hooks.Prefix(id, (i, a) =>
        {
            Guard(id, () => handler(i, a));
            return false;
        });

        private static bool s_cardBackWasAnimating;
        private static bool s_heroWillBeChosen;
        private static bool s_chatEnabled;
        private static bool s_standardTutorialMarked;

        private static void MarkStandardTutorialSeen()
        {
            if (s_standardTutorialMarked || Options.Get() == null)
            {
                return;
            }
            s_standardTutorialMarked = true;
            if (!Options.Get().GetBool(Option.HAS_SEEN_STANDARD_MODE_TUTORIAL, false))
            {
                Options.Get().SetBool(Option.HAS_SEEN_STANDARD_MODE_TUTORIAL, true);
            }
        }
        private static int s_mulliganSeconds;
        private static MulliganTimer s_mulliganTimer;

        private static void JoustSpeech(string speech)
        {
            AccessibilityMgr.Output(AccessibleGameplay.Get(), speech);
            AccessibleHistoryMgr.Get().AddEntry(speech);
        }

        // ChatMgr.PopupNewChatBubble: build 54's ChatBubbleFrame.ReadMessage (sent to / received from)
        private static void ReadWhisper(BnetWhisper whisper)
        {
            if (whisper == null)
            {
                return;
            }
            string typed = ChatUtils.GetMessage(whisper);
            string message = typed;
            if (ChatUtils.TryGetFormattedDeckcodeMessage(message, false, out var formatted))
            {
                message = formatted;
            }
            string sentence = whisper.GetSpeakerId() == BnetPresenceMgr.Get().GetMyAccountId()
                ? LocalizationUtils.Format(LocalizationKey.UI_SOCIAL_CHAT_MESSAGE_SENT, WhisperUtil.GetReceiver(whisper).GetBestName(), message)
                : LocalizationUtils.Format(LocalizationKey.UI_SOCIAL_CHAT_MESSAGE_RECEIVED, WhisperUtil.GetSpeaker(whisper).GetBestName(), message);
            // Rewrite addition (6 December 2026): chat stays out of the log, which can be sent to GitHub (LogPrivacy)
            HearthstoneAccess.LogPrivacy.HideChat(message, sentence);
            HearthstoneAccess.LogPrivacy.HideChat(typed, null);
            AccessibilityMgr.OutputNotification(sentence);
        }

        // QuestPopups.ShowNextCompletedQuest, for an achievement with a custom visual widget: what build 54 did there
        // (its checks before that point are repeated first, so other achievements go through the game's own code)
        private static bool SkipCustomRewardWidget(object instance, object[] args)
        {
            if (!AccessibilityMgr.IsAccessibilityEnabled() || !(args[0] is List<Achievement> completedAchieves) || completedAchieves.Count == 0 || (args[1] is bool suppress && suppress))
            {
                return false;
            }
            Achievement completedAchieve = completedAchieves[0];
            if (AssetLoader.Get() == null || string.IsNullOrEmpty(completedAchieve.CustomVisualWidget))
            {
                return false;
            }
            if (ReturningPlayerMgr.Get() != null && ReturningPlayerMgr.Get().SuppressOldPopups && completedAchieve.ShowToReturningPlayer == Assets.Achieve.ShowToReturningPlayer.SUPPRESSED)
            {
                return false;
            }
            if (QuestToast.IsQuestActive())
            {
                QuestToast.GetCurrentToast().CloseQuestToast();
            }
            if (QuestToast.IsReplacementRewardScrollActive())
            {
                QuestToast.GetCurrentReplacementRewardScroll().Hide();
            }
            var setIsShowing = instance.Field<Action<bool>>("SetIsShowing");
            setIsShowing?.Invoke(true);
            instance.Field<Action>("OnPopupShown")?.Invoke();
            AccLog.Print($"Suppressing the showing of a custom reward widget for achievement with id {completedAchieve.ID}. Object prefab is {completedAchieve.CustomVisualWidget}");
            completedAchieves.Remove(completedAchieve);
            completedAchieve.AckCurrentProgressAndRewardNotices();
            setIsShowing?.Invoke(false);
            return true;
        }

        internal static void Register()
        {
            // Finding a game and loading one
            After("popup-matching-shown", (i, a, r) => AccessibleMatchingPopupDisplay.For(i as MatchingPopupDisplay).OnShow());
            After("popup-matching-hidden", (i, a, r) => AccessibilityMgr.HideUI(AccessibleMatchingPopupDisplay.For(i as MatchingPopupDisplay)));
            // LoadingPopupDisplay has no Show of its own in the game (build 54 added one): its base class's
            After("popup-transition-shown", (i, a, r) =>
            {
                if (i is LoadingPopupDisplay loading)
                {
                    AccessibleLoadingPopupDisplay.For(loading).OnShow();
                }
            });
            After("popup-loading-hidden", (i, a, r) => AccessibilityMgr.HideUI(AccessibleLoadingPopupDisplay.For(i as LoadingPopupDisplay)));

            // The fatal error screen: build 54 read it at the end of WaitForUIThenFinishSetup (a coroutine), which
            // shows the screen first
            After("popup-fatal-shown", (i, a, r) => AccessibleFatalErrorScreen.For(i as FatalErrorScreen).ReadScreen());

            // The collection's card back and hero skin previews
            Before("popup-cardback-shown", (i, a) => s_cardBackWasAnimating = i.Field<bool>("m_animating"));
            After("popup-cardback-shown", (i, a, r) =>
            {
                if (!s_cardBackWasAnimating)
                {
                    AccessibleCardBackInfoManager.For(i as CardBackInfoManager).ReadCardBackPreview();
                }
            });
            After("popup-cardback-cancel", (i, a, r) => AccessibleCardBackInfoManager.For(i as CardBackInfoManager).HideThis());
            Before("popup-cardback-destroy", (i, a) => AccessibleCardBackInfoManager.For(i as CardBackInfoManager).HideThis());
            After("popup-heroskin-shown", (i, a, r) => AccessibleHeroSkinInfoManager.For(i as BaseHeroSkinInfoManager).ReadHeroSkinPreview());
            Before("popup-heroskin-cancel", (i, a) => AccessibleHeroSkinInfoManager.For(i as BaseHeroSkinInfoManager).HideThis());

            // Trial cards: build 54 read the popup at the end of the widget-ready listeners the two Init methods
            // register; the same listener is registered here after the game's
            Action<object, object[], object> trialInit = (i, a, r) =>
            {
                if (i is TrialCardPeriodPopup popup)
                {
                    popup.gameObject.GetComponent<Hearthstone.UI.Widget>()?.RegisterReadyListener(_ => Guard("trial popup", () => AccessibleTrialCardPeriodPopup.For(popup).ReadPopup()));
                }
            };
            After("popup-trial-started", trialInit);
            After("popup-trial-ended", trialInit);
            Before("popup-trial-closed", (i, a) => AccessibilityMgr.HideUI(AccessibleTrialCardPeriodPopup.For(i as TrialCardPeriodPopup)));

            // The duplicate-card reroll popup
            After("popup-nde-shown", (i, a, r) => AccessibleRedundantNDEPopup.For(i as RedundantNDEPopup).ReadPopup());
            Before("popup-nde-hide", (i, a) => AccessibilityMgr.HideUI(AccessibleRedundantNDEPopup.For(i as RedundantNDEPopup)));

            // Reward chests
            After("popup-chest-quest", (i, a, r) =>
            {
                if (r is bool shown && shown)
                {
                    AccessibleChestRewardDisplay.For(i as ChestRewardDisplay).Read(a[2] as string, a[3] as string);
                }
            });
            After("popup-chest-brawl", (i, a, r) =>
            {
                var chest = AccessibleChestRewardDisplay.For(i as ChestRewardDisplay);
                chest.Read(chest.BannerText);
            });
            After("popup-chest-league", (i, a, r) =>
            {
                var chest = AccessibleChestRewardDisplay.For(i as ChestRewardDisplay);
                chest.Read(chest.BannerText, chest.DescText);
            });
            Before("popup-chest-done", (i, a) => AccessibilityMgr.HideUI(AccessibleChestRewardDisplay.For(i as ChestRewardDisplay)));

            // The summary after opening many packs (PackOpeningDirector.ShowMassPackOpeningSummaryScreen)
            After("popup-pack-summary", (i, a, r) =>
            {
                var summary = i.Field<MassPackOpeningSummary>("m_massPackOpeningSummary");
                if (i.Field<Hearthstone.UI.Widget>("m_massPackOpeningSummaryWidget") != null && summary != null)
                {
                    AccessibleMassPackOpeningSummary.For(summary).ReadSummary();
                }
            });

            // Choose a free deck: read once every class button is set up
            After("popup-choose-deck-start", (i, a, r) =>
            {
                if (i is ChooseDeckReward reward)
                {
                    AccessibleChooseDeckReward.For(reward).m_numButtonsLoading = reward.m_classButtonReferences.Length;
                }
            });
            After("popup-choose-deck-button", (i, a, r) =>
            {
                var accessible = AccessibleChooseDeckReward.For(i as ChooseDeckReward);
                accessible.m_numButtonsLoading--;
                if (accessible.m_numButtonsLoading == 0)
                {
                    accessible.ReadChooseDeckUI();
                }
            });

            // The quest toast
            After("popup-quest-toast", (i, a, r) =>
            {
                if (i is QuestToast toast)
                {
                    AccessibilityMgr.OutputNotification(LocalizedText.UI_POPUP, true);
                    AccessibilityMgr.OutputNotification(LocalizationUtils.Get(LocalizationKey.TOAST_QUEST_TOAST_TITLE));
                    AccessibilityMgr.OutputNotification(toast.m_questName.Text);
                    AccessibilityMgr.OutputNotification(toast.m_requirement.Text);
                }
            });

            // The ranked reward display after a game: build 54 read it, and a click skipped its animation
            After("popup-ranked-reward-shown", (i, a, r) =>
            {
                AccessibilityMgr.Output(AccessibleEndGameScreen.Get(), GameStrings.Get("GLUE_RANKED_REWARD_IN_GAME_TITLE"));
                AccessibilityMgr.Output(AccessibleEndGameScreen.Get(), GameStrings.Get("GLUE_RANKED_REWARD_IN_GAME_FOOTER"));
            });
            Hooks.Prefix("popup-ranked-reward-click", (i, a) =>
            {
                if (!AccessibilityMgr.IsAccessibilityEnabled())
                {
                    return false;
                }
                Guard("ranked reward click", () => MenuGameExtensions.Call(i, "SendPlayMakerDeath"));
                return true;
            });
            After("popup-ranked-reward-hide", (i, a, r) =>
            {
                if (i.Field<bool>("m_doPositionForDebugShow"))
                {
                    AccessibleEndGameScreen.Get().OnDebugEndGameScreenHide();
                }
            });

            // Build 54's Mac port: with accessibility on, Tavern Brawl reward chests (not readable) are acknowledged
            // instead of shown, so an invisible chest can't block the main menu; the rewards are already in the account
            Hooks.Prefix("popup-brawl-rewards", (i, a) =>
            {
                if (!AccessibilityMgr.IsAccessibilityEnabled())
                {
                    return false;
                }
                Guard("tavern brawl rewards", () =>
                {
                    var notices = NetCache.Get()?.GetNetObject<NetCache.NetCacheProfileNotices>();
                    var tbNotice = notices?.Notices?.Find((NetCache.ProfileNotice obj) => obj.Type == NetCache.ProfileNotice.NoticeType.TAVERN_BRAWL_REWARDS);
                    if (tbNotice != null && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.HUB && Network.Get() != null)
                    {
                        Network.Get().AckNotice(tbNotice.NoticeID);
                        AccessibilityMgr.OutputNotification(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_REWARDS_ADDED", "Tavern Brawl rewards have been added to your collection."));
                    }
                });
                return true;
            });

            // Add a friend
            After("popup-add-friend-start", (i, a, r) => AccessibleAddFriendFrame.Get().ReadFrame());
            Before("popup-add-friend-closed", (i, a) => AccessibilityMgr.HideUI(AccessibleAddFriendFrame.Get()));

            // Banner popups
            After("popup-banner-shown", (i, a, r) => AccessibleBannerPopup.For(i as BannerPopup).ReadPopup());
            Before("popup-banner-destroy", (i, a) => AccessibilityMgr.HideUI(AccessibleBannerPopup.For(i as BannerPopup)));

            // The old welcome quests
            After("popup-welcome-quests-shown", (i, a, r) => AccessibleWelcomeQuests.For(i as WelcomeQuests).ReadQuests());
            Before("popup-welcome-quests-destroy", (i, a) => AccessibilityMgr.HideUI(AccessibleWelcomeQuests.For(i as WelcomeQuests)));
            Before("popup-welcome-quests-reinit", (i, a) => AccessibilityMgr.HideUI(AccessibleWelcomeQuests.For(i as WelcomeQuests)));
            Before("popup-welcome-quests-close", (i, a) => AccessibilityMgr.HideUI(AccessibleWelcomeQuests.For(i as WelcomeQuests)));

            // Build 54 skipped (and acknowledged) achievements with a custom reward widget, which it couldn't read
            Hooks.Prefix("popup-quest-custom-widget", (i, a) =>
            {
                bool skip = false;
                Guard("custom reward widget", () => skip = SkipCustomRewardWidget(i, a));
                return skip;
            });

            // Build 54 skipped visual-only start-of-session screens: the Standard mode tutorial (HasSeenStandardModeTutorial
            // always true; here its option is set, which the game reads), the set rotation intro and the age ratings
            // splash
            // (set when the game first asks about the set rotation intro, once its options are loaded: at mod start
            // they aren't, and setting one then failed and stopped the menus loading)
            Hooks.Prefix("popup-set-rotation-intro", (i, a) =>
            {
                if (!AccessibilityMgr.IsAccessibilityEnabled())
                {
                    return false;
                }
                Guard("standard mode tutorial", MarkStandardTutorialSeen);
                return true;
            });
            Hooks.Prefix("popup-ratings-region", (i, a) => AccessibilityMgr.IsAccessibilityEnabled());

            // Whispers and chat
            After("popup-chat-bubble", (i, a, r) => ReadWhisper(a[0] as BnetWhisper));
            // Build 54 turned the quick chat's keyboard handling off (Enter opened it while players used OCR)
            Hooks.Prefix("popup-chat-gui-input", (i, a) =>
            {
                if (!AccessibilityMgr.IsAccessibilityEnabled())
                {
                    return false;
                }
                if (!s_chatEnabled)
                {
                    s_chatEnabled = true;
                    Guard("chat feature", () => i.SetField("m_isChatFeatureEnabled", true));
                }
                return true;
            });
            After("popup-chat-input-shown", (i, a, r) =>
            {
                AccessibilityMgr.OutputNotification(LocalizationUtils.Get(LocalizationKey.UI_SOCIAL_CHAT_TYPE_MESSAGE_PROMPT));
                AccessibilityMgr.AllowTextInput();
            });
            // Build 54: Tab-cycling recent whisper partners "doesn't make a lot of sense" with accessibility
            Hooks.Prefix("popup-chat-preprocess", (i, a) => AccessibilityMgr.IsAccessibilityEnabled());
            // Build 54 started the chat feature switched on (the game's field defaults to off until its features load)
            // (set the first time the chat's input handling runs, once the chat manager exists)
            // Social toasts (friend online, and so on): build 54 spoke the message with the toast's sound
            Before("popup-social-toast", (i, a) =>
            {
                var queue = i.Field<System.Collections.IEnumerable>("m_toastQueue");
                if (queue == null)
                {
                    return;
                }
                foreach (var toast in queue)
                {
                    if (toast.Field<bool>("m_playSound"))
                    {
                        AccessibilityMgr.OutputNotification(toast.Field<string>("m_message"));
                    }
                    break;
                }
            });

            // The guest hero picker (adventures and brawls with guest heroes)
            // InitModeWhenReady (a coroutine) read the picker right after its ShowFirstPage call
            After("popup-guest-heroes-ready", (i, a, r) => AccessibleGuestHeroPickerTray.For(i as GuestHeroPickerTrayDisplay).ReadPickerTrayDisplay());
            Before("popup-guest-heroes-destroy", (i, a) =>
            {
                if (i is GuestHeroPickerTrayDisplay tray)
                {
                    AccessibilityMgr.HideUI(AccessibleGuestHeroPickerTray.For(tray));
                }
            });
            // AbsDeckPickerTrayDisplay.SelectHero ended with build 54's OnChosenHero (for a newly chosen hero): the deck
            // picker's (choosing a class for a new deck) and the guest hero picker's
            Before("popup-hero-selected", (i, a) => s_heroWillBeChosen = !ReferenceEquals(a[0], i.Field<HeroPickerButton>("m_selectedHeroButton")) || (bool)UniversalInputManager.UsePhoneUI);
            After("popup-hero-selected", (i, a, r) =>
            {
                if (!s_heroWillBeChosen)
                {
                    return;
                }
                if (i is DeckPickerTrayDisplay)
                {
                    AccessibleDeckPickerTray.Get().OnChosenHero();
                }
                else if (i is GuestHeroPickerTrayDisplay tray)
                {
                    AccessibleGuestHeroPickerTray.For(tray).OnChosenHero();
                }
            });

            // In a match: where a dropped minion or location lands. The game works the slot out from the mouse
            // (InputManager.PlayZoneSlotMousedOver); while the player is placing a card with the keyboard, the slot they
            // chose is given to it instead, so the card lands exactly where it was announced
            Hooks.Prefix("match-drop-slot", (i, a) =>
            {
                if (!ClassicHooks.Active || !Hooks.CanSupplyResults)
                {
                    return false;
                }
                int? slot = null;
                Guard("drop slot", () => slot = AccessibleGameplay.Get()?.ChosenSummonSlot(a[0] as ZonePlay, a[1] as Card));
                return slot.HasValue && Hooks.SkipWith(slot.Value);
            });

            // In a match: Joust reveals (spoken and added to the history, as in build 54)
            After("match-joust-shown", (i, a, r) =>
            {
                var card = a[0]?.Field<Card>("m_card");
                var entity = card?.GetEntity();
                if (entity == null)
                {
                    return;
                }
                if (entity.IsControlledByFriendlySidePlayer())
                {
                    JoustSpeech(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_JOUST_PLAYER_REVEALED_CARD, entity.GetDefCost(), entity.GetName()));
                }
                else if (entity.GetCardType() != TAG_CARDTYPE.INVALID)
                {
                    // Some cards reuse the Joust mechanic even though they're not really Jousts
                    JoustSpeech(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_JOUST_OPPONENT_REVEALED_CARD, entity.GetDefCost(), entity.GetName()));
                }
            });
            After("match-joust-none", (i, a, r) =>
            {
                if (a[0] is Player player)
                {
                    JoustSpeech(LocalizationUtils.Get(player.IsFriendlySide() ? LocalizationKey.GAMEPLAY_JOUST_PLAYER_NO_VALID_CARDS : LocalizationKey.GAMEPLAY_JOUST_OPPONENT_NO_VALID_CARDS));
                }
            });
            // The mulligan timer: build 54 announced the remaining seconds as the timer counted down
            After("match-mulligan-timer", (i, a, r) =>
            {
                if (!ReferenceEquals(i, s_mulliganTimer))
                {
                    // A new timer starts counting from nothing, as build 54's per-timer field did
                    s_mulliganTimer = i as MulliganTimer;
                    s_mulliganSeconds = 0;
                }
                var text = (i as MulliganTimer)?.m_timeText?.Text;
                if (text != null && text.StartsWith(":") && int.TryParse(text.Substring(1), out int seconds) && seconds != s_mulliganSeconds)
                {
                    AccessibilityUtils.OutputTimerIfNecessary(seconds, s_mulliganSeconds);
                    s_mulliganSeconds = seconds;
                }
            });
            // Starship launches
            After("match-starship-shown", (i, a, r) => AccessibleStarshipHUD.For(i as StarshipHUDManager).SetupAndReadHUD());
            Before("match-starship-hide", (i, a) =>
            {
                if (i.Field<Spell>("m_OpenCloseHudSpell") != null)
                {
                    AccessibleStarshipHUD.For(i as StarshipHUDManager).m_accessibleInputEnabled = false;
                }
            });
            After("match-starship-closed", (i, a, r) =>
            {
                if (a[1] is SpellStateType state && state == SpellStateType.DEATH)
                {
                    AccessibilityMgr.HideUI(AccessibleStarshipHUD.For(i as StarshipHUDManager));
                }
            });
            // Assembling a card from halves
            After("match-assemble-shown", (i, a, r) => AccessibleAssembleUI.For(i as AssembleUIManager).OnChoicesShown());
            Before("match-assemble-outro", (i, a) => AccessibilityMgr.HideUI(AccessibleAssembleUI.For(i as AssembleUIManager)));
            After("match-assemble-hidden", (i, a, r) => AccessibilityMgr.HideUI(AccessibleAssembleUI.For(i as AssembleUIManager)));
            // First thing, as build 54 did: Cleanup clears the game's instance
            Before("match-assemble-cleanup", (i, a) =>
            {
                var instance = AssembleUIManager.Get();
                if (instance != null)
                {
                    AccessibilityMgr.HideUI(AccessibleAssembleUI.For(instance));
                }
            });

            // Loaner decks
            After("popup-loaner-expired", (i, a, r) =>
            {
                if (FreeDeckMgr.Get() != null)
                {
                    AccessibleLoanerDeckDisplay.Get().Attach(i as LoanerDeckDisplay).ReadLoanerDeckDisplay();
                }
            });
            After("popup-loaner-buttons", (i, a, r) => AccessibleLoanerDeckDisplay.Get().Attach(i as LoanerDeckDisplay).OnDeckSelectorButtonsInitialized());
        }
    }
}
