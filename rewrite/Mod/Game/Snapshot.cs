using System.Collections.Generic;
using System.Text;

namespace HearthstoneAccess.Game
{
    // Plain data captured once from the game (GameBinding.CaptureMatch). Rows and the narrator read this, never the
    // game. Entity references are kept as ids; actions look the entity up again when they run.
    internal enum CardKind { Other, Minion, Spell, Weapon, Hero, HeroPower, Location, Secret }

    internal enum Area { None, Hand, Board, Hero, HeroPower, Weapon, Secrets, Deck, Graveyard, Other }

    internal sealed class CardInfo
    {
        public int Id;
        public string CardId;
        public string Name;
        public string ClassName; // e.g. "Mage" (secrets show their class even when hidden)
        public CardKind Kind;
        public bool Friendly;
        public Area Area;
        public int ZoneTag;     // TAG_ZONE as int, for diffs
        public int Position;    // 1-based zone position
        public int Cost;
        public int Atk;
        public int Health;      // current (health minus damage)
        public int MaxHealth;
        public int Armor;
        public int Durability;  // weapons: current; locations: durability
        public bool Revealed;   // the player can know what this card is
        public bool Taunt, DivineShield, Stealth, Frozen, Windfury, Rush, Charge, Poisonous, Venomous, Lifesteal,
            Reborn, Immune, Dormant, Silenced, Exhausted, Asleep, Elusive;
        public int AttacksThisTurn;
        public bool Attacking, Defending;
        public bool CanAct;      // the server offered an action for it right now
        public bool IsTarget;    // valid target for the action being targeted
        public bool IsChoice;    // one of the current choices
        public bool Chosen;      // marked in the current choice (mulligan: will be replaced)

        // A compact fingerprint of what's spoken about it, for change detection
        public void AppendSignature(StringBuilder sb)
        {
            sb.Append(Id).Append(':').Append((int)Kind).Append(':').Append((int)Area).Append(':')
                .Append(ZoneTag).Append(':').Append(Position).Append(':')
                .Append(Cost).Append(':').Append(Atk).Append(':').Append(Health).Append(':').Append(MaxHealth).Append(':')
                .Append(Armor).Append(':').Append(Durability).Append(':').Append(Friendly ? 1 : 0)
                .Append(Revealed ? 'V' : '-').Append(Taunt ? 'T' : '-').Append(DivineShield ? 'D' : '-')
                .Append(Stealth ? 'S' : '-').Append(Frozen ? 'F' : '-').Append(Windfury ? 'W' : '-')
                .Append(Rush ? 'R' : '-').Append(Charge ? 'C' : '-').Append(Poisonous ? 'P' : '-')
                .Append(Venomous ? 'N' : '-').Append(Lifesteal ? 'L' : '-').Append(Reborn ? 'B' : '-')
                .Append(Immune ? 'I' : '-').Append(Dormant ? 'Z' : '-').Append(Silenced ? 'L' : '-')
                .Append(Exhausted ? 'E' : '-').Append(Asleep ? 'S' : '-').Append(Elusive ? 'U' : '-')
                .Append(Attacking ? 'A' : '-').Append(Defending ? 'D' : '-').Append(CanAct ? 'A' : '-')
                .Append(IsTarget ? 'G' : '-').Append(IsChoice ? 'C' : '-').Append(Chosen ? 'X' : '-')
                .Append(AttacksThisTurn).Append(':');
            MatchSnapshot.AppendText(sb, CardId);
            MatchSnapshot.AppendText(sb, Name);
            MatchSnapshot.AppendText(sb, ClassName);
        }
    }

    internal sealed class PlayerInfo
    {
        public string Name;
        public int Mana;          // available now
        public int MaxMana;       // crystals
        public int Overloaded;    // locked this turn
        public int Corpses;
        public int DeckCount;
        public int HandCount;
        public CardInfo Hero;
        public CardInfo HeroPower;
        public CardInfo Weapon;
        public readonly List<CardInfo> Hand = new List<CardInfo>();
        public readonly List<CardInfo> Board = new List<CardInfo>();
        public readonly List<CardInfo> Secrets = new List<CardInfo>();
        public readonly HashSet<int> DeckIds = new HashSet<int>();
        public readonly HashSet<int> HandIds = new HashSet<int>();
    }

    internal enum Mode { None, Waiting, Mulligan, Main, Target, SubOption, Choice, GameOver }

    internal sealed class MatchSnapshot
    {
        public float Time;
        public int Turn;
        public bool MyTurn;
        public bool? FriendlyGoesFirst;
        public Mode Mode;
        public PlayerInfo Me = new PlayerInfo();
        public PlayerInfo Them = new PlayerInfo();
        public readonly Dictionary<int, CardInfo> ById = new Dictionary<int, CardInfo>();

        // Targeting / sub-options / choices
        public int TargetSourceId;
        public readonly List<CardInfo> Choices = new List<CardInfo>();
        public int ChoiceMin, ChoiceMax;
        public bool ChoiceIsMulligan;
        public int ChoiceSourceId;
        public bool MulliganWaitingForInput;

        // Combat in progress (game entity's proposed attacker/defender)
        public int ProposedAttacker, ProposedDefender;

        public string Result; // set when the game is over: "won", "lost", "tied"
        public bool EndTurnAvailable;
        public bool HasValidPlays;
        public string Signature;

        internal string CalculateSignature()
        {
            var sb = new StringBuilder();
            sb.Append(Turn).Append('|').Append(MyTurn).Append('|').Append(FriendlyGoesFirst).Append('|')
                .Append((int)Mode).Append('|').Append(EndTurnAvailable).Append('|').Append(HasValidPlays).Append('|')
                .Append(ChoiceSourceId).Append('|').Append(ChoiceMin).Append('|').Append(ChoiceMax).Append('|')
                .Append(ChoiceIsMulligan).Append('|').Append(MulliganWaitingForInput).Append('|')
                .Append(TargetSourceId).Append('|').Append(ProposedAttacker).Append('|').Append(ProposedDefender).Append('|');
            AppendText(sb, Result);
            AppendPlayer(sb, Me);
            AppendPlayer(sb, Them);
            AppendCards(sb, Choices);
            foreach (var card in ById.Values)
            {
                card.AppendSignature(sb);
            }
            return sb.ToString();
        }

        private static void AppendPlayer(StringBuilder sb, PlayerInfo player)
        {
            AppendText(sb, player.Name);
            sb.Append(player.Mana).Append('|').Append(player.MaxMana).Append('|').Append(player.Overloaded).Append('|')
                .Append(player.Corpses).Append('|').Append(player.DeckCount).Append('|').Append(player.HandCount).Append('|')
                .Append(player.Hero?.Id).Append('|').Append(player.HeroPower?.Id).Append('|').Append(player.Weapon?.Id).Append('|');
            AppendCards(sb, player.Hand);
            AppendCards(sb, player.Board);
            AppendCards(sb, player.Secrets);
            foreach (int id in player.DeckIds)
            {
                sb.Append(id).Append(',');
            }
            sb.Append('|');
        }

        private static void AppendCards(StringBuilder sb, IEnumerable<CardInfo> cards)
        {
            foreach (var card in cards)
            {
                sb.Append(card.Id).Append(',');
            }
            sb.Append('|');
        }

        internal static void AppendText(StringBuilder sb, string value)
        {
            sb.Append(value?.Length ?? -1).Append(':').Append(value);
        }

        public CardInfo Get(int id) => ById.TryGetValue(id, out var c) ? c : null;
    }
}
