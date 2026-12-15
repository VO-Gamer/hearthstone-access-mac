Hearthstone Access for Windows (test build)

This is the Hearthstone Access rewrite running on Windows: the same mod as the Mac version, speaking through your
screen reader (NVDA, JAWS and others, through Tolk) or the Windows voice when none is running.

Before installing
- Quit Hearthstone.
- If the official Hearthstone Access is installed, remove it first: in Battle.net, select Hearthstone, open the
  options menu next to Play, choose Scan and Repair and wait for it to finish.

Installing
1. Unzip this folder anywhere.
2. Open "Hearthstone Access" (Hearthstone Access.exe). Windows asks for administrator rights, because Hearthstone is
   in Program Files: choose Yes.
   The first time, Windows may say "Windows protected your PC", because the app isn't signed: choose More info, then
   Run anyway.
3. Choose Install. When it says it's done, choose OK and start Hearthstone from Battle.net as usual.

Opening the app again later offers Repair Hearthstone Access (installs it again, for example after a problem),
Check for a newer version, Change what the mod says, Remove Hearthstone Access (puts Hearthstone's original game file
back), and this read me. The installer keeps a copy of the app in the Hearthstone folder, under Accessibility, in
"Hearthstone Access app": the mod options in the game (F3) open it for "Change what the mod says" and "Check for a
newer version of Hearthstone Access". Windows asks for administrator rights each time.

Change what the mod says: reword any message the mod speaks, make one silent, swap words everywhere, or switch to a
phrase set (Original wording, Short, or your own). Changes apply within a couple of seconds, even while you play.

Updates: the app checks the project's release page when you open it. While Hearthstone is closed, the background
helper also checks every few hours, installs a new version by itself and says "Hearthstone Access is updated".
Checking is a plain request to GitHub; nothing about you or your games is sent. A file named no-auto-update in the
Accessibility folder turns off the automatic install; a file named no-update-check turns off checking altogether.

A small background helper (a scheduled task called "Hearthstone Access helper", started with Windows) puts the mod
back whenever Battle.net checks the game files, and gets it ready again on its own when Hearthstone updates. It runs
with Windows' own system rights, so it can change the game file from any account. It keeps a safe copy of the mod in
C:\ProgramData\Hearthstone Access: if Battle.net clears the Accessibility folder, the helper puts it back within a few
seconds. Remove (in the app) takes the helper and the safe copy away too.

The files folder holds what the app installs. You don't need to open anything in it.

Logs: in the Hearthstone folder, Accessibility\HearthstoneAccess (install.log, helper.log, HearthstoneAccess.log).
To report a problem, open the mod options in the game (F3) and choose "Send a bug report with your log". It copies the
end of the mod's log and opens a new bug report on the project's GitHub page: write what happened, paste the log after
it with Control+V, and submit it (you need a GitHub account). The log never has other people's names, your chat or what
you type. The log from before this option came in is kept as "HearthstoneAccess (older version).log". It has other
players' names in it, so don't post it publicly.

