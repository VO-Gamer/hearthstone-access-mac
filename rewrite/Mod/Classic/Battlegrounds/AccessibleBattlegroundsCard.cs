using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Accessibility
{
    class AccessibleBattlegroundsCard : AccessibleCard
    {
        internal AccessibleBattlegroundsCard(AccessibleComponent parent, Card card) : base(parent, card)
        {
        }

        internal override List<string> GetLines()
        {
            var lines = Build54Lines();
            // Roadmap Phase 7, log only: the same card's lines from the rewrite's match code (Game/CardLines.cs). Each
            // card is compared again only when its words change. Subclasses that change the words (the assemble choice's
            // description) are left out.
            if (GetType() != typeof(AccessibleBattlegroundsCard))
            {
                return lines;
            }
            try
            {
                var card = m_card;
                var entity = card.GetEntity();
                HearthstoneAccess.Beside.Compare("battlegrounds card", $"{entity.GetZone()} {entity.GetCardType()} {entity.GetEntityId()}", lines,
                    () => HearthstoneAccess.Game.CardLines.Battlegrounds(card), "lines");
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
            else if (m_card.GetEntity().IsQuest())
            {
                return GetLinesForQuest();
            }
            else if (m_card.GetEntity().IsSecret())
            {
                if (m_card.GetEntity().IsControlledByFriendlySidePlayer())
                {
                    return GetLinesForSpell();
                }
                else
                {
                    return GetLinesForOpponentSecret();
                }
            }
            else if (m_card.GetEntity().IsSpell() || m_card.GetEntity().GetCardType() == TAG_CARDTYPE.BATTLEGROUND_SPELL)
            {
                return GetLinesForSpell();
            }
            else if (m_card.GetEntity().IsBattlegroundQuestReward())
            {
                return GetLinesForBattlegroundsQuestReward();
            }
            else if (m_card.GetEntity().IsBattlegroundTrinket())
            {
                return GetLinesForBattlegroundsTrinket();
            }
            else
            {
                return GetLinesForNormalCard();
            }
        }

        private List<string> GetLinesForBuddyMeter()
        {
            var ret = new List<string>();

            var heroCard = GameState.Get().GetFriendlySidePlayer().GetHero();

            var progress = heroCard.GetTag(GAME_TAG.BACON_HERO_BUDDY_PROGRESS);
            ret.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_BUDDY_METER, progress));

            ret.AddRange(AccessibleCardUtils.GetHeroBuddyCardLinesForHeroCard(heroCard));

            return ret;
        }

        private List<string> GetLinesForSpell()
        {
            // Recruitment Map -> Spell -> 3 gold -> description
            // Note: Handles player secrets as well

            var lines = new List<string>();
            lines.AddRange(GetHeader());

            if (!AccessibleCardUtils.IsCostHidden(m_card))
            {
                var cost = AccessibleCardUtils.GetCost(m_card);
                var effects = GetEffects();
                if (effects.Length > 0)
                {
                    cost += $" {effects}";
                }
                lines.Add(cost);
            }

            AccessibleCardUtils.AddLineIfExists(GetDescription(), lines);

            AccessibleCardUtils.AddLineIfExists(GetCardType(), lines);
            AccessibleCardUtils.AddLineIfExists(GetRace(), lines); // Handles spell school as well
            lines.Add(GetTier());

            return lines;
        }

        private List<string> GetLinesForNormalCard()
        {
            // (Golden) Tarecgosa -> x atk x health -> description -> Dragon -> Tier 3 -> Minion (handles buddy as well if necessary)

            var zone = m_card.GetEntity().GetZone();
            var isInPlayZone = zone == TAG_ZONE.PLAY;

            var lines = new List<string>();
            lines.AddRange(GetHeaderWithRarity());

            if (m_card.GetEntity().GetAlternateCost() == TAG_CARD_ALTERNATE_COST.ALT_TAVERN_COIN)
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

            AccessibleCardUtils.AddLineIfExists(GetDarkGift (), lines);

            AccessibleCardUtils.AddLineIfExists(GetRace(), lines); // Handles spell school as well

            lines.Add(GetTier());

            AccessibleCardUtils.AddLineIfExists(GetCardType(), lines);

            return lines;
        }

        private List<string> GetLinesForHero()
        {
            if (IsControlledByTavernBob())
            {
                return GetLinesForTavernBob();
            }

            return GetLinesForHeroInPlayZone();
        }

        private List<string> GetLinesForChooseHero()
        {
            var lines = new List<string>();

            var entity = m_card.GetEntity();

            lines.Add(entity.GetName());

            var armor = entity.GetArmor();

            if (armor > 0)
            {
                lines.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_ARMOR, armor));
            }

            try
            {
                var cardId = entity.GetCardId();
                lines.AddRange(AccessibleCardUtils.GetHeroPowerCardLinesForHeroCard(cardId));
                if (GameState.Get().BattlegroundAllowBuddies())
                {
                    lines.AddRange(AccessibleCardUtils.GetHeroBuddyCardLinesForHeroCard(entity));
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }

            return lines;
        }

        private List<string> GetLinesForHeroInPlayZone()
        {
            if (m_card.GetEntity().IsControlledByFriendlySidePlayer())
            {
                return GetLinesForPlayerHero();
            }
            else
            {
                return GetLinesForOpponentHero();
            }
        }

        private List<string> GetLinesForOpponentHero()
        {
            // Opponent's Hero -> AFK -> Tier 3 -> x health -> <player name>
            var lines = new List<string>();
            lines.AddRange(GetHeader());

            lines.Add(m_card.GetEntity().GetEntityDef().GetName());

            lines.Add(FormatTier(m_card.GetEntity().GetTag(GAME_TAG.PLAYER_TECH_LEVEL)));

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

            if (AccessibilityUtils.IsInPvPGame())
            {
                lines.Add(m_card.GetController().GetName());
            }

            return lines;
        }

        private List<string> GetLinesForPlayerHero()
        {
            // Your Hero -> Tier 3 -> x health -> AFK -> <player name>
            var lines = new List<string>();
            lines.AddRange(GetHeader());

            lines.Add(GetControllerTier());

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

            if (AccessibilityUtils.IsInPvPGame())
            {
                lines.Add(m_card.GetController().GetName());
            }

            return lines;
        }

        private List<string> GetLinesForTavernBob()
        {
            var lines = new List<string>();

            lines.Add(GetFriendlySidePlayerTier());

            lines.Add(m_card.GetEntity().GetEntityDef().GetName());

            return lines;
        }

        private string GetControllerTier()
        {
            // Rewrite fix (player report, 30 November 2026): the teammate's hero on their board is controlled by you as
            // far as the game's entity says, so V read your own tier there
            if (IsTeammatesCard())
            {
                return FormatTier(TeammateTier());
            }
            return GetPlayerTier(m_card.GetController());
        }

        private bool IsTeammatesCard()
        {
            var board = TeammateBoardViewer.Get();
            var actor = m_card.GetActor();
            return board != null && actor != null && board.IsActorTeammates(actor);
        }

        // The teammate's tavern tier: their player tags from the game's teammate updates (what their board shows),
        // else their hero in the player list
        private static int TeammateTier()
        {
            int tier = TeammateBoardViewer.Get()?.GetTeammatePlayerTags()?.GetTag(GAME_TAG.PLAYER_TECH_LEVEL) ?? 0;
            return tier > 0 ? tier : BattlegroundsGameExtensions.GetTeammateTechLevelInt();
        }

        private string GetFriendlySidePlayerTier()
        {
            if (TeammateBoardViewer.Get()?.IsViewingTeammate() ?? false)
            {
                return FormatTier(TeammateTier());
            }
            return GetPlayerTier(GameState.Get().GetFriendlySidePlayer());
        }

        private string GetPlayerTier(Player player)
        {
            return FormatTier(player.GetTag(GAME_TAG.PLAYER_TECH_LEVEL));
        }

        private string GetTier()
        {
            return FormatTier(m_card.GetEntity().GetTag(GAME_TAG.TECH_LEVEL));
        }

        private string FormatTier(int tier)
        {
            return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER, tier);
        }

        private bool IsControlledByTavernBob()
        {
            return AccessibleGameplayUtils.IsInBattlegroundsShopPhase() && !m_card.GetEntity().IsControlledByFriendlySidePlayer();
        }

        private List<string> GetHeaderWithRarity()
        {
            if (!m_card.GetEntity().IsMinion())
            {
                return GetHeader();
            }

            var ret = new List<string>();

            ret.Add(AccessibleCardUtils.GetInGameCardNameWithPremium(m_card));

            AddTrailingHeader(ret);

            return ret;
        }

        // Used for quickly describing the opponent's board when combat phase starts
        public string GetMinionSummary()
        {
            var name = AccessibleCardUtils.GetInGameCardNameWithPremium(m_card);

            var effects = GetEffectsNotInEntityDef();
            var resources = GetResources();

            return $"{name} {resources} {effects}";
        }

        protected List<string> GetLinesForBattlegroundsQuestReward()
        {
            var lines = new List<string>();
            lines.Add(m_card.GetEntity().GetEntityDef().GetName());

            AccessibleCardUtils.AddLineIfExists(GetDescription(), lines);

            return lines;
        }

        private List<string> GetLinesForBattlegroundsTrinket()
        {
            var ret = new List<string>();
            ret.Add(m_card.GetEntity().GetName());
            if (m_card.GetEntity().GetZone() != TAG_ZONE.PLAY)
            {
                AccessibleCardUtils.AddLineIfExists(AccessibleCardUtils.GetCost(m_card), ret);
            }
            ret.Add(GetDescription());
            AccessibleCardUtils.AddLineIfExists(GetRace(), ret); // Handles spell school as well
            return ret;
        }

        private string GetDarkGift()
        {
            var darkEntityId = m_card.GetEntity().GetTag(GAME_TAG.DARK_GIFT_ENTITY);
            if (darkEntityId == 0)
            {
                return null;
            }

            var darkEntity = GameState.Get().GetEntity(darkEntityId);
            if (darkEntity == null)
            {
                return null;
            }

            var text = darkEntity.GetCardTextBuilder().BuildCardTextInHand(darkEntity);
            return AccessibleSpeechUtils.CombineWordsWithColon(darkEntity.GetName(), text);
        }

        }
}
