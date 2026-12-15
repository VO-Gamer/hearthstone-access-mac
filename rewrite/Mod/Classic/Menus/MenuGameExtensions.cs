using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Hearthstone.Core.Streaming;
using Hearthstone.DataModels;
using Hearthstone.Streaming;
using Hearthstone.UI;

// What build 54 added to (or made internal in) the game's menu classes, as extensions over the clean game. Each
// member says which build 54 edit it stands for; names the menus read by reflection are listed in classic-names.txt.
namespace Accessibility
{
    internal static class MenuGameExtensions
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Dictionary<string, MethodInfo> s_methods = new Dictionary<string, MethodInfo>();

        // A private game method, by name and parameter count
        internal static object Call(object target, string name, params object[] args)
        {
            var type = target.GetType();
            var key = type.FullName + "." + name + "/" + args.Length;
            if (!s_methods.TryGetValue(key, out var method))
            {
                for (var t = type; t != null && method == null; t = t.BaseType)
                {
                    foreach (var m in t.GetMethods(All | BindingFlags.DeclaredOnly))
                    {
                        if (m.Name == name && m.GetParameters().Length == args.Length)
                        {
                            method = m;
                            break;
                        }
                    }
                }
                s_methods[key] = method;
                if (method == null)
                {
                    HearthstoneAccess.ModLog.Error($"classic: method {type.Name}.{name} ({args.Length} arguments) not found");
                }
            }
            return method?.Invoke(target, args);
        }

        // VisualsFormatTypeExtensions.GetCurrentVisualsFormatType (the class is internal to the game)
        private static MethodInfo s_currentVisualsFormat;

        internal static VisualsFormatType CurrentVisualsFormatType()
        {
            if (s_currentVisualsFormat == null)
            {
                s_currentVisualsFormat = typeof(GameState).Assembly.GetType("VisualsFormatTypeExtensions")?.GetMethod("GetCurrentVisualsFormatType", All);
            }
            return s_currentVisualsFormat != null ? (VisualsFormatType)s_currentVisualsFormat.Invoke(null, null) : VisualsFormatType.VFT_STANDARD;
        }

        // A private static game method, by name and parameter count
        internal static object CallStatic(Type type, string name, params object[] args)
        {
            foreach (var m in type.GetMethods(All))
            {
                if (m.IsStatic && m.Name == name && m.GetParameters().Length == args.Length)
                {
                    return m.Invoke(null, args);
                }
            }
            HearthstoneAccess.ModLog.Error($"classic: static method {type.Name}.{name} not found");
            return null;
        }

        // CollectionDeckBoxVisual.GetClass / IsLoanerDeck (added by build 54)
        internal static TAG_CLASS GetClass(this CollectionDeckBoxVisual deck)
        {
            var fullDef = deck.Field<DefLoader.DisposableFullDef>("m_fullDef");
            return fullDef?.EntityDef?.GetClass() ?? TAG_CLASS.INVALID;
        }

        internal static bool IsLoanerDeck(this CollectionDeckBoxVisual deck) => deck.GetCollectionDeck()?.IsLoanerDeck ?? false;

        // GameModeDisplay.SelectMode (build 54 split OnGameModeSelected so a mode could be chosen without a click):
        // give the display the event data model a click would have, then run the game's own handler
        internal static void SelectMode(this GameModeDisplay display, GameModeButtonDataModel mode)
        {
            var controller = display.GetComponent<VisualController>();
            var owner = controller != null ? controller.Owner : null;
            if (owner == null)
            {
                return;
            }
            var eventModel = owner.GetDataModel<EventDataModel>() ?? new EventDataModel();
            eventModel.Payload = mode;
            owner.BindDataModel(eventModel);
            Call(display, "OnGameModeSelected");
        }

