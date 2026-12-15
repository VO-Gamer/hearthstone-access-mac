// Build 54's reward-track testing helpers mocked a track for its developer tests; the rewrite never mocks one
namespace Accessibility
{
    internal static class AccessibleRewardsTrackTestingUtils
    {
        internal static bool IsMockingRewardsTrack() => false;

        internal static int GetCurrentTrackLevel() => 0;

        internal static int GetCurrentTrackId() => 0;
    }
}
