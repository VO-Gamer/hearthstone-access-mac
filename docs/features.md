# What Hearthstone Maccess adds to Hearthstone Access

Hearthstone Maccess 37.2.3 is an unofficial version of Hearthstone Access, the screen reader mod for Hearthstone. It runs on Mac and Windows. This guide covers what Maccess adds.

What isn't on this list comes from the official mod. Most of the screens, the wording and the keys were made by the Hearthstone Access team, and the credit for them is theirs. Hearthstone Maccess isn't made, checked or supported by that team or by Blizzard Entertainment.

The list was made by comparing Hearthstone Maccess with the source of the official mod for Hearthstone 37.0, and with the changes and keys on its website up to 1 December 2026, for Hearthstone 37.2. If the official team has added something since then, it may be on this list too.

Unless a section says otherwise, its features work on both systems. See [Hearthstone Maccess key bindings](key-bindings.md) for the full list of commands. Where two shortcuts are given, the Mac layout comes first and the Windows layout second.

## The biggest additions

- It works on a Mac, with VoiceOver or the Mac's own voice.
- An app installs it. After that, it stays installed, gets itself ready when Hearthstone updates, and updates itself.
- Play Mercenaries, from choosing your first party to improving a maxed mercenary with Renown.
- Play Solo Adventures, including Heroic modes and Class Challenges, and enter Heroic Brawl.
- Pet or feed your pet, play with its toys and explore the corners of the board.
- Filter Bob's Tavern, search the Battlegrounds Guide, protect minions from being sold and arrange your Duos teams.
- Follow Journey quests, replay voiced scenes and check your progress in the Journal.
- Review an attack before you commit, check the time with H and hear your new starting cards while you wait.
- Inspect a deck's mana curve, compare Arena and Ranked rewards and check the price of an upgrade to golden.
- Read and navigate unfamiliar popups, including ones added by a game update.
- Text boxes speak while you type, and Shift+Y goes back through your chats.
- You can change everything the mod says.

## On a Mac

- **Hearthstone on a Mac.** It works on Macs with Apple silicon and with Intel processors, with macOS 12 or later. It hasn't been tried on an Intel Mac yet. The official mod only works on Windows.
- **VoiceOver or the system voice (Mac only).** The mod speaks through VoiceOver, or with the Mac's own voice when VoiceOver is off. Shift+F9 switches between the two, and your choice is remembered.
- **Waits for VoiceOver (Mac only).** VoiceOver can't tell an app when it has finished speaking, and a new message cuts off the one before. So the mod works out how long each message takes at your VoiceOver speed, and waits that long with the next one. Shift+F11 makes the waits shorter, Shift+F12 longer.
- **Speed of the system voice (Mac only).** With the system voice, Shift+F11 makes it slower and Shift+F12 faster. The Speech section of the mod options does this too, and it has the other settings of the voice.
- **Stop speech.** Press either Control key alone in both layouts. Pending prompts stay open.
- **Keyboard layout (Mac only).** Open F3 and choose Keyboard layout to switch between Mac and Windows. F1 names the keys for the layout you've chosen. In text boxes, use your layout's modifier to move or delete by word. Clipboard and undo shortcuts follow your computer.
- **Mac layout.** Game shortcuts use Option. The mod ignores the whole shortcut if you hold Control, including VoiceOver commands with Control+Option. Option+F searches and Command+C copies a chat message.
- **Windows layout.** Game shortcuts use Control. The mod ignores the whole shortcut if you hold Alt or Option, even on a Mac. Control+F searches and Control+C copies a chat message.
- **A voice that repairs itself (Mac only).** When the system voice gets stuck, the mod notices and starts a new one, which says what was waiting. Shift+F10 does the same by hand.
- **Speech history (Mac only).** What the system voice says is also passed on to other apps, so that a speech history tool can keep it.
- **Navigation and game speed (Mac only).** In the Mac layout, Option+Left and Option+Right give you Home and End. Option+Up and Option+Down give you Page Up and Page Down, including when choosing a side of the board. Option+F11 and Option+F12 change the game speed. In either layout, fn with an arrow key also gives you the corresponding navigation key.

## Installing and updating

