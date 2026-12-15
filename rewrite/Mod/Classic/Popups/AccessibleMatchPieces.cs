using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// Build 54's in-match additions not covered by the match port: StarshipHUDManager (launching a starship) and
// AssembleUIManager (assembling a card from halves), each moved into its own class beside the game object. The code is
// build 54's; the game's private members it used are read through the properties at the top. ClassicPopups.cs drives
// them (Joust reveals and the mulligan timer are spoken from there directly).
namespace Accessibility
{
    internal class AccessibleStarshipHUD : AccessibleUI
    {
        private static readonly AccessibleStarshipHUD s_instance = new AccessibleStarshipHUD();

        internal static AccessibleStarshipHUD For(StarshipHUDManager target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private StarshipHUDManager m_target;
        private List<Actor> m_starshipPiecesToShow => m_target.Field<List<Actor>>("m_starshipPiecesToShow");
        private Spell m_RevealCardsHUDSpell => m_target.Field<Spell>("m_RevealCardsHUDSpell");
        private int m_pageCurrentIndex => m_target.Field<int>("m_pageCurrentIndex");
        private GameObject m_launchButtonInactiveMesh => m_target.Field<GameObject>("m_launchButtonInactiveMesh");
        private PlayButton m_launchButton => m_target.Field<PlayButton>("m_launchButton");
        private PlayButton m_abortLaunchButton => m_target.Field<PlayButton>("m_abortLaunchButton");
        private void PageLeft(UIEvent e) => m_target.PageLeft(e);
        private void PageRight(UIEvent e) => m_target.PageRight(e);

        // Build 54's code from here

	private AccessibleListOfItems<AccessibleTraditionalCard> m_accessibleCards;

	internal bool m_accessibleInputEnabled;

	internal void SetupAndReadHUD()
	{
		var accessibleCards = m_starshipPiecesToShow.Select(piece => new AccessibleTraditionalCard(this, piece.GetCard())).ToList();
		m_accessibleCards = new AccessibleListOfItems<AccessibleTraditionalCard>(this, accessibleCards);
		AccessibilityMgr.ShowUI(this);
		AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_STARSHIP_HUD_INTRO));
		m_accessibleCards.StartReading();
		m_accessibleInputEnabled = true;
	}

	private bool isAnimatingCards()
	{
		return m_RevealCardsHUDSpell != null && m_RevealCardsHUDSpell.GetActiveState() == SpellStateType.ACTION;
	}

	private void UpdatePaging()
	{
		if (isAnimatingCards())
		{
			return;
		}
		var idx = m_accessibleCards.GetItemBeingReadIndex();
		if (idx < m_pageCurrentIndex)
		{
			PageLeft(null);
		}
		else if (idx >= m_pageCurrentIndex + 3)
		{
			PageRight(null);
		}
	}

	private void UpdateMouse()
	{
		if (isAnimatingCards())
		{
			return;
		}
		AccessibleInputMgr.MoveMouseTo(m_accessibleCards.GetItemBeingRead().GetCard());
	}

	public void HandleAccessibleInput()
	{
		if (!m_accessibleInputEnabled)
		{
			return;
		}
		UpdatePaging();
		UpdateMouse();

		AccessibleGameplay.Get().HandleCheckStatusKeys();

		if (AccessibleKey.CONFIRM.IsPressed())
		{
			if (m_launchButtonInactiveMesh.activeSelf)
			{
				AccessibilityMgr.Output(this, m_launchButton.m_newPlayButtonText.Text);
				return;
			}
			m_launchButton.TriggerRelease();
		}
		else if (AccessibleKey.BACK.IsPressed())
		{
			m_abortLaunchButton.TriggerRelease();
		}
		else
		{
			m_accessibleCards?.HandleAccessibleInput();
		}
	}

