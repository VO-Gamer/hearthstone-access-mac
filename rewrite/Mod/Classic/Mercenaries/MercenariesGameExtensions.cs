using System;
using System.Collections;
using System.Collections.Generic;
using Assets;
using Hearthstone;
using Hearthstone.DataModels;
using PegasusLettuce;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

// Build 54's helpers inside the Mercenaries game classes (LettuceVillage, LettuceVillagePopupManager,
// LettuceVillageTaskBoard(Manager), LettuceVillageWorkshop, LettuceMap, LettuceMapDisplay, and InputManager's
// Mercenaries click), as extension methods with the same names. The code is build 54's; the game's private members
// it used are read by reflection (ClassicGame.Field and MenuGameExtensions.Call).
namespace Accessibility
{
    internal static class MercenariesGameExtensions
    {
        private static object Call(object target, string method, params object[] args) => MenuGameExtensions.Call(target, method, args);

        // A property or, failing that, a field (the game uses both for public data)
        private static object Property(object target, string name)
        {
            if (target == null)
            {
                return null;
            }
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var property = target.GetType().GetProperty(name, flags);
            if (property != null)
            {
                return property.GetValue(target);
            }
            return target.GetType().GetField(name, flags)?.GetValue(target);
        }

        // ---------- LettuceVillage ----------

        internal class AccessibleBuildingInfo
        {
            public MercenaryBuilding.Mercenarybuildingtype Type;

            public string Name;

            public string Description;

            // What the description says, for the code (the wording can be changed by the player)
            public bool IsNew;

            public bool IsNextInTutorial;
        }

        // Whether a building of this type is built (the travel point before bounties, say)
        internal static bool IsBuildingBuilt(MercenaryBuilding.Mercenarybuildingtype type)
        {
            var record = LettuceVillageDataUtil.GetBuildingRecordByType(type);
            var state = record == null ? null : LettuceVillageDataUtil.BuildingStates?.Find(s => s.BuildingId == record.ID);
            return state != null && LettuceVillageDataUtil.BuildingIsBuilt(state);
        }

        internal static List<AccessibleBuildingInfo> AccessibleGetBuildings(this LettuceVillage village)
        {
            List<AccessibleBuildingInfo> result = new List<AccessibleBuildingInfo>();
            if (!village.VillageIsReady)
            {
                return result;
            }
            List<MercenaryBuilding.Mercenarybuildingtype> available = LettuceVillageDataUtil.GetAvailableBuildingsForCurrentFTUEState();
            List<MercenariesBuildingState> states = LettuceVillageDataUtil.BuildingStates;
            var lookup = village.Field<Dictionary<MercenaryBuilding.Mercenarybuildingtype, LettuceVillage.BuildingReferences>>("m_buildingLookup");
            int toBuild = village.Field<int>("m_numBuildingsToBuild");
            int toUpgrade = village.Field<int>("m_numBuildingsToUpgrade");
            foreach (MercenaryBuilding.Mercenarybuildingtype type in new MercenaryBuilding.Mercenarybuildingtype[8]
            {
                MercenaryBuilding.Mercenarybuildingtype.BUILDINGMANAGER,
                MercenaryBuilding.Mercenarybuildingtype.COLLECTION,
                MercenaryBuilding.Mercenarybuildingtype.TASKBOARD,
                MercenaryBuilding.Mercenarybuildingtype.PVEZONES,
                MercenaryBuilding.Mercenarybuildingtype.SHOP,
                MercenaryBuilding.Mercenarybuildingtype.TRAININGHALL,
                MercenaryBuilding.Mercenarybuildingtype.MAILBOX,
                MercenaryBuilding.Mercenarybuildingtype.PVP
            })
            {
                // BuildingReferences.DataModel is a field (build 54's helper read it directly; reading it as a property
                // found nothing and left the village with no buildings)
                LettuceVillage.BuildingReferences refs = null;
                if (lookup == null || !lookup.TryGetValue(type, out refs) || refs?.DataModel == null || !refs.DataModel.Enabled || !available.Contains(type))
                {
                    continue;
                }
                MercenaryBuildingDbfRecord record = LettuceVillageDataUtil.GetBuildingRecordByType(type);
                if (record == null)
                {
                    continue;
                }
                MercenariesBuildingState state = states?.Find((MercenariesBuildingState s) => s.BuildingId == record.ID);
                if (type != MercenaryBuilding.Mercenarybuildingtype.BUILDINGMANAGER && (state == null || !LettuceVillageDataUtil.BuildingIsBuilt(state)))
                {
                    continue;
                }
                string name = record.Name?.GetString();
                if (string.IsNullOrEmpty(name))
                {
                    name = type.ToString();
                }
                string desc = "";
                bool isNew = false, isNext = false;
                if (LettuceVillageDataUtil.GetNotificationStatusForBuilding(type) || (type == MercenaryBuilding.Mercenarybuildingtype.BUILDINGMANAGER && (toBuild > 0 || toUpgrade > 0)))
                {
                    desc = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEW", "new");
                    isNew = true;
                }
                foreach (var helpPopup in HelpPopups(village))
                {
                    if (helpPopup.Field<Notification>("helpPopup") != null && helpPopup.Field<object>("tutEvent") is LettuceTutorialVo.LettuceTutorialEvent tutEvent && AccessibleTutorialEventBuilding(tutEvent) == type)
                    {
                        desc = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BUILDING_NEXT_IN_TUTORIAL", "next in the tutorial");
                        isNext = true;
                    }
                }
                result.Add(new AccessibleBuildingInfo
                {
                    Type = type,
                    Name = name,
                    Description = desc,
                    IsNew = isNew && !isNext,
                    IsNextInTutorial = isNext
                });
            }
            return result;
        }

