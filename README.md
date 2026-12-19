# Madness Mentor by Williams

**🇮🇩 Bahasa Indonesia** · [🇬🇧 English](#-english)

Coach dan helper item untuk mode **Midway of Madness** (Dota 2). Satu file exe, **portable** (tanpa install), dengan dua bahasa (Indonesia / English, klik bendera di menu kiri).

## Fitur
- **Panduan (offline, tanpa AI, gratis):** alokasi Upgrade Points, urutan skill populer, ranking souvenir awal, pemilih souvenir, item & augment BAGUS/KURANG, pilihan NPC terbaik per hero, cek build dari GSI, dan cara menghadapi musuh Eldritch.
- **Coach AI (butuh langganan Claude):** tekan **F8** saat shop atau pilihan souvenir terbuka. Coach membaca screenshot + data GSI lalu menjawab apa yang dibeli, di-pin, atau diambil.
- **Helper item:** resep lengkap, pencarian semua item, petunjuk upgrade dari inventory, souvenir per hero, dan overlay di atas game.
- **Update otomatis:** aplikasi mengecek rilis baru di GitHub saat dibuka; satu klik untuk update (file dicek dengan SHA-256).

## Cara pakai
1. Unduh **MadnessMentor-portable.zip** dari [Releases](https://github.com/RoocHelper/madness-mentor/releases/latest), ekstrak ke folder mana saja (jangan di Program Files), lalu jalankan `MadnessMentor.exe`.
   Kalau Windows SmartScreen muncul: **More info → Run anyway** (aplikasi belum ditandatangani).
2. Menu **GSI & Pengaturan → Pasang GSI**, lalu restart Dota 2.
3. Set Dota 2 ke **Borderless Window** supaya overlay tampil di atas game.
4. Tanpa langganan Claude: pakai menu **Panduan**. Dengan langganan: pasang [Claude Code](https://claude.com/claude-code), lalu **Coach AI → Login Claude** sekali.
5. Klik **Perbarui statistik** (menu Coach AI) sekali untuk mengunduh win rate per hero dari midwaystats.com.

Semua data tersimpan di folder `Mentor Data` di samping exe. Aturan milikmu tulis di `Mentor Data\aturan_tambahan.txt` dan catatan di menu Coach AI; keduanya tidak pernah ditimpa update.

## Sumber data & terima kasih
- **thewondercow**: analisis dan cheat sheet hero Midway of Madness (dipakai dengan izin). Dukung di [YouTube](https://www.youtube.com/watch?v=VjzXnWd2TuE) dan [Patreon](https://www.patreon.com/TheWonderCow).
- **[midwaystats.com](https://midwaystats.com)**: win rate item, augment, souvenir, dan urutan skill per difficulty (data dari [OpenDota](https://www.opendota.com)). Diunduh oleh tiap pengguna hanya saat tombol diklik.
- **[SteamDatabase / GameTracking-Dota2](https://github.com/SteamDatabase/GameTracking-Dota2)**: file game Dota 2 (item, augment, souvenir, NPC, boss).
- Dibangun dari **Madness Item Helper by Williams**.

Aplikasi buatan penggemar, tidak berafiliasi dengan Valve. Dota 2 adalah merek dagang Valve Corporation.

---

## 🇬🇧 English

Coach and item helper for Dota 2's **Midway of Madness** mode. One exe, **portable** (no install), in two languages (click the flag in the left menu).

### Features
- **Guide (offline, no AI, free):** Upgrade Points allocation, popular skill order, starting souvenir ranking, souvenir picker, GOOD/WEAK items & augments, best NPC choices per hero, build check from GSI, and how to handle Eldritch enemies.
- **Coach AI (needs a Claude subscription):** press **F8** while the shop or a souvenir choice is open. The coach reads the screenshot + GSI data and tells you what to buy, pin or pick.
- **Item helper:** full recipes, search across all items, upgrade hints from your inventory, souvenirs per hero, and an in-game overlay.
- **Auto update:** the app checks GitHub for a new release when it starts; one click to update (verified with SHA-256).

### How to use
1. Download **MadnessMentor-portable.zip** from [Releases](https://github.com/RoocHelper/madness-mentor/releases/latest), extract it anywhere (not in Program Files) and run `MadnessMentor.exe`.
   If Windows SmartScreen appears: **More info → Run anyway** (the app is not code-signed).
2. **GSI & Settings → Install GSI**, then restart Dota 2.
3. Set Dota 2 to **Borderless Window** so the overlay shows on top of the game.
4. No Claude subscription: use the **Guide** menu. With one: install [Claude Code](https://claude.com/claude-code), then **Coach AI → Login Claude** once.
5. Click **Update statistics** (Coach AI menu) once to download per-hero win rates from midwaystats.com.

All data lives in the `Mentor Data` folder next to the exe. Put your own rules in `Mentor Data\aturan_tambahan.txt` and notes in the Coach AI menu; updates never overwrite them.

### Data sources & thanks
- **thewondercow**: Midway of Madness analysis and hero cheat sheets (used with permission). Support him on [YouTube](https://www.youtube.com/watch?v=VjzXnWd2TuE) and [Patreon](https://www.patreon.com/TheWonderCow).
- **[midwaystats.com](https://midwaystats.com)**: item, augment, souvenir win rates and skill order per difficulty (data from [OpenDota](https://www.opendota.com)). Each user downloads it only when they click the button.
- **[SteamDatabase / GameTracking-Dota2](https://github.com/SteamDatabase/GameTracking-Dota2)**: Dota 2 game files (items, augments, souvenirs, NPCs, bosses).
- Built from **Madness Item Helper by Williams**.

Fan-made app, not affiliated with Valve. Dota 2 is a trademark of Valve Corporation.

## For developers
- Build: `dotnet publish src/MadnessMentor.csproj -c Release -o out` (.NET 10, works on Linux too).
- Release: bump `<Version>` in `src/MadnessMentor.csproj`, add `notes/vX.Y.Z.md`, then push a tag `vX.Y.Z`. GitHub Actions builds the exe, the `.sha256` and the portable zip, and publishes the release; installed apps pick it up automatically.