	public string GetAccessibleHelp()
	{
		return LocalizationUtils.Format(LocalizationKey.GAMEPLAY_STARSHIP_HUD_HELP, AccessibleKey.CONFIRM, AccessibleKey.BACK);
	}
    }

    internal class AccessibleAssembleUI : AccessibleUI
    {
        private static readonly AccessibleAssembleUI s_instance = new AccessibleAssembleUI();

        internal static AccessibleAssembleUI For(AssembleUIManager target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private AssembleUIManager m_target;
        private Entity m_assembleTarget => m_target.Field<Entity>("m_assembleTarget");
        private UberText m_assembleTargetTopHalfText => m_target.Field<UberText>("m_assembleTargetTopHalfText");
        private UberText m_assembleTargetBottomHalfText => m_target.Field<UberText>("m_assembleTargetBottomHalfText");
        private UIBButton m_confirmAssembleChoiceButton => m_target.Field<UIBButton>("m_confirmAssembleChoiceButton");
        private Entity m_currentAssembleChoice => m_target.Field<Entity>("m_currentAssembleChoice");
        private bool m_isPerformingOutroSequence => m_target.Field<bool>("m_isPerformingOutroSequence");

        // AssembleUIManager.OnShowChoices: build 54 built the choices (and listened to each half's button) while the
        // game set them up; the same is done here once it has, from the same fields
        internal bool OnChoicesShown()
        {
            var state = m_target.Field<ChoiceCardMgr.ChoiceState>("m_cachedChoiceState");
            var props = m_target.Field<AssembleChoiceParams[]>("m_assembleCardProperties");
            if (state == null || state.m_cards.Count != 4 || props == null || props.Length != 2 || m_target.Field<bool>("m_choicesConcealed"))
            {
                return false;
            }
            bool spectating = SpectatorManager.Get() != null && SpectatorManager.Get().IsSpectatingOrWatching;
            if (!spectating && m_confirmAssembleChoiceButton == null)
            {
                return false;
            }
            var accessibleChoices = new List<AccessibleAssembleChoiceCard>();
            int num = 0;
            for (int i = 0; i < props.Length; i++)
            {
                var assembleChoice = props[i];
                if (assembleChoice == null)
                {
                    continue;
                }
                Entity entityTopHalf = state.m_cards[num].GetEntity();
                assembleChoice.m_choiceFirstHalfButton.AddEventListener(UIEventType.RELEASE, delegate
                {
                    UpdateAccessibleTarget(assembleChoice.m_choiceFirstHalfText.Text, AssembledPart.TOP);
                });
                assembleChoice.m_choiceSecondHalfButton.AddEventListener(UIEventType.RELEASE, delegate
                {
                    UpdateAccessibleTarget(assembleChoice.m_choiceSecondHalfText.Text, AssembledPart.BOTTOM);
                });
                num += 2;
                accessibleChoices.Add(new AccessibleAssembleChoiceCard(this,
                    name: entityTopHalf.GetName(),
                    topText: assembleChoice.m_choiceFirstHalfText.Text,
                    topButton: assembleChoice.m_choiceFirstHalfButton,
                    bottomText: assembleChoice.m_choiceSecondHalfText.Text,
                    bottomButton: assembleChoice.m_choiceSecondHalfButton
                ));
            }
            ReadScreen(accessibleChoices);
            return true;
        }

        // Build 54's code from here

	private enum State
	{
		VIEWING_PARTS,
		VIEWING_TARGET
	}

	private State m_curState;

	private AccessibleListOfItems<AccessibleAssembleChoiceCard> m_accessibleChoices;

	private AccessibleAssembleTargetCard m_accessibleAssembleTarget;

	private void ReadScreen(List<AccessibleAssembleChoiceCard> accessibleChoices)
	{
		AccessibilityMgr.ShowUI(this);

		SetupAccessibleAssembleTarget();
		m_accessibleChoices = new AccessibleListOfItems<AccessibleAssembleChoiceCard>(this, accessibleChoices);

		m_curState = State.VIEWING_PARTS;

		AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_QUERY_ASSEMBLE, m_accessibleAssembleTarget.GetLine(0)));
		m_accessibleChoices.StartReading();
	}

	private void SetupAccessibleAssembleTarget()
	{
		m_accessibleAssembleTarget = new AccessibleAssembleTargetCard(this, m_assembleTarget.GetCard(), m_assembleTargetTopHalfText.Text, m_assembleTargetBottomHalfText.Text);
	}

	private void UpdateAccessibleTarget(string replacementText, AssembledPart replacementPart)
	{
		if (m_accessibleAssembleTarget == null)
		{
			return;
		}

		m_accessibleAssembleTarget.ApplyPart(replacementText, replacementPart);
		AccessibilityMgr.Output(this, m_accessibleAssembleTarget.GetText());
	}

	private void AccessibleConfirmChoice()
	{
		if (m_currentAssembleChoice == null)
		{
			AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ASSEMBLE_NO_SELECTION));
			return;
		}

		if (m_confirmAssembleChoiceButton?.isActiveAndEnabled != true) // E.G. when spectating.
		{
			return;
		}

		m_confirmAssembleChoiceButton.TriggerRelease();
	}

	public void HandleAccessibleInput()
	{
		if (m_target == null || m_confirmAssembleChoiceButton == null || m_isPerformingOutroSequence)
		{
			// The screen is closing or gone: give the keys back to the game
			AccessibilityMgr.HideUI(this);
			return;
		}

		if (AccessibleKey.CONFIRM.IsPressed())
		{
			AccessibleConfirmChoice();
			return;
		}

		switch (m_curState)
		{
			case State.VIEWING_PARTS:
			if (AccessibleKey.ASSEMBLE_VIEW_TARGET.IsPressed())
			{
				m_curState = State.VIEWING_TARGET;
				m_accessibleAssembleTarget.Reset();
				m_accessibleAssembleTarget.ReadLine();
			}
			else if (AccessibleKey.ASSEMBLE_SELECT_TOP.IsPressed())
			{
				m_accessibleChoices.GetItemBeingRead().SelectTop();
			}
			else if (AccessibleKey.ASSEMBLE_SELECT_BOTTOM.IsPressed())
			{
				m_accessibleChoices.GetItemBeingRead().SelectBottom();
			}
			else
			{
				m_accessibleChoices.HandleAccessibleInput();
			}
			break;
			case State.VIEWING_TARGET:
			if (AccessibleKey.BACK.IsPressed())
			{
				m_curState = State.VIEWING_PARTS;
				m_accessibleChoices.StartReading();
			}
			else
			{
				m_accessibleAssembleTarget.HandleAccessibleInput();
			}
			break;
		}
	}

	public string GetAccessibleHelp()
	{
		var sb = new StringBuilder();
		switch (m_curState)
		{
			case State.VIEWING_PARTS:
			sb.AppendLine(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ASSEMBLE_PARTS_HELP));
			break;
			case State.VIEWING_TARGET:
			// Rewrite fix: these two said "{0}" instead of the key (build 54 too)
			sb.AppendLine(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_ASSEMBLE_TARGET_HELP, AccessibleKey.BACK));
			break;
		}
		sb.AppendLine(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_ASSEMBLE_CONFIRM_HELP, AccessibleKey.CONFIRM));
		return sb.ToString();
	}
    }
}