- **An app to install it**, for the Mac and for Windows. The same app repairs the mod and removes it. Removing it puts Hearthstone's own game file back.
- **Repair from the game.** Between matches, press F3, then R and Enter. The installed app asks before closing Hearthstone, reinstalling the same build and restarting the game. Cancel is selected first.
- **Installer menu.** The Mac and Windows apps show the installed version and file status while checking for updates in the background. Choose Installation details to compare build IDs or Open logs to review a problem. Repair keeps your installed build. To use different fixes with the same version number, quit Hearthstone and choose Install this build in the downloaded app.
- **It stays installed.** Battle.net takes mods out when it checks the game's files. A small helper in the background puts this one back each time.
- **It gets ready for Hearthstone updates by itself.** After an update of the game, the helper fits the mod to the new version within seconds, and says so. If something in the game has changed so much that a part of the mod no longer fits, only that part is left out, and you're told.
- **It updates itself.** While Hearthstone is closed, a new version of the mod installs itself, and says so. If you're playing when one comes out, you're told once.
- **Check for updates** in the installer, or choose **Check for a newer version of Hearthstone Maccess** in mod options (F3). If you accept an update from the game, the app closes Hearthstone, installs it and starts Hearthstone again.
- **You can turn this off.** A file named `no-auto-update` in the Accessibility folder, inside the Hearthstone folder, stops new versions from installing themselves. One named `no-update-check` stops the mod from looking for them at all.
- **You're warned about unfinished updates.** If the mod was updated but the game file wasn't, the mod says so when the game starts, and what to do about it.
- **The same voice outside the game.** When the app or the helper says something, it's with the voice you chose for the mod, at the same speed.

## Changing what the mod says

- **Every message can be reworded**, or made silent. Choose "Change what the mod says" in the mod options (F3) or in the app. Your changes work within a couple of seconds, even in the middle of a match, and updates keep them.
- **Word swaps** replace a word everywhere the mod says it.
- **Phrase sets** let you switch between the original wording, a shorter set for experienced players and sets of your own. You can save a set to a file to share it.

## Mod options and speech

- **Mod options.** F3 opens a menu with everything about the mod itself, from anywhere in the game. It's in the game menu (Escape) too.
- **Your choice of voice.** Without a screen reader, the mod uses your computer's system voice. The Speech section of F3 lets you choose any voice your computer makes available to apps and adjust its speed, volume and pitch. This excludes Siri's voices and Narrator's natural voices. You hear each change right away and the mod remembers it.
- **Zone names.** Choose whether to hear the zone's name when you jump to it, for instance with B for your minions. You can also keep the zone names and skip the name of the board when switching sides in Duos.
- **Tips and hints.** The game's tips and the innkeeper's hints can be skipped.
- **What your Duos teammate does** can be skipped.
- **Background speech.** In F3, open Announcements. Choose to hear up to twelve missed lines when you return, hear them as they happen or skip them. This includes match announcements.
- **Friends and Battlegrounds.** In Announcements, choose whether to hear friends come online, come and go, or neither. You can also turn on announcements for other players' Tavern upgrades, triples, win streaks and completed quests. Leaderboard announcements are off by default.
- **Match announcements.** Choose brief messages, full sentences or brief messages without attack predictions. This affects what you hear when a hero power is used, a minion is asleep, a quest advances or an opponent is choosing.
- **Screen readers that start later (Windows only).** If your screen reader starts after Hearthstone, the mod finds it within a few seconds and speaks through it.
- **Full speed from the start.** For a new player, the game speed (F11 and F12) starts at its fastest, so the game doesn't wait for the mod to finish speaking. In the official mod it starts at 3 out of 10.

## Popups and problem reports

- **Unfamiliar popups.** The mod reads the text, cards and buttons in the popup. Up and Down move through them. Enter activates the selected button and Backspace tries to close the popup.
- **Popups that can't be read.** The mod tells you that there is one, with any text it finds. Enter clicks it away.
- **Recovering from errors.** If a command fails three times in a row during a match, the mod cancels the action. If a popup reader fails repeatedly, the mod reads the popup directly from the screen.
- **Bug reports.** "Send a bug report with your log", in the mod options, copies the newest part of the mod's log and opens a new report on the project's page. The mod filters out other people's names, chat messages and what you type. Review the report before posting. Keep older Mac logs private because they may contain letters read aloud by VoiceOver.

## In every part of the game

