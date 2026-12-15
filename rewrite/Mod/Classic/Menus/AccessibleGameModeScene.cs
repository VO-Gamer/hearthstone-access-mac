using Hearthstone.DataModels;
using Hearthstone.UI;
using System;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    class AccessibleGameModeScene : AccessibleScreen
    {
        private enum State { LOADING, MAIN_MENU };

        private State m_curState = State.LOADING;

        private AccessibleMenu m_mainMenu;

        private GameModeSceneDataModel m_gameModeSceneDataModel;

        private static AccessibleGameModeScene s_instance = new AccessibleGameModeScene();

        internal static AccessibleGameModeScene Get()
        {
            return s_instance;
        }

        public void OnDisplayReady(GameModeSceneDataModel gameModeSceneDataModel)
        {
            try
            {
                m_gameModeSceneDataModel = gameModeSceneDataModel;

                SetupMainMenu();

                AccessibilityMgr.SetScreen(this);
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        private void SetupMainMenu()
        {
            m_mainMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.GLOBAL_CHOOSE_MODE), OnClickBackButton);
            m_mainMenu.AddOption(GameStrings.Get("GLUE_ADVENTURE"), OnClickSoloAdventures);
            m_mainMenu.AddOption(LocalizedText.HUB_TAVERN_BRAWL_OPTION, OnClickTavernBrawl);
            var mercenariesButton = MercenariesAccessibilityUtils.IsSupportEnabled() ? GetMercenariesButton() : null;
            if (mercenariesButton != null)
            {
                string name = string.IsNullOrEmpty(mercenariesButton.Name) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MODE_NAME", "Mercenaries") : mercenariesButton.Name;
                m_mainMenu.AddOption(name, OnClickMercenaries);
            }
            m_mainMenu.AddOption(LocalizedText.SCREEN_GO_BACK, OnClickBackButton);

            m_curState = State.MAIN_MENU;
        }

        private void OnClickBackButton()
        {
            GameModeDisplay.Get().Field<UIBButton>("m_backButton").TriggerRelease();
        }

        private void OnClickSoloAdventures()
        {
            var soloAdventuresButton = GetSoloAdventuresButton();

            if (soloAdventuresButton == null)
            {
                AccessibilityUtils.LogFatalError(new Exception("Could not find solo adventures button"));
            }

            GameModeDisplay.Get().SelectMode(soloAdventuresButton);
            if (!GameModeDisplay.Get().CanEnterMode(out var reason, out var unused))
            {
                AccessibilityMgr.Output(this, reason);
                return;
            }
            GameModeDisplay.Get().Field<PlayButton>("m_playButton").TriggerRelease();
        }

        private void OnClickTavernBrawl()
        {
            if (!AccessibilityUtils.CanPlayTavernBrawl())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.HUB_TAVERN_BRAWL_INACCESSIBLE));
                return;
            }
            var tavernBrawlButton = GetTavernBrawlButton();
            if (tavernBrawlButton == null)
            {
                AccessibilityUtils.LogFatalError(new Exception("Could not find tavern brawl button"));
            }

            GameModeDisplay.Get().SelectMode(tavernBrawlButton);
            if (!GameModeDisplay.Get().CanEnterMode(out var reason, out var unused))
            {
                AccessibilityMgr.Output(this, reason);
                return;
            }
            GameModeDisplay.Get().Field<PlayButton>("m_playButton").TriggerRelease();
        }

        // macOS port: Mercenaries
        private bool m_mercenariesDownloadOffered;

        private void OnClickMercenaries()
        {
            var button = GetMercenariesButton();
            if (button == null)
            {
                AccessibilityUtils.LogFatalError(new Exception("Could not find mercenaries button"));
                return;
            }

            var display = GameModeDisplay.Get();
            display.SelectMode(button);
            if (!display.CanEnterMode(out var reason, out var lockedStatus))
            {
                AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries locked: {lockedStatus} {reason}");
                if (lockedStatus == GameModeDisplay.ModeLockedStatus.DownloadRequired)
                {
                    if (!m_mercenariesDownloadOffered)
                    {
                        m_mercenariesDownloadOffered = true;
                        AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_DOWNLOAD_NEEDED", "Mercenaries needs extra game data to be downloaded first. Press Enter again to start the download."));
                        return;
                    }
                    if (display.AccessibleStartModuleDownload())
                    {
                        AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_DOWNLOAD_STARTED", "Download started. Come back to this menu in a few minutes and choose Mercenaries again."));
                    }
                    else
                    {
                        AccessibilityMgr.Output(this, reason);
                    }
                    return;
                }
                if (lockedStatus == GameModeDisplay.ModeLockedStatus.Downloading)
                {
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_STILL_DOWNLOADING", "Mercenaries is still downloading. Try again in a few minutes."));
                    return;
                }
                AccessibilityMgr.Output(this, reason);
                return;
            }
            AccessibilityUtils.LogDebug("[MacDiag] Entering Mercenaries");
            display.Field<PlayButton>("m_playButton").TriggerRelease();
        }

        private GameModeButtonDataModel GetMercenariesButton()
        {
            foreach (var button in m_gameModeSceneDataModel.GameModeButtons)
            {
                var record = GameDbf.GameMode.GetRecord(button.GameModeRecordId);
                if (record != null && record.LinkedScene == "LETTUCE_VILLAGE")
                {
                    return button;
                }
            }

            return null;
        }

        private GameModeButtonDataModel GetSoloAdventuresButton()
        {
            foreach (var button in m_gameModeSceneDataModel.GameModeButtons)
            {
                if (button.GameModeRecordId == 6)
                {
                    return button;
                }
            }

            return null;
        }

        private GameModeButtonDataModel GetTavernBrawlButton()
        {
            foreach (var button in m_gameModeSceneDataModel.GameModeButtons)
            {
                if (button.GameModeRecordId == 8)
                {
                    return button;
                }
            }

            return null;
        }

        public void HandleInput()
        {
            if (m_curState == State.MAIN_MENU)
            {
                m_mainMenu?.HandleAccessibleInput();
            }
        }

        public string GetHelp()
        {
            switch (m_curState)
            {
                case State.MAIN_MENU:
                    return m_mainMenu?.GetHelp();
                default:
                    break;
            }

            return "";
        }

        public void OnGainedFocus()
        {
            if (m_curState == State.MAIN_MENU)
            {
                m_mainMenu.StartReading();
            }
        }
    }
}