        private static IEnumerable<object> HelpPopups(LettuceVillage village)
        {
            if (village.Field<object>("m_helpPopups") is IEnumerable popups)
            {
                foreach (var popup in popups)
                {
                    if (popup != null)
                    {
                        yield return popup;
                    }
                }
            }
        }

        private static MercenaryBuilding.Mercenarybuildingtype AccessibleTutorialEventBuilding(LettuceTutorialVo.LettuceTutorialEvent tutEvent)
        {
            string name = tutEvent.ToString();
            if (name.Contains("WORKSHOP") || name.Contains("BUILD_START") || name.Contains("UPGRADE_AVAILABLE"))
            {
                return MercenaryBuilding.Mercenarybuildingtype.BUILDINGMANAGER;
            }
            if (name.Contains("TAVERN") || name.Contains("COLLECTION") || name.Contains("UPGRADE_ABILITY") || name.Contains("MYTHIC"))
            {
                return MercenaryBuilding.Mercenarybuildingtype.COLLECTION;
            }
            if (name.Contains("TASK") || name.Contains("CAMPFIRE"))
            {
                return MercenaryBuilding.Mercenarybuildingtype.TASKBOARD;
            }
            if (name.Contains("TRAVEL") || name.Contains("PVE"))
            {
                return MercenaryBuilding.Mercenarybuildingtype.PVEZONES;
            }
            if (name.Contains("SHOP") || name.Contains("PACK"))
            {
                return MercenaryBuilding.Mercenarybuildingtype.SHOP;
            }
            if (name.Contains("MAILBOX"))
            {
                return MercenaryBuilding.Mercenarybuildingtype.MAILBOX;
            }
            if (name.Contains("TRAINING"))
            {
                return MercenaryBuilding.Mercenarybuildingtype.TRAININGHALL;
            }
            return MercenaryBuilding.Mercenarybuildingtype.INVALID;
        }

        internal static List<string> AccessibleGetTutorialHints(this LettuceVillage village)
        {
            List<string> result = new List<string>();
            foreach (var helpPopup in HelpPopups(village))
            {
                string text = helpPopup.Field<Notification>("helpPopup")?.speechUberText?.Text;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    result.Add(text);
                }
            }
            return result;
        }

        internal static bool AccessibleIsBusy(this LettuceVillage village) => village.Field<bool>("m_isBuildingAnimating");

        internal static void AccessibleClickBuilding(this LettuceVillage village, MercenaryBuilding.Mercenarybuildingtype type)
        {
            Call(village, "HideHelpPopups");
            Call(village, "ExecuteBuildingClicked", type);
        }

