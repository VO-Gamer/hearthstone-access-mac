namespace Accessibility
{
    // Tells whether a move the server refused came while the turn was still going, so the refusal isn't announced
    // as "your turn is over" when it isn't
    internal static class AccessibleRejectionNote
    {
        internal static bool TurnStillGoing()
        {
            try
            {
                var gameState = GameState.Get();
                if (gameState == null || !gameState.IsFriendlySidePlayerTurn())
                {
                    return false;
                }
                var timer = TurnTimer.Get();
                if (timer == null)
                {
                    return false;
                }
                return timer.ComputeCountdownRemainingSec() > 1f;
            }
            catch (System.Exception)
            {
                return false;
            }
        }
    }
}
