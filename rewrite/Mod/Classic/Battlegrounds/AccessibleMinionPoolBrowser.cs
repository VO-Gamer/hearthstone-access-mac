using System;
using System.Collections.Generic;
using System.Linq;
using PegasusGame;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // Rewrite addition (asked for on 21 November 2026): the game's minion pool tray, which sighted players open during a
    // Battlegrounds match to see every minion (and Tavern spell) in this game's pool by type and tier. Shift+O opens it:
    // Up/Down choose a type, Enter opens it; then Left/Right go through the cards of a tier, Up/Down read the card's
    // lines (as in the collection manager), Tab/Shift+Tab and the number keys change tier, Backspace goes back.
    // The data is the game's own (BattlegroundsMinionGalleryManager, filled from the server each match), grouped the way
    // the game's tray groups it. Nothing in the game is clicked or changed.
    class AccessibleMinionPoolBrowser
    {
        private const int SPELL_KEY = -1;

        private class Entry
        {
            internal EntityDef Def;
            internal int Tier;
            internal bool Banned;
            internal bool Spell;
        }

        private class PoolType
        {
            internal int Key;
            internal string Name;
            internal List<Entry> Cards = new List<Entry>();
        }

        // Also used by the type filter: a minion counts as these types in the pool without being them
        internal static readonly Dictionary<GAME_TAG, TAG_RACE> s_subsetTags = new Dictionary<GAME_TAG, TAG_RACE>
        {
            { GAME_TAG.BACON_SUBSET_BEAST, TAG_RACE.BEAST },
            { GAME_TAG.BACON_SUBSET_DEMON, TAG_RACE.DEMON },
            { GAME_TAG.BACON_SUBSET_DRAGON, TAG_RACE.DRAGON },
            { GAME_TAG.BACON_SUBSET_ELEMENTALS, TAG_RACE.ELEMENTAL },
            { GAME_TAG.BACON_SUBSET_MECH, TAG_RACE.MECHANICAL },
            { GAME_TAG.BACON_SUBSET_MURLOC, TAG_RACE.MURLOC },
            { GAME_TAG.BACON_SUBSET_NAGA, TAG_RACE.NAGA },
            { GAME_TAG.BACON_SUBSET_PIRATE, TAG_RACE.PIRATE },
            { GAME_TAG.BACON_SUBSET_QUILLBOAR, TAG_RACE.QUILBOAR },
            { GAME_TAG.BACON_SUBSET_UNDEAD, TAG_RACE.UNDEAD },
            { GAME_TAG.BACON_SUBSET_ABERRATION, TAG_RACE.ABERRATION },
        };

        private static readonly List<TAG_RACE> s_typeOrder = new List<TAG_RACE>
        {
            TAG_RACE.ALL, TAG_RACE.INVALID, TAG_RACE.ABERRATION, TAG_RACE.BEAST, TAG_RACE.DEMON, TAG_RACE.DRAGON,
            TAG_RACE.ELEMENTAL, TAG_RACE.MECHANICAL, TAG_RACE.MURLOC, TAG_RACE.NAGA, TAG_RACE.PIRATE, TAG_RACE.QUILBOAR,
            TAG_RACE.UNDEAD,
        };

        private readonly AccessibleComponent m_parent;
        private readonly Action m_onClose;
        private readonly List<PoolType> m_types;
        private readonly AccessibleMenu m_typeMenu;

        // The open type (null while choosing a type)
        private PoolType m_type;
        private List<int> m_tiers;
        private int m_tierIndex;
        private List<Entry> m_tierCards;
        private int m_cardIndex;
        private List<string> m_lines;
        private int m_lineIndex;

        // Null (after saying why) when the game has no pool to show yet
        internal static AccessibleMinionPoolBrowser Open(AccessibleComponent parent, Action onClose)
        {
            List<PoolType> types = null;
            try
            {
                types = ReadPool();
            }
            catch (Exception e)
            {
                HearthstoneAccess.ModLog.Info("minion pool: could not read the pool: " + e);
            }
            if (types == null || types.Count == 0)
            {
                AccessibilityMgr.Output(parent, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_POOL_UNAVAILABLE", "The minion pool isn't available yet."));
                return null;
            }
            HearthstoneAccess.ModLog.Info("minion pool: opened (" + string.Join(", ", types.Select(t => t.Name + " " + t.Cards.Count)) + ")");
            return new AccessibleMinionPoolBrowser(parent, onClose, types);
        }

        private AccessibleMinionPoolBrowser(AccessibleComponent parent, Action onClose, List<PoolType> types)
        {
            m_parent = parent;
            m_onClose = onClose;
            m_types = types;
            m_typeMenu = new AccessibleMenu(parent, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_POOL", "Minion pool"), Close);
            foreach (var type in types)
            {
                var t = type;
                m_typeMenu.AddOption($"{t.Name}, {t.Cards.Count}", () => OpenType(t));
            }
            m_typeMenu.StartReading();
        }

        private static List<PoolType> ReadPool()
        {
            var mgr = BattlegroundsMinionGalleryManager.Get();
            var pool = mgr.Field<List<BattlegroundsMinionPoolData>>("m_poolData");
            var active = mgr.Field<List<int>>("m_activeMinionTypesInPool") ?? new List<int>();
            if (pool == null || pool.Count == 0)
            {
                return null;
            }

            var byKey = new Dictionary<int, PoolType>();
            void Add(int key, Entry entry)
            {
                if (!byKey.TryGetValue(key, out var type))
                {
                    type = new PoolType { Key = key, Name = TypeName(key) };
                    byKey[key] = type;
                }
                type.Cards.Add(entry);
            }

            foreach (var data in pool)
            {
                if (data == null)
                {
                    continue;
                }
                var def = DefLoader.Get().GetEntityDef(data.CardDBID);
                if (def == null)
                {
                    continue;
                }
                var entry = new Entry { Def = def, Tier = data.Tier, Banned = data.Banned, Spell = data.CardType == (int)TAG_CARDTYPE.BATTLEGROUND_SPELL };
                if (entry.Spell)
                {
                    Add(SPELL_KEY, entry);
                    continue;
                }
                foreach (int type in data.MinionType)
                {
                    if (active.Contains(type))
                    {
                        Add(type, entry);
                    }
                }
                // Minions that count as a type for the pool without being that type (as the game's tray adds them)
                foreach (var subset in s_subsetTags)
                {
                    int type = (int)subset.Value;
                    if (def.HasTag(subset.Key) && active.Contains(type) && !data.MinionType.Contains(type))
                    {
                        Add(type, entry);
                    }
                }
            }

            foreach (var type in byKey.Values)
            {
                type.Cards.Sort((a, b) => a.Tier != b.Tier ? a.Tier.CompareTo(b.Tier) : string.Compare(a.Def.GetName(), b.Def.GetName(), StringComparison.OrdinalIgnoreCase));
            }
            // The game's order: Tavern spells, every type, neutral, then the types
            return byKey.Values.OrderBy(t => t.Key == SPELL_KEY ? -1 : s_typeOrder.IndexOf((TAG_RACE)t.Key)).ToList();
        }

        private static string TypeName(int key)
        {
            if (key == SPELL_KEY)
            {
                return GameStrings.Get("GAMEPLAY_BACON_GUIDE_TAVERN_SPELL_TAB");
            }
            switch (key)
            {
                case 0: return GameStrings.Get("GLOBAL_CLASS_NEUTRAL");
                case 26: return GameStrings.Get("GLOBAL_RACE_ALL");
                default: return GameStrings.GetRaceNameBattlegrounds((TAG_RACE)key);
            }
        }

        internal string GetHelp()
        {
            if (m_type == null)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_POOL_HELP_TYPES", "Use the up and down arrows to choose a type, and Enter to see its cards. Backspace or Shift + O closes the minion pool.");
            }
            return Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_POOL_HELP_CARDS", "Use the left and right arrows to go through the cards of this tier, and the up and down arrows to read a card. Tab and Shift + Tab change tier, or press a tier's number. Backspace goes back to the types, and Shift + O closes the minion pool.");
        }

        internal void HandleInput()
        {
            if (AccessibleKey.BATTLEGROUNDS_MINION_POOL.IsPressed())
            {
                Close();
                return;
            }
            if (m_type == null)
            {
                m_typeMenu.HandleAccessibleInput();
                return;
            }

            int? num = AccessibleInputMgr.TryGetPressedNumKey();
            if (num.HasValue)
            {
                int index = m_tiers.IndexOf(num.Value);
                if (index < 0)
                {
                    AccessibilityMgr.Output(m_parent, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_POOL_NO_TIER_CARDS", "No tier {0} cards.", num.Value));
                }
                else
                {
                    SelectTier(index);
                }
            }
            else if (AccessibleKey.READ_NEXT_VALID_ITEM.IsPressed())
            {
                SelectTier((m_tierIndex + 1) % m_tiers.Count);
            }
            else if (AccessibleKey.READ_PREV_VALID_ITEM.IsPressed())
            {
                SelectTier((m_tierIndex + m_tiers.Count - 1) % m_tiers.Count);
            }
            else if (AccessibleKey.READ_NEXT_ITEM.IsPressed())
            {
                SelectCard(Math.Min(m_cardIndex + 1, m_tierCards.Count - 1));
            }
            else if (AccessibleKey.READ_PREV_ITEM.IsPressed())
            {
                SelectCard(Math.Max(m_cardIndex - 1, 0));
            }
            else if (AccessibleKey.READ_FIRST_ITEM.IsPressed())
            {
                SelectCard(0);
            }
            else if (AccessibleKey.READ_LAST_ITEM.IsPressed())
            {
                SelectCard(m_tierCards.Count - 1);
            }
            else if (AccessibleKey.READ_NEXT_LINE.IsPressed())
            {
                ReadLine(Math.Min(m_lineIndex + 1, m_lines.Count - 1));
            }
            else if (AccessibleKey.READ_PREV_LINE.IsPressed())
            {
                ReadLine(Math.Max(m_lineIndex - 1, 0));
            }
            else if (AccessibleKey.READ_CUR_LINE.IsPressed())
            {
                ReadLine(m_lineIndex);
            }
            else if (AccessibleKey.BACK.IsPressed())
            {
                m_type = null;
                m_typeMenu.StartReading(false);
            }
        }

        private void OpenType(PoolType type)
        {
            m_type = type;
            m_tiers = type.Cards.Select(c => c.Tier).Distinct().OrderBy(t => t).ToList();
            AccessibilityMgr.Output(m_parent, type.Name);
            SelectTier(0);
        }

        private void SelectTier(int index)
        {
            m_tierIndex = index;
            int tier = m_tiers[index];
            m_tierCards = m_type.Cards.Where(c => c.Tier == tier).ToList();
            AccessibilityMgr.Output(m_parent, $"{LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER, tier)}, {m_tierCards.Count}");
            SelectCard(0);
        }

        private void SelectCard(int index)
        {
            m_cardIndex = index;
            m_lines = GetLines(m_tierCards[index]);
            ReadLine(0);
        }

        private void ReadLine(int index)
        {
            m_lineIndex = index;
            AccessibilityMgr.Output(m_parent, m_lines[index]);
        }

        private static List<string> GetLines(Entry entry)
        {
            var def = entry.Def;
            var lines = new List<string>();
            lines.Add(entry.Banned ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_POOL_BANNED", "{0}, banned", def.GetName()) : def.GetName());
            if (entry.Spell)
            {
                lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_COST, def.GetCost()));
            }
            else
            {
                lines.Add(LocalizationUtils.Format(LocalizationKey.READ_CARD_ATK_HEALTH, def.GetATK(), def.GetHealth()));
            }
            AccessibleCardUtils.AddLineIfExists(def.GetCardTextInHand(), lines);
            AccessibleCardUtils.AddLineIfExists(def.GetRaceText(), lines);
            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER, entry.Tier));
            return lines;
        }

        private void Close()
        {
            AccessibilityMgr.Output(m_parent, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_POOL_CLOSED", "Closed the minion pool."));
            m_onClose();
        }
    }
}
