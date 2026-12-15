using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // Darkmoon Faire Treasures (the game's "Lucky Draw"): 10 prizes, one per roll, no duplicates. The first roll is
    // free, later ones cost more and more Runestones. This reads the prizes, which ones you own, the odds, the cost
    // of the next roll, and rolls.
    class AccessibleLuckyDraw : AccessibleScreen
    {
        private static readonly AccessibleLuckyDraw s_instance = new AccessibleLuckyDraw();

        private LuckyDrawWidget m_widget;
        private AccessibleMenu m_menu;
        private AccessibleMenu m_treasuresMenu;
        private bool m_choosingTreasure;
        private bool m_rolling;
        private float m_rollStarted;

        internal static AccessibleLuckyDraw Get()
        {
            return s_instance;
        }

        // From the main menu: the treasures that are running now
        private static List<LuckyDrawBoxState> s_lastOpenTreasures = new List<LuckyDrawBoxState>();

        internal static List<LuckyDrawBoxState> GetOpenTreasures()
        {
            var ret = new List<LuckyDrawBoxState>();
            try
            {
                var manager = LuckyDrawManager.Get();
                if (manager == null)
                {
                    return ret;
                }
                // The game may be updating the treasures right now: work on a copy
                var states = new List<LuckyDrawBoxState>(manager.ActiveBoxStates.Values);
                foreach (var state in states)
                {
                    if (state?.DataModel != null && manager.LuckyDrawEnabled(state.DataModel.BoxId))
                    {
                        ret.Add(state);
                    }
                }
                ret.Sort();
                s_lastOpenTreasures = ret;
            }
            catch (Exception e)
            {
                // Caught mid-update: the treasures from the last time are the best answer
                AccessibilityUtils.LogDebug($"AccessibleLuckyDraw.GetOpenTreasures: {e.Message}");
                return new List<LuckyDrawBoxState>(s_lastOpenTreasures);
            }
            return ret;
        }

        internal static void OpenFromHub(AccessibleComponent speaker)
        {
            var treasures = GetOpenTreasures();
            if (treasures.Count == 0)
            {
                AccessibilityMgr.Output(speaker, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_NONE", "There are no Darkmoon Faire Treasures right now"));
                return;
            }
            if (!Network.IsLoggedIn())
            {
                AccessibilityMgr.Output(speaker, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_OFFLINE", "You need to be online for Darkmoon Faire Treasures"));
                return;
            }
            DeepLinkManager.ExecuteDeepLink(new string[2] { "luckydraw", treasures[0].DataModel.BoxId.ToString() },
                                            DeepLinkManager.DeepLinkSource.IN_GAME_MESSAGE, 0);
        }

        // The game calls these

        internal void OnOpened(LuckyDrawWidget widget)
        {
            try
            {
                bool first = m_widget != widget;
                m_widget = widget;
                m_rolling = false;
                m_choosingTreasure = false;
                LuckyDrawManager.Get()?.MarkFtueAsSeen();
                BuildMenu();
                if (!first)
                {
                    // Another treasure was chosen: the screen is already this one
                    m_menu.StartReading();
                }
                AccessibilityMgr.SetScreen(this);
                if (first)
                {
                    var model = GetModel();
                    if (model != null && !string.IsNullOrEmpty(model.PopupDescription))
                    {
                        AccessibilityMgr.Output(this, model.PopupDescription);
                    }
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        internal void OnUpdated(LuckyDrawWidget widget)
        {
            if (widget != m_widget || m_rolling)
            {
                return;
            }
            try
            {
                int index = m_menu != null ? m_menu.GetIndex() : 0;
                BuildMenu(readName: false);
                m_menu.SetIndex(Math.Max(0, Math.Min(index, m_menu.GetNumItems() - 1)));
                m_menu.StartReading(false);
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogDebug($"AccessibleLuckyDraw.OnUpdated: {e}");
            }
        }

        internal void OnRollCancelled(LuckyDrawWidget widget)
        {
            if (widget != m_widget)
            {
                return;
            }
            m_rolling = false;
            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_NO_ROLL", "No roll"));
            OnUpdated(widget);
        }

        internal void OnRollDone(LuckyDrawWidget widget, bool success)
        {
            if (widget != m_widget)
            {
                return;
            }
            m_rolling = false;
            if (!success)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ROLL_FAILED", "The roll didn't go through"));
            }
            // On success the prize is shown (and read) by the game's reward screen; the list is read again after
            // it's dismissed, when the treasure updates
        }

        internal void OnClosed(LuckyDrawWidget widget)
        {
            if (widget == m_widget)
            {
                m_widget = null;
                m_menu = null;
            }
        }

        // The screen

        private LuckyDrawBoxState GetState()
        {
            var manager = LuckyDrawManager.Get();
            if (manager == null || LuckyDrawWidget.LuckyDrawID <= 0)
            {
                return null;
            }
            manager.ActiveBoxStates.TryGetValue(LuckyDrawWidget.LuckyDrawID, out var state);
            return state;
        }

        private LuckyDrawDataModel GetModel()
        {
            return GetState()?.DataModel;
        }

        private void BuildMenu(bool readName = true)
        {
            var model = GetModel();
            string title = GameStrings.Get("GLUE_LUCKY_DRAW_TITLE");
            if (model != null && !string.IsNullOrEmpty(model.Name))
            {
                title = $"{title}: {model.Name}";
            }
            m_menu = new AccessibleMenu(this, title, Close);
            if (model == null)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_GLOBAL_LOADING", "Loading"), () => OnUpdated(m_widget));
                return;
            }

            m_menu.AddOption(() => DescribeRoll(), Roll);
            m_menu.AddOption(() => DescribeProgress(), () => AccessibilityMgr.Output(this, DescribeProgress()));

            var weights = GetWeights(model);
            int totalWeight = 0;
            for (int i = 0; i < model.Rewards.Count; i++)
            {
                if (!IsOwned(model.Rewards[i]))
                {
                    totalWeight += weights[i];
                }
            }
            for (int i = 0; i < model.Rewards.Count; i++)
            {
                var reward = model.Rewards[i];
                int weight = weights[i];
                string text = DescribeReward(reward, weight, totalWeight);
                m_menu.AddOption(text, () => ReadRewardDetails(reward, weight, totalWeight));
            }

            var others = GetOpenTreasures();
            if (others.Count > 1)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_OTHER_TREASURES", "Other treasures"), ChooseTreasure);
            }
            m_menu.AddOption(GameStrings.Get("GLOBAL_BACK"), Close);
        }

        private static bool IsOwned(LuckyDrawRewardDataModel reward)
        {
            return reward.IsAcknowledged || reward.IsPurchased || reward.Status == LuckyDrawStatus.OWNED;
        }

        private static List<int> GetWeights(LuckyDrawDataModel model)
        {
            var ret = new List<int>();
            List<LuckyDrawRewardsDbfRecord> records = null;
            try
            {
                records = GameDbf.GetIndex().GetLuckyDrawRewards(model.BoxId);
            }
            catch (Exception)
            {
            }
            for (int i = 0; i < model.Rewards.Count; i++)
            {
                ret.Add(records != null && i < records.Count ? records[i].Weight : 0);
            }
            return ret;
        }

        private static string StyleName(LuckyDrawRewardDataModel reward)
        {
            switch (reward.Style)
            {
                case LuckyDrawStyle.CHASE:
                    return Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_TOP_PRIZE", "top prize");
                case LuckyDrawStyle.SECONDARY:
                    return Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_RARE_PRIZE", "rare prize");
                default:
                    return "";
            }
        }

        private string DescribeReward(LuckyDrawRewardDataModel reward, int weight, int totalWeight)
        {
            var parts = new List<string> { reward.Name };
            string style = StyleName(reward);
            if (style != "")
            {
                parts.Add(style);
            }
            if (IsOwned(reward))
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_OWNED", "owned"));
            }
            else if (totalWeight > 0 && weight > 0)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_CHANCE", "{0} chance", FormatChance(weight * 100f / totalWeight)));
            }
            return string.Join(", ", parts);
        }

        private static string FormatChance(float percent)
        {
            if (percent >= 10f)
            {
                return $"{Mathf.RoundToInt(percent)}%";
            }
            if (percent >= 1f)
            {
                return $"{percent:0.#}%";
            }
            return $"{percent:0.##}%";
        }

        private void ReadRewardDetails(LuckyDrawRewardDataModel reward, int weight, int totalWeight)
        {
            var lines = new List<string> { DescribeReward(reward, weight, totalWeight) };
            if (!string.IsNullOrEmpty(reward.Description))
            {
                lines.Add(reward.Description);
            }
            if (!string.IsNullOrEmpty(reward.PreviewTextOverride))
            {
                lines.Add(reward.PreviewTextOverride);
            }
            AccessibilityMgr.Output(this, string.Join(". ", lines));
        }

        private string DescribeProgress()
        {
            var model = GetModel();
            if (model == null)
            {
                return "";
            }
            int owned = model.Rewards.Count(IsOwned);
            string text = Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_PRIZES_OWNED", "You have {0} of {1} prizes", owned, model.Rewards.Count);
            try
            {
                var left = LuckyDrawManager.Get().GetTimeRemainingForLuckyDraw(model.BoxId);
                if (left.TotalSeconds > 0)
                {
                    text += ", " + DescribeTimeLeft(left);
                }
                else if (model.IsInGracePeriod)
                {
                    text = Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ENDED", "{0}, ended: last chance to roll before you leave this screen", text);
                }
            }
            catch (Exception)
            {
            }
            return text;
        }

        private static string DescribeTimeLeft(TimeSpan left)
        {
            if (left.TotalDays >= 2)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ENDS_IN_DAYS", "ends in {0} days", (int)left.TotalDays);
            }
            if (left.TotalHours >= 2)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ENDS_IN_HOURS", "ends in {0} hours", (int)left.TotalHours);
            }
            int minutes = Math.Max(1, (int)left.TotalMinutes);
            return Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ENDS_IN_MINUTES", "ends in {0} |4(minute,minutes)", minutes);
        }

        private PriceDataModel GetNextPrice()
        {
            var product = GetState()?.NextPullLicense?.LicenseProduct;
            return product?.Prices?.FirstOrDefault();
        }

        private string DescribeRoll()
        {
            var model = GetModel();
            if (model == null)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ROLL", "Roll");
            }
            if (model.IsAllRewardsOwned || model.Rewards.All(IsOwned))
            {
                return Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ROLL_EVERY_PRIZE", "Roll: you have every prize");
            }
            if (m_rolling)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ROLL_ROLLING", "Roll: rolling");
            }
            var price = GetNextPrice();
            if (price == null || !LuckyDrawManager.Get().HasValidNextPullProduct(model.BoxId))
            {
                return Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ROLL_NOT_AVAILABLE", "Roll: not available right now");
            }
            int cost = Mathf.RoundToInt(price.Amount);
            if (cost <= 0)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ROLL_FREE", "Roll for free");
            }
            if (!IsRunestones(price))
            {
                return Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ROLL_PAID_IN_SHOP", "Roll: paid in the shop, not here");
            }
            long balance = AccessibleShopUtils.GetRunestoneBalance();
            return balance < cost ? Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ROLL_COST_NOT_ENOUGH", "Roll for {0} Runestones: you have {1}, not enough", cost, balance)
                                  : Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ROLL_COST", "Roll for {0} Runestones (you have {1})", cost, balance);
        }

        private static bool IsRunestones(PriceDataModel price)
        {
            return price.Currency == CurrencyType.ROW_RUNESTONES || price.Currency == CurrencyType.CN_RUNESTONES;
        }

        // A roll the game dropped without telling us (for example when it opened another screen) mustn't leave the
        // list stuck on "rolling"
        private void CheckRollFinished()
        {
            if (m_rolling && m_widget != null && !m_widget.AccessibleIsRolling() && Time.realtimeSinceStartup - m_rollStarted > 3f)
            {
                m_rolling = false;
            }
        }

        private void Roll()
        {
            var model = GetModel();
            if (m_widget == null || model == null)
            {
                return;
            }
            if (m_rolling || m_widget.AccessibleIsRolling())
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ALREADY_ROLLING", "Already rolling"));
                return;
            }
            if (model.IsAllRewardsOwned || model.Rewards.All(IsOwned))
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_EVERY_PRIZE", "You have every prize in this treasure"));
                return;
            }
            if (!LuckyDrawManager.Get().HasValidNextPullProduct(model.BoxId))
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_CANT_ROLL", "You can't roll right now"));
                return;
            }
            var price = GetNextPrice();
            if (price == null)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_CANT_ROLL", "You can't roll right now"));
                return;
            }
            int cost = Mathf.RoundToInt(price.Amount);
            if (cost > 0)
            {
                if (!IsRunestones(price))
                {
                    // Anything but Runestones would be a purchase with real money: leave that to the shop
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_NOT_RUNESTONES", "This roll isn't paid with Runestones, so it can't be rolled from here"));
                    return;
                }
                long balance = AccessibleShopUtils.GetRunestoneBalance();
                if (balance < cost)
                {
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_NEED_RUNESTONES", "You need {0} Runestones to roll and you have {1}", cost, balance));
                    return;
                }
            }
            if (!m_widget.AccessibleCanRoll())
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_STILL_LOADING", "Still loading, try again in a moment"));
                return;
            }
            m_rolling = true;
            m_rollStarted = Time.realtimeSinceStartup;
            // A paid roll asks to confirm first (or offers Runestones if you don't have enough); those screens read
            // themselves, so "Rolling" there came before you'd agreed to anything (11 December 2026, player's log)
            if (cost <= 0)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_ROLLING", "Rolling"));
            }
            m_widget.AccessibleRoll();
        }

        private void ChooseTreasure()
        {
            m_treasuresMenu = new AccessibleMenu(this, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_TREASURES", "Darkmoon Faire Treasures"), () => { m_choosingTreasure = false; m_menu?.StartReading(); });
            foreach (var state in GetOpenTreasures())
            {
                int boxId = state.DataModel.BoxId;
                int owned = state.DataModel.Rewards.Count(IsOwned);
                string name = Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_TREASURE_OWNED", "{0}, {1} of {2} owned", state.DataModel.Name, owned, state.DataModel.Rewards.Count);
                if (boxId == LuckyDrawWidget.LuckyDrawID)
                {
                    name = Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_TREASURE_SHOWING", "{0}, showing", name);
                }
                m_treasuresMenu.AddOption(name, () =>
                {
                    m_choosingTreasure = false;
                    if (boxId == LuckyDrawWidget.LuckyDrawID)
                    {
                        m_menu?.StartReading();
                    }
                    else
                    {
                        AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_LOADING_TREASURE", "Loading {0}", state.DataModel.Name));
                        m_widget?.AccessibleShowTreasure(boxId);
                    }
                });
            }
            m_choosingTreasure = true;
            m_treasuresMenu.StartReading();
        }

        private void Close()
        {
            if (m_rolling)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_DARKMOON_WAIT_FOR_ROLL", "Wait for the roll to finish"));
                return;
            }
            m_widget?.AccessibleClose();
        }

        public void HandleInput()
        {
            CheckRollFinished();
            if (m_choosingTreasure)
            {
                m_treasuresMenu?.HandleAccessibleInput();
            }
            else
            {
                m_menu?.HandleAccessibleInput();
            }
        }

        public string GetHelp()
        {
            return m_choosingTreasure ? m_treasuresMenu?.GetHelp() : m_menu?.GetHelp();
        }

        public void OnGainedFocus()
        {
            if (m_choosingTreasure)
            {
                m_treasuresMenu?.StartReading();
            }
            else
            {
                m_menu?.StartReading();
            }
        }
    }
}
