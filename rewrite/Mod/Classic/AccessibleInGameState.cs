using Assets;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using static Accessibility.AccessibleSpeechUtils;

namespace Accessibility
{
    class AccessibleInGameState
    {
        private class EntitySpeech : IEquatable<EntitySpeech>
        {
            public string SingularSpeech { get; private set; }
            public string PluralSpeech { get; private set; }

            public EntitySpeech(string speech)
            {
                SingularSpeech = PluralSpeech = speech;
            }

            public EntitySpeech(string singularSpeech, string pluralSpeech)
            {
                SingularSpeech = singularSpeech;
                PluralSpeech = pluralSpeech;
            }

            public bool Equals(EntitySpeech other)
            {
                return SingularSpeech.Equals(other.SingularSpeech) && PluralSpeech.Equals(other.PluralSpeech);
            }

            public override bool Equals(object obj)
            {
                return Equals(obj as EntitySpeech);
            }

            public override int GetHashCode()
            {
                return SingularSpeech.GetHashCode() ^ PluralSpeech.GetHashCode();
            }

            public override string ToString()
            {
                return $"Singular={SingularSpeech} ; Plural={PluralSpeech}";
            }
        }

		private class EntityDiff
        {
            private Entity m_before, m_after;

            private bool m_died;
            private bool m_transformed;
            private bool m_revealed;
            private int m_healedAmt;
            private int m_healthDiff;
            private int m_armorDiff;
            private int m_atkDiff;
            private bool m_becameInvulnerable;
            private bool m_becameImmune;

            private string m_descSingular;
            private string m_descPlural;

            internal EntityDiff(Entity before, Entity after, AccessibleInGameState gameStateBefore, AccessibleInGameState gameStateAfter)
            {
                m_before = before;
                m_after = after;

                m_died = HasDied(before, after);
                m_transformed = HasTransformed(before, after);
                m_revealed = HasRevealed(before, after);
                m_healedAmt = Math.Abs(Math.Min(after.GetDamage() - before.GetDamage(), 0));
                // Damage or healing the Mercenaries sentence already said ("..., dealing 8 damage")
                m_amountAlreadySaid = s_amountsAlreadySaid != null && s_amountsAlreadySaid.Contains(after.GetEntityId());
                if (m_amountAlreadySaid)
                {
                    m_healedAmt = 0;
                }
                m_healthDiff = after.GetHealth() - before.GetHealth();
                m_armorDiff = after.GetArmor() - before.GetArmor();
                m_atkDiff = after.GetATK() - before.GetATK();
                m_becameInvulnerable = before.CanBeAttacked() && !after.CanBeAttacked();
                m_becameImmune = !before.IsImmune() && after.IsImmune();

                InitDiffDescriptions();
            }

            private bool m_amountAlreadySaid;

            private int GetDamageTaken()
            {
                if (m_amountAlreadySaid)
                {
                    return 0;
                }
                if (m_after.IsCharacter())
                {
                    var afterDmg = m_after.GetDamage();
                    var beforeDmg = m_before.GetDamage();

                    var dmgTaken = 0;

                    if (afterDmg > beforeDmg)
                    {
                        dmgTaken += afterDmg - beforeDmg;
                    }

                    return dmgTaken;
                }
                else if (m_after.IsWeapon())
                {
                    var afterDurability = m_after.GetCurrentHealth();
                    var beforeDurability = m_before.GetCurrentHealth();

                    if (afterDurability < beforeDurability)
                    {
                        return beforeDurability - afterDurability;
                    }
                }

                return 0;
            }

            internal List<string> GetRawDiff()
            {
                var ret = new List<string>();

                var beforeTags = m_before.GetTags().GetMap();
                var afterTags = m_after.GetTags().GetMap();

                foreach (var beforeEntry in beforeTags)
                {
                    int tag = beforeEntry.Key;
                    int beforeVal = beforeEntry.Value;

                    if (!afterTags.ContainsKey(tag))
                    {
                        ret.Add($"--- {GetTagName(tag)} ({beforeVal})");
                    }
                    else
                    {
                        int afterVal = afterTags[tag];

                        if (beforeVal != afterVal)
                        {
                            ret.Add($"CCC {GetTagName(tag)}: {beforeVal} -> {afterVal}");
                        }
                    }
                }

                foreach (var afterEntry in afterTags)
                {
                    int tag = afterEntry.Key;
                    int afterVal = afterEntry.Value;
                    if (!beforeTags.ContainsKey(tag))
                    {
                        ret.Add($"+++ {GetTagName(tag)}={afterVal}");
                    }
                }

                return ret;
            }

            private string GetTagName(int tag)
            {
                var ret = Enum.GetName(typeof(GAME_TAG), tag);

                if (ret == null)
                {
                    ret = tag.ToString();
                }

                return ret;
            }

            internal int GetEntityId()
            {
                return m_before.GetEntityId();
            }

            internal bool HasDied()
            {
                return m_died;
            }

            private static bool IsInvalid(Entity entity)
            {
                return entity.GetCardType() == TAG_CARDTYPE.INVALID;
            }

            private static bool IsDead(Entity entity)
            {
                return IsAbleToLive(entity) && IsDeadZone(entity.GetZone());
            }

            private static bool IsAlive(Entity entity)
            {
                return IsAbleToLive(entity) && IsAliveZone(entity.GetZone());
            }

            private static bool IsDeadZone(TAG_ZONE zone)
            {
                return zone == TAG_ZONE.GRAVEYARD || zone == TAG_ZONE.REMOVEDFROMGAME || zone == TAG_ZONE.SETASIDE;
            }

            private static bool IsAliveZone(TAG_ZONE zone)
            {
                return zone == TAG_ZONE.PLAY || zone == TAG_ZONE.SECRET; //  E.g. in-hand cards are not "alive"
            }

            private static bool IsAbleToLive(Entity entity)
            {
                return entity.IsCharacter() || entity.IsWeapon() || entity.IsObjective() || entity.IsLocation();
            }

