using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

// What build 54 added to the game's Battlegrounds classes, as extensions over the clean game. Values it kept in new
// fields are read from the game's own fields or worked out again; build 54's "virtual zones" for the duos teammate's
// board (which it kept up to date inside the viewers' layout methods) are rebuilt from each viewer's actors, in the
// same order, whenever they're asked for.
namespace Accessibility
{
    internal static class BattlegroundsGameExtensions
    {
        // Card: build 54's m_virtualZone (a card shown in a teammate viewer belongs to the viewer's virtual zone)
        private static readonly ConditionalWeakTable<Card, VirtualZone> s_virtualZones = new ConditionalWeakTable<Card, VirtualZone>();

        internal static void SetVirtualZone(this Card card, VirtualZone zone)
        {
            s_virtualZones.Remove(card);
            s_virtualZones.Add(card, zone);
        }

        internal static void ClearVirtualZone(this Card card) => s_virtualZones.Remove(card);

        internal static VirtualZone GetVirtualZone(this Card card) => s_virtualZones.TryGetValue(card, out var zone) ? zone : null;

        // PlayerLeaderboardManager
        internal static List<PlayerLeaderboardTeam> Teams(this PlayerLeaderboardManager mgr) => mgr.Field<List<PlayerLeaderboardTeam>>("m_teams");

        internal static PlayerLeaderboardCard GetNextOpponentTile(this PlayerLeaderboardManager mgr)
        {
            int nextId = GameState.Get()?.GetFriendlySidePlayer()?.GetTag(GAME_TAG.NEXT_OPPONENT_PLAYER_ID) ?? 0;
            return mgr == null || nextId == 0 ? null : mgr.GetTileForPlayerId(nextId);
        }

        internal static PlayerLeaderboardCard GetMyTile(this PlayerLeaderboardManager mgr)
        {
            int myId = GameState.Get()?.GetFriendlyPlayerId() ?? 0;
            return mgr == null || myId == 0 ? null : mgr.GetTileForPlayerId(myId);
        }

        internal static PlayerLeaderboardRecentCombatsPanel RecentCombatsPanel(this PlayerLeaderboardPlayerOverlay overlay) => overlay?.Field<PlayerLeaderboardRecentCombatsPanel>("m_recentCombatsPanel");

        internal const uint MAX_VISIBLE_COMBATS_PER_PANEL = 2u;

        // PlayerLeaderboardRecentCombatsPanel.m_accessibleRacesCounter: what SetRaces showed, as build 54 spoke it
        internal static string AccessibleRacesCounter(this PlayerLeaderboardRecentCombatsPanel panel)
        {
            if (panel == null)
            {
                return null;
            }
            var withCount = panel.Field<GameObject>("m_singleTribeWithCountWrapper");
            var withoutCount = panel.Field<GameObject>("m_singleTribeWithoutCountWrapper");
            if (withCount != null && withCount.activeSelf)
            {
                return AccessibleSpeechUtils.CombineWordsWithColon(panel.Field<UberText>("m_singleTribeWithCountName")?.Text, panel.Field<UberText>("m_singleTribeWithCountNumber")?.Text);
            }
            if (withoutCount != null && withoutCount.activeSelf)
            {
                return GameStrings.Get("GLOBAL_RACE_MIXED_BATTLEGROUNDS");
            }
            return null;
        }

        // TB_BaconShop
        internal static int CountPlayersFinishedMulligan(this TB_BaconShop shop) => (int)(MenuGameExtensions.Call(shop, "CountPlayersFinishedMulligan") ?? 0);

        internal static int CountPlayersInGame(this TB_BaconShop shop) => (int)(MenuGameExtensions.Call(shop, "CountPlayersInGame") ?? 0);

        internal static Card GetDarkGiftButtonCard(this TB_BaconShop shop) => MenuGameExtensions.Call(shop, "GetGameModeButtonBySlot", 5) as Card;

