# Hearthstone Access for Mac: the mod

Hearthstone Access for the Mac, made without editing the game's code (the same mod file also runs on Windows). It
runs Hearthstone Access build 54's own code for every screen build 54 read (matches, Battlegrounds, Arena,
adventures, Mercenaries, the collection, the shop and the other menus), so it says the same things in the same
words, and adds screens of its own for what that code can't reach. The design it follows is in
[../ARCHITECTURE.md](../ARCHITECTURE.md); what changed in each version, in players' words, is in
[../changelog.md](../changelog.md).

## How it works

- **One small change to the game.** `hsa-patcher` adds a class `HearthstoneAccessBootstrap` to a *clean* game
  assembly and calls it at the end of `Hearthstone.HearthstoneApplication.Awake`. It loads
  `Accessibility/HearthstoneAccess/HearthstoneAccess.dll` and calls `HearthstoneAccess.Entry.Start()`, all inside
  try/catch. Everything else lives in the mod's own file.
- **Install-time hooks instead of Harmony.** The game's mscorlib is trimmed by Unity (no `MethodBase.GetMethodBody`
  and ~130 other APIs Harmony needs), so runtime patching can't work. `hsa-patcher` applies the hooks listed in
  `Mod/hooks.txt` when it patches the game file (prefix that can skip the original, postfix that sees the result),
  checks them with Microsoft's IL verifier, and `Mod/Hooks.cs` connects the mod's handlers at startup. Most features
  still use the game's own listener APIs and data snapshots; hooks are for what those can't see.
- **Build 54's own code.** `Mod/Classic` is Hearthstone Access build 54's code, with the Mac port's changes. What the
  old mod did by editing the game is done by the install-time hooks named `classic-*` and `addon-*` in
  `Mod/hooks.txt`, driven from `Mod/ClassicHooks.cs` (matches) and the other `Mod/Classic*.cs` files (one per area:
  menus, collection, Battlegrounds, Arena...), and by the stand-ins in `Mod/Classic/Compat.cs` and `ClassicGame.cs`.
- **The rewrite's own screens, from data.** `Screens/DialogScreen.cs` reads the dialogs build 54 doesn't, and F5
  (`Screens/ScreenReview.cs`) reads whatever is on the screen, in build 54's screens too. If a game update breaks a
  hook or a game name build 54's code needs, `Screens/MatchScreen.cs` (a match) and `Screens/PlayScreen.cs` (the
  play menu) take over, and the log says why. These screens touch game types only through `Game/GameBinding.cs`,
  which captures a `MatchSnapshot` (entities, zones, the server's options and choices) ten times a second; screens
  build rows from it, and the narrator compares consecutive snapshots to say what happened.
- **Actions through the game's own entry points** (in the rewrite's own screens): `InputManager.DoNetworkResponse`
  (what a click on a card, target or choice calls), `DoEndTurnButton`, `MulliganManager.ToggleHoldState` and the
  mulligan button's handler, `EndGameScreen.ContinueEvents`, `GameMgr.FindGame` (as the deck picker's Play button).
  Each is verified afterwards from game state (`Core/PendingActions.cs`).
- **Speech** is the Mac port's tuned `MacSpeech` (VoiceOver announcements, system-voice fallback, Shift+F9–F12), or
  Windows speech, with the player's own wording from `macos-phrases.txt`. Messages use Hearthstone Access's
  `ACCESSIBILITY.txt` tags, so wording and translations carry over; the rewrite's own messages are
  `ACCESSIBILITY_REWRITE_*` keys with their English wording in the code (`app/make-rewrite-messages.py` lists them).

## Layout

