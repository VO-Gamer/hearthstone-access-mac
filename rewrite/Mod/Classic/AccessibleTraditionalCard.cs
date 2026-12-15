using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    class AccessibleTraditionalCard : AccessibleCard
    {
        private AccessibleTraditionalCard m_linkedCard; // see GetLinesForNightmareBonus for what this is.

        internal AccessibleTraditionalCard(AccessibleComponent parent, Card card) : base(parent, card)
        {
        }

        internal override List<string> GetLines()
        {
            var lines = Build54Lines();
            // Roadmap Phase 7, log only: the same card's lines from the rewrite's match code (Game/CardLines.cs). Each
            // card is compared again only when its words change. Subclasses that change the words (the assemble choice's
            // description) are left out.
            if (GetType() != typeof(AccessibleTraditionalCard))
            {
                return lines;
            }
            try
            {
                var card = m_card;
                var entity = card.GetEntity();
                HearthstoneAccess.Beside.Compare("match card", $"{entity.GetZone()} {entity.GetCardType()} {entity.GetEntityId()}", lines,
                    () => HearthstoneAccess.Game.CardLines.For(card), "lines");
            }
            catch (Exception)
            {
                // The comparison never gets in the way of what build 54 says
            }
            return lines;
        }

        private List<string> Build54Lines()
        {
            if (m_card.GetEntity().IsHero())
            {
                return GetLinesForHero();
            }
            else if (m_card.GetEntity().IsHeroPower())
            {
                return GetLinesForHeroPower();
            }
            else if (m_card.GetEntity().IsWeapon())
            {
                return GetLinesForWeapon();
            }
            else if (m_card.GetEntity().IsQuest())
            {
                return GetLinesForQuest();
            }
            else if (m_card.GetEntity().IsPuzzle())
            {
                return GetLinesForPuzzle();
            }
            else if (m_card.GetEntity().IsSideQuest())
            {
                return GetLinesForSideQuest();
            }
            else if (m_card.GetEntity().IsQuestline())
            {
                return GetLinesForQuestline();
            }
            else if (m_card.GetEntity().IsSecret() && !m_card.GetEntity().IsControlledByFriendlySidePlayer())
            {
                return GetLinesForOpponentSecret();
            }
            else if (m_card.GetEntity().HasTag(GAME_TAG.IS_NIGHTMARE_BONUS))
            {
                return GetLinesForNightmareBonus();
            }
            else if (m_card.GetEntity().IsLettuceAbility())
            {
                return GetLinesForMercenaryAbility();
            }
            else if (m_card.GetEntity().IsMercenary() && m_card.GetEntity().GetZone() == TAG_ZONE.PLAY)
            {
                return GetLinesForMercenaryInPlay();
            }
            else if (m_card.GetEntity().IsMercenary() && m_card.GetEntity().GetZone() == TAG_ZONE.HAND)
            {
                return GetLinesForMercenaryOnBench();
            }
            else
            {
                return GetLinesForNormalCard();
            }
        }

        // macOS port: Mercenaries
        private List<string> GetLinesForMercenaryAbility()
        {
            var entity = m_card.GetEntity();
            var lines = new List<string>();
            var header = AccessibleSpeechUtils.SpokenName(entity);

            var owner = entity.GetLettuceAbilityOwner();
            if (owner != null && owner.GetSelectedLettuceAbilityID() == entity.GetEntityId())
            {
                header = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_CHOSEN", "{0}, chosen", header);
            }

            int cooldown = entity.GetTag(GAME_TAG.LETTUCE_CURRENT_COOLDOWN);
            if (cooldown > 0)
            {
                header = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_ON_COOLDOWN", "{0}, on cooldown for {1} |4(turn,turns)", header, cooldown);
            }
            else if (GameState.Get() != null && GameState.Get().IsInMainOptionMode() && entity.IsControlledByFriendlySidePlayer() && !GameState.Get().IsValidOption(entity))
            {
                header = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_CANT_USE_NOW", "{0}, can't be used now", header);
            }
            lines.Add(header);

            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SPEED", "Speed {0}", entity.GetCost()));

            AccessibleCardUtils.AddLineIfExists(GetDescription(), lines);

            int cooldownConfig = entity.GetTag(GAME_TAG.LETTUCE_COOLDOWN_CONFIG);
            if (cooldownConfig > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COOLDOWN", "Cooldown {0} |4(turn,turns)", cooldownConfig));
            }

            AccessibleCardUtils.AddLineIfExists(GetRace(), lines);

            return lines;
        }

        // Rewrite change (agreed with the player, 21 November 2026): a mercenary on the bench says its role too, in the
        // same place as on the battlefield, so you can pick who to bring in (build 54 read bench mercenaries as plain
        // cards)
        private List<string> GetLinesForMercenaryOnBench()
        {
            var lines = GetLinesForNormalCard();
            var roleName = MercenariesAccessibilityUtils.GetRoleName(m_card.GetEntity().GetMercenaryRole());
            if (!string.IsNullOrEmpty(roleName))
            {
                lines.Insert(Math.Min(lines.Count, 2), roleName);
            }
            return lines;
        }

        private List<string> GetLinesForMercenaryInPlay()
        {
            var entity = m_card.GetEntity();
            var lines = GetLinesForNormalCard();

            var extra = new List<string>();
            var role = entity.GetMercenaryRole();
            var roleName = MercenariesAccessibilityUtils.GetRoleName(role);
            if (!string.IsNullOrEmpty(roleName))
            {
                // Rewrite change (agreed with the player, 21 November 2026): the role alone; build 54 added which
                // role it's strong against, which only matters while learning the game
                extra.Add(roleName);
            }

            int selectedAbilityId = entity.GetSelectedLettuceAbilityID();
            if (selectedAbilityId > 0)
            {
                var ability = GameState.Get().GetEntity(selectedAbilityId);
                if (ability != null)
                {
                    var target = GameState.Get().GetEntity(entity.GetTag(GAME_TAG.LETTUCE_SELECTED_TARGET));
                    var text = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_WILL_USE", "Will use {0}, speed {1}", AccessibleSpeechUtils.SpokenName(ability), ability.GetCost());
                    if (target != null && target != entity)
                    {
                        text = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_WILL_USE_ON", "{0}, on {1}", text, target.GetName());
                    }
                    extra.Add(text);
                }
            }
            else if (entity.IsControlledByFriendlySidePlayer())
            {
                extra.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_ABILITY_CHOSEN", "No ability chosen"));
            }

            int insertAt = Math.Min(lines.Count, 2);
            lines.InsertRange(insertAt, extra);
            return lines;
        }

        private List<string> GetLinesForHero()
        {
            var zone = m_card.GetEntity().GetZone();

            if (zone == TAG_ZONE.PLAY)
            {
                if (IsTurnBasedHero())
                {
                    // e.g. Some BoH missions which use x turns to hold out instead of attack/health
                    return GetLinesForTurnBasedHeroInPlayZone();
                }
                else
                {
                    return GetLinesForHeroInPlayZone();
                }
            }
            else
            {
                return GetLinesForHeroCard();
            }
        }

        private bool IsTurnBasedHero()
        {
            if (!GameState.Get().GetGameEntity().IsTurnCounterBasedMission())
            {
                return false;
            }

            return m_card.GetEntity().IsControlledByOpposingSidePlayer();
        }

        private List<string> GetLinesForTurnBasedHeroInPlayZone()
        {
            var lines = new List<string>();
            lines.AddRange(GetHeader());

            var missionEntity = GameState.Get().GetGameEntity() as MissionEntity;
            lines.Add(missionEntity.GetTurnCounterText());

            lines.Add(m_card.GetEntity().GetEntityDef().GetName());

            return lines;
        }

        private List<string> GetLinesForHeroInPlayZone()
        {
            var lines = new List<string>();
            lines.AddRange(GetHeader());

            var resources = GetResources();
            if (resources.Length > 0)
            {
                var effects = GetEffects();
                if (effects.Length > 0)
                {
                    resources = $"{resources} {effects}";
                }

                lines.Add(resources);
            }
            else
            {
                AccessibleCardUtils.AddLineIfExists(GetEffects(), lines);
            }

            lines.Add(m_card.GetEntity().GetEntityDef().GetName());

            try
			{
				if (AccessibilityUtils.IsInPvPGame())
				{
					lines.Add(m_card.GetController().GetName());
					lines.Add(GameStrings.GetClassName(m_card.GetEntity().GetClass()));
                    AccessibleCardUtils.AddLineIfExists(GetRankText(), lines);
				}
			}
            catch (Exception e)
			{
                AccessibilityUtils.LogFatalError(e);
			}


			return lines;
        }

        private string GetRankText()
        {
            // We're only supposed to know the opponent's rank if we're in legend, however the server sends it regardless.

            var controller = m_card.GetController();
            if (controller.GetRank() != null && (controller.IsFriendlySide() || GameState.Get().GetFriendlySidePlayer().GetRank().GetCurrentMedalForCurrentFormatType().IsLegendRank()))
            {
                return AccessibleRankedUtils.GetRankText(controller.GetRank().GetCurrentMedalForCurrentFormatType());
            }
            return null;
        }

		private List<string> GetLinesForHeroCard()
        {
            var lines = new List<string>();
            lines.AddRange(GetHeader());
            lines.Add(AccessibleCardUtils.GetCost(m_card));
            lines.Add(GetCardType());

            var armor = m_card.GetEntity().GetArmor();

            lines.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_ARMOR, armor));

            AccessibleCardUtils.AddLineIfExists(GetDescription(), lines);

            try
            {
                lines.AddRange(AccessibleCardUtils.GetHeroPowerCardLinesForHeroCard(m_card.GetEntity().GetCardId()));
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }

            AccessibleCardUtils.AddLineIfExists(GetRarity(), lines);

            return lines;
        }

        private List<string> GetLinesForWeapon()
        {
            var isWielded = m_card.GetZone()?.GetType() == typeof(ZoneWeapon);

            var lines = new List<string>();
            lines.AddRange(GetHeader());

            if (!isWielded)
            {
                lines.Add(AccessibleCardUtils.GetCost(m_card));
            }

            AccessibleCardUtils.AddLineIfExists(GetResources(), lines);
            AccessibleCardUtils.AddLineIfExists(GetDescription(), lines);

            if (!isWielded)
            {
                lines.Add(GetCardType());
            }

            AccessibleCardUtils.AddLineIfExists(GetRarity(), lines);

            return lines;
        }

        private List<string> GetLinesForNightmareBonus()
        {
            if (m_linkedCard == null)
            {
                Entity linkedEntity = GameState.Get().GetEntity(m_card.GetEntity().GetTag(GAME_TAG.TAG_SCRIPT_DATA_ENT_1));
                if (linkedEntity == null)
                {
                    AccessibilityUtils.LogFatalError($"Entity {m_card.GetEntity().GetEntityId()} has IS_BIGHTMARE_BONUS but no linked entity!");
                    return new List<string>();
                }
                m_linkedCard = new AccessibleTraditionalCard(m_parent, linkedEntity.GetCard());
            }

            // Note: linkedCard is always a minion
            return m_linkedCard.GetLinesForNormalCard(m_card.GetEntity());
        }

        private List<string> GetLinesForNormalCard(Entity extraEntity = null)
        {
            var zone = m_card.GetEntity().GetZone();
            var isInPlayZone = zone == TAG_ZONE.PLAY;
            var isInSecretZone = zone == TAG_ZONE.SECRET;
            // Rewrite change (agreed with the player, 21 November 2026): mercenaries have no mana, so their cost isn't
            // read (build 54 read it for benched mercenaries)
            var shouldReadCost = !isInPlayZone && !isInSecretZone && !m_card.GetEntity().IsMercenary();

            var lines = new List<string>();
            lines.AddRange(GetHeader());

            if (shouldReadCost)
            {
                lines.Add(AccessibleCardUtils.GetCost(m_card));
            }

            var resources = GetResources();
            if (resources.Length > 0)
            {
                if (isInPlayZone)
                {
                    var effects = GetEffects();
                    if (effects.Length > 0)
                    {
                        resources = $"{resources} {effects}";
                    }
                }

                lines.Add(resources);
            }
            else if (isInPlayZone)
            {
                AccessibleCardUtils.AddLineIfExists(GetEffects(), lines);
            }

            AccessibleCardUtils.AddLineIfExists(GetDescription(), lines);

            var darkGiftEntity = m_card.GetEntity().GetTag(GAME_TAG.DARK_GIFT_ENTITY);
            if (darkGiftEntity > 1 && extraEntity == null)
            {
                extraEntity = GameState.Get().GetEntity(darkGiftEntity);
            }

            if (extraEntity != null)
            {
                var textInHand = extraEntity.GetCardTextBuilder().BuildCardTextInHand(extraEntity);
                lines.Add(AccessibleSpeechUtils.CombineWordsWithColon(extraEntity.GetName(), textInHand));
            }

            AccessibleCardUtils.AddLineIfExists(GetRace(), lines); // Handles spell school as well
            AccessibleCardUtils.AddLineIfExists(GetFaction(), lines);

            if (m_card.GetEntity().IsMinion() && isInPlayZone && !AccessibleGameplayUtils.IsPlayingBattlegrounds())
            {
                lines.Add(AccessibleCardUtils.GetCost(m_card));
            }

            if (!isInPlayZone)
            {
                lines.Add(GetCardType());
            }

            AccessibleCardUtils.AddLineIfExists(GetRarity(), lines);

            // e.g. Colossal cards (token)
            if (m_card.GetEntity().GetZone() == TAG_ZONE.HAND && m_card.GetEntity().HasTag(GAME_TAG.DISPLAY_CARD_ON_MOUSEOVER))
			{
                m_pageTwoIndex = lines.Count;
                var tokenEntityDef = DefLoader.Get().GetEntityDef(m_card.GetEntity().GetTag(GAME_TAG.DISPLAY_CARD_ON_MOUSEOVER));

                lines.AddRange(AccessibleCardUtils.GetLinesForNormalEntityDef(tokenEntityDef, TAG_PREMIUM.NORMAL));
			}

            return lines;
        }

        private List<string> GetLinesForSideQuest()
        {
            var lines = new List<string>();
            lines.AddRange(GetHeader());

            AccessibleCardUtils.AddLineIfExists(GetDescription(), lines);
            AccessibleCardUtils.AddLineIfExists(GetQuestProgress(), lines);

            return lines;
        }

        private List<string> GetLinesForQuestline()
        {
            var lines = new List<string>();
            lines.AddRange(GetHeader());

            AccessibleCardUtils.AddLineIfExists(GetDescription(), lines);

            AccessibleCardUtils.AddLineIfExists(GetQuestProgress(), lines);
            AccessibleCardUtils.AddLineIfExists(GetQuestlinePart(), lines);
            lines.AddRange(GetQuestlineProgress());
            lines.AddRange(GetQuestReward());
            AccessibleCardUtils.AddLineIfExists(GetNextQuestlinePart(), lines);

            return lines;
        }

        private string GetQuestlinePart()
        {
            var questlineController = m_card.GetActor().GetComponent<QuestlineController>();

            if (questlineController == null)
            {
                return "";
            }

            var questlineProgressUI = questlineController.Field<QuestlineProgressUI>("m_QuestlineProgressUI");

            if (questlineProgressUI == null)
            {
                return "";
            }

            if (questlineProgressUI.m_QuestDetailTextLeft.gameObject.activeSelf)
            {
                return questlineProgressUI.m_QuestDetailTextLeft.Text;
            }

            return "";
        }

        private string GetNextQuestlinePart()
        {
            var questlineController = m_card.GetActor().GetComponent<QuestlineController>();

            if (questlineController == null)
            {
                return "";
            }

            var questlineProgressUI = questlineController.Field<QuestlineProgressUI>("m_QuestlineProgressUI");

            if (questlineProgressUI == null)
            {
                return "";
            }

            if (questlineProgressUI.m_QuestDetailTextRight.gameObject.activeSelf)
            {
                return questlineProgressUI.m_QuestDetailTextRight.Text;
            }

            return "";
        }

        private List<string> GetQuestlineProgress()
        {
            var ret = new List<string>();

            var questlineController = m_card.GetActor().GetComponent<QuestlineController>();

            if (questlineController == null)
            {
                return ret;
            }

            var questlineProgressUI = questlineController.Field<QuestlineProgressUI>("m_QuestlineProgressUI");

            if (questlineProgressUI == null)
            {
                return ret;
            }

            var req1Text = questlineProgressUI.m_QuestRequirementText1.Text;
            var req2Text = questlineProgressUI.m_QuestRequirementText2.Text;
            var req3Text = questlineProgressUI.m_QuestRequirementText3.Text;

            if (questlineProgressUI.m_QuestRequirementText1.gameObject.activeSelf && req1Text != null && req1Text.Length > 0)
            {
                ret.Add(FormatQuestlineRequirementText(req1Text, questlineProgressUI.m_RequirementCheckmark1));
            }

            if (questlineProgressUI.m_QuestRequirementText2.gameObject.activeSelf && req2Text != null && req2Text.Length > 0)
            {
                ret.Add(FormatQuestlineRequirementText(req2Text, questlineProgressUI.m_RequirementCheckmark2));
            }

            if (questlineProgressUI.m_QuestRequirementText3.gameObject.activeSelf && req3Text != null && req3Text.Length > 0)
            {
                ret.Add(FormatQuestlineRequirementText(req3Text, questlineProgressUI.m_RequirementCheckmark3));
            }

            return ret;
        }

        private string FormatQuestlineRequirementText(string reqText, GameObject reqCheckmark)
        {
            if (reqCheckmark.activeInHierarchy)
            {
                return $"{reqText} {LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_CHECKBOX_CHECKED)}";
            }
            else
            {
                return $"{reqText} {LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_CHECKBOX_NOT_CHECKED)}";
            }
        }

        private string GetRarity()
        {
            return AccessibleCardUtils.GetRarity(m_card.GetEntity().GetEntityDef());
        }
    }
}