        // GameModeDisplay.CanEnterMode (made internal by build 54)
        internal static bool CanEnterMode(this GameModeDisplay display, out string reason, out GameModeDisplay.ModeLockedStatus lockedStatus)
        {
            var args = new object[] { null, null };
            var ok = (bool)(Call(display, "CanEnterMode", args) ?? false);
            reason = args[0] as string ?? "";
            lockedStatus = args[1] is GameModeDisplay.ModeLockedStatus status ? status : GameModeDisplay.ModeLockedStatus.Locked;
            return ok;
        }

        // GameModeDisplay.AccessibleStartModuleDownload (added by build 54): start the download a mode needs, without
        // the confirmation popup
        internal static bool AccessibleStartModuleDownload(this GameModeDisplay display)
        {
            var selected = display.Field<GameModeButtonDataModel>("m_selectedGameModeButtonDataModel");
            if (selected == null)
            {
                return false;
            }
            var record = GameDbf.GameMode.GetRecord(selected.GameModeRecordId);
            var moduleTag = (DownloadTags.Content)Call(display, "GetModuleTagForGameMode", record);
            if (moduleTag == DownloadTags.Content.Unknown)
            {
                return false;
            }
            var downloads = GameDownloadManagerProvider.Get();
            if (downloads != null && !downloads.IsModuleRequested(moduleTag))
            {
                downloads.DownloadModule(moduleTag);
            }
            selected.IsDownloading = true;
            display.Field<VisualController>("m_gameModeButtonController")?.SetState("GAME_MODE_DOWNLOADING");
            display.Field<PlayButton>("m_playButton")?.Disable(keepLabelTextVisible: true);
            return true;
        }

        // DeckPickerTrayDisplay members build 54 made internal
        internal static int? GetCurrentPageIndex(this DeckPickerTrayDisplay tray) => tray.Field<int>("m_currentPageIndex");

        internal static long GetLastChosenDeckId(this DeckPickerTrayDisplay tray) => (long)(Call(tray, "GetLastChosenDeckId") ?? -1L);

        internal static void ShowPage(this DeckPickerTrayDisplay tray, int pageNum)
        {
            try
            {
                Call(tray, "ShowPage", pageNum, false);
            }
            catch (TargetInvocationException e) when (e.InnerException is NullReferenceException && tray.GetCurrentPageIndex() == pageNum)
            {
                // The adventure deck picker has no page arrows: the game's ShowPage shows the page, then fails while
                // updating them (logged as a crash each time a deck on another page was read, 1 December 2026)
                AccessibilityUtils.LogDebug("ShowPage: page " + pageNum + " shown; the game's page arrows failed: " + e.InnerException.Message);
            }
        }

        internal static PlayButton PlayButton(this AbsDeckPickerTrayDisplay tray) => tray.Field<PlayButton>("m_playButton");

        // DialogManager.GetNumQueuedDialogs (added by build 54)
        internal static int GetNumQueuedDialogs(this DialogManager manager) => manager.Field<ICollection>("m_dialogRequests")?.Count ?? 0;

        // BnetBar.HandleEscapeKey (made internal by build 54)
        internal static bool HandleEscapeKey(this BnetBar bar) => (bool)(Call(bar, "HandleEscapeKey") ?? false);

        // LuckyDrawWidget's accessible entry points (added by build 54)
        internal static bool AccessibleIsRolling(this LuckyDrawWidget widget) => widget.Field<bool>("m_isInPullPurchaseFlow");

        internal static bool AccessibleCanRoll(this LuckyDrawWidget widget) => widget.Field<PopupRoot>("m_currentPopupRoot") != null && !widget.Field<bool>("m_isInErrorState");

        internal static void AccessibleRoll(this LuckyDrawWidget widget) => Call(widget, "StartLuckyDrawTransaction");

        internal static void AccessibleShowTreasure(this LuckyDrawWidget widget, int boxId)
        {
            if (!widget.Field<bool>("m_isInPullPurchaseFlow") && boxId > 0 && boxId != LuckyDrawWidget.LuckyDrawID)
            {
                Call(widget, "SetBoxId", boxId);
            }
        }

        internal static void AccessibleClose(this LuckyDrawWidget widget) => Call(widget, "Close");