- **Text boxes speak** in chat, searches and deck names. Hear each letter as you type or delete it and each letter or word as you move past it. Up and Down read everything you've typed.
- **Editing text** works as in other apps. You can move by word, select, copy, cut, paste, undo and redo, and you hear what happened. F1 tells you the keys.
- **F4 works in a text box.** It leaves the box and opens the social menu.
- **Chat history.** Shift+Y opens every message you've sent and received since you started Hearthstone. You can go through them, reply to one, or copy one. Shift+Down reads to the end while keeping your place for replies and copying.
- **Home and End** also work in the game menu, the options and dialogs, in the play history of a match, and on sliders.
- **Tab in every list.** Tab and Shift+Tab go to the next group or the next thing in all lists, also in the ones of decks, classes, heroes, chapters and opponents.
- **Letters in long lists.** Press a letter to go to the next name starting with it. This works in F3, voices, adventures, decks, friends, requests, recent and nearby players, Mercenaries parties and bounties.
- **Returning to a list.** Backspace remembers the previous choice in Social, the Journal, My Decks and Your parties when it's still available.
- **Dialogs say themselves again.** Up at the top of a dialog, a banner or a message says it again. In the official mod, you hear it only once.
- **Messages without a button** are read, such as "Match paused" when your opponent loses the connection, with the time they have left to come back.
- **Related cards.** Keep pressing Down in any mode to hear related cards, including a colossal minion's parts, a Titan's abilities, a quest's reward and the cards inside E.T.C. or Zilliax.
- **In-game currency.** The mod checks the currency before a purchase. It never spends real money. The reader for unfamiliar popups blocks purchase buttons.
- **The main menu.** B opens Battlegrounds and the Black Market appears when it's open. In Game Modes, S opens Solo Adventures, T opens Tavern Brawl and M opens Mercenaries.
- **Help in more places.** F1 also works in the Arena's menu, on the Tavern Brawl screen, during a Battlegrounds fight, in the lists of the options, and in text boxes.

## Logging in and finding a game

- **Login queue.** Hear the estimated wait and its changes. Choose Quit if you want to leave. Reconnecting has a Cancel button.
- **Finding an opponent.** Press Space to repeat the search details. Time In Queue is how long you've waited. Wait Time is the game's estimate when available. You can also hear the game's tip.
- **Errors.** If a fatal error interrupts a popup, you hear the error, its code when available and how to exit.

## Main menu and Ranked

- **New and locked items.** The main menu calls out new items in Game Modes, the Journal, Tavern Brawl, the Shop and Treasures. Check a Journal marked new for waiting rewards. Choose a locked mode to hear why it's unavailable.
- **Ranked rewards.** Start at your current chest and compare the other chests. You can also hear how many wins you need for the season's card back, or that you've earned it.
- **Choosing a deck.** An unusable deck tells you why. The deck list returns after dismissing a popup or cancelling a search.

## Matches

- **Picked directly.** The mod picks cards and targets in the game itself, and a minion lands where you chose. The official mod moves the mouse there and clicks, which depends on where things are on your screen.
- **Starting hands.** You hear which positions your opponent kept, for instance, their first and third cards.
- **The Mark of Evil and Imbue.** The number of Marks of Evil is said with your mana, and with your opponent's. Your hero power says how far away the next Nature Imbue is.
- **Watching a game.** When the player you're watching has to choose a card, for example with Discover, you can go through their choices too.
- **When the game ignores a card.** If you play a card and nothing happens, you hear "The game didn't accept that. Try again."
- **Squelch.** Where an opponent can't be squelched, such as the computer, the mod says so instead of saying nothing.
- **Burned cards.** A card that burns when it's drawn from the other player's deck is said with the deck it came from.
- **Using match keys from a list.** A match shortcut closes play history and takes you straight to the requested action. This also works in the Battlegrounds Guide and leaderboard.
- **Play history.** Tab and Shift+Tab move through it as in chat. Shift+Down reads to the end without losing your place.
- **Placement.** Shift+Up reads the position and nearby cards, including when moving a minion in Battlegrounds.
- **Time remaining.** Press H during a timed turn, starting hand, Battlegrounds hero choice or recruitment, or Mercenaries PvP deployment or ability choice. You keep your place in lists and confirmations. In regular PvP, before Hearthstone sends a deadline, "about" marks an estimate. If the limit is unknown, H gives the elapsed time. Timer warnings stop when you concede.
- **Starting cards.** Once you replace cards, use the arrows to review your new hand while your opponent is still choosing.
- **Attack predictions.** When you aim at a legal target, you hear if the game's skull indicates that the target, your attacker or both would die. Change this under Match announcements in F3.
- **Changing your mind.** Backspace backs out of a Choose One or Titan ability selection while the game still allows it.
- **Opponent's hand.** Shift+C reads the cards the game shows face up. When the hand is hidden, you hear its size.
- **Ranks and names.** You hear the opponent's rank in Ranked when you're at Legend. Streamer Mode uses the game's substitute names in introductions, hero readings and saved history filenames while you play.
- **Decks.** D and Shift+D include any Legion Portal bonus and draws still to come for you or your opponent.
- **Card details.** K reads a weapon's printed attack and durability, a location's durability, a hero power's printed cost or a quest's progress.
- **Costs.** You hear when a price changes and when a card costs Armor, Corpses or Health. Hidden prices are left out.
- **Card changes.** Where the game reveals them, you hear a card's creator, what it turned into, its name when revealed and the text of a hero card. You can hear Forge, Shatter and Prepare even when the card stays hidden. Cards replaced together in hand are described as a group.
- **Burning.** A burning card tells you which of its three stages it has reached.
- **Spell schools.** The school and type share one line, so you hear "Shadow Spell" with a single Down press.
- **Pet experience.** At the end of a match, you hear how much experience your pet got, and when it reaches a new level.

