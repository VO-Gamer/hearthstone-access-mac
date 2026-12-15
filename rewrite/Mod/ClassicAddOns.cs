using System;
using System.Collections.Generic;
using Accessibility;
using Blizzard.GameService.SDK.Client.Integration;

namespace HearthstoneAccess
{
    // Build 54's add-on calls that were inside game methods, as hooks (addon-*; the hidden-card one is in
    // classic-hide-entity). Each is optional: one a game update breaks only loses that add-on event.
    internal static class ClassicAddOns
    {
        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"add-on hook {what} failed: {e}");
            }
        }

        internal static void Register()
        {
            MacAddOns.Load();
            // GameState.SendChoices: build 54 told add-ons which single card you picked, once the game had checked the
            // choice could be sent
            Hooks.Prefix("addon-choices-sent", (i, a) =>
            {
                Guard("choices sent", () =>
                {
                    var state = i as GameState;
                    if (state == null || state.GetResponseMode() != GameState.ResponseMode.CHOICE || AccessibleGameplayUtils.IsAwayFromOwnBoardIn2v2())
                    {
                        return; // (2v2 Tavern Brawl: nothing from your ally's game, its cards aren't yours)
                    }
                    var choices = state.GetFriendlyEntityChoices();
                    var chosen = state.GetChosenEntities();
                    if (choices == null || chosen == null || chosen.Count != 1 || chosen.Count < choices.CountMin || chosen.Count > choices.CountMax)
                    {
                        return;
                    }
                    var picked = new List<int> { chosen[0].GetEntityId() };
                    MacAddOns.Each("OnChoiceMade", x => x.OnChoiceMade(choices, state.GetFriendlyPlayerId(), picked, "sent"));
                });
                return false;
            });
            // GameState.ProcessEntitiesChosen, first thing
            Hooks.Prefix("addon-choices-processed", (i, a) =>
            {
                Guard("choices processed", () =>
                {
                    if (i is GameState state && a[0] is Network.EntitiesChosen chosen && !AccessibleGameplayUtils.IsAwayFromOwnBoardIn2v2())
                    {
                        var choices = state.GetEntityChoices(chosen.PlayerId);
                        MacAddOns.Each("OnChoiceMade", x => x.OnChoiceMade(choices, chosen.PlayerId, chosen.Entities, "processed"));
                    }
                });
                return false;
            });
            // ChatMgr.OnWhisper: whispers received (deck sharing)
            Hooks.Postfix("addon-whisper", (i, a, r) => Guard("whisper", () =>
            {
                if (a[0] is BnetWhisper whisper && i.Field<bool>("m_isChatFeatureEnabled"))
                {
                    MacAddOns.Each("OnWhisper", x => x.OnWhisper(whisper));
                }
            }));
        }
    }
}
