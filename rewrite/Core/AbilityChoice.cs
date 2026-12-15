using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // Mercenaries battles: a mercenary's open abilities as a choice, the way a Discover's cards are (9 December 2026,
    // the player: "Would this screen be better suited as a discovery screen"). Which ability the choice puts you on,
    // and the ready ability Shift+Tab goes back to. No game here, so the tests check it
    // (AccessibleGameplayMercenaries uses it).
    public static class AbilityChoice
    {
        // abilities: the abilities' entity ids in the tray's order (0: nothing there); ready: whether each can be chosen
        // now. The first of preferred, then second, that's in the tray (0: none); otherwise the first ready ability, then
        // the first ability. -1 when the tray is empty.
        public static int OpenAt(IList<int> abilities, IList<bool> ready, int preferred, int second)
        {
            int at = preferred != 0 ? abilities.IndexOf(preferred) : -1;
            if (at < 0 && second != 0)
            {
                at = abilities.IndexOf(second);
            }
            if (at >= 0)
            {
                return at;
            }
            for (int i = 0; i < abilities.Count && i < ready.Count; i++)
            {
                if (ready[i])
                {
                    return i;
                }
            }
            return abilities.Count > 0 ? 0 : -1;
        }

        // Shift+Tab inside the choice, as in a Discover's list: the ready ability before current, going round from the
        // first to the last. When none is ready (its ability is chosen), current again (the first when current isn't in
        // the tray). -1 when the tray is empty.
        public static int PreviousReady(IList<bool> ready, int current)
        {
            int count = ready.Count;
            if (count == 0)
            {
                return -1;
            }
            if (current < 0 || current >= count)
            {
                current = 0;
            }
            for (int step = 1; step <= count; step++)
            {
                int i = ((current - step) % count + count) % count;
                if (ready[i])
                {
                    return i;
                }
            }
            return current;
        }
    }
}