### The game board and pets

- **Shift+B opens the game board** and lists the things you can play with. It works on either player's turn and on your Duos teammate's board.
- **The corners of the board.** You hear what each thing is, such as "4 candles" or "3 gates, closed". Enter clicks it, and you hear what changed, such as "Opens".
- **Things you can hold and carry.** Hold Enter to keep hold of something. What can be carried is in the list once for each place it can go to.
- **Your pet.** Enter pets it. "Treat" feeds it, and "Toy" plays with it. The toys of all ten pets work, each in its own way.
- **New pet levels.** When your pet is ready to level up, the mod tells you, and Enter on the pet does it.
- **Your opponent's pet** can be poked, until it gets angry.

### The 2v2 Tavern Brawl

- **Invite a friend to be your ally**, on the brawl's screen, or from the friends list.
- **Your ally's board.** Option+Tab or Control+Tab shows it, and all the keys then read their side.
- **Pass a card to your ally** with Space.
- **Ending your turn together.** You hear when you're waiting for your ally, and when your ally is done. You can take your end of turn back.
- **Watching a 2v2 game.** You hear whose board it is each time it changes.

## Battlegrounds

### In the lobby and choosing heroes

- **Solos and Duos.** Hear the mode when the lobby opens and when the party leader changes it. The tutorial is offered in Solos. Read the rules a page at a time or reset the Duos tips.
- **Shop and My Collection.** Open either from the lobby, even in a party. The Shop starts on its Battlegrounds tab.
- **Stats.** Review your rating, finishes, wins, streaks, triples, upgrades, time played and Duos totals. Browse your most played heroes and recent warbands when available. Shift+Up repeats the current value after switching modes. Ratings in the lobby and match results say Solos or Duos.
- **Heroes.** Hear your best finish with a hero and whether that hero is locked. When an unlock is available, R lets you review the token cost before deciding.

### Battlegrounds Guide

- **Shift+O** opens or closes the Guide during hero choice, recruitment and combat. Browse the minions and Tavern spells in your game.
- **Filters.** Up and Down move between Cards, Tab, Tier and Type. Enter opens Cards or switches tabs. Left and Right change the tier or type. From any filter, Tab and Shift+Tab cycle through types.
- **Cards.** Left and Right move between cards. Up and Down read details. Page Down and Page Up move between normal, golden and related cards. Backspace returns to the filters.
- **Search.** Option+F or Control+F searches names, text and types across both tabs, all tiers and all types.

### In Bob's Tavern

