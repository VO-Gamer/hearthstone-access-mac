using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;

namespace HearthstoneAccess.Tests
{
    // A tiny test runner (no test framework needed): dotnet run in this folder. Exit code = number of failures.
    internal static class Program
    {
        private static int s_failed;
        private static int s_passed;

        private static int Main()
        {
            Run("plural rules", PluralRules);
            Run("catalog and overrides", CatalogAndOverrides);
            Run("menu navigation and edges", MenuNavigation);
            Run("cursor restored by identity", CursorRestore);
            Run("zone navigation and line reading", ZoneNavigation);
            Run("detail cursor stays valid after refresh", DetailCursorAfterRefresh);
            Run("tab finds next actionable row", TabActionable);
            Run("unavailable reason on enter", UnavailableOnEnter);
            Run("availability check failure blocks activation", FailedAvailabilityCheck);
            Run("screen framework: build 54's menus say nothing past either end", ClassicEdges);
            Run("screen framework: Backspace, Space and hotkeys", ClassicKeys);
            Run("screen framework: a row's action when the cursor lands on it", FocusActions);
            Run("screen framework: group names, empty groups, detail", GroupNamesAndDetail);
            Run("popup data: comparing the old and the data words", PopupWordsCompare);
            Run("popup data: the alert popup's words from its data", AlertWordsFromData);
            Run("popup data: texts on screen and in the data, in any order", PopupTextsOverlap);
            Run("popup data: the phrase table says titles and texts only", PhraseTableWords);
            Run("shadow narration: sentences compared in any order, repeats counted", NarrationSentences);
            Run("pending action outcomes", PendingOutcomes);
            Run("pending action survives a thrown check", PendingCheckError);
            Run("narrator: turn change", NarratorTurn);
            Run("narrator: play, damage, death", NarratorPlayDamageDeath);
            Run("narrator: draws hide opponent cards", NarratorDraws);
            Run("narrator: grouped effects", NarratorGrouped);
            Run("narrator: attack", NarratorAttack);
            Run("narrator: first turn after mulligan", NarratorAfterMulligan);
            Run("narrator: one hidden card added says was", NarratorOneAdded);
            Run("match snapshot invalidates after player-facing changes", SnapshotRegression.Verify);
            Run("popup reader: object name words", PopupObjectNames);
            Run("log privacy: names, BattleTags and the home folder", LogPrivacyText);
            Run("log report: only lines written with names left out", LogReportEntries);
            Run("install check: an update that didn't finish", InstallCheck);
            Run("drop aim: the ends of the board, inside the edge", DropAimEnds);
            Run("mercenaries ability choice: where it opens, Shift+Tab", AbilityChoiceOpens);
            Console.WriteLine($"{s_passed} passed, {s_failed} failed");
            return s_failed;
        }

        // A tester couldn't play minions until they changed the screen resolution (8 December 2026): "at the right" and
        // "at the left" aim halfway between the outermost minion and the zone's edge, never at the edge itself
        private static void DropAimEnds()
        {
            var board = new[] { -3f, 0f, 3f };
            Eq(6.5f, DropAim.EndX(0f, 10f, board, right: true), "right: halfway from the rightmost minion to the edge");
            Eq(-6.5f, DropAim.EndX(0f, -10f, board, right: false), "left: halfway from the leftmost minion to the edge");
            Eq(5f, DropAim.EndX(0f, 10f, new float[0], right: true), "no other minions: halfway from the middle");
            Eq(6.5f, DropAim.EndX(0f, 10f, new[] { 3f, 12f }, right: true), "a minion at or past the edge (still moving) doesn't count");
            Eq(7.5f, DropAim.EndX(2f, 12f, new[] { 1f, 3f }, right: true), "a zone away from the world's middle");
            var nearEdge = DropAim.EndX(0f, 10f, new[] { 9.5f }, right: true);
            Eq(true, nearEdge > 9.5f && nearEdge < 10f, "past the outermost minion and inside the edge");
        }

        // Mercenaries battles, a mercenary's open abilities as a choice like a Discover (9 December 2026)
        private static void AbilityChoiceOpens()
        {
            var tray = new[] { 11, 12, 13 };
            Eq(0, AbilityChoice.OpenAt(tray, new[] { true, true, false }, 0, 0), "the first ready ability");
            Eq(1, AbilityChoice.OpenAt(tray, new[] { false, true, true }, 0, 0), "past one on cooldown");
            Eq(1, AbilityChoice.OpenAt(tray, new[] { false, false, false }, 12, 0), "the chosen ability (none ready then)");
            Eq(2, AbilityChoice.OpenAt(tray, new[] { true, true, true }, 0, 13), "the one you were on (backing out of a target)");
            Eq(2, AbilityChoice.OpenAt(tray, new[] { true, true, true }, 13, 12), "the first preferred one");
            Eq(1, AbilityChoice.OpenAt(tray, new[] { true, true, true }, 99, 12), "the second when the first isn't in the tray");
            Eq(0, AbilityChoice.OpenAt(tray, new[] { false, false, false }, 0, 0), "none ready: the first");
            Eq(0, AbilityChoice.OpenAt(new[] { 0, 0 }, new[] { false, false }, 0, 0), "abilities not known yet: the first");
            Eq(-1, AbilityChoice.OpenAt(new int[0], new bool[0], 0, 0), "an empty tray");
            Eq(2, AbilityChoice.PreviousReady(new[] { true, true, true }, 0), "Shift+Tab from the first goes round to the last");
            Eq(0, AbilityChoice.PreviousReady(new[] { true, false, true }, 2), "Shift+Tab skips one on cooldown");
            Eq(1, AbilityChoice.PreviousReady(new[] { false, true, false }, 1), "the only ready one: itself");
            Eq(1, AbilityChoice.PreviousReady(new[] { false, false, false }, 1), "none ready: the one you're on");
            Eq(0, AbilityChoice.PreviousReady(new[] { false, false }, -1), "none ready, not on one: the first");
            Eq(-1, AbilityChoice.PreviousReady(new bool[0], 0), "an empty tray");
        }

