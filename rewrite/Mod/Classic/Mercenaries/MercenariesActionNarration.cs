using System;
using System.Collections.Generic;
using PegasusGame;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // Mercenaries battles (rewrite, 5 December 2026, the player's request): an ability is said in one sentence once all
    // of it has happened: who used it, on whom, and what it did to them ("Your opponent's Grommash Hellscream attacked
    // Your Cariel Roame with Crusader's Blow, dealing 8 damage"), then whatever else changed (other damage, deaths,
    // buffs) as before. Before this, an ability was "Your opponent played Crusader's Blow", an attack between two
    // minions was said without its damage (build 54 leaves that to the board), and in Mercenaries every attack is one.
    // An ability runs as several task lists (its play, the attack inside it, triggers): the state from before the
    // ability is kept until the last of them has ended, and the whole change is described then.
    // Changed 12 December 2026 (player: "Yes, say it at start", after testers heard "an action, a few seconds of silence,
    // then another action"): the sentence waited for the ability's animation, so each one played in silence. Now "{owner}
    // used {ability} on {target}" is said as soon as any task list of the ability runs (StartSentence), and when it
    // ends, what it did (build 54's "took N damage" and the rest). The one-sentence form is kept for an ability whose
    // start wasn't said.
    internal sealed class MercenariesActionNarration
    {
        private PowerTaskList m_origin;
        private int m_ownerId;
        private int m_targetId;
        private int m_defenderId;
        private string m_ownerName;
        private string m_abilityName;
        private string m_targetName;
        private string m_defenderName;
        private readonly Dictionary<int, int> m_damage = new Dictionary<int, int>();
        private readonly Dictionary<int, int> m_healing = new Dictionary<int, int>();
        private readonly List<string> m_otherLines = new List<string>();

        // The state after the last task list of the ability seen so far
        internal AccessibleInGameState LatestState { get; private set; }

        internal bool Pending => m_origin != null;

        internal void Reset()
        {
            m_origin = null;
            m_ownerId = m_targetId = m_defenderId = 0;
            m_ownerName = m_abilityName = m_targetName = m_defenderName = null;
            m_damage.Clear();
            m_healing.Clear();
            m_otherLines.Clear();
            LatestState = null;
        }

        // The first task list of a mercenary's ability (its play block)
        internal static bool IsAbilityPlay(PowerTaskList taskList)
        {
            if (taskList == null || !taskList.IsOrigin() || !taskList.IsPlayBlock())
            {
                return false;
            }
            var source = taskList.GetSourceEntity(false);
            return source != null && source.IsLettuceAbility() && source.GetLettuceAbilityOwner() != null;
        }

        // The ability's play block this task list belongs to (itself, a later part of it, or a block inside it), or null
        internal static PowerTaskList AbilityOrigin(PowerTaskList taskList)
        {
            for (var list = taskList; list != null; list = list.GetParent())
            {
                var origin = list.GetOrigin();
                if (IsAbilityPlay(origin))
                {
                    return origin;
                }
            }
            return null;
        }

        // "{owner} used {ability} on {target}" or "{owner} used {ability}", said when the ability starts
        internal static string StartSentence(PowerTaskList origin)
        {
            var ability = origin.GetSourceEntity(false);
            var owner = ability.GetLettuceAbilityOwner();
            var target = origin.GetTargetEntity(false);
            if (target != null && target.GetEntityId() != owner.GetEntityId())
            {
                return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_USED_ON", "{0} used {1} on {2}", NameOf(owner), AccessibleSpeechUtils.SpokenName(ability), NameOf(target));
            }
            return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_USED", "{0} used {1}", NameOf(owner), AccessibleSpeechUtils.SpokenName(ability));
        }

        internal PowerTaskList Origin => m_origin;

        internal void Start(PowerTaskList taskList)
        {
            Reset();
            var ability = taskList.GetSourceEntity(false);
            var owner = ability.GetLettuceAbilityOwner();
            m_origin = taskList;
            m_abilityName = AccessibleSpeechUtils.SpokenName(ability);
            m_ownerId = owner.GetEntityId();
            m_ownerName = NameOf(owner);
            var target = taskList.GetTargetEntity(false);
            if (target != null)
            {
                m_targetId = target.GetEntityId();
                m_targetName = NameOf(target);
            }
        }

        // A task list of the ability: its own block, or a block inside it (the attack, triggers)
        internal bool Owns(PowerTaskList taskList)
        {
            if (m_origin == null || taskList == null)
            {
                return false;
            }
            if (taskList.GetOrigin() == m_origin)
            {
                return true;
            }
            for (var parent = taskList.GetParent(); parent != null; parent = parent.GetParent())
            {
                if (parent.GetOrigin() == m_origin)
                {
                    return true;
                }
            }
            return false;
        }

        // The ability's block ends with this task list
        internal bool IsLast(PowerTaskList taskList) => taskList.GetOrigin() == m_origin && taskList.IsEndOfBlock();

        // What a task list of the ability did: who the mercenary attacked, damage and healing, and what was said
        internal void Collect(PowerTaskList taskList, List<string> lines, AccessibleInGameState state)
        {
            if (taskList.IsOrigin() && taskList.IsBlockType(HistoryBlock.Type.ATTACK) && m_defenderId == 0)
            {
                var attacker = taskList.GetAttacker();
                var defender = taskList.GetDefender();
                if (attacker != null && defender != null && attacker.GetEntityId() == m_ownerId)
                {
                    m_defenderId = defender.GetEntityId();
                    m_defenderName = defender.GetEntityId() == m_targetId && m_targetName != null ? m_targetName : NameOf(defender);
                }
            }
            foreach (var task in taskList.GetTaskList())
            {
                if (task.GetPower() is Network.HistMetaData meta && (meta.MetaType == HistoryMeta.Type.DAMAGE || meta.MetaType == HistoryMeta.Type.HEALING))
                {
                    var amounts = meta.MetaType == HistoryMeta.Type.DAMAGE ? m_damage : m_healing;
                    foreach (var id in meta.Info)
                    {
                        amounts.TryGetValue(id, out var sum);
                        amounts[id] = sum + meta.Data;
                    }
                }
            }
            if (lines != null)
            {
                m_otherLines.AddRange(lines);
            }
            LatestState = state;
        }

        // The sentence for the whole ability, then what else changed since before it
        // startSaid: the ability's start was said already (StartSentence), so only what it did follows
        internal List<string> Describe(PowerTaskList last, AccessibleInGameState before, AccessibleInGameState after, bool startSaid = false)
        {
            var lines = new List<string>();
            try
            {
                if (startSaid)
                {
                    lines.AddRange(m_otherLines);
                    var result = AccessibleInGameState.DescribeDiff(m_origin ?? last, before, after, new HashSet<int>());
                    if (!string.IsNullOrEmpty(result))
                    {
                        lines.Add(result);
                    }
                    return lines;
                }

                string sentence;
                int subjectId;
                if (m_defenderId != 0)
                {
                    sentence = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ATTACKED_WITH", "{0} attacked {1} with {2}", m_ownerName, m_defenderName, m_abilityName);
                    subjectId = m_defenderId;
                }
                else if (m_targetId != 0 && m_targetId != m_ownerId)
                {
                    sentence = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_USED_ON", "{0} used {1} on {2}", m_ownerName, m_abilityName, m_targetName);
                    subjectId = m_targetId;
                }
                else
                {
                    sentence = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_USED", "{0} used {1}", m_ownerName, m_abilityName);
                    subjectId = m_ownerId;
                }

                var alreadySaid = new HashSet<int>();
                int damage = Amount(m_damage, subjectId);
                int healing = Amount(m_healing, subjectId);
                // A mercenary using an ability on nobody in particular: only healing of itself is its result
                bool onItself = m_defenderId == 0 && (m_targetId == 0 || m_targetId == m_ownerId);
                if (damage > 0 && !onItself)
                {
                    sentence = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_DEALING_DAMAGE", "{0}, dealing {1} damage", sentence, damage);
                    alreadySaid.Add(subjectId);
                }
                else if (healing > 0 && damage == 0)
                {
                    sentence = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RESTORING_HEALTH", "{0}, restoring {1} health", sentence, healing);
                    alreadySaid.Add(subjectId);
                }
                lines.Add(sentence);
                lines.AddRange(m_otherLines);
                var rest = AccessibleInGameState.DescribeDiff(m_origin ?? last, before, after, alreadySaid);
                if (!string.IsNullOrEmpty(rest))
                {
                    lines.Add(rest);
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogDebug($"Mercenaries action narration failed: {e}");
                lines.AddRange(m_otherLines);
            }
            finally
            {
                Reset();
            }
            return lines;
        }

        private static int Amount(Dictionary<int, int> amounts, int id) => amounts.TryGetValue(id, out var amount) ? amount : 0;

        // "Your Cariel Roame", "Your opponent's second Boggy": said while it's still on the board
        private static string NameOf(Entity entity)
        {
            try
            {
                return AccessibleSpeechUtils.GetFullNameInZone(entity);
            }
            catch (Exception)
            {
                return AccessibleSpeechUtils.GetFullName(entity);
            }
        }
    }
}