- **Keyboard placement.** When you move a minion, the mod tells Hearthstone which position you chose. If the cards on either side change, you hear the new position before confirming.
- **Protect a minion.** On one of your minions, Shift+M marks it so Enter can't sell it. Press Shift+M again to unmark it. The mark stays through fights and follows the minion if it becomes golden. Elsewhere Shift+M reads your stats.
- **Activate an ability.** On a minion with an activated ability, press Option+Space or Option+Enter in the Mac layout. In the Windows layout, press Control+Space or Control+Enter. You hear when a minion activates an ability.
- **Type filter.** Option+F or Control+F lets you choose which types to hear in Bob's Tavern, including Amalgams, neutral minions and Tavern spells. Option+Shift+F or Control+Shift+F pauses the filter or turns it back on. You can still browse every Timewarp offer.
- **Turn and combat number.** Hear the turn when recruitment starts. Y repeats the turn number or tells you which combat you're in. H checks the recruitment timer.
- **Gold and Timewarp.** A includes extra gold due next turn. O includes scheduled Timewarp turns and your Chronum when available.
- **Damage cap.** Hear the cap when it changes or ends. Check the current cap on the leaderboard.
- **Resilient.** Hear the keyword on a minion and when it gains or loses it.
- **Related cards.** Down also reads the Deity of a Secret Deity, the minion from a portrait, the spell a minion gives you with your bonuses applied and the hero power of a Power of spell.
- **Deities.** When there are Aberrations in the game, O also reads the Deity they awaken, with its attack and health and its text. It reads the card an anomaly is about, too.
- **Cheaper cards.** Hear when a card in Bob's Tavern becomes cheaper. Down from the name reads a special price. Free offers and costs paid with health are identified.
- **Your next opponent.** Use Shift+P for hero powers, Shift+W for quest rewards, Shift+Q for trinkets and Shift+D for buddies. When the game supplies the cards, use the arrows to inspect them and Backspace to return.
- **Quest rewards.** P reads a quest reward in a hero power slot. W includes both hero power and regular quest rewards. You hear whether each is earned. In Duos these keys follow the board you visit. Shift+P and Shift+W identify both upcoming opponents while you shop and follow the opponent on the current board during combat.
- **Hero power trinkets.** If a trinket takes the place of a power, P reads it on your board or your Duos teammate's board. Shift+P does the same for an opponent. If you get a new power, P follows the new card. Q still reads your trinkets.
- **Leaderboard.** Hear who you'll face next, recent opponents and knockouts. Each player also has their hero power, quest reward, trinkets and Hero Buddy there.
- **The leaderboard in a fight.** You can go through all of it during a fight too. In the official mod, L, N and M only say one line then.
- **Timewarp.** Tab goes through what you can buy, as in Bob's Tavern.
- **Tavern upgrade.** When your tavern can't be upgraded, U says so.

### Emotes and muting

- **Emotes.** Space on your hero opens your emotes. You also hear the emotes that other players send.
- **Muting.** Space on Bob, or on your opponent's hero during a fight, opens the game's mute buttons. In Duos you can mute your opponents, or your teammate with their pings.

### Duos

- **Your teammate's board.** Option+Tab or Control+Tab switches boards. Hear your teammate's hero choice and whose board you're visiting. The board change no longer sounds like a series of cards entering your hand.
- **Combat order.** Hear who fights first, who joins next on either side and how many minions they bring. You hear the next opposing hero and their minions when they take over. A tied fight is announced and the count is in teams remaining.
- **Pings.** Semicolon reads the last pinged card. Shift+Semicolon jumps to it.
- **What your teammate does.** While you're on their board, you hear what they buy, play and sell, what they choose, when they refresh, which cards they get, and when their tavern reaches a new tier.
- **A type filter for each of you.** Your teammate's tavern has a filter of its own.
- **Your teammate's Timewarp.** Browse the offers and hear how much Chronum your teammate has.
- **Tracing Timewarp sounds.** If a sound keeps playing, turn on Debug logging under F3, Logs before the next Timewarp. The log tracks each shop, Timewarped card hovers and game sound activity for up to a minute after both shops close. It records no audio.
- **Help on their board.** F1 there tells you the keys that read their cards.
- **When the boards can't be switched**, the mod says so.

### Parties

- **Swapping teams.** The leader of a Duos party can move players between the teams. Choose "See party", press Space on a player, and choose who they change places with. The teams stay for the next match, as long as it's the same party and nobody has left it.
- **Everyone's team.** With more than one team, the party's list says which team each player is in, and where a place is empty.
- **Your new teammate.** The other players hear it when their teammate changes.
- **Inviting friends.** If you aren't the party's leader, inviting a friend suggests them to the leader. If the party is too big for a ranked match, the mod asks whether to make it a private one.
- **Ready to play.** Play includes the ready count. Hear when someone becomes ready or changes back, and when everyone is ready. Enter on Play tells you what's missing.
- **Invited players stay on the list.** In Duos, a player you've invited no longer disappears from it when the other player of their team leaves. That's a fault in the game itself.

### The Battlegrounds collection

- **What's new.** Hear new counts for heroes, guides, strikes, boards and emotes. New boards, strikes and emotes are marked individually.
- **Boards and strikes.** Read about them and choose favorites. If the selection can't change, you hear why.
- **Emote deck.** Press D while browsing emotes. Press Enter on an occupied place to move, swap or remove its emote. To fill an empty place, go back and select an emote you own.
- **Pets**, as in the main collection.

## Mercenaries

Maccess adds keyboard and speech support throughout Mercenaries.

### The village

