<p align="center">
  <img src="docs/images/banner.png" alt="Madness Mentor by Williams" width="100%">
</p>

<p align="center">
  <a href="https://github.com/RoocHelper/madness-mentor/releases/latest"><img alt="Latest version" src="https://img.shields.io/github/v/release/RoocHelper/madness-mentor?label=version&color=e3a949"></a>
  <a href="https://github.com/RoocHelper/madness-mentor/releases"><img alt="Downloads" src="https://img.shields.io/github/downloads/RoocHelper/madness-mentor/total?label=downloads&color=3ddc84"></a>
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4">
  <img alt="Portable" src="https://img.shields.io/badge/portable-no%20install-8a5cf6">
  <img alt="Dota 2 · Midway of Madness" src="https://img.shields.io/badge/Dota%202-Midway%20of%20Madness-c23c2a">
</p>

<p align="center">
  <b>Your coach for Dota 2's Midway of Madness.</b><br>
  Builds, souvenirs, items and NPC picks for every hero, an overlay on top of the game,<br>
  and an AI coach that reads your shop and tells you what to buy. One portable exe.
</p>

<p align="center">
  <a href="https://github.com/RoocHelper/madness-mentor/releases/latest"><b>⬇️ Download Madness Mentor</b></a>
  &nbsp;·&nbsp;
  <a href="README.id.md">🇮🇩 Baca dalam Bahasa Indonesia</a>
</p>

---

## ✨ Features

<img src="docs/images/guide.png" alt="The Guide page" width="100%">

