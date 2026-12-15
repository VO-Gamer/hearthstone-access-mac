Hearthstone Access for Mac, @APP_VERSION@: unofficial port

This is an unofficial Mac version of Hearthstone Access, the screen reader mod for Hearthstone made by the
Hearthstone Access team. It isn't made, checked or supported by that team or by Blizzard, so please don't send them
bug reports about it. Report Mac problems on this project's Issues page instead:
https://github.com/@REPO@/issues

All credit for the mod itself goes to the Hearthstone Access team: Rewrite 1.0 is a new way of running their mod on
the Mac, and inside a game it still runs Hearthstone Access's own code, so it sounds and behaves as you know it.

This version was made with the help of an AI assistant.

What's new in Rewrite 1.0
- The app no longer carries a ready-made copy of the game file. It makes the mod's game file on your Mac from
  Hearthstone's own original file, so it works with the Hearthstone you have.
- When Hearthstone updates, the background helper gets Hearthstone Access ready for the new version on its own,
  usually within a few seconds of Battle.net finishing. You no longer need to build anything. If a game update
  changes something the mod relies on, only the feature that needed it stops; the rest keeps working.
- The Windows keys now work on the Mac too: Control+Tab shows your Battlegrounds Duos teammate's board, and Page Up
  and Page Down choose the summoning side. The Option alternatives (Option+Tab, Option+Up and Down) still work.
- Hearthstone's text boxes (chat, deck names, search, friend requests) now say what you type and delete, and
  read as you move through them with the arrow keys. F4 opens the social menu even from a text box.
- The adventure menu has Knights of the Frozen Throne, Rastakhan's Rumble, and the Book of Heroes and Book of
  Mercenaries adventures. The other adventures will be added once they've been tried.
- The changelog (changelog.txt, next to this file) lists everything else.

What you need
- Hearthstone installed through Battle.net, in the Applications folder.
- VoiceOver. The mod speaks through VoiceOver, or through the Mac's system voice when VoiceOver is off.
- A Mac with macOS 12 or later (what Hearthstone itself needs). Apple silicon and Intel Macs are both supported; Intel Macs haven't been tested yet.

Opening the app the first time
The app isn't notarized by Apple, so macOS blocks it the first time:
1. Open "Hearthstone Access". macOS says it couldn't verify the app. Choose Done.
2. Open System Settings, then Privacy & Security. Near the bottom, in the Security section, it says
   "Hearthstone Access" was blocked. Choose Open Anyway and enter your password.