- **Village buildings** include the Tavern, Campfire, Workshop, Travel Point, Fighting Pit, Training Grounds and Mailbox.
- **The Workshop** builds and upgrades the buildings.
- **The Campfire** has the visitors' tasks, and the tasks of each mercenary on its second tab. You can claim rewards, go through chains of tasks, take offers for renown, and abandon tasks. Press Enter to claim a finished task or Shift+Enter to open its details.
- **The Training Grounds** let you choose who trains and collect their experience.
- **Convert Renown** turns coins you have too many of into renown.
- **The tutorial** tells you which building or mercenary comes next.
- **The download.** If the game has to download Mercenaries first, the mod says so and starts it.

### Bounties

- **The Travel Point** lists zones by difficulty. Press Tab to switch to Heroic or another difficulty. You hear the zone and difficulty before you travel and again when the bounty board opens. If Hearthstone misses your choice, you can try again. The board lists completed, new and locked bounties, their rewards and the available Mythic levels.
- **Switching difficulty.** Tab and Shift+Tab work while the zones are loading. You keep the same zone where possible. The Mythic tab gives the Boss Rush reset time. Tab and Shift+Tab also wrap through the party and bounty lists.
- **The map.** Hear where each stop leads or read the whole map at once. Stops with the same name are numbered. You can also check the turns so far, your best turn count and the final boss's rewards.
- **Treasures, visitors and anomalies.** Inspect them as cards. You hear treasure levels and which treasure you'd keep. Press Enter again to confirm a treasure or visitor.
- **Your party** can be read on the map, and you can retire.
- **The end of a bounty.** You hear whether it's complete or failed, and what your mercenaries got.

### Fights

- **Abilities** open like a choice of cards. Left and Right go through them, and Enter chooses one. Enter on it again takes the choice back.
- **Ability results.** Hear who used an ability, its target and the damage or healing in one sentence.
- **Action order.** Down on a combatant includes visible action order, ties and who can deal double damage. E names mercenaries still waiting for an ability.
- **Enemy abilities.** In bounties, hear which ability the enemy intends to use and its target when shown. Opposing Fighting Pit plans stay hidden until played. Your ability list contains the choices for the current step.
- **What a mercenary has.** Read equipment and any ability the game has revealed. An ability that summons a minion includes that minion's attack and health.
- **Your bench.** The mod tells you when to choose mercenaries from it, and C goes there.
- **Deployment and results.** E checks your deployment before the fight. When the match ends, you hear whether you won or lost.
- **Watching a fight.** You hear each round begin, and what the players choose.

### The Tavern

- **Your mercenaries.** Browse by role, craft new mercenaries and upgrade their abilities and equipment. Tab and Shift+Tab also reach Maxed when you have a mercenary there.
- **Stats and equipment.** Hear base stats, equipment bonuses, Mythic stats, new items and the effect of the next tier. Unequip takes off the current item.
- **Renown upgrades.** On a maxed mercenary, choose an eligible ability, item or treasure. Enter reads the price, your balance and the effect of the upgrade. Press Enter again to confirm one level. Moving away cancels the question.
- **Portraits and equipment** can be changed, for all your parties or for only one.
- **Your parties** uses the My Decks layout with Edit party, Create a new party and Delete party. Open a party to choose who is in it, rename it, or copy it. An open party is a menu with Up and Down, like a deck. When you've copied a party, or a friend has sent you one, "Create a new party" offers to make one like it.
- **Search.** Option+F or Control+F searches mercenaries and their tasks.

### Playing against others

- **The Fighting Pit.** Check wins toward your chest and your current rating. Hear your new rating after a match.
- **Friendly challenges.** Challenge a friend from the friends list in Standard or, if unlocked, Wild. You can also borrow one of their parties.

### Rewards and packs

- **Mercenaries packs** are read, with each mercenary's role.
- **Rewards** identify coins, experience, new abilities, equipment, Renown, packs and mercenaries.
- **The mode's own popups** are read, such as "Zone Unlocked", "Battle Spoils", "Run Ended" and "Mercenary Maxed Out!", and the help for Boss Rush and Renown Treasures.

## Arena

- **What a run costs** is said before you start one.
- **The Underground.** Until you've unlocked it, you hear how many wins you still need.
- **Banned cards.** Choosing one tells you why you can't have it.
- **Arena rewards.** Check the season and its end, what your current result earns, the other possible results and your chance at Crowd's Favor. A finished run includes its tier.
- **Drafting.** Hear how many cards you've drafted, your class and your hero power. In a dual-class draft you hear which class or hero power you're choosing. Shift+D reads the mana curve and hero power. D switches to the drafted deck and back.
- **Pausing a draft.** Backspace leaves the draft from the choices. Choose Continue in the Arena menu to resume.
- **Redrafting.** Each replacement choice tells you where you are, for example "New card 2 of 5".

