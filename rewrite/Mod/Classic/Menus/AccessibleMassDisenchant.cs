using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;

// Build 54's accessibility block from MassDisenchant, moved into its own class beside the game object. The code is build 54's;
// the game's private members it used are read through the properties at the top.
namespace Accessibility
{
    internal class AccessibleMassDisenchant : AccessibleUI
    {
        private static readonly AccessibleMassDisenchant s_instance = new AccessibleMassDisenchant();

        internal static AccessibleMassDisenchant Get() => s_instance;

        private MassDisenchant m_target;

        internal AccessibleMassDisenchant Attach(MassDisenchant target)
        {
            if (target != null && target != m_target)
            {
                ClassicGame.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        private NormalButton m_disenchantButton => m_target.Field<NormalButton>("m_disenchantButton");
        private UberText m_headlineText => m_target.Field<UberText>("m_headlineText");
        private int m_totalAmount => m_target.Field<int>("m_totalAmount");
        private int m_totalCardsToDisenchant => m_target.Field<int>("m_totalCardsToDisenchant");


	private bool m_isPlayingAnim;

	private AccessibleMenu m_accessibleMenu;

	internal void ReadScreen()
	{
		if (AccessibilityMgr.IsCurrentlyFocused(this))
		{
			// Show triggers again after disenchanting for some reason
			return;
		}

		m_isPlayingAnim = false;

		AccessibilityMgr.ShowUI(this);

		m_accessibleMenu = new AccessibleMenu(this, m_headlineText.Text, CancelMassDisenchant);
		m_accessibleMenu.AddOption(LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_MASS_DISENCHANT_FOR_N_DUST, m_totalCardsToDisenchant, m_totalAmount), ConfirmMassDisenchant);
		m_accessibleMenu.AddOption(GameStrings.Get("GLOBAL_CANCEL"), CancelMassDisenchant);

		m_accessibleMenu.StartReading();
	}

	private void ConfirmMassDisenchant()
	{
		m_disenchantButton.TriggerRelease();
	}

	private void CancelMassDisenchant()
	{
		CraftingTray.Get().m_massDisenchantButton.TriggerRelease();
	}

	// Build 54 set this at the start of DoDisenchantAnims: the menu keys wait until the animation is over
	internal void OnAnimStarted()
	{
		m_isPlayingAnim = true;
	}

	internal void HideThis()
	{
		AccessibilityMgr.HideUI(this);
	}

	public void HandleAccessibleInput()
	{
		if (!m_isPlayingAnim)
		{
			m_accessibleMenu?.HandleAccessibleInput();
		}
	}

	public string GetAccessibleHelp()
	{
		if (m_isPlayingAnim)
		{
			return "";
		}

		return m_accessibleMenu?.GetHelp();
	}

	
    }
}