| Path | What |
| --- | --- |
| `Core/` | Portable code, no Unity: rows, navigator (zones and menus), pending-action checks, text catalog, keys, and small rules with tests (`AbilityChoice`, `LogText`...). |
| `Mod/` | The mod: `Entry`, `AccessBehaviour` (per-frame driver: speech, keys, which screen is active), `Classic/` (build 54's code) and the `Classic*.cs` files that drive it, `Game/` (binding, snapshot, narrator, descriptions), `Screens/`, `Platform/` (Mac and Windows speech, phrases, keys, strings), `SelfTest` (F2), `ModLog` and `LogPrivacy` (the log, without other players' names), `LogReport` (bug reports), `hooks.txt`. |
| `Patcher/` | `hsa-patcher`: `inspect`, `patch` (with hooks), `verify`, `ilcheck`, `refcheck`, `has`, `addon-hooks`. |
| `Tests/` | Tests for `Core` and the narrator, with plain snapshots and a speech recorder (`dotnet run`, or `./build.sh`). |
| `install/hsa-rewrite.sh` | `status`, `install`, `back` (the build you had before), `clean` (the original game file), and `prepare` and `update-game` for the app and its background helper. |
| `app/` | The Mac apps (`make-app.sh`): the installer with its background helper and updater, and the GitHub release page (`release/`). |
| `windows/` | The Windows installer and app (`build-windows.sh` makes the package). |
| `tools/` | Developer tools: the GitHub issues with players' logs, and comparisons with build 54's source (see below). |
| `porting-checklist.md` | Every place build 54 made accessible, and how the rewrite covers it (none is left open). |
| `build.sh` | Builds everything, checks it against the game's own libraries, runs the tests, makes `dist/HearthstoneAccessRewrite`. |

## Build and install

You need a Mac with Hearthstone in `/Applications/Hearthstone` and Hearthstone Access for Mac installed: the build
checks the mod against the clean game file the installer keeps, and copies Hearthstone Access's sound cues and
message catalog from the game folder. Also the .NET 8 SDK and Python 3; the Mac apps need Xcode's command line tools.

```bash
./build.sh
```

Then, with Hearthstone closed:

```bash
dist/HearthstoneAccessRewrite/hsa-rewrite.sh install
```

Go back to the build you had before at any time (Hearthstone closed):

```bash
dist/HearthstoneAccessRewrite/hsa-rewrite.sh back
```

After `./build.sh`: `app/make-app.sh all` makes the Mac apps, and `./build-windows.sh` the Windows package.

The log is `/Applications/Hearthstone/Accessibility/HearthstoneAccess/HearthstoneAccess.log`. Create
`verbose-log.txt` in that folder for step-by-step lines.

## Keys

Build 54's keys, unchanged: F1 says them on every screen. The rewrite adds F2 (self-test: a spoken verdict, the game
version, the process architecture) and F5 (read everything on the screen), and keeps the Mac port's F3 (mod
options), Shift+F9 voice, Shift+F10 restart the system voice, and Shift+F11/F12 speech timing or speed.

The rewrite's own screens, when they're up:

- Dialogs: the text is read, Up/Down move between the text and the buttons, Enter presses, Backspace or Escape
  cancels.
- The fallback play menu: Up/Down, Home/End, Enter. The first row switches the mode (practice against the computer
  or casual); the rows after it are your decks. Backspace cancels a search.
- The fallback match screen: C hand, Shift+C count the opponent's hand, B your minions, G the opponent's minions,
  V your hero, F the opponent's hero, R / Shift+R hero powers, W / Shift+W weapons, S / Shift+S secrets,
  A / Shift+A mana, D / Shift+D decks. Left/Right move between cards, Up/Down read the card line by line
  (Shift+Down reads the rest), Home/End, Tab / Shift+Tab next card that can act (in a prompt: back to the prompt).
  Enter acts: plays a card (a minion asks where it goes: Left/Right, Enter), attacks with a minion or hero, uses the
  hero power, chooses a target or a choice. Space marks a mulligan card; Enter confirms the mulligan. Backspace
  cancels targeting or placement. Y opens the play history (Up/Down, Backspace closes). E ends the turn (asks first
  if you still have plays; Enter or E confirms, any other key cancels), Shift+E without asking. I reads the card's
  text. On the end screen, Enter continues.

## Comparing with build 54's source

`tools/port-inventory.py`, `callsites.py`, `corohooks.py` and `hook-timing.py` compare the rewrite with build 54's own
source. They need a git clone of the decompiled game with build 54's changes on a branch (what they call "the private
bundle"), which isn't included: it's the game's code. Hearthstone Access makes its own decompiled copy with its dev
tools (https://github.com/antonshusharin/DevTools). Some of these tools print excerpts of the game's code: never
share their output, or the clone.
