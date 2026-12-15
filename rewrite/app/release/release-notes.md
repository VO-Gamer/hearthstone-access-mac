Hearthstone Access for Mac, @APP_VERSION@. An unofficial Mac version of Hearthstone Access, the screen reader mod for Hearthstone.

## Downloads

- **Hearthstone-Access-for-Mac.zip**: the mod and its installer app, for Mac.
- **Hearthstone-Access-for-Windows.zip**: the same mod and its app, for Windows (a test build).
- SHA256SUMS.txt: their checksums.

## What's new in @APP_VERSION@

- Battlegrounds Duos: passing a card to your teammate now works. Space asks "Pass (card)?", and Enter or Space passes it ("You passed (card) to your teammate."); any other key keeps the card. If the game won't take it, you hear why, such as not having enough gold. Before, Enter put the card back in your hand without a word.
- Battlegrounds rewards track: "Claim rewards" can no longer leave the journal silent with every key ignored. If the game doesn't hand out the reward, you hear "The game didn't hand out that reward. Try claiming again." and you're back on the track.
- Mercenaries battles: an ability is said as soon as it starts ("Your Bru'kan used Chain Lightning on Your opponent's Niuzao"), and what it did when it lands. Before, nothing was said until the animation had finished.
- Spectating a Mercenaries battle: you're no longer told to choose mercenaries or abilities, which only the player can do.

The full list is in changelog.txt in the download.

If you have an earlier version: quit Hearthstone and open the Hearthstone Access app to update (while Hearthstone is closed, the background helper also installs it by itself within a few hours). If the game is working, "Check for a newer version of Hearthstone Access" in the mod options (F3) does it too.

If Hearthstone Access says it didn't finish updating: quit Hearthstone, open the Hearthstone Access app and choose Repair Hearthstone Access. If the app says macOS stopped it from changing Hearthstone, follow its steps to turn on Hearthstone Access Helper in Privacy & Security, App Management.

## Installing

1. Quit Hearthstone.
2. Unzip Hearthstone-Access-for-Mac.zip and open the Hearthstone Access app. The first time, macOS blocks it because the app isn't notarized by Apple: choose Done, open System Settings, then Privacy & Security, choose Open Anyway near the bottom, and open the app again. The read me in the download has the details.
3. Choose Install. When it says it's done, press Play in Battle.net.

On Windows: quit Hearthstone, unzip Hearthstone-Access-for-Windows.zip and open Hearthstone Access.exe. If Windows says "Windows protected your PC" (the app isn't signed), choose More info, then Run anyway. Choose Yes when Windows asks for administrator rights, then Install. If the official Hearthstone Access is installed, use Scan and Repair in Battle.net first. The read me in the download has the details.

## What you need

- Hearthstone installed through Battle.net, in the Applications folder.
- A Mac with macOS 12 or later (what Hearthstone itself needs). Apple silicon and Intel Macs are both supported; Intel Macs haven't been tested yet.
- VoiceOver, or the Mac's system voice.
- On Windows: Windows 10 or 11, Hearthstone installed through Battle.net, and NVDA, JAWS or another screen reader (or the Windows voice).

## Good to know

- This isn't made, checked or supported by the Hearthstone Access team or by Blizzard. Please report problems on this project's Issues page, not to them.
- Most of this version's changes haven't been tried in a game yet (the Arena, the 2v2 Tavern Brawl and Mercenaries battles included), and some older parts haven't had much play either (Runestones on the Heroic Brawl sign-up and for adventures, and buying card backs). Please report anything that doesn't read right.
- Checking for a newer version is a plain request to GitHub; nothing about you or your games is sent. To turn it off, put a file named no-update-check in /Applications/Hearthstone/Accessibility.