        // TB_BaconShop_Tutorial.GetHelp (build 54's, in Classic/Tutorial/AccessibleBattlegroundsTutorial.cs)
        internal static string GetHelp(this TB_BaconShop_Tutorial tutorial) => AccessibleBattlegroundsTutorial.GetHelp(tutorial);

        // TeammateBoardViewer
        internal static DuosPortal GetDuosPortal(this TeammateBoardViewer viewer) => viewer.DuosPortal;

        // Rewrite fix (30 November 2026): the teammate's choice viewer wasn't found through the m_teammateViewers list in
        // a real Duos game, so their trinket options were never read. Each viewer is also in a field of its own type on
        // TeammateBoardViewer (m_teammateMinionViewer, m_teammateHandViewer, m_teammateDiscoverViewer, ...): that's
        // read first, the list only after. A viewer found nowhere is logged once per type.
        private static readonly Dictionary<Type, System.Reflection.FieldInfo> s_viewerFields = new Dictionary<Type, System.Reflection.FieldInfo>();
        private static readonly HashSet<Type> s_viewerMissingLogged = new HashSet<Type>();

        internal static T GetViewer<T>(this TeammateBoardViewer board) where T : TeammateViewer
        {
            if (board == null)
            {
                return null;
            }
            if (!s_viewerFields.TryGetValue(typeof(T), out var field))
            {
                field = typeof(TeammateBoardViewer).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                    .FirstOrDefault(f => f.FieldType == typeof(T));
                s_viewerFields[typeof(T)] = field;
            }
            if (field?.GetValue(board) is T own)
            {
                return own;
            }
            foreach (var viewer in board.Field<List<TeammateViewer>>("m_teammateViewers") ?? new List<TeammateViewer>())
            {
                if (viewer is T v)
                {
                    return v;
                }
            }
            if (s_viewerMissingLogged.Add(typeof(T)))
            {
                HearthstoneAccess.ModLog.Error($"[MacDiag] teammate viewer {typeof(T).Name} not found (field {field?.Name ?? "none"})");
            }
            return null;
        }

        private static IEnumerable<Actor> Actors(TeammateViewer viewer) => (viewer.Field<Dictionary<int, Actor>>("m_entityActors") ?? new Dictionary<int, Actor>()).Values.Where(a => a != null && a.GetEntity() != null && a.GetCard() != null);

        // One lasting zone per viewer and kind (as build 54 kept them), brought up to date each time it's asked for.
        // A new zone on every call made the mod lose your place on the teammate's board after the first card.
        private static readonly ConditionalWeakTable<TeammateViewer, Dictionary<string, VirtualZone>> s_viewerZones = new ConditionalWeakTable<TeammateViewer, Dictionary<string, VirtualZone>>();

        private static VirtualZone ZoneOf(TeammateViewer viewer, string kind, IEnumerable<Actor> actors, Func<Actor, int> order)
        {
            if (!s_viewerZones.TryGetValue(viewer, out var zones))
            {
                zones = new Dictionary<string, VirtualZone>();
                s_viewerZones.Add(viewer, zones);
            }
            if (!zones.TryGetValue(kind, out var zone))
            {
                zone = new VirtualZone();
                zones[kind] = zone;
            }
            zone.SetCards(actors.OrderBy(order).Select(a => a.GetCard()));
            return zone;
        }

        private static bool IsFriendly(Entity entity) => entity.GetTag(GAME_TAG.CONTROLLER) == GameState.Get().GetFriendlyPlayerId();

        // TeammateHandViewer: the teammate's hand, by position
        internal static VirtualZone GetVirtualZone(this TeammateHandViewer viewer) => ZoneOf(viewer, "hand", Actors(viewer), a => a.GetEntity().GetTag(GAME_TAG.ZONE_POSITION));

        // TeammateMinionViewer: the teammate's and their opponent's minions, by position
        internal static VirtualZone GetFriendlyVirtualZone(this TeammateMinionViewer viewer) => ZoneOf(viewer, "friendly", Actors(viewer).Where(a => IsFriendly(a.GetEntity())), a => a.GetEntity().GetTag(GAME_TAG.ZONE_POSITION));

