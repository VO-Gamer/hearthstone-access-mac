using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Hearthstone.DataModels;
using PegasusShared;
using Assets;
using HearthstoneAccess;

// Build 54's accessibility block from DraftDisplay (the Arena draft: heroes, hero powers, card picks, the deck view
// and redrafting), moved into its own class beside the game object. The code is build 54's; the game's private
// members it used are read through the properties and methods at the top. ClassicArena.cs drives it from the hooks.
namespace Accessibility
{
    internal class AccessibleDraftDisplay : AccessibleUI
    {
        private static readonly AccessibleDraftDisplay s_instance = new AccessibleDraftDisplay();

        internal static AccessibleDraftDisplay Get() => s_instance;

        private DraftDisplay m_target;

        internal DraftDisplay Target => m_target;

        internal AccessibleDraftDisplay Attach(DraftDisplay target)
        {
            if (target != m_target)
            {
                ClassicGame.StartFresh(this);
                m_target = target;
                m_accessibleDraftingState = AccessibleDraftingState.DRAFTING;
                m_accessibleRedraftingState = AccessibleRedraftingState.UNFINALISED_DECK;
                m_accessibleDragState = AccessibleRedraftingDragState.NO_DRAG;
                m_accessiblyExitingRedraft = false;
                m_accessibleDraftCards = null;
                m_accessibleRedraftCards = null;
                m_accessibleRedraftSlots = null;
            }
            return this;
        }

        // The game's private members build 54 used
        private DraftManager m_draftManager => m_target.Field<DraftManager>("m_draftManager");
        private int m_deckCount => m_target.Field<int>("m_deckCount");
        private string m_draggingCardId => m_target.Field<string>("m_draggingCardId");
        private TAG_PREMIUM m_draggingCardPremium => m_target.Field<TAG_PREMIUM>("m_draggingCardPremium");
        private RedraftCardSlot m_draggingOriginCardSlot => m_target.Field<RedraftCardSlot>("m_draggingOriginCardSlot");
        private List<RedraftCardSlot> m_redraftCardSlots => m_target.Field<List<RedraftCardSlot>>("m_redraftCardSlots");
        private List<DraftPhoneDeckTray> m_draftDeckTrays => m_target.m_draftDeckTrays;
        private int m_zoomedHeroIndex => m_target.Field<int>("m_zoomedHeroIndex");
        private Actor[] m_subclassHeroPowerActors => m_target.Field<Actor[]>("m_subclassHeroPowerActors");
        private UIBButton m_doneButton => m_target.Field<UIBButton>("m_doneButton");
        private PlayButton m_playButton => m_target.Field<PlayButton>("m_playButton");

        // m_choices is a list of the game's private DraftChoice class: its actors, in order
        private List<Actor> ChoiceActors
        {
            get
            {
                var actors = new List<Actor>();
                if (m_target.Field<object>("m_choices") is IList choices)
                {
                    foreach (var choice in choices)
                    {
                        actors.Add(choice?.Field<Actor>("m_actor"));
                    }
                }
                return actors;
            }
        }

        private void OnEditDeckButtonReleased() => MenuGameExtensions.Call(m_target, "OnEditDeckButtonReleased");
        private void ResetDragState() => MenuGameExtensions.Call(m_target, "ResetDragState");
        private void StartDragState(string cardId, TAG_PREMIUM premium, bool isFromCollection, RedraftCardSlot redraftSlot) => MenuGameExtensions.Call(m_target, "StartDragState", cardId, premium, isFromCollection, redraftSlot);
        private bool SwapCardFromDraftAndCollection(string cardIdDeck, TAG_PREMIUM premiumDeck, string cardIdCollection, TAG_PREMIUM premiumCollection, RedraftCardSlot slot) => (bool)(MenuGameExtensions.Call(m_target, "SwapCardFromDraftAndCollection", cardIdDeck, premiumDeck, cardIdCollection, premiumCollection, slot) ?? false);
        private bool AddCardtoArenaDeck(string cardId, TAG_PREMIUM premium, int slotIndex) => (bool)(MenuGameExtensions.Call(m_target, "AddCardtoArenaDeck", cardId, premium, slotIndex) ?? false);
        private bool SlotIndexValid(int slotIndex) => (bool)(MenuGameExtensions.Call(m_target, "SlotIndexValid", slotIndex) ?? false);
        private void OnCardTileRelease(DeckTrayDeckTileVisual cardTile) => MenuGameExtensions.Call(m_target, "OnCardTileRelease", cardTile);
        private DraftDisplay.DraftMode GetDraftMode() => m_target.GetDraftMode();
        private bool IsInHeroSelectMode() => m_target.IsInHeroSelectMode();
        private void DoHeroCancelAnimation() => m_target.DoHeroCancelAnimation();
        private void ClickConfirmButton() => m_target.ClickConfirmButton();

