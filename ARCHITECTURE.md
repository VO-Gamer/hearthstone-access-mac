# Windowless Accessibility Architecture

**The standard this mod follows, kept as a template for accessibility mods in general.**

Derived from RimWorld Access, hardened on Plague Inc: Evolved, and applied from day one to
Scritchy Scratchy, Unfair Flips, Inscryption, BTD6 and Split.

**Starting on a new game?** Section 22 says how to find the way in (which modding method the game allows) in
minutes rather than days; sections 14 to 19 are the method proven on Hearthstone, Mac and Windows.

---

## 1. The rule

> **Build the model from the game's DATA. Never from the game's UI.**

The mod owns a model of the screen — a list of rows it composed itself from facts the game
computed. It does not read labels, does not look up buttons by name, does not care what the
game drew.

When in doubt, ask: *am I reading a fact the game computed, or a thing the game drew?*

---

## 2. Why — the argument from evidence

Plague Inc's accessibility mod was first built the other way: 43 binders reflecting into
live NGUI widgets, reading `UILabel.text`, finding buttons by name, invoking `OnClick`.

That makes the game's UI the model, which means inheriting every failure mode the UI has:

| Failure | What the player experienced |
|---|---|
| Stale label | The mod narrates last frame's number |
| Phantom dialog | Focus stolen; keys go somewhere invisible |
| Ambiguous activation | "Did Enter open a panel or fire an action?" — unanswerable |
| Renamed widget | A whole screen silently dead after a patch |
| Null widget this frame | A row vanishes; indistinguishable from a broken mod |

None of these are *possible* when the mod owns the model. That is the entire argument, and
it is why the rewrite is what made the mod shippable.

**The corollary that matters when porting:** UI-binding code does not transfer between
games — and that is fine, because it is the part we already decided was wrong. When a target
game turns out to use a different UI framework, nothing of value is lost.

---

## 3. The contract

Three phases. Keep them distinct.

### Rebuild
`BuildRows()` produces rows from a **snapshot** captured once. Rows close over the snapshot
and never call the game. One capture per rebuild, never one call per row.

### Commit
A row's action calls a game **method** — the same one the game's own button calls. This is
the only moment the mod touches game systems.

### Verify
After committing, **re-read the data**. Announce only what the re-read supports.

Verify is the phase people skip and the one that makes the mod trustworthy. If the game
exposes no way to confirm, say what is actually true ("Save requested") rather than what you
hope ("Saved"). *A mod that cannot verify is a macro with a nice voice.*

---

## 4. The row

```
Label        spoken during navigation — composed by us, never a widget's text
Detail       spoken on demand only (info key)
Commit       the action: call a game method, then verify
Group        section name; spoken when it CHANGES, not on every row
Tag          cursor identity across rebuilds — interned string or cached object
Unavailable  Func<string>: why Commit cannot run RIGHT NOW, or null
Hotkey       optional: a key that commits this row from anywhere in the list (the cursor stays)
Focused      optional: runs when the cursor lands on the row (point the game at it, preview it)
```

Note what is absent: no widget reference, no `Text`, no `Button`. If a row needed one, the
model would be coming from the UI again.

**When the rows replace an older mod's screen, the navigator must behave like the old one,** key for key: what a key
past the end does, whether Tab goes round, Backspace, Space, hotkeys, what an empty list says. Give the navigator one
preset for the old behaviour (Hearthstone: `Navigator.ClassicMenu` in `rewrite/Core`, tested against build 54's
menus) so that switching a screen to data changes nothing the player hears.

---

## 5. The two non-negotiables

**Every action is always listed.** When unavailable, it is listed *with a spoken reason*. A
blind player cannot scan the screen to check whether something is missing or broken.
Silently dropping rows stranded testers four separate times in Plague Inc before this became
a rule.

**The cursor is restored by identity, not index.** Data-driven lists change length between
frames. Restoring by index moves the player without telling them.

---

## 6. Navigation conventions

Load-bearing habits, not style preferences:

- **Position in every utterance** — `"Flip the coin, 1 of 14"`. Removes "am I lost?" without
  the player having to ask.
- **No wrap at the edges.** Wrapping destroys the sense of length. What the edge says is each mod's own call:
  earlier mods said `"Top."` / `"Bottom."`; Hearthstone Access says nothing at either end, as the original mod always
  did, and its players kept that.
