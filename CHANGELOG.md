# Change log

All changes to Settings Sensei. The newest version is first.
Download the newest version from the [Releases](../../releases/latest) page.

## 1.6.3 (2026-12-24)

- Now built on .NET 10, Microsoft's current long-term version, so it gets Windows security fixes again (support for .NET 8 ended in November 2026).

## 1.6.2 (2026-12-24)

- Security fix: the Deep check and the FPS check helpers (they run with admin rights) now write only new files with names that Sensei made, and never through a folder link. Before, another program on the PC could point them at a different file.

## 1.6.1 (2026-12-05)

- New: What's New. After an update, Sensei shows one time what changed. You can still move and use the window while it is open.
- Fix: a game data update failed when it had new Setting Dojo lessons (Sensei checked the Dojo file as if it were game data and stopped the update).
- Fix: after an update, the new Sensei now finds an old Sensei window that is still open and closes it.

## 1.6.0 (2026-12-03)

- New: Setting Dojo. On your game plan, click the name of a setting (for example Shadows). A card shows what the setting does, its FPS cost, a tip, and two small moving pictures: low or off, and high or on. A crane flies over Sensei's dojo and cherry blossoms fall, so you can see what motion blur, frame generation, V-Sync and the other settings change.
- The pictures play in step. When Windows animation effects are off, the card shows still pictures.

## 1.5.2 (2026-12-01)

- Tab, step and page names now use title case: Game Plan, Can I Run It?, Anti-Cheat Check, FPS Check, Your Hardware, Pick a Game, Pick a Goal and Your Game Plan.
- Master RAMen's size now follows the window: about a quarter of the window height (180 to 300 pixels), always with sharp pixels.

## 1.5.1 (2026-12-01)

- Fix: after Update now, the old Sensei window closes by itself. The new version also closes an old version that is still open, and says that the update is installed.

## 1.5.0 (2026-12-01)

- New: FPS check tab. Measure your real FPS before and after your changes: pick the game, click Start (Sensei opens Steam and Epic games), play 1 to 3 minutes, leave the game window and click Stop. Sensei shows the average FPS, the 1% low and the change in percent. He only listens to the Windows frame log (admin rights, with an explanation first). He never reads game memory and adds no overlay.
- New: logs. Sensei writes one small log file per day (what he did and every error) and deletes it after 7 days. The log has no user name and no PC name, and it stays on your PC. Click the gear, then Open logs folder. Report a bug can add the last log lines when you select the box, and you can read them first.
- Cleaner look: the name Settings Sensei fills the top left. Each page has one short line; point at the (i) mark next to the title for the details.
- Layout fixes for a normal window, full screen and vertical monitors.
- Sensei now always opens in the middle of your main monitor.

## 1.4.0 (2026-12-01)

- New: the Settings menu. Click the gear next to Online (top left). Theme, Holiday costumes, Check for updates, Suggest a feature, Suggest a game and Report a bug are now in this menu. The sidebar shows only the tabs and Your path.
- When a new version or new game data is ready, the gear shows a small green dot.

## 1.3.0 (2026-11-30)

- New: Game update watch. After you click Apply, Sensei remembers the lines he changed (on this PC only). Each time he starts, he reads those settings files again. When a game update, cloud saves or a change in the game menu gave a line another value, Sensei tells you, and the game shows a red Settings changed badge in Pick a game.
- Game update watch: Apply again changes the lines back with the normal Apply rules (the game must be closed, Sensei lists every change, and he saves a backup first). Not now hides the notice until Sensei starts again. Stop watching this game makes Sensei forget it. After Restore backup, Sensei also forgets the game.

## 1.2.0 (2026-11-30)