## Adventures

- **Additional adventures** include Naxxramas, Blackrock Mountain, the League of Explorers, One Night in Karazhan, the Boomsday Project's Puzzle Lab, Rastakhan's Rumble, the Dalaran Heist, the Tombs of Terror, Galakrond's Awakening, and the Story and Challenge Missions of Ashes of Outland.
- **Heroic modes and Class Challenges** of the older adventures. Class Challenges have their own list, which says which ones you've beaten.
- **The Witchwood's Final Challenge** has its own screen.
- **Anomaly Mode**, in the Dalaran Heist and the Tombs of Terror.
- **Before a run**, review shrines, hero powers, decks and treasures. New, locked and completed choices are identified.
- **The Puzzle Lab.** Each puzzle says its name, its goal and how far you are, and tells you when that changes.
- **Returning to an adventure.** The list opens at the last adventure and mode. Hear the chapter's name as it opens. Returning to the same book restores your position on the map.
- **Dungeon runs.** Press Enter on Play while a dungeon loads to start when ready. Moving away cancels the request. Review the next boss and its hero power, including Heroic powers, as well as your hero's health and run record.
- **Loot and voice lines.** Tab and Shift+Tab move between numbered crates. Left and Right browse a crate. Wait for a voice line to finish or press Space to skip it.
- **Mission details.** Down reads the opponent, story, hero power and rewards when available, including the chest for the last boss of a wing.
- **Locked adventures, bosses and missions.** Hear why they're locked or when they open. Choosing Unlock on an unowned chapter opens the game's purchase window.
- **Mission counters.** In every mission with a counter beside the enemy hero, such as the turns that are left, you hear it whenever it changes. The official mod reads it only in a few missions of the Book of Heroes.
- **Runestones** can pay for a wing, or for a whole adventure.
- **The Frozen Throne's postcard**, which you get for beating the Lich King, is read. At the end of that fight you hear when Enter works again.

## Tavern Brawl

- **Heroic Brawl.** You can sign up with a free run, tickets, gold or Runestones. The mod always asks first. Your wins, your losses and the rewards chest at the end are read.
- **Invite an ally** to a 2v2 brawl.
- **Brawl rewards.** Choose Read description to hear the reward and whether you've already earned it when the brawl shows a reward chest.

## Collection

- **Pets.** Read each pet's level and description, choose your favorite pet, and choose its skin.
- **My Decks.** Choose Edit deck, New Deck or Delete deck. Tab and Shift+Tab move between decks in the edit and delete lists. Backspace while creating a deck steps back through the choices and keeps you in the Collection.
- **Recommended decks.** Hear the recipe description and press D to review its cards. Backspace returns to the recipe, where Enter creates the deck.
- **Deck editing.** Shift+Enter inspects a card without adding or removing it. If you can't add a card, Enter tells you why. Choose Replace Cards, Complete My Deck or Change set when the game offers them.
- **Mana curve and hero power.** In Edit deck, hear how many cards cost each amount of mana. Cards costing seven or more form one group. The hero power follows with its cost and effect.
- **Deck status.** Hear about extra or trial cards, missing or invalid sideboards, total minion cost, Elise's different costs and which of Mug'Zee's names are active.
- **A deck's own hero, card back, coin and pet.** Each has a line in the deck's menu.
- **Death Knight runes.** "Runes" in a deck's menu changes the deck's runes, and can remove the cards that don't fit them.
- **New cards and artists.** Hear how many new cards a class has. Read flavor includes the artist when available for a card or hero skin.
- **Upgrade to golden.** When an upgrade is available, hear its dust cost and how many normal copies you have. Upgrading uses one normal copy. The confirmation starts on Cancel. If crafting a separate copy is also available, you can compare the prices.
- **Mass Disenchant.** Move past the total and Cancel to review the number of cards and dust by rarity, including golden copies.
- **Favorites.** If a favorite can't change, you hear why. You can also buy card backs with gold.

## Packs

- **Face-down cards.** Hear a Rare, Epic or Legendary glow before you reveal the card.
- **Mercenaries packs.** Each reveal tells you whether you got a mercenary, a portrait or coins. You hear whose coins they are and how many you got. Portraits use the same names and art numbers as in the Tavern.
- If a pack doesn't open, it's put back and you're told, so that you can try again.

## Journal