- **Keep the words players already know.** When rebuilding a mod people already play, its wording and keys stay,
  unless keeping them would cost the mod an ability (then change only what's needed). The conventions in this
  section are for new screens and for wording that can't do the job. Compare a rebuilt screen's words with the old
  ones before switching. Wording and keys are the maintainer's decision.
- **Group spoken only on change** — prefixing every row with its section adds a word to every
  keypress in the longest region of the screen.
- **Unavailable reasons announced during navigation**, so the player learns before spending a
  keypress.
- **One screen with groups beats several screens.** Model the structure the game actually
  has. Inventing a screen cycle makes the core loop cost a screen change — a real regression
  a tester caught in Unfair Flips.

---

## 7. Sighted parity

> *"If the game reveals info let the mod reveal it, if it doesn't then the mod shouldn't."*

Establish what is on screen by reading the game's **UI code** — what its counters actually
render — not by guessing.

| Category | Rule | Example |
|---|---|---|
| Rendered on screen | Speak it | Money, odds, total flips |
| Derivable from what was shown | Speak it | A streak the player could count by ear |
| Hidden formula inputs | **Do not speak** | A combo multiplier nothing renders |

Borderline calls get included *deliberately*, with the reasoning in a comment and easy to
remove. Marking the line beats burying it.

---

## 8. Self-test discipline

Every binding is a name a patch can change. Maintain a checklist of every type, field and
method the mod touches, plus a hotkey that verifies them and speaks a verdict.

This matters most for **hooks**: a renamed hooked method does not throw at a call site — the
patch simply never installs and the feature goes silent with no error anywhere. Log
successful installation so its absence is visible.

---

## 9. Standard project shape

```
src/<Name>Access/
  Plugin.cs              loader entry point
  AccessBehaviour.cs     per-frame driver: key routing, watchers
  GameBinding.cs         THE ONLY place that touches game types
  Speech.cs              screen-reader output (Tolk / NVDA / SAPI)
  ModLog.cs              file logger — the only view into a speech mod
  SelfTest.cs            binding checklist + verdict hotkey
  Fmt.cs                 number/currency/plural formatting for speech
  Windowless/
    WindowlessScreen.cs  base: rows, cursor, groups, speak  (~200 lines)
    <Thing>Sim.cs        capture game state into a plain snapshot
    Windowless<X>Screen.cs   one per screen
```

`GameBinding.cs` as the single choke point is what makes a game patch a one-file fix.

---

## 10. Build order for a new mod

Front-loads the things that invalidate later work.

1. **Identify the runtime** and confirm you can inspect it.
2. **Inventory the DATA types** — state manager, resources, entity lists. Deliberately ignore
   the UI classes.
3. **Write the self-test checklist first.** It documents the bindings and proves them.
4. **Harness** — bootstrap, speech, keymap, logger, screen base. Small and highly portable.
5. **One screen, end to end.** The core-loop screen, with real verification and real
   unavailability reasons. **Do not build a second screen until this one is confirmed by
   ear.** Structural mistakes here multiply by the number of screens.
6. **Remaining screens** — now mechanical.
7. **Quality of life** — number-row quick facts, help key, self-test key, clean startup line.

---

## 11. What actually ports between games

Measured against the Plague Inc mod (137 files, 44,023 lines):

| Component | Lines | Ports? |
|---|---|---|
| Game screens, binders, screen detection, domain logic | ~41,900 | ❌ game-specific |
| `WindowlessScreen.cs` — the framework itself | 186 | ✅ |
| Speech / screen-reader backends / input | ~1,158 | ✅ |
| Logger, reflection cache, formatting utils | ~485 | ✅ mostly |

**About 5% of the code is portable.** That is the honest number, and it is not the point.

The framework that took months to get right is under 200 lines. The expensive asset was
never the code — it is the **doctrine plus the trap catalogue**, and those transfer whole.
Treat a port as *re-implementing known designs*, not as copying code, and estimate
accordingly.

---

## 12. Verifying the work

Speech is the output, so the log is the only view of it. Log every utterance and every
commit with before/after values.

Prefer launching the game and reading the log over asking a tester to check. A live log
catches what static reading cannot — an event firing far more often than expected, or the
same fact announced twice by two subsystems that were each individually correct.

Report honestly what was and was not confirmed by ear. **"Builds and deploys" is not
"works".**

**Log every decision the mod makes for the player,** not just what it said: what it answered, and what came of it
(Hearthstone: `drop: Board Fireball (PLAYING_CARD): over the friendly board, not over the deck; move sent`). A tester
reports by ear ("the card went back to my hand"); the log line says why.

**Log every fallback.** Each time an old reader, or one that reads the drawn screen, takes over from the data path,
write one line with the reader, the screen or popup type and why (Hearthstone: `fallback: general dialog reader:
RankedRewardDisplay (no reader of its own)`), and a count of each when the game quits. Players' logs then are the
to-do list: the screens to rebuild next, in the order players meet them.

**Switch a screen to data only when its words match.** When a screen read from drawn text is rebuilt from data, run
the new reader beside the old one first: while the old reader runs, record what it says (one tap where all its speech
goes out), work out what the data reader would say at that same moment, and log the two with a verdict
(Hearthstone: `beside: AlertPopup shown: same (4 said)`, or where they part). Forgive only spacing, markup and
empty utterances. Players' logs then show which screens can switch with nothing changing for them, and the ones that
differ point at a gap in the data reader, or at a bug in the old one (stale text it read off the screen). One small
module does every comparison (Hearthstone: `Mod/Beside.cs`): a whole reader's speech, a menu's items, a reader that
says whatever is on screen (compare as sets: what only the screen has is usually what's behind the popup), or a
single value the old code reads off the screen (a count, a price, a mode's name) beside the same value from data.
Log a result only when its words change, so a menu rebuilt every second doesn't flood the log, and print the counts
per screen when the game quits. This is also how to keep converting while nobody can test: everything new only
logs, so nothing players hear changes until the logs say it may.

**Find a typed replacement for a scene path from the log.** A path like `Root/ButtonManager` names objects in the
game's layout, not classes, so the game's code doesn't say what to use instead. Log, the first time each path is
used, what it found and the component types on it and its parents; the typed field or component to use instead is
usually one of them.

**Read the setter, then mirror it.** For each text the old code reads off the screen, find the one game method that
writes it (decompile, search for `field.Text =`) and repeat what it computes from data: a record's name, a formatted
count, a fixed game string. When the game writes one of a few values at different moments (a matchmaking title that
changes once an opponent is found, a locked wing's "coming soon" or "requires" label), compare against those
candidates; say in the notes that this is weaker than one computed value. When a widget draws its text from bound
data, gather the titles and texts of every data model bound under it and compare the screen's texts with them as a
set. When the value only exists as an argument the game passes (the number of packs opened at once), a prefix hook
that just records it is enough.

**Shadow a narrator at the old one's moments.** A new narrator that polls the game describes different stretches of
time than the old one, so their sentences never line up. In shadow mode, take the new narrator's snapshot exactly
where the old narrator takes its state (Hearthstone: the end of each task list), record the old one's sentences where
it actually speaks them (its narration also speaks outside that step: the turn start, lines held back for a banner),
and compare a whole turn's sentences at once, split into sentences, in any order, counting repeats: the two can still
place a sentence one step apart (the old one says the turn once the main step is ready, the new one as soon as the
turn number changes). Log what only one of them said; never speak the new one's.

**Move a reader's wording off its reader object before replacing it.** Old readers often keep their wording in
methods of a class that also holds navigation state. Copy the wording into plain functions of the game's object, branch
by branch, and run them beside the old reader on every read: a "same" in the logs proves the copy, and the old class
can then go without the words changing. Guard the comparison so it can never interrupt the old reader.

**Measure the conversion in every build.** Count the places that read the screen (drawn text, objects found in the
scene, button states, the pointer's position) and the places that read data (entities, tags, managers, data models),
per area of the mod, and print the change since the last build (Hearthstone: `rewrite/tools/measure.py`). The counts
are estimates from matching code; the trend is what matters, and each area's screen reads should reach zero when its
screens are rebuilt.

**Let a report say when the old code can go.** Before deleting the old readers, put two lists side by side. From
players' logs: each screen's comparisons (same, different, couldn't be read), which kinds of step differ, and every
fallback, with the days played (log each session's date). From the source: everything still tied to the old code (its
folder, its drivers and hooks, the old classes the new code still uses, the comparisons and fallbacks left). A screen
switches when its comparisons only say "same"; the old code goes once nothing is tied to it and a week of play shows
no fallback (Hearthstone: `rewrite/tools/retire-report.py`).

**Keep other people out of the log.** Players attach their logs to public bug reports. Replace other players' names
(friends, opponents, anyone shaped like a BattleTag), chat and anything typed as each line is written, and again when
the log is sent.

**Measure responsiveness from the same log.** Timestamp every key press and every utterance
to the millisecond. The gap from a key to the first utterance after it is the mod's own
delay (the screen reader adds its own on top); the gap from a screen change to its first
utterance is the time to open that screen. Group by key: reading keys should be near zero,
and keys that ask the game to act wait for the game, which is expected. In Hearthstone
(2 December 2026, 15,000 presses): reading keys 0–1 ms for 90% of presses, Enter a median of
44 ms, actions that wait for the server about 0.4–0.5 s; menus spoke 0.1–0.7 s after
loading, a match about 2 s (mostly the game's own loading).

---

## 13. Further reading

- `rewrite/README.md` — how this mod applies the rules above: the patcher, the hooks, the
  snapshot and the screens, and how to build it
- `rewrite/Mod/hooks.txt` — every install-time hook the mod uses (sections 17 and 19)
- `rewrite/porting-checklist.md` — every place the old mod made accessible, and how the
  rewrite covers it (section 18)

---

## 14. Building a mod for macOS

Proven on Hearthstone (Unity 6000.3, Mono, arm64 native, November 2026). Each item says how it was proven.

### Identify the target first

- **Engine, backend, architecture.** A Unity Mono game has managed assemblies in
  `<Game>.app/Contents/Resources/Data/Managed/` (`Assembly-CSharp.dll` holds the game's code). IL2CPP games have
  no such assemblies and need a different approach. Check the executable's architecture (`file`, `lipo -info`):
  a native arm64 game runs the mod's managed code natively; native helpers must match the process architecture.
- **Signing.** `codesign -dv --verbose=4` on the app. Hearthstone is signed without the hardened runtime (flags
  0x0), so a changed managed assembly loads without re-signing. A hardened or library-validated game may refuse a
  changed file or an injected library: find out before designing the installer.
- **The runtime is trimmed.** Unity ships a cut-down mscorlib. Methods that exist in .NET Framework may be
  missing at runtime, and the failure is a `MissingMethodException` the first time that line runs. Found missing
  in this project: `Assembly.GetType(string, bool)`, `MethodBase.GetMethodBody` (which Harmony needs),
  `ConditionalWeakTable.GetValue` / `GetOrCreateValue`, `File.WriteAllLines(string, string[])`
  (and, at compile time against the .NET Framework 4.7.2 reference assemblies, `string.Contains(char)`). **Fix: a reference check at build time** that resolves every member the mod uses
  against the game's own `Managed/` libraries and fails the build on a miss (see section 17).

### Loading the mod

- **Harmony is not an option on a trimmed runtime.** It needs `GetMethodBody` and similar (133 missing references
  in Hearthstone's libraries). Patch at install time instead (section 17).
- **Smallest possible bootstrap.** The patcher adds one class to the game assembly and one call at the end of an
  early startup method (Hearthstone: `HearthstoneApplication.Awake`). The bootstrap loads the mod's own DLL from a
  folder outside the app bundle and calls its entry point. Everything else lives in the mod's DLL, which can be
  rebuilt without touching the game file.
- **Keep the game file's identity.** Keep the original module version id (MVID) in the patched file, so tools
  that identify the clean file still recognise it.
- **Prove it through the normal launcher.** Starting the executable directly is useful for a load test, but a
  game may quit early without its launcher's arguments (Hearthstone stops at "Loading DBF" without Battle.net).
  That isn't the mod: check the log for exceptions before blaming it.

### Speech

- **VoiceOver announcements** (an accessibility announcement posted from the mod): VoiceOver speaks them in the
  user's own voice and settings. VoiceOver cuts off its current speech when a new one arrives and can't say when
  it has finished, so queued messages must wait about as long as the text takes to say.
- **VoiceOver through AppleScript** (`tell application "VoiceOver" to output`): needs "Allow VoiceOver to be
  controlled with AppleScript" in VoiceOver Utility. A fallback when announcements are unreliable.
- **System voice** (`NSSpeechSynthesizer`): the fallback when VoiceOver isn't running, like SAPI behind Tolk on
  Windows. Its speed must be the mod's own setting; copying VoiceOver's rate made it about three times too fast.
- Let the player switch backend and speed in game, log every utterance (`SAY` lines), and pace narration through
  one queue so the game waits while the mod speaks.

### Input

- **Take keys inside the game's own input update,** not in a separate per-frame script. A separate script runs at
  a different point in the frame, so a simulated click can land before the game has seen the new mouse position,
  and the game's own shortcuts (Escape and the like) still run alongside the mod's. Hook the game's input update:
  let text boxes have the keys first, then the mod, and skip the game's shortcuts (section 17).
- **A simulated mouse** goes first in the game's input list, so the game reads its position and clicks as if they
  were real. It's the most faithful way to act, but fragile: prefer calling the method the game's button calls,
  and click only where no method exists.
- Leave VoiceOver's modifier keys and system shortcuts alone, and give the keys back when a text box closes (a
  safety net that notices a text box gone for 60 frames proved necessary).

### Installing and recovering

- **Check the game isn't running** before replacing anything; never replace a file the game has open.
- **Keep a clean copy of the game file per game build** (by checksum), stage the patched file, verify it, then
  replace by copy-then-rename. An interrupted install must leave either the old state or the new one.
- **Launchers restore files.** Battle.net replaces a changed game file when it checks or updates the game. A small
  background helper (a launchd agent) that reinstalls the mod after a restore keeps it working, and must recognise
  the mod's own files (by checksum) so it never overwrites something it doesn't know.
- **Settings and logs outside the app bundle,** in a folder the installer creates. Provide `install`, `back` (to
  the previous mod or the clean game) and `status`, and say what happened in plain words.

## 15. Building a mod for Windows

Proven on Hearthstone (released for Windows in December 2026, built and packaged on the Mac):

- **The same managed code.** The patcher, the hook manifest, the bootstrap and the mod's DLL are the same files as on
  the Mac; the patcher is published as a self-contained Windows program. Run the reference and IL checks (section 17)
  against a copy of the Windows game's own libraries, and keep that copy current: an old one fails on every member a
  newer game added. Harmony may work on Windows' runtime, but one method for both platforms is simpler.
- **Speech:** Tolk (NVDA, JAWS and others) with SAPI as the fallback, its DLLs installed with the mod outside the game's
  folders, so a game update or a launcher repair never removes them. Interrupt the screen reader on a new keypress
  (SAPI doesn't do it by itself). If no screen reader answers when the game starts, keep checking: one that starts
  later should take over from SAPI, or the player is left with the Windows voice for the whole session.
- **Installer and helper:** a PowerShell script started from a `.cmd` file. The background helper is a scheduled task
  that runs with the system account at startup and log-on (with the installing account's rights, putting the mod back
  was refused), from its own copy under `C:\ProgramData`, because the launcher can empty the game's folder.
- **Files:** Windows locks a DLL the game has open. Close the game the game's own way, end it if it's still open
  after about 10 seconds, then replace the file. Antivirus can quarantine a patched assembly or an unsigned patcher;
  say so in the install notes. Launchers' "repair" restores the original file, as on the Mac.
- **Keep platform code at the edges** (section 16) so the Windows port is a new speech backend, new paths and a
  new installer, not a second mod.

## 16. Shared code between platforms

- Keep snapshots, navigation, focus restoration, action outcomes, and speech requests in a
  portable core. Map physical keys to logical commands at the platform boundary. Keep game
  bindings separate from platform adapters and reuse them where signatures and behavior agree.
- Keep loaders, native speech, paths, installer behavior, and package contents in platform
  code. On Windows, verify the runtime and process architecture, then prove loader startup
  through the normal launcher and test the selected screen-reader backend and speech
  interruption by ear.
- Exercise navigation and action feedback using plain snapshots and a speech recorder so
  core behavior can be checked without a native screen-reader backend.

## 17. Hooking a Unity game at install time

How the Hearthstone rewrite hooks the game without Harmony. The patcher is a small Mono.Cecil program; the
manifest is a text file the mod ships.

### The manifest

One line per hook: `id`, `prefix | postfix | both`, the type, the method, and the parameter types as Cecil writes
them (nested types with `/`, generics as ``List`1<T>``, `-` for none). A `call` hook has two more fields: the callee
as `Type::Method`, optionally with `#count` (how many such calls the method must contain), and its parameter types.
Rules:

- **Each hook must match exactly one method.** Zero or several matches refuse the install (or, after a game update,
  skip that hook and report it; section 19). The patcher lists the overloads it found, which makes most fixes a
  copy-paste.
- **Every hook's installation is recorded** in the patched file (a constant listing the installed ids), and the mod
  logs each hook's first runs. A hook that installed but never runs is visible in the log.

### What a hook can do

- **Prefix:** runs before the method with the instance and the arguments, and can skip the original. A skipped
  method returns its type's default, or a value the prefix supplies. By-ref (`out`, `ref`) arguments reach a prefix
  as null.
- **Call site** (`call`): every call to one callee inside one method goes through a small shim, added to the
  caller's own class so it may call what the caller may (a shim in the bootstrap class calling a private method
  failed the IL check). The mod gets the callee's instance and arguments and may answer instead of the callee: the
  return value, and new values for by-ref arguments (the shim passes their current values in and writes back what
  the mod set). Anything wrong with the answer (a wrong type) falls back to the real call. Use it when the game
  decides something by asking the mouse inside one method. Hearthstone's card drops ask "is the pointer over the
  board?", "is the card over the deck?", "which buy target is under it?"; the mod answers only while it's dropping a
  card itself, so where the card lands no longer depends on screen size, window or how far the card has followed
  the pointer. Answering the question beats hooking the callee itself, which the game calls every frame from
  everywhere.
- **A value type you can only read** (Unity's `RaycastHit.point` has no setter in the shipped library) can be filled
  through its private field on the boxed copy (`FieldInfo.SetValue` on the boxed object), which the shim writes back.
- **Postfix:** runs at every return with the arguments and the result. "Every return" matters: a postfix also runs
  on early-return paths where the original code never reached the line you're imitating, so check the state it
  needs (a dialog really shown, a result really true).
- **Generic methods** can be hooked (their generic-typed arguments are boxed, which is valid for any type). Methods
  of generic types are refused.
- **Required and optional hooks.** Core features declare the hooks they need and are switched off with a logged
  reason when one is missing; everything else is optional, so a game update loses only the action whose hook broke.

### Checks on every build

1. **Hooks resolve** against the clean game file (the manifest applied for real to a copy).
2. **IL verification** (Microsoft.ILVerification) of every changed method against the original: zero new findings.
   Prove the checker works by building a deliberately broken patch once.
3. **Reference check** of the mod's DLL and of the patched game file against the game's own libraries.
4. **Name check** of every member the mod reads by reflection, by kind: a plain name must be a field, `method:` a
   method, `property:` a writable property. A field the game turned into a property is the kind of change that
   passes an existence check and breaks the first real use (it broke every narration line in the first match).
   The same table runs again at startup, by feature, and an F-key speaks the verdict.

### Calls the game makes inside coroutines and callbacks

Code inside a coroutine (`IEnumerator`), a job, a lambda or a widget callback can't take a hook at the exact line.
Patterns that worked, in order of preference:

1. **Hook the ordinary method the coroutine calls just before or after** the point you need
   (`MessageModal.SetMessageList` for news messages; `Hub.RegisterEventListeners` for "main menu ready").
2. **Register your own callback right after the game's** from a postfix (a widget's "done changing states"
   listener runs in registration order, so yours runs straight after the game's).
3. **Detect the moment from game state each frame:** a loading flag turning false, a coroutine field becoming
   null, an animation flag turning off after having been seen on. Require the "on" state to have been seen first,
   or the check fires before the coroutine has even started.

Audit for double announcements afterwards: a frame check plus a hook can both fire for the same moment.

## 18. Porting a mod that edits the game directly

The old Hearthstone Access edited the game's own classes (287 of them) and recompiled the assembly. The rewrite
runs that mod's code unchanged where possible, from its own DLL:

- **Copy the mod's own files** and compile them against the clean game. Every compile error is one of a few kinds:
  a private member the old mod made internal (read it by reflection: `.Field<T>("name")`, a cached method call),
  a member the old mod added to a game class (write it as an extension method from the old source), or a type it
  made implement its interfaces (an adapter object, below).
- **Move each game class's mod block into its own class** beside the game object: properties at the top read the
  game's private fields, the block's code follows unchanged. One adapter per game object where the focus stack
  compares identity (dialogs, product pages), kept in a weak table.
- **Each line the old mod inserted into a game method becomes a hook** with the same timing (prefix for "before",
  postfix for "after"), or one of the coroutine patterns above.
- **Keep an inventory.** A script that compares the old mod's tree with the plain decompile lists every changed
  class and how much of it is accessibility code; tick each one off as hooked, read directly, or deliberately left
  out. "Read directly" can still hide a missed call, so each area is confirmed by playing it.
- **Values the old mod kept in new fields** (a cost, a flag set when an actor loaded) are worked out again when
  read, or captured by a hook where the game computed them.
- **Never publish the decompiled game.** The old mod's tree contains it; it stays a private local reference.

## 19. Surviving game updates

1. **Keep installed changes small and reversible.** If installation patches a game file,
   require a unique compatible target, stage and validate the result, check that the game
   is closed before replacement, and keep a clean backup for that build. Verify retry
   and rollback behavior.
2. **Check compatibility by feature.** Record the game build, resolved signatures, patch
   installation, and execution of critical hooks. Keep unrelated features usable when
   optional hooks fail. Explain missing capabilities before the player starts a flow
   that depends on them.
3. **Verify behavior against game state.** A method with the same signature can change its
   behavior. Recheck availability at activation, and distinguish pending, confirmed, and
   failed results.
4. **Re-patch automatically after an update.** When the launcher installs a new game build, the helper takes the
   new clean file, applies the manifest leaving out hooks that no longer match, verifies the result and writes a
   report of what was left out (and speaks its summary). The fix is then a manifest edit, not an emergency. A `call`
   hook with `#count` counts as not matching when the game adds or removes such a call, since the method's logic
   changed.
5. **Don't redo what hasn't changed.** Preparing the same game file again on every reinstall took 8 of an update's
   10 seconds on the Mac and about 30 on Windows. Key the prepared file by the clean file's checksum, the hook list's
   checksum and the patcher's own source checksum, and reuse it when all three match.
6. **Self-updates need a public release feed.** An updater that reads a GitHub repository's latest release gets
   404 from a private repository (without a token, which a mod mustn't ship). Keep the asset names fixed, and never
   mark a one-platform release as the latest when the other platform's updater reads it.
7. **Demonstrate update recovery.** Use the normal launcher and run the same accessibility
   flow on two game builds with the same mod. Record what recovered automatically and
   what needed a binding change in the project's plan or test notes.

## 20. Spoken text the player can change

Players reword messages (shorter, clearer, or in their own language), so treat every
sentence the mod says as data:

1. **One lookup for everything spoken:** `Get(key, englishFallback, args...)` checks the
   player's own wording first, then the shipped catalog, then the English written beside the
   code. The code stays readable, and a missing or broken catalog never silences the mod.
2. **Whole sentences with numbered parts** (`{0}`), and plurals in the catalog's own rule
   syntax, never sentences glued together from fragments: another wording may need the
   parts in another order.
3. **Extract at build time.** A small script reads every call, records the key, the English
   and a plain name for each part (from the argument expression: `[card name]`,
   `[number]`), and stops the build when one key has two wordings or a part has no
   argument to fill it. The editor lists that file next to the catalog.
4. **The editor speaks the player's language:** friendly part names in, placeholders and
   plural rules back out; messages only the other platform says are hidden.
5. **Keep out of it:** log lines, key names, and words the mod uses to recognise the game's
   own text. Rewording those would break matching rather than change speech.

## 21. Acting on the game's own state, not just what's on screen

Most "the mod went silent" and "the game froze" reports trace back to the mod acting a moment before or after the
game is ready:

1. **Take text when it's read, not when the screen is made.** A screen's texts are often written a frame or a
   coroutine later. A reader built from on-screen texts when the screen opens can be empty, and an empty reader that
   holds the keys makes them all silent. Build the lines when the player asks for them, and fall back to the same
   text from the game's data while the screen is still blank.
2. **Wait for the game's own "shown" state before taking input.** Loading isn't enough: many screens finish setting
   up when their camera move ends (Hearthstone's PackOpening makes its pack opener only then). Read the private flag
   the game sets (`m_shown`, the object it creates) and say "Please wait" until then. Have a time limit, or a
   fallback when a game update renames the flag, so a screen is never left unread.
3. **Press buttons the way a click does.** Clicking a button checks whether it's enabled; calling its handler
   directly doesn't, so a second key press can start a game or a scene change twice. Use the button's own press
   (Unity UI: `TriggerRelease`) where there is one; where the mod must call the handler, check the game's "busy"
   state first (scene change under way or queued, matchmaking) and do what the click would have done around it
   (a click blocker switched on, a button disabled).
4. **When the game throws part way through an action, undo the half it did.** Find what the action changes before
   the line that failed (a pack picked up, notifications paused) and put it back, then tell the player to try again.
   Otherwise the half-done state blocks every later attempt and looks like a freeze.
5. **Read text the way the game draws it.** UI texts can hold the name of a translated string, looked up only as
   they're drawn (Hearthstone's `UberText.GameStringLookup`). Do the same lookup before speaking, or the player hears
   internal names like "GLUE HEROIC BRAWL RULES TITLE".
6. **Check what a buy button will really do before pressing it.** A game can keep its "pay with premium currency"
   button on when the player can't afford it, and pressing it then starts selling them more (Hearthstone asks "Get
   more Runestones?" and opens the page that sells them). Read the exact price the button's handler will charge (the
   same lookup it does), use the game's own shortfall test, offer the option only when nothing more would be bought,
   check again in the moment before pressing, and never press a real-money button.
7. **Build lists from the game's data, one row per thing listed.** A list the game virtualizes keeps objects only for
   the rows on screen, so reading its widgets misses rows. One person can be in two of the game's lists (Hearthstone's
   friends and recent players): build one list from the data, keyed by the person, and sort it with the game's own
   comparison (hooked), so the order matches what sighted players see, with any other order as an option.
8. **Time the mod's own waits in real time.** Anything that changes the game's clock (`Time.timeScale`: a speed
   setting, a slow-motion effect) makes a wait measured in game time end early or never. Speech pacing, "check again
   in two seconds" and expiry times use `Time.realtimeSinceStartup`.
9. **A destroyed Unity object equals null only through `==`.** `?.`, `??` and `is null` treat it as alive; compare
   Unity objects with `==` before using them.
10. **Decide by the player's choice, not by where the pointer is.** A simulated pointer works until the screen differs
   (window size, resolution, a card that hasn't caught up with the pointer yet). Where the game asks the
   pointer a question, answer it from what the player chose (section 17, call hooks), and keep the pointer only as the
   fallback when the hook is missing.
11. **Say when an action did nothing.** After an action that can fail without a word from the game, check whether
   anything came of it (a move sent, a message shown, a target or choice asked for next); if not, say the mod's usual
   "didn't accept that" message, so the player doesn't wait for something that isn't coming.

## 22. Choosing how to mod a new game

Most of the time on a new game goes to finding a way in. These checks take minutes each and can rule a method out
before any code is written.

### What the game is built with

| Look for | What it is | Way in |
|---|---|---|
| `Managed/Assembly-CSharp.dll` (Windows: `<Game>_Data/Managed/`; Mac: `<Game>.app/Contents/Resources/Data/Managed/`) | Unity, Mono | Install-time patching with Mono.Cecil (sections 14 to 19): proven on Mac and Windows. Harmony (BepInEx) on Windows when the runtime allows it. |
| `GameAssembly.dll` / `.dylib` and `global-metadata.dat`, no `Managed/` | Unity, IL2CPP (compiled to native code) | Not proven here. Windows: BepInEx 6 or MelonLoader with Il2CppInterop. Mac: no settled loader; expect weeks, or pass. |
| .NET assemblies beside the executable (XNA, FNA, MonoGame) | .NET | The game's own mod loader (often Harmony) if it has one, else Cecil patching as in section 17. |
| `.pck` files | Godot | C# builds ship .NET assemblies (as above); script-only builds need the engine's own scripting. Not proven here. |
| A large native executable with `Content/Paks/*.pak` | Unreal | Not proven here (UE4SS on Windows). |

### Checks before writing code

- **Architecture:** `file` or `lipo -info` on the executable. A native arm64 Mono game runs the mod's managed code
  natively, but runtime code patching (Harmony's detours) fails there: Apple Silicon doesn't allow writable
  executable memory.
- **Signing (Mac):** `codesign -dv --verbose=4`. No hardened runtime (flags 0x0) means a changed managed file still
  loads; the hardened runtime or library validation may refuse a changed file or an injected library.
- **The runtime's gaps:** run the reference check (section 17) on Harmony's DLL against the game's `Managed/`
  folder. Hearthstone's trimmed runtime lacked 133 members Harmony uses, which settled the Mac method in an hour.
- **The launcher:** does it put files back (Battle.net repair, Steam's file check)? Plan the background helper
  (section 14) from the start.
- **Online play and anti-cheat:** read the game's rules on modding, and look for anti-cheat (integrity checks, a
  kernel driver) before anything else.
- **An existing mod to port?** Inventory what it changed (section 18) before designing anything new.

### Reading the game's code

- **Decompile one method at a time, offline,** with ICSharpCode.Decompiler (ILSpy's engine, a NuGet package): a
  console program of about 40 lines takes the game file, its `Managed/` folder and a type and method names, and
  prints C#. It always matches the installed build; a decompiled tree goes stale with every game update. Keep the
  output out of the repository and never publish it.
- **Find the method that decides, then read what it asks.** For "where does a dropped card go", that's the drop
  method, and its questions (a raycast, an area test, a list of options) are the hook points (section 17), not the
  widgets that draw the result.

### How the mod acts, in order of preference

1. Call the method the game's own button calls (section 3, Commit), after the checks the click would have made
   (section 21).
2. Where the game decides by asking the pointer, answer that question with a call hook (section 17).
3. A simulated pointer and click, only where neither exists, with the aim checked before clicking and the outcome
   checked after (section 21).

## 23. Sharing the source without the private parts

- **Make the shared copy with a script, never by hand.** Copy from an explicit list of what's left out (anything kept
  private, decompiled game code, private notes, the script itself), reword the comments and build steps that name
  what was left out, and fail if any forbidden name is still in the copy. Then build the copy in a clean folder to
  prove it builds on its own.
- **Push it as a fresh commit,** not the private history: history keeps every file ever committed.
- **A shared repository has other writers.** Pull first, keep files others added, delete only what you removed
  yourself, and never force-push without asking.
