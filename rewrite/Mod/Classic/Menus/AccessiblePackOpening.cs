using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

// Build 54's accessibility block from PackOpening, moved into its own class beside the game object. The code is build 54's;
// the game's private members it used are read through the properties at the top.
namespace Accessibility
{
    internal class AccessiblePackOpening : AccessibleScreen
    {
        private static readonly AccessiblePackOpening s_instance = new AccessiblePackOpening();

        internal static AccessiblePackOpening Get() => s_instance;

        private PackOpening m_target;

        internal AccessiblePackOpening Attach(PackOpening target)
        {
            if (target != null && target != m_target)
            {
                ClassicGame.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        private UIBButton m_BackButton => m_target.Field<UIBButton>("m_BackButton");
        private UIBObjectSpacing m_UnopenedPackContainer => m_target.Field<UIBObjectSpacing>("m_UnopenedPackContainer");
        private UIBScrollable m_UnopenedPackScroller => m_target.Field<UIBScrollable>("m_UnopenedPackScroller");
        private Blizzard.T5.Core.Map<int,UnopenedPack> m_unopenedPacks => m_target.Field<Blizzard.T5.Core.Map<int,UnopenedPack>>("m_unopenedPacks");
        private Blizzard.T5.Core.Map<int,bool> m_unopenedPacksLoading => m_target.Field<Blizzard.T5.Core.Map<int,bool>>("m_unopenedPacksLoading");

	private enum AccessibleState { LOADING, CHOOSING_PACK };

	private AccessibleState m_curAccessibleState;
	private AccessibleListOfItems<AccessibleUnopenedPack> m_accessiblePacks;

    internal void AccessibilityOnUpdateUIEvents()
    {
		AccessibilityMgr.SetScreen(this);
    }

    internal void ReadChoosePack()
    {
		m_curAccessibleState = AccessibleState.CHOOSING_PACK;

		if (GetNumUnopenedPacks() == 0)
        {
			MenuGameExtensions.Call(m_target, "GoBack");
			return;
        }

		if (m_accessiblePacks != null && m_accessiblePacks.Count == GetNumUnopenedPacks())
        {
			m_accessiblePacks.StartReading();
			return;
        }

		var unopenedPacks = GetSortedUnopenedPacks();
		var accessiblePacks = new List<AccessibleUnopenedPack>();

        foreach (var pack in unopenedPacks)
        {
			if (pack.GetCount() > 0)
            {
                accessiblePacks.Add(new AccessibleUnopenedPack(this, pack));
            }
        }

		m_accessiblePacks = new AccessibleListOfItems<AccessibleUnopenedPack>(this, accessiblePacks);
		AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GLOBAL_OPEN_PACKS));
		m_accessiblePacks.StartReading();
        AccessibilityUtils.CenterScrollbarAroundObject(m_UnopenedPackScroller, m_accessiblePacks.GetItemBeingRead().GetUnopenedPack().gameObject);
    }

    private List<UnopenedPack> GetSortedUnopenedPacks()
    {
		// Index by game object to compare
		var gameObjectIndex = new Dictionary<GameObject, int>();
		var spacedObjects = m_UnopenedPackContainer.m_Objects;
		for (var i = 0; i < spacedObjects.Count; i++)
        {
			var spacedObject = spacedObjects[i];
			if (spacedObject != null && spacedObject.m_Object != null)
            {
                gameObjectIndex.Add(spacedObject.m_Object, i);
            }
        }

		// Use index to sort
		var ret = new List<UnopenedPack>();
		ret.AddRange(m_unopenedPacks.Values);
		ret.RemoveAll(p => p.GetCount() == 0);
		ret.Sort((a, b) => gameObjectIndex[a.gameObject] - gameObjectIndex[b.gameObject]);

		return ret;
    }

    private int GetNumUnopenedPacks()
    {
		int ret = 0;

		foreach (var entry in m_unopenedPacks)
        {
			if (entry.Value.GetCount() > 0)
            {
				ret++;
            }
        }

		return ret;
    }

    private bool FinishedLoadingPacks()
    {
        foreach (var pack in m_unopenedPacksLoading)
        {
			if (pack.Value)
            {
				return false;
            }
        }

		return true;
    }

    // Rewrite fix (2 December 2026, player: "the game just froze when opening a card pack"): the game takes packs only
    // once its screen is shown. Show runs when the camera has arrived (OnBoxTransitionFinished); it makes the pack
    // opener (PackOpeningDirector) and switches the packs on (UpdateUIEvents keeps them off until then). Build 54 read
    // the packs and took Enter as soon as they had loaded: Enter in that second took the pack off the shelf, threw in
    // OpenBooster (no opener yet) and left the pack picked up, so nothing opened after that.
    private bool GameShown()
    {
        if (m_target == null)
        {
            return false;
        }
        // If a game update renames either, the packs are taken as build 54 took them rather than never read
        if (!ClassicGame.HasField(typeof(PackOpening), "m_shown") || !ClassicGame.HasField(typeof(PackOpening), "m_director"))
        {
            return true;
        }
        return m_target.Field<bool>("m_shown") && m_target.Field<PackOpeningDirector>("m_director") != null;
    }

    // Ready for another pack: shown, and no pack picked up or being opened
    private bool ReadyToOpen()
    {
        return GameShown() && m_target.Field<UnopenedPack>("m_draggedPack") == null && !m_target.m_InputBlocker.activeSelf;
    }

    // Opens a pack the game's way, and if the game fails part way, puts the pack back on the shelf
    private void OpenOrPutBack(Action open)
    {
        try
        {
            open();
        }
        catch (Exception e)
        {
            HearthstoneAccess.ModLog.Error("pack opening failed, putting the pack back: " + e);
            PutBackStuckPack();
            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_PACKS_OPEN_FAILED", "The pack didn't open. Press Enter to try again"));
        }
    }

