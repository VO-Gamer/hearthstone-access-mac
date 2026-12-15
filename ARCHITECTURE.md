# Windowless Accessibility Architecture

**The standard this mod follows, kept as a template for accessibility mods in general.**

Derived from RimWorld Access, hardened on Plague Inc: Evolved, and applied from day one to
Scritchy Scratchy, Unfair Flips, Inscryption, BTD6 and Split.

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
```

Note what is absent: no widget reference, no `Text`, no `Button`. If a row needed one, the
model would be coming from the UI again.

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
- **No wrap at the edges** — say `"Top."` / `"Bottom."`. Wrapping destroys the sense of length.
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

Not yet proven in this project; the official Hearthstone Access is built for Windows by recompiling the game
assembly. What carries over unchanged and what to prove:

- **The same managed code.** A Unity Mono game ships the same kind of `Managed/` assemblies on Windows, so the
  install-time patcher, the hook manifest, the bootstrap and the mod's DLL work unchanged in principle. Prove it by
  running the reference check (section 17) against the Windows build's own libraries: the trimmed runtime may
  differ between platforms.
- **Harmony may work on Windows** where the runtime isn't trimmed the same way. Check before relying on it; the
  install-time hooks work on both, so one approach for both platforms is simpler.
- **Speech:** Tolk, which drives NVDA, JAWS and others, with SAPI as the fallback. Interrupt the screen reader on a
  new keypress (SAPI doesn't do it by itself).
- **Files:** Windows locks a DLL the game has open, so the installer must refuse while the game runs. Antivirus can
  quarantine a patched assembly or an unsigned patcher; say so in the install notes. Launchers' "repair" restores
  the original file, as on the Mac.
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
them (nested types with `/`, generics as ``List`1<T>``, `-` for none). Rules:

- **Each hook must match exactly one method.** Zero or several matches refuse the install (or, after a game update,
  skip that hook and report it; section 19). The patcher lists the overloads it found, which makes most fixes a
  copy-paste.
- **Every hook's installation is recorded** in the patched file (a constant listing the installed ids), and the mod
  logs each hook's first runs. A hook that installed but never runs is visible in the log.

### What a hook can do

- **Prefix:** runs before the method with the instance and the arguments, and can skip the original. A skipped
  method returns its type's default, or a value the prefix supplies.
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
   report of what was left out (and speaks its summary). The fix is then a manifest edit, not an emergency.
5. **Demonstrate update recovery.** Use the normal launcher and run the same accessibility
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