        internal static VirtualZone GetOpposingVirtualZone(this TeammateMinionViewer viewer) => ZoneOf(viewer, "opposing", Actors(viewer).Where(a => !IsFriendly(a.GetEntity())), a => a.GetEntity().GetTag(GAME_TAG.ZONE_POSITION));

        // TeammateHeroViewer
        internal static VirtualZone GetTeammateHeroPowers(this TeammateHeroViewer viewer) => ZoneOf(viewer, "heropowers", Actors(viewer).Where(a => a.GetEntity().IsHeroPower()), a => a.GetEntity().GetTag(GAME_TAG.ADDITIONAL_HERO_POWER_INDEX));

        internal static VirtualZone GetTrinketVirtualZone(this TeammateHeroViewer viewer) => ZoneOf(viewer, "trinkets", Actors(viewer).Where(a => a.GetEntity().IsBattlegroundTrinket()), a => a.GetEntity().GetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_6));

        internal static Actor GetTeammateBuddyButton(this TeammateHeroViewer viewer) => Actors(viewer).FirstOrDefault(a => a.GetEntity().GetCardType() == TAG_CARDTYPE.BATTLEGROUND_HERO_BUDDY);

        internal static Actor GetOpponentHero(this TeammateHeroViewer viewer) => Actors(viewer).FirstOrDefault(a => a.GetEntity().GetCardType() == TAG_CARDTYPE.HERO && !a.GetEntity().IsControlledByFriendlySidePlayer());

        // TeammateDiscoverViewer
        internal static List<Card> GetChoiceCards(this TeammateDiscoverViewer viewer) => viewer.Field<ChoiceCardMgr.ChoiceState>("m_discoverCardsState")?.m_cards ?? new List<Card>();

        internal static bool IsShowingChoices(this TeammateDiscoverViewer viewer) => viewer.Field<bool>("m_discoverChoicesShown");

        internal static bool IsActive(this TeammateDiscoverViewer viewer) => viewer.GetChoiceCards().Count > 0;

        internal static NormalButton GetToggleButton(this TeammateDiscoverViewer viewer) => viewer.Field<NormalButton>("m_discoverToggleButton");

        // TeammateSecretViewer.teammateSecretZone (build 54 renamed the game's friendlySecentZone)
        internal static ZoneSecret TeammateSecretZone(this TeammateSecretViewer viewer) => viewer.Field<ZoneSecret>("friendlySecentZone");

        // TeammateGameModeButtonViewer
        internal static int GetTeammateTechLevelInt()
        {
            if (GameState.Get() == null || GameState.Get().GetFriendlySidePlayer() == null)
            {
                return 1;
            }
            int tag = GameState.Get().GetFriendlySidePlayer().GetTag(GAME_TAG.BACON_DUO_TEAMMATE_PLAYER_ID);
            if (GameState.Get().GetPlayerInfoMap().ContainsKey(tag) && GameState.Get().GetPlayerInfoMap()[tag].GetPlayerHero() != null)
            {
                return GameState.Get().GetPlayerInfoMap()[tag].GetPlayerHero().GetRealTimePlayerTechLevel();
            }
            return 1;
        }

        internal static int GetTeammateGold(this TeammateGameModeButtonViewer viewer) => viewer.Field<int>("m_teammateGold");

        internal static int GetTeammateMaxGold(this TeammateGameModeButtonViewer viewer) => viewer.Field<int>("m_teammateMaxGold");

        internal static Card GetFreezeButtonCard(this TeammateGameModeButtonViewer viewer) => viewer.Field<Actor>("m_freezeButtonDummyActor")?.GetCard();

        internal static Card GetRefreshButtonCard(this TeammateGameModeButtonViewer viewer) => viewer.Field<Actor>("m_refreshButtonDummyActor")?.GetCard();

        internal static Card GetTavernUpgradeButtonCard(this TeammateGameModeButtonViewer viewer) => viewer.Field<Actor>("m_tavernButtonDummyActor")?.GetCard();