3. Open the app again and choose Open Anyway once more.
If macOS says the app is damaged instead, run this in Terminal, then open the app normally (change the path if the
app isn't in your Downloads folder):
    xattr -dr com.apple.quarantine ~/Downloads/"Hearthstone Access for Mac"/"Hearthstone Access.app"

Installing, or updating from an earlier build
1. Quit Hearthstone.
2. Open Hearthstone Access and choose Install (or Update, if you had an earlier build). It takes a few seconds.
3. When it says it's done, press Play in Battle.net as usual.

The app keeps a copy of itself in /Applications/Hearthstone/Accessibility. Open that copy (or this one) whenever
you want to repair or remove the mod.

macOS may show a "Background Items Added" notification for Hearthstone Access Helper. That's expected: the helper
puts the mod back each time Battle.net checks the game files when you press Play. It only changes the game file
when it recognises what's there, and it uses no processor time while it waits.

If macOS stops the helper from changing Hearthstone, the app explains how to allow it: turn on Hearthstone Access
Helper in System Settings > Privacy & Security > App Management. You only need to do that once.

Playing
- Press Play in Battle.net. If the game ever starts without the mod, quit it, open the Hearthstone Access app and
  choose Repair Hearthstone Access, then check /Applications/Hearthstone/Accessibility/keep-mod-installed.log.
- All the usual Hearthstone Access keys work, including Control+Tab and Page Up and Page Down. Mac notes:
  - On many Macs the function keys control brightness, volume and so on. If F3, F4, F8 or F9 to F12 don't seem
    to do anything in the game, hold Fn while pressing them.
  - macOS takes Control+Up and Control+Down for Mission Control; use Page Up and Page Down (or Option+Up and
    Option+Down) to choose the summoning side.
  - VoiceOver cuts off whatever it's saying when the next message arrives, and it can't tell apps when it has
    finished. To avoid cut-offs, the mod estimates how long each message takes to say at your VoiceOver speed, and
    the next message waits until then. If the ends of messages get cut off, press Shift+F12 to make the waits
    longer; if there are gaps between messages, Shift+F11 makes them shorter. Pressing a key drops waiting
    messages, the way a screen reader stops talking when you type.
  - Shift+F9 switches to the Mac's own system voice (your VoiceOver voice when apps can use it). It never cuts
    anything off, but braille displays don't show it. In this mode Shift+F11 and Shift+F12 make it slower or
    faster. Shift+F9 again switches back to VoiceOver. The choice is remembered. Speech history tools can keep
    what the system voice says: the mod announces each line to other apps as com.hearthstoneaccess.speech.
  - Shift+F10 restarts the system voice if it ever stops speaking.
- F8 turns the mod on and off, same as on Windows.
- Mod options: in the game menu (Escape), after Options, or F3 anywhere. It switches between VoiceOver and the
  system voice, makes speech faster or slower, and opens the message editor below.

Changing what the mod says
Open the Hearthstone Access app and choose "Change what the mod says" (or, in the game, Mod options and then
Change what the mod says) to reword any of the mod's messages. The parts the game fills in are shown in square
brackets, like [minion name]. Empty the box to make a message silent, and choose Use Original to undo a change.
Changes apply within a couple of seconds, even while you're playing. Phrase sets let you switch between whole sets
of wording (Original, and a Short set for experienced players), save your own and share them. Your wording is kept
in /Applications/Hearthstone/Accessibility (macos-phrases.txt and the phrase-sets folder), which updates never touch.

Speech settings (optional)
The mod picks VoiceOver when it's running and the system voice otherwise. To force one, put a single word in
/Applications/Hearthstone/Accessibility/macos-speech.txt (Shift+F9 writes "voice" or "auto" there):
  auto          VoiceOver when it's on, otherwise the system voice (the default)
  voiceover     VoiceOver announcements
  applescript   VoiceOver through AppleScript; needs "Allow VoiceOver to be controlled with AppleScript"
                turned on in VoiceOver Utility
  voice         the system voice (in your VoiceOver voice while VoiceOver is on)

Known limitations
- Real-money purchases aren't accessible, and the mod never makes them: Blizzard's checkout page can't be read by
  the mod or by VoiceOver. Adventure wings you don't own say "locked"; buy them in the shop.

Updates of Hearthstone Access
When a newer version is out (on https://github.com/@REPO@/releases), the background helper says so once when you
press Play, and the Hearthstone Access app offers it the next time you open it: choose Update and it downloads and
installs the new version in one step. To check right away, choose "Check for a newer
version of Hearthstone Access" in the game's mod options (F3): if there is one and you choose Update, it downloads
it, closes Hearthstone, installs it and starts Hearthstone again. (Outside the game: More Options in the app.) Checking is a plain request to GitHub's list of releases; nothing about you or your games is sent. To turn
it off, put a file named no-update-check in /Applications/Hearthstone/Accessibility.

When Hearthstone updates
Nothing to do, usually: when Battle.net finishes the update and you press Play, the helper says Hearthstone was
updated and that Hearthstone Access is getting ready, then that it's ready. If it says some of its game hooks no
longer match, everything else still works and a newer version of this app will fix the rest. If it can't get ready
at all, it says so: open the Hearthstone Access app and choose Repair Hearthstone Access, and if that doesn't work either,
wait for a newer version of Hearthstone Access.

Removing it
Open the Hearthstone Access app and choose Remove Hearthstone Access. It puts the original game file back and
turns off the helper. (Battle.net's Scan and Repair on its own isn't enough while the helper is running, because
the helper puts the mod straight back.) Afterwards you can delete the Accessibility folder inside
/Applications/Hearthstone if you don't want to keep your settings.

Logs, useful for bug reports
The easiest way: in the game, open the mod options (F3) and choose "Send a bug report with your log". It copies the
end of the mod's log and opens a new bug report on the Issues page in your browser: write what happened, paste the log
after it with Command+V, and submit it (you need a GitHub account). The log never has other people's names, your chat
or what you type.
- What the app did: ~/Library/Logs/Hearthstone Access.log (in your home folder's Library). When something
  goes wrong, the app also puts a copy in /Applications/Hearthstone/Accessibility.
- What the helper did: /Applications/Hearthstone/Accessibility/keep-mod-installed.log
- What the mod did: /Applications/Hearthstone/Accessibility/HearthstoneAccess/HearthstoneAccess.log, and
  install.log next to it for installs and Hearthstone updates. The log from before the bug report option came in is
  kept next to it as "HearthstoneAccess (older version).log". It has other players' names in it, so don't post it
  publicly.
