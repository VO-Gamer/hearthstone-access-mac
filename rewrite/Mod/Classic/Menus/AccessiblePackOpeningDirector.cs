using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;
using global::Game.PackOpening;

// Build 54's accessibility block from PackOpeningDirector, moved into its own class beside the game object. The code is build 54's;
// the game's private members it used are read through the properties at the top.
namespace Accessibility
{
    internal class AccessiblePackOpeningDirector : AccessibleUI
    {
        private static readonly AccessiblePackOpeningDirector s_instance = new AccessiblePackOpeningDirector();

        internal static AccessiblePackOpeningDirector Get() => s_instance;

        private PackOpeningDirector m_target;

        internal AccessiblePackOpeningDirector Attach(PackOpeningDirector target)
        {
            if (target != null && target != m_target)
            {
                ClassicGame.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        private CatchupPackPileWidget m_catchupPackPileWidgetComponent => m_target.Field<CatchupPackPileWidget>("m_catchupPackPileWidgetComponent");
        private NormalButton m_doneButton => m_target.Field<NormalButton>("m_doneButton");
        private bool m_doneButtonShown => m_target.Field<bool>("m_doneButtonShown");
        private Game.PackOpening.HiddenCards m_hiddenCards => m_target.Field<Game.PackOpening.HiddenCards>("m_hiddenCards");
        private Game.PackOpening.MassPackOpeningHiddenCards m_massPackOpeningHiddenCards => m_target.Field<Game.PackOpening.MassPackOpeningHiddenCards>("m_massPackOpeningHiddenCards");
        private MassPackOpeningHighlights m_massPackOpeningHighlights => m_target.Field<MassPackOpeningHighlights>("m_massPackOpeningHighlights");
        private int m_numPacksOpened => m_target.Field<int>("m_numPacksOpened");
        private bool m_useCatchupPackOpeningFlow => m_target.Field<bool>("m_useCatchupPackOpeningFlow");
        private bool m_useMassPackOpeningFlow => m_target.Field<bool>("m_useMassPackOpeningFlow");


	private AccessibleListOfItems<AccessiblePackOpeningCard> m_accessiblePackOpeningCards;

	private bool m_hasReadMassOpeningIntro = false;

	private List<NetCache.BoosterCard> m_sortedCatchupCards;

	internal void ReadCards()
    {
		AccessibilityMgr.ShowUI(this);

		var accessiblePackOpeningCards = new List<AccessiblePackOpeningCard>();

		if (m_useCatchupPackOpeningFlow)
		{
			foreach (var boosterCard in m_sortedCatchupCards)
			{
				accessiblePackOpeningCards.Add(new AccessiblePackOpeningCard(this, boosterCard));
			}
		}
		else
		{
			foreach(var card in DeterminAppropriateHiddenCards().Field<List<PackOpeningCard>>("m_cards"))
			{
				accessiblePackOpeningCards.Add(new AccessiblePackOpeningCard(this, card));
			}
		}

		m_accessiblePackOpeningCards = new AccessibleListOfItems<AccessiblePackOpeningCard>(this, accessiblePackOpeningCards);

		if (m_useMassPackOpeningFlow && !m_hasReadMassOpeningIntro)
		{
			var opened = m_massPackOpeningHighlights.Field<UberText>("m_numPacksOpened")?.Text;
			HearthstoneAccess.Beside.Value("pack opening", "packs opened", opened, HearthstoneAccess.MenuData.PacksOpened); // roadmap Phase 6, log only
			AccessibilityMgr.Output(this, opened);
			AccessibilityMgr.Output(this, GameStrings.Get("GLUE_MASS_PACK_OPEN_HIGHLIGHTS"));
			m_hasReadMassOpeningIntro = true;
		}

		m_accessiblePackOpeningCards.StartReading();
		AccessibleInputMgr.MoveMouseTo(m_accessiblePackOpeningCards.GetItemBeingRead().GetPackOpeningCard());
    }

	private HiddenCards DeterminAppropriateHiddenCards()
	{
		return m_useMassPackOpeningFlow ? m_massPackOpeningHiddenCards : m_hiddenCards;
	}

    public void HandleAccessibleInput()
    {
		if (AccessibleKey.CONFIRM.IsPressed())
        {
			if (m_useCatchupPackOpeningFlow)
			{
				m_catchupPackPileWidgetComponent.TriggerDoneButtonPressed();
			}
			else if (m_doneButtonShown)
            {
				m_doneButton.TriggerRelease();
            }
			else if (m_massPackOpeningHighlights.IsContinueButtonShowing())
			{
				MenuGameExtensions.Call(m_target, "MassPackOpeningContinuePressed");
			}
			else
            {
                TryRevealCard();
            }
        }
		else if (AccessibleKey.SPACE.IsPressed())
		{
			if (m_useMassPackOpeningFlow)
			{
				MenuGameExtensions.Call(m_target, "MassPackOpeningRevealAllPressed");
			}
			else
			{
				MenuGameExtensions.Call(m_target, "ForceRevealRandomCard");
			}
		}
		else if (AccessibleKey.READ_TOOLTIP.IsPressed())
        {
            AccessibilityUtils.ReadTooltip(this);
        }
		else
        {
			if (m_accessiblePackOpeningCards?.HandleAccessibleInput() ?? false)
            {
				AccessibleInputMgr.MoveMouseTo(m_accessiblePackOpeningCards.GetItemBeingRead().GetPackOpeningCard());
            }
        }
    }

    private void TryRevealCard()
    {
		var curCard = m_accessiblePackOpeningCards?.GetItemBeingRead()?.GetPackOpeningCard();

		if (curCard != null && !curCard.IsRevealed())
		{
			curCard.ForceReveal();
		}
    }

    public string GetAccessibleHelp()
    {
		if (m_useCatchupPackOpeningFlow)
		{
			return LocalizationUtils.Format(LocalizationKey.SCREEN_PACK_OPENING_CATCHUP_PACK_OPENING_HELP, AccessibleKey.CONFIRM);
		}
		else if (m_doneButtonShown || (bool)(MenuGameExtensions.Call(m_target, "IsMassPackOpeningHighlightsContinueButtonShowing") ?? false))
        {
			return AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;
        }
		else if (m_useMassPackOpeningFlow)
		{
			return LocalizationUtils.Format(LocalizationKey.SCREEN_PACK_OPENING_MASS_PACK_OPENING_HELP, AccessibleKey.CONFIRM, AccessibleKey.SPACE);
		}
		else
        {
			return LocalizationUtils.Format(LocalizationKey.SCREEN_PACK_OPENING_OPEN_CARDS_HELP, AccessibleKey.CONFIRM);
        }
    }

	public List<PackOpeningCard> GetRevealedCards()
    {
		return m_hiddenCards.Field<List<PackOpeningCard>>("m_cards");
    }

    internal void AccessibilityOnRevealedCard(PackOpeningCard revealedCard)
    {
		if (m_accessiblePackOpeningCards == null)
		{
			return;
		}
		foreach (var card in m_accessiblePackOpeningCards.Items)
        {
			if (card.GetPackOpeningCard() == revealedCard)
            {
				card.ReadLine();
            }
        }
    }

	
    }
}