        internal static int AccessibleGetPacksAvailable(this LettuceVillage village) =>
            Property(village.Field<object>("m_villageDataModel"), "NumPacksAvailable") is int packs ? packs : 0;

        internal static void AccessibleOpenPacks(this LettuceVillage village) => Call(village, "ShowPackOpeningScreen");

        internal static void AccessibleExit(this LettuceVillage village) => Call(village, "ExitScene");

        internal static LettuceVillagePopupManager AccessibleGetPopupManager(this LettuceVillage village) => village.Field<LettuceVillagePopupManager>("m_popupManager");

        // ---------- The village's popups ----------

        internal static LettuceVillageWorkshop AccessibleGetWorkshop(this LettuceVillagePopupManager manager) => manager.Field<LettuceVillageWorkshop>("m_workshop");

        internal static LettuceVillageZonePortal AccessibleGetZonePortal(this LettuceVillagePopupManager manager) => manager.Field<LettuceVillageZonePortal>("m_zonePortal");

        internal static LettuceVillageTaskBoardManager AccessibleGetTaskBoard(this LettuceVillagePopupManager manager) => manager.Field<LettuceVillageTaskBoardManager>("m_taskBoard");

        internal static LettuceVillageTaskBoard AccessibleGetBoard(this LettuceVillageTaskBoardManager manager) => manager.Field<LettuceVillageTaskBoard>("m_taskBoard");

        internal static List<MercenaryVillageTaskItemDataModel> AccessibleGetTasks(this LettuceVillageTaskBoard board)
        {
            List<MercenaryVillageTaskItemDataModel> result = new List<MercenaryVillageTaskItemDataModel>();
            if (board.Field<object>("m_currentDataModels") is IEnumerable items)
            {
                foreach (var item in items)
                {
                    var dataModel = item?.Field<MercenaryVillageTaskItemDataModel>("dataModel");
                    if (dataModel != null)
                    {
                        result.Add(dataModel);
                    }
                }
            }
            return result;
        }

        // ---------- LettuceVillageWorkshop ----------

        internal static List<MercenaryVillageWorkshopItemDataModel> AccessibleGetItems(this LettuceVillageWorkshop workshop)
        {
            List<MercenaryVillageWorkshopItemDataModel> result = new List<MercenaryVillageWorkshopItemDataModel>();
            long goldBalance = AccessibleGetGold();
            if (Call(workshop, "FillBuildingStateList") is IEnumerable states)
            {
                foreach (var state in states)
                {
                    if (Call(workshop, "MakeWorkshopItemDataModel", state, goldBalance) is MercenaryVillageWorkshopItemDataModel item)
                    {
                        result.Add(item);
                    }
                }
            }
            return result;
        }

        // LettuceVillageWorkshop.AccessibleGetGold (static in build 54)
        internal static long AccessibleGetGold()
        {
            if (Blizzard.T5.Services.ServiceManager.TryGet<CurrencyManager>(out var service))
            {
                return service.GetBalance(CurrencyType.GOLD);
            }
            return 0L;
        }

        internal static bool AccessibleIsProcessing(this LettuceVillageWorkshop workshop) =>
            workshop.Field<object>("m_buildingBeingUpgraded") != null || (Property(workshop.Field<object>("m_purchaseAuthView"), "IsShown") is bool shown && shown);

        internal static void AccessibleUpgrade(this LettuceVillageWorkshop workshop, MercenaryVillageWorkshopItemDataModel item) => Call(workshop, "UpgradeClicked", item);

        internal static void AccessibleClose(this LettuceVillageWorkshop workshop) => Call(workshop, "DismissWorkshop");

        // ---------- LettuceMap and LettuceMapDisplay ----------

        internal static List<LettuceMapCoinDataModel> AccessibleGetAllCoins(this LettuceMap map) =>
            map.Field<List<LettuceMapCoinDataModel>>("m_lettuceCoinDataModels") ?? new List<LettuceMapCoinDataModel>();

        private static LettuceMap Map(LettuceMapDisplay display) => display.Field<LettuceMap>("m_lettuceMap");