        internal static Card GetDarkGiftButtonCard(this TeammateGameModeButtonViewer viewer) => viewer.Field<Actor>("m_darkDiscoveryButtonDummyActor")?.GetCard();

        // TeammatePingWheelManager
        internal static Card GetLastPingedCard(this TeammatePingWheelManager mgr)
        {
            var actors = mgr.Field<List<Actor>>("m_actorsWithPing");
            if (actors == null)
            {
                return null;
            }
            for (int i = actors.Count - 1; i >= 0; i--)
            {
                if (actors[i] != null)
                {
                    return actors[i].GetCard();
                }
            }
            return null;
        }

        // TurnTimer
        internal static int GetSecondsRemaining(this TurnTimer timer) => Mathf.RoundToInt(timer.ComputeCountdownRemainingSec());

        // GameEntity
        internal static int GetAnomalyId(this GameEntity entity) => entity.GetTag(GAME_TAG.BACON_GLOBAL_ANOMALY_DBID);

        // InputManager.m_mousedOverCardRegardlessOfInput: set at the start of SetMousedOverCard (bg-moused-over hook)
        internal static Card s_mousedOverCardRegardlessOfInput;

        // MulliganManager
        internal static MulliganTimer MulliganTimer(this MulliganManager mgr) => mgr.Field<MulliganTimer>("m_mulliganTimer");

        internal static void OnMulliganButtonReleased(this MulliganManager mgr, UIEvent e) => MenuGameExtensions.Call(mgr, "OnMulliganButtonReleased", e);

        // MulliganTimer.OutputSecondsRemaining: the seconds its text shows
        internal static void OutputSecondsRemaining(this MulliganTimer timer)
        {
            var text = timer?.m_timeText?.Text;
            // Roadmap Phase 7, log only: the seconds from the timer's own countdown (Mod/MatchData.cs)
            HearthstoneAccess.Beside.Value("battlegrounds", "mulligan timer", text, () => HearthstoneAccess.MatchData.MulliganSeconds(timer, text));
            if (text != null && text.StartsWith(":") && int.TryParse(text.Substring(1), out int seconds))
            {
                AccessibilityUtils.OutputSecondsRemaining(seconds);
            }
        }
    }

    // Build 54's static helpers it added to game classes
    internal static class BaconShopHelpers
    {
        internal static string GetAvailableRacesText()
        {
            List<TAG_RACE> races = GameState.Get().GetAvailableRacesInBattlegroundsExcludingAmalgam();
            if (races.Count == 0)
            {
                return null;
            }
            races.Sort((TAG_RACE a, TAG_RACE b) => string.Compare(GameStrings.GetRaceNameBattlegrounds(a), GameStrings.GetRaceNameBattlegrounds(b), StringComparison.Ordinal));
            string text = "";
            int num = text.Length;
            int num2 = ((races.Count > 5) ? 40 : 20);
            for (int i = 0; i < races.Count; i++)
            {
                TAG_RACE tag = races[i];
                if (num > num2)
                {
                    text += "\n";
                    num = 0;
                }
                string text2 = GameStrings.GetRaceNameBattlegrounds(tag);
                if (i < races.Count - 1)
                {
                    text2 += ", ";
                }
                text += text2;
                num += text2.Length;
            }
            return text;
        }

        internal static string GetPlaceString(int place)
        {
            if (place == 0)
            {
                return "";
            }
            if (GameMgr.Get().IsBattlegroundDuoGame() && place <= 4)
            {
                return GameStrings.Get("GAMEPLAY_DUOS_END_OF_GAME_PLACE_" + place);
            }
            return GameStrings.Get("GAMEPLAY_END_OF_GAME_PLACE_" + place);
        }

        internal static ZonePlay GetShopChoiceZone() => ZoneMgr.Get().FindZonesOfType<ZonePlay>(Player.Side.SECOND_SHOP).FirstOrDefault();
    }
}
