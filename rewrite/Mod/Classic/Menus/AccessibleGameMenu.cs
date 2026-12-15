using System.Collections.Generic;
using Text = HearthstoneAccess.Core.Text;

// Build 54's accessibility block from GameMenu (Escape: concede, options, mod options, quit...), moved into its own
// popup beside the game object. Driven by the menu-game-menu-* hooks (ClassicMenus.cs).
namespace Accessibility
{
    internal class AccessibleGameMenu : AccessibleUI
    {
        private static readonly AccessibleGameMenu s_instance = new AccessibleGameMenu();

        internal static AccessibleGameMenu Get() => s_instance;

        private GameMenu m_gameMenu;

        private AccessibleMenu m_accessibleMenu;

        private List<UIBButton> m_allButtons => m_gameMenu.Field<List<UIBButton>>("m_allButtons");
        private UIBButton m_quitButton => m_gameMenu.Field<UIBButton>("m_quitButton");
        private UIBButton m_optionsButton => m_gameMenu.Field<UIBButton>("m_optionsButton");

        // GameMenu.Show's ReadMenu
        internal void OnShown(GameMenu gameMenu)
        {
            m_gameMenu = gameMenu;
            ReadMenu();
        }

        // GameMenu.Hide's HideUI. Build 54 kept the focus while switching to the options menu, whose own popup then
        // took it; the options menu isn't ported yet, so the focus is always given back here.
        internal void OnHidden()
        {
            AccessibilityMgr.HideUI(this);
        }

        private void ReadMenu()
        {
            m_accessibleMenu = new AccessibleMenu(this, LocalizedText.GAME_MENU_TITLE, CloseMainMenu, true);

            bool addedModOptions = false;
            // Build 54 created Quit last (after Options and the download manager), so it comes last here too
            var buttons = new List<UIBButton>(m_allButtons);
            if (m_quitButton != null && buttons.Remove(m_quitButton))
            {
                buttons.Add(m_quitButton);
            }
            foreach (var btn in buttons)
            {
                if (btn.gameObject.activeInHierarchy && btn.IsEnabled())
                {
                    if (!addedModOptions && btn == m_quitButton)
                    {
                        AddModOptions();
                        addedModOptions = true;
                    }
                    m_accessibleMenu.AddOption(btn.GetText(), () => btn.TriggerRelease());
                    if (!addedModOptions && btn == m_optionsButton)
                    {
                        AddModOptions();
                        addedModOptions = true;
                    }
                }
            }
            if (!addedModOptions)
            {
                AddModOptions();
            }

            AccessibilityMgr.ShowUI(this);
            m_accessibleMenu.StartReading();
        }

        // Mac: the mod's own options, after Options
        private void AddModOptions()
        {
            m_accessibleMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_MOD_OPTIONS", "Mod options"), () => AccessibleModOptions.Open(() =>
            {
                if (m_gameMenu != null && m_accessibleMenu != null)
                {
                    m_accessibleMenu.StartReading();
                }
            }));
        }

        public void HandleAccessibleInput()
        {
            m_accessibleMenu?.HandleAccessibleInput();
        }

        private void CloseMainMenu()
        {
            BnetBar.Get().HideGameMenu();
        }

        public string GetAccessibleHelp()
        {
            return m_accessibleMenu?.GetHelp();
        }
    }
}