        // Build 54's code from here

	private enum AccessibleDraftingState
	{
		DECK,
		DRAFTING,
		MANA_CURVE
	}

	private enum AccessibleRedraftingState
	{
		UNFINALISED_DECK,
		COLLECTION
	}

	private enum AccessibleRedraftingDragState
	{
		NO_DRAG,
		DRAG_DECK_TO_SLOT,
		DRAG_SLOT_TO_DECK
	}

	private AccessibleDraftingState m_accessibleDraftingState = AccessibleDraftingState.DRAFTING;
	private AccessibleRedraftingState m_accessibleRedraftingState = AccessibleRedraftingState.UNFINALISED_DECK;
	private AccessibleRedraftingDragState m_accessibleDragState = AccessibleRedraftingDragState.NO_DRAG;
	private bool m_accessiblyExitingRedraft = false;
	private AccessibleListOfItems<AccessibleArenaDraftCard> m_accessibleDraftCards;
	private AccessibleListOfItems<AccessibleEditingDeckCard> m_accessibleRedraftCards;
	private AccessibleListOfItems<AccessibleRedraftSlot> m_accessibleRedraftSlots;

	internal PlayButton GetPlayButton()
	{
		return m_playButton;
	}

	// DraftDisplay.OnHeroClicked (build 54 spoke these inside it)
	internal void OnHeroClicked(int heroChoice)
	{
		var slotType = m_draftManager.GetSlotType();
		if (slotType == DraftSlotType.DRAFT_SLOT_HERO)
		{
			if (heroChoice > 0 && heroChoice <= ChoiceActors.Count)
			{
				AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.ARENA_DRAFT_HERO_CONFIRM_PROMPT, AccessibleKey.CONFIRM.ToString(), AccessibleKey.BACK.ToString()));
			}
		}
		else if (slotType == DraftSlotType.DRAFT_SLOT_HERO_POWER)
		{
			AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.ARENA_DRAFT_HERO_POWER_CONFIRM_PROMPT, AccessibleKey.CONFIRM.ToString(), AccessibleKey.BACK.ToString()));
		}
	}

	// DraftDisplay.SetupEditDeckTray's end
	internal void OnEditDeckTraySetUp()
	{
		AccessibilityUtils.LogDebug("In setup edit deck trey.");
		AccessibilityMgr.ShowUI(this);
		PopulateAccessibleRedraftSlots();
	}

	// DraftDisplay.ResetDragState's end
	internal void OnDragStateReset()
	{
		m_accessibleDragState = AccessibleRedraftingDragState.NO_DRAG;
	}

	// DraftDisplay.RemoveCardFromArenaDeck returned true (build 54: OnCardTileRelease used its result)
	internal void OnCardRemovedFromDeck()
	{
		if (m_accessibleRedraftCards != null)
		{
			UpdateAccessibleRedraftDeckListing();
		}
	}

	internal void SetupAccessibleChoices()
	{
		var cards = ChoiceActors.Where(actor => actor != null).Select(actor => new AccessibleArenaDraftCard(this, actor.GetEntityDef())).ToList();
		m_accessibleDraftCards = new AccessibleListOfItems<AccessibleArenaDraftCard>(this, cards);
        AccessibilityMgr.ShowUI(this);
        AccessibilityUtils.LogDebug("Dispatch choices to ui.");
		if (m_accessibleDraftingState == AccessibleDraftingState.DRAFTING && m_accessibleDraftCards?.Count> 0) // we need this because hearthstone swaps to drafting mode and this loads before populating with choices, so we get an empty list read double up if we don't
		{
			m_accessibleDraftCards?.StartReading();
		}
    }

	private void PopulateAccessibleRedraftSlots()
	{
		var cards = GetAccessibleRedraftDeckCards();
		m_accessibleRedraftCards = new AccessibleListOfItems<AccessibleEditingDeckCard>(this, cards);
		if (m_accessibleRedraftCards.Count > 0)
		{
			m_accessibleRedraftCards.StartReading();
		}
	}

	private List<AccessibleEditingDeckCard> GetAccessibleRedraftDeckCards()
	{
		var cards = new List<AccessibleEditingDeckCard>();
		for (int i = 0; i < m_draftDeckTrays.Count(); i++)
        {
            var tray = m_draftDeckTrays[i];
            if (tray == null)
			{
				continue;
			}
            var content = tray.GetCardsContent();
            if (content == null)
            {
                continue;
            }
			var tiles = content.GetCardTiles();
            if (tiles == null)
            {
                continue;
            }
            if (tiles.Count > 0)
            {
                cards = tiles.Where(tile => tile.IsInUse()).Select(tile => new AccessibleEditingDeckCard(this, tile)).ToList();
            }
        }
		return cards;
    }

    public void HandleAccessibleInput()
	{
		if (GetDraftMode() == DraftDisplay.DraftMode.ACTIVE_DRAFT_DECK)
		{
			HandleAccessibleRedraftingInput();
		}
		else if (m_accessibleDraftingState == AccessibleDraftingState.MANA_CURVE)
		{
			HandleAccessibleInputForManaCurve();
		}
		else if (m_accessibleDraftingState == AccessibleDraftingState.DECK)
		{
			HandleAccessibleInputForDeckView();
		}
		else
		{
			HandleAccessibleInputForDrafting();
		}
	}

	private void HandleAccessibleRedraftingInput()
	{
		if (m_accessibleRedraftCards == null)
		{
			return;
		}
		if (AccessiblyHandleExitRedrafting())
		{
			return;
		}
		else if (m_accessibleDragState != AccessibleRedraftingDragState.NO_DRAG && AccessibleKey.BACK.IsPressed())
		{
			CancelAccessibleDrag();
		}
		else if (AccessibleKey.ARENA_REDRAFT_DECK_COUNT.IsPressed())
		{
			AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.ARENA_REDRAFT_DECK_COUNT, m_deckCount));
		}
		else if (m_accessibleRedraftingState == AccessibleRedraftingState.UNFINALISED_DECK)
		{
			HandleAccessibleEditDeckInput();
		}
		else if (m_accessibleRedraftingState == AccessibleRedraftingState.COLLECTION)
		{
			HandleAccessibleDraftingSlotsInput();
		}
		else
		{
			m_accessibleRedraftingState = AccessibleRedraftingState.UNFINALISED_DECK;
		}
	}

	private void HandleAccessibleEditDeckInput()
	{
		if (AccessibleKey.CONFIRM.IsPressed())
		{
			AccessiblyClickDeckTile();
		}
		else if (AccessibleKey.SPACE.IsPressed())
		{
			BeginAccessibleDragFromDeck();
		}
		else if (AccessibleKey.ARENA_REDRAFTING_VIEW_SLOTS.IsPressed())
		{
			SwapToAccessibleDraftingSlotsView();
		}
		else
		{
			m_accessibleRedraftCards.HandleAccessibleInput();
		}
	}

	private bool AccessiblyHandleExitRedrafting()
	{
		if (m_accessiblyExitingRedraft)
		{
			if (AccessibleKey.CONFIRM.IsPressed() || AccessibleKey.ARENA_EXIT_REDRAFT.IsPressed())
			{
				OnEditDeckButtonReleased();
				return true;
			}
		}
		else if (AccessibleKey.ARENA_EXIT_REDRAFT.IsPressed())
		{
			m_accessiblyExitingRedraft = true;
			AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.ARENA_EXIT_REDRAFT_CONFIRM, AccessibleKey.CONFIRM.ToString(), AccessibleKey.ARENA_EXIT_REDRAFT.ToString()));
			return true;
		}
		if (Input.anyKeyDown)
		{
			m_accessiblyExitingRedraft = false;
		}
		return false;
	}

	private void CancelAccessibleDrag()
	{
		ResetDragState();
		AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.ARENA_REDRAFT_DRAG_CANCELLED));
	}

	private void AccessiblyClickDeckTile()
	{
		var item = m_accessibleRedraftCards?.GetItemBeingRead();
		if (item == null)
		{
			return;
		}
		var tile = item.GetCardTile();
		if (tile == null)
		{
			return;
		}
		if (m_accessibleDragState == AccessibleRedraftingDragState.DRAG_SLOT_TO_DECK && !string.IsNullOrEmpty(m_draggingCardId) && m_draggingOriginCardSlot != null)
		{
			FinaliseAccessibleDragToDeck(tile);
			return;
		}
		AccessibilityUtils.LogDebug($"Clicked tile: {tile}");
		AccessibleInputMgr.MoveMouseTo(tile.gameObject.transform);
		OnCardTileRelease(tile);
		m_accessibleRedraftCards.ReadNextItem(0);
	}

	private void BeginAccessibleDragFromDeck()
	{
		if (m_accessibleDragState == AccessibleRedraftingDragState.DRAG_SLOT_TO_DECK)
		{
			AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.ARENA_REDRAFT_ALREADY_DRAGGING_FROM_SLOT, AccessibleKey.CONFIRM.ToString(), AccessibleKey.BACK.ToString()));
			return;
		}
		var item = m_accessibleRedraftCards?.GetItemBeingRead();
		if (item == null)
		{
			return;
		}
		var tile = item.GetCardTile();
		if (tile == null)
		{
			return;
		}
		StartDragState(tile.GetCardID(), tile.GetPremium(), isFromCollection: false, null);
		m_accessibleDragState = AccessibleRedraftingDragState.DRAG_DECK_TO_SLOT;
		SwapToAccessibleDraftingSlotsView(isDragTransition: true);
    }

	private void FinaliseAccessibleDragToDeck(DeckTrayDeckTileVisual tile)
	{
		if (SwapCardFromDraftAndCollection(tile.GetCardID(), tile.GetPremium(), m_draggingCardId, m_draggingCardPremium, m_draggingOriginCardSlot))
		{
			UpdateAccessibleRedraftDeckListing();
			m_accessibleRedraftCards.ReadNextItem(0);
		}
		ResetDragState();
    }

    private void UpdateAccessibleRedraftDeckListing()
	{
		m_accessibleRedraftCards.UpdateItems(GetAccessibleRedraftDeckCards());
    }

    void SwapToAccessibleDraftingSlotsView(bool isDragTransition = false)
	{
		var slots = new List<AccessibleRedraftSlot>();
		for (int i = 0; i < m_redraftCardSlots.Count; i++)
		{
			var slot = m_redraftCardSlots[i];
			CardDataModel dataModel = slot?.GetWidget()?.GetDataModel<CardDataModel>();
			EntityDef entityDef = null;
			if (dataModel != null)
			{
				entityDef = DefLoader.Get().GetEntityDef(dataModel.CardId);
			}
			slots.Add(new AccessibleRedraftSlot(this, slot.Index, entityDef));
		}
		m_accessibleRedraftSlots = new AccessibleListOfItems<AccessibleRedraftSlot>(this, slots);
		m_accessibleRedraftingState = AccessibleRedraftingState.COLLECTION;
		if (isDragTransition)
		{
			AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.ARENA_REDRAFT_PROMPT_SWAP_SLOT, AccessibleKey.CONFIRM.ToString()));
		}
		else
		{
			ResetDragState();
		}
		m_accessibleRedraftSlots.StartReading();
    }

    private void HandleAccessibleDraftingSlotsInput()
	{
		if (AccessibleKey.CONFIRM.IsPressed())
		{
			AccessiblyClickOnRedraftSlot();
		}
		else if (AccessibleKey.SPACE.IsPressed())
		{
			BeginAccessibleDragFromRedraftSlots();
		}
        else if (AccessibleKey.ARENA_REDRAFTING_VIEW_DECK.IsPressed())
		{
			SwapToAccessibleRedraftingDeckView();
		}
		else
		{
			m_accessibleRedraftSlots?.HandleAccessibleInput();
		}
	}

	private void AccessiblyClickOnRedraftSlot()
	{
		var item = m_accessibleRedraftSlots?.GetItemBeingRead();
		if (item == null)
		{
			return;
		}
		var slotIndex = item.GetSlotIndex();
		if (!SlotIndexValid(slotIndex))
		{
			return;
		}
		var slot = m_redraftCardSlots[slotIndex];
		CardDataModel dataModel = slot?.GetWidget()?.GetDataModel<CardDataModel>();
		if (dataModel == null)
		{
			return;
		}
		if (m_accessibleDragState == AccessibleRedraftingDragState.DRAG_DECK_TO_SLOT && !string.IsNullOrEmpty(m_draggingCardId))
        {
			FinaliseAccessibleDragToSlot(slot);
			return;
        }
		if (AddCardtoArenaDeck(dataModel.CardId, dataModel.Premium, slot.Index))
		{
			UpdateAccessibleRedraftDeckListing();
			// we don't strictly swap, but we can't just remove the item here since we want slots to stay in the list when empty
			// could possibly just update in place but this is safer for clarity in case there are knock on changes to the UI
			SwapToAccessibleDraftingSlotsView();
		}
	}

	private void BeginAccessibleDragFromRedraftSlots()
	{
		if (m_accessibleDragState == AccessibleRedraftingDragState.DRAG_DECK_TO_SLOT)
		{
			AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.ARENA_REDRAFT_ALREADY_DRAGGING_FROM_DECK, AccessibleKey.CONFIRM.ToString(), AccessibleKey.BACK.ToString()));
            return;
		}
		var item = m_accessibleRedraftSlots?.GetItemBeingRead();
		if (item == null)
		{
			return;
		}
		var slotIndex = item.GetSlotIndex();
		if (!SlotIndexValid(slotIndex))
		{
			return;
		}
		var slot = m_redraftCardSlots[slotIndex];
		CardDataModel dataModel = slot?.GetWidget()?.GetDataModel<CardDataModel>();
		if (dataModel == null || !(bool)slot?.HasCard)
		{
			AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.ARENA_REDRAFT_SLOT_EMPTY_ERROR));
			return;
		}
		StartDragState(dataModel.CardId, dataModel.Premium, isFromCollection: true, slot);
		m_accessibleDragState = AccessibleRedraftingDragState.DRAG_SLOT_TO_DECK;
		SwapToAccessibleRedraftingDeckView(isDragTransition: true);
	}

	private void FinaliseAccessibleDragToSlot(RedraftCardSlot slot)
	{
		CardDataModel dataModel = slot.GetWidget().GetDataModel<CardDataModel>();
		if (SwapCardFromDraftAndCollection(m_draggingCardId, m_draggingCardPremium, dataModel.CardId, dataModel.Premium, slot))
		{
			UpdateAccessibleRedraftDeckListing();
			SwapToAccessibleDraftingSlotsView(); // still in this view, need to update
		}
		ResetDragState();
    }

    private void SwapToAccessibleRedraftingDeckView(bool isDragTransition = false)
	{
		m_accessibleRedraftingState = AccessibleRedraftingState.UNFINALISED_DECK;
		if (isDragTransition)
		{
			AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.ARENA_REDRAFT_PROMPT_SWAP_DECK, AccessibleKey.CONFIRM.ToString()));
		}
		else
		{
			ResetDragState();
		}
        m_accessibleRedraftCards?.StartReading();
    }

    private void HandleAccessibleInputForManaCurve()
	{
		// laying out the framework but not implementing this just yet
	}

	private void HandleAccessibleInputForDeckView()
	{
		var deckMgr = AccessibleArenaDeckMgr.Get();
		if (deckMgr == null || deckMgr.ShouldCloseDeckView() || AccessibleKey.ARENA_TOGGLE_DRAFTING_DECK.IsPressed())
		{
			m_accessibleDraftingState = AccessibleDraftingState.DRAFTING;
			if (m_accessibleDraftCards?.Count > 0)
			{
				m_accessibleDraftCards.StartReading();
			}
		}
		else
		{
			deckMgr?.HandleAccessibleInput();
		}
	}

	private void HandleAccessibleInputForDrafting()
	{
		if (AccessibleKey.CONFIRM.IsPressed())
		{
			if (IsInHeroSelectMode()) // once we get to this stage hero powers and hero cards can be treat the same
			{
				HandleAccessibleHeroClick();
			}
			else if (m_draftManager.GetSlotType() == DraftSlotType.DRAFT_SLOT_HERO_POWER) // these need their own weird handling because the actors are stored strangely
			{
				HandleAccessibleHeroPowerClick();
			}
			else
			{
				HandleAccessibleChoiceSelect();
			}
		}
		else if (IsInHeroSelectMode() && AccessibleKey.BACK.IsPressed())
		{
			DoHeroCancelAnimation();
		}
		else if (AccessibleKey.ARENA_TOGGLE_DRAFTING_DECK.IsPressed())
		{
			TryToSwitchToDeckView();
		}
		else
		{
			m_accessibleDraftCards?.HandleAccessibleInput();
		}
	}

	private void HandleAccessibleHeroClick()
	{
        var index = m_accessibleDraftCards.GetItemBeingReadIndex();
		if (index >= 0 && index == (m_zoomedHeroIndex-1))
		{
			ClickConfirmButton();
		}
		else
		{
			DoHeroCancelAnimation();
		}
	}

	private void HandleAccessibleHeroPowerClick()
	{
		var index = m_accessibleDraftCards.GetItemBeingReadIndex();
		var actors = m_subclassHeroPowerActors;
		if (actors == null || index < 0 || index >= actors.Length)
		{
			AccessibilityUtils.LogDebug($"Index out of subclass actor range in hero power select: index={index}, subclass actor array size={actors?.Length}");
			DoHeroCancelAnimation(); // so they don't get stuck in a broken state
			return;
		}
		AccessibleInputMgr.Click(actors[index]);
	}

    private void HandleAccessibleChoiceSelect()
	{
		var index = m_accessibleDraftCards.GetItemBeingReadIndex();
		var choices = ChoiceActors;
		if (index < 0 || index >= choices.Count)
		{
			return;
		}
		var actor = choices[index];
		if (actor == null)
		{
			return;
		}
		AccessibleInputMgr.Click(actor);
	}

	public void AccessiblyClosePackagePopup()
	{
		AccessibleInputMgr.Click(m_doneButton);
	}

    private void TryToSwitchToDeckView()
    {
        var deck = DraftManager.Get().GetDraftDeck();
        if (AccessibleArenaDeckMgr.Get().TryToSwitchToDeckView(this, deck))
        {
            m_accessibleDraftingState = AccessibleDraftingState.DECK;
        }
    }

    public string GetAccessibleHelp()
	{
		var stringBuilder = new System.Text.StringBuilder();
		if (GetDraftMode() == DraftDisplay.DraftMode.ACTIVE_DRAFT_DECK)
		{
			stringBuilder.Append(GetAccessibleRedraftingHelp());
		}
		else if (m_accessibleDraftingState == AccessibleDraftingState.MANA_CURVE)
		{
			// not supported yet
		}
		else if (m_accessibleDraftingState == AccessibleDraftingState.DECK)
		{
			stringBuilder.Append(AccessibleArenaDeckMgr.Get().GetHelp(true));
		}
		else
		{
			stringBuilder.Append(m_accessibleDraftCards?.GetHelp(false));
			stringBuilder.Append(". ");
			if (m_draftManager.GetSlotType() == DraftSlotType.DRAFT_SLOT_HERO_POWER)
			{
				stringBuilder.Append(LocalizationUtils.Format(LocalizationKey.ARENA_DRAFT_HERO_POWER_CONFIRM_HELP, AccessibleKey.CONFIRM.ToString(), AccessibleKey.BACK.ToString()));
			}
            else if (IsInHeroSelectMode() || m_draftManager.GetSlotType() == DraftSlotType.DRAFT_SLOT_HERO)
			{
				stringBuilder.Append(LocalizationUtils.Format(LocalizationKey.ARENA_DRAFT_HERO_CONFIRM_HELP, AccessibleKey.CONFIRM.ToString(), AccessibleKey.BACK.ToString()));
			}
			else
			{
				stringBuilder.Append(LocalizationUtils.Format(LocalizationKey.ARENA_DRAFT_SWITCH_HELP, AccessibleKey.ARENA_TOGGLE_DRAFTING_DECK.ToString()));
			}
		}
		return stringBuilder.ToString();
    }

	private string GetAccessibleRedraftingHelp()
	{
		var stringBuilder = new StringBuilder();
		switch(m_accessibleRedraftingState)
		{
			case AccessibleRedraftingState.UNFINALISED_DECK:
				{
					stringBuilder.Append(LocalizationUtils.Format(LocalizationKey.ARENA_REDRAFT_DECK_HELP, AccessibleKey.CONFIRM.ToString(), AccessibleKey.ARENA_REDRAFT_START_DRAG.ToString(), AccessibleKey.CONFIRM.ToString(), AccessibleKey.ARENA_REDRAFT_STOP_DRAG.ToString()));
					break;
				}
			case AccessibleRedraftingState.COLLECTION:
				{
					stringBuilder.Append(LocalizationUtils.Format(LocalizationKey.ARENA_REDRAFT_SLOT_HELP, AccessibleKey.CONFIRM.ToString(), AccessibleKey.ARENA_REDRAFT_START_DRAG.ToString(), AccessibleKey.CONFIRM.ToString(), AccessibleKey.ARENA_REDRAFT_STOP_DRAG.ToString()));
					break;
				}
		}
		if (stringBuilder.Length > 0)
		{
			stringBuilder.Append(" ");
		}
		stringBuilder.Append(LocalizationUtils.Format(LocalizationKey.ARENA_REDRAFT_GENERAL_HELP, AccessibleKey.ARENA_REDRAFT_DECK_COUNT.ToString(), AccessibleKey.ARENA_EXIT_REDRAFT.ToString()));
		return stringBuilder.ToString();
	}
    }
}
