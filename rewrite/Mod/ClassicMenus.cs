using System;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using Assets;
using UnityEngine;

namespace HearthstoneAccess
{
    // Build 54's menus, driven the way build 54's game edits drove them: each call it inserted into a game method is
    // an install-time hook here (menu-* in hooks.txt); calls it made inside the game's coroutines and jobs are
    // detected each frame (Frame). The screens are build 54's own code (Classic/Menus).
    internal static class ClassicMenus
    {
        internal static readonly string[] Required =
        {
            "menu-hub-opened", "menu-pack-count", "menu-game-modes", "menu-adventure-scene",
            "menu-adventure-chooser", "menu-practice-shown", "menu-deck-pages", "menu-deck-selected",
            "menu-deck-picker-start", "menu-format-popup", "menu-format-popup-rotation", "menu-intro-done-enter",
            "menu-intro-done-ranked", "menu-intro-done-stars", "menu-format-popup-closed", "menu-game-menu-shown",
            "menu-game-menu-hidden", "menu-options-shown", "menu-options-hidden", "menu-sound-options-shown",
            "menu-sound-options-hidden", "menu-options-transition", "dialog-hide", "dialog-alert-shown",
            "dialog-alert-buttons", "dialog-basic-shown", "notify-popup-text", "notify-quote-silent",
            "quest-popup-init", "quest-popup-shown", "quest-popup-hide", "quest-popup-destroy", "quest-toast-init",
            "quest-toast-shown", "achievement-toast-shown", "message-list", "message-closed", "journal-shown",
            "journal-destroyed", "journal-tab-selected", "journal-quest-abandon", "journal-quest-granted",
            "journal-reward-ack", "journal-achievement-claim", "journal-reward-hidden", "journal-guide-destroyed",
            "dialog-shown-FriendlyChallengeDialog",
            "dialog-shown-CompletedQuestsUpdatedPopup",
            "dialog-shown-RankedIntroPopup",
            "dialog-shown-RankedBonusStarsPopup",
            "dialog-shown-SetRotationRotatedBoostersPopup",
            "dialog-shown-OutstandingDraftTicketDialog",
            "dialog-shown-DeckArchetypesIntroPopup",
            "dialog-shown-BattlegroundsSuggestDialog",
            "dialog-shown-BattlegroundsInviteDialog",
            "dialog-shown-PrivacyFeaturesPopup",

        };

        private static bool s_ready;
        private static bool s_transitioningToOptions;
        private static SceneMgr.Mode s_screenScene = SceneMgr.Mode.INVALID;
        private static AccessibleScreen s_lastScreen;

        // True when the menus run on build 54's code (all their hooks are in the game file)
        internal static bool Ready => s_ready;

        internal static bool AllInstalled(out string missing)
        {
            var list = new List<string>();
            foreach (var id in Required)
            {
                if (!Hooks.IsInstalled(id))
                {
                    list.Add(id);
                }
            }
            missing = string.Join(", ", list.ToArray());
            return list.Count == 0;
        }

        internal static void Initialize()
        {
            // Each part is set up on its own, so one that fails (logged) can't stop the others
            Guard("set up Register", Register);
            Guard("set up ClassicCollection.Register", ClassicCollection.Register);
            Guard("set up ClassicCollection.RegisterPacks", ClassicCollection.RegisterPacks);
            Guard("set up ClassicCollection.RegisterFriends", ClassicCollection.RegisterFriends);
            Guard("set up ClassicCollection.RegisterShop", ClassicCollection.RegisterShop);
            Guard("set up ClassicCollection.RegisterSeasonEnd", ClassicCollection.RegisterSeasonEnd);
            Guard("set up ClassicArena.Register", ClassicArena.Register);
            Guard("set up ClassicAdventure.Register", ClassicAdventure.Register);
            Guard("set up ClassicBrawl.Register", ClassicBrawl.Register);
            Guard("set up ClassicGaps.Register", ClassicGaps.Register);
            Guard("set up ClassicTutorial.Register", ClassicTutorial.Register);
            Guard("set up ClassicMercenaries.Register", ClassicMercenaries.Register);
            Guard("set up ClassicEndScreen.Register", ClassicEndScreen.Register);
            Guard("set up ClassicBattlegrounds.Register", ClassicBattlegrounds.Register);
            Guard("set up ClassicPopups.Register", ClassicPopups.Register);
            Guard("set up ClassicDrops.Register", ClassicDrops.Register);
            Guard("set up PopupData.Register", PopupData.Register);
            Guard("set up MenuData.Register", MenuData.Register);
            s_ready = true;
            ModLog.Info("classic: menus ready");
        }

