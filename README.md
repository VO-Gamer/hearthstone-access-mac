# Hearthstone Access for Mac: source code

The source of Hearthstone Access for Mac, an unofficial Mac version of Hearthstone Access, the screen reader mod for
Hearthstone. It reads the whole game through VoiceOver (or the Mac's system voice): matches, Battlegrounds, Arena,
adventures, Mercenaries, the collection, the shop and the rest of the menus. The same mod also runs on Windows.

This copy: Rewrite 0.3.8, plus the changes under "Unreleased" in changelog.md (made 2026-12-15).

## Credits

All credit for the mod itself goes to the Hearthstone Access team: `rewrite/Mod/Classic` is their code (Hearthstone
Access build 54, with the Mac port's changes), and so are the message catalog and sound cues the build copies from
your install. Their projects: https://github.com/HearthstoneAccess/HearthstoneAccess and
https://github.com/antonshusharin/DevTools. This Mac version isn't made, checked or supported by that team or by
Blizzard Entertainment, so please don't send them questions about it. It was made with the help of AI assistants.

Releases and bug reports: https://github.com/VO-Gamer/hearthstone-access-mac

## What's here

| Path | What |
| --- | --- |
| `rewrite/` | Everything that makes the mod: the mod, its patcher and installer, the tests, the Mac apps and the Windows package. Start with `rewrite/README.md`. |
| `changelog.md` | What changed in each version, in players' words. |
| `ARCHITECTURE.md` | The design the mod follows: read the game's data, not its screens. |

Not included: the game, any of its code (decompiled or not), Hearthstone Access's message catalog and sound cues (the
build copies them from your own install), and the project's working notes.

## Building it

On a Mac with Hearthstone in `/Applications/Hearthstone` and Hearthstone Access for Mac installed, with the .NET 8
SDK and Python 3:

```bash
cd rewrite
./build.sh
```

It builds the mod and the patcher, checks them against the game's own libraries and runs the tests.
`rewrite/README.md` says how to install what you built, and how to go back.

## The game's code

Never add the game's code to this folder or share it. A few developer tools compare the mod with the old mod's source
and need a decompiled copy of the game that you make yourself (`rewrite/README.md`, last section); `.gitignore` keeps
`clean/` and `Decompiled/` out of git.