            internal EntitySpeech GetDeathSpeech()
            {
                if (m_before.IsWeapon())
                {
                    if (m_after.GetController().GetWeaponCard() == null)
                    {
                        return new EntitySpeech(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_WEAPON_BROKE));
                    }
                    else
                    {
                        return new EntitySpeech("");
                    }
                }
                else if (m_after.IsObjective())
                {
                    return new EntitySpeech(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_AURA_FADED), LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_AURAS_FADED));
                }
                else if (m_after.IsLocation())
                {
                    return new EntitySpeech(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_LOCATION_WAS_DESTROYED), LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_LOCATIONS_WERE_DESTROYED));
                }
                else
                {
                    return new EntitySpeech(
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_DIED),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_DIED)
                    );
                }
            }

            private static bool HasDied(Entity before, Entity after)
            {
                var died = IsAlive(before) && IsDead(after);

                if (!died)
                {
                    return false;
                }

                if (after.IsWeapon() && after.GetController().GetWeaponCard() == null)
                {
                    s_heroWeaponBroke.Add(after.GetController().GetHero());
                }

                if (before.IsHero() && before.GetZone() == TAG_ZONE.PLAY && after.GetZone() == TAG_ZONE.SETASIDE)
                {
                    return false; // Hero card
                }

                return true;
            }

            internal bool HasChanges()
            {
                return !m_died && !m_transformed && GetDiffDescription().SingularSpeech.Length > 0;
            }

            internal Entity GetBeforeEntity()
            {
                return m_before;
            }

            internal Entity GetAfterEntity()
            {
                return m_after;
            }

            internal EntitySpeech GetTransformedSpeech()
            {
                return new EntitySpeech(
                    LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_TRANSFORMED, GetEntityName(m_after)),
                    LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_TRANSFORMED, GetEntityName(m_after))
                );
            }

            internal bool HasTransformed()
            {
                return m_transformed;
            }

            private bool HasTransformed(Entity before, Entity after)
            {
                if (m_died || m_before.GetZone() != m_after.GetZone())
                {
                    return false;
                }

                var afterEntityName = GetEntityName(m_after);
                var beforeEntityName = GetEntityName(m_before);

                return !HasRevealed(before, after) && !afterEntityName.Equals(beforeEntityName);
            }

            private bool HasRevealed(Entity before, Entity after)
            {
                var afterEntityName = GetEntityName(m_after);
                var beforeEntityName = GetEntityName(m_before);

                return before.GetZone() == TAG_ZONE.SECRET && !MovedZone() && !afterEntityName.Equals(beforeEntityName);
            }

            internal bool MovedZone()
            {
                return !m_died && (m_before.GetZone() != m_after.GetZone()) || (m_before.GetController() != m_after.GetController());
            }

            internal EntitySpeech GetDiffDescription()
            {
                return new EntitySpeech(m_descSingular, m_descPlural);
            }

            private void InitDiffDescriptions()
            {
                if (m_died || m_transformed || m_revealed || IsHeroCardBeingPlayed())
                {
                    m_descSingular = m_descPlural = "";
                    return;
                }

                if (IsInvalid(m_before) || IsInvalid(m_after))
                {
                    m_descSingular = m_descPlural = "";
                    return;
                }

                if (IsDead(m_before) && IsDead(m_after))
                {
                    // Has been dead for a while
                    m_descSingular = m_descPlural = "";
                    return;
                }

                if (MovedZone() && (m_after.GetZone() != TAG_ZONE.PLAY))
                {
                    // We don't want to call out stat changes in things like return to hand
                    m_descSingular = m_descPlural = "";
                    return;
                }

                List<string> sDescriptions = new List<string>();
                List<string> pDescriptions = new List<string>();
                List<string> sGainedDescriptions = new List<string>();
                List<string> pGainedDescriptions = new List<string>();
                List<string> sLostDescriptions = new List<string>();
                List<string> pLostDescriptions = new List<string>();

                bool gainedAtk = m_atkDiff > 0;
                bool lostAtk = m_atkDiff < 0;
                bool gainedHealth = m_healthDiff > 0;
                bool lostHealth = m_healthDiff < 0;
                bool gainedArmor = m_armorDiff > 0;
                bool lostArmor = m_armorDiff < 0;

                int dmgTaken = GetDamageTaken();

                if (lostArmor && ShouldDescribeStatChanges())
                {
                    // Armor first so make sure we say "lost 2 armor and took 3 damage" instead of the other way around with the rest of the stats
                    var lostArmorDescription = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_ARMOR, Math.Abs(m_armorDiff));
                    sDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_LOST_STATS, lostArmorDescription));
                    pDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_LOST_STATS, lostArmorDescription));
                }

                if (dmgTaken > 0 && !m_after.IsWeapon() && ShouldDescribeStatChanges())
                {
                    sDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_TOOK_N_DAMAGE, dmgTaken));
                    pDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_TOOK_N_DAMAGE, dmgTaken));
                }

                if (m_healedAmt > 0 && ShouldDescribeStatChanges())
                {
                    if (m_after.IsWeapon())
                    {
                        // You can never have more than 1 weapon at once
                        sGainedDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_DURABILITY, m_healedAmt));
                    }
                    else
                    {
                        sDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_RECOVERED_N_HEALTH, m_healedAmt));
                        pDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_RECOVERED_N_HEALTH, m_healedAmt));
                    }
                }

                if (m_becameInvulnerable && !AccessibleGameplayUtils.IsPlayingTutorial() && !m_becameImmune) // Heroes and minions become invulnerable randomly in tutorial games for some reason (even though they wouldn't even get hit)
                {
                    // Don't call out invulnerable + immune e.g. Divine Bell in Garrosh BoH 7
                    sDescriptions.Add(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_BECAME_INVULNERABLE));
                    pDescriptions.Add(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_INVULNERABLE));
                }

                if (!AccessibleCardUtils.IsCursed(m_before) && AccessibleCardUtils.IsCursed(m_after))
				{
                    sDescriptions.Add(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_WAS_CURSED));
                    pDescriptions.Add(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_WERE_CURSED));
				}
                if (!m_before.HasTag(GAME_TAG.VALEERASHADOW) && m_after.HasTag(GAME_TAG.VALEERASHADOW))
                {
                    sDescriptions.Add(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_WAS_HAUNTED));
                    pDescriptions.Add(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_WERE_HAUNTED));
                }
                if (m_after.IsLocation() && m_before.IsExhausted() && !m_after.IsExhausted())
                {
                    sDescriptions.Add(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_LOCATION_REOPENED));
                    pDescriptions.Add(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_LOCATIONS_REOPENED));
                }
                if (!m_before.IsSilenced() && m_after.IsSilenced())
                {
                    sDescriptions.Add(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_BECAME_SILENCED));
                    pDescriptions.Add(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_SILENCED));
                }
                else
                {
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasTaunt(), m_after.HasTaunt(), LocalizedText.GLOBAL_TAUNT);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasTag(GAME_TAG.ELUSIVE), m_after.HasTag(GAME_TAG.ELUSIVE), LocalizedText.GLOBAL_ELUSIVE);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasDeathrattle(), m_after.HasDeathrattle(), LocalizedText.GLOBAL_DEATHRATTLE);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasBattlecry(), m_after.HasBattlecry(), LocalizedText.GLOBAL_BATTLECRY);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasCharge(), m_after.HasCharge(), LocalizedText.GLOBAL_CHARGE);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasLifesteal(), m_after.HasLifesteal(), LocalizedText.GLOBAL_LIFESTEAL);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasRush(), m_after.HasRush(), LocalizedText.GLOBAL_RUSH);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasWindfury(), m_after.HasWindfury(), LocalizedText.GLOBAL_WINDFURY);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasDivineShield(), m_after.HasDivineShield(), LocalizedText.GLOBAL_DIVINE_SHIELD);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.IsFreeze(), m_after.IsFreeze(), LocalizedText.GLOBAL_FREEZE);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasReborn(), m_after.HasReborn(), LocalizedText.GLOBAL_REBORN);
                    AddGainedOrLostDescriptionIfExists(sDescriptions, pDescriptions, m_before.IsDormant(), m_after.IsDormant(),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_BECAME_DORMANT),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_DORMANT),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_NO_LONGER_DORMANT),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_DORMANT));
                    AddGainedOrLostDescriptionIfExists(sDescriptions, pDescriptions, m_before.IsFrozen(), m_after.IsFrozen(),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_BECAME_FROZEN),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_FROZEN),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_NO_LONGER_FROZEN),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_FROZEN));

                    if (ShouldReadImmunityChanges())
                    {
                        AddGainedOrLostDescriptionIfExists(sDescriptions, pDescriptions, m_before.IsImmune(), m_after.IsImmune(),
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_BECAME_IMMUNE),
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_IMMUNE),
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_NO_LONGER_IMMUNE),
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_IMMUNE));
                    }

                    AddGainedOrLostDescriptionIfExists(sDescriptions, pDescriptions, m_before.IsMagnet(), m_after.IsMagnet(),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_BECAME_MAGNETIC),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_MAGNETIC),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_NO_LONGER_MAGNETIC),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_MAGNETIC));
                    AddGainedOrLostDescriptionIfExists(sDescriptions, pDescriptions, m_before.IsPoisonous(), m_after.IsPoisonous(),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_BECAME_POISONOUS),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_POISONOUS),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_NO_LONGER_POISONOUS),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_POISONOUS));
                    AddGainedDescriptionIfExists(sDescriptions, pDescriptions, m_before.IsStealthed(), m_after.IsStealthed(),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_BECAME_STEALTHED),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_STEALTHED));
                }

                if (ShouldDescribeStatChanges())
                {
                    // Handle weapons to prevent spam on sheathe/unsheathe/break
                    if (lostAtk && s_heroSheathedWeapon.Contains(m_after))
                    {
                        lostAtk = false;
                        s_heroSheathedWeapon.Remove(m_after);
                        AccessibilityUtils.LogDebug("WEP Ignoring lostAtk due to sheathe");
                    }
                    else if (lostAtk && s_heroWeaponBroke.Contains(m_after))
                    {
                        lostAtk = false;
                        s_heroWeaponBroke.Remove(m_after);
                        AccessibilityUtils.LogDebug("WEP Ignoring lostAtk due to broken weapon");
                    }
                    else if (gainedAtk && s_heroUnsheathedWeapon.Contains(m_after))
                    {
                        gainedAtk = false;
                        s_heroUnsheathedWeapon.Remove(m_after);
                        AccessibilityUtils.LogDebug("WEP Ignoring gainAtk due to unsheathe");
                    }

                    // Normal stats
                    if (gainedAtk)
                    {
                        sGainedDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_ATTACK, m_atkDiff));
                        pGainedDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_ATTACK, m_atkDiff));
                    }
                    else if (lostAtk)
                    {
                        sLostDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_ATTACK, Math.Abs(m_atkDiff)));
                        pLostDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_ATTACK, Math.Abs(m_atkDiff)));
                    }

                    if (gainedHealth)
                    {
                        sGainedDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_HEALTH, m_healthDiff));
                        pGainedDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_HEALTH, m_healthDiff));
                    }
                    else if (lostHealth)
                    {
                        sLostDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_HEALTH, Math.Abs(m_healthDiff)));
                        pLostDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_HEALTH, Math.Abs(m_healthDiff)));
                    }

                    if (gainedArmor)
                    {
                        sGainedDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_ARMOR, m_armorDiff));
                        pGainedDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_ARMOR, m_armorDiff));
                    }
                }

                var sGroupedGainedDescriptions = AccessibleSpeechUtils.HumanizeList(sGainedDescriptions);
                var pGroupedGainedDescriptions = AccessibleSpeechUtils.HumanizeList(pGainedDescriptions);
                var sGroupedLostDescriptions = AccessibleSpeechUtils.HumanizeList(sLostDescriptions);
                var pGroupedLostDescriptions = AccessibleSpeechUtils.HumanizeList(pLostDescriptions);

                if (sGroupedGainedDescriptions.Length > 0)
                {
                    sDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_GAINED_STATS, sGroupedGainedDescriptions));
                }
                if (pGroupedGainedDescriptions.Length > 0)
                {
                    pDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_GAINED_STATS, pGroupedGainedDescriptions));
                }

                if (sGroupedLostDescriptions.Length > 0)
                {
                    sDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_LOST_STATS, sGroupedLostDescriptions));
                }
                if (pGroupedLostDescriptions.Length > 0)
                {
                    pDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_LOST_STATS, pGroupedLostDescriptions));
                }

                m_descSingular = AccessibleSpeechUtils.HumanizeList(sDescriptions);
                m_descPlural = AccessibleSpeechUtils.HumanizeList(pDescriptions);
            }

			private bool ShouldDescribeStatChanges()
			{
                if (AccessibleGameplayUtils.IsInBattlegroundsShopPhase() && !m_after.IsControlledByFriendlySidePlayer())
				{
                    // Don't call out stat changes for Bob's Minions as that can get annoying very quickly due to hero powers and cards like Nomi etc
                    return false;
				}

                return true;
			}

			private bool IsHeroCardBeingPlayed()
            {
                return m_after.IsHero() && m_before.GetZone() == TAG_ZONE.HAND && m_after.GetZone() == TAG_ZONE.PLAY;
            }

            private bool ShouldReadImmunityChanges()
            {
                if (m_after.IsWeapon())
                {
                    // e.g. Gorehowl in BoH Garrosh
                    return false;
                }

                if (m_after.IsHero() && AccessibleGameplayUtils.IsInBattlegroundsShopPhase() && !m_after.IsControlledByFriendlySidePlayer())
				{
                    // Tavern Bob sometimes becomes immune but we don't want to read that as it doesn't matter
                    return false;
				}

                return true;
            }

            private void AddGainedOrLostDescriptionIfExists(List<string> singularGainedDescriptions, List<string> pluralGainedDescriptions, List<string> singularLostDescriptions, List<string> pluralLostDescriptions, bool hadBefore, bool hasAfter, string gainedOrLostEffect)
            {
                if (!hadBefore && hasAfter)
                {
                    singularGainedDescriptions.Add(gainedOrLostEffect);
                    pluralGainedDescriptions.Add(gainedOrLostEffect);
                }
                else if (hadBefore && !hasAfter)
                {
                    singularLostDescriptions.Add(gainedOrLostEffect);
                    pluralLostDescriptions.Add(gainedOrLostEffect);
                }
            }

            private void AddGainedOrLostDescriptionIfExists(List<string> singularDescriptions, List<string> pluralDescriptions, bool hadBefore, bool hasAfter, string gainedTextSingular, string gainedTextPlural, string lostTextSingular, string lostTextPlural)
            {
                if (!hadBefore && hasAfter)
                {
                    singularDescriptions.Add(gainedTextSingular);
                    pluralDescriptions.Add(gainedTextPlural);
                }
                else if (hadBefore && !hasAfter)
                {
                    singularDescriptions.Add(lostTextSingular);
                    pluralDescriptions.Add(lostTextPlural);
                }
            }

            private void AddGainedDescriptionIfExists(List<string> singularDescriptions, List<string> pluralDescriptions, bool hadBefore, bool hasAfter, string gainedTextSingular, string gainedTextPlural)
            {
                if (!hadBefore && hasAfter)
                {
                    singularDescriptions.Add(gainedTextSingular);
                    pluralDescriptions.Add(gainedTextPlural);
                }
            }
        }

		internal List<Entity> GetPlayerMinions()
		{
            return m_playerMinions;
		}

		internal static bool HasPlayerReceivedCards(AccessibleInGameState before, AccessibleInGameState after)
		{
            if (before == null || after == null)
			{
                return false;
			}

            return before.m_playerHand.Count != after.m_playerHand.Count;
		}

		internal static bool HasAnyHeroGainedAtk(AccessibleInGameState before, AccessibleInGameState after)
		{
            if (before == null || after == null)
			{
                return false;
			}

            var beforePlayerAtk = (before.m_playerHero?.GetATK() ?? 0);
            var afterPlayerAtk = (after.m_playerHero?.GetATK() ?? 0);
            var beforeOpponentAtk = (before.m_opponentHero?.GetATK() ?? 0);
            var afterOpponentAtk = (after.m_opponentHero?.GetATK() ?? 0);

            return afterPlayerAtk > beforePlayerAtk || afterOpponentAtk > beforeOpponentAtk;
		}

		internal static bool HasAnyHeroLostAtk(AccessibleInGameState before, AccessibleInGameState after)
		{
            if (before == null || after == null)
			{
                return false;
			}

            var beforePlayerAtk = (before.m_playerHero?.GetATK() ?? 0);
            var afterPlayerAtk = (after.m_playerHero?.GetATK() ?? 0);
            var beforeOpponentAtk = (before.m_opponentHero?.GetATK() ?? 0);
            var afterOpponentAtk = (after.m_opponentHero?.GetATK() ?? 0);

            return afterPlayerAtk < beforePlayerAtk || afterOpponentAtk < beforeOpponentAtk;
		}

		internal static bool HasAnyHeroRecoveredHealth(AccessibleInGameState before, AccessibleInGameState after)
		{
            if (before == null || after == null)
			{
                return false;
			}

            var beforePlayerHealth = (before.m_playerHero?.GetCurrentHealth() ?? 0);
            var afterPlayerHealth = (after.m_playerHero?.GetCurrentHealth() ?? 0);
            var beforeOpponentHealth = (before.m_opponentHero?.GetCurrentHealth() ?? 0);
            var afterOpponentHealth = (after.m_opponentHero?.GetCurrentHealth() ?? 0);

            return afterPlayerHealth > beforePlayerHealth || afterOpponentHealth > beforeOpponentHealth;
		}

		internal static bool WasAnyPlayerMinionBuffedOrDebuffed(AccessibleInGameState before, AccessibleInGameState after, HashSet<string> filterCardIds=null)
		{
            if (before == null || after == null)
			{
                return false;
			}

            var friendlyPlayerDiffs = CreateFriendlyPlayerEntityDiffs(before, after, filterCardIds);

            foreach (var diff in friendlyPlayerDiffs)
			{
                if (diff.HasChanges() || diff.HasTransformed())
				{
                    return true;
				}
			}

            return false;
		}

        private static List<EntityDiff> CreateFriendlyPlayerEntityDiffs(AccessibleInGameState before, AccessibleInGameState after, HashSet<string> filterCardIds)
        {
            // Used in Battlegrounds only for outputting permanent effects
            // Note: filterCardIds is used for certain cases such as Tarecgosas where we don't care about other minions
            var ret = new List<EntityDiff>();

            foreach (var entityBefore in before.m_playerMinions)
            {
                var entityAfter = after.GetEntity(entityBefore.GetEntityId());

                if (entityAfter != null && (filterCardIds == null || filterCardIds.Contains(entityAfter.GetCardId())))
                {
                    ret.Add(new EntityDiff(entityBefore, entityAfter, before, after));
                }
            }

            return ret;
        }

		internal static bool HasOpponentHeroChanged(AccessibleInGameState before, AccessibleInGameState after)
		{
            if (before == null || before.m_opponentHero == null)
			{
                return false;
			}

            return after?.m_opponentHero != null && before.m_opponentHero.GetEntityId() != after.m_opponentHero.GetEntityId();
		}

		private class EntityGroup
        {
            private string m_name;
            private List<Entity> m_entities;

            internal EntityGroup(string name, List<Entity> entities)
            {
                m_name = name;
                m_entities = entities;
            }

            internal bool IsSubsetOf(List<Entity> entities)
            {
                var entitiesMap = new HashSet<Entity>(entities, new EntityComparer());

                foreach (var entity in m_entities)
                {
                    if (!entitiesMap.Contains(entity))
                    {
                        return false;
                    }
                }

                return true;
            }

            internal string GetName()
            {
                return m_name;
            }

            internal List<Entity> GetEntities()
            {
                return m_entities;
            }
        }

        private PowerTaskList m_powerTaskList;

        private bool m_gameCreated;

        private TAG_STEP m_step;

        private Player m_currentPlayer;
        private int m_playerAvailableResources;
        private int m_playerResources;
        private int m_opponentAvailableResources;
        private int m_opponentResources;
        private int m_playerNumTurnsInPlay;
        private int m_playerSpellpower;
        private int m_opponentSpellpower;

        private Entity m_playerHero, m_opponentHero;
        private Entity m_playerHeroPower, m_opponentHeroPower;
        private Entity m_playerWeapon, m_opponentWeapon;

        private List<Entity> m_playerHand, m_opponentHand;
        private List<Entity> m_playerDeck, m_opponentDeck;
        private List<Entity> m_playerGraveyard, m_opponentGraveyard;
        private List<Entity> m_playerMinions, m_opponentMinions;
        private List<Entity> m_playerSecrets, m_opponentSecrets;

        private List<Entity> m_entities;

        private bool IsGoodCardType(TAG_CARDTYPE cardType)
        {
            return cardType == TAG_CARDTYPE.HERO || cardType == TAG_CARDTYPE.SPELL || cardType == TAG_CARDTYPE.MINION || cardType == TAG_CARDTYPE.WEAPON || cardType == TAG_CARDTYPE.LOCATION;
        }

        private List<Entity> GetSetAsideEntities()
        {
            // Note: this is needed because cards destroyed by Patchwerk in the hand go into setaside for some reason.
            var ret = new List<Entity>();
            var entityMap = GameState.Get().GetEntityMap();
            foreach (var entity in entityMap.Values)
            {
                if (entity.GetZone() == TAG_ZONE.SETASIDE && IsGoodCardType(entity.GetCardType()))
                {
                    ret.Add(entity);
                }
            }
            return ret;
            }

        private AccessibleInGameState(PowerTaskList powerTaskList)
        {
            m_powerTaskList = powerTaskList;

            if (!GameState.Get().IsGameCreated())
            {
                return;
            }

            m_gameCreated = true;

            m_step = GameState.Get().GetGameEntity().GetTag<TAG_STEP>(GAME_TAG.STEP);

            m_currentPlayer = GameState.Get().GetCurrentPlayer();

            Player player = GameState.Get().GetFriendlySidePlayer();
            Player opponent = GameState.Get().GetOpposingSidePlayer();

            m_playerAvailableResources = player.GetNumAvailableResources();
            m_opponentAvailableResources = opponent.GetNumAvailableResources();
            m_playerResources = player.GetTag(GAME_TAG.RESOURCES);
            m_opponentResources = opponent.GetTag(GAME_TAG.RESOURCES);
            m_playerSpellpower = SpellDamage(player);
            m_opponentSpellpower = SpellDamage(opponent);
            m_playerNumTurnsInPlay = player.GetNumTurnsInPlay();

            m_playerHero = Clone(player.GetHero());
            m_opponentHero = Clone(opponent.GetHero());
            m_playerHeroPower = Clone(player.GetHeroPower());
            m_opponentHeroPower = Clone(opponent.GetHeroPower());
            m_playerWeapon = Clone(player.GetWeaponCard()?.GetEntity());
            m_opponentWeapon = Clone(opponent.GetWeaponCard()?.GetEntity());

            m_playerHand = Clone(GetEntitiesFromZone(player.GetHandZone()));
            m_opponentHand = Clone(GetEntitiesFromZone(opponent.GetHandZone()));
            m_playerDeck = Clone(GetEntitiesFromZone(player.GetDeckZone()));
            m_opponentDeck = Clone(GetEntitiesFromZone(opponent.GetDeckZone()));
            m_playerGraveyard = Clone(GetEntitiesFromZone(player.GetGraveyardZone()));
            m_opponentGraveyard = Clone(GetEntitiesFromZone(opponent.GetGraveyardZone()));
            m_playerMinions = Clone(GetEntitiesFromZone(player.GetBattlefieldZone()));
            m_opponentMinions = Clone(GetEntitiesFromZone(opponent.GetBattlefieldZone()));
            m_playerSecrets = Clone(GetEntitiesFromZone(player.GetSecretZone()));
            m_opponentSecrets = Clone(GetEntitiesFromZone(opponent.GetSecretZone()));

            m_entities = new List<Entity>();
            // Rewrite fix (5 December 2026): Mercenaries has no heroes. A missing hero in this list made every
            // comparison throw, so almost nothing that happened in a Mercenaries battle was said.
            if (m_playerHero != null) m_entities.Add(m_playerHero);
            if (m_opponentHero != null) m_entities.Add(m_opponentHero);
            if (m_playerHeroPower != null) m_entities.Add(m_playerHeroPower);
            if (m_opponentHeroPower != null) m_entities.Add(m_opponentHeroPower);
            if (m_playerWeapon != null) m_entities.Add(m_playerWeapon);
            if (m_opponentWeapon != null) m_entities.Add(m_opponentWeapon);
            m_entities.AddRange(m_playerHand);
            m_entities.AddRange(m_opponentHand);
            m_entities.AddRange(m_playerDeck);
            m_entities.AddRange(m_opponentDeck);
            m_entities.AddRange(m_playerGraveyard);
            m_entities.AddRange(m_opponentGraveyard);
            m_entities.AddRange(m_playerMinions);
            m_entities.AddRange(m_opponentMinions);
            m_entities.AddRange(m_playerSecrets);
            m_entities.AddRange(m_opponentSecrets);
            if (!AccessibleGameplayUtils.IsPlayingBattlegrounds())
            {
                m_entities.AddRange(Clone(GetSetAsideEntities()));
            }
        }

        internal bool HasWeaponEquipped(Entity hero)
        {
            return GetWeapon(hero.GetController()) != null;
        }

        private Entity GetWeapon(Player player)
        {
            if (player.IsFriendlySide())
            {
                return m_playerWeapon;
            }
            else
            {
                return m_opponentWeapon;
            }
        }

        private Entity GetHero(Player player)
        {
            if (player.IsFriendlySide())
            {
                return m_playerHero;
            }
            else
            {
                return m_opponentHero;
            }
        }

        internal static AccessibleInGameState GetCurrentState(PowerTaskList powerTaskList)
        {
            return new AccessibleInGameState(powerTaskList);
        }

        internal Entity GetEntity(int entityId)
        {
            foreach (var entity in m_entities)
            {
                if (entity.GetEntityId() == entityId)
                {
                    return entity;
                }
            }

            return null;
        }

        private static List<string> GetDiffSpeech(Entity sourceEntity, AccessibleInGameState before, AccessibleInGameState after)
        {
            // Groups
            var allFriendlyCharacters = ConcatEntities(before.m_playerMinions, before.m_playerHero);
            var allEnemies = ConcatEntities(before.m_opponentMinions, before.m_opponentHero);
            var allMinions = ConcatEntities(before.m_playerMinions, before.m_opponentMinions);
            var everyone = ConcatEntities(allFriendlyCharacters, allEnemies);
            var bothHeroes = ConcatEntities(before.m_playerHero, before.m_opponentHero);

            var groups = new List<EntityGroup>();
            if (everyone.Count > 2) groups.Add(new EntityGroup(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_GROUP_EVERYONE), everyone));
            // Only with two heroes (Mercenaries has none: an empty group would match anything)
            if (bothHeroes.Count == 2) groups.Add(new EntityGroup(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_GROUP_BOTH_HEROES), bothHeroes));
            if (allMinions.Count > 0 && before.m_playerMinions.Count > 0 && before.m_opponentMinions.Count > 0) groups.Add(new EntityGroup(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_GROUP_ALL_MINIONS), allMinions));
            if (allEnemies.Count > 1) groups.Add(new EntityGroup(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_GROUP_ENEMIES), allEnemies));
            if (allFriendlyCharacters.Count > 1) groups.Add(new EntityGroup(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_GROUP_FRIENDLY_CHARACTERS), allFriendlyCharacters));
            if (before.m_opponentMinions.Count > 1) groups.Add(new EntityGroup(GetOpponentMinionsGroupName(), before.m_opponentMinions));
            if (before.m_playerMinions.Count > 1) groups.Add(new EntityGroup(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_GROUP_FRIENDLY_MINIONS), before.m_playerMinions));

            if (sourceEntity != null)
            {
                AddOtherThanSourceEntityGroups(sourceEntity, everyone, groups, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_GROUP_EVERYONE_ELSE));
                AddOtherThanSourceEntityGroups(sourceEntity, allMinions, groups, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_GROUP_ALL_OTHER_MINIONS));
                AddOtherThanSourceEntityGroups(sourceEntity, allEnemies, groups, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_GROUP_OTHER_ENEMIES));
                AddOtherThanSourceEntityGroups(sourceEntity, allFriendlyCharacters, groups, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_GROUP_OTHER_FRIENDLY_CHARACTERS));
                AddOtherThanSourceEntityGroups(sourceEntity, before.m_opponentMinions, groups, GetOtherOpponentMinionsGroupName());
                AddOtherThanSourceEntityGroups(sourceEntity, before.m_playerMinions, groups, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_GROUP_OTHER_FRIENDLY_MINIONS));
            }
            AddSameNameEntityGroups(before.m_playerMinions, groups, true);
            AddSameNameEntityGroups(before.m_opponentMinions, groups, false);

            return GetDiffSpeech(sourceEntity, before, after, groups);
        }

		private static string GetOpponentMinionsGroupName()
		{
            var key = AccessibleGameplayUtils.IsInBattlegroundsShopPhase() ? LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DIFF_GROUP_BARTENDER_MINIONS : LocalizationKey.GAMEPLAY_DIFF_GROUP_OPPONENT_MINIONS;
            return LocalizationUtils.Get(key);
		}

		private static string GetOtherOpponentMinionsGroupName()
		{
            var key = AccessibleGameplayUtils.IsInBattlegroundsShopPhase() ? LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DIFF_GROUP_OTHER_BARTENDER_MINIONS : LocalizationKey.GAMEPLAY_DIFF_GROUP_OTHER_OPPONENT_MINIONS;
			return LocalizationUtils.Get(key);
		}

		private static List<string> GetDiffSpeech(Entity sourceEntity, AccessibleInGameState before, AccessibleInGameState after, List<EntityGroup> groups)
        {
            // Note: sourceEntity is a duplicate but I think it can be null in some cases

            List<Entity> destroyedEntities = GetDestroyedEntities(before, after);
            List<Entity> newEntities = GetNewEntities(before, after);

            var newEntitySpeeches = GetNewEntitySpeeches(newEntities);

            List<EntityDiff> entityDiffs = CreateEntityDiffs(before, after);
            List<EntityDiff> affectedEntities = GetAffectedEntities(entityDiffs);
            List<EntityDiff> movedEntities = GetMovedEntities(sourceEntity, entityDiffs, after.m_entities);
            List<EntityDiff> transformedEntities = GetTransformedEntities(entityDiffs); // Technically a change but we want to state these first due to enchantments (e.g. polymorph on a stormwind champion)
            List<EntityDiff> justDiedEntities = GetJustDiedEntities(entityDiffs);

            DebugEntityDiffs(entityDiffs);

            AccessibilityUtils.LogDebug($"DBG justDiedEntities: {GetEntityNamesDbg(justDiedEntities)}");

            var ret = new List<string>();

            // Testing
            var affectedEntitySpeeches = GetEntitySpeeches(affectedEntities);
            var transformedEntitySpeeches = GetTransformedEntitySpeeches(transformedEntities);
            var deadEntitySpeeches = GetDeadEntitySpeeches(justDiedEntities);

            var groupedMovementSpeeches = GetZoneMovementSpeeches(movedEntities, groups);

            AccessibilityUtils.LogDebug("DBG Groups");
            foreach (var group in groups)
            {
                AccessibilityUtils.LogDebug($"DBG {group.GetName()}: {GetEntityNamesDbg(group.GetEntities())}");
            }

            AccessibilityUtils.LogDebug("DBG Grouping affectedEntities speeches");
            var groupedSpeeches = GroupSpeeches(affectedEntities, groups, affectedEntitySpeeches, true);

            AccessibilityUtils.LogDebug("DBG Grouping transformedEntities speeches");
            var groupedTransformedSpeeches = GroupSpeeches(transformedEntities, groups, transformedEntitySpeeches, true);

            AccessibilityUtils.LogDebug("DBG Grouping justDiedEntities speeches");
            var groupedDeathSpeeches = GroupSpeeches(justDiedEntities, groups, deadEntitySpeeches, false);

            ret.AddRange(newEntitySpeeches);
            ret.AddRange(groupedMovementSpeeches);
            ret.AddRange(groupedTransformedSpeeches);
            ret.AddRange(groupedDeathSpeeches);
            ret.AddRange(groupedSpeeches);

            return ret;
        }

        private static void AddOtherThanSourceEntityGroups(Entity source, List<Entity> entities, List<EntityGroup> groups, string groupName)
        {
            var otherEntities = new List<Entity>(entities.Count);

            foreach (var entity in entities)
            {
                if (entity.GetEntityId() != source.GetEntityId())
                {
                    otherEntities.Add(entity);
                }
            }

            if (otherEntities.Count > 1)
            {
                groups.Add(new EntityGroup(groupName, otherEntities));
            }
        }

        private static void AddSameNameEntityGroups(List<Entity> entities, List<EntityGroup> groups, bool friendlySide)
        {
            Dictionary<string, List<Entity>> entitiesByName = new Dictionary<string, List<Entity>>();

            foreach (var entity in entities)
            {
                var entityName = GetEntityName(entity);
                if (!entitiesByName.ContainsKey(entityName))
                {
                    var newList = new List<Entity>();
                    newList.Add(entity);
                    entitiesByName.Add(entityName, newList);
                }
                else
                {
                    entitiesByName[entityName].Add(entity);
                }
            }

            foreach (var entry in entitiesByName)
            {
                if (entry.Value.Count > 1)
                {
                    if (friendlySide)
                    {
                        groups.Add(new EntityGroup(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_GROUP_FRIENDLY_SAME_NAME_ENTITIES, entry.Value.Count, entry.Key), entry.Value));
                    }
                    else
                    {
                        var key = AccessibleGameplayUtils.IsInBattlegroundsShopPhase() ? LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DIFF_GROUP_BARTENDER_SAME_NAME_ENTITIES : LocalizationKey.GAMEPLAY_DIFF_GROUP_OPPONENT_SAME_NAME_ENTITIES;
                        groups.Add(new EntityGroup(LocalizationUtils.Format(key, entry.Value.Count, entry.Key), entry.Value));
                    }
                }
            }
        }

		private static List<string> GroupSpeeches(List<EntityDiff> entityDiffs, List<EntityGroup> groups, Dictionary<Entity, EntitySpeech> entitySpeeches, bool useZoneOrder)
        {
            var handled = new Dictionary<Entity, bool>(new EntityComparer());
            var entities = new List<Entity>(entityDiffs.Count);

			// TODO: Refactor this entire thing properly to use EntityDiffs instead of Entities as we don't always want to necessarily use the before entity
            // e.g. x transformed into y should use before
            //      x moved from deck to battlefield should use after (since before will still be invalid)
            //      x died should use before (to differentiate e.g. your 2nd murloc died vs your murloc died or even your tenth murloc died if you already had 9 in GY)
			var beforeEntityToAfterEntity = new Dictionary<Entity, Entity>(new EntityComparer());

			entityDiffs.ForEach(e =>
			{
				entities.Add(e.GetBeforeEntity());
				handled.Add(e.GetBeforeEntity(), false);
				beforeEntityToAfterEntity.Add(e.GetBeforeEntity(), e.GetAfterEntity());
			});

			var groupedSpeeches = new Dictionary<string, EntitySpeech>();

            AccessibilityUtils.LogDebug("DBG Grouping speeches");
            AccessibilityUtils.LogDebug($"DBG entities: {GetEntityNamesDbg(entities)}");
            AccessibilityUtils.LogDebug($"DBG speeches:");
            foreach (var entry in entitySpeeches)
            {
                AccessibilityUtils.LogDebug($"DBG {entry.Key.GetName()}: {entry.Value}");
            }

            foreach (var group in groups)
            {
                if (group.GetEntities().Count > 1 && group.IsSubsetOf(entities))
                {
                    AccessibilityUtils.LogDebug($"DBG Group with > 1 and subset found: {group.GetName()}");
                    if (!SpeechesAlreadyHandled(group, handled) && AllEntitiesShareSpeech(group.GetEntities(), entitySpeeches))
                    {
                        AccessibilityUtils.LogDebug($"DBG Handling group {group.GetName()}");
                        var speech = entitySpeeches[group.GetEntities()[0]];
                        groupedSpeeches[group.GetName()] = speech;
                        MarkHandled(group, handled);
                    }
                }
            }

            var remainingSpeeches = new Dictionary<string, EntitySpeech>();

            var remainingEntities = GetUnhandledEntities(handled);
            AccessibilityUtils.LogDebug($"DBG remainingEntities: {GetEntityNamesDbg(remainingEntities)}");
            remainingEntities.ForEach(e =>
            {
                if (entitySpeeches.ContainsKey(e))
                {

                    // Only add if we have proper changes (e.g. being destroyed does not warrant a speech as it would be covered by death anyways)
                    if (useZoneOrder)
                    {
                        AddSpeechUnique(remainingSpeeches, GetFullNameInZone(e), entitySpeeches[e], e);
                    }
                    else
                    {
						// e.g. Death speeches (since we may have more than one in graveyard)
                        // e.g. move from deck to battlefield speeches

						var afterEntity = beforeEntityToAfterEntity[e]; // TODO: Refactor everything to use EntityDiffs. See above

                        if (e.GetCardType() == TAG_CARDTYPE.INVALID && afterEntity.GetCardType() != TAG_CARDTYPE.INVALID)
						{
                            // e.g. deck->battlefield (after is ok / before is still invalid)
                            // This is a mess but can't fix it properly until all of this is refactored to use EntityDiffs instead of entities
							AddSpeechUnique(remainingSpeeches, GetFullName(afterEntity), entitySpeeches[e], afterEntity);
						}
                        else
						{
							AddSpeechUnique(remainingSpeeches, GetFullNameInList(e, remainingEntities), entitySpeeches[e], e);
						}
					}
                }
            });

            return CombineSpeeches(groupedSpeeches, remainingSpeeches);
        }

        // Two entities can end up with the same full name (e.g. two copies of a card that aren't on the board, so
        // they have no position to tell them apart). Adding the second used to throw and lose the whole description;
        // now they're told apart the usual way: "your first X", "your second X".
        private static void AddSpeechUnique(Dictionary<string, EntitySpeech> speeches, string name, EntitySpeech speech, Entity entity)
        {
            var firstName = AccessibleSpeechUtils.GetOrdinalFullName(entity, 1);
            if (!speeches.ContainsKey(name) && !speeches.ContainsKey(firstName))
            {
                speeches.Add(name, speech);
                return;
            }
            if (speeches.TryGetValue(name, out var earlier) && !speeches.ContainsKey(firstName))
            {
                speeches.Remove(name);
                speeches.Add(firstName, earlier);
            }
            int number = 2;
            while (speeches.ContainsKey(AccessibleSpeechUtils.GetOrdinalFullName(entity, number)))
            {
                number++;
            }
            speeches.Add(AccessibleSpeechUtils.GetOrdinalFullName(entity, number), speech);
        }

        private static string GetEntityNamesDbg(List<Entity> entities)
        {
            var sb = new StringBuilder();
            sb.Append("[");

            for (int i = 0; i < entities.Count; i++)
            {
                if (i != 0)
                {
                    sb.Append(", ");
                }

                sb.Append(entities[i].GetName());
            }

            sb.Append("]");
            return sb.ToString();
        }

        private static string GetEntityNamesDbg(List<EntityDiff> entityDiffs)
        {
            var entities = new List<Entity>(entityDiffs.Count);

            foreach (var diff in entityDiffs)
            {
                entities.Add(diff.GetAfterEntity());
            }

            return GetEntityNamesDbg(entities);
        }

        private static List<string> CombineSpeeches(Dictionary<string, EntitySpeech> groupedSpeeches, Dictionary<string, EntitySpeech> remainingSpeeches)
        {
            var ret = new List<string>();
            var speechToEntityNames = new Dictionary<EntitySpeech, List<string>>();

            foreach (var entry in groupedSpeeches)
            {
                if (speechToEntityNames.ContainsKey(entry.Value))
                {
                    speechToEntityNames[entry.Value].Add(entry.Key);
                }
                else
                {
                    speechToEntityNames.Add(entry.Value, new List<string> { entry.Key });
                }
            }

            foreach (var entry in remainingSpeeches)
            {
                if (speechToEntityNames.ContainsKey(entry.Value))
                {
                    speechToEntityNames[entry.Value].Add(entry.Key);
                }
                else
                {
                    speechToEntityNames.Add(entry.Value, new List<string> { entry.Key });
                }
            }

            foreach (var entry in speechToEntityNames)
            {
                var speech = entry.Key;
                var entities = entry.Value;

                string resultingSpeech = speech.SingularSpeech;

                if (entities.Count > 1)
                {
                    // Single remaining entities joined with a group or other remaining entities, forming a group
                    resultingSpeech = speech.PluralSpeech;
                }

                if (entities.Count == 1 && groupedSpeeches.ContainsKey(entities[0]))
                {
                    // Was already grouped in the first place
                    resultingSpeech = speech.PluralSpeech;
                }

                var entitiesAsList = AccessibleSpeechUtils.HumanizeList(entities);
                ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_SPEECHES_FORMAT, entitiesAsList, resultingSpeech));
            }

            return ret;
        }

        private static bool AllEntitiesShareSpeech(List<Entity> entities, Dictionary<Entity, EntitySpeech> speeches)
        {
            EntitySpeech speech = null;

            foreach (var entity in entities)
            {
                if (!speeches.ContainsKey(entity))
                {
                    return false;
                }

                if (speech == null)
                {
                    speech = speeches[entity];
                }
                else if (!speeches[entity].Equals(speech))
                {
                    return false;
                }
            }

            return speech.SingularSpeech.Length > 0; // We're not interested if they're not saying anything
        }

        private static bool SpeechesAlreadyHandled(EntityGroup group, Dictionary<Entity, bool> handled)
        {
            foreach (var entity in group.GetEntities())
            {
                if (handled[entity])
                {
                    return true;
                }
            }

            return false;
        }

        private static void MarkHandled(EntityGroup group, Dictionary<Entity, bool> handled)
        {
            foreach (var entity in group.GetEntities())
            {
                handled[entity] = true;
            }
        }

        private static List<Entity> GetUnhandledEntities(Dictionary<Entity, bool> handled)
        {
            var ret = new List<Entity>();

            foreach (var entry in handled)
            {
                if (!entry.Value)
                {
                    ret.Add(entry.Key);
                }
            }

            return ret;
        }

        private static Dictionary<Entity, EntitySpeech> GetEntitySpeeches(List<EntityDiff> entities)
        {
            var ret = new Dictionary<Entity, EntitySpeech>(new EntityComparer());

            foreach (var entity in entities)
            {
                var desc = entity.GetDiffDescription();

                if (desc.SingularSpeech.Length > 0)
                {
                    ret[entity.GetAfterEntity()] = desc;
                }
            }

            return ret;
        }

        private static List<string> GetNewEntitySpeeches(List<Entity> entities)
        {
            var ret = new List<string>();
            var addedToPlayerHand = new List<string>();
            var addedToOpponentHand = new List<string>();
            var addedToPlayerDeck = new List<string>();
            var addedToOpponentDeck = new List<string>();
            var addedToPlayerBattlefield = new List<string>();
            var addedToOpponentBattlefield = new List<string>();
            var addedToPlayerSecrets = new List<string>();
            var addedToOpponentSecrets = new List<string>();

            foreach (var entity in entities)
            {
                Zone curZone = entity.GetCard().GetZone();

                string cardName = GetCardNameForZoneMovement(entity);

                Zone playerHand = GameState.Get().GetFriendlySidePlayer().GetHandZone();
                Zone opponentHand = GameState.Get().GetOpposingSidePlayer().GetHandZone();
                Zone playerDeck = GameState.Get().GetFriendlySidePlayer().GetDeckZone();
                Zone opponentDeck = GameState.Get().GetOpposingSidePlayer().GetDeckZone();
                Zone playerBattlefield = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone();
                Zone opponentBattlefield = GameState.Get().GetOpposingSidePlayer().GetBattlefieldZone();
                Zone playerSecrets = GameState.Get().GetFriendlySidePlayer().GetSecretZone();
                Zone opponentSecrets = GameState.Get().GetOpposingSidePlayer().GetSecretZone();

                // Spawned card
                if (curZone == playerHand)
                {
                    addedToPlayerHand.Add(cardName);
                }
                else if (curZone == opponentHand)
                {
                    addedToOpponentHand.Add(cardName);
                }
                else if (curZone == playerDeck)
                {
                    addedToPlayerDeck.Add(cardName);
                }
                else if (curZone == opponentDeck)
                {
                    addedToOpponentDeck.Add(cardName);
                }
                else if (curZone == playerBattlefield)
                {
                    addedToPlayerBattlefield.Add(cardName);
                }
                else if (curZone == opponentBattlefield)
                {
                    if (!AccessibleGameplay.IsHiddenByTavernFilter(entity.GetCard()))
                    {
                        addedToOpponentBattlefield.Add(cardName);
                    }
                }
                else if (entity.GetCard() == GameState.Get().GetFriendlySidePlayer().GetWeaponCard())
                {
                    ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_EQUIPPED_WEAPON, cardName));
                }
                else if (entity.GetCard() == GameState.Get().GetOpposingSidePlayer().GetWeaponCard())
                {
                    ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_OPPONENT_EQUIPPED_WEAPON, cardName));
                }
                else if (curZone == playerSecrets)
                {
                    if (entity.IsSecret())
                    {
                        addedToPlayerSecrets.Add(cardName);
                    }

                    // TODO: Handle quests, sidequests and questlines differently
                }
                else if (curZone == opponentSecrets)
                {
                    if (entity.IsSecret())
                    {
                        var className = GameStrings.GetClassName(entity.GetClass());
                        addedToOpponentSecrets.Add(className);
                    }

                    // TODO: Handle quests, sidequests and questlines differently
                }
                else if (entity == GameState.Get().GetFriendlySidePlayer().GetHeroPower())
                {
                    ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_PLAYER_HERO_POWER_CHANGED, cardName));
                }
                else if (entity == GameState.Get().GetOpposingSidePlayer().GetHeroPower())
                {
                    ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_OPPONENT_HERO_POWER_CHANGED, cardName));
                }
            }

            InsertZoneMovements(ret, addedToPlayerHand, GetSingularCardAddedToPlayerHandKey(), GetPluralCardAddedToPlayerHandKey());
            InsertZoneMovements(ret, addedToOpponentHand, LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_HAND, LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_HAND);
            InsertZoneMovements(ret, addedToPlayerDeck, LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_DECK, LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_DECK);
            InsertZoneMovements(ret, addedToOpponentDeck, LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_DECK, LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_DECK);
            InsertZoneMovements(ret, addedToPlayerBattlefield, LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_BATTLEFIELD, LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_BATTLEFIELD);
            InsertZoneMovements(ret, addedToOpponentBattlefield, GetSingularCardAddedToOpponentBattlefieldKey(), GetPluralCardAddedToOpponentBattlefieldKey());
            InsertOpponentSecretMovements(ret, addedToOpponentSecrets);

            return ret;
        }

		private static LocalizationKey GetSingularCardAddedToOpponentBattlefieldKey()
		{
            if (AccessibleGameplayUtils.IsInBattlegroundsShopPhase())
			{
                return LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_TAVERN;
            }
            else
			{
                return LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_BATTLEFIELD;
			}
		}

		private static LocalizationKey GetPluralCardAddedToOpponentBattlefieldKey()
		{
            if (AccessibleGameplayUtils.IsInBattlegroundsShopPhase())
			{
                return LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_TAVERN;
            }
            else
			{
                return LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_BATTLEFIELD;
			}
		}

		private static LocalizationKey GetSingularCardAddedToPlayerHandKey()
		{
            if (AccessibleGameplayUtils.IsInBattlegroundsShopPhase())
			{
                return LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_HAND;
            }
            else
			{
                return LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_HAND;
			}
		}

        private static LocalizationKey GetPluralCardAddedToPlayerHandKey()
        {
            if (AccessibleGameplayUtils.IsInBattlegroundsShopPhase())
            {
                return LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_HAND;
            }
            else
            {
                return LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_HAND;
            }
        }

		private static List<string> GetZoneMovementSpeeches(List<EntityDiff> entities, List<EntityGroup> groups)
        {
            var ret = new List<string>();

            var drawnPlayerCards = new List<string>();
            var drawnOpponentCards = new List<string>();
            var discardedPlayerCards = new List<string>();
            var discardedOpponentCards = new List<string>();
            var takenControlByPlayerCards = new List<string>();
            var takenControlByOpponentCards = new List<string>();
            var castPlayerSecrets = new List<string>();
            var castOpponentSecrets = new List<string>();

            var speeches = new Dictionary<Entity, EntitySpeech>(new EntityComparer());

            var player = GameState.Get().GetFriendlySidePlayer();
            var opponent = GameState.Get().GetOpposingSidePlayer();

            var playerHand = player.GetHandZone();
            var opponentHand = opponent.GetHandZone();
            var playerMinions = player.GetBattlefieldZone();
            var opponentMinions = opponent.GetBattlefieldZone();
            var playerSecrets = player.GetSecretZone();
            var opponentSecrets = opponent.GetSecretZone();
            var playerDeck = player.GetDeckZone();
            var opponentDeck = opponent.GetDeckZone();
            var playerGraveyard = player.GetGraveyardZone();
            var opponentGraveyard = opponent.GetGraveyardZone();

            var zoneNames = new Dictionary<Zone, string>();
            zoneNames.Add(playerHand, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ZONE_PLAYER_HAND));
            zoneNames.Add(opponentHand, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ZONE_OPPONENT_HAND));
            zoneNames.Add(playerMinions, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ZONE_PLAYER_BATTLEFIELD));
            zoneNames.Add(opponentMinions, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ZONE_OPPONENT_BATTLEFIELD));
            zoneNames.Add(playerSecrets, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ZONE_PLAYER_SECRETS));
            zoneNames.Add(opponentSecrets, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ZONE_OPPONENT_SECRETS));
            zoneNames.Add(playerDeck, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ZONE_PLAYER_DECK));
            zoneNames.Add(opponentDeck, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ZONE_OPPONENT_DECK));
            zoneNames.Add(playerGraveyard, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ZONE_PLAYER_GRAVEYARD));
            zoneNames.Add(opponentGraveyard, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ZONE_OPPONENT_GRAVEYARD));

            foreach (var entity in entities)
            {
                var before = entity.GetBeforeEntity();
                var after = entity.GetAfterEntity();

                var beforeZoneType = before.GetZone();
                var afterZoneType = after.GetZone();

                var beforeZone = GetZone(before);
                var afterZone = GetZone(after);

                // Entities moving from setaside are handled as new.
                if (beforeZoneType == TAG_ZONE.SETASIDE)
                {
                    continue;
                }

                // Note: play->graveyard movements are currently covered by EntityDiffs themselves (when checking HasMoved)
                // Other -> graveyard movements aren't though (e.g. secrets being triggered)
                if (afterZoneType == TAG_ZONE.GRAVEYARD)
                {
                    if (beforeZoneType != TAG_ZONE.PLAY && beforeZoneType != TAG_ZONE.SECRET)
                    {
                        var cardName = GetCardNameForZoneMovement(after);

                        if (before.IsControlledByFriendlySidePlayer())
                        {
                            discardedPlayerCards.Add(cardName);
                        }
                        else
                        {
                            discardedOpponentCards.Add(cardName);
                        }
                    }

                    continue;
                }

                // Note: this is needed because cards destroyed by Patchwerk in the hand go into setaside for some reason.
                if (beforeZoneType == TAG_ZONE.HAND && afterZoneType == TAG_ZONE.SETASIDE)
                {
                    var name = GetCardNameForZoneMovement(after);
                    if (before.IsControlledByFriendlySidePlayer())
                    {
                        discardedPlayerCards.Add(name);
                    }
                    else
                    {
                        discardedOpponentCards.Add(name);
                    }
                    continue;
                }

                // Weapons are edge cases since we don't really know if they were equipped before or not
                if (beforeZoneType == TAG_ZONE.PLAY && before.GetCardType() == TAG_CARDTYPE.WEAPON && before.GetControllerSide() == Player.Side.FRIENDLY)
                {
                    if (before.GetControllerSide() == Player.Side.FRIENDLY && afterZone == playerHand)
                    {
                        var speech = new EntitySpeech(
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_RETURNED_TO_PLAYER_HAND),
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_RETURNED_TO_PLAYER_HAND)
                        );
                        speeches.Add(after, speech);
                    }
                    else if (before.GetControllerSide() == Player.Side.OPPOSING && afterZone == opponentHand)
                    {
                        var speech = new EntitySpeech(
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_RETURNED_TO_OPPONENT_HAND),
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_RETURNED_TO_OPPONENT_HAND)
                        );
                        speeches.Add(after, speech);
                    }
                    else
                    {
                        var speech = new EntitySpeech(
                            LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_TO_ZONE, afterZone),
                            LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_TO_ZONE, afterZone)
                        );
                        speeches.Add(after, speech);
                    }

                    continue;
                }

                // Fallback zones
                if (beforeZone == null || afterZone == null)
                {
                    if (after.GetZone() == TAG_ZONE.SETASIDE && before.IsHeroPower())
                    {
                        // A bit of a weird path but this is how Hero cards seem to be working
                        var newHeroPower = before.GetController().GetHeroPower();

                        if (newHeroPower != null && newHeroPower.GetEntityId() != before.GetEntityId())
                        {
                            var newHeroPowerName = newHeroPower.GetName();

                            if (newHeroPower.IsControlledByFriendlySidePlayer())
                            {
                                ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_PLAYER_HERO_POWER_CHANGED, newHeroPowerName));
                            }
                            else
                            {
                                ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_OPPONENT_HERO_POWER_CHANGED, newHeroPowerName));
                            }
                        }
                    }
                    else if (after.GetZone() == TAG_ZONE.SETASIDE)
                    {
                        if (after.IsHero() && before.GetZone() == TAG_ZONE.PLAY) // Guard against "Your hero died" messages when playing hero card
                        {
                            continue;
                        }
                        var cardName = GetCardNameForZoneMovement(after);

                        if (before.IsControlledByFriendlySidePlayer())
                        {
                            discardedPlayerCards.Add(cardName);
                        }
                        else
                        {
                            discardedOpponentCards.Add(cardName);
                        }
                    }
                    else
                    {
                        var speech = new EntitySpeech(
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_ZONES_GENERIC),
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_ZONES_GENERIC)
                        );
                        speeches.Add(after, speech);
                    }

                    continue;
                }

                // Normal scenarios
                if (zoneNames.ContainsKey(beforeZone) && zoneNames.ContainsKey(afterZone))
                {
                    if (beforeZone == playerDeck && afterZone == playerHand)
                    {
                        var cardName = GetCardNameForZoneMovement(after);
                        drawnPlayerCards.Add(cardName);
                    }
                    else if (beforeZone == opponentDeck && afterZone == opponentHand)
                    {
						var cardName = LocalizationUtils.Get(LocalizationKey.GLOBAL_CARD);

                        if (after.IsRevealed())
						{
							// Tradeable and shuffled cards reuse the same ID for some reason which means the client knows what the opponent is drawing
							// This should be handled server-side but until then (if ever), handling any card without a specific REVEALED tag as a
							// unknown card draw should work
							cardName = GetCardNameForZoneMovement(after);
						}

                        drawnOpponentCards.Add(cardName);
                    }
                    else if ((beforeZone == playerMinions || beforeZone == playerSecrets) && afterZone == playerHand)
                    {
                        var speech = new EntitySpeech(
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_RETURNED_TO_PLAYER_HAND),
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_RETURNED_TO_PLAYER_HAND)
                        );
                        speeches.Add(after, speech);
                    }
                    else if ((beforeZone == opponentMinions || beforeZone == opponentSecrets) && afterZone == opponentHand)
                    {
                        var speech = new EntitySpeech(
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_RETURNED_TO_OPPONENT_HAND),
                            LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_RETURNED_TO_OPPONENT_HAND)
                        );
                        speeches.Add(after, speech);
                    }
                    else if (beforeZone == playerMinions && afterZone == opponentMinions)
                    {
                        var cardName = GetName(before);
                        takenControlByOpponentCards.Add(cardName);
                    }
                    else if (beforeZone == opponentMinions && afterZone == playerMinions)
                    {
                        var cardName = GetName(before);
                        takenControlByPlayerCards.Add(cardName);
                    }
                    else if (afterZone == opponentSecrets)
                    {
                        if (after.IsSecret())
                        {
                            var className = GameStrings.GetClassName(after.GetClass());
                            castOpponentSecrets.Add(className);
                        }

                        // TODO: Handle quests, sidequests and questlines differently
                    }
                    else if (afterZone == playerSecrets)
                    {
                        if (after.IsSecret())
                        {
                            var cardName = GetName(after);
                            castPlayerSecrets.Add(cardName);
                        }

                        // TODO: Handle quests, sidequests and questlines differently
                    }
                    else
                    {
                        var beforeZoneName = zoneNames[beforeZone];
                        var afterZoneName = zoneNames[afterZone];
                        var speech = new EntitySpeech(
                            LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_FROM_ZONE_TO_ZONE, beforeZoneName, afterZoneName),
                            LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_FROM_ZONE_TO_ZONE, beforeZoneName, afterZoneName)
                        );
                        speeches.Add(after, speech);
                    }
                }
                else if (zoneNames.ContainsKey(afterZone))
                {
                    var toZoneName = zoneNames[afterZone];
                    var speech = new EntitySpeech(
                        LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_TO_ZONE, toZoneName),
                        LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_TO_ZONE, toZoneName)
                    );
                    speeches.Add(after, speech);
                }
                else
                {
                    var speech = new EntitySpeech(
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_ZONES_GENERIC),
                        LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_ZONES_GENERIC)
                    );
                    speeches.Add(after, speech);
                }
            }

            var groupedMovementSpeeches = GroupSpeeches(entities, groups, speeches, false);

            InsertPlayerInducedZoneMovements(ret, drawnPlayerCards, LocalizationKey.GAMEPLAY_PLAYER_DREW_CARDS);
            InsertPlayerInducedZoneMovements(ret, drawnOpponentCards, LocalizationKey.GAMEPLAY_OPPONENT_DREW_CARDS);
            InsertPlayerInducedZoneMovements(ret, discardedPlayerCards, LocalizationKey.GAMEPLAY_PLAYER_DISCARDED_CARDS);
            InsertPlayerInducedZoneMovements(ret, discardedOpponentCards, LocalizationKey.GAMEPLAY_OPPONENT_DISCARDED_CARDS);
            InsertPlayerInducedZoneMovements(ret, takenControlByPlayerCards, LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_TAKEN_CONTROL_BY_PLAYER);
            InsertPlayerInducedZoneMovements(ret, takenControlByOpponentCards, LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_TAKEN_CONTROL_BY_OPPONENT);
            InsertPlayerInducedZoneMovements(ret, castPlayerSecrets, LocalizationKey.GAMEPLAY_PLAYER_CAST_SECRET);
            InsertOpponentSecretMovements(ret, castOpponentSecrets);

            ret.AddRange(groupedMovementSpeeches);

            return ret;
        }

        private static void InsertOpponentSecretMovements(List<string> ret, List<string> castOpponentSecrets)
        {
            if (castOpponentSecrets.Count == 1)
            {
                InsertZoneMovements(ret, castOpponentSecrets, LocalizationKey.GAMEPLAY_OPPONENT_CAST_SECRET, LocalizationKey.GAMEPLAY_OPPONENT_CAST_N_SECRETS);
            }
            else if (castOpponentSecrets.Count > 1)
            {
                ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_CAST_N_SECRETS, castOpponentSecrets.Count));
            }
        }

        private static Zone GetZone(Entity entity)
        {
            var controller = entity.GetController();

            switch(entity.GetZone())
            {
                case TAG_ZONE.PLAY:
                    return controller.GetBattlefieldZone();
                case TAG_ZONE.DECK:
                    return controller.GetDeckZone();
                case TAG_ZONE.HAND:
                    return controller.GetHandZone();
                case TAG_ZONE.GRAVEYARD:
                    return controller.GetGraveyardZone();
                case TAG_ZONE.SECRET:
                    return controller.GetSecretZone();
                default:
                    return null;
            }
        }

        private static void InsertZoneMovements(List<string> ret, List<string> cards, LocalizationKey singularKey, LocalizationKey pluralKey)
        {
            if (cards.Count == 0)
            {
                return;
            }

            ret.Add(FormatZoneMovementText(cards, singularKey, pluralKey));
        }

        private static void InsertPlayerInducedZoneMovements(List<string> ret, List<string> cards, LocalizationKey key)
        {
            if (cards.Count == 0)
            {
                return;
            }

            var counts = new Dictionary<string, int>();
            foreach (var card in cards)
            {
                if (!counts.ContainsKey(card))
                {
                    counts.Add(card, 1);
                }
                else
                {
                    counts[card]++;
                }
            }

            var cardNames = HumanizeNames(cards, counts);

            ret.Add(LocalizationUtils.Format(key, cardNames));
        }

        private static string GetCardNameForZoneMovement(Entity entity)
        {
            if (entity.GetCardType() != TAG_CARDTYPE.INVALID)
            {
                return GetEntityName(entity);
            }
            else
            {
                return LocalizationUtils.Get(LocalizationKey.GLOBAL_CARD);
            }
        }

        private static Dictionary<Entity, EntitySpeech> GetTransformedEntitySpeeches(List<EntityDiff> transformedEntities)
        {
            var ret = new Dictionary<Entity, EntitySpeech>(new EntityComparer());

            foreach (var entity in transformedEntities)
            {
                ret[entity.GetAfterEntity()] = entity.GetTransformedSpeech();
            }

            return ret;
        }

        private static Dictionary<Entity, EntitySpeech> GetDeadEntitySpeeches(List<EntityDiff> deadEntities)
        {
            var ret = new Dictionary<Entity, EntitySpeech>(new EntityComparer());

            foreach (var entity in deadEntities)
            {
                ret[entity.GetAfterEntity()] = entity.GetDeathSpeech();
            }

            return ret;
        }

        // A missing entity (no hero in Mercenaries) is left out
        private static List<Entity> ConcatEntities(List<Entity> list, Entity entity)
        {
            var ret = new List<Entity>(list.Count + 1);
            ret.AddRange(list);
            if (entity != null) ret.Add(entity);
            return ret;
        }

        private static List<Entity> ConcatEntities(List<Entity> l1, List<Entity> l2)
        {
            var ret = new List<Entity>(l1.Count + l2.Count);
            ret.AddRange(l1);
            ret.AddRange(l2);
            return ret;
        }

        private static List<Entity> ConcatEntities(Entity e1, Entity e2)
        {
            var ret = new List<Entity>(2);
            if (e1 != null) ret.Add(e1);
            if (e2 != null) ret.Add(e2);
            return ret;
        }

        private static void DebugEntityDiffs(List<EntityDiff> entityDiffs)
        {
            AccessibilityUtils.LogDebug("DebugEntityDiffs start");
            foreach (var diff in entityDiffs)
            {
                var rawDiff = diff.GetRawDiff();
                if (rawDiff.Count > 0)
                {
                    AccessibilityUtils.LogDebug($"DBG {diff.GetAfterEntity().GetName()}:");
                    foreach (var entry in rawDiff)
                    {
                        AccessibilityUtils.LogDebug($"DBG {entry}");
                    }
                }
            }
        }

        // Entities whose damage or healing was already said (MercenariesActionNarration), during one DescribeDiff
        private static ICollection<int> s_amountsAlreadySaid;

        internal static string DescribeDiff(PowerTaskList taskList, AccessibleInGameState before, AccessibleInGameState after, ICollection<int> amountsAlreadySaid)
        {
            s_amountsAlreadySaid = amountsAlreadySaid;
            try
            {
                return DescribeDiff(taskList, before, after);
            }
            finally
            {
                s_amountsAlreadySaid = null;
            }
        }

        internal static string DescribeDiff(PowerTaskList taskList, AccessibleInGameState before, AccessibleInGameState after)
        {
            var lines = new List<string>();

            // Handle starting turn when the game has just been created
            if (before == null && after != null && after.m_gameCreated)
            {
                // TODO: describer already has logic for this as well and Hogger is weird. Need to think
                return null;
            }

            if (before == null || after == null || !before.m_gameCreated || !after.m_gameCreated)
            {
                return null;
            }

            var sourceEntity = taskList.GetSourceEntity();

            AccessibilityUtils.LogDebug($"DBG Describing diff. sourceEntity={sourceEntity}");
            AccessibilityUtils.LogDebug(Environment.StackTrace);
            AccessibilityUtils.LogDebug("DebugDiff done");

            lines.AddRange(GetQuestProgressChanges(before, after));

            lines.AddRange(GetHeroChanges(before, after));

            lines.AddRange(GetSpeechLines(taskList, before, after));

            // Turn stuff. At the end so we describe any pending triggers before this (done when NEXT_STEP = MAIN_START)
            if (before.m_step != after.m_step && after.m_step == TAG_STEP.MAIN_START && after.m_currentPlayer == GameState.Get().GetFriendlySidePlayer())
            {
                // TODO: Doing this in powerlist describer now to see if it makes more sense to sync up with the animation
                //lines.Add($"You have {after.m_playerAvailableResources} mana");
            }
            else if (after.m_step > TAG_STEP.MAIN_START && after.m_step < TAG_STEP.MAIN_END)
            {
                lines.AddRange(GetResourceChanges(before, after));
            }

            lines.AddRange(GetSpellpowerChanges(before, after));

            return CombineLines(lines);
        }

        // A player's Spell Damage, as build 54 counted it. The game's TotalSpellpower works out a card's bonus: the
        // player's Spell Damage plus the card's own, and given the player itself in place of a card it counts the
        // player's twice. Build 54 changed that line of the game (a player asked about itself adds nothing); the
        // rewrite doesn't change game code, so every gain or loss was said at double its size (rewrite fix,
        // 5 December 2026: Bloodmage Thalnos was "gained 2 Spell Damage").
        private static int SpellDamage(Player player)
        {
            return player.TotalSpellpower(player) - player.GetTag(GAME_TAG.CURRENT_SPELLPOWER_BASE);
        }

        private static List<string> GetSpellpowerChanges(AccessibleInGameState before, AccessibleInGameState after)
        {
            var ret = new List<string>();

            if (before.m_playerSpellpower < after.m_playerSpellpower)
            {
                var amt = after.m_playerSpellpower - before.m_playerSpellpower;
                ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_PLAYER_GAINED_SPELL_DAMAGE, amt));
            }
            else if (after.m_playerSpellpower < before.m_playerSpellpower)
            {
                var amt = before.m_playerSpellpower - after.m_playerSpellpower;
                ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_PLAYER_LOST_SPELL_DAMAGE, amt));
            }

            if (before.m_opponentSpellpower < after.m_opponentSpellpower)
            {
                var amt = after.m_opponentSpellpower - before.m_opponentSpellpower;
                ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_OPPONENT_GAINED_SPELL_DAMAGE, amt));
            }
            else if (after.m_opponentSpellpower < before.m_opponentSpellpower)
            {
                var amt = before.m_opponentSpellpower - after.m_opponentSpellpower;
                ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_OPPONENT_LOST_SPELL_DAMAGE, amt));
            }

            return ret;
        }

        private static string CombineLines(List<string> lines)
        {
            var sb = new StringBuilder();

            foreach (var line in lines)
            {
                if (sb.Length > 0)
                {
                    sb.Append(". ");
                }

                sb.Append(line);
            }

            return sb.ToString();
        }

        private static List<string> GetQuestProgressChanges(AccessibleInGameState before, AccessibleInGameState after)
        {
            var ret = new List<string>();

            // Note: there can only be 1 progress at once since this is part of a quest trigger

            foreach (var entity in after.m_entities)
            {
                if (entity.IsQuest() || entity.IsSideQuest() || entity.IsQuestline())
                {
                    var beforeEntity = before.GetEntity(entity.GetEntityId());

                    if (beforeEntity != null)
                    {
                        var beforeProgress = AccessibleCardUtils.GetQuestProgressLine(beforeEntity);
                        var afterProgress = AccessibleCardUtils.GetQuestProgressLine(entity);

                        if (!beforeProgress.Equals(afterProgress))
                        {
                            ret.Add(afterProgress);
                        }
                    }
                }
                // Rewrite addition: a Puzzle Lab puzzle's progress (Survival's turns, Board Clear's steps)
                else if (entity.IsPuzzle())
                {
                    var beforeEntity = before.GetEntity(entity.GetEntityId());
                    int total = entity.GetTag(GAME_TAG.PUZZLE_PROGRESS_TOTAL);
                    if (beforeEntity != null && total > 0 && beforeEntity.GetTag(GAME_TAG.PUZZLE_PROGRESS) != entity.GetTag(GAME_TAG.PUZZLE_PROGRESS))
                    {
                        ret.Add(GameStrings.Format("GAMEPLAY_PROGRESS_X_OF_Y", entity.GetTag(GAME_TAG.PUZZLE_PROGRESS), total));
                    }
                }
            }

            return ret;
        }

        private static List<string> GetHeroChanges(AccessibleInGameState before, AccessibleInGameState after)
        {
            var ret = new List<string>();

            AddHeroChangeIfNeeded(ret, before.m_playerHero, after.m_playerHero, true);
            AddHeroChangeIfNeeded(ret, before.m_opponentHero, after.m_opponentHero, false);

            return ret;
        }

        private static void AddHeroChangeIfNeeded(List<string> ret, Entity heroBefore, Entity heroAfter, bool isFriendlyHero)
        {
            if (heroBefore == null || heroAfter == null)
            {
                return; // no heroes (Mercenaries)
            }
            if (heroBefore.GetEntityId() != heroAfter.GetEntityId())
            {
                var newHeroName = heroAfter.GetName();
                var translationKey = isFriendlyHero ? LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_PLAYER_HERO_CHANGED : LocalizationKey.GAMEPLAY_DIFF_MOVEMENT_OPPONENT_HERO_CHANGED;

                ret.Add(LocalizationUtils.Format(translationKey, newHeroName));
            }
        }

        private static List<string> GetResourceChanges(AccessibleInGameState before, AccessibleInGameState after)
        {
            var ret = new List<string>();

            var playerAvailableResourcesDiff = after.m_playerAvailableResources - before.m_playerAvailableResources;
            var playerResourcesDiff = after.m_playerResources - before.m_playerResources;
            var opponentAvailableResourcesDiff = after.m_opponentAvailableResources - before.m_opponentAvailableResources;
            var opponentResourcesDiff = after.m_opponentResources - before.m_opponentResources;

            if (!AccessibleGameplayUtils.IsPlayingBattlegrounds())
			{
				ret.AddRange(GetResourceChanges(true, playerAvailableResourcesDiff, playerResourcesDiff));
				ret.AddRange(GetResourceChanges(false, opponentAvailableResourcesDiff, opponentResourcesDiff));
			}

			if (playerAvailableResourcesDiff != 0)
			{
                AccessibleGameplay.Get().OnPlayerAvailableResourcesChanged(before.m_playerAvailableResources, after.m_playerAvailableResources);
			}

            return ret;
        }

        private static List<string> GetResourceChanges(bool friendlySidePlayer, int availableResourcesDiff, int resourcesDiff)
        {
            var ret = new List<string>();

            if (resourcesDiff > 0)
            {
                if (availableResourcesDiff > 0)
                {
                    if (availableResourcesDiff >= resourcesDiff)
                    {
                        if (friendlySidePlayer)
                        {
                            ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_PLAYER_GAINED_MANA, availableResourcesDiff));
                        }
                        else
                        {
                            ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_OPPONENT_GAINED_MANA, availableResourcesDiff));
                        }
                    }
                    else
                    {
                        var numEmptyManaCrystals = resourcesDiff - availableResourcesDiff;

                        if (friendlySidePlayer)
                        {
                            ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_PLAYER_GAINED_MANA_AND_EMPTY_MANA_CRYSTALS, availableResourcesDiff, numEmptyManaCrystals));
                        }
                        else
                        {
                            ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_OPPONENT_GAINED_MANA_AND_EMPTY_MANA_CRYSTALS, availableResourcesDiff, numEmptyManaCrystals));
                        }
                    }
                }
                else
                {
                    if (friendlySidePlayer)
                    {
                        ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_PLAYER_GAINED_EMPTY_MANA_CRYSTALS, resourcesDiff));
                    }
                    else
                    {
                        ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_OPPONENT_GAINED_EMPTY_MANA_CRYSTALS, resourcesDiff));
                    }
                }
            }
            else if (availableResourcesDiff > 0)
            {
                if (friendlySidePlayer)
                {
                    ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_PLAYER_GAINED_MANA, availableResourcesDiff));
                }
                else
                {
                    ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_OPPONENT_GAINED_MANA, availableResourcesDiff));
                }
            }

            return ret;
        }

        private static List<string> GetSpeechLines(PowerTaskList taskList, AccessibleInGameState before, AccessibleInGameState after)
        {
            return GetDiffSpeech(taskList.GetSourceEntity(), before, after);
        }

        private static List<EntityDiff> GetAffectedEntities(List<EntityDiff> entityDiffs)
        {
            var ret = new List<EntityDiff>();

            foreach (var diff in entityDiffs)
            {
                if (diff.HasChanges())
                {
                    ret.Add(diff);
                }
            }

            return ret;
        }

        private static List<EntityDiff> CreateEntityDiffs(AccessibleInGameState before, AccessibleInGameState after)
        {
            var ret = new List<EntityDiff>();

            foreach (var entityBefore in before.m_entities)
            {
                var entityAfter = after.GetEntity(entityBefore.GetEntityId());

                if (entityAfter != null)
                {
                    ret.Add(new EntityDiff(entityBefore, entityAfter, before, after));
                }
            }

            return ret;
        }

        private static List<EntityDiff> GetMovedEntities(Entity sourceEntity, List<EntityDiff> entityDiffs, List<Entity> entitiesAfterMovement)
        {
            var ret = new List<EntityDiff>();

            // Must iterate through entitiesAfterMovement or they will be out of order. e.g. drawing 2 cards means drawing the last 2 from your deck into your hand in rev order
            Dictionary<Entity, EntityDiff> entityAfterToEntityDiff = new Dictionary<Entity, EntityDiff>();

            foreach (var diff in entityDiffs)
            {
                if (!entityAfterToEntityDiff.ContainsKey(diff.GetAfterEntity()))
                {
                    entityAfterToEntityDiff.Add(diff.GetAfterEntity(), diff);
                }
                else
                {
                    AccLog.Print($"Ignored duplicate entity in GetMovedEntities: {diff.GetAfterEntity().GetName()}");
                }
            }

            var orderedEntityDiffs = new List<EntityDiff>(entityDiffs.Count);

            foreach (var entity in entitiesAfterMovement)
            {
                if (entityAfterToEntityDiff.ContainsKey(entity))
                {
                    orderedEntityDiffs.Add(entityAfterToEntityDiff[entity]);
                }
            }

            foreach (var diff in orderedEntityDiffs)
            {
                if (sourceEntity != null && diff.GetEntityId() == sourceEntity.GetEntityId())
                {
                    // Ignore source as we handle explicit movement outside (in the powerTaskList describer)
                    continue;
                }

                if (diff.MovedZone())
                {
                    ret.Add(diff);
                }
            }

            return ret;
        }

        private static List<Entity> GetDestroyedEntities(AccessibleInGameState before, AccessibleInGameState after)
        {
            List<Entity> ret = new List<Entity>();

            foreach (var entityBefore in before.m_entities)
            {
                if (after.GetEntity(entityBefore.GetEntityId()) == null)
                {
                    ret.Add(entityBefore);
                }
            }

            return ret;
        }

        private static List<Entity> GetNewEntities(AccessibleInGameState before, AccessibleInGameState after)
        {
            List<Entity> ret = new List<Entity>();

            foreach (var entityAfter in after.m_entities)
            {
                var entityBefore = before.GetEntity(entityAfter.GetEntityId());
                if (entityBefore == null || entityBefore.GetZone() == TAG_ZONE.SETASIDE && entityBefore.GetZone() != entityAfter.GetZone())
                {
                    ret.Add(entityAfter);
                }
            }

            return ret;
        }

        private static List<EntityDiff> GetTransformedEntities(List<EntityDiff> affectedEntities)
        {
            var ret = new List<EntityDiff>();

            foreach (var entityDiff in affectedEntities)
            {
                if (entityDiff.HasTransformed() && IsInRelevantNarrationZone(entityDiff.GetAfterEntity()))
                {
                    ret.Add(entityDiff);
                }
            }

            return ret;
        }

		private static bool IsInRelevantNarrationZone(Entity entity)
		{
            // Some zones would be narrated otherwise
            // e.g. Dredge "transforms" entities in the DECK zone (since the related ID goes from INVALID to a named entity)
            var zone = entity.GetZone();

            return zone != TAG_ZONE.DECK && zone != TAG_ZONE.SETASIDE && zone != TAG_ZONE.GRAVEYARD && zone != TAG_ZONE.REMOVEDFROMGAME;
		}

		private static List<EntityDiff> GetJustDiedEntities(List<EntityDiff> affectedEntities)
        {
            var ret = new List<EntityDiff>();

            foreach (var entityDiff in affectedEntities)
            {
                if (entityDiff.HasDied() && entityDiff.GetDeathSpeech().SingularSpeech.Length > 0) // Length > 0 is because of replacing weapons e.g. equipping 1 wicked knife when 1 already exists
                {
                    ret.Add(entityDiff);
                }
            }

            return ret;
        }

        private static List<Entity> Clone(List<Entity> entities)
        {
            List<Entity> ret = new List<Entity>(entities.Count);

            foreach (var entity in entities)
            {
                ret.Add(entity.CloneForAccessibility());
            }

            return ret;
        }

        private static Entity Clone(Entity entity)
        {
            if (entity == null)
            {
                return null;
            }

            return entity.CloneForAccessibility();
        }

        private static List<Entity> GetEntitiesFromZone(Zone zone)
        {
            var ret = new List<Entity>();
            var cards = zone.GetCards();

            if (cards == null)
            {
                return ret;
            }

            foreach (var card in cards)
            {
                ret.Add(card.GetEntity());
            }

            return ret;
        }

        #region Weapon stuff

        private static HashSet<Entity> s_heroWeaponBroke = new HashSet<Entity>(new EntityComparer());
        private static HashSet<Entity> s_heroSheathedWeapon = new HashSet<Entity>(new EntityComparer());
        private static HashSet<Entity> s_heroUnsheathedWeapon = new HashSet<Entity>(new EntityComparer());

        internal static void MarkWeaponUnsheathed(Entity hero)
        {
            AccessibilityUtils.LogDebug($"WEP MarkWeaponUnsheathed: {hero}");
            s_heroUnsheathedWeapon.Add(hero);
        }

        internal static void MarkWeaponSheathed(Entity hero)
        {
            AccessibilityUtils.LogDebug($"WEP MarkWeaponSheathed: {hero}");
            s_heroSheathedWeapon.Add(hero);
        }


        internal static void Reset()
        {
            s_heroWeaponBroke.Clear();
            s_heroSheathedWeapon.Clear();
            s_heroUnsheathedWeapon.Clear();
        }

        #endregion
    }
}
