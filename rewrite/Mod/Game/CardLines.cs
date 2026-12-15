using System;
using System.Collections.Generic;
using Accessibility;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace HearthstoneAccess.Game
{
    // Roadmap Phase 7, the core turn: a card's lines in build 54's words, as plain functions of the card (build 54's
    // AccessibleTraditionalCard.GetLines and AccessibleCard's helpers, moved off the reader object branch by branch), for
    // the rewrite's own match screen. Runs beside build 54's reader, log only ("beside: match card <zone> <type> <id>"),
    // until players' logs show the same lines; then build 54's card classes can go (roadmap Phase 8). Like build 54, it
    // reads the card's entity and tags, plus three things off the card's display: whether it's pinged, whether a weapon
    // sits in the weapon slot, and a questline's progress texts.
    internal static class CardLines
    {
        internal static List<string> For(Card card)
        {
            var e = card?.GetEntity();
            if (e == null)
            {
                return null;
            }
            if (e.IsHero())
            {
                return Hero(card);
            }
            if (e.IsHeroPower())
            {
                return HeroPower(card);
            }
            if (e.IsWeapon())
            {
                return Weapon(card);
            }
            if (e.IsQuest())
            {
                return Quest(card);
            }
            if (e.IsPuzzle())
            {
                return Puzzle(card);
            }
            if (e.IsSideQuest())
            {
                return SideQuest(card);
            }
            if (e.IsQuestline())
            {
                return Questline(card);
            }
            if (e.IsSecret() && !e.IsControlledByFriendlySidePlayer())
            {
                return Header(card); // an opponent's secret: its class only
            }
            if (e.HasTag(GAME_TAG.IS_NIGHTMARE_BONUS))
            {
                return NightmareBonus(card);
            }
            if (e.IsLettuceAbility())
            {
                return MercenaryAbility(card);
            }
            if (e.IsMercenary() && e.GetZone() == TAG_ZONE.PLAY)
            {
                return MercenaryInPlay(card);
            }
            if (e.IsMercenary() && e.GetZone() == TAG_ZONE.HAND)
            {
                return MercenaryOnBench(card);
            }
            return NormalCard(card, null);
        }

        // ---------- the parts (AccessibleCard) ----------

        private static List<string> Header(Card card)
        {
            var ret = new List<string> { Name(card) };
            Trailing(card, ret);
            return ret;
        }

        // After the name: cursed, haunted, ready, an objective's banner, pinged (AccessibleCard.AddTrailingHeader)
        private static void Trailing(Card card, List<string> ret)
        {
            var e = card.GetEntity();
            if (AccessibleCardUtils.IsCursed(e))
            {
                ret.Add(LocalizationUtils.Get(LocalizationKey.GLOBAL_CURSED));
            }
            if (e.HasTag(GAME_TAG.VALEERASHADOW))
            {
                ret.Add(LocalizationUtils.Get(LocalizationKey.GLOBAL_HAUNTED));
            }
            if (AccessibleCardUtils.IsReady(card))
            {
                ret.Add(LocalizationUtils.Get(LocalizationKey.GLOBAL_READY));
            }
            if (e.GetZone() == TAG_ZONE.SECRET && e.IsObjective())
            {
                ret.Add(e.GetCustomObjectiveBannerText());
            }
            AccessibleCardUtils.AddLineIfExists(AccessibleCardUtils.GetCardPingedText(card.GetActor()), ret);
        }

        private static string Name(Card card)
        {
            var e = card.GetEntity();
            if (e.IsHero() && e.GetZone() == TAG_ZONE.PLAY)
            {
                if (e.IsControlledByFriendlySidePlayer())
                {
                    // The Duos teammate's hero, on their board, is "Their Hero" (rewrite, 30 November 2026)
                    if (GameMgr.Get().IsBattlegroundDuoGame() && card.GetActor() != null && (TeammateBoardViewer.Get()?.IsActorTeammates(card.GetActor()) ?? false))
                    {
                        return Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_HERO", "Their Hero");
                    }
                    return LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ZONE_PLAYER_HERO);
                }
                return LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ZONE_OPPONENT_HERO);
            }
            if (e.IsSecret() && card.GetControllerSide() != Player.Side.FRIENDLY)
            {
                return LocalizationUtils.Format(LocalizationKey.GLOBAL_SECRET, GameStrings.GetClassName(e.GetClass()));
            }
            return AccessibleSpeechUtils.SpokenName(e);
        }

        private static string Effects(Entity e)
        {
            var effects = new List<string>();
            if (AccessibleCardUtils.IsSilencedMinion(e)) effects.Add(LocalizedText.GLOBAL_SILENCE);
            if (e.HasTag(GAME_TAG.DARKMOON_TICKET)) effects.Add(LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DARKMOON_TICKET));
            if (e.HasDivineShield()) effects.Add(LocalizedText.GLOBAL_DIVINE_SHIELD);
            if (e.IsFrozen()) effects.Add(LocalizedText.GLOBAL_FROZEN);
            if (e.HasLifesteal()) effects.Add(LocalizedText.GLOBAL_LIFESTEAL);
            if (e.HasDeathrattle()) effects.Add(LocalizedText.GLOBAL_DEATHRATTLE);
            if (e.IsPoisonous()) effects.Add(LocalizedText.GLOBAL_POISONOUS);
            if (e.IsStealthed()) effects.Add(LocalizedText.GLOBAL_STEALTH);
            if (e.HasTaunt()) effects.Add(LocalizedText.GLOBAL_TAUNT);
            if (e.HasTag(GAME_TAG.ELUSIVE)) effects.Add(LocalizedText.GLOBAL_ELUSIVE);
            if (e.IsImmune()) effects.Add(LocalizedText.GLOBAL_IMMUNE);
            if (e.IsDormant()) effects.Add(LocalizedText.GLOBAL_DORMANT);
            if (e.HasReborn()) effects.Add(LocalizedText.GLOBAL_REBORN);
            if (e.HasWindfury()) effects.Add(LocalizedText.GLOBAL_WINDFURY);
            if (e.IsVenomous()) effects.Add(LocalizedText.GLOBAL_VENOMOUS);
            if (e.HasTag(GAME_TAG.HAS_DARK_GIFT)) effects.Add(LocalizedText.GLOBAL_DARK_GIFT);
            return effects.Count == 0 ? "" : AccessibleSpeechUtils.HumanizeList(effects);
        }

        private static string Description(Entity e)
        {
            if (AccessibleCardUtils.IsSilencedMinion(e))
            {
                return LocalizedText.GLOBAL_SILENCE;
            }
            return e.GetCardTextBuilder().BuildCardTextInHand(e);
        }

        private static string Resources(Card card)
        {
            var e = card.GetEntity();
            if (!e.IsLaunchpad() && (e.IsDormant() || e.HasTag(GAME_TAG.DORMANT_VISUAL)))
            {
                return "";
            }
            if (e.GetTag(GAME_TAG.HIDE_STATS) == 1 && !e.IsStarship())
            {
                return ""; // e.g. Divine Bell in Book of Heroes, Garrosh 7
            }
            if (e.IsMinion())
            {
                return LocalizationUtils.Format(LocalizationKey.READ_CARD_ATK_HEALTH, e.GetATK(), e.GetCurrentHealth());
            }
            if (e.IsWeapon())
            {
                return LocalizationUtils.Format(LocalizationKey.READ_CARD_ATK_DURABILITY, e.GetATK(), e.GetCurrentHealth());
            }
            if (e.IsLocation())
            {
                // Health inside the game; players call it durability
                return LocalizationUtils.Format(LocalizationKey.READ_CARD_DURABILITY, e.GetCurrentHealth());
            }
            if (e.IsHero())
            {
                var atk = e.GetATK();
                var hp = e.GetCurrentHealth();
                var armor = e.GetArmor();
                var stats = new List<string>();
                if (!AccessibleCardUtils.IsAttackHidden(card) && atk > 0)
                {
                    stats.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_ATK, atk));
                }
                if (!AccessibleCardUtils.IsArmorHidden(card) && armor > 0)
                {
                    stats.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_ARMOR, armor));
                }
                if (!AccessibleCardUtils.IsHealthHidden(card))
                {
                    stats.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_HEALTH, hp));
                }
                return AccessibleSpeechUtils.HumanizeList(stats);
            }
            return "";
        }

        private static string CardType(Entity e) => AccessibleCardUtils.GetType(e.GetCardType());

        private static string Race(Entity e) => e.GetEntityDef().GetRaceText(); // spell schools too

        private static string Faction(Entity e) => AccessibleCardUtils.GetFaction(e.GetEntityDef());

        private static string Rarity(Entity e) => AccessibleCardUtils.GetRarity(e.GetEntityDef());

        private static List<string> QuestReward(Entity e)
        {
            var rewardCardId = AccessibleCardUtils.GetRewardCardIDFromQuestCardID(e);
            return rewardCardId == null ? new List<string>() : AccessibleCardUtils.GetQuestRewardCardLines(e, rewardCardId);
        }

        // ---------- each kind of card (AccessibleTraditionalCard) ----------

        private static List<string> HeroPower(Card card)
        {
            var lines = Header(card);
            if (!AccessibleCardUtils.IsCostHidden(card))
            {
                lines.Add(AccessibleCardUtils.GetCost(card));
            }
            AccessibleCardUtils.AddLineIfExists(Description(card.GetEntity()), lines);
            return lines;
        }

        private static List<string> Quest(Card card)
        {
            var e = card.GetEntity();
            var lines = Header(card);
            AccessibleCardUtils.AddLineIfExists(Description(e), lines);
            AccessibleCardUtils.AddLineIfExists(AccessibleCardUtils.GetQuestProgressLine(e), lines);
            lines.AddRange(QuestReward(e));
            return lines;
        }

        // A Puzzle Lab puzzle (in the secret zone, like a quest): its name, goal and progress
        private static List<string> Puzzle(Card card)
        {
            var e = card.GetEntity();
            var lines = Header(card);
            AccessibleCardUtils.AddLineIfExists(Description(e), lines);
            int total = e.GetTag(GAME_TAG.PUZZLE_PROGRESS_TOTAL);
            if (total > 0)
            {
                lines.Add(GameStrings.Format("GAMEPLAY_PROGRESS_X_OF_Y", e.GetTag(GAME_TAG.PUZZLE_PROGRESS), total));
            }
            return lines;
        }

        private static List<string> SideQuest(Card card)
        {
            var e = card.GetEntity();
            var lines = Header(card);
            AccessibleCardUtils.AddLineIfExists(Description(e), lines);
            AccessibleCardUtils.AddLineIfExists(AccessibleCardUtils.GetQuestProgressLine(e), lines);
            return lines;
        }

        private static List<string> Questline(Card card)
        {
            var e = card.GetEntity();
            var lines = Header(card);
            AccessibleCardUtils.AddLineIfExists(Description(e), lines);
            AccessibleCardUtils.AddLineIfExists(AccessibleCardUtils.GetQuestProgressLine(e), lines);
            // Unity's own null checks (== null), as build 54's: a destroyed display reads as missing
            var controller = card.GetActor().GetComponent<QuestlineController>();
            var progress = controller == null ? null : controller.Field<QuestlineProgressUI>("m_QuestlineProgressUI");
            AccessibleCardUtils.AddLineIfExists(progress == null ? "" : ActiveText(progress.m_QuestDetailTextLeft), lines);
            if (progress != null)
            {
                Requirement(progress.m_QuestRequirementText1, progress.m_RequirementCheckmark1, lines);
                Requirement(progress.m_QuestRequirementText2, progress.m_RequirementCheckmark2, lines);
                Requirement(progress.m_QuestRequirementText3, progress.m_RequirementCheckmark3, lines);
            }
            lines.AddRange(QuestReward(e));
            AccessibleCardUtils.AddLineIfExists(progress == null ? "" : ActiveText(progress.m_QuestDetailTextRight), lines);
            return lines;
        }

        // The questline's part texts (left: this part, right: the next), shown only while they're on
        private static string ActiveText(UberText text) => text != null && text.gameObject.activeSelf ? text.Text : "";

        private static void Requirement(UberText text, GameObject checkmark, List<string> lines)
        {
            var req = text.Text;
            if (text.gameObject.activeSelf && req != null && req.Length > 0)
            {
                lines.Add($"{req} {LocalizationUtils.Get(checkmark.activeInHierarchy ? LocalizationKey.OPTIONS_MENU_CHECKBOX_CHECKED : LocalizationKey.OPTIONS_MENU_CHECKBOX_NOT_CHECKED)}");
            }
        }

        // A nightmare bonus says the minion it's linked to, with the bonus's own text
        private static List<string> NightmareBonus(Card card)
        {
            var e = card.GetEntity();
            var linked = GameState.Get().GetEntity(e.GetTag(GAME_TAG.TAG_SCRIPT_DATA_ENT_1));
            return linked == null ? new List<string>() : NormalCard(linked.GetCard(), e);
        }

        private static List<string> MercenaryAbility(Card card)
        {
            var e = card.GetEntity();
            var lines = new List<string>();
            var header = AccessibleSpeechUtils.SpokenName(e);
            var owner = e.GetLettuceAbilityOwner();
            if (owner != null && owner.GetSelectedLettuceAbilityID() == e.GetEntityId())
            {
                header = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_CHOSEN", "{0}, chosen", header);
            }
            int cooldown = e.GetTag(GAME_TAG.LETTUCE_CURRENT_COOLDOWN);
            if (cooldown > 0)
            {
                header = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_ON_COOLDOWN", "{0}, on cooldown for {1} |4(turn,turns)", header, cooldown);
            }
            else if (GameState.Get() != null && GameState.Get().IsInMainOptionMode() && e.IsControlledByFriendlySidePlayer() && !GameState.Get().IsValidOption(e))
            {
                header = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_CANT_USE_NOW", "{0}, can't be used now", header);
            }
            lines.Add(header);
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SPEED", "Speed {0}", e.GetCost()));
            AccessibleCardUtils.AddLineIfExists(Description(e), lines);
            int cooldownConfig = e.GetTag(GAME_TAG.LETTUCE_COOLDOWN_CONFIG);
            if (cooldownConfig > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COOLDOWN", "Cooldown {0} |4(turn,turns)", cooldownConfig));
            }
            AccessibleCardUtils.AddLineIfExists(Race(e), lines);
            return lines;
        }

        // A mercenary on the bench says its role, in the same place as on the battlefield
        private static List<string> MercenaryOnBench(Card card)
        {
            var lines = NormalCard(card, null);
            var roleName = MercenariesAccessibilityUtils.GetRoleName(card.GetEntity().GetMercenaryRole());
            if (!string.IsNullOrEmpty(roleName))
            {
                lines.Insert(Math.Min(lines.Count, 2), roleName);
            }
            return lines;
        }

        private static List<string> MercenaryInPlay(Card card)
        {
            var e = card.GetEntity();
            var lines = NormalCard(card, null);
            var extra = new List<string>();
            var roleName = MercenariesAccessibilityUtils.GetRoleName(e.GetMercenaryRole());
            if (!string.IsNullOrEmpty(roleName))
            {
                extra.Add(roleName);
            }
            int selectedAbilityId = e.GetSelectedLettuceAbilityID();
            if (selectedAbilityId > 0)
            {
                var ability = GameState.Get().GetEntity(selectedAbilityId);
                if (ability != null)
                {
                    var target = GameState.Get().GetEntity(e.GetTag(GAME_TAG.LETTUCE_SELECTED_TARGET));
                    var text = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_WILL_USE", "Will use {0}, speed {1}", AccessibleSpeechUtils.SpokenName(ability), ability.GetCost());
                    if (target != null && target != e)
                    {
                        text = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_WILL_USE_ON", "{0}, on {1}", text, target.GetName());
                    }
                    extra.Add(text);
                }
            }
            else if (e.IsControlledByFriendlySidePlayer())
            {
                extra.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_ABILITY_CHOSEN", "No ability chosen"));
            }
            lines.InsertRange(Math.Min(lines.Count, 2), extra);
            return lines;
        }

        private static List<string> Hero(Card card)
        {
            var e = card.GetEntity();
            if (e.GetZone() != TAG_ZONE.PLAY)
            {
                return HeroCard(card);
            }
            // Some Book of Heroes missions count turns to hold out instead of the hero's attack and health
            if (GameState.Get().GetGameEntity().IsTurnCounterBasedMission() && e.IsControlledByOpposingSidePlayer())
            {
                var lines = Header(card);
                lines.Add((GameState.Get().GetGameEntity() as MissionEntity).GetTurnCounterText());
                lines.Add(e.GetEntityDef().GetName());
                return lines;
            }
            return HeroInPlay(card);
        }

        private static List<string> HeroInPlay(Card card)
        {
            var e = card.GetEntity();
            var lines = Header(card);
            var resources = Resources(card);
            if (resources.Length > 0)
            {
                var effects = Effects(e);
                lines.Add(effects.Length > 0 ? $"{resources} {effects}" : resources);
            }
            else
            {
                AccessibleCardUtils.AddLineIfExists(Effects(e), lines);
            }
            lines.Add(e.GetEntityDef().GetName());
            try
            {
                if (AccessibilityUtils.IsInPvPGame())
                {
                    lines.Add(card.GetController().GetName());
                    lines.Add(GameStrings.GetClassName(e.GetClass()));
                    AccessibleCardUtils.AddLineIfExists(RankText(card), lines);
                }
            }
            catch (Exception)
            {
                // Build 54 logs this one; the shadow leaves it to build 54
            }
            return lines;
        }

        // The opponent's rank is only known to a player in Legend (the server sends it anyway)
        private static string RankText(Card card)
        {
            var controller = card.GetController();
            if (controller.GetRank() != null && (controller.IsFriendlySide() || GameState.Get().GetFriendlySidePlayer().GetRank().GetCurrentMedalForCurrentFormatType().IsLegendRank()))
            {
                return AccessibleRankedUtils.GetRankText(controller.GetRank().GetCurrentMedalForCurrentFormatType());
            }
            return null;
        }

        private static List<string> HeroCard(Card card)
        {
            var e = card.GetEntity();
            var lines = Header(card);
            lines.Add(AccessibleCardUtils.GetCost(card));
            lines.Add(CardType(e));
            lines.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_ARMOR, e.GetArmor()));
            AccessibleCardUtils.AddLineIfExists(Description(e), lines);
            try
            {
                lines.AddRange(AccessibleCardUtils.GetHeroPowerCardLinesForHeroCard(e.GetCardId()));
            }
            catch (Exception)
            {
                // Build 54 logs this one; the shadow leaves it to build 54
            }
            AccessibleCardUtils.AddLineIfExists(Rarity(e), lines);
            return lines;
        }

        private static List<string> Weapon(Card card)
        {
            var e = card.GetEntity();
            var wielded = card.GetZone()?.GetType() == typeof(ZoneWeapon);
            var lines = Header(card);
            if (!wielded)
            {
                lines.Add(AccessibleCardUtils.GetCost(card));
            }
            AccessibleCardUtils.AddLineIfExists(Resources(card), lines);
            AccessibleCardUtils.AddLineIfExists(Description(e), lines);
            if (!wielded)
            {
                lines.Add(CardType(e));
            }
            AccessibleCardUtils.AddLineIfExists(Rarity(e), lines);
            return lines;
        }

        // Minions, spells, locations...; extraEntity: a nightmare bonus's own entity, else a Dark Gift's
        private static List<string> NormalCard(Card card, Entity extraEntity)
        {
            var e = card.GetEntity();
            var zone = e.GetZone();
            var inPlay = zone == TAG_ZONE.PLAY;
            // Mercenaries have no mana, so their cost isn't read (rewrite, 21 November 2026)
            var readCost = !inPlay && zone != TAG_ZONE.SECRET && !e.IsMercenary();
            var lines = Header(card);
            if (readCost)
            {
                lines.Add(AccessibleCardUtils.GetCost(card));
            }
            var resources = Resources(card);
            if (resources.Length > 0)
            {
                if (inPlay)
                {
                    var effects = Effects(e);
                    if (effects.Length > 0)
                    {
                        resources = $"{resources} {effects}";
                    }
                }
                lines.Add(resources);
            }
            else if (inPlay)
            {
                AccessibleCardUtils.AddLineIfExists(Effects(e), lines);
            }
            AccessibleCardUtils.AddLineIfExists(Description(e), lines);
            var darkGift = e.GetTag(GAME_TAG.DARK_GIFT_ENTITY);
            if (darkGift > 1 && extraEntity == null)
            {
                extraEntity = GameState.Get().GetEntity(darkGift);
            }
            if (extraEntity != null)
            {
                lines.Add(AccessibleSpeechUtils.CombineWordsWithColon(extraEntity.GetName(), extraEntity.GetCardTextBuilder().BuildCardTextInHand(extraEntity)));
            }
            AccessibleCardUtils.AddLineIfExists(Race(e), lines);
            AccessibleCardUtils.AddLineIfExists(Faction(e), lines);
            if (e.IsMinion() && inPlay && !AccessibleGameplayUtils.IsPlayingBattlegrounds())
            {
                lines.Add(AccessibleCardUtils.GetCost(card));
            }
            if (!inPlay)
            {
                lines.Add(CardType(e));
            }
            AccessibleCardUtils.AddLineIfExists(Rarity(e), lines);
            // e.g. Colossal cards: the token's lines after the card's
            if (zone == TAG_ZONE.HAND && e.HasTag(GAME_TAG.DISPLAY_CARD_ON_MOUSEOVER))
            {
                var token = DefLoader.Get().GetEntityDef(e.GetTag(GAME_TAG.DISPLAY_CARD_ON_MOUSEOVER));
                lines.AddRange(AccessibleCardUtils.GetLinesForNormalEntityDef(token, TAG_PREMIUM.NORMAL));
            }
            return lines;
        }

        // ---------- Battlegrounds (build 54's AccessibleBattlegroundsCard) ----------

        internal static List<string> Battlegrounds(Card card)
        {
            var e = card?.GetEntity();
            if (e == null)
            {
                return null;
            }
            if (e.IsHero())
            {
                return BgHero(card);
            }
            if (e.IsHeroPower())
            {
                return HeroPower(card);
            }
            if (e.IsQuest())
            {
                return Quest(card);
            }
            if (e.IsSecret())
            {
                return e.IsControlledByFriendlySidePlayer() ? BgSpell(card) : Header(card);
            }
            if (e.IsSpell() || e.GetCardType() == TAG_CARDTYPE.BATTLEGROUND_SPELL)
            {
                return BgSpell(card);
            }
            if (e.IsBattlegroundQuestReward())
            {
                var lines = new List<string> { e.GetEntityDef().GetName() };
                AccessibleCardUtils.AddLineIfExists(Description(e), lines);
                return lines;
            }
            if (e.IsBattlegroundTrinket())
            {
                var lines = new List<string> { e.GetName() };
                if (e.GetZone() != TAG_ZONE.PLAY)
                {
                    AccessibleCardUtils.AddLineIfExists(AccessibleCardUtils.GetCost(card), lines);
                }
                lines.Add(Description(e));
                AccessibleCardUtils.AddLineIfExists(Race(e), lines);
                return lines;
            }
            return BgNormalCard(card);
        }

        // Recruitment Map -> Spell -> 3 gold -> description (a player's own secrets too)
        private static List<string> BgSpell(Card card)
        {
            var e = card.GetEntity();
            var lines = Header(card);
            if (!AccessibleCardUtils.IsCostHidden(card))
            {
                var cost = AccessibleCardUtils.GetCost(card);
                var effects = Effects(e);
                lines.Add(effects.Length > 0 ? $"{cost} {effects}" : cost);
            }
            AccessibleCardUtils.AddLineIfExists(Description(e), lines);
            AccessibleCardUtils.AddLineIfExists(CardType(e), lines);
            AccessibleCardUtils.AddLineIfExists(Race(e), lines);
            lines.Add(Tier(e.GetTag(GAME_TAG.TECH_LEVEL)));
            return lines;
        }

        // (Golden) Tarecgosa -> x attack x health -> description -> Dragon -> Tier 3 -> Minion
        private static List<string> BgNormalCard(Card card)
        {
            var e = card.GetEntity();
            var inPlay = e.GetZone() == TAG_ZONE.PLAY;
            List<string> lines;
            if (e.IsMinion())
            {
                lines = new List<string> { AccessibleCardUtils.GetInGameCardNameWithPremium(card) };
                Trailing(card, lines);
            }
            else
            {
                lines = Header(card);
            }
            if (e.GetAlternateCost() == TAG_CARD_ALTERNATE_COST.ALT_TAVERN_COIN)
            {
                lines.Add(AccessibleCardUtils.GetCost(card));
            }
            var resources = Resources(card);
            if (resources.Length > 0)
            {
                if (inPlay)
                {
                    var effects = Effects(e);
                    if (effects.Length > 0)
                    {
                        resources = $"{resources} {effects}";
                    }
                }
                lines.Add(resources);
            }
            else if (inPlay)
            {
                AccessibleCardUtils.AddLineIfExists(Effects(e), lines);
            }
            AccessibleCardUtils.AddLineIfExists(Description(e), lines);
            var darkGift = e.GetTag(GAME_TAG.DARK_GIFT_ENTITY);
            var darkEntity = darkGift == 0 ? null : GameState.Get().GetEntity(darkGift);
            if (darkEntity != null)
            {
                lines.Add(AccessibleSpeechUtils.CombineWordsWithColon(darkEntity.GetName(), darkEntity.GetCardTextBuilder().BuildCardTextInHand(darkEntity)));
            }
            AccessibleCardUtils.AddLineIfExists(Race(e), lines);
            lines.Add(Tier(e.GetTag(GAME_TAG.TECH_LEVEL)));
            AccessibleCardUtils.AddLineIfExists(CardType(e), lines);
            return lines;
        }

        private static List<string> BgHero(Card card)
        {
            var e = card.GetEntity();
            // Bob's: your tavern tier and Bob's name, while shopping
            if (AccessibleGameplayUtils.IsInBattlegroundsShopPhase() && !e.IsControlledByFriendlySidePlayer())
            {
                var friendlyTier = (TeammateBoardViewer.Get()?.IsViewingTeammate() ?? false) ? TeammateTier() : GameState.Get().GetFriendlySidePlayer().GetTag(GAME_TAG.PLAYER_TECH_LEVEL);
                return new List<string> { Tier(friendlyTier), e.GetEntityDef().GetName() };
            }
            var lines = Header(card);
            if (e.IsControlledByFriendlySidePlayer())
            {
                // Your Hero -> Tier 3 -> x health -> AFK -> your name. The teammate's hero on their board is controlled
                // by you as far as its entity says, so their tier is read from their side (rewrite, 30 November 2026)
                var board = TeammateBoardViewer.Get();
                var actor = card.GetActor();
                var teammates = board != null && actor != null && board.IsActorTeammates(actor);
                lines.Add(Tier(teammates ? TeammateTier() : card.GetController().GetTag(GAME_TAG.PLAYER_TECH_LEVEL)));
                AddResourcesAndEffects(card, lines);
                lines.Add(e.GetEntityDef().GetName());
            }
            else
            {
                // Opponent's Hero -> AFK -> Tier 3 -> x health -> their name
                lines.Add(e.GetEntityDef().GetName());
                lines.Add(Tier(e.GetTag(GAME_TAG.PLAYER_TECH_LEVEL)));
                AddResourcesAndEffects(card, lines);
            }
            if (AccessibilityUtils.IsInPvPGame())
            {
                lines.Add(card.GetController().GetName());
            }
            return lines;
        }

        private static void AddResourcesAndEffects(Card card, List<string> lines)
        {
            var resources = Resources(card);
            var effects = Effects(card.GetEntity());
            if (resources.Length > 0)
            {
                lines.Add(effects.Length > 0 ? $"{resources} {effects}" : resources);
            }
            else
            {
                AccessibleCardUtils.AddLineIfExists(effects, lines);
            }
        }

        // The teammate's tavern tier: their player tags from the game's teammate updates, else their hero in the list
        private static int TeammateTier()
        {
            int tier = TeammateBoardViewer.Get()?.GetTeammatePlayerTags()?.GetTag(GAME_TAG.PLAYER_TECH_LEVEL) ?? 0;
            return tier > 0 ? tier : BattlegroundsGameExtensions.GetTeammateTechLevelInt();
        }

        private static string Tier(int tier) => LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER, tier);
    }
}