        // A tester's game kept the game file an earlier version prepared while the mod's own file was 0.3.2 (7 December
        // 2026): InstallState tells that apart from a finished update and from Battle.net's original
        private static void InstallCheck()
        {
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hsa-install-check-" + Guid.NewGuid().ToString("N"));
            var acc = System.IO.Path.Combine(root, "Accessibility");
            var mod = System.IO.Path.Combine(acc, "mod");
            System.IO.Directory.CreateDirectory(mod);
            try
            {
                var game = System.IO.Path.Combine(root, "Assembly-CSharp.dll");
                var older = System.IO.Path.Combine(root, "older.dll");
                var original = System.IO.Path.Combine(root, "original.dll");
                System.IO.File.WriteAllText(game, "the game file prepared for 0.3.3");
                System.IO.File.WriteAllText(older, "the game file prepared for 0.2.3");
                System.IO.File.WriteAllText(original, "Blizzard's own game file");
                string Sum(string path) => InstallState.Md5(path);
                void Write(string name, string text) => System.IO.File.WriteAllText(System.IO.Path.Combine(mod, name), text);

                Eq(null, InstallState.UnfinishedUpdate(acc, game, "Rewrite 0.3.3"), "nothing installed yet");
                Write("installed-from.txt", "Hearthstone Access Rewrite 0.2.3\n");
                Eq("Rewrite 0.2.3", InstallState.UnfinishedUpdate(acc, game, "Rewrite 0.3.3"), "prepared by an older version");
                Write("installed-from.txt", "Hearthstone Access Rewrite 0.2.14\n");
                Eq("Rewrite 0.2.14", InstallState.UnfinishedUpdate(acc, game, "Rewrite 0.3.3"), "0.2.14 is older than 0.3.3");
                Write("installed-from.txt", "﻿Hearthstone Access Rewrite 0.3.3\r\n");
                Write("Assembly-CSharp.dll.md5", Sum(game) + "\n");
                Write("previous-mods.txt", Sum(older) + "\n");
                Eq(null, InstallState.UnfinishedUpdate(acc, game, "Rewrite 0.3.3"), "the prepared file is in the game (Windows byte-order mark)");
                Eq("", InstallState.UnfinishedUpdate(acc, older, "Rewrite 0.3.3"), "an older prepared file is still in the game");
                Eq(null, InstallState.UnfinishedUpdate(acc, original, "Rewrite 0.3.3"), "Battle.net's original (the helper's job)");
                Write("previous-mods.txt", Sum(older).ToUpperInvariant() + "\n" + Sum(game) + "\n");
                Eq("", InstallState.UnfinishedUpdate(acc, older, "Rewrite 0.3.3"), "checksums in either case");
                Eq(null, InstallState.UnfinishedUpdate(acc, game, "Rewrite 0.3.3"), "the same version installed again");
                Write("installed-from.txt", "Hearthstone Access Rewrite 0.3.4\n");
                Eq(null, InstallState.UnfinishedUpdate(acc, game, "Rewrite 0.3.3"), "a newer prepared file (a test build)");
                Write("installed-from.txt", "Hearthstone Access build 54\n");
                Eq(null, InstallState.UnfinishedUpdate(acc, game, "Rewrite 0.3.3"), "no version in the label");
                Eq(new Version(0, 3, 10), InstallState.VersionIn("Rewrite 0.3.10"));
                Eq(true, InstallState.VersionIn("Rewrite 0.3.9") < InstallState.VersionIn("Rewrite 0.3.10"), "0.3.9 before 0.3.10");
            }
            finally
            {
                System.IO.Directory.Delete(root, true);
            }
        }

        private static void Run(string name, Action test)
        {
            Text.SetCatalog(new Dictionary<string, string>());
            Text.Override = null;
            Text.Formatter = null;
            try
            {
                test();
                s_passed++;
                Console.WriteLine("ok   " + name);
            }
            catch (Exception e)
            {
                s_failed++;
                Console.WriteLine("FAIL " + name + ": " + e.Message);
            }
        }