        // PackOpeningCard.GetFamilyClassNames (made internal static by build 54)
        internal static string GetFamilyClassNames(EntityDef entityDef)
        {
            var list = new List<TAG_CLASS>();
            entityDef.GetClasses(list);
            if (list.Count == 10)
            {
                return GameStrings.Get("GLUE_PACK_OPENING_ALL_CLASSES");
            }
            if (list.Count > 2)
            {
                return GameStrings.Format("GLOBAL_KEYWORD_MULTICLASS", list.Count);
            }
            string text = "";
            for (int i = 0; i < list.Count; i++)
            {
                text += GameStrings.GetClassName(list[i]);
                if (i != list.Count - 1)
                {
                    text = text + GameStrings.Get("GLOBAL_COMMA_SEPARATOR") + " ";
                }
            }
            return text;
        }

        // CosmeticCoinManager.GetCoinRecord (added by build 54)
        internal static CosmeticCoinDbfRecord GetCoinRecord(this CosmeticCoinManager manager, CollectibleCard card)
        {
            var map = manager.Field<Blizzard.T5.Core.Map<int, int>>("m_cardIdCoinIdMap");
            if (map == null || !map.TryGetValue(card.CardDbId, out var coinId))
            {
                AccessibilityUtils.LogFatalError($"Could not find coin record for coin with DB ID: {card.CardDbId}");
                return null;
            }
            var coinRecord = GameDbf.CosmeticCoin.GetRecord(coinId);
            if (coinRecord == null)
            {
                AccessibilityUtils.LogFatalError($"Could not find coin record for coin with coin ID: {coinId} (coin DB IS was {card.CardDbId})");
            }
            return coinRecord;
        }

        // Journal: members build 54 added
        internal static CollectionDeck GetDeck(this DeckTrayDeckTileVisual tile) => tile.Field<CollectionDeck>("m_deck");

        internal static QuestDataModel GetQuestDataModel(this Hearthstone.Progression.QuestTile tile) => tile.Field<Widget>("m_widget")?.GetDataModel<QuestDataModel>();

        internal static PegasusUtil.PlayerRewardTrackLevelState GetPlayerRewardTrackLevelState(this Hearthstone.Progression.RewardTrack track, int level)
        {
            var states = track.Field<object>("m_rewardTrackLevelState");
            return states != null ? Call(states, "GetState", level) as PegasusUtil.PlayerRewardTrackLevelState : null;
        }

        internal static bool HasUnclaimedRewardsForTier(this Hearthstone.Progression.RewardTrack track, RewardTrackLevelDbfRecord record, PegasusUtil.PlayerRewardTrackLevelState state, PegasusShared.RewardTrackPaidType paidType)
        {
            if ((bool)(Call(track, "HasOwnedRewardTrackPaidType", paidType) ?? false))
            {
                var rewardListRecord = Hearthstone.Progression.ProgressUtils.GetRewardListRecord(record, paidType);
                if (rewardListRecord != null && !rewardListRecord.Locked && rewardListRecord.RewardItems?.Count > 0 && !Hearthstone.Progression.ProgressUtils.HasClaimedRewardTrackReward(Hearthstone.Progression.ProgressUtils.GetRewardStatus(state, paidType)))
                {
                    return true;
                }
            }
            return false;
        }

        // AchieveManager.NumDefaultHeroesUnlocked (added by build 54)
        internal static int NumDefaultHeroesUnlocked(this AchieveManager manager)
        {
            int ret = 0;
            foreach (TAG_CLASS heroClass in GameUtils.DEFAULT_HERO_CLASSES)
            {
                var heroLevel = GameUtils.GetHeroLevel(heroClass);
                if (heroLevel != null && heroLevel.CurrentLevel.Level != 0)
                {
                    ret++;
                }
            }
            return ret;
        }

        // PackOpeningButton.m_numPacks (added by build 54, set in SetPackCount): recorded by the menu-pack-count hook
        internal static int s_numPacks;

        internal static int NumPacks(this PackOpeningButton button) => s_numPacks;
    }
}
