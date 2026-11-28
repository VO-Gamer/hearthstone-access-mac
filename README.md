# Hearthstone Access for Mac

An unofficial Mac version of Hearthstone Access, the screen reader mod for Hearthstone. It reads the whole game through VoiceOver (or the Mac's system voice): matches, Battlegrounds, Arena, adventures, Mercenaries, the collection, the shop and the rest of the menus.

All credit for the mod itself goes to the Hearthstone Access team. This Mac version isn't made, checked or supported by that team or by Blizzard Entertainment, so please don't send them bug reports about it: use this project's [Issues page](https://github.com/Cluboftheblindgamers/hearthstone-access-mac/issues) instead. It was made with the help of an AI assistant. The source isn't published for now.

## Download

**[Download the latest version](https://github.com/Cluboftheblindgamers/hearthstone-access-mac/releases/latest)**. On that page, under Assets:

- **Hearthstone-Access-for-Mac.zip**: the mod and its installer app. This is the one you need.
- **Hearthstone-Access-Tracker.zip** (optional add-on): the deck tracker, the game summary, Battlegrounds opponents' last boards and deck sharing in the friends list.
- **Hearthstone-Access-Faster-Animations.zip** (optional add-on): faster animations, or slow motion if you like.

## What you need

- Hearthstone installed through Battle.net, in the Applications folder.
- A Mac with macOS 12 or later (what Hearthstone itself needs). Apple silicon and Intel Macs are both supported; Intel Macs haven't been tested yet.
- VoiceOver, or the Mac's system voice.

## Installing

1. Quit Hearthstone.
2. Unzip Hearthstone-Access-for-Mac.zip and open the **Hearthstone Access** app.
3. The app isn't notarized by Apple, so the first time macOS says it couldn't verify it. Choose Done, open System Settings, then Privacy & Security, and near the bottom choose **Open Anyway** next to "Hearthstone Access was blocked". Enter your password, open the app again and choose Open Anyway once more.
4. Choose **Install**. When it says it's done, press Play in Battle.net as usual.

macOS may show a "Background Items Added" notification for Hearthstone Access Helper. That's expected: the helper puts the mod back each time Battle.net checks the game files when you press Play, and gets it ready again when Hearthstone updates.

To install an add-on, open its app after installing Hearthstone Access, with Hearthstone closed, and choose Install.

The read me inside the download covers the keys, speech settings, changing what the mod says, and removing it.

## Updates

- **When Hearthstone updates**, nothing to do: the background helper gets the mod ready for the new version on its own.
- **When there's a new version of Hearthstone Access**, the background helper says so once when you press Play. In the game, open the mod options (F3) and choose "Check for a newer version of Hearthstone Access": it downloads the update, restarts Hearthstone and installs it, with your add-ons, in one go. The Hearthstone Access app also offers it the next time you open it. A copy of the app is kept in the Accessibility folder inside the Hearthstone folder in Applications.

Checking for a new version is a plain request to GitHub's list of releases; nothing about you or your games is sent. To turn it off, put a file named `no-update-check` in `/Applications/Hearthstone/Accessibility`.

## Reporting a problem

Open an issue on the [Issues page](https://github.com/Cluboftheblindgamers/hearthstone-access-mac/issues). Say what you were doing and what the mod said or didn't say. These logs help (check them for anything private before attaching them):

- What the mod did: `/Applications/Hearthstone/Accessibility/HearthstoneAccess/HearthstoneAccess.log`
- What the app did: `Hearthstone Access.log` in the Logs folder of your home folder's Library
- What the background helper did: `/Applications/Hearthstone/Accessibility/keep-mod-installed.log`
