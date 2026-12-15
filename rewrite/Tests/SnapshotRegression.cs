using System;
using HearthstoneAccess.Game;

namespace HearthstoneAccess.Tests
{
    internal static class SnapshotRegression
    {
        internal static void Verify()
        {
            var match = new MatchSnapshot { Mode = Mode.Choice, ChoiceMin = 1, ChoiceMax = 2 };
            var first = new CardInfo { Id = 10, Name = "A", IsChoice = true };
            var second = new CardInfo { Id = 11, Name = "B", IsChoice = true };
            match.ById.Add(first.Id, first);
            match.ById.Add(second.Id, second);
            match.Choices.Add(first);
            match.Choices.Add(second);

            var unchanged = match.CalculateSignature();
            match.Time = 1f;
            if (unchanged != match.CalculateSignature())
            {
                throw new InvalidOperationException("Capture time alone should not rebuild the screen.");
            }

            Changed(match, () => match.FriendlyGoesFirst = false, "first player");
            Changed(match, () => match.ChoiceSourceId = 12, "choice source");
            Changed(match, () => match.ChoiceMin = 2, "choice minimum");
            Changed(match, () => match.ChoiceMax = 3, "choice maximum");
            Changed(match, () => match.Choices.Reverse(), "choice order");
            Changed(match, () => match.MulliganWaitingForInput = true, "mulligan readiness");
            Changed(match, () => first.Revealed = true, "card visibility");
            Changed(match, () => first.Lifesteal = true, "spoken card keyword");
            Changed(match, () => match.Me.Overloaded = 1, "locked mana");
            Changed(match, () => match.Them.DeckIds.Add(13), "deck membership");
            Changed(match, () => match.Result = "won", "match result");
        }

        private static void Changed(MatchSnapshot match, Action change, string field)
        {
            var before = match.CalculateSignature();
            change();
            if (before == match.CalculateSignature())
            {
                throw new InvalidOperationException($"Change to {field} left the screen snapshot current.");
            }
        }
    }
}