### 📖 Guide: works offline, no AI, free
- Pick a hero, or let the app **follow the hero you are playing** (through Dota 2's Game State Integration).
- **Upgrade Points** (Strange Exchange) for all 80 points, as a *General / caster* plan or a *Hitter* plan, with the order to buy them in.
- The **popular skill order**, level by level.
- **Starting souvenirs** ranked by win rate at Puppet King difficulty, next to the numbers from thewondercow's video analysis.
- **Items, antiques and augments** marked GOOD or WEAK for that hero, with win rate and pick rate.
- **NPC choices**: what each NPC gives, and which one to take.
- **Build check**: compares your current inventory (from GSI) with what wins.
- **Eldritch enemies**: what each one does, and how to deal with it.

### 🎁 Souvenir picker
<img src="docs/images/guide-picker.png" alt="Souvenir picker and item ranking" width="100%">

- Choose the three souvenirs you are offered and the picker names the one to take, with the reason under it.

### 🎮 Overlay on top of the game
<img src="docs/images/overlay.png" alt="The in-game overlay: Coach and Item tabs" width="100%">

- A small window that stays on top of Dota 2 (set the game to **Borderless Window**), with your hero, gold and two tabs.
- **COACH**: the answer to your last F8, right where you need it, plus a box to ask a follow-up.
- **ITEM**: your target items with how much of each recipe you already own, and every upgrade you can build from your inventory.
- Resize it, change the text size, make it **click-through** (F6), or hide it (F7).

### 🤖 Coach AI (optional)
<img src="docs/images/coach.png" alt="The Coach AI page" width="100%">

- Press **F8** while the shop or a souvenir choice is open. The coach looks at the screenshot plus your live gold, items and stage, and answers in a few lines: **what to buy, whether to pin, what to skip, what comes next**, with the gold math.
- It knows the mode: hero cheat sheets, the game's own augment, NPC and boss data, and per-hero win rates from midwaystats.com.
- Add **your own rules** (for example "always have Eul's by Stage 3-3") and notes; updates never overwrite them.
- Needs a Claude subscription and [Claude Code](https://claude.com/claude-code). Without one, everything else in the app still works.

### 🧪 Item recipes
<img src="docs/images/recipes.png" alt="Item recipes" width="100%">

- Every Midway shop item and antique for your hero, broken down to its basic parts and recipe cost.
- Parts you already carry are **ticked automatically** from GSI, so the total shows what is left to pay.
- Star an item to make it a **target**; targets appear in the overlay's ITEM tab.

### ⬆️ Inventory upgrades
<img src="docs/images/upgrade.png" alt="Inventory upgrades" width="100%">

- For each item you own: every shop item and antique it can turn into, the gold still needed, and whether you can afford it now.
- Also: **Item search** across all items, **Hero souvenirs** for each hero, and **Look & Theme** to change colours.

### 🌐 English or Indonesian
<img src="docs/images/languages.png" alt="The same page in Indonesian and in English" width="100%">

- Switch with the **flag** under the logo (or in the overlay). The AI coach answers in the language you pick.

### 🔄 Updates itself
- When it starts, the app checks GitHub for a new version. One click downloads it, **checks it with SHA-256**, swaps the exe and restarts.
- Game data and statistics have their own buttons: **Update game data** (items, augments, NPCs, bosses from the latest Dota 2 files) and **Update statistics** (win rates from midwaystats.com).

---

## ⬇️ Download and run

Go to the [latest release](https://github.com/RoocHelper/madness-mentor/releases/latest) and pick one:

| File | Who it is for |
|---|---|
| `MadnessMentor-portable.zip` | **Recommended.** Unzip it anywhere (not in *Program Files*) and run `MadnessMentor.exe`. Comes with a short guide. |
| `MadnessMentor.exe` | The app on its own, if you already know your way around. |

Nothing to install. Everything the app saves lives in a `Mentor Data` folder next to the exe, so you can move or copy the whole folder.

**First time:**
1. Open **GSI & Settings → Install GSI**, then restart Dota 2.
2. Set Dota 2 to **Borderless Window**, so the overlay can show on top.
3. Click **Update statistics** once (in the Coach AI menu) to fetch per-hero win rates.
4. *(Optional, for Coach AI)* install [Claude Code](https://claude.com/claude-code), then **Coach AI → Login Claude** once.

**You need:** Windows 10 or 11 (64-bit) and Microsoft Edge WebView2 (already there on Windows 11 and most Windows 10 PCs).

> **Windows SmartScreen** may say "Windows protected your PC", because the app has no paid certificate. Click **More info → Run anyway**.

---

## ⌨️ Keyboard shortcuts

These work while you are in the game:

| Key | What it does |
|---|---|
| `F8` | Ask the coach about what is on screen (shop or souvenir choice) |
| `Ctrl + F8` | Set the screenshot area (once, if your HUD is unusual) |
| `F7` / `Ctrl + Alt + I` | Show / hide the overlay |
| `F6` / `Ctrl + Alt + O` | Overlay click-through on / off |

F8, F7, F6 and Ctrl + F8 can be changed in `Mentor Data\config.json` (`hotkey_analisis`, `hotkey_tampil_sembunyi`, `hotkey_klik_tembus`, `hotkey_kalibrasi`).

---

## ❓ Questions

<details>
<summary><b>Do I need to pay for anything?</b></summary>

No. The Guide, souvenir picker, recipes, upgrades and overlay are free and work offline. Only the **Coach AI** needs a Claude subscription, because it uses Claude Code on your PC.
</details>

<details>
<summary><b>Can this get my Dota 2 account banned?</b></summary>

The app does not touch the game. It reads what Dota 2 itself sends through **Game State Integration**, the official feature made for tools like this, and takes a screenshot only when you press F8. The overlay is a separate window.
</details>

<details>
<summary><b>The hero, gold or items do not show up?</b></summary>

Install GSI from **GSI & Settings** and restart Dota 2. The dot at the bottom left turns green when data arrives. If it stays grey, check that no other app uses the same port (shown on that page).
</details>

<details>
<summary><b>The overlay does not show over the game?</b></summary>

Dota 2 must run in **Borderless Window**; a window cannot sit on top of exclusive fullscreen. Press F7 to bring it back if it is hidden.
</details>

<details>
<summary><b>Where are my settings and rules kept?</b></summary>

In the `Mentor Data` folder next to `MadnessMentor.exe`. Your own coach rules go in `Mentor Data\aturan_tambahan.txt`; updates never touch that file or your notes.
</details>

<details>
<summary><b>A new hero or patch came out?</b></summary>

Click **Update game data** and **Update statistics** in the Coach AI menu. The app fetches the newest Dota 2 files and win rates; no app update is needed.
</details>

---

## 🙏 Thanks

- **thewondercow**: Midway of Madness analysis and hero cheat sheets, used with his permission. Support him on [YouTube](https://www.youtube.com/watch?v=VjzXnWd2TuE) and [Patreon](https://www.patreon.com/TheWonderCow).
- **[midwaystats.com](https://midwaystats.com)**: win rates for items, augments, souvenirs and skill orders per difficulty (from [OpenDota](https://www.opendota.com) data). Each user downloads them only when they click the button.
- **[SteamDatabase / GameTracking-Dota2](https://github.com/SteamDatabase/GameTracking-Dota2)**: the Dota 2 game files (items, augments, souvenirs, NPCs, bosses).
- Built with [.NET](https://dotnet.microsoft.com) and [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/); grew out of **Madness Item Helper by Williams**.

## 🛠️ For developers

- Build: `dotnet publish src/MadnessMentor.csproj -c Release -o out` (.NET 10; builds on Linux too).
- Release: bump `<Version>` in `src/MadnessMentor.csproj`, add `notes/vX.Y.Z.md`, then push a `vX.Y.Z` tag or run the **release** workflow. GitHub Actions builds the exe, its `.sha256` and the portable zip, and publishes the release; installed apps pick it up by themselves.

---

Madness Mentor is a fan-made project and is **not affiliated with Valve**. Dota 2 and Midway of Madness are trademarks of Valve Corporation; all game art belongs to its owners.
