using Hearthstone.UI;
using Text = HearthstoneAccess.Core.Text;

// Build 54's accessibility block from PackageCardsPopup (the Arena's legendary package confirmation), moved into
// its own class beside the game object. The code is build 54's.
namespace Accessibility
{
    internal class AccessiblePackageCardsPopup : AccessibleUI
    {
        private static readonly AccessiblePackageCardsPopup s_instance = new AccessiblePackageCardsPopup();

        internal static AccessiblePackageCardsPopup Get() => s_instance;

        private PackageCardsPopup m_target;

        internal AccessiblePackageCardsPopup Attach(PackageCardsPopup target)
        {
            if (target != m_target)
            {
                ClassicGame.StartFresh(this);
                m_target = target;
                m_accessiblePackageItems = null;
                m_waitForCardsBeforeReading = 0;
            }
            return this;
        }

        private bool HasRelatedCardsTray => m_target.Field<RelatedCardsTray>("m_relatedCardsTray") != null;
        private VisualController m_chooseButtonVisualController => m_target.Field<VisualController>("m_chooseButtonVisualController");

        // PackageCardsPopup.ShowTray
        internal void OnShowTray()
        {
            if (HasRelatedCardsTray)
            {
                AccessibilityMgr.ShowUI(this);
                AccessibilityCheckReading();
            }
        }

        // PackageCardsPopup.HideTray
        internal void OnHideTray()
        {
            if (HasRelatedCardsTray)
            {
                m_accessiblePackageItems = null;
                AccessibilityMgr.HideUI(this);
            }
        }

        // PackageCardsPopup.AddCard
        internal void OnAddCard(string cardID)
        {
            if (HasRelatedCardsTray)
            {
                AddAccessibleCard(cardID);
            }
        }

        // Build 54's code from here

	private AccessibleHorizontalMenu<AccessibleArenaDraftCard> m_accessiblePackageItems = null;
	private int m_waitForCardsBeforeReading = 0;

	public void SetExpectedPackageSize(int numCards)
	{
		m_waitForCardsBeforeReading = numCards;
	}

	private void AccessibilityCheckReading()
	{
		if (m_accessiblePackageItems == null || m_accessiblePackageItems.GetNumItems() < m_waitForCardsBeforeReading)
		{
			return;
		}
		m_accessiblePackageItems.StartReading();
	}

	private void AddAccessibleCard(string cardId)
	{
		if (m_accessiblePackageItems == null)
		{
			m_accessiblePackageItems = new AccessibleHorizontalMenu<AccessibleArenaDraftCard>(this, Text.Get("ACCESSIBILITY_REWRITE_ARENA_LEGENDARY_PACKAGE", "Arena legendary package"), OnCancel);
		}
		using (DefLoader.DisposableFullDef disposableFullDef = DefLoader.Get().GetFullDef(cardId))
		{
			m_accessiblePackageItems.AddOption(new AccessibleArenaDraftCard(this, disposableFullDef.EntityDef), null);
			AccessibilityCheckReading();
		}
	}

	private void OnCancel()
	{
		AccessibilityUtils.LogDebug("Attempting to dismiss the arena package popup.");
		try
		{
			AccessibleDraftDisplay.Get().Attach(DraftDisplay.Get()).AccessiblyClosePackagePopup();
			m_target.HideTray();
		}
		catch (System.Exception e)
		{
			AccessibilityUtils.LogDebug(e.ToString());
		}
	}

	public void HandleAccessibleInput()
	{
		if (AccessibleKey.CONFIRM.IsPressed())
		{
			var clickable = m_chooseButtonVisualController.GetComponentInChildren<Clickable>();
			if (clickable != null)
			{
				AccessibleInputMgr.Click(clickable);
			}
		}
		else
		{
			m_accessiblePackageItems?.HandleAccessibleInput();
		}
	}

    public string GetAccessibleHelp()
	{
		// we don't use the menu default help here because its really important they don't hit confirm not fully understanding what is going on
		return LocalizationUtils.Format(LocalizationKey.ARENA_DRAFT_PACKAGE_HELP, AccessibleKey.CONFIRM, AccessibleKey.BACK);
	}
    }
}
