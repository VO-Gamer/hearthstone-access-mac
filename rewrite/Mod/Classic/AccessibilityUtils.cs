using Assets;
using Hearthstone.UI;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Accessibility
{
    public class AccessibilityUtils
    {
        private static bool s_logEnabled = HearthstoneAccessConstants.DEV_MODE;

        private static bool s_cheatAllowPvP;

        public static void DisableLogs()
        {
            s_logEnabled = false;
        }

        public static void LogDebug(string text)
        {
            try
            {
                if (!s_logEnabled)
                {
                    return;
                }

                // Mac port: the step-by-step "DBG" lines and stack traces filled the 10 MB log within minutes, so
                // anything later in a match was never recorded. They're only written when the file
                // Accessibility/macos-verbose-log.txt exists in the Hearthstone folder.
                if (!VerboseLogging && text != null &&
                    (text.StartsWith("DBG") || text.Contains("System.Environment.get_StackTrace")))
                {
                    return;
                }

                AccLog.Print(text);
            }
            catch (Exception e)
            {
                LogFatalError(e);
            }
        }

        private static bool? s_verboseLogging;

        private static bool VerboseLogging
        {
            get
            {
                if (s_verboseLogging == null)
                {
                    try
                    {
                        s_verboseLogging = System.IO.File.Exists(System.IO.Path.Combine(MacSpeech.GetHearthstoneRoot(), "Accessibility", "macos-verbose-log.txt"));
                    }
                    catch (Exception)
                    {
                        s_verboseLogging = false;
                    }
                }
                return s_verboseLogging.Value;
            }
        }

        public static void LogDebugText(string text)
        {
            try
            {
                if (!s_logEnabled)
                {
                    return;
                }

                AccLog.Print(text);
            }
            catch (Exception e)
            {
                LogFatalError(e);
            }
        }

        public static void DebugLoggingToggle() {
            s_logEnabled=!s_logEnabled;
        }

        public static bool GetDebugLoggingState() {
            return s_logEnabled;
        }

        public static string CurateText(string text)
        {
            if (text == null || text.Length == 0)
            {
                return "";
            }

            try
            {
                LogDebugText($"CT Before: {text}");
                text = text.Trim();
                text = FixWeirdText(text);
                text = HandleNewLines(text);
                text = HandleSequentialBolds(text);
                text = RemoveHTMLTags(text);
                text = RemoveLooseFormattingTags(text);
                text = RemoveReadOnlyCharacters(text);
                text = RemoveAttackHealthParenthesisText(text);
                text = FixForwardSlashes(text);
                text = CapitalizeSentences(text);
                text = RemoveUnderscores(text);
                text = CollapsePeriods(text);
                text = NormalizeSpaces(text);
                text = text.Replace(" ,", ","); // Rewrite fix: a minion with no keywords in "You face..." left "227 284 , Golden..."
                text = text.Trim();
                //text = ExpandPlusSigns(text); // Not sure due to localization
                //text = ConvertNumbersToWrittenNumbers(text); // Bad idea as it breaks localization

                if (text.Length == 0)
                {
                    return text;
                }

                text = AddPeriodIfNeeded(text);

                LogDebugText($"CT After: {text}");

                return text;
            }
            catch (Exception e)
            {
                LogFatalError(e);
                return "";
            }
        }

        internal static bool CanSeeShop()
        {
            return true; // not needed ATM
            // return ShopUtils.GetVirtualCurrencyMode() != VirtualCurrencyMode.China;
        }

        internal static bool CanPlayPvP()
        {
            // The release of 25.0.0.158725 broke this. No-op untill Death knight is available.
            return true;
            /*
            if (s_cheatAllowPvP)
            {
            return true;
            }

            return AchieveManager.Get().HasUnlockedFeature(Achieve.Unlocks.VANILLA_HEROES);
            */
        }

        // Friendly brawl challenges: not for Heroic Brawl (build 54's rule, kept for the friends list)
        internal static bool CanChallengeToTavernBrawl()
        {
            TavernBrawlMission currentMission = TavernBrawlManager.Get().GetMission(PegasusShared.BrawlType.BRAWL_TYPE_TAVERN_BRAWL);
            return currentMission?.brawlMode != PegasusShared.TavernBrawlMode.TB_MODE_HEROIC;
        }

        internal static bool CanPlayTavernBrawl()
        {
            // Rewrite (22 November 2026): Heroic Brawl is supported now (its sign-up screen is AccessibleTavernBrawlStore);
            // build 54 refused it here
            return true;
        }

        public static void PrintStackTrace()
        {
            if (s_logEnabled)
            {
                LogDebug("Printing stack trace");
                LogDebug($"Time.frameCount: {Time.frameCount}");
                LogDebug(Environment.StackTrace);
            }
        }

        private static string CapitalizeSentences(string text)
        {
            var sb = new StringBuilder(text.Length);

            bool newSentence = true;

            for (int i = 0; i < text.Length; i++)
            {
                if (newSentence && char.IsLetterOrDigit(text[i]))
                {
                    sb.Append(char.ToUpper(text[i]));
                    newSentence = false;
                }
                else
                {
                    sb.Append(text[i]);
                }

                if (IsSentenceEndingCharacter(text[i]))
                {
                    newSentence = true;
                }
            }

            return sb.ToString();
        }

        private static bool IsSentenceEndingCharacter(char c)
        {
            return LocalizationUtils.GetSentenceEndingCharacters().IndexOf(c) >= 0;
        }

        private static string CollapsePeriods(string text)
        {
            var period = LocalizationUtils.GetPeriod();

            if (period.Equals(""))
            {
                // e.g. thTH doesn't have periods
                return text;
            }

            var threePeriods = $"{period}{period}{period}";
            var twoPeriods = $"{period}{period}"; // Whatever

            return text.Replace(threePeriods, period).Replace(twoPeriods, period); // . reads better than ... (.. reads dot/dot so needs to be removed)
        }

        private static string RemoveUnderscores(string text)
        {
            return text.Replace("_", " ");
        }

        private static string NormalizeSpaces(string text)
        {
            var sb = new StringBuilder();
            bool ws = false;

            foreach (var c in text)
            {
                if (c == ' ')
                {
                    if (!ws)
                    {
                        sb.Append(c);
                    }

                    ws = true;
                }
                else
                {
                    ws = false;
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }

        private static string AddPeriodIfNeeded(string text)
        {
            if (text.Length == 0)
            {
                return text;
            }

            var sentenceEndingCharacters = LocalizationUtils.GetSentenceEndingCharacters();
            var lastChar = text[text.Length - 1];

            LogDebug($"AddPeriodIfNeeded({text}) ; lastChar={lastChar}");

            if (sentenceEndingCharacters.IndexOf(lastChar) >= 0 || text.EndsWith(".\"") || text.EndsWith(":")) // Edge cases in a lot of languages
            {
                return text;
            }

            return text + LocalizationUtils.GetPeriod();
        }

        private static Regex s_attackAndHealthParenthesisRegex = new Regex(@"(.*)(\(\+\d Attack\/\+\d Health\))(.*)"); // TODO: Think if we want to bother with this

        private static string RemoveAttackHealthParenthesisText(string text)
        {
            var match = s_attackAndHealthParenthesisRegex.Match(text);

            if (match.Success)
            {
                return text.Replace(match.Groups[2].Value, "");
            }
            else
            {
                return text;
            }
        }

        private static string FixForwardSlashes(string text)
        {
            return text.Replace("/", " ");
        }

        private static string FixWeirdText(string text)
        {
            return text.Replace("HIMSELF", "himself") // Injured Blademaster
                .Replace("ALL", "all") // Various cards
                .Replace("LOT", "lot") // Deck recipe - you're missing a LOT of cards
                .Replace(" [DNT]", "").Replace("[DNT]", ""); // Rewrite fix: internal "do not translate" names (Battlegrounds' Secret Deity [DNT])
        }

        private static Regex s_boldLinesRegex = new Regex("^<b>.*</b>$");

        private static string HandleNewLines(string text)
        {
            // e.g. Battlecry on a single line and then something else below / Passive on a single line, etc.
            var lines = text.Split('\n');
            var sb = new StringBuilder();

            for (var i = 0; i < lines.Length - 1; i++) // Last line doesn't matter
            {
                var line = lines[i];

                if (s_boldLinesRegex.Match(line).Success)
                {
                    sb.Append($"{line}{LocalizationUtils.GetPeriod()} ");
                }
                else
                {
                    sb.Append($"{line} ");
                }
            }

            sb.Append(lines[lines.Length - 1]);

            return sb.ToString();
        }

        private static Regex s_htmlTagsRegex = new Regex("<[^>]*>");

        private static string RemoveHTMLTags(string text)
        {
            return s_htmlTagsRegex.Replace(text, "");
        }

        private static string HandleSequentialBolds(string text)
        {
            return text.Replace("</b> <b>", $"</b>{LocalizationUtils.GetPeriod()} <b>");
        }

        private static string RemoveLooseFormattingTags(string text)
        {
            return text.Replace("[X]", "")
                .Replace("[x]", "");
        }

        private static string RemoveReadOnlyCharacters(string text)
        {
            return text.Replace("*", "");
        }

        internal static void ReadTooltip(AccessibleComponent reader)
        {
            foreach (var tooltip in TooltipPanelManager.Get()?.GetTooltipPanels())
            {
                if (tooltip.isActiveAndEnabled)
                {
                    AccessibilityMgr.Output(reader, tooltip.m_name.Text);
                    AccessibilityMgr.Output(reader, tooltip.m_body.Text);
                }
            }

            if (TutorialKeywordManager.Get()?.GetPanels() != null)
            {
                foreach (var tooltip in TutorialKeywordManager.Get().GetPanels())
                {
                    AccessibilityMgr.Output(reader, tooltip.m_name.Text);
                    AccessibilityMgr.Output(reader, tooltip.m_body.Text);
                }
            }
        }

        // One log line each (the rewrite's log counts repeats of the same error)
        internal static void LogFatalError(Exception e)
        {
            HearthstoneAccess.ModLog.Error("FATAL ERROR - UNCAUGHT EXCEPTION: " + e);
        }

        internal static void LogFatalError(String message)
        {
            HearthstoneAccess.ModLog.Error($"FATAL ERROR - {message}" + Environment.NewLine + Environment.StackTrace);
        }

        internal static void GoBackToHub()
        {
            Navigation.Clear();
            SceneMgr.Get().SetNextMode(SceneMgr.Mode.HUB);
        }

        internal static void CenterScrollbarAroundObject(UIBScrollable scrollbar, GameObject gameObject)
        {
            scrollbar.CenterObjectInView(gameObject, 0f, null, iTween.EaseType.linear, 0f);
        }

        internal static void ProcessQueue(Queue<Action> queuedActions)
        {
            while (queuedActions.Count > 0)
            {
                queuedActions.Dequeue()();
            }
        }

        #region Debugging

        public static void DebugGameObject(GameObject go)
        {
            if (!s_logEnabled)
            {
                return;
            }
            LogDebug($"Debugging GameObject");
            LogDebug($"name: {GetObjectNameWithComponents(go)}");

            LogDebug($"childCount: {go.transform.childCount}");
            DebugChildren(go, 1);
        }

        internal static void DebugGameObjectInHierarchy(GameObject go)
        {
            if (!s_logEnabled)
            {
                return;
            }
            LogDebug($"Debugging GameObject in hierarchy");
            LogDebug($"name: {GetObjectNameWithComponents(go)}");

            DebugParent(go, 1);
        }

        internal static bool IsInPvPGame()
        {
            if (SceneMgr.Get().GetMode() != SceneMgr.Mode.GAMEPLAY)
            {
                return false;
            }

            var gameType = GameMgr.Get()?.GetGameType();

            switch (gameType)
            {
                case PegasusShared.GameType.GT_VS_FRIEND:
                case PegasusShared.GameType.GT_ARENA:
                case PegasusShared.GameType.GT_RANKED:
                case PegasusShared.GameType.GT_CASUAL:
                case PegasusShared.GameType.GT_TAVERNBRAWL:
                case PegasusShared.GameType.GT_BATTLEGROUNDS:
                case PegasusShared.GameType.GT_BATTLEGROUNDS_FRIENDLY:
                case PegasusShared.GameType.GT_PVPDR:
                case PegasusShared.GameType.GT_PVPDR_PAID:
                case PegasusShared.GameType.GT_BATTLEGROUNDS_DUO:
                case PegasusShared.GameType.GT_BATTLEGROUNDS_DUO_FRIENDLY:
                case PegasusShared.GameType.GT_UNDERGROUND_ARENA:
                    return true;
                default:
                    return false;
            }
        }

        private static string GetObjectNameWithComponents(GameObject go)
        {
            var sb = new StringBuilder();

            sb.Append(go.name);

            var components = go.GetComponents(typeof(Component));

            if (components.Length > 0)
            {
                sb.Append(" (");
                for (int i = 0; i < components.Length; i++)
                {
                    if (i > 0)
                    {
                        sb.Append(", ");
                    }
                    sb.Append(components[i].GetType());
                }
                sb.Append(")");
            }

            return sb.ToString();
        }

        private static void DebugChildren(GameObject go, int depth)
        {
            for (int i = 0; i < go.transform.childCount; i++)
            {
                var child = go.transform.GetChild(i).gameObject;
                var indent = new string('-', depth * 3);
                LogDebug($"{indent} {GetObjectNameWithComponents(child)}");

                DebugChildren(child, depth + 1);
            }
        }

        private static void DebugParent(GameObject go, int depth)
        {
            if (go.transform.parent == null)
            {
                return;
            }

            var parent = go.transform.parent.gameObject;
            var indent = new string('+', depth * 3);
            LogDebug($"{indent} {GetObjectNameWithComponents(parent)}");

            DebugParent(parent, depth + 1);
        }

        internal static void OutputTimerIfNecessary(int curSeconds, int prevSeconds)
        {
            if (curSeconds < prevSeconds && curSeconds == 10) // was 15 and 5 but some players complained
            {
                OutputSecondsRemaining(curSeconds);
            }
        }

        internal static void OutputSecondsRemaining(int seconds)
        {
            AccessibilityMgr.OutputNotification(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_N_SECONDS_REMAINING, seconds));
        }

        internal static void Cheat_SetPvPOverride(bool val)
        {
            s_cheatAllowPvP = val;
        }

        #endregion
    }
}