    // A pack the game took off the shelf but never asked the server to open (OpenBooster switches the input blocker on
    // right after asking) goes back, and what OpenBooster paused before failing is resumed
    private void PutBackStuckPack()
    {
        if (m_target == null || m_target.Field<UnopenedPack>("m_draggedPack") == null || m_target.m_InputBlocker.activeSelf)
        {
            return;
        }
        try
        {
            MenuGameExtensions.Call(m_target, "PutBackBooster");
            MenuGameExtensions.Call(m_target, "DestroyDraggedPack");
            MenuGameExtensions.Call(m_target, "UpdateUIEvents");
            m_target.m_DragPlane.SetActive(value: false);
            var achievements = AchievementManager.Get();
            if (achievements != null && achievements.ToastNotificationsPaused)
            {
                achievements.UnpauseToastNotifications();
            }
            PopupDisplayManager.SuppressPopupsTemporarily = false;
            var reroll = PopupDisplayManager.Get()?.RedundantNDERerollPopups;
            if (reroll != null)
            {
                reroll.SuppressNDEPopups = false;
            }
        }
        catch (Exception e)
        {
            HearthstoneAccess.ModLog.Error("putting the pack back failed: " + e);
        }
    }

    public void HandleInput()
    {
		if (m_curAccessibleState == AccessibleState.LOADING)
        {
			if (FinishedLoadingPacks() && GameShown())
            {
				ReadChoosePack();
				return;
            }
        }
		else if (m_curAccessibleState == AccessibleState.CHOOSING_PACK)
        {
			if (AccessibleKey.CONFIRM.IsPressed())
            {
				// TODO: Locked, open, etc
				TryOpenPack();
            }
			else if (AccessibleKey.PACK_OPENING_MASS_OPEN_PACK.IsPressed())
			{
				TryMassOpenPack();
			}
			else if (AccessibleKey.BACK.IsPressed())
            {
				m_BackButton.TriggerRelease();
            }
			else if (m_accessiblePacks.HandleAccessibleInput())
			{
				AccessibilityUtils.CenterScrollbarAroundObject(m_UnopenedPackScroller, m_accessiblePacks.GetItemBeingRead().GetUnopenedPack().gameObject);
			}
        }
    }

    private void TryOpenPack()
    {
		var curPack = m_accessiblePacks.GetItemBeingRead();

		if (curPack.IsLocked())
        {
			AccessibilityMgr.Output(this, curPack.GetLockedRibbonText());
        }
		else
        {
			// A pack left picked up by a failed opening goes back first
			PutBackStuckPack();
			if (!ReadyToOpen())
			{
				AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT);
				return;
			}
			// Build 54 gave AutomaticallyOpenPack the pack to open; the clean game opens its last-opened pack, so that's
			// pointed at this one first
			m_target.SetField("m_lastOpenedBoosterId", curPack.GetUnopenedPack().GetBoosterId());
			OpenOrPutBack(() => MenuGameExtensions.Call(m_target, "AutomaticallyOpenPack"));
        }
    }

	public void TryMassOpenPack()
	{
		var curPack = m_accessiblePacks.GetItemBeingRead();
		if (curPack.IsLocked())
		{
			AccessibilityMgr.Output(this, curPack.GetLockedRibbonText());
		}
		else if (curPack.GetUnopenedPack().GetCount() == 1)
		{
			return;
		}
		else if (!(bool)(MenuGameExtensions.Call(m_target, "IsMassPackOpenable", curPack.GetUnopenedPack()) ?? false))
		{
			// The game's own check (build 54 didn't make it): Mercenaries packs, and some catch-up packs, only open one
			// at a time; asking for more opened one and left the opening waiting for the rest
			AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_PACKS_ONE_AT_A_TIME", "These packs open one at a time. Press Enter to open one"));
		}
		else
		{
			var maxQty = Math.Min((int)MenuGameExtensions.Call(m_target, "MassPackOpeningPackLimit", curPack.GetUnopenedPack().GetBoosterId()), curPack.GetUnopenedPack().GetCount());
			AccessibleMassPackOpeningQuantityPrompt.show(maxQty, (qty) => MassOpen(curPack.GetUnopenedPack(), qty), m_accessiblePacks.StartReading);
		}
	}


    public string GetHelp()
    {
		if (m_curAccessibleState == AccessibleState.LOADING)
        {
			return LocalizedText.GLOBAL_LOADING;
        }
		else if (m_curAccessibleState == AccessibleState.CHOOSING_PACK)
        {
			return m_accessiblePacks?.GetHelp(true);
        }

		return "";
    }

    public void OnGainedFocus()
    {
    }

    

        // Opens qty packs as build 54 did: OpenBooster on the shelf pack with the number to open. From 21 November to
        // 7 December 2026 the rewrite copied part of the game's pick-up sequence instead (one pack picked up, qty
        // opened, a one-pack stack set up in the middle), and opening 20 packs stopped at the burst before the
        // highlights, with the packs used up (player: "I just tried to mass open 20 packs, which works in build 54").
        // That change came from a Mercenaries pack, which can't be opened in bulk (TryMassOpenPack now says so); build
        // 54's call opened 12 Standard packs in the clean game on 21 November.
        private void MassOpen(UnopenedPack pack, int qty)
        {
            PutBackStuckPack();
            if (pack == null || !ReadyToOpen())
            {
                AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT);
                return;
            }
            OpenOrPutBack(() => MenuGameExtensions.Call(m_target, "OpenBooster", pack, qty));
        }
    }
}