- **Opening the book.** J opens the Journal from the main menu. New players keep the earlier Journal until they finish the Apprentice track. Hear which pages are new and how many rewards and Feats you can claim.
- **Journey.** Read a quest's story, goals, progress and rewards. Follow its shortcut to play or choose Continue to move on. Hear when a match advances the story.
- **Choosing a path.** Up and Down or Left and Right compare the two quests. Enter asks you to confirm a permanent choice. Press Enter again to accept or Backspace to reconsider.
- **The story so far.** Left and Right browse the parts. Up and Down read a part. Enter on a voiced scene plays it. During playback, Enter advances, A toggles autoplay, Shift+Up repeats the full line, and Space or Backspace skips the scene. Up and Down read the speaker and dialogue separately.
- **Events.** Hear the time left for events and special brawls. Read the event's letter again from its menu. Event track and reward choices ask for confirmation.
- **Profile.** Check ranks, wins, ratings and each class's level and wins.
- **Battlegrounds missions.** Banked missions come at the end of the list.
- **Feats.** Each section puts claimable Feats first. You hear what you received, including experience and points.
- **Claim together.** One command claims eligible rewards on a track or completed achievements. You get a single list with gold and packs added up. Rewards requiring a choice are handled separately.
- **Browse rewards.** Start at the first reward you can claim or the next level. Check what each reward needs and claim it there. Read current level includes your XP boost and, on event tracks, total Event XP.
- **Tab between Daily and Weekly.** Quests opens on the Daily ones, and Tab or Shift+Tab switches to the Weekly ones and back. Each group is its own list.
- **Enter on a quest** opens the available actions. When the quest has a destination, choose "Go to" to open it. Reroll and Abandon Quest appear when available. R and A still work.
- **Rerolls.** When a quest can't be rerolled any more, the mod says so.

## Shop

- **Tabs and balances.** Hear which tabs are new or why they're locked. Check your gold and Runestones, Battlegrounds tokens on the Battlegrounds tab and Tavern Tickets in the tickets section.
- **Products and versions.** Compare prices and hear banners, discounts, extra value, time remaining and whether a product is new, owned or unavailable. After a purchase, the Shop reads the updated page once and keeps your place when possible.
- **Chain offers.** Browse the steps in order and open an available step to review the contents and prices.
- **The Black Market.** Hear the time left, contents, price and available stock. Press Enter to review an item. If the quantity is adjustable, use Left and Right. Backspace cancels. Enter again confirms the current offer in event currency. An offer for your remaining balance states the amount. You hear if the game declines.
- **Choosing a reward.** Browse the available rewards by name. Enter opens the game's confirmation for the selected reward.
- **Darkmoon Faire Treasures.** Check the prizes, which ones you have and the odds. You can roll for free or with Runestones. The main menu calls out free rolls, an approaching end or a completed set.
- **Products on Hearthstone's web shop.** The mod asks before it opens your browser.

## Friends

- **Unread messages.** F4 reports how many conversations have unread messages. Friends with unread messages are marked.
- **Nearby players.** Browse with arrows or jump by letter. Enter opens the player's menu. Add Friend is unavailable for your current opponent.
- **Player actions.** Report from Friends, Recent or Nearby. Remove Friend asks for confirmation. Hear why a challenge is unavailable. Where permitted, invite players, suggest an invitation, withdraw one or remove a party member from their menu.
- **Battlegrounds ratings.** Your profile and each friend's entry say Solos or Duos before the rating. Hearthstone usually shares one rating per player. Shift+Up and Shift+Down refresh the details as you read.
- **Friends list changes.** If the selected friend disappears, you hear the replacement's name before continuing. If a party change affects a challenge or invitation, the menu refreshes so you can choose again.
- **Friends list order.** Put friends in Hearthstone first, sort by name or put recent conversations and games first.
- **Recruit A Friend** lists your recruits, rewards and the link to share.
- **Watching games.** You can invite a friend to watch you, stop a friend from watching, and stop watching a friend.
- **Mercenaries challenges**, from the same menu.

## Options

- **Privacy**, with its settings for chat, nearby players and offers in the shop.
- **Other**, with the credits.
- **Signature Card Appearance.**

## News, popups and rewards

- **News.** Hear the title and card names. Left and Right change messages. Enter moves on or closes the last message. Up and Down select the available actions, including a Shop button or a link when offered. External links identify the website.
- **Featured cards**, which the game shows for an event when you log in.
- **Darkmoon Faire Treasures** opens with a list of possible prizes.
- **Skipping the Apprentice league.** The game's "Are you sure?" is read.
- **Rewards by name.** Pets and their skins, random cards, Battlegrounds board skins and Mercenaries rewards are named, and a mini-set says how many cards it has.
