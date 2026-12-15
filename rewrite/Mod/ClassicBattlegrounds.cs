using System;
using Accessibility;
using Hearthstone.UI;
using Blizzard.GameService.SDK.Client.Integration;

namespace HearthstoneAccess
{
    // Build 54's Battlegrounds lobby and party (Classic/Battlegrounds), driven by its calls in BaconScene, BaconDisplay
    // and BaconParty: the bg-* hooks. They're optional: one a game update breaks only loses that action. The
    // Battlegrounds match itself isn't ported yet.
    internal static class ClassicBattlegrounds
    {
        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"classic battlegrounds {what} failed: {e}");
            }
        }

        private static void Before(string id, Action<object, object[]> handler) => Hooks.Prefix(id, (i, a) =>
        {
            Guard(id, () => handler(i, a));
            return false;
        });

        private static void After(string id, Action<object, object[], object> handler) => Hooks.Postfix(id, (i, a, r) => Guard(id, () => handler(i, a, r)));

        private static bool s_listening;

        private static void Listen()
        {
            if (s_listening || BaconLobbyMgr.Get() == null || GameMgr.Get() == null)
            {
                return;
            }
            s_listening = true;
            BaconLobbyMgr.Get().AddBattlegroundsGameModeChangedListener((mode, showParty, data) => Guard("game mode changed", () => AccessibleBaconScene.Get().OnBattlegroundsGameModeChanged(mode, showParty, data)));
            GameMgr.Get().RegisterFindGameEvent((evt, data) =>
            {
                bool handled = false;
                Guard("find game", () => handled = AccessibleBaconParty.Get().OnFindGame(evt, data));
                return handled;
            });
        }

        private static bool s_rerollWasMarked;
        private static BaconTwoScoop s_twoScoop;
        private static bool s_ratingRead;

        // Every frame: build 54 read the rating change at the end of PlayRatingChangeAnimation (a coroutine), once the
        // rating text had reached the new rating
        internal static void Frame()
        {
            var twoScoop = s_twoScoop;
            if (twoScoop == null || s_ratingRead)
            {
                return;
            }
            var banner = twoScoop.Field<UnityEngine.GameObject>("m_RatingBanner");
            var changeText = twoScoop.Field<UberText>("m_RatingChangeText")?.Text;
            int newRating = twoScoop.Field<int>("m_newRating");
            if (banner != null && banner.activeSelf && !string.IsNullOrEmpty(changeText) && twoScoop.Field<UberText>("m_RatingText")?.Text == newRating.ToString())
            {
                s_ratingRead = true;
                if (ClassicHooks.Active)
                {
                    ReadRatingChange(twoScoop.Field<int>("m_ratingChange"), newRating);
                }
            }
        }

        private static bool IsMarkedForReplace(MulliganManager mm, Entity entity)
        {
            var marked = mm?.Field<bool[]>("m_handCardsMarkedForReplace");
            var index = MenuGameExtensions.Call(mm, "GetStartingCardIndexOfEntity", entity.GetEntityId());
            return marked != null && index is int i && i >= 0 && i < marked.Length && marked[i];
        }

        // Build 54's BaconTwoScoop.ReadRatingChange
        private static void ReadRatingChange(int ratingChange, int newRating)
        {
            if (ratingChange > 0)
            {
                AccessibilityMgr.Output(AccessibleEndGameScreen.Get(), LocalizationUtils.Format(LocalizationKey.UI_BATTLEGROUNDS_RATING_CHANGE_INCREASED, ratingChange));
            }
            else if (ratingChange < 0)
            {
                AccessibilityMgr.Output(AccessibleEndGameScreen.Get(), LocalizationUtils.Format(LocalizationKey.UI_BATTLEGROUNDS_RATING_CHANGE_DECREASED, ratingChange));
            }
            if (ratingChange == 0)
            {
                AccessibilityMgr.Output(AccessibleEndGameScreen.Get(), LocalizationUtils.Format(LocalizationKey.UI_BATTLEGROUNDS_RATING_NO_CHANGE, newRating));
            }
            else
            {
                AccessibilityMgr.Output(AccessibleEndGameScreen.Get(), LocalizationUtils.Format(LocalizationKey.UI_BATTLEGROUNDS_RATING_CHANGE_NEW_RATING, newRating));
            }
        }

        internal static void Register()
        {
            // BaconScene.NotifySceneLoadedWhenReady (a coroutine) read the lobby after the base class's, which ends
            // with SceneMgr.NotifySceneLoaded
            After("bg-scene-loaded", (i, a, r) =>
            {
                if (SceneMgr.Get()?.GetScene() is BaconScene scene)
                {
                    Listen();
                    AccessibleBaconScene.Get().Attach(scene).ReadScreen();
                }
            });
            After("bg-back-button", (i, a, r) => AccessibleBaconScene.OnBackButtonReady(i as BaconDisplay, a[0] as VisualController));
            After("bg-party-changed", (i, a, r) =>
            {
                AccessibleBaconParty.Get().Attach(i as BaconParty);
                AccessibleBattlegroundsPartyAnnouncements.AnnounceEvent((PartyManager.PartyInviteEvent)a[0], a[1] as BnetGameAccountId);
            });
            After("bg-party-refresh", (i, a, r) => AccessibleBaconParty.Get().Attach(i as BaconParty).UpdateAccessibleMembers());

            RegisterMatch();
        }

        private static AccessibleBattlegroundsGameplay Gameplay => AccessibleGameplay.Get() as AccessibleBattlegroundsGameplay;

        // Build 54's calls into its Battlegrounds match code from the game's Battlegrounds classes
        private static void RegisterMatch()
        {
            After("bgm-ping", (i, a, r) => Gameplay?.OnEntityPinged(i as Actor, (TEAMMATE_PING_TYPE)a[0]));
            // RequestHeroReroll: build 54 told the match code after the reroll request was sent
            Before("bgm-hero-reroll", (i, a) => s_rerollWasMarked = a[0] is Entity entity && IsMarkedForReplace(i as MulliganManager, entity));
            After("bgm-hero-reroll", (i, a, r) =>
            {
                if (a[0] is Entity entity && !s_rerollWasMarked)
                {
                    Gameplay?.OnBattlegroundsHeroRerollRequested(entity);
                }
            });
            // TB_BaconShop's shop and combat phase popups (build 54 wrapped ShowPopup("Shop"/"Combat"))
            After("bgm-phase-popup", (i, a, r) =>
            {
                if (r == null || !ClassicHooks.Active)
                {
                    return;
                }
                if (a[0] as string == "Shop")
                {
                    AccessibleGameplay.Get().OnBattlegroundsShopPhasePopupShown();
                }
                else if (a[0] as string == "Combat")
                {
                    AccessibleGameplay.Get().OnBattlegroundsCombatPhasePopupShown();
                }
            });
            // HandleMissionEventWithTiming (a coroutine): mission event 3 is a freeze or unfreeze
            Before("bgm-mission-event", (i, a) =>
            {
                if (ClassicHooks.Active && a[0] is int missionEvent && missionEvent == 3 && !(i is TB_BaconShop_Tutorial))
                {
                    AccessibleGameplay.Get().OnFreezeOrUnfreezeEvent();
                }
            });
            After("bgm-teammate-discover", (i, a, r) =>
            {
                if (i is TeammateDiscoverViewer viewer)
                {
                    AccessibleBattlegroundsGameplay.RememberTeammateDiscoverViewer(viewer);
                    Gameplay?.OnAddTeammateDiscoverEntitiesToViewer(viewer.GetChoiceCards());
                    HearthstoneAccess.ModLog.Debug("[MacDiag] teammate choices arrived: " + (Gameplay?.TeammateChoicesDiag() ?? "no gameplay"));
                }
            });
            // Rewrite additions: the partner's shop activity and what they choose (AccessibleTeammateActivity)
            After("bgm-teammate-board", (i, a, r) =>
            {
                if (Gameplay != null && i is TeammateBoardViewer board)
                {
                    AccessibleTeammateActivity.OnBoardUpdated(board, board.IsViewingTeammate());
                }
            });
            After("bgm-teammate-discover-chose", (i, a, r) =>
            {
                if (Gameplay != null && i is TeammateDiscoverViewer viewer)
                {
                    HearthstoneAccess.ModLog.Debug("[MacDiag] teammate chose: " + Gameplay.TeammateChoicesDiag());
                    AccessibleTeammateActivity.OnChoiceMade(viewer, TeammateBoardViewer.Get()?.IsViewingTeammate() ?? false);
                }
            });
            After("bgm-teammate-heroes", (i, a, r) => Gameplay?.OnTeammateMulliganEntitiesReceived(i.Field<System.Collections.Generic.List<Card>>("m_mulliganHeroes")));
            After("bgm-teammate-chose", (i, a, r) => Gameplay?.OnTeammateChoseHero(i.Field<Card>("m_chosenMulliganHero")));
            // Build 54 called this first thing, before the method ends the attack's task list (which is what gets narrated)
            Before("bgm-finisher", (i, a) => ClassicHooks.AttackFor(i as AttackSpellController)?.OnBattlegroundsFinisherFinished());
            // ChooseBGTrinket: picking a trinket proposes it; build 54 then waited for Enter (the confirm button) or Backspace
            After("bgm-trinket-chosen", (i, a, r) =>
            {
                if ((bool)(MenuGameExtensions.Call(i, "IsFriendlyMagicItemDiscover") ?? false))
                {
                    Gameplay?.OnWaitingForChoiceConfirmation();
                }
            });
            // Build 54 changed InputManager.HandleClickOnCardInBattlefield so that with accessibility on, clicking your own
            // minion with an Activate ability picks it up (to move or sell it) instead of activating it; the mod
            // activates with its own key (TriggerActivateAbility). Done here as the game does for any other minion.
            Hooks.Prefix("bgm-interactable-click", (i, a) =>
            {
                bool handled = false;
                Guard("bgm-interactable-click", () =>
                {
                    var input = i as InputManager;
                    var entity = a[0] as Entity;
                    var state = GameState.Get();
                    if (input == null || entity == null || state == null || !AccessibilityMgr.IsAccessibilityEnabled() || !ClassicHooks.Active)
                    {
                        return;
                    }
                    var gameEntity = state.GetGameEntity();
                    var card = entity.GetCard();
                    if (!entity.HasTag(GAME_TAG.INTERACTABLE_OBJECT) || !entity.IsControlledByFriendlySidePlayer() || !entity.IsMinion() ||
                        gameEntity == null || !gameEntity.HasTag(GAME_TAG.ALLOW_MOVE_MINION) || state.IsInTargetMode() ||
                        input.Field<Card>("m_heldCard") != null || card == null || !card.IsInputEnabled() || entity.HasTag(GAME_TAG.CANT_MOVE_MINION) ||
                        (bool)(MenuGameExtensions.Call(input, "HasPendingChoiceTarget") ?? false) ||
                        !(bool)(MenuGameExtensions.Call(input, "PermitDecisionMakingInput") ?? false))
                    {
                        return;
                    }
                    if (!gameEntity.NotifyOfBattlefieldCardClicked(entity, false))
                    {
                        handled = true;
                        return;
                    }
                    MenuGameExtensions.Call(input, "GrabCard", card.gameObject);
                    state.EnterMoveMinionMode(entity);
                    handled = true;
                });
                return handled;
            });
            Before("bgm-moused-over", (i, a) => BattlegroundsGameExtensions.s_mousedOverCardRegardlessOfInput = a[0] as Card);

            // The end of a Battlegrounds game: the place, then the rating change
            After("bgm-two-scoop-place", (i, a, r) =>
            {
                if (ClassicHooks.Active)
                {
                    AccessibilityMgr.Output(AccessibleEndGameScreen.Get(), i.Field<UberText>("m_bannerLabel")?.Text);
                }
                s_twoScoop = i as BaconTwoScoop;
                s_ratingRead = false;
            });
        }
    }
}
