using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;

// Build 54's accessibility block from StorePurchaseAuth, moved into its own class beside the game object. The code is build 54's;
// the game's private members it used are read through the properties at the top.
namespace Accessibility
{
    internal class AccessibleStorePurchaseAuth : AccessibleUI
    {
        private static readonly AccessibleStorePurchaseAuth s_instance = new AccessibleStorePurchaseAuth();

        internal static AccessibleStorePurchaseAuth Get() => s_instance;

        private StorePurchaseAuth m_target;

        internal AccessibleStorePurchaseAuth Attach(StorePurchaseAuth target)
        {
            if (target != null && target != m_target)
            {
                ClassicGame.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        private UberText m_failDetailsText => m_target.Field<UberText>("m_failDetailsText");
        private UberText m_failHeadlineText => m_target.Field<UberText>("m_failHeadlineText");
        private UIBButton m_okButton => m_target.Field<UIBButton>("m_okButton");
        private bool m_showingSuccess => m_target.Field<bool>("m_showingSuccess");
        private UberText m_successHeadlineText => m_target.Field<UberText>("m_successHeadlineText");
        private UberText m_waitingForAuthText => m_target.Field<UberText>("m_waitingForAuthText");


	private enum State
	{
		LOADING,
		TEXT_ONLY,
		TEXT_AND_OK_BUTTON
	};

	private State m_curState;

	private AccessibleMultilineText m_accessibleText;

	internal void ReadPopup()
	{
		if (!AccessibilityUtils.CanSeeShop())
		{
			return;
		}

		AccessibilityMgr.ShowUI(this);
		m_accessibleText = new AccessibleMultilineText(this, m_waitingForAuthText.Text);
		m_accessibleText.ReadAllLines();

		m_curState = State.TEXT_ONLY;
	}

	internal void ReadPurchaseSuccess()
	{
		m_accessibleText = new AccessibleMultilineText(this, m_successHeadlineText.Text, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
		m_accessibleText.ReadAllLines();

		m_curState = State.TEXT_AND_OK_BUTTON;
	}

	internal void ReadPurchaseFailure()
	{
		m_accessibleText = new AccessibleMultilineText(this, m_failHeadlineText.Text, m_failDetailsText.Text, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
		m_accessibleText.ReadAllLines();

		m_curState = State.TEXT_AND_OK_BUTTON;
	}

	internal void HideThis()
	{
		if (!AccessibilityUtils.CanSeeShop())
		{
			return;
		}

		AccessibilityMgr.HideUI(this);
		AccessibleProductPage.For(Shop.Get()?.ProductPageController?.CurrentProductPage)?.OnStorePurchaseAuthClosed(m_showingSuccess);

		// Unblock interface since we're shortcutting a lot of stuff
		StoreManager.Get()?.SetCanTapOutConfirmationUI(closeConfirmationUI: true);
		StoreManager.Get()?.UnblockStoreInterface();
	}

	public void HandleAccessibleInput()
	{

		if (m_curState == State.TEXT_ONLY || m_curState == State.TEXT_AND_OK_BUTTON)
		{
			m_accessibleText?.HandleAccessibleInput();
		}

		if (m_curState == State.TEXT_AND_OK_BUTTON)
		{
			if (AccessibleKey.CONFIRM.IsPressed())
			{
				m_okButton.TriggerRelease();
			}
		}
	}

	public string GetAccessibleHelp()
	{
		if (m_curState == State.TEXT_AND_OK_BUTTON)
		{
			return AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;
		}

		return "";
	}

	
    }
}