        private static PegasusLettuce.LettuceMap MapProto(LettuceMapDisplay display) => display.Field<PegasusLettuce.LettuceMap>("m_lettuceMapProto");

        private static LettuceMapDisplayDataModel DisplayData(LettuceMapDisplay display) => Call(display, "GetDisplayDataModel") as LettuceMapDisplayDataModel;

        internal static bool AccessibleIsDataReady(this LettuceMapDisplay display) =>
            display.Field<bool>("m_lettuceMapDataInitialized") && Map(display) != null && MapProto(display) != null;

        internal static bool AccessibleIsBusy(this LettuceMapDisplay display)
        {
            var blocker = display.Field<GameObject>("m_clickBlocker");
            return blocker != null && blocker.activeSelf;
        }

        internal static bool AccessibleIsMapComplete(this LettuceMapDisplay display) => display.Field<bool>("m_currentMapIsComplete");

        // After a stop the map waits for its animations (a new anomaly card flying in, the Spirit Healer's light)
        internal static bool AccessibleIsWaitingForAnimation(this LettuceMapDisplay display) => display.Field<bool>("m_waitingForVisualControllerState");

        // What the end of that animation does (the visual controller's VISUAL_CONTROLLER_STATE_COMPLETE event)
        internal static void AccessibleSkipAnimation(this LettuceMapDisplay display) => display.SetField("m_waitingForVisualControllerState", false);

        // The bounty's anomalies (rules for its fights; a Mystery stop can add one, such as Hot Potato), as card ids
        internal static List<string> AccessibleGetAnomalyCardIds(this LettuceMapDisplay display)
        {
            var ids = new List<string>();
            var proto = MapProto(display);
            if (proto?.AnomalyCards == null)
            {
                return ids;
            }
            foreach (var anomaly in proto.AnomalyCards)
            {
                var cardId = GameUtils.TranslateDbIdToCardId(anomaly.AnomalyCard);
                if (!string.IsNullOrEmpty(cardId))
                {
                    ids.Add(cardId);
                }
            }
            return ids;
        }

        internal static bool AccessibleWonMap(this LettuceMapDisplay display) => display.Field<object>("m_currentMapResult")?.ToString() == "WON_MAP";

        internal static bool AccessibleIsWaitingForTreasure(this LettuceMapDisplay display)
        {
            var data = DisplayData(display);
            return display.Field<bool>("m_waitingForTreasureSelection") && display.Field<object>("m_selectedTreasureIndex") != null &&
                data?.TreasureSelectionData != null && data.TreasureSelectionData.Count > 0 && display.Field<int>("m_selectedTreasureChoices") >= 0;
        }

        internal static LettuceTreasureSelectionDataModel AccessibleGetCurrentTreasureSelection(this LettuceMapDisplay display)
        {
            if (!display.AccessibleIsWaitingForTreasure())
            {
                return null;
            }
            return DisplayData(display).TreasureSelectionData[display.Field<int>("m_selectedTreasureChoices")];
        }

        internal static int AccessibleGetTreasureChoiceIndex(this LettuceMapDisplay display) => display.Field<int>("m_selectedTreasureChoices");

        internal static void AccessibleChooseTreasure(this LettuceMapDisplay display, int index)
        {
            if (display.Field<object>("m_selectedTreasureIndex") is IList chosen)
            {
                chosen[display.Field<int>("m_selectedTreasureChoices")] = index;
            }
            Call(display, "OnTreasureChosen");
        }

        internal static bool AccessibleIsWaitingForVisitor(this LettuceMapDisplay display)
        {
            var options = DisplayData(display)?.VisitorSelectionData?.VisitorOptions;
            return display.Field<bool>("m_waitingForVisitorSelectionServerResponse") && options != null && options.Count > 0;
        }

        internal static LettuceVisitorSelectionDataModel AccessibleGetVisitorSelection(this LettuceMapDisplay display) => DisplayData(display)?.VisitorSelectionData;

        internal static void AccessibleChooseVisitor(this LettuceMapDisplay display, int index)
        {
            display.SetField("m_selectedVisitorIndex", index);
            Call(display, "OnVisitorChosen");
        }