- New: light mode. Click Theme (top left) to choose Same as Windows, Dark or Light. Same as Windows is the start setting: Sensei follows the Windows light or dark setting for apps. He only reads that setting; he never changes it.
- New: vertical monitors. When the window is taller than it is wide, the sidebar moves to the top and each Game plan line shows as a card. On a vertical monitor, Sensei starts tall to use the screen.
- The window can now be narrower (720 pixels).
- New: holiday costumes. Near Halloween, Christmas, New Year, Valentine's Day, St. Patrick's Day, Easter, 4th of July and Thanksgiving (7 days before to 1 day after), Master RAMen dresses up and has holiday phrases. Sensei uses only your PC clock. Click Holiday costumes (top left) to turn them off.

## 1.1.0 (2026-11-29)

- New: the Online / Offline button (top left). Every new download starts Offline. Click it to go Online, and that copy of Sensei remembers your choice. When Offline, or without internet, he makes no connections and uses his own game data. The yes pop-ups for PCGamingWiki and the relay are gone.
- When Online, Sensei checks for a newer version once when he starts. He downloads nothing without your yes.
- New games: Rainbow Six Siege X, Cyberpunk 2077, Crimson Desert, SMITE 2, SMITE, Starfield, Fallout 76, Fallout 3, The Elder Scrolls IV: Oblivion Remastered, The Elder Scrolls V: Skyrim (2011) and The Elder Scrolls III: Morrowind.
- Call of Duty: each title in the Call of Duty app is now its own game (Modern Warfare 4, Black Ops 7, Black Ops 6, Warzone, Modern Warfare III, Modern Warfare II). After Read my settings, Sensei reads 12 lines for Modern Warfare 4 and Warzone, 9 lines for Modern Warfare III and II, and the texture resolution for Black Ops. He never changes Call of Duty files.
- New tab: Can I run it? Check how well a PC runs a game before you buy it. One search box with auto-fill (release year and publisher). Sensei's games run at once; other games come from PCGamingWiki. Each goal shows green (reaches the target), yellow (60 FPS or more, under the target) or red (under 60 FPS).
- Can I run it?: Make your own target (optional), and Change detected hardware to check a different PC. Type any part of a name (for example 1080) and pick from the list. Parts you do not change use the scan. You can name and save that PC on this computer.
- Can I run it?: Master RAMen falls through the floor in his corner, peeks up in the middle of the tab, and pulls himself up (chest up, about half the tab's height). When you leave, he goes in a puff of smoke and comes back in his corner. He cheers, says "yes, but..." or is sad, from the Middle goal's result.
- Hover over Frame rate, Middle or Quality (Pick a goal and Can I run it?) to see which target FPS Sensei uses for your hardware, why, and how to change it.
- New goals: Meta (only pro settings) and Highest quality (every setting at maximum). Sensei warns that they are not recommended.
- Game plan: a ? icon on every line that Sensei cannot read or change. Hover over it to see why. A check mark shows lines that already have the suggested value.
- Game plan: Tick is now Select. The Apply selected changes button is at the bottom right, next to Back.
- Your path: click a step to go straight to it. Your path shows only on the Game plan tab.
- Pick a goal: ? help for upscaling Balanced, a smaller box for your own target FPS, and estimates shown with ~.
- Before you send a bug report, game suggestion or idea, Sensei checks for a newer version and for changes that possibly already fix it.
- Sensei can update himself after you say yes. If he cannot, he tells you why and shows the download page.
- Check for updates also checks for a newer program version.
- Suggest this game is no longer on the Pick a game bar. Use Suggest a game in the sidebar.
- Colors: muted baby blue accents, muted pink Current values, light text in every dialog.
- Fixed: sidebar button text was cut off (for example the last letter of Check for updates).

## 1.0.0 (2026-11-29)

- First release: hardware scan, game finder, goals (Frame rate, Middle, Quality), game plan with Apply and Restore backup.
- Anti-cheat check (report only).
- Read my settings for League of Legends, World of Warcraft, Roblox and Honkai: Star Rail.
- PCGamingWiki tips for games without Sensei data.
- Report a bug, Suggest a game, Suggest a feature and Check for updates through Sensei's relay.
