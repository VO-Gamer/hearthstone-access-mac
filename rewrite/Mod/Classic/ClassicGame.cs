using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

// Members the old mod added to game classes (by editing the game's code), supplied here over the clean game:
// small helpers, private fields read by reflection, and state the old mod kept in game objects. Every name read
// by reflection is in SelfTest's "classic" list.
namespace Accessibility
{
    internal static class AccLog
    {
        internal static void Print(string format, params object[] args) => HearthstoneAccess.ModLog.Debug(args == null || args.Length == 0 ? format : SafeFormat(format, args));
        internal static void PrintWarning(string format, params object[] args) => HearthstoneAccess.ModLog.Info(args == null || args.Length == 0 ? format : SafeFormat(format, args));
        internal static void PrintError(string format, params object[] args) => HearthstoneAccess.ModLog.Error(args == null || args.Length == 0 ? format : SafeFormat(format, args));
        internal static void PrintDebug(string format, params object[] args) => HearthstoneAccess.ModLog.Debug(args == null || args.Length == 0 ? format : SafeFormat(format, args));

        private static string SafeFormat(string format, object[] args)
        {
            try
            {
                return string.Format(format, args);
            }
            catch (Exception)
            {
                return format;
            }
        }
    }

    internal static class ClassicGame
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly Dictionary<string, FieldInfo> s_fields = new Dictionary<string, FieldInfo>();

        // Build 54 kept each screen's state on the game object, so every new game object (a new visit to that screen)
        // started fresh. The rewrite's screens are single objects attached to the game object: when one attaches to a
        // new game object, this gives it the state of a newly made one (every instance field, from a fresh instance).
        // The camera is still moving into the screen (Box.IsTransitioningToSceneMode). Some screens switch their buttons
        // on only when it arrives (PackOpening.Show, ArenaLandingPageManager.OnBoxFinishedAnim): a screen read before
        // then can miss them, and pressing them can fail
        internal static bool CameraMoving()
        {
            try
            {
                var box = Box.Get();
                return box != null && box.IsTransitioningToSceneMode();
            }
            catch (Exception)
            {
                return false;
            }
        }

