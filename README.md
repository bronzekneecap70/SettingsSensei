<div align="center">

<img src="assets/icon.svg" width="140" alt="Settings Sensei — a pixel-art sensei with a tech visor">

# Settings Sensei

**Your personal coach for in-game graphics settings.**
*The sensei teaches. You make the moves.*

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6)
![No install](https://img.shields.io/badge/install-none%20needed-2ea44f)
![You decide](https://img.shields.io/badge/changes-only%20when%20you%20say%20so-8ecfc9)
![Free](https://img.shields.io/badge/price-free-ffc83d)

</div>

<p align="center"><a href="https://github.com/bronzekneecap70/PixelPosse"><b>🔥 Part of the Pixel Posse</b></a>: eight free Windows helpers with pixel-art mascots. Get them all in one download.</p>

> [!WARNING]
> **Early version.** Settings Sensei is still very new, and not every feature is fully tested. Use it at your own risk and be careful. Sensei saves a backup before he changes a file, and **Restore backup** and other undo buttons exist, but do not count on them.

---

## 🥋 What is this?

Ever opened a game's graphics menu and wondered which of the 40 sliders actually matter? Settings Sensei answers that question.

It checks your hardware, reads the settings of the game you pick, and tells you exactly what to change to get the experience you want:

| Goal | What you get |
|---|---|
| ⚡ **Frame rate** | Maximum FPS and minimum input lag. Built for competitive games. |
| ⚖️ **Middle** | A balance of smooth gameplay and a good-looking picture. |
| 🎨 **Quality** | The best picture your PC can show while it stays smooth. |

Your guide is **Master RAMen**, a pixel-art sensei who got into tech when RAM got so expensive that noodles were all he could afford. Expect wisdom like *"Wax on, V-Sync off."*

> **Settings Sensei changes nothing unless you say so.** It reads and suggests. For supported games you can select the changes you want and click **Apply**. Then Sensei checks that the game is closed, saves a backup of the game's settings file, and changes only the lines you selected. **Restore backup** puts the old file back. Sensei never changes Windows, drivers, the BIOS or your monitor.

---

## 🧭 How it works

**1. It scans your PC.**
Settings Sensei finds your CPU, graphics card (with its video memory), RAM, and your monitor's resolution and refresh rate.

**2. You check the results.**
A screen shows everything the scan found. Is something wrong or missing? Pick the correct part from a list. The program remembers your choice.

**3. You pick a game.**
It finds games from Steam, Epic, Battle.net, Riot, EA, Ubisoft, and more. You choose **one** game at a time. It does not scan your whole library.

**4. You pick a goal.**
Frame rate, Middle, or Quality. Want a specific number? Type your own target FPS.

**5. You get your game plan.**
A clear table shows what to change, what you gain, and in what order:

| Setting | Current | Suggested | Expected gain | Impact | Depends on |
|---|---|---|---|---|---|
| Shadows | Ultra | Medium | +12–18% FPS | High | — |
| Upscaling | Off | DLSS Quality | +30–45% FPS | Very high | — |
| Frame generation | Off | On | +60–80% FPS, slightly more lag | Very high | Upscaling on |

- **Current** is what your game uses now. If Sensei cannot read the game's settings, you see *"Not read"*. Point at it to see why.
- **Apply:** select the lines you want and click **Apply selected changes**. Lines without a select box are changed in the game yourself.
- **Impact** goes from *Very high* to *Very low*, so you can start with the changes that matter most.
- **Depends on** tells you which changes must come first or go together.
- **Not sure what a setting does?** Click its name to open the **Setting Dojo** (see below).

**Is your PC not strong enough for the goal?** The sensei tells you honestly. Then it offers a target that your hardware can actually reach.

---

## 📜 The sensei's rules

- **Sharp picture first.** The game always runs at your monitor's native resolution, and never under 1080p. Quality settings go down before resolution does.
- **Smart upscaling.** It suggests DLSS (NVIDIA), FSR (AMD and others), or XeSS (Intel), based on your graphics card. Quality modes come first.
- **Frame rate goal:** lowest latency, no frame generation, and the "pro" settings that help you see enemies (for example, less grass and foliage).
- **Quality goal:** the best picture at 120 FPS or more, or at your monitor's refresh rate if it is lower. Ray tracing and frame generation only when the game stays smooth.
- **In-game settings only.** No Windows tweaks, no BIOS, no driver or monitor changes. Not even as suggestions. The one exception is the anti-cheat check below, and it only reports.
- **You decide.** Sensei changes a game's settings file only after you select lines and click **Apply**, only while the game is closed, and always with a backup first.

## 🥋 Setting Dojo

Click the name of any setting on your game plan. A card shows:

- **What it does**, in one or two plain lines.
- **FPS cost**, from *Very low* to *Very high*.
- **Two small moving pictures:** low or off, and high or on. A crane flies over Sensei's dojo, cherry blossoms fall and koi swim, so you can see what changes. For example, motion blur smears the crane, and V-Sync stops the tear line.
- **Sensei's tip** for that setting.

<img src="docs/setting-dojo-motion-blur.gif" width="660" alt="Setting Dojo: motion blur off on the left, on at the right; the crane leaves a smear when it is on">

The pictures are drawn by Sensei to show the idea; each game looks different. When Windows animation effects are off, the pictures stand still.

## 🌗 Light, dark and vertical monitors

- Click the **gear** (top left, next to Online), then **Theme**, to choose **Same as Windows**, **Dark** or **Light**. Same as Windows is the start setting. Sensei only reads the Windows setting; he never changes it.
- On a vertical monitor (or any window that is taller than it is wide), the sidebar moves to the top and each Game Plan line shows as a card.

## 🎃 Holiday costumes

- Near Halloween, Christmas, New Year, Valentine's Day, St. Patrick's Day, Easter, 4th of July and Thanksgiving, Master RAMen wears a costume and has holiday phrases. It starts 7 days before the holiday and stops 1 day after it.
- Sensei uses only your PC clock. Click the **gear** (top left), then **Holiday costumes**, to turn them off.

---

## 🔎 Can I Run It?

Check how well a PC runs a game **before you buy it**.

- Type a game in the search box. The list shows the release year and the publisher. Sensei's own games run at once, offline. When Sensei is Online, any other game comes from PCGamingWiki.
- Each goal shows a color: 🟢 **green** reaches the target, 🟡 **yellow** is 60 FPS or more but under the target, 🔴 **red** is under 60 FPS. Hover over a goal to see which target Sensei uses and why.
- **Make your own target** is optional. Leave it empty to use Sensei's targets.
- **Change Detected Hardware** checks a different PC, for example a friend's. Type any part of a name (such as *1080*) and pick from the list. Parts you do not change use your scan. Naming and saving that PC is optional, and it stays on your computer.
- Master RAMen peeks up in the middle of the tab and reacts to the result.

It is an estimate, not a promise.

---

## ⏱️ FPS Check

Measure your **real** FPS before and after your changes.

1. Open the **FPS Check** tab and pick the game.
2. Select **Before my changes** and click **Start**. Sensei opens the game (Steam and Epic games; start other games yourself).
3. Play for 1 to 3 minutes, leave the game window, and click **Stop**.
4. Apply your game plan, select **After my changes**, and do the same again in the same place.

Sensei shows the **average FPS**, the **1% low** (the slowest 1% of frames: it shows stutter) and the change in percent. The results stay on your PC.

**How it works:** Windows writes a note in its frame log for every frame a game shows. Sensei only listens to this log, the same way FPS tools such as PresentMon do. He never reads game memory and adds no overlay. Windows lets only an admin read this log, so Sensei explains this first and then Windows asks you. Some games that use Vulkan or OpenGL do not write to this log.

---

## 🛡️ Anti-Cheat Check

Some anti-cheats (for example FACEIT, Riot Vanguard, Call of Duty Ricochet and EA Javelin) only let you play when certain Windows security features are on, like **TPM 2.0**, **Secure Boot** or **VBS**. The **Anti-Cheat Check** tab checks your PC against each anti-cheat's current requirements and shows:

- ✅ Meets the requirement
- ❌ Does not meet it, with a link to the official help page of that anti-cheat
- 🔍 Check manually (when Windows does not let a normal program read it)

The check **only reads**. Sensei never changes Windows, BIOS or driver settings, and he does not walk you through BIOS changes: the official help pages do that.

**About admin rights:** most items are readable as a normal user. One item (if the TPM is enabled and activated) can only be read with admin rights. If you start the **Deep check**, Sensei first explains why, and then Windows asks for your permission. You can always say no; the rest of the program works without admin rights.

Anti-cheat requirements change often. They are kept in the updatable data file, and every result links to the official source.

---

## 🎮 Supported games

Sensei knows **42 games**, including Counter-Strike 2, Rainbow Six Siege X, Cyberpunk 2077, Crimson Desert, every Call of Duty in the Call of Duty app (Modern Warfare 4, Black Ops 7, Black Ops 6, Warzone, Modern Warfare III and II), SMITE 2, Starfield, Fallout 76, Fortnite, Valorant, League of Legends, ARC Raiders, The Witcher 3, Skyrim, Minecraft, and Roblox.

👉 See the full list in [`data/games`](data/games).

**Your game is not on the list?**
- When Sensei is Online, he can look up public info about the game on [PCGamingWiki](https://www.pcgamingwiki.com) and give general tips (marked *"General estimate"*).
- Click the **gear** (top left), then **Suggest a game**. The most-requested games get added first.
- Have an idea for Sensei? Click the **gear**, then **Suggest a feature**.

---

## 🔒 Privacy

Short version: **the sensei keeps no secrets, because it collects none.**

- ❌ No account, no ads, no tracking.
- ❌ It never sends your hardware info, your game list, your user name, or your PC name.
- ❌ It never asks for admin rights unless you start the anti-cheat Deep check, and it never changes anything with them.
- ✅ **You control the network with one button.** The button at the top left shows **Online** (green) or **Offline** (pastel red). Every new download of Sensei starts **Offline**. Click the button to go Online, and that copy of Sensei remembers your choice the next time you open it. When he is Offline, or when there is no internet connection, he makes no connections at all and uses only his own game data.
- ✅ When Online, Sensei checks for a newer version once when he starts. He downloads nothing without your yes, and nothing is sent without your click on **Send**.
- ✅ Online, Sensei connects only for these:

| Feature | What is sent |
|---|---|
| Check for updates | Nothing. It asks Sensei's relay for the newest version number, game data and change log. With **Update now**, it downloads the new SettingsSensei.exe and checks it before use. |
| PCGamingWiki lookup and auto-fill (Can I Run It?) | Only the game name or the text you type. |
| Suggest a game | Only what you type: the game name, launcher, where to buy it and your note, plus the program version. |
| Suggest a feature | Only what you type: the name and description of your idea, plus the program version. |
| Report a bug | Only what you type, the error code, and (if you select the boxes) the program version, your part names and the last lines of Sensei's log. |

The request relay does not store IP addresses or anything else about you.

**Logs:** Sensei writes one small log file per day (what he did and every error) and deletes it after 7 days. The log has no user name and no PC name, and it stays on your PC. Click the **gear**, then **Open logs folder**, to read it.

---

## 🚀 Get started

1. Open the [**Releases**](../../releases/latest) page and download **`SettingsSensei.exe`**.
2. Double-click it. You do not need to install anything.

**What's new?** See the [change log](CHANGELOG.md). Sensei can also update himself: click the **gear** (top left), then **Check for updates**, then **Update now**.

**Requirements:** Windows 10 or 11 (64-bit).

### First start: Chrome and Windows warnings

Settings Sensei is a small free program. It does not have a paid certificate, so Chrome and Windows do not know it yet. They show a warning the first time. The warning does not mean that the file is dangerous.

**Chrome says "SettingsSensei.exe isn't commonly downloaded"**

1. Open the downloads list (**Ctrl+J**) or click the download icon at the top right.
2. Click **⋮** (three dots) next to `SettingsSensei.exe`.
3. Click **Keep**. If Chrome asks again, click **Keep anyway**.

**Windows says "Windows protected your PC"**

1. Click **More info**.
2. Click **Run anyway**.

Windows asks only the first time for each version.

> Only do this for a copy that you got from the Releases page or directly from the friend who gave you Settings Sensei. Never run a copy from another website.

---

## ⚠️ Good to know

FPS numbers are estimates. Your results can change with drivers, game patches, and the map or scene you play. All game names are trademarks of their owners. Settings Sensei is a fan project and has no connection to any game studio or hardware company.

**Credits:** The program font is [Shojumaru](https://fonts.google.com/specimen/Shojumaru) by Astigmatic, used under the SIL Open Font License 1.1 (the license text is built into the program).

<div align="center">

*Made with patience, like any good sensei.* 🥋

</div>

---

## 💬 A note from the creator

This program is part of the Pixel Posse, a side project I built to make game settings and everyday PC problems easier to figure out.

A heads-up: I don't have the time to learn all of this on my own, so AI helped write the code. If that's not for you, this is your warning.

This is my first time making something like this, so please be careful. Read what the program tells you before you click, and don't push any changes you're unsure about.

If something could be easier, please send a **Suggest a Feature**. Your idea might help you and a lot of other people too. If something goes wrong, please send a **Report a Bug** so I can track it down and fix it. You'll find both in the gear menu.

Thanks for giving the posse a try!