        private static void Eq<T>(T expected, T actual, string what = "")
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception($"{what} expected <{expected}> got <{actual}>");
            }
        }

        private static void Has(List<string> said, string text)
        {
            if (!said.Contains(text))
            {
                throw new Exception($"expected \"{text}\" in [{string.Join(" | ", said)}]");
            }
        }

        // ---------- log privacy (the log can be sent to GitHub) ----------

        private static void LogPrivacyText()
        {
            var index = LogText.Index(new Dictionary<string, string>
            {
                { "Ann", "[friend]" }, { "Ann Lee", "[friend]" }, { "Bob", "[player]" }, { "hello there", "[chat message]" },
            });
            Eq("[friend] 1 of 29.", LogText.ReplaceNames("Ann Lee 1 of 29.", index), "a full name, not just its first word");
            Eq("Offline ; [friend] 2 of 29.", LogText.ReplaceNames("Offline ; Ann 2 of 29.", index));
            Eq("[player] has begun spectating you.", LogText.ReplaceNames("Bob has begun spectating you.", index));
            Eq("Bobcat and Annoy stay", LogText.ReplaceNames("Bobcat and Annoy stay", index), "names inside other words");
            Eq("From [player]: [chat message].", LogText.ReplaceNames("From Bob: hello there.", index));
            // Audit fix (9 December 2026): names in Chinese, Japanese and Korean text, where no space separates them
            var cjk = LogText.Index(new Dictionary<string, string> { { "Bob", "[player]" }, { "철수", "[friend]" }, { "太郎", "[player]" } });
            Eq("[player]上线了。", LogText.ReplaceNames("Bob上线了。", cjk), "a Latin name before Chinese text");
            Eq("[friend]님이 접속했습니다.", LogText.ReplaceNames("철수님이 접속했습니다.", cjk), "a Korean name with its particle");
            Eq("対戦相手[player]が勝ちました", LogText.ReplaceNames("対戦相手太郎が勝ちました", cjk), "a Japanese name inside a sentence");
            Eq("Bobcat stays", LogText.ReplaceNames("Bobcat stays", cjk), "still not inside a Latin word");
            Eq("[player] 1 of 30.", LogText.ReplaceBattleTags("Someone#12345 1 of 30.", "[player]"));
            Eq("CT Before: [player]</color> 1 of 30", LogText.ReplaceBattleTags("CT Before: Name#1234</color> 1 of 30", "[player]"));
            Eq("2:[player]|2:Hearthstone", LogText.ReplaceBattleTags("2:Somebody #1406378|2:Hearthstone", "[player]"), "a space before #, and 7 digits");
            Eq("<color=#123456>Fireball</color> #12", LogText.ReplaceBattleTags("<color=#123456>Fireball</color> #12", "[player]"), "colours stay");
            Eq("folder ~/Games/Hearthstone", LogText.ReplaceFolder("folder /Users/Someone/Games/Hearthstone", "/Users/someone", "~"));
            Eq("C:\\Program Files", LogText.ReplaceFolder("C:\\Program Files", "C:\\Users\\Someone", "~"));
        }

        private static void LogReportEntries()
        {
            const string marker = "Log privacy: test marker";
            var log = string.Join("\n", new[]
            {
                "10:00:00.000 INFO " + marker,
                "10:00:00.001 INFO Hearthstone Access Rewrite 0.3.3 starting. Game 1",
                "10:00:01.000 SAY  a",
                "10:00:02.000 ERR  boom (seen 5 times; from now on only every thousandth time is logged)",
                "   at Foo.Bar()",
                "10:00:03.000 INFO Hearthstone Access Rewrite 0.3.1 starting. Game 1",
                "10:00:04.000 SAY  written by an older version",
                "10:00:05.000 INFO " + marker,
                "10:00:05.001 INFO Hearthstone Access Rewrite 0.3.3 starting. Game 1",
                "10:00:06.000 SAY  d",
                "",
            });
            var entries = LogText.Entries(log, marker);
            Eq(5, entries.Count, "entries");
            Eq("10:00:01.000 SAY  a", entries[1]);
            Eq("10:00:02.000 ERR  boom (seen 5 times; from now on only every thousandth time is logged)\n   at Foo.Bar()", entries[2], "a stack trace stays with its error");
            Eq("10:00:05.001 INFO Hearthstone Access Rewrite 0.3.3 starting. Game 1", entries[3], "the older version's lines are left out");
            Eq("boom", LogText.ErrorKey(entries[2]));
            Eq(null, LogText.ErrorKey(entries[1]));
            // A window that starts inside a line, after a cut: the stack trace without its error is dropped
            Eq(1, LogText.Entries("   at Foo.Bar()\n10:00:06.000 SAY  d\n", marker).Count);
        }

        // ---------- core ----------

        private static void PluralRules()
        {
            Eq("1 card", Text.Format("{0} |4(card,cards)", new object[] { 1 }));
            Eq("3 cards", Text.Format("{0} |4(card,cards)", new object[] { 3 }));
            Eq("Opponent's hand. 0 cards", Text.Get("X", "Opponent's hand. {0} |4(card,cards)", 0));
        }

        private static void CatalogAndOverrides()
        {
            var catalog = Text.ParseCatalog(new[] { "TAG\tTEXT\tCOMMENT", "A_KEY\tHello {0}\tc", "", "B_KEY\tPlain" });
            Text.SetCatalog(catalog);
            Eq("Hello Bob", Text.Get("A_KEY", "fallback {0}", "Bob"));
            Eq("fallback", Text.Get("MISSING", "fallback"));
            Text.Override = key => key == "A_KEY" ? "Hi {0}" : null;
            Eq("Hi Bob", Text.Get("A_KEY", "fallback {0}", "Bob"));
            // A broken override falls back to the original wording
            Text.Override = key => key == "A_KEY" ? "Hi {3}" : null;
            Eq("Hello Bob", Text.Get("A_KEY", "fallback {0}", "Bob"));
        }

        private static List<NavGroup> Menu(params string[] labels)
        {
            var g = new NavGroup { Id = "m", Name = "Menu" };
            foreach (var l in labels)
            {
                g.Rows.Add(new NavRow { Label = l, Tag = l, Commit = () => { } });
            }
            return new List<NavGroup> { g };
        }

        private static void MenuNavigation()
        {
            var speech = new SpeechRecorder();
            var nav = new Navigator(speech, () => Menu("Play", "Collection", "Shop"));
            nav.Rebuild();
            nav.Handle(new KeyPress("Down"));
            Eq("Collection 2 of 3", speech.Last);
            nav.Handle(new KeyPress("Down"));
            nav.Handle(new KeyPress("Down")); // edge: no wrap, repeats
            Eq("Shop 3 of 3", speech.Last);
            nav.Handle(new KeyPress("Home"));
            Eq("Play 1 of 3", speech.Last);
            nav.Handle(new KeyPress("Up")); // top edge
            Eq("Play 1 of 3", speech.Last);
        }

        private static void CursorRestore()
        {
            var speech = new SpeechRecorder();
            var labels = new List<string> { "A", "B", "C" };
            var nav = new Navigator(speech, () => Menu(labels.ToArray()));
            nav.Rebuild();
            nav.Handle(new KeyPress("Down")); // on B
            labels.Insert(0, "New");
            bool moved = nav.Rebuild();
            Eq(false, moved, "moved");
            Eq("B", nav.Current.Label);
            labels.Remove("B"); // B gone: nearest position, flagged
            moved = nav.Rebuild();
            Eq(true, moved, "moved after removal");
            Eq("C", nav.Current.Label);
        }

        private static void ZoneNavigation()
        {
            var speech = new SpeechRecorder();
            var hand = new NavGroup { Id = "hand", Name = "Hand" };
            hand.Rows.Add(new NavRow { Label = "Fireball, 4 mana", Tag = 1, Lines = () => new List<string> { "Deal 6 damage.", "4 mana" } });
            hand.Rows.Add(new NavRow { Label = "Frostbolt, 2 mana", Tag = 2 });
            var hero = new NavGroup { Id = "hero", Name = "Your Hero", Compact = true };
            hero.Rows.Add(new NavRow { Label = "Jaina, 30 health", Tag = 3 });
            var nav = new Navigator(speech, () => new List<NavGroup> { hand, hero }) { Mode = Navigator.Layout.Zones };
            nav.Rebuild();
            nav.FocusGroup("hand");
            Eq("Hand. Fireball, 4 mana 1 of 2", speech.Last);
            nav.Handle(new KeyPress("Down"));
            Eq("Deal 6 damage.", speech.Last);
            nav.Handle(new KeyPress("Down"));
            Eq("4 mana", speech.Last);
            nav.Handle(new KeyPress("Down")); // last line: repeat
            Eq("4 mana", speech.Last);
            nav.Handle(new KeyPress("Up"));
            nav.Handle(new KeyPress("Up"));
            Eq("Fireball, 4 mana", speech.Last);
            nav.Handle(new KeyPress("Right"));
            Eq("Frostbolt, 2 mana 2 of 2", speech.Last);
            nav.FocusGroup("hero");
            Eq("Jaina, 30 health", speech.Last);
        }

        private static void TabActionable()
        {
            var speech = new SpeechRecorder();
            var g1 = new NavGroup { Id = "hand", Name = "Hand" };
            g1.Rows.Add(new NavRow { Label = "A", Tag = 1, Commit = () => { }, Unavailable = () => "Not enough mana" });
            g1.Rows.Add(new NavRow { Label = "B", Tag = 2, Commit = () => { } });
            var g2 = new NavGroup { Id = "mine", Name = "Minions" };
            g2.Rows.Add(new NavRow { Label = "C", Tag = 3, Commit = () => { } });
            var nav = new Navigator(speech, () => new List<NavGroup> { g1, g2 }) { Mode = Navigator.Layout.Zones };
            nav.Rebuild();
            nav.Handle(new KeyPress("Tab"));
            Eq("B 2 of 2", speech.Last);
            nav.Handle(new KeyPress("Tab"));
            Eq("Minions. C 1 of 1", speech.Last);
            nav.Handle(new KeyPress("Tab")); // wraps
            Eq("Hand. B 2 of 2", speech.Last);
        }

        private static void DetailCursorAfterRefresh()
        {
            var speech = new SpeechRecorder();
            var lines = new[] { "First line", "Second line", "Third line" };
            var nav = new Navigator(speech, () =>
            {
                var groups = Menu("Card");
                groups[0].Rows[0].Lines = () => lines;
                return groups;
            }) { Mode = Navigator.Layout.Zones };
            nav.Rebuild();
            nav.Handle(new KeyPress("Down", shift: true));
            lines = new[] { "New detail" };
            Eq(false, nav.Rebuild(), "same row identity");
            nav.Handle(new KeyPress("Up", shift: true));
            Eq("New detail", speech.Last);
            lines = Array.Empty<string>();
            nav.Rebuild();
            nav.Handle(new KeyPress("Down", shift: true));
            Eq("Card", speech.Last);
        }

        private static void UnavailableOnEnter()
        {
            var speech = new SpeechRecorder();
            bool ran = false;
            var g = new NavGroup { Id = "hand", Name = "Hand" };
            g.Rows.Add(new NavRow { Label = "Pyroblast", Tag = 1, Commit = () => ran = true, Unavailable = () => "You need 10 mana" });
            var nav = new Navigator(speech, () => new List<NavGroup> { g }) { Mode = Navigator.Layout.Zones, SpeakUnavailableOnMove = false };
            nav.Rebuild();
            nav.Handle(new KeyPress("Enter"));
            Eq(false, ran, "commit ran");
            Eq("You need 10 mana", speech.Last);
        }

        private static void PendingOutcomes()
        {
            var speech = new SpeechRecorder();
            var clock = new ManualClock();
            var pending = new PendingActions(speech, clock);
            bool done = false;
            pending.Add("a", () => done ? PendingActions.Result.Confirmed("Done") : PendingActions.Result.Pending, 2f, "Not confirmed");
            pending.Tick();
            Eq(0, speech.Said.Count, "said while pending");
            done = true;
            pending.Tick();
            Eq("Done", speech.Last);
            pending.Add("b", () => PendingActions.Result.Pending, 2f, "Not confirmed");
            clock.Now = 3f;
            pending.Tick();
            Eq("Not confirmed", speech.Last);
            Eq(0, pending.Count);
        }

        private static void FailedAvailabilityCheck()
        {
            var speech = new SpeechRecorder();
            bool committed = false;
            var groups = Menu("Possible move", "Other move");
            groups[0].Rows[0].Unavailable = () => throw new InvalidOperationException("game state unavailable");
            groups[0].Rows[0].Commit = () => committed = true;
            var nav = new Navigator(speech, () => groups);
            nav.Rebuild();
            nav.Handle(new KeyPress("Enter"));
            Eq(false, committed);
            Eq("This action's availability couldn't be checked", speech.Last);
            nav.Handle(new KeyPress("End"));
            nav.Handle(new KeyPress("Tab"));
            Eq("Other move", nav.Current.Label);
            Text.Override = key => key == "ACCESSIBILITY_REWRITE_ACTION_AVAILABILITY_UNKNOWN" ? "" : null;
            nav.Handle(new KeyPress("Home"));
            nav.Handle(new KeyPress("Enter"));
            Eq(false, committed, "muting the reason must not permit activation");
            nav.Handle(new KeyPress("Tab"));
            Eq("Other move", nav.Current.Label);
        }

        // Phase 2 of the roadmap: the framework every screen built from data uses. A screen that replaces one of build
        // 54's menus must sound the same (the maintainer's decision, 14 December 2026): nothing said past either end, Tab
        // moves like Down, the menu's name and then the item.
        private static void ClassicEdges()
        {
            var speech = new SpeechRecorder();
            int edges = 0;
            var groups = Menu("Play", "Collection", "Shop");
            groups[0].Rows[1].Lines = () => new List<string> { "Your cards" };
            var nav = Navigator.ClassicMenu(speech, () => groups, () => edges++);
            nav.Rebuild();
            nav.FocusGroup("m");
            Eq("Menu. Play 1 of 3", speech.Last);
            nav.Handle(new KeyPress("Up"));
            nav.Handle(new KeyPress("Tab", shift: true));
            Eq(1, speech.Said.Count, "said past the top");
            Eq(2, edges, "ends reported");
            nav.Handle(new KeyPress("End"));
            Eq("Shop 3 of 3", speech.Last);
            int said = speech.Said.Count;
            nav.Handle(new KeyPress("Down"));
            nav.Handle(new KeyPress("Tab")); // Tab is Down here: it doesn't go round
            Eq(said, speech.Said.Count, "said past the bottom");
            Eq(4, edges);
            Eq("Shop", nav.Current.Label);
            nav.Handle(new KeyPress("Tab", shift: true));
            Eq("Collection 2 of 3", speech.Last);
            nav.Handle(new KeyPress("Up", shift: true));
            Eq("Collection 2 of 3", speech.Last, "Shift+Up says the item again");
            nav.Handle(new KeyPress("Right"));
            Eq("Your cards", speech.Last);
            said = speech.Said.Count;
            nav.Handle(new KeyPress("Right")); // past the item's last line
            Eq(said, speech.Said.Count, "said past the last line");
            Eq(5, edges);
            nav.Handle(new KeyPress("Left"));
            Eq("Collection", speech.Last);
        }

        private static void ClassicKeys()
        {
            var speech = new SpeechRecorder();
            string ran = null;
            bool back = false;
            var groups = Menu("Play", "Shop");
            groups[0].Rows[1].Hotkey = "S";
            groups[0].Rows[1].Commit = () => ran = "Shop";
            var nav = Navigator.ClassicMenu(speech, () => groups, () => { }, () => back = true);
            nav.Rebuild();
            Eq(true, nav.Handle(new KeyPress("S")), "hotkey used");
            Eq("Shop", ran);
            Eq("Play", nav.Current.Label, "a hotkey doesn't move the cursor");
            Eq(false, nav.Handle(new KeyPress("S", shift: true)), "Shift+S isn't S");
            groups[0].Rows[1].Unavailable = () => "Not yet";
            ran = null;
            nav.Handle(new KeyPress("S"));
            Eq(null, ran, "an unavailable row's hotkey");
            Eq("Not yet", speech.Last);
            Eq(true, nav.Handle(new KeyPress("Backspace")));
            Eq(true, back, "Backspace goes back");
            Eq(false, nav.Handle(new KeyPress("Space")), "Space isn't Enter unless the screen asks");
            nav.ConfirmWithSpace = true;
            groups[0].Rows[0].Commit = () => ran = "Play";
            nav.Handle(new KeyPress("Space"));
            Eq("Play", ran);
            var plain = new Navigator(speech, () => Menu("A"));
            plain.Rebuild();
            Eq(false, plain.Handle(new KeyPress("Backspace")), "nowhere to go back to: the key isn't used");
        }

        private static void FocusActions()
        {
            var speech = new SpeechRecorder();
            var landed = new List<string>();
            var groups = Menu("A", "B", "C");
            foreach (var r in groups[0].Rows)
            {
                var label = r.Label;
                r.Focused = () => landed.Add(label);
            }
            groups[0].Rows[2].Focused = () => throw new InvalidOperationException("gone");
            Exception failed = null;
            var nav = Navigator.ClassicMenu(speech, () => groups, () => { });
            nav.Failed = (row, e) => failed = e;
            nav.Rebuild();
            Eq(0, landed.Count, "a rebuild runs no action");
            nav.FocusGroup("m");
            nav.Handle(new KeyPress("Down"));
            nav.Handle(new KeyPress("Up", shift: true));
            Eq("A,B,B", string.Join(",", landed));
            nav.Handle(new KeyPress("End"));
            Eq("C 3 of 3", speech.Last, "said even though its action failed");
            Eq("gone", failed?.Message);
            nav.Handle(new KeyPress("Down")); // past the end: nothing said, no action
            Eq("A,B,B", string.Join(",", landed));
        }

        private static void GroupNamesAndDetail()
        {
            var speech = new SpeechRecorder();
            var quests = new NavGroup { Id = "quests", Name = "Quests" };
            var rewards = new NavGroup { Id = "rewards", Name = "Rewards" };
            rewards.Rows.Add(new NavRow { Label = "Pack", Tag = 1, Commit = () => { }, Detail = () => "A Standard pack" });
            rewards.Rows.Add(new NavRow { Label = "Gold", Tag = 2, Commit = () => { } });
            var nav = Navigator.ClassicMenu(speech, () => new List<NavGroup> { quests, rewards }, () => { });
            nav.Rebuild();
            nav.FocusGroup("quests");
            Eq("Quests. No items", speech.Last, "an empty group names itself");
            nav.Handle(new KeyPress("Tab"));
            Eq("Rewards. Pack 1 of 2", speech.Last, "the group's name when the cursor enters it");
            nav.Handle(new KeyPress("Down"));
            Eq("Gold 2 of 2", speech.Last, "and not on its other rows");
            nav.Info();
            Eq("Gold", speech.Last, "no detail: the label");
            nav.Handle(new KeyPress("Up"));
            nav.Info();
            Eq("A Standard pack", speech.Last);
            // The rewrite's own screens keep saying only the empty text
            var plain = new Navigator(speech, () => new List<NavGroup> { new NavGroup { Id = "q", Name = "Quests" } });
            plain.Rebuild();
            plain.FocusGroup("q");
            Eq("No items", speech.Last);
        }

        // Phase 3 of the roadmap: a data reader's words are logged beside the old reader's and must match before a popup
        // type switches. Only spacing, rich-text tags and empty utterances (the speech skips them) are forgiven.
        private static void PopupWordsCompare()
        {
            Eq("same", PopupCompare.Describe(new[] { "Alert", " Are  you sure? ", null, "", "OK 1 of 1" }, new[] { "Alert", "Are you sure?", "OK 1 of 1" }), "spacing and empty utterances");
            Eq("same", PopupCompare.Describe(new[] { "<b>Bold</b> text" }, new[] { "Bold text" }), "rich-text tags");
            Eq("differs at 2: heard \"Cancel 2 of 2\" / data \"Back 2 of 2\"", PopupCompare.Describe(new[] { "Alert", "Cancel 2 of 2" }, new[] { "Alert", "Back 2 of 2" }));
            Eq("differs at 2: heard nothing / data \"OK 1 of 1\"", PopupCompare.Describe(new[] { "Alert" }, new[] { "Alert", "OK 1 of 1" }));
            Eq("differs at 1: heard \"alert\" / data \"Alert\"", PopupCompare.Describe(new[] { "alert" }, new[] { "Alert" }), "case counts");
        }

        private static void PopupTextsOverlap()
        {
            Eq(null, PopupCompare.Overlap(new[] { "Brawl", "<b>Chest</b>", "Brawl" }, new[] { "Chest", "Brawl" }), "the same texts, any order, repeats once");
            Eq("data has 1 of the screen's 3 texts; on screen only: \"Play\" / \"Back\"; in the data only: \"3 wins\"",
                PopupCompare.Overlap(new[] { "Chest", "Play", "Back" }, new[] { "Chest", "3 wins" }), "what each has that the other hasn't");
            Eq("data has 0 of the screen's 0 texts; in the data only: \"Chest\"", PopupCompare.Overlap(new string[0], new[] { "Chest" }));
        }

        private static void PhraseTableWords()
        {
            Eq(PhraseTable.Role.Title, PhraseTable.RoleOf("m_headerText"), "m_ prefix and case");
            Eq(PhraseTable.Role.Title, PhraseTable.RoleOf("header_text"), "underscores");
            Eq(PhraseTable.Role.Text, PhraseTable.RoleOf("Description"));
            Eq(PhraseTable.Role.Other, PhraseTable.RoleOf("price"), "prices aren't said from here");
            var reward = new List<KeyValuePair<string, object>> { Pair("name", "Golden Pack"), Pair("quantity", 2) };
            var found = PhraseTable.Words(new List<KeyValuePair<string, object>>
            {
                Pair("m_text", "Open your chest"),
                Pair("m_headerText", "Heroic Brawl"),
                Pair("m_okText", "OK"),
                Pair("description", "GLUE_NOT_LOOKED_UP"),
                Pair("RewardList", new List<object> { reward }),
                Pair("title", "Heroic Brawl"),
                Pair("m_responseDisplay", "CONFIRM"),
            });
            Eq("Heroic Brawl|Golden Pack|Open your chest", string.Join("|", found.Words), "titles first (a nested reward's name too), then texts, each once");
            Eq("m_okText=OK|description=GLUE_NOT_LOOKED_UP|RewardList[0].quantity=2|m_responseDisplay=CONFIRM", string.Join("|", found.Unspoken), "the rest, and string keys, only logged");
        }

        private static KeyValuePair<string, object> Pair(string name, object value) => new KeyValuePair<string, object>(name, value);

        private static void NarrationSentences()
        {
            Eq("Your turn|You have 5 mana|Opponent played Fireball", string.Join("|", PopupCompare.Sentences(new[] { "Your turn. You have 5 mana.", "", " Opponent played  Fireball. " })),
                "split after a full stop, the last one dropped, spacing forgiven");
            Eq(null, PopupCompare.Unmatched(new[] { "Your turn. You have 5 mana", "Raid Leader died" }, new[] { "Raid Leader died", "Your turn", "You have 5 mana." }),
                "any order, and however the sentences were joined");
            Eq("1 of build 54's 2 sentences; build 54 only: \"Wisp died\"",
                PopupCompare.Unmatched(new[] { "Wisp died", "Wisp died" }, new[] { "Wisp died" }), "a sentence said twice by one, once by the other");
            Eq("0 of build 54's 1 sentences; build 54 only: \"Opponent's turn\"; new narrator only: \"Your opponent's turn\"",
                PopupCompare.Unmatched(new[] { "Opponent's turn" }, new[] { "Your opponent's turn" }));
        }

        // Build 54's AccessibleAlertPopup, step by step: what it says when the popup shows and when its buttons change
        private static void AlertWordsFromData()
        {
            Func<string, int, int, string> option = (label, n, count) => $"{label} {n} of {count}";
            var reader = new AlertReader();
            var confirm = new AlertReader.Data { Header = "Disenchant", Text = "Disenchant 3 cards?", Display = "CONFIRM_CANCEL", Buttons = { "Confirm", "Cancel" } };
            Eq("Alert|Disenchant|Disenchant 3 cards?|Confirm 1 of 2", string.Join("|", reader.Shown("Alert", confirm, option)), "shown");
            Eq(0, reader.ButtonsChanged(confirm, option).Count, "the same buttons again: nothing");
            var done = new AlertReader.Data { Header = "", Text = "Done", Display = "OK", Buttons = { "OK" } };
            Eq("Done|OK 1 of 1", string.Join("|", reader.ButtonsChanged(done, option)), "other buttons: read again; an empty header isn't said");
            var waiting = new AlertReader();
            Eq("Alert", string.Join("|", waiting.Shown("Alert", new AlertReader.Data { Header = "Wait", Text = "Connecting", Display = "NONE" }, option)), "no buttons yet: the title only");
            var ready = new AlertReader.Data { Header = "Wait", Text = "Connecting", Display = "OK", Buttons = { "OK" } };
            Eq("Wait|Connecting|OK 1 of 1", string.Join("|", waiting.ButtonsChanged(ready, option)), "then the buttons arrive");
            Eq(0, waiting.ButtonsChanged(null, option).Count, "no info: nothing");
            Eq(0, waiting.ButtonsChanged(ready, option).Count, "no info doesn't forget the buttons");
        }

        private static void PendingCheckError()
        {
            var speech = new SpeechRecorder();
            var clock = new ManualClock();
            var pending = new PendingActions(speech, clock);
            bool readable = false;
            pending.Add("action", () => readable ? PendingActions.Result.Confirmed("Done")
                : throw new InvalidOperationException("state unreadable"), 2f, "Not confirmed");
            pending.Tick();
            Eq(1, pending.Count);
            Eq(0, speech.Said.Count);
            readable = true;
            pending.Tick();
            Eq("Done", speech.Last);
            pending.Add("second action", () => throw new InvalidOperationException("state unreadable"), 2f, "Not confirmed");
            clock.Now = 3f;
            pending.Tick();
            Eq("Not confirmed", speech.Last);
            Eq(0, pending.Count);
        }

        // ---------- narrator ----------

        private static CardInfo Minion(int id, string name, bool friendly, int atk, int health, Area area = Area.Board, int maxHealth = 0)
        {
            return new CardInfo { Id = id, Name = name, CardId = name, Kind = CardKind.Minion, Friendly = friendly, Area = area, Atk = atk, Health = health, MaxHealth = maxHealth > 0 ? maxHealth : health, Revealed = true };
        }

        private static MatchSnapshot Snap(int turn, bool myTurn, params CardInfo[] cards)
        {
            var s = new MatchSnapshot { Turn = turn, MyTurn = myTurn, Mode = Mode.Main };
            s.Me.Hero = new CardInfo { Id = 100, Name = "Jaina", Kind = CardKind.Hero, Friendly = true, Area = Area.Hero, Health = 30, MaxHealth = 30, Revealed = true };
            s.Them.Hero = new CardInfo { Id = 200, Name = "Rexxar", Kind = CardKind.Hero, Friendly = false, Area = Area.Hero, Health = 30, MaxHealth = 30, Revealed = true };
            s.ById[100] = s.Me.Hero;
            s.ById[200] = s.Them.Hero;
            foreach (var c in cards)
            {
                var side = c.Friendly ? s.Me : s.Them;
                switch (c.Area)
                {
                    case Area.Board: side.Board.Add(c); break;
                    case Area.Hand: side.Hand.Add(c); side.HandIds.Add(c.Id); break;
                    case Area.Deck: side.DeckIds.Add(c.Id); continue;
                }
                s.ById[c.Id] = c;
            }
            return s;
        }

        private static void NarratorTurn()
        {
            var n = new Narrator(null);
            var a = Snap(2, false);
            var b = Snap(3, true);
            b.Me.Mana = 3;
            Has(n.Diff(a, b), "Your turn. You have 3 mana");
            Has(n.Diff(b, Snap(4, false)), "Opponent's turn");
        }

        private static void NarratorPlayDamageDeath()
        {
            var raptorInHand = Minion(5, "Bloodfen Raptor", false, 3, 2, Area.Hand);
            var a = Snap(3, false, raptorInHand, Minion(6, "Wisp", true, 1, 1));
            var b = Snap(3, false, Minion(5, "Bloodfen Raptor", false, 3, 2), Minion(6, "Wisp", true, 1, 1));
            var n = new Narrator(null);
            Has(n.Diff(a, b), "Your opponent played Bloodfen Raptor");

            var c = Snap(3, false, Minion(5, "Bloodfen Raptor", false, 3, 1, maxHealth: 2));
            var said = n.Diff(b, c);
            Has(said, "Your opponent's Bloodfen Raptor took 1 damage");
            Has(said, "Your Wisp died");
        }

        private static void NarratorDraws()
        {
            var deckCard = new CardInfo { Id = 7, Area = Area.Deck, Friendly = false };
            var a = Snap(3, false, deckCard);
            var b = Snap(3, false, new CardInfo { Id = 7, Area = Area.Hand, Friendly = false, Revealed = false });
            var said = new Narrator(null).Diff(a, b);
            Has(said, "Your opponent drew 1 card");

            var mine = new CardInfo { Id = 8, Area = Area.Deck, Friendly = true };
            var c = Snap(3, true, mine);
            var d = Snap(3, true, new CardInfo { Id = 8, Name = "Fireball", Area = Area.Hand, Friendly = true, Revealed = true, Kind = CardKind.Spell });
            Has(new Narrator(null).Diff(c, d), "You drew 1 Fireball");
        }

        private static void NarratorGrouped()
        {
            var a = Snap(3, true, Minion(10, "Raid Leader", true, 2, 3));
            var b = Snap(3, true, Minion(10, "Raid Leader", true, 2, 1, maxHealth: 3));
            b.Me.Hero.Health = 28;
            Has(new Narrator(null).Diff(a, b), "Your Hero and your Raid Leader took 2 damage");
        }

        private static void NarratorAfterMulligan()
        {
            var a = Snap(1, true);
            a.Mode = Mode.Mulligan;
            var b = Snap(1, true);
            b.Me.Mana = 1;
            Has(new Narrator(null).Diff(a, b), "Your turn. You have 1 mana");
            var c = Snap(1, false);
            c.Mode = Mode.Mulligan;
            Has(new Narrator(null).Diff(c, Snap(1, false)), "Opponent's turn");
        }

        private static void NarratorOneAdded()
        {
            var a = Snap(3, false);
            var b = Snap(3, false, new CardInfo { Id = 9, Area = Area.Hand, Friendly = false, Revealed = false });
            Has(new Narrator(null).Diff(a, b), "1 card was added to your opponent's hand");
        }

        // The general popup reader finds a popup's way out, and stays away from buying, by its object names
        private static void PopupObjectNames()
        {
            Eq("x,button", string.Join(",", PopupWords.Words("XButton")), "words");
            Eq("btn,ok,1", string.Join(",", PopupWords.Words("btn_OK (1)")), "words");
            Eq("html,parser", string.Join(",", PopupWords.Words("HTMLParser")), "words");
            foreach (var name in new[] { "CloseButton", "Button_OK", "OkayButton", "XButton", "BackButton", "Done", "ContinueButton", "Clickable CancelButton", "SkipButton", "NoThanksButton", "RemindMeLater" })
            {
                Eq(true, PopupWords.LooksLikeWayOut(name), "way out: " + name);
            }
            foreach (var name in new[] { "Background Clickable", "ScrollController", "Feedback", "Okra", "BuyButton", "Clickable Root", "Notification", "NothingToShow", "Hidden" })
            {
                Eq(false, PopupWords.LooksLikeWayOut(name), "not a way out: " + name);
            }
            foreach (var name in new[] { "BuyButton", "RollButton", "PurchaseWithGold", "Clickable BuyWithGemsButton", "ShopButton", "CraftButton" })
            {
                Eq(true, PopupWords.LooksLikeBuying(name), "buying: " + name);
            }
            foreach (var name in new[] { "ScrollController", "ButtonController", "Display", "CloseButton", "Payload Root", "Enroll" })
            {
                Eq(false, PopupWords.LooksLikeBuying(name), "not buying: " + name);
            }
            Eq("Close Button", PopupWords.Humanize("CloseButton (1)"), "humanize");
            Eq(true, PopupWords.LooksLikeMoney("$19.99"), "money");
            Eq(true, PopupWords.LooksLikeMoney("19,99 €"), "money");
            Eq(false, PopupWords.LooksLikeMoney("700"), "gold price");
            Eq(false, PopupWords.LooksLikeMoney("Claim"), "not money");
            Eq(true, PopupWords.LooksLikeMoney("9,99 zł"), "money word");
            Eq(true, PopupWords.LooksLikeMoney("CHF 3.00"), "money word");
            Eq(true, PopupWords.LooksLikeMoney("3,300원"), "money after the amount");
            Eq(true, PopupWords.LooksLikeMoney("30 元"), "money after the amount");
            Eq(false, PopupWords.LooksLikeMoney("복원"), "ordinary word");
            Eq(false, PopupWords.LooksLikeMoney("Rank 5"), "number without money");
            Eq(true, PopupWords.LooksLikeSpending("BuyWithGoldButton"), "spending");
            Eq(false, PopupWords.LooksLikeSpending("ShopButton"), "going to the shop");
            Eq(false, PopupWords.LooksLikeSpending("ScrollController"), "not roll");
            Eq(true, PopupWords.IsGenericName("RegularHover_Clickable"), "generic");
        }

        private static void NarratorAttack()
        {
            var a = Snap(3, true, Minion(10, "Wolfrider", true, 3, 1));
            var b = Snap(3, true, Minion(10, "Wolfrider", true, 3, 1));
            b.ProposedAttacker = 10;
            b.ProposedDefender = 200;
            Has(new Narrator(null).Diff(a, b), "Your Wolfrider attacked your opponent's Hero");
        }
    }
}