        // A scene change is already under way (SceneMgr.IsTransitionNowOrPending), or the game is looking for a match
        internal static bool SceneChanging()
        {
            try
            {
                return SceneMgr.Get()?.IsTransitionNowOrPending() == true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static bool FindingGame()
        {
            try
            {
                return GameMgr.Get()?.IsFindingGame() == true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // Runs a screen's play, back or other scene-changing button handler, which the mod calls directly instead of
        // pressing the game's button. The game switches that button off once it's pressed; called again while the scene
        // change or the search for a match was under way, it started a second one. Says "Please wait" instead then.
        internal static void PressOnce(AccessibleComponent speaker, Action press)
        {
            if (SceneChanging() || FindingGame())
            {
                AccessibilityMgr.Output(speaker, LocalizedText.GLOBAL_PLEASE_WAIT);
                return;
            }
            press();
        }

        internal static void StartFresh(object screen)
        {
            var type = screen.GetType();
            var fresh = Activator.CreateInstance(type, true);
            for (var t = type; t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (var field in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    field.SetValue(screen, field.GetValue(fresh));
                }
            }
        }

        // Whether a game type still has a field: a check that a game update could break by renaming one falls back to
        // build 54's behaviour instead of waiting for ever
        internal static bool HasField(Type type, string name) => type != null && FindField(type, name) != null;

        private static FieldInfo FindField(Type type, string name)
        {
            var key = type.FullName + "." + name;
            if (!s_fields.TryGetValue(key, out var field))
            {
                for (var t = type; t != null && field == null; t = t.BaseType)
                {
                    field = t.GetField(name, All | BindingFlags.DeclaredOnly);
                }
                s_fields[key] = field;
                if (field == null)
                {
                    HearthstoneAccess.ModLog.Error($"classic: field {type.Name}.{name} not found");
                }
            }
            return field;
        }

        // Sets a private field of a game object
        internal static void SetField(this object obj, string name, object value)
        {
            var field = FindField(obj.GetType(), name);
            field?.SetValue(obj, value);
        }

        // A private field of a game object (what the old mod made internal)
        internal static T Field<T>(this object obj, string name)
        {
            if (obj == null)
            {
                return default(T);
            }
            var field = FindField(obj.GetType(), name);
            return field != null ? (T)field.GetValue(obj) : default(T);
        }

        // A game method by name (and parameter count, when given) that never throws. Type.GetMethod throws when a game
        // update adds a second method of the same name, and in a static field's initializer that would break the
        // whole class it's in (2 December 2026).
        internal static MethodInfo FindMethod(Type type, string name, int parameters = -1)
        {
            try
            {
                MethodInfo found = null;
                for (var t = type; t != null && found == null; t = t.BaseType)
                {
                    foreach (var m in t.GetMethods(All | BindingFlags.DeclaredOnly))
                    {
                        if (m.Name == name && (parameters < 0 || m.GetParameters().Length == parameters))
                        {
                            found = m;
                            break;
                        }
                    }
                }
                if (found == null)
                {
                    HearthstoneAccess.ModLog.Error($"classic: method {type?.Name}.{name} ({parameters} arguments) not found");
                }
                return found;
            }
            catch (Exception e)
            {
                HearthstoneAccess.ModLog.Error($"classic: method {type?.Name}.{name} not found: {e.Message}");
                return null;
            }
        }

        internal static T StaticField<T>(Type type, string name)
        {
            var field = FindField(type, name);
            return field != null ? (T)field.GetValue(null) : default(T);
        }

        internal static RerollUIManager RerollTryGet() => StaticField<RerollUIManager>(typeof(RerollUIManager), "s_instance");

        internal static List<int> GetAnomalies()
        {
            var list = new List<int>();
            var gameEntity = GameState.Get()?.GetGameEntity();
            if (gameEntity == null)
            {
                return list;
            }
            int num = gameEntity.GetTag(GAME_TAG.ANOMALY1);
            if (num != 0)
            {
                list.Add(num);
            }
            num = gameEntity.GetTag(GAME_TAG.ANOMALY2);
            if (num != 0)
            {
                list.Add(num);
            }
            return list;
        }

        private static MethodInfo s_showPlayed;
        private static MethodInfo s_showTriggered;

        internal static bool ShouldShowPlayedBigCard(Entity sourceEntity, Network.HistBlockStart blockStart)
        {
            s_showPlayed = s_showPlayed ?? FindMethod(typeof(PowerProcessor), "ShouldShowPlayedBigCard", 2);
            return s_showPlayed != null && (bool)s_showPlayed.Invoke(GameState.Get().GetPowerProcessor(), new object[] { sourceEntity, blockStart });
        }

        internal static bool ShouldShowTriggeredBigCard(Entity sourceEntity)
        {
            s_showTriggered = s_showTriggered ?? FindMethod(typeof(PowerProcessor), "ShouldShowTriggeredBigCard", 1);
            return s_showTriggered != null && (bool)s_showTriggered.Invoke(GameState.Get().GetPowerProcessor(), new object[] { sourceEntity });
        }

        // The task list that created a big card (the old mod passed it through HistoryManager); recorded by the
        // big-card hooks at the moment the game creates it
        // Keyed by entity id: the history card can hold a copy of the entity the game passed when creating it.
        private static readonly Dictionary<int, PowerTaskList> s_bigCardOrigins = new Dictionary<int, PowerTaskList>();

        internal static void RememberBigCardOrigin(Entity entity, PowerTaskList origin)
        {
            if (entity == null || origin == null)
            {
                return;
            }
            if (s_bigCardOrigins.Count > 500)
            {
                s_bigCardOrigins.Clear();
            }
            s_bigCardOrigins[entity.GetEntityId()] = origin;
        }

        internal static void ForgetBigCardOrigins() => s_bigCardOrigins.Clear();

        internal static PowerTaskList HsaOriginTaskList(this HistoryCard card)
        {
            var entity = card?.GetEntity();
            if (entity != null && s_bigCardOrigins.TryGetValue(entity.GetEntityId(), out var origin))
            {
                return origin;
            }
            // Not recorded (a big card the game made another way): the task list being shown now, as the old mod's
            // callers mostly passed
            return CurrentTaskList();
        }

        internal static PowerTaskList CurrentTaskList() => GameState.Get()?.GetPowerProcessor()?.GetCurrentTaskList();

        internal static string FormatDynamicQuestRewardText(Entity questEnt, EntityDef entityDef)
        {
            if (questEnt.HasTag(GAME_TAG.BACON_MINION_TYPE_REWARD))
            {
                string text = CardTextBuilder.GetDefaultCardTextInHand(entityDef);
                return TextUtils.TryFormat(text, GameStrings.GetRaceNameBattlegrounds((TAG_RACE)questEnt.GetTag(GAME_TAG.BACON_MINION_TYPE_REWARD)));
            }
            if (questEnt.HasTag(GAME_TAG.BACON_CARD_DBID_REWARD))
            {
                string text = CardTextBuilder.GetDefaultCardTextInHand(entityDef);
                var record = GameDbf.Card.GetRecord(questEnt.GetTag(GAME_TAG.BACON_CARD_DBID_REWARD));
                if (record != null)
                {
                    return TextUtils.TryFormat(text, (string)record.Name);
                }
            }
            return null;
        }

        internal static bool ShouldShowCorpseCounter(Player player)
        {
            if (GameMgr.Get() != null && GameMgr.Get().IsBattlegrounds())
            {
                return false;
            }
            if (player == null)
            {
                return false;
            }
            if (IsDeathKnightEntity(player.GetHero()))
            {
                return true;
            }
            foreach (Entity attachment in player.GetAttachments())
            {
                if (attachment != null && attachment.HasTag(GAME_TAG.CORPSE_SPENDER))
                {
                    return true;
                }
            }
            if (IsDeathKnightEntity(player.GetHeroPower()))
            {
                return true;
            }
            foreach (Card card in player.GetBattlefieldZone().GetCards())
            {
                if (IsDeathKnightEntity(card.GetEntity()))
                {
                    return true;
                }
            }
            foreach (Card card in player.GetSecretZone().GetCards())
            {
                if (IsDeathKnightEntity(card.GetEntity()))
                {
                    return true;
                }
            }
            Card weaponCard = player.GetWeaponCard();
            if (weaponCard != null && IsDeathKnightEntity(weaponCard.GetEntity()))
            {
                return true;
            }
            // Rewrite fix (7 December 2026): the rest of build 54's (the game's) check, which this copy had lost: a Death
            // Knight hero power, or Death Knight cards in your hand or among your choices, also bring the corpse count
            Card heroPowerCardWithIndex = player.GetHeroPowerCardWithIndex(0);
            if (heroPowerCardWithIndex != null && IsDeathKnightEntity(heroPowerCardWithIndex.GetEntity()))
            {
                return true;
            }
            Card heroPowerCardWithIndex2 = player.GetHeroPowerCardWithIndex(1);
            if (heroPowerCardWithIndex2 != null && IsDeathKnightEntity(heroPowerCardWithIndex2.GetEntity()))
            {
                return true;
            }
            if (player.GetSide() == Player.Side.FRIENDLY)
            {
                foreach (Card card in player.GetHandZone().GetCards())
                {
                    if (IsDeathKnightEntity(card.GetEntity()))
                    {
                        return true;
                    }
                }
                if (ChoiceCardMgr.Get().IsFriendlyShown())
                {
                    foreach (Card friendlyCard in ChoiceCardMgr.Get().GetFriendlyCards())
                    {
                        if (IsDeathKnightEntity(friendlyCard.GetEntity()))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private static MethodInfo s_isDeathKnight;

        private static bool IsDeathKnightEntity(Entity entity)
        {
            if (entity == null)
            {
                return false;
            }
            var counter = UnityEngine.Object.FindFirstObjectByType<CorpseCounter>();
            s_isDeathKnight = s_isDeathKnight ?? FindMethod(typeof(CorpseCounter), "IsDeathKnightEntity", 1);
            if (counter != null && s_isDeathKnight != null)
            {
                return (bool)s_isDeathKnight.Invoke(counter, new object[] { entity });
            }
            return entity.GetClass() == TAG_CLASS.DEATHKNIGHT;
        }

        // ---------- extension members ----------

        internal static bool IsFreeze(this Entity e) => e.HasTag(GAME_TAG.FREEZE);

        internal static bool IsMagnet(this Entity e) => e.HasTag(GAME_TAG.MAGNET);

        internal static bool CanBeAttacked(this Entity e) => !e.HasTag(GAME_TAG.CANT_BE_ATTACKED) && !e.HasTag(GAME_TAG.UNTOUCHABLE);

        internal static bool CanBeTargetedByOpponents(this Entity e) => !e.HasTag(GAME_TAG.CANT_BE_TARGETED_BY_OPPONENTS) && !e.HasTag(GAME_TAG.UNTOUCHABLE);

        internal static VirtualZone GetHeroPowers(this Player player)
        {
            var ret = new VirtualZone();
            foreach (var zone in ZoneMgr.Get().FindZonesOfType<ZoneHeroPower>(player.GetSide()))
            {
                var card = zone.GetFirstCard();
                if (card != null)
                {
                    ret.UpdateCardPosition(card, card.GetEntity()?.GetTag(GAME_TAG.ADDITIONAL_HERO_POWER_INDEX) ?? 0);
                }
            }
            return ret;
        }

        internal static bool IsCoinCard(this CosmeticCoinManager mgr, string cardId)
        {
            var coins = mgr.Field<List<CollectibleCard>>("m_coinCards");
            if (coins == null)
            {
                return false;
            }
            foreach (var coin in coins)
            {
                if (coin.CardId.Equals(cardId))
                {
                    return true;
                }
            }
            return false;
        }

        internal static bool IsCardTrade(this PowerTask task, int entityId)
        {
            var power = task.GetPower();
            if (power.Type == Network.PowerType.TAG_CHANGE)
            {
                var change = (Network.HistTagChange)power;
                return change.Tag == (int)GAME_TAG.IS_USING_TRADE_OPTION && change.Value == 1;
            }
            if (power.Type == Network.PowerType.SHOW_ENTITY)
            {
                var entity = ((Network.HistShowEntity)power).Entity;
                if (entity != null && entity.ID == entityId)
                {
                    foreach (var tag in entity.Tags)
                    {
                        if (tag.Name == (int)GAME_TAG.IS_USING_TRADE_OPTION && tag.Value == 1)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        internal static bool IsShowStartOfGameCard(this PowerTask task)
        {
            var power = task.GetPower();
            if (power.Type == Network.PowerType.SHOW_ENTITY)
            {
                foreach (var tag in ((Network.HistShowEntity)power).Entity.Tags)
                {
                    if (tag.Name == (int)GAME_TAG.START_OF_GAME_KEYWORD && tag.Value == 1)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        internal static List<TooltipPanel> GetTooltipPanels(this TooltipPanelManager mgr) => mgr.Field<List<TooltipPanel>>("m_tooltipPanels");

        internal static List<TutorialKeywordTooltip> GetPanels(this TutorialKeywordManager mgr) => mgr.Field<List<TutorialKeywordTooltip>>("m_keywordPanels");

        internal static bool IsShowingFriendlyCards(this ChoiceCardMgr mgr) => mgr.Field<bool>("m_friendlyChoicesShown");

        internal static NormalButton GetConfirmButton(this ChoiceCardMgr mgr) => mgr.Field<NormalButton>("m_confirmChoiceButton");

        // Build 54's DoSquelchClick: the opponent, or in Battlegrounds everyone but the current player (and in duos
        // their teammate; build 54's teammate-only branch needs the emote, which this call doesn't pass)
        internal static void DoSquelchClick(this EnemyEmoteHandler handler)
        {
            var squelched = handler.Field<Blizzard.T5.Core.Map<int, bool>>("m_squelched");
            if (squelched == null)
            {
                return;
            }
            if (GameMgr.Get().IsBattlegrounds())
            {
                int current = GameState.Get().GetCurrentPlayer().GetPlayerId();
                int teammate = GameMgr.Get().IsBattlegroundDuoGame() ? GameState.Get().GetFriendlySidePlayer().GetTag(GAME_TAG.BACON_DUO_TEAMMATE_PLAYER_ID) : -1;
                foreach (int id in squelched.Keys.ToList())
                {
                    if (id != current && id != teammate)
                    {
                        squelched[id] = !squelched[id];
                    }
                }
                return;
            }
            int opponent = GameState.Get().GetOpposingPlayerId();
            squelched[opponent] = !squelched[opponent];
        }

        // Turn-counter missions (the counter beside the opponent's hero: turns left, parts to find and the like). Build 54
        // moved five Book of Heroes missions' counters into MissionEntity (fields it added there) and read the counter
        // each time it changed, and on the opponent's hero. Every mission's counter sets its text the same way
        // (Notification.ChangeDialogText with the words and the count), so the gap-turn-counter hook reads them all from
        // there, in build 54's words. The last text stays for the opponent's hero after the counter is gone, as in
        // build 54.
        private static GameEntity s_turnCounterGame;
        private static string s_turnCounterText = "";

        internal static void OnTurnCounterText(string headline, string count)
        {
            var game = GameState.Get()?.GetGameEntity();
            // Battlegrounds' tavern tier counters use the same text with no count
            if (!(game is MissionEntity) || string.IsNullOrEmpty(headline) || !int.TryParse(count, out _))
            {
                return;
            }
            s_turnCounterGame = game;
            s_turnCounterText = $"{count} {headline}";
            AccessibilityMgr.Output(AccessibleGameplay.Get(), s_turnCounterText);
        }

        internal static bool IsTurnCounterBasedMission(this GameEntity entity) => entity != null && entity == s_turnCounterGame;

        internal static string GetTurnCounterText(this MissionEntity entity) => entity != null && entity == s_turnCounterGame ? s_turnCounterText : "";

        internal static int GetCurPhase(this TB_BaconShop shop) => shop.Field<int>("m_gamePhase");

        internal static bool IsPlayingBattlegrounds(this GameMgr mgr) => mgr.IsBattlegrounds() || mgr.GetMissionId() == 3539;

        internal static Collider GetDeckActionArea(this Board board) => board.FindCollider("DeckActionArea");

        // Mercenaries clicks (the old mod's Mac addition) aren't part of the rewrite yet
        // Build 54's InputManager.AccessibleClickMercenariesCard: Mercenaries clicks act on the card directly (the ability
        // tray isn't reliably under the simulated mouse). False when the normal click should be used instead.
        internal static bool AccessibleClickMercenariesCard(this InputManager input, Card card)
        {
            var gameState = GameState.Get();
            if (card == null || gameState == null || !(gameState.GetGameEntity() is LettuceMissionEntity))
            {
                return false;
            }
            Entity entity = card.GetEntity();
            if (entity == null)
            {
                return false;
            }
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries click {entity.GetName()} ability={entity.IsLettuceAbility()} targetMode={gameState.IsInTargetMode()} response={gameState.GetResponseMode()}");
            if (gameState.IsInTargetMode())
            {
                MenuGameExtensions.Call(input, "HandleClickOnCardInBattlefield", entity, true);
                return true;
            }
            if (entity.GetZone() == TAG_ZONE.HAND && entity.IsControlledByFriendlySidePlayer() && input.Field<Card>("m_heldCard") == null)
            {
                // Bench: pick the mercenary up; the mod's normal summoning controls place it
                MenuGameExtensions.Call(input, "HandleClickOnCard", card.gameObject, true);
                return true;
            }
            if (entity.IsLettuceAbility())
            {
                Entity owner = entity.GetLettuceAbilityOwner();
                if (owner != null && owner.GetSelectedLettuceAbilityID() == entity.GetEntityId() && !gameState.IsValidOption(entity))
                {
                    input.CancelSelectedLettuceAbilityForEntity(owner);
                    return true;
                }
                MenuGameExtensions.Call(input, "HandleClickOnCardInBattlefield", entity, true);
                return true;
            }
            if (entity.IsMinion() && entity.IsMercenary() && entity.GetZone() == TAG_ZONE.PLAY && gameState.IsActionStep())
            {
                int controller = entity.GetTag(GAME_TAG.LETTUCE_CONTROLLER);
                if (controller != 0 && controller == gameState.GetLocalSidePlayer().GetPlayerId())
                {
                    if (!gameState.GetGameEntity().NotifyOfBattlefieldCardClicked(entity, wasInTargetMode: false))
                    {
                        return true;
                    }
                    if (!gameState.IsResponsePacketBlocked() && ZoneMgr.Get().GetLettuceAbilitiesSourceEntity() != entity)
                    {
                        MenuGameExtensions.Call(input, "HandleMouseOffCard");
                        ZoneMgr.Get().DisplayLettuceAbilitiesForEntity(entity);
                        RemoteActionHandler.Get().NotifyOpponentOfSelection(entity.GetEntityId());
                    }
                    return true;
                }
            }
            return false;
        }
    }

    // Game zones as the old mod's IZone (the old mod made Zone implement it)
    internal sealed class ZoneAdapter : IZone
    {
        private static readonly ConditionalWeakTable<Zone, ZoneAdapter> s_cache = new ConditionalWeakTable<Zone, ZoneAdapter>();

        internal readonly Zone Zone;

        private ZoneAdapter(Zone zone)
        {
            Zone = zone;
        }

        internal static IZone Of(Zone zone)
        {
            if (zone == null)
            {
                return null;
            }
            if (!s_cache.TryGetValue(zone, out var adapter))
            {
                adapter = new ZoneAdapter(zone);
                s_cache.Add(zone, adapter);
            }
            return adapter;
        }

        // The type of the game zone behind an IZone (the old mod's Zone implemented IZone itself, so it checked
        // zone.GetType() directly)
        internal static Type TypeOf(IZone zone) => zone is ZoneAdapter adapter ? adapter.Zone?.GetType() : zone?.GetType();

        public int GetCardCount() => Zone.GetCardCount();

        public Card GetCardAtSlot(int slot) => Zone.GetCardAtSlot(slot);

        public int FindCardPos(Card card) => Zone.FindCardPos(card);
    }
}
