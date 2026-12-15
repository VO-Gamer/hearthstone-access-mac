using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;

namespace HearthstoneAccess
{
    // Build 54's collection manager (Classic/Menus/AccessibleCollectionManager.cs), driven by its 60 calls in the game's
    // collection classes: the cm-* hooks. They're optional: one a game update breaks only loses that action, and the
    // rest of the menus keep working. Calls build 54 made inside coroutines are detected each frame (Frame).
    internal static class ClassicCollection
    {
        private static AccessibleCollectionManager CM => AccessibleCollectionManager.Get();

        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"classic collection {what} failed: {e}");
            }
        }

        private static void After(string id, Action<object, object[], object> handler) => Hooks.Postfix(id, (i, a, r) => Guard(id, () => handler(i, a, r)));

        private static void Before(string id, Action<object, object[]> handler) => Hooks.Prefix(id, (i, a) =>
        {
            Guard(id, () => handler(i, a));
            return false;
        });

        private static CollectionUtils.ViewMode s_viewModeBefore;
        private static bool s_craftAnimating;
        private static bool s_craftAnimIsCreate;
        private static bool s_autoAdding;

        internal static void Register()
        {
            After("cm-opened", (i, a, r) =>
            {
                CM.OnCollectionManagerOpened();
                // BaconCollectionDisplay.WaitUntilReady (a coroutine) ends with OnCollectibleDisplayReady (Frame)
                s_baconDisplay = i as BaconCollectionDisplay;
            });
            After("cm-closed-display", (i, a, r) =>
            {
                s_baconDisplay = null;
                CM.OnCollectionManagerClosed();
            });
            Before("cm-closed-scene", (i, a) => CM.OnCollectionManagerClosed());
            Before("cm-view-mode", (i, a) => s_viewModeBefore = (i as CollectibleDisplay)?.GetViewMode() ?? CollectionUtils.ViewMode.CARDS);
            After("cm-view-mode", (i, a, r) => CM.OnChangeViewMode(s_viewModeBefore, (CollectionUtils.ViewMode)a[0]));
            After("cm-sideboard-closed", (i, a, r) => CM.OnSideboardOpenedOrClosed(false));
            After("cm-sideboard-opened", (i, a, r) => CM.OnSideboardOpenedOrClosed(true));
            Before("cm-brawl-edit", (i, a) => CM.PrepareToEditDeck());
            After("cm-brawl-exit", (i, a, r) => CM.OnDoneEditingDeck());
            Before("cm-pvpdr-edit", (i, a) => CM.PrepareToEditDeck());
            After("cm-hero-pickers", (i, a, r) =>
            {
                if (i is CollectionHeroPickerButtons)
                {
                    CM.OnBrowsingHeroSkinClasses();
                }
            });
            After("cm-fav-hero", (i, a, r) => CM.OnFavoriteHeroSkinChanged());
            After("cm-fav-cardback", (i, a, r) => CM.OnFavoriteCardBackChanged((bool)a[1]));
            After("cm-start-editing", (i, a, r) =>
            {
                bool isNewDeck = a[1] is bool b && b;
                if (CM.m_willEditDeck)
                {
                    CM.OnStartEditingDeck(isNewDeck);
                }
            });
            Before("cm-done-editing", (i, a) => CM.OnDoneEditingDeck());
            After("cm-page", (i, a, r) => OnPageChanged(i, a[0]));
            After("cm-display-ready", (i, a, r) => CM.OnCollectibleDisplayReady());
            After("cm-bacon-page", (i, a, r) => OnPageChanged(i, a[0]));
            After("cm-bacon-no-matches", (i, a, r) =>
            {
                if (a[0] is bool show && show)
                {
                    CM.OnShowNoMatchesFound(i.Field<UberText>("m_noMatchExplanationText")?.Text);
                }
            });
            After("cm-bacon-fav-hero", (i, a, r) => CM.OnFavoriteHeroSkinChanged());
            After("cm-bacon-fav-guide", (i, a, r) => CM.OnFavoriteBattlegroundsGuideSkinChanged());
            After("cm-bacon-fav-finisher", (i, a, r) => CM.OnFavoriteBattlegroundsFinisherChanged());
            // Build 54 called this at the end of ShowDeck only for a new deck without the template page (an existing
            // deck's menu comes from OnStartEditingDeck; calling it here too said the deck name and menu twice)
            After("cm-show-deck", (i, a, r) =>
            {
                if (a[1] is bool isNewDeck && isNewDeck && a[2] is bool showTemplate && !showTemplate
                    && CollectionManager.Get()?.GetDeck((long)a[0]) != null)
                {
                    CM.OnEditDeckScreen();
                }
            });
            After("cm-clipboard", (i, a, r) => CM.OnCreateDeckFromClipboard());
            After("cm-rename-spinner", (i, a, r) => CM.OnFinishRenamingDeck(forceReread: true));
            After("cm-no-matches", (i, a, r) =>
            {
                // Build 54 passed the string key; GameStrings.Get gives back text that isn't a key unchanged
                if (a[0] is bool show && show)
                {
                    CM.OnShowNoMatchesFound(i.Field<UberText>("m_noMatchExplanationText")?.Text);
                }
            });
            // Said before the game applies the search (as build 54 did), so the words come before the results
            Before("cm-search", (i, a) => AccessibilityMgr.Output(CM, a[0] as string));
            After("cm-coin-request", (i, a, r) => CM.WaitingForServerResponse());
            After("cm-coin-changed", (i, a, r) => CM.OnFavoriteCoinChanged());
            After("cm-craft-enter", (i, a, r) =>
            {
                var actor = i.Field<Actor>("m_collectionCardActor");
                if (actor != null)
                {
                    CM.OnEnterCraftMode(actor.GetEntityDef(), actor.GetPremium(), i.Field<CardInfoPane>("m_cardInfoPane"), i.Field<CraftingUI>("m_craftingUI"));
                }
            });
            After("cm-craft-cancel", (i, a, r) => CM.OnCancelCraftMode(i.Field<CardInfoPane>("m_cardInfoPane"), i.Field<CraftingUI>("m_craftingUI")));
            After("cm-disenchanted", (i, a, r) => CM.OnCardDisenchanted());
            After("cm-created", (i, a, r) => CM.OnCardCreated());
            After("cm-tray-shown", (i, a, r) => CM.OnCraftingTrayOpened());
            After("cm-tray-hidden", (i, a, r) => CM.OnCraftingTrayClosed());
            // CraftingUI.DoDisenchantAnims / DoCreateAnims are coroutines: started here, finished when the crafting
            // screen stops animating (Frame)
            Before("cm-disenchant-anim", (i, a) =>
            {
                CM.OnDisenchantAnimStarted();
                s_craftAnimating = true;
                s_craftAnimIsCreate = false;
                s_craftUI = i as CraftingUI;
            });
            Before("cm-create-anim", (i, a) =>
            {
                CM.OnCreateAnimStarted();
                s_craftAnimating = true;
                s_craftAnimIsCreate = true;
                s_craftUI = i as CraftingUI;
            });
            Action<object, object[], object> deleteCancelled = (i, a, r) =>
            {
                if (a[0] is AlertPopup.Response response && response == AlertPopup.Response.CANCEL)
                {
                    CM.OnDeleteDeckCanceled();
                }
            };
            After("cm-delete-cancel-options", deleteCancelled);
            After("cm-delete-cancel-box", deleteCancelled);
            After("cm-template", (i, a, r) => CM.OnEditDeckScreen());
            After("cm-rename", (i, a, r) => CM.OnFinishRenamingDeck());
            Before("cm-new-deck", (i, a) => CM.PrepareToEditDeck());
            After("cm-deeplink", (i, a, r) => CM.OpenFromDeeplink());
            After("cm-disenchant-cancel", (i, a, r) =>
            {
                if (a[0] is AlertPopup.Response response && response == AlertPopup.Response.CANCEL)
                {
                    CM.OnCancelDisenchantPopup();
                }
            });
            foreach (var id in new[] { "cm-fav-wait-hero", "cm-fav-wait-bacon-hero", "cm-fav-wait-bacon-guide", "cm-fav-wait-finisher", "cm-fav-wait-cardback" })
            {
                After(id, (i, a, r) => CM.WaitingForServerResponse());
            }
            // Build 54 called ReadFilterTray at the end of Show for showing AND hiding: hidden, it gives the keys back to
            // the collection (player, 1 December 2026: after choosing a set, or Backspace, the tray closed but the mod
            // kept reading its menu, so the collection seemed broken). A hide that the game ignored (the tray still
            // sliding in) changes nothing, as in build 54, where Show returned before the call.
            After("cm-filter-shown", (i, a, r) =>
            {
                if (i is SetFilterTray tray && a[0] is bool show && (show || !tray.IsShown()))
                {
                    AccessibleSetFilterTray.Get().Attach(tray).ReadFilterTray();
                }
            });
            After("cm-mass-shown", (i, a, r) =>
            {
                if (i is MassDisenchant mass)
                {
                    AccessibleMassDisenchant.Get().Attach(mass).ReadScreen();
                }
            });
            Before("cm-mass-hidden", (i, a) => AccessibleMassDisenchant.Get().HideThis());
            Before("cm-mass-destroyed", (i, a) => AccessibleMassDisenchant.Get().HideThis());
            // MassDisenchant.DoDisenchantAnims is a coroutine: build 54 called OnMassDisenchantAnimStarted at its start and
            // OnMassDisenchantAnimDone at its end (closes the mass disenchant screen, says it's done, back to crafting)
            ClassicGaps.WrapCoroutine("cm-mass-anim", typeof(MassDisenchant), "DoDisenchantAnims", null,
                (i, a) =>
                {
                    AccessibleMassDisenchant.Get().OnAnimStarted();
                    Guard("mass disenchant started", CM.OnMassDisenchantAnimStarted);
                },
                (i, a) => MassDisenchantDone(),
                (i, a) => Guard("mass disenchant started", CM.OnMassDisenchantAnimStarted));
        }

        // The end of the mass disenchant animation: waits (up to 5 seconds) for the collection's pages to stop turning,
        // since the game ignores the mass disenchant button while they turn, then build 54's OnMassDisenchantAnimDone
        private static IEnumerator MassDisenchantDone()
        {
            float until = UnityEngine.Time.realtimeSinceStartup + 5f;
            while (UnityEngine.Time.realtimeSinceStartup < until)
            {
                bool turning = false;
                try
                {
                    turning = CollectionManager.Get()?.GetCollectibleDisplay()?.GetPageManager()?.ArePagesTurning() ?? false;
                }
                catch (Exception)
                {
                }
                if (!turning)
                {
                    break;
                }
                yield return null;
            }
            Guard("mass disenchant done", CM.OnMassDisenchantAnimDone);
        }

        // Opening many packs, the highlights come once the game's burst animation is over
        // (PackOpeningDirector.DoMassPackOpeningInitialAnimations waits for its PlayMaker to reach "Play Looping FX").
        // On 7 December 2026 opening 20 packs stopped there, with nothing in either log. If the highlights haven't come
        // 8 seconds after the burst should have started, the log says where the burst stands, for the next report.
        // Nothing is said or changed. (15 seconds until 8 December: the player left that day's opening after 10.)
        private static int s_massReveals;
        private static PackOpeningDirector s_watchedOpening;
        // The opening whose highlights have come. They can come before the burst's spell says it's finished (8 December
        // 2026, 12:20: the player was reading the second opening's highlights when the check logged "no highlights").
        private static PackOpeningDirector s_revealedOpening;

        private static IEnumerator WatchMassOpening(PackOpeningDirector director, int revealsBefore)
        {
            var start = UnityEngine.Time.realtimeSinceStartup;
            while (UnityEngine.Time.realtimeSinceStartup - start < 8f)
            {
                if (director == null || s_massReveals != revealsBefore)
                {
                    yield break;
                }
                yield return null;
            }
            Guard("mass opening check", () => ModLog.Info("pack opening: no highlights 8 seconds after the packs burst open; " + DescribeBurst(director)));
        }

        private static string DescribeBurst(PackOpeningDirector director)
        {
            var text = new System.Text.StringBuilder();
            text.Append($"{director.NumPacksOpened} packs, burst started {director.Field<bool>("m_massPackOpeningExplosionPlayed")}");
            var fsm = director.Field<MassPackOpeningHighlights>("m_massPackOpeningHighlights")?.Field<PlayMakerFSM>("m_explosionAnimationPlayMaker");
            if (fsm == null)
            {
                return text.Append(", no burst animation").ToString();
            }
            text.Append($", burst animation {fsm.gameObject.name} shown {fsm.gameObject.activeInHierarchy}, on {fsm.enabled}, at '{fsm.ActiveStateName}'");
            var states = new List<string>();
            foreach (var state in fsm.FsmStates)
            {
                states.Add(state.Name);
            }
            text.Append(", its states ").Append(string.Join("|", states));
            text.Append(director.Field<object>("m_highlightCardsWidget") != null ? ", highlight cards made" : ", no highlight cards");
            return text.ToString();
        }

        // Pack opening (Classic/Menus/AccessiblePackOpening*.cs), driven by build 54's calls in PackOpening and
        // PackOpeningDirector
        internal static void RegisterPacks()
        {
            After("pack-ui-events", (i, a, r) =>
            {
                if (i is PackOpening packs)
                {
                    AccessiblePackOpening.Get().Attach(packs).AccessibilityOnUpdateUIEvents();
                }
            });
            After("pack-director-finished", (i, a, r) =>
            {
                if (i is PackOpening packs)
                {
                    AccessiblePackOpening.Get().Attach(packs).ReadChoosePack();
                }
            });
            // The hint over unopened packs is only visual: build 54 didn't show it
            Hooks.Prefix("pack-hint", (i, a) => AccessibilityMgr.IsAccessibilityEnabled());
            Before("pack-finish", (i, a) => AccessibilityMgr.HideUI(AccessiblePackOpeningDirector.Get()));
            After("pack-spell-finished", (i, a, r) =>
            {
                // Build 54 read the cards here only for a single pack: opening many at once, OnSpellFinished starts the
                // highlights animation instead, and they're read when ready (pack-mass-reveal)
                if (i is PackOpeningDirector director && !director.Field<bool>("m_useCatchupPackOpeningFlow")
                    && !(director.Field<bool>("m_useMassPackOpeningFlow") && director.Field<object>("m_massPackOpeningHighlights") != null))
                {
                    AccessiblePackOpeningDirector.Get().Attach(director).ReadCards();
                }
                else if (i is PackOpeningDirector mass && mass.Field<bool>("m_useMassPackOpeningFlow") && s_watchedOpening != mass && s_revealedOpening != mass)
                {
                    s_watchedOpening = mass;
                    mass.StartCoroutine(WatchMassOpening(mass, s_massReveals));
                }
            });
            After("pack-done-shown", (i, a, r) =>
            {
                if (i is PackOpeningDirector director)
                {
                    var accessible = AccessiblePackOpeningDirector.Get().Attach(director);
                    AccessibilityMgr.Output(accessible, accessible.GetAccessibleHelp());
                }
            });
            After("pack-card-revealed", (i, a, r) =>
            {
                // Build 54 read the card the moment it was turned over (AccessibilityOnRevealedCard)
                if (i is PackOpeningDirector revealing && a[0] is PackOpeningCard revealed)
                {
                    AccessiblePackOpeningDirector.Get().Attach(revealing).AccessibilityOnRevealedCard(revealed);
                }
                if (i is PackOpeningDirector director && director.Field<int>("m_cardsPendingReveal") <= 0 && director.Field<bool>("m_useMassPackOpeningFlow"))
                {
                    var highlights = director.Field<object>("m_massPackOpeningHighlights");
                    var hidden = director.Field<global::Game.PackOpening.MassPackOpeningHiddenCards>("m_massPackOpeningHiddenCards");
                    if (highlights != null && hidden != null && hidden.AreAllCardsRevealed())
                    {
                        AccessibilityMgr.Output(AccessiblePackOpeningDirector.Get().Attach(director), LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_CONTINUE, AccessibleKey.CONFIRM));
                    }
                }
            });
            // PackOpeningDirector.NewHighlightsReadyImpl (a coroutine) ends by enabling the mass-opening reveal, then
            // build 54 read the cards
            After("pack-mass-reveal", (i, a, r) =>
            {
                if (i is global::Game.PackOpening.MassPackOpeningHiddenCards hidden)
                {
                    s_massReveals++;
                    var director = UnityEngine.Object.FindFirstObjectByType<PackOpeningDirector>();
                    if (director != null && director.Field<global::Game.PackOpening.MassPackOpeningHiddenCards>("m_massPackOpeningHiddenCards") == hidden)
                    {
                        s_revealedOpening = director;
                        AccessiblePackOpeningDirector.Get().Attach(director).ReadCards();
                    }
                }
            });
        }

        // The friends list (Classic/Menus/AccessibleFriendListFrame.cs), driven by build 54's calls in FriendListFrame
        internal static void RegisterFriends()
        {
            AccessibleFriendListFrame Friends(object i) => i is FriendListFrame frame ? AccessibleFriendListFrame.Get().Attach(frame) : null;
            After("fl-start", (i, a, r) => Friends(i)?.ReadFriendsMenu());
            Before("fl-destroy", (i, a) => AccessibilityMgr.HideUI(AccessibleFriendListFrame.Get()));
            After("fl-add-friend", (i, a, r) => AccessibilityMgr.AllowTextInput());
            Before("fl-close-add", (i, a) =>
            {
                var friends = Friends(i);
                var addFrame = i.Field<UnityEngine.Component>("m_addFriendFrame");
                if (friends != null && addFrame != null && AccessibilityMgr.IsCurrentlyFocused(friends) && addFrame.gameObject.activeInHierarchy)
                {
                    friends.ReadFriendsMenu();
                }
            });
            After("fl-init-items", (i, a, r) => Friends(i)?.UpdateAccessibleFriends());
            // The friends list in the player's order (14 December 2026): alphabetical, or the people you last played
            // or chatted with first (mod options), with the friends before the game's Recent players section
            Hooks.Prefix("fl-sort-compare", (i, a) =>
            {
                if (!AccessibilityMgr.IsAccessibilityEnabled() || !Hooks.CanSupplyResults
                    || !(a[0] is FriendListFrame.FriendListItem first) || !(a[1] is FriendListFrame.FriendListItem second))
                {
                    return false;
                }
                int? result = AccessibleFriendListFrame.CompareItems(first, second);
                return result.HasValue && Hooks.SkipWith(result.Value);
            });
            After("fl-sort", (i, a, r) =>
            {
                if (i is FriendListFrame frame && !frame.items.IsLayoutSuspended)
                {
                    Friends(i)?.UpdateAccessibleFriends();
                }
            });
            // Build 54 made UpdateRequests/UpdateAllFriends say whether anything changed; the change list says it too
            After("fl-friends-changed", (i, a, r) =>
            {
                if (i is FriendListFrame frame && a[0] is BnetFriendChangelist changes)
                {
                    bool requestsChanged = Count(changes.GetAddedReceivedInvites()) + Count(changes.GetRemovedReceivedInvites()) > 0;
                    bool friendsChanged = Count(changes.GetAddedFriends()) + Count(changes.GetRemovedFriends()) > 0;
                    AccessibleFriendListFrame.Get().OnFriendsChanged(frame, requestsChanged, friendsChanged);
                }
            });
            // First thing, as build 54 did: the game then clears m_removeFriendPopup
            Before("fl-remove-response", (i, a) =>
            {
                if (a[0] is AlertPopup.Response response && response == AlertPopup.Response.CANCEL)
                {
                    var popup = i.Field<DialogBase>("m_removeFriendPopup");
                    var accessible = popup != null ? AccessibleDialog.For(popup) : null;
                    if (accessible != null)
                    {
                        AccessibilityMgr.HideUI(accessible);
                    }
                    Friends(i)?.RereadRemoveFriendsList();
                }
            });
        }

        private static int Count(System.Collections.ICollection list) => list?.Count ?? 0;

        // The shop (Classic/Shop), driven by build 54's calls in Shop, ProductPageContainer, ProductPage,
        // StoreQuantityPrompt and StorePurchaseAuth. Build 54's purchase safety is kept in its own code: only products
        // priced in gold, Runestones or Arcane Orbs are listed, and a purchase only starts when the balance covers it.
        internal static void RegisterShop()
        {
            After("shop-open", (i, a, r) =>
            {
                if (i is Shop shop && shop.IsOpen() && !Shop.DontFullyOpenShop && AccessibilityUtils.CanSeeShop())
                {
                    shop.StartCoroutine(AccessibleShop.Get().Attach(shop).OnShopOpened());
                }
            });
            After("shop-page-opened", (i, a, r) => AccessibleShop.Get().m_productPageOpened = true);
            After("shop-tab-changed", (i, a, r) =>
            {
                if (i is Shop shop)
                {
                    shop.StartCoroutine(AccessibleShop.Get().Attach(shop).A11yOnTabChanged((int)a[0], (int)a[1]));
                }
            });
            After("shop-container-open", (i, a, r) => AccessibleProductPageContainer.For(i as ProductPageContainer)?.OnOpenProductPage());
            Before("shop-container-close", (i, a) =>
            {
                bool regenerate = AccessibleProductPageContainer.s_regenerateOnClose;
                AccessibleProductPageContainer.s_regenerateOnClose = false;
                AccessibleProductPageContainer.For(i as ProductPageContainer)?.HideThis(regenerate);
            });
            Before("shop-container-destroy", (i, a) => AccessibleProductPageContainer.For(i as ProductPageContainer)?.HideThis());
            After("shop-container-shop-closed", (i, a, r) => AccessibleProductPageContainer.For(i as ProductPageContainer)?.HideThis());
            After("shop-page-ready", (i, a, r) => AccessibleProductPageContainer.For(i as ProductPageContainer)?.ReadProductPage());
            After("shop-quantity", (i, a, r) => AccessibleProductPage.For(i as ProductPage)?.RereadVariantMenu());
            After("shop-quantity-cancel", (i, a, r) => AccessibleProductPage.For(Shop.Get()?.ProductPageController?.CurrentProductPage)?.RereadVariantMenu());
            After("shop-quantity-shown", (i, a, r) =>
            {
                AccessibilityMgr.AllowTextInput();
                AccessibilityMgr.Output(null, i.Field<UberText>("m_instructionText")?.Text);
            });
            // Build 54's "quick hack while the input field is not accessible": say what was typed
            After("shop-quantity-typed", (i, a, r) => AccessibilityMgr.Output(null, a[0] as string));
            After("shop-auth-shown", (i, a, r) =>
            {
                if (i is StorePurchaseAuth auth)
                {
                    AccessibleStorePurchaseAuth.Get().Attach(auth).ReadPopup();
                }
            });
            Before("shop-auth-hidden", (i, a) =>
            {
                if (i is StorePurchaseAuth auth)
                {
                    AccessibleStorePurchaseAuth.Get().Attach(auth).HideThis();
                }
            });
            After("shop-auth-success", (i, a, r) =>
            {
                if (i is StorePurchaseAuth auth)
                {
                    AccessibleStorePurchaseAuth.Get().Attach(auth).ReadPurchaseSuccess();
                }
            });
            After("shop-auth-failure", (i, a, r) =>
            {
                if (i is StorePurchaseAuth auth)
                {
                    AccessibleStorePurchaseAuth.Get().Attach(auth).ReadPurchaseFailure();
                }
            });
        }

        // SeasonEndDialog: build 54 read it as it moved to each page
        internal static void RegisterSeasonEnd()
        {
            foreach (var id in new[] { "season-star", "season-reduced", "season-chest-reminder", "season-cardback-reminder", "season-welcome" })
            {
                After(id, (i, a, r) => AccessibleDialog.Safely(i as DialogBase, () => (AccessibleDialog.For(i as DialogBase) as AccessibleSeasonEndDialog)?.Read()));
            }
            // MedalAnimationFinished: build 54 read only the reward chest page here; the other pages it moves to are read
            // by their own hooks above, so it's read only when the page changed and hasn't been read
            After("season-medal-done", (i, a, r) => AccessibleDialog.Safely(i as DialogBase, () =>
            {
                var accessible = AccessibleDialog.For(i as DialogBase) as AccessibleSeasonEndDialog;
                var mode = (i as SeasonEndDialog)?.Field<object>("m_currentMode")?.ToString();
                if (accessible != null && mode != accessible.LastReadMode)
                {
                    accessible.Read();
                }
            }));
        }

        // The season popup's first page is shown from a coroutine (ShowWhenReady): read once it's shown
        internal static void WatchSeasonEnd()
        {
            var dialog = DialogManager.Get()?.Field<DialogBase>("m_currentDialog") as SeasonEndDialog;
            if (dialog == null || !dialog.IsShown())
            {
                return;
            }
            var accessible = AccessibleDialog.For(dialog) as AccessibleSeasonEndDialog;
            // Build 54 read the first page as the dialog appeared (the end of ShowWhenReady), "Rank earned" included:
            // its OK button is what moves on to the medal animation, so without it Enter did nothing and the dialog
            // blocked the menus (player, 1 December 2026: "the rewards for the season change menu didn't pop up")
            var mode = dialog.Field<object>("m_currentMode")?.ToString();
            if (accessible != null && accessible.LastReadMode == null)
            {
                ModLog.Info($"[MacDiag] season end dialog shown, page {mode}");
                AccessibleDialog.Safely(dialog, accessible.Read);
            }
        }

        private static readonly MethodInfo s_onPageChanged = typeof(AccessibleCollectionManager).GetMethod("OnPageChanged", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        // CollectionManagerDisplay.CollectionPageContentsChanged<TCollectible>: the page's cards, once their actors exist
        private static void OnPageChanged(object display, object collectibles)
        {
            if (!(collectibles is ICollection collection) || collection.Count == 0 || s_onPageChanged == null)
            {
                return;
            }
            Type element = null;
            foreach (var iface in collectibles.GetType().GetInterfaces())
            {
                if (iface.IsGenericType && iface.GetGenericTypeDefinition() == typeof(ICollection<>))
                {
                    element = iface.GetGenericArguments()[0];
                    break;
                }
            }
            if (element == null)
            {
                return;
            }
            var pageManager = display.Field<CollectiblePageManager>("m_pageManager");
            var actors = display.Field<List<CollectionCardActors>>("m_cardActors");
            s_onPageChanged.MakeGenericMethod(element).Invoke(CM, new object[] { pageManager.CurrentPageNum, collectibles, actors });
        }

        private static CraftingUI s_craftUI;
        private static bool s_craftAnimSeen;

        // Every frame: the ends of the coroutines build 54 called into
        private static BaconCollectionDisplay s_baconDisplay;

        internal static void Frame()
        {
            // The Battlegrounds collection is ready to read: build 54 set up its menu at the end of WaitUntilReady
            if (!ReferenceEquals(s_baconDisplay, null))
            {
                if (s_baconDisplay == null)
                {
                    s_baconDisplay = null;
                }
                else if (s_baconDisplay.IsReady())
                {
                    s_baconDisplay = null;
                    Guard("battlegrounds collection ready", CM.OnCollectibleDisplayReady);
                }
            }
            bool animating = s_craftUI != null && s_craftUI.Field<bool>("m_isAnimating");
            if (s_craftAnimating && animating)
            {
                s_craftAnimSeen = true;
            }
            if (s_craftAnimating && s_craftAnimSeen && !animating)
            {
                s_craftAnimating = false;
                s_craftAnimSeen = false;
                Guard("craft anim done", () =>
                {
                    if (s_craftAnimIsCreate)
                    {
                        CM.OnCreateAnimDone();
                    }
                    else
                    {
                        CM.OnDisenchantAnimDone();
                    }
                });
            }
            // CollectionDeckTray.AutoAddCardsWithTiming (a coroutine) ends with OnFinishAutoAddCardsWithTiming
            var tray = CollectionDeckTray.Get();
            bool adding = tray != null && tray.Field<bool>("m_isAutoAddingCardsWithTiming");
            if (s_autoAdding && !adding)
            {
                Guard("auto add done", CM.OnFinishAutoAddCardsWithTiming);
            }
            s_autoAdding = adding;
        }
    }
}
