using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // Where the simulated mouse drops a minion or location "at the right" or "at the left" of the board (8 December 2026,
    // a tester couldn't play minions until they changed the screen resolution). The game takes a dropped card only when
    // the mouse is over the board's hitbox, and build 54 aimed at the very edge of the zone, where that test passes or
    // fails by rounding at the screen's resolution. Halfway between the outermost minion and the edge is inside the zone,
    // and still past that minion, so the game's own slot (InputManager.PlayZoneSlotMousedOver) is the same end.
    public static class DropAim
    {
        // The x to aim at: center and edge are the zone's middle and its right (or left) edge, cards the x of the cards
        // on the board (not the one being placed or moved). A card at or past the edge (still moving) doesn't count.
        public static float EndX(float center, float edge, IEnumerable<float> cards, bool right)
        {
            float outer = center;
            foreach (var x in cards)
            {
                if (right ? x > outer && x < edge : x < outer && x > edge)
                {
                    outer = x;
                }
            }
            return (outer + edge) / 2f;
        }
    }
}