        internal static List<LettuceMapCoinDataModel> AccessibleGetUnlockedCoins(this LettuceMapDisplay display)
        {
            var map = Map(display);
            return map == null ? new List<LettuceMapCoinDataModel>() : map.GetUnlockedCoinDataModels();
        }

        internal static List<LettuceMapCoinDataModel> AccessibleGetAllCoins(this LettuceMapDisplay display)
        {
            var map = Map(display);
            return map == null ? new List<LettuceMapCoinDataModel>() : map.AccessibleGetAllCoins();
        }

        internal static List<string> AccessibleGetBossNames(this LettuceMapDisplay display, int nodeId)
        {
            List<string> names = new List<string>();
            try
            {
                var proto = MapProto(display);
                if (proto == null)
                {
                    return names;
                }
                LettuceMapNode node = proto.Nodes.Find((LettuceMapNode n) => n.NodeId == nodeId);
                if (node == null || node.BossCard.Count == 0)
                {
                    return names;
                }
                if (Call(display, "GetBossCardIdsFromNodeId", nodeId) is IEnumerable<string> cardIds)
                {
                    foreach (string cardId in cardIds)
                    {
                        EntityDef def = DefLoader.Get().GetEntityDef(cardId);
                        if (def != null)
                        {
                            names.Add(def.GetName());
                        }
                    }
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
            return names;
        }

        internal static int AccessibleGetRowOfCoin(this LettuceMapDisplay display, int nodeId)
        {
            LettuceMapNode node = MapProto(display)?.Nodes.Find((LettuceMapNode n) => n.NodeId == nodeId);
            return (int)(node?.Row ?? 0);
        }

        internal static string AccessibleGetBountyName(this LettuceMapDisplay display)
        {
            var proto = MapProto(display);
            if (proto == null)
            {
                return "";
            }
            LettuceBountyDbfRecord record = GameDbf.LettuceBounty.GetRecord((int)proto.BountyId);
            if (record == null)
            {
                return "";
            }
            if (LettuceVillageDataUtil.TryGetBountyBossData(record, out string bossName, out var _))
            {
                return bossName;
            }
            return "";
        }

        internal static LettuceTeamDataModel AccessibleGetTeam(this LettuceMapDisplay display) => Call(display, "GetTeamPreviewDataModel") as LettuceTeamDataModel;

        internal static bool AccessiblePlayCoin(this LettuceMapDisplay display, LettuceMapCoinDataModel coin, out string reason)
        {
            reason = null;
            if (coin == null)
            {
                reason = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_NODE", "No node");
                return false;
            }
            if (coin.CoinState == LettuceMapNode.NodeState.UNLOCKED)
            {
                LettuceTutorialUtils.FireEvent(LettuceTutorialVo.LettuceTutorialEvent.MAP_ACTIVE_COIN_RELEASED, display.gameObject, coin.NodeTypeId, (int)MapProto(display).BountyId);
            }
            Call(display, "SelectCoinInternal", coin);
            LettuceMapNodeTypeDbfRecord record = GameDbf.LettuceMapNodeType.GetRecord(coin.NodeTypeId);
            if (record != null && record.AutoPlay)
            {
                return true;
            }
            if (!(Call(display, "ShouldEnablePlayButton") is bool canPlay) || !canPlay)
            {
                reason = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NODE_CANT_PLAY", "This node can't be played right now.");
                return false;
            }
            Call(display, "ExecutePlayLogic");
            return true;
        }

        internal static void AccessibleRetire(this LettuceMapDisplay display) => Call(display, "OnRetireButtonRelease", new object[] { null });

        internal static void AccessibleGoBack(this LettuceMapDisplay display) => Call(display, "OnBackButtonRelease", new object[] { null });

        internal static void AccessibleEndOfRunContinue(this LettuceMapDisplay display) => Call(display, "OnEndOfRunButtonRelease", new object[] { null });

        internal static bool AccessibleIsTutorial(this LettuceMapDisplay display) => Call(display, "IsCurrentBountyTutorial") is bool tutorial && tutorial;
    }
}
