using Hearthstone.DataModels;

// Build 54's accessibility block from BaconFinisherCollectionDetails (a Battlegrounds finisher's details in the
// collection), moved into its own class beside the game object. ClassicGaps.cs drives it.
namespace Accessibility
{
    internal class AccessibleBaconFinisherDetails : AccessibleUI
    {
        private static readonly AccessibleBaconFinisherDetails s_instance = new AccessibleBaconFinisherDetails();

        internal static AccessibleBaconFinisherDetails Get() => s_instance;

        private BaconFinisherCollectionDetails m_target;

        internal AccessibleBaconFinisherDetails Attach(BaconFinisherCollectionDetails target)
        {
            if (target != null && target != m_target)
            {
                ClassicGame.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        private BattlegroundsFinisherDataModel m_dataModel => m_target.Field<BattlegroundsFinisherDataModel>("m_dataModel");
        private void Hide() => m_target.Hide();
        private void ToggleFavorite() => MenuGameExtensions.Call(m_target, "ToggleFavorite");
        private bool CanToggleFavoriteBattlegroundsStrike(BattlegroundsFinisherDataModel model) =>
            (bool)(MenuGameExtensions.Call(m_target, "CanToggleFavoriteBattlegroundsStrike", model) ?? false);

        // Build 54's code from here

	private AccessibleMenu m_accessibleMenu;

	internal void ReadMenu()
	{
		m_accessibleMenu = new AccessibleMenu(this, m_dataModel.DetailsDisplayName, Hide);
		m_accessibleMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_FLAVOR), () => AccessibilityMgr.Output(this, m_dataModel.Description));
		if (CanToggleFavoriteBattlegroundsStrike(m_dataModel))
		{
			m_accessibleMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_MANAGER_FAVORITE_BUTTON_MULTIPLE"), ToggleFavorite);
		}

		AccessibilityMgr.ShowUI(this);
		m_accessibleMenu.StartReading();
	}

	public void HandleAccessibleInput()
	{
		m_accessibleMenu?.HandleAccessibleInput();
	}

	public string GetAccessibleHelp()
	{
		return m_accessibleMenu?.GetHelp();
	}
    }
}