        private static void Guard(string what, Action action)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"classic menu {what} failed: {e}");
            }
            ClassicHooks.LogIfSlow("menu " + what, start);
        }

        private static readonly MethodInfo s_updateTextInput = ClassicGame.FindMethod(typeof(UniversalInputManager), "UpdateTextInput", 0);

        // Build 54's UniversalInputManager.UpdateInput: text boxes first, then the mod has the keys and the game's
        // own shortcuts don't run. Off while one of the rewrite's own screens (a game dialog's general reader, the
        // fallback deck list) is up, except the F5 list and the general reader on a game popup (SwallowGameKeys):
        // those keep the game's shortcuts off too, so Escape there doesn't also go back in the game.
        private static bool OnUpdateInput(object instance)
        {
            bool rewriteKeys = ClassicHooks.SwallowGameKeys;
            if ((!ClassicHooks.KeysToClassic && !rewriteKeys) || !AccessibilityMgr.IsAccessibilityEnabled())
            {
                return false;
            }
            if (s_updateTextInput != null && (bool)s_updateTextInput.Invoke(instance, null))
            {
                // A game text box has the keys: the mod's keys stay off, but it still speaks what you type there
                Guard("text box", () => AccessibilityMgr.HandleTextBoxFrame());
                return true;
            }
            if (rewriteKeys)
            {
                return true; // the rewrite screen reads the keys itself (AccessBehaviour)
            }
            Guard("keys", AccessibilityMgr.HandleKeyboardInput);
            return true;
        }

        // Used for matches too, so registered with the match code (ClassicHooks.Initialize)
        internal static void RegisterKeyboard()
        {
            Hooks.Prefix("classic-keyboard", (instance, args) => OnUpdateInput(instance));
        }

        private static void Register()
        {
            // Hub.Job_Initialize: OnHubOpened right after the hub registers its listeners, when connected
            Hooks.Postfix("menu-hub-opened", (instance, args, result) =>
            {
                if (Box.Get() != null && Network.ShouldBeConnectedToAurora())
                {
                    Guard("hub", () => AccessibleHub.Get().OnHubOpened());
                }
            });
            Hooks.Postfix("menu-pack-count", (instance, args, result) => MenuGameExtensions.s_numPacks = (int)args[0]);

            Hooks.Postfix("menu-game-modes", (instance, args, result) =>
            {
                var display = instance as GameModeDisplay;
                var model = display != null ? display.GetGameModeSceneDataModel() : null;
                if (model != null)
                {
                    Guard("game modes", () => AccessibleGameModeScene.Get().OnDisplayReady(model));
                }
            });

            Hooks.Postfix("menu-adventure-scene", (instance, args, result) =>
            {
                s_lastSubScene = AdventureData.Adventuresubscene.INVALID;
                Guard("adventure scene", () => AccessibleAdventureScene.Get().OnAdventureSceneShown());
            });
            Hooks.Postfix("menu-adventure-chooser", (instance, args, result) =>
            {
                if (instance is AdventureChooserTray tray)
                {
                    Guard("adventure chooser", () => AccessibleAdventureScene.Get().OnAdventureChooserTrayAwake(tray));
                }
            });
            Hooks.Postfix("menu-practice-shown", (instance, args, result) =>
            {
                var buttons = instance.Field<List<PracticeAIButton>>("m_practiceAIButtons");
                Guard("practice opponents", () => AccessibleAdventureScene.Get().OnPracticePickerTrayDisplayShown(buttons));
            });

            Hooks.Postfix("menu-deck-pages", (instance, args, result) =>
            {
                if (instance is DeckPickerTrayDisplay tray)
                {
                    AccessibleDeckPickerTray.Get().Attach(tray);
                    Guard("deck pages", () => AccessibleDeckPickerTray.Get().OnSetupDeckPages());
                }
            });
            Hooks.Postfix("menu-deck-selected", (instance, args, result) =>
            {
                if (instance is DeckPickerTrayDisplay tray && result is bool selected && selected)
                {
                    AccessibleDeckPickerTray.Get().Attach(tray);
                    Guard("deck selected", () => AccessibleDeckPickerTray.Get().OnSelectedDeck(args[0] as CollectionDeckBoxVisual));
                }
            });
            // DeckPickerTrayDisplay.ShowIntroPopupsIfNeeded_Routine ended with build 54's ReadPickerTrayDisplay (it reads
            // the class list when the tray is for choosing a hero: Tavern Brawls that pick a class, a new deck). The
            // routine's last step is always one of these three methods, and nothing else calls them
            Action<object, object[], object> introDone = (instance, args, result) =>
            {
                if (instance is DeckPickerTrayDisplay tray)
                {
                    AccessibleDeckPickerTray.Get().Attach(tray);
                    Guard("deck picker intro", AccessibleDeckPickerTray.Get().ReadPickerTrayDisplay);
                }
            };
            Hooks.Postfix("menu-intro-done-enter", introDone);
            Hooks.Postfix("menu-intro-done-ranked", introDone);
            Hooks.Postfix("menu-intro-done-stars", introDone);
            // AbsDeckPickerTrayDisplay.FireFormatTypePickerClosedEvent: build 54 closed the format picker's menu there (after
            // a format is chosen, or the picker is dismissed), so the keys go back to the deck picker
            Hooks.Prefix("menu-format-popup-closed", (instance, args) =>
            {
                Guard("format popup closed", AccessibleFormatTypePickerPopup.Hide);
                return false;
            });
            Hooks.Postfix("menu-deck-picker-start", (instance, args, result) => Guard("format popup", AccessibleFormatTypePickerPopup.Hide));
            Action<object> formatPopup = instance =>
            {
                var widget = instance.Field<Hearthstone.UI.WidgetInstance>("m_formatTypePickerWidget");
                Guard("format popup", () => AccessibleFormatTypePickerPopup.Show(widget));
            };
            // GameMenu.Show / Hide (Escape). Show returns early, without showing, when it closes the options menu instead
            Hooks.Postfix("menu-game-menu-shown", (instance, args, result) =>
            {
                if (instance is GameMenu menu && menu.IsShown() && !s_transitioningToOptions)
                {
                    Guard("game menu", () => AccessibleGameMenu.Get().OnShown(menu));
                }
            });
            Hooks.Postfix("menu-game-menu-hidden", (instance, args, result) =>
            {
                // GameMenuBase.TransitioningToOptionsMenu (build 54): the game menu keeps the focus until the options
                // menu's popup takes it, so the screen under it isn't read in between
                if (!s_transitioningToOptions)
                {
                    Guard("game menu hidden", AccessibleGameMenu.Get().OnHidden);
                }
            });
            Hooks.Prefix("menu-options-transition", (instance, args) =>
            {
                s_transitioningToOptions = true;
                return false;
            });
            Hooks.Postfix("menu-options-transition", (instance, args, result) => s_transitioningToOptions = false);
            Hooks.Postfix("menu-options-shown", (instance, args, result) =>
            {
                if (instance is OptionsMenu menu)
                {
                    // The game menu (still focused through the transition) hands over to the options menu
                    AccessibilityMgr.HideUI(AccessibleGameMenu.Get());
                    Guard("options menu", () => AccessibleOptionsMenu.Get().OnShown(menu));
                }
            });
            Hooks.Prefix("menu-options-hidden", (instance, args) =>
            {
                Guard("options menu hidden", AccessibleOptionsMenu.Get().OnHidden);
                return false;
            });
            Hooks.Postfix("menu-sound-options-shown", (instance, args, result) =>
            {
                if (instance is SoundOptionsMenu menu)
                {
                    Guard("sound options", () => AccessibleSoundOptionsMenu.Get().OnShown(menu));
                }
            });
            Hooks.Prefix("menu-sound-options-hidden", (instance, args) =>
            {
                Guard("sound options hidden", AccessibleSoundOptionsMenu.Get().OnHidden);
                return false;
            });
            // NotificationManager (build 54's AccessibleNotificationMgr calls): popup text and quotes without sound
            // are read; quotes with sound aren't, as in build 54 (you hear them)
            Hooks.Postfix("notify-popup-text", (instance, args, result) =>
            {
                if (result is Notification notification && notification != null && !ClassicTutorial.SilencesPopups)
                {
                    Guard("tutorial popup", () => AccessibleBattlegroundsTutorial.OnPopup(notification));
                    Guard("popup text", () => AccessibleNotificationMgr.OnCreateNotificationWithoutSound(notification));
                }
            });
            Hooks.Postfix("notify-quote-silent", (instance, args, result) =>
            {
                var quote = instance.Field<Notification>("m_quote");
                if (quote != null)
                {
                    Guard("quote", () => AccessibleNotificationMgr.OnCreateNotificationWithoutSound(quote));
                }
            });

            // Quests popup, toasts and the game's news messages (Classic/Menus/AccessibleQuestPopups.cs)
            Hooks.Prefix("quest-popup-init", (instance, args) =>
            {
                if (instance is Hearthstone.Progression.QuestNotificationPopup popup)
                {
                    Guard("quest popup", () => AccessibleQuestNotificationPopup.For(popup).OnInitialize(args[0] as Hearthstone.DataModels.QuestListDataModel));
                }
                return false;
            });
            Hooks.Postfix("quest-popup-shown", (instance, args, result) =>
            {
                if (instance is Hearthstone.Progression.QuestNotificationPopup popup)
                {
                    Guard("quest popup", AccessibleQuestNotificationPopup.For(popup).ReadPopup);
                }
            });
            Func<object, object[], bool> questHidden = (instance, args) =>
            {
                if (instance is Hearthstone.Progression.QuestNotificationPopup popup)
                {
                    Guard("quest popup hidden", AccessibleQuestNotificationPopup.For(popup).OnHidden);
                }
                return false;
            };
            Hooks.Prefix("quest-popup-hide", questHidden);
            Hooks.Prefix("quest-popup-destroy", questHidden);
            Hooks.Postfix("quest-toast-init", (instance, args, result) =>
            {
                if (instance is Hearthstone.Progression.QuestProgressToast toast)
                {
                    AccessibleToasts.OnQuestToastInitialized(toast, args[0] as Hearthstone.DataModels.QuestDataModel);
                }
            });
            Hooks.Postfix("quest-toast-shown", (instance, args, result) =>
            {
                if (instance is Hearthstone.Progression.QuestProgressToast toast)
                {
                    Guard("quest toast", () => AccessibleToasts.ReadQuestToast(toast));
                }
            });
            Hooks.Postfix("achievement-toast-shown", (instance, args, result) =>
            {
                if (instance is Hearthstone.Progression.AchievementToast toast)
                {
                    Guard("achievement toast", () => AccessibleToasts.ReadAchievementToast(toast));
                }
            });
            Hooks.Postfix("message-list", (instance, args, result) =>
            {
                if (instance is Hearthstone.InGameMessage.UI.MessageModal modal && args[0] is List<Hearthstone.InGameMessage.UI.MessageUIData> messages && messages.Count > 0)
                {
                    Guard("messages", () => AccessibleMessagePopup.Get().ReadMessages(modal, messages));
                }
            });
            // First thing, as build 54 did: the game then runs its closed callbacks, which can show the next message
            Hooks.Prefix("message-closed", (instance, args) =>
            {
                Guard("messages closed", AccessibleMessagePopup.Get().OnClosed);
                return false;
            });

            RegisterJournal();

            // Dialogs (Classic/Dialogs): DialogBase.Hide gives the focus back; each ported type reads itself when shown
            Hooks.Prefix("dialog-hide", (instance, args) =>
            {
                Guard("dialog hidden", () => AccessibleDialog.OnHide(instance as DialogBase));
                return false;
            });
            Hooks.Postfix("dialog-alert-shown", (instance, args, result) =>
            {
                if (AccessibleDialog.For(instance as DialogBase) is AccessibleAlertPopup popup)
                {
                    Guard("alert", () => PopupData.AlertShown((AlertPopup)instance, () => AccessibleDialog.Safely(instance as DialogBase, popup.ReadPopup)));
                }
            });
            Hooks.Postfix("dialog-alert-buttons", (instance, args, result) =>
            {
                if (AccessibleDialog.For(instance as DialogBase) is AccessibleAlertPopup popup)
                {
                    Guard("alert buttons", () => PopupData.AlertButtons((AlertPopup)instance, () => AccessibleDialog.Safely(instance as DialogBase, popup.ReadPopupOptions)));
                }
            });
            foreach (var id in new[] { "dialog-shown-FriendlyChallengeDialog", "dialog-shown-CompletedQuestsUpdatedPopup", "dialog-shown-RankedIntroPopup", "dialog-shown-RankedBonusStarsPopup", "dialog-shown-SetRotationRotatedBoostersPopup", "dialog-shown-OutstandingDraftTicketDialog", "dialog-shown-DeckArchetypesIntroPopup", "dialog-shown-BattlegroundsSuggestDialog", "dialog-shown-BattlegroundsInviteDialog", "dialog-shown-PrivacyFeaturesPopup" })
            {
                Hooks.Postfix(id, (instance, args, result) => Guard(id, () => DialogData.Shown(instance as DialogBase, () => AccessibleDialog.OnShown(instance as DialogBase))));
            }
            Hooks.Postfix("dialog-basic-shown", (instance, args, result) =>
            {
                if (AccessibleDialog.For(instance as DialogBase) is AccessibleBasicPopup popup)
                {
                    Guard("popup", () => AccessibleDialog.Safely(instance as DialogBase, popup.ReadBasicPopup));
                }
            });
            Hooks.Postfix("menu-format-popup", (instance, args, result) => formatPopup(instance));
            Hooks.Postfix("menu-format-popup-rotation", (instance, args, result) => formatPopup(instance));
        }

        // The Journal (Classic/Menus/AccessibleJournal.cs, build 54's own), driven by its calls in JournalPopup,
        // JournalTrayDisplay, QuestTile, RewardTrack, AchievementCell, Reward and TavernGuideTabDisplay
        private static Hearthstone.Progression.JournalTrayDisplay s_journalTray;
        private static bool s_journalTabDelayed;
        private static int s_tabBefore = -1;
        private static bool s_questGrantWillRead;

        private static void RegisterJournal()
        {
            // JournalPopup.Show: OnJournalOpened when the widget is done changing states (build 54 did it in the
            // game's own listener, registered just before this one)
            Hooks.Postfix("journal-shown", (instance, args, result) =>
            {
                var popup = instance as Hearthstone.Progression.JournalPopup;
                var widget = popup != null ? popup.Field<Hearthstone.UI.Widget>("m_widget") : null;
                if (widget == null)
                {
                    return;
                }
                widget.RegisterDoneChangingStatesListener(_ => Guard("journal opened", () =>
                {
                    var meta = popup.Field<Hearthstone.DataModels.JournalMetaDataModel>("m_journalMetaDatamodel");
                    var track = popup.Field<Assets.Global.RewardTrackType>("m_rewardTrackType");
                    bool apprentice = meta != null && (meta.IsApprenticeTrackActive || meta.IsTavernGuideActive);
                    AccessibleJournal.Get().OnJournalOpened(widget, apprentice ? Assets.Global.RewardTrackType.APPRENTICE : track);
                }), null, callImmediatelyIfSet: true, doOnce: true);
            });
            Hooks.Postfix("journal-destroyed", (instance, args, result) => Guard("journal closed", AccessibleJournal.Get().OnJournalClosed));

            // JournalTrayDisplay: OnTabChanged when the same tab is chosen again (straight away) or when the delayed
            // show finishes (DelayShowWhileJournalOpening, detected in Frame)
            Hooks.Prefix("journal-tab-selected", (instance, args) =>
            {
                s_journalTray = instance as Hearthstone.Progression.JournalTrayDisplay;
                s_tabBefore = s_journalTray?.Field<Hearthstone.DataModels.JournalMetaDataModel>("m_journalMetaDatamodel")?.TabIndex ?? -1;
                return false;
            });
            Hooks.Postfix("journal-tab-selected", (instance, args, result) =>
            {
                var tray = instance as Hearthstone.Progression.JournalTrayDisplay;
                var meta = tray?.Field<Hearthstone.DataModels.JournalMetaDataModel>("m_journalMetaDatamodel");
                if (tray == null || meta == null || meta.DoneChangingTabs)
                {
                    return; // the game didn't take the click
                }
                if (meta.TabIndex == s_tabBefore && !tray.Field<bool>("m_simulateFirstTransition"))
                {
                    Guard("journal tab", () => tray.StartCoroutine(AccessibleJournal.Get().OnTabChanged(meta)));
                }
                else
                {
                    s_journalTabDelayed = true;
                }
            });

            Hooks.Postfix("journal-quest-abandon", (instance, args, result) =>
            {
                if (args[0] is AlertPopup.Response response && response == AlertPopup.Response.CANCEL)
                {
                    Guard("abandon cancelled", AccessibleJournal.Get().OnQuestAbandonCancel);
                }
                else if (instance is Hearthstone.Progression.QuestTile tile && tile.Field<bool>("m_isRerollAnimPlaying"))
                {
                    Guard("quest abandoned", () => AccessibleJournal.Get().OnQuestAbandoned(tile));
                }
            });
            Hooks.Prefix("journal-quest-granted", (instance, args) =>
            {
                s_questGrantWillRead = instance is Hearthstone.Progression.QuestTile tile && !tile.Field<bool>("m_isRerollPending")
                    && !tile.Field<bool>("m_isRerollAnimPlaying") && tile.Field<bool>("m_wasRerollSuccessful");
                return false;
            });
            Hooks.Postfix("journal-quest-granted", (instance, args, result) =>
            {
                if (s_questGrantWillRead && instance is Hearthstone.Progression.QuestTile tile)
                {
                    s_questGrantWillRead = false;
                    Guard("quest rerolled", () => AccessibleJournal.Get().OnQuestRerolled(tile));
                }
            });
            Hooks.Postfix("journal-reward-ack", (instance, args, result) =>
            {
                if (result is bool acked && acked)
                {
                    Guard("reward acked", () => AccessibleJournal.Get().OnTrackRewardAckd((int)args[0], (int)args[1], (PegasusShared.RewardTrackPaidType)args[2]));
                }
            });
            Hooks.Postfix("journal-achievement-claim", (instance, args, result) =>
            {
                var widget = instance.Field<Hearthstone.UI.Widget>("m_widget");
                if (Network.IsLoggedIn() && widget != null && widget.GetDataModel<Hearthstone.DataModels.AchievementDataModel>() != null)
                {
                    Guard("achievement claimed", AccessibleJournal.Get().OnAchievementClaimed);
                }
            });
            Hooks.Postfix("journal-reward-hidden", (instance, args, result) => Guard("reward hidden", () =>
            {
                // Build 54 also closed the reward (Reward.OnHide)
                var popup = AccessibleRewardPopup.Existing(instance as Reward);
                if (popup != null)
                {
                    AccessibilityMgr.HideUI(popup);
                }
                AccessibleJournal.Get().OnTrackRewardAckd(0, 0, PegasusShared.RewardTrackPaidType.RTPT_FREE);
            }));
            Hooks.Prefix("journal-guide-destroyed", (instance, args) =>
            {
                Guard("tavern guide closed", () => AccessibilityMgr.HideUI(AccessibleTavernGuide.Get()));
                return false;
            });
        }

        private static void WatchJournalTab()
        {
            if (!s_journalTabDelayed || s_journalTray == null)
            {
                return;
            }
            var meta = s_journalTray.Field<Hearthstone.DataModels.JournalMetaDataModel>("m_journalMetaDatamodel");
            if (meta != null && meta.DoneChangingTabs && s_journalTray.Field<UnityEngine.Coroutine>("m_showDelayCoroutine") == null)
            {
                s_journalTabDelayed = false;
                s_journalTray.StartCoroutine(AccessibleJournal.Get().OnTabChanged(meta));
            }
        }

        // The Hearthstone Access app asks for Hearthstone to close (to install an update chosen in the mod options) with
        // a file in the Accessibility folder; the game closes its own way. Checked once a second. A request older than
        // two minutes is left over (the app stops the game itself by then) and is only removed.
        private static float s_nextQuitCheck;
        private static bool s_quitRequested;

        private static void WatchQuitRequest()
        {
            if (Time.realtimeSinceStartup < s_nextQuitCheck)
            {
                return;
            }
            s_nextQuitCheck = Time.realtimeSinceStartup + 1f;
            var request = System.IO.Path.Combine(System.IO.Path.Combine(MacSpeech.GetHearthstoneRoot(), "Accessibility"), ".quit-game-request");
            if (!System.IO.File.Exists(request))
            {
                return;
            }
            var age = DateTime.UtcNow - System.IO.File.GetLastWriteTimeUtc(request);
            // (On Windows the app that leaves it runs as administrator: if it can't be removed, close anyway, once)
            try { System.IO.File.Delete(request); } catch (Exception) { }
            if (s_quitRequested)
            {
                return;
            }
            if (age > TimeSpan.FromMinutes(2))
            {
                return;
            }
            ModLog.Info("the Hearthstone Access app asked to close Hearthstone (to install an update)");
            s_quitRequested = true;
            Hearthstone.HearthstoneApplication.Get().Exit();
        }

        private static AdventureData.Adventuresubscene s_lastSubScene = AdventureData.Adventuresubscene.INVALID;
        private static bool s_wasLoading;

        // Every frame
        internal static void Frame()
        {
            if (s_ready)
            {
                Guard("adventure watch", WatchAdventureScene);
                Guard("dialog watch", AccessibleDialog.PruneHidden);
                Guard("journal watch", WatchJournalTab);
                Guard("collection watch", ClassicCollection.Frame);
                Guard("season watch", ClassicCollection.WatchSeasonEnd);
                Guard("mercenaries dialogs", MercenariesDialogWatch.Frame);
                Guard("silent popup watch", SilentPopupWatch.Frame);
                Guard("store popup", AccessibleStore.Frame);
                Guard("card back preview", AccessibleCardBackInfoManager.Frame);
                Guard("shop focus", AccessibleShop.Frame);
                Guard("currency conversion page", AccessibleCurrencyConversionPage.Frame);
                Guard("arena watch", ClassicArena.Frame);
                Guard("adventure book watch", ClassicAdventure.Frame);
                Guard("quit request", WatchQuitRequest);
                Guard("brawl watch", ClassicBrawl.Frame);
                Guard("mercenaries watch", ClassicMercenaries.Frame);
                Guard("black market watch", AccessibleBlackMarket.Frame);
                Guard("battlegrounds watch", ClassicBattlegrounds.Frame);
            }
            TrackScreenScene();
        }

        // AdventureScene.LoadSubScene's load callbacks (build 54's DoneLoading): when a sub-scene finishes loading
        private static void WatchAdventureScene()
        {
            var scene = AdventureScene.Get();
            if (scene == null)
            {
                s_wasLoading = false;
                return;
            }
            bool loading = scene.Field<bool>("m_isLoading");
            var subscene = AdventureConfig.Get() != null ? AdventureConfig.Get().CurrentSubScene : AdventureData.Adventuresubscene.INVALID;
            if (!loading && (s_wasLoading || subscene != s_lastSubScene) && subscene != AdventureData.Adventuresubscene.INVALID)
            {
                s_lastSubScene = subscene;
                if (subscene == AdventureData.Adventuresubscene.CHOOSER)
                {
                    CollectAdventures();
                }
                AccessibleAdventureScene.Get().OnSubSceneLoaded(subscene);
            }
            s_wasLoading = loading;
        }

        // AdventureChooserTray.InitTrayWhenReady's calls: the adventures the chooser shows buttons for
        private static void CollectAdventures()
        {
            var adventureScene = AccessibleAdventureScene.Get();
            adventureScene.ClearAdventureButtons();
            var defs = AdventureScene.Get().GetSortedAdventureDefs();
            if (defs == null)
            {
                return;
            }
            foreach (var def in defs)
            {
                if (AdventureConfig.ShouldDisplayAdventure(def.GetAdventureId()) && !def.IsNestedUnderAnotherAdventureOnChooserScreen)
                {
                    adventureScene.AddAdventureButton(def);
                }
            }
        }

        // A screen belongs to the scene it was set in; one left over from a scene that has gone is cleared so its
        // keys don't act on objects that no longer exist (build 54 replaced it as each scene opened)
        private static void TrackScreenScene()
        {
            var mgr = SceneMgr.Get();
            if (mgr == null)
            {
                return;
            }
            var screen = AccessibilityMgr.CurrentScreen;
            bool transitioning = mgr.IsTransitioning();
            if (screen != s_lastScreen)
            {
                // A screen set while a scene is loading belongs to the scene being loaded: decided once it has
                s_lastScreen = screen;
                s_screenScene = transitioning ? SceneMgr.Mode.INVALID : mgr.GetMode();
            }
            if (transitioning)
            {
                return;
            }
            if (s_screenScene == SceneMgr.Mode.INVALID)
            {
                s_screenScene = mgr.GetMode();
            }
            if (screen != null && mgr.GetMode() != s_screenScene)
            {
                AccessibilityMgr.ClearScreen(screen);
                s_lastScreen = null;
            }
        }
    }
}
