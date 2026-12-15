using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

// Build 54's accessibility block from AdventureMissionDisplay (the older adventures' boss list: wings and their bosses),
// moved into its own class beside the game object. Build 54 built the menu while Awake created each boss coin; here it
// is built right after Awake from the wings and coins it created, in the same order (build 54 also reversed the wing
// order: done on BuildWingCreateParamsList's result, which Awake goes through). ClassicAdventure.cs drives it.
namespace Accessibility
{
    internal class AccessibleAdventureMissionDisplay : AccessibleScreen
    {
        private static readonly AccessibleAdventureMissionDisplay s_instance = new AccessibleAdventureMissionDisplay();

        internal static AccessibleAdventureMissionDisplay Get() => s_instance;

        private AdventureMissionDisplay m_target;

        internal AccessibleAdventureMissionDisplay Attach(AdventureMissionDisplay target)
        {
            if (target != null && target != m_target)
            {
                ClassicGame.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        private PlayButton m_ChooseButton => m_target.m_ChooseButton;
        private void OnBackButtonPress() => ClassicGame.PressOnce(this, () => MenuGameExtensions.Call(m_target, "OnBackButtonPress", new object[] { null }));
        private void UnselectBoss() => MenuGameExtensions.Call(m_target, "UnselectBoss");
        private bool IsDisabledSelection() => (bool)(MenuGameExtensions.Call(m_target, "IsDisabledSelection") ?? false);

        // AdventureMissionDisplay.Awake's start: build 54 unselected the boss first ("to force the menu to display when
        // loaded"). The boss actor isn't loaded yet, so the game's UnselectBoss would fail on it (build 54 made that
        // null-safe); the rest of it is done here.
        internal static void BeforeAwake(AdventureMissionDisplay target)
        {
            if (target.m_BossTitle != null)
            {
                target.m_BossTitle.Text = string.Empty;
            }
            if (target.m_BossDescription != null)
            {
                target.m_BossDescription.Text = string.Empty;
            }
            if (target.m_BossPowerContainer != null)
            {
                target.m_BossPowerContainer.SetActive(false);
            }
            target.SetField("m_SelectedCoin", null);
            AdventureConfig.Get().SetMission(ScenarioDbId.INVALID);
            if (target.m_ChooseButton != null && target.m_ChooseButton.IsEnabled())
            {
                target.m_ChooseButton.Disable();
            }
        }

        // BuildWingCreateParamsList's result, reversed as build 54 did ("may not always work")
        internal static void ReverseWings(object list)
        {
            list?.GetType().GetMethod("Reverse", Type.EmptyTypes)?.Invoke(list, null);
        }

        // AdventureMissionDisplay.Awake's end: build 54's menu of every boss, wing by wing
        internal void OnAwake()
        {
            AdventureConfig adventureConfig = AdventureConfig.Get();
            string text = GameUtils.GetAdventureDataRecord((int)adventureConfig.GetSelectedAdventure(), (int)adventureConfig.GetSelectedMode()).Name;
            m_wingMenu = new AccessibleMenu(null, text, () => OnBackButtonPress());
            foreach (var wing in m_target.Field<List<AdventureWing>>("m_BossWings") ?? new List<AdventureWing>())
            {
                if (wing == null || !(wing.Field<object>("m_BossCoins") is IList bosses))
                {
                    continue;
                }
                foreach (var boss in bosses)
                {
                    var mission = boss.Field<ScenarioDbId>("m_MissionId");
                    var coin = boss.Field<AdventureBossCoin>("m_Coin");
                    ScenarioDbfRecord scenario = GameDbf.Scenario.GetRecord((int)mission);
                    if (scenario == null)
                    {
                        continue;
                    }
                    string completion = "";
                    if (AdventureProgressMgr.Get().HasDefeatedScenario((int)mission)) completion = ", " + LocalizationUtils.Format(LocalizationKey.SCREEN_ADVENTURE_SCREEN_MISSION_COMPLETED);
                    // Rewrite addition (22 November 2026): bosses you can't play yet (a wing you don't have, or one
                    // that opens after another) say so, and Enter says why instead of doing nothing
                    bool locked = !AdventureProgressMgr.Get().CanPlayScenario((int)mission);
                    if (locked) completion += ", " + Text.Get("ACCESSIBILITY_REWRITE_ADVENTURE_LOCKED", "locked");
                    var lockedWing = wing;
                    m_wingMenu.AddOption(wing.GetWingName() + ": " + scenario.Name.GetString() + completion, () =>
                    {
                        if (locked) SayLocked(lockedWing);
                        else selectWing(coin);
                    });
                }
            }
            AccessibilityMgr.SetScreen(this);
            m_accessibleState = AccessibleMissionState.CHOOSE_MISSION;
            m_wingMenu.StartReading();
        }

        // ShowBossFrame: build 54 spoke the boss's title and description from the cache
        internal void OnBossFrameShown(ScenarioDbId mission)
        {
            var cache = m_target.Field<object>("m_BossInfoCache");
            if (cache != null && (bool)(MenuGameExtensions.Call(cache, "ContainsKey", mission) ?? false))
            {
                var display = m_target;
                HearthstoneAccess.Beside.Value("adventure", "boss title", m_target.m_BossTitle.Text, () => HearthstoneAccess.MenuData.BossText(display, mission, "m_Title")); // roadmap Phase 6, log only
                AccessibilityMgr.Output(null, m_target.m_BossTitle.Text);
                if (m_target.m_BossDescription != null)
                {
                    HearthstoneAccess.Beside.Value("adventure", "boss description", m_target.m_BossDescription.Text, () => HearthstoneAccess.MenuData.BossText(display, mission, "m_Description"));
                    AccessibilityMgr.Output(null, m_target.m_BossDescription.Text);
                }
            }
            m_accessibleState = AccessibleMissionState.MISSION_CHOSEN;
        }

        // ChangeToDeckPicker, when the mission needs a deck
        internal void OnChoosingDeck()
        {
            m_accessibleState = AccessibleMissionState.CHOOSING_DECK;
        }

        // Build 54's code from here

	private enum AccessibleMissionState{CHOOSE_MISSION, MISSION_CHOSEN,CHOOSING_DECK};
	private AccessibleMissionState m_accessibleState;
	private AccessibleMenu m_wingMenu;
	// Rewrite fix (22 November 2026): one state per frame. Enter on a boss selects it, which switches to
	// MISSION_CHOSEN straight away; the next check then saw the same Enter and pressed Play a second time. For a
	// mission that needs no deck (the Puzzle Lab) that asked the server for a second game while the first was
	// starting, and the game never loaded.
	public void HandleInput() {
		if(m_accessibleState==AccessibleMissionState.CHOOSE_MISSION) {
			m_wingMenu.HandleAccessibleInput();
		}
		else if(m_accessibleState==AccessibleMissionState.CHOOSING_DECK) {
			Accessibility.AccessibleAdventureScene.Get().HandleInput();
		}
		else if(m_accessibleState==AccessibleMissionState.MISSION_CHOSEN) {
			if(AccessibleKey.CONFIRM.IsPressed()) {
				m_ChooseButton.TriggerRelease();
				UnselectBoss();
			}
		}
	}

	public string GetHelp() {
		if(m_accessibleState==AccessibleMissionState.CHOOSE_MISSION) {
			return m_wingMenu.GetHelp();
		}

		// Build 54 said a leftover test line here; replaced with the player's agreement (19 November 2026)
		if(m_accessibleState==AccessibleMissionState.CHOOSING_DECK) {
			return Accessibility.AccessibleAdventureScene.Get().GetHelp();
		}
		return LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_CONTINUE, AccessibleKey.CONFIRM);
	}

	public void OnGainedFocus() {

	}

	// Never presses the wing's buy button: wings are bought in the shop
	private void SayLocked(AdventureWing wing) {
		string why = wing?.m_ReleaseLabelText != null && wing.m_ReleaseLabelText.gameObject.activeInHierarchy ? wing.m_ReleaseLabelText.Text : null;
		if (why != null) HearthstoneAccess.Beside.Value("adventure", "wing locked", why, () => HearthstoneAccess.MenuData.WingLocked(wing, why)); // roadmap Phase 6, log only
		if (string.IsNullOrWhiteSpace(why) && wing != null && !wing.Field<bool>("m_Owned")) why = Text.Get("ACCESSIBILITY_REWRITE_ADVENTURE_WING_NOT_OWNED", "You don't own this wing");
		string locked = Text.Get("ACCESSIBILITY_SCREEN_MISSION_LOCKED", "Locked");
		AccessibilityMgr.Output(null, string.IsNullOrWhiteSpace(why) ? locked + LocalizationUtils.GetPeriod() : AccessibleSpeechUtils.CombineSentences(locked, why));
	}

	private void selectWing(AdventureBossCoin c) {
		Accessibility.AccessibilityUtils.LogDebug($"[MacDiag] selectWing: disabledSelection={IsDisabledSelection()} count={m_target.Field<int>("m_DisableSelectionCount")} externalLock={m_target.Field<bool>("m_waitingOnExternalLock")} coinEnabled={c.IsEnabled()}");
		c.TriggerRelease();
		m_ChooseButton.TriggerRelease();
	}
    }
}
