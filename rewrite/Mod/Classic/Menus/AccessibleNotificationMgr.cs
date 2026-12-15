using System;

namespace Accessibility
{
    static class AccessibleNotificationMgr
    {
        // Tip bubbles and quotes without a voice line (the mod options can skip them: "Tips and hints")
        public static void OnCreateNotificationWithoutSound(Notification notification)
        {
            // Tutorial games' popups are their instructions: read even with tips skipped
            if (AccessibleModOptions.SkipTips && !InTutorialGame)
            {
                return;
            }
            ReadNotification(notification);
        }

        public static void OnCreateNotificationWithSound(Notification notification)
        {
            if (!AccessibilityConfig.CAN_HEAR)
            {
                // Could look into doing something like this for deaf-blind support
                ReadNotification(notification);
            }
        }

        private static bool InTutorialGame
        {
            get
            {
                var entity = GameState.Get()?.GetGameEntity();
                return entity is Tutorial_MissionEntity || entity is TB_BaconShop_Tutorial;
            }
        }

        private static void ReadNotification(Notification notification)
        {
            AccessibilityMgr.OutputNotification(notification.speechUberText.Text);
        }
    }
}
