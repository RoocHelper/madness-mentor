<p align="center">
  <img src="docs/images/banner.png" alt="Madness Mentor by Williams" width="100%">
</p>

<p align="center">
  <a href="https://github.com/RoocHelper/madness-mentor/releases/latest"><img alt="Versi terbaru" src="https://img.shields.io/github/v/release/RoocHelper/madness-mentor?label=versi&color=e3a949"></a>
  <a href="https://github.com/RoocHelper/madness-mentor/releases"><img alt="Unduhan" src="https://img.shields.io/github/downloads/RoocHelper/madness-mentor/total?label=unduhan&color=3ddc84"></a>
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4">
  <img alt="Portable" src="https://img.shields.io/badge/portable-tanpa%20install-8a5cf6">
  <img alt="Dota 2 · Midway of Madness" src="https://img.shields.io/badge/Dota%202-Midway%20of%20Madness-c23c2a">
</p>

<p align="center">
  <b>Coach kamu untuk Midway of Madness di Dota 2.</b><br>
  Build, souvenir, item dan pilihan NPC untuk setiap hero, overlay di atas game,<br>
  dan coach AI yang membaca shop lalu bilang apa yang harus dibeli. Satu exe portable.
</p>

<p align="center">
  <a href="https://github.com/RoocHelper/madness-mentor/releases/latest"><b>⬇️ Unduh Madness Mentor</b></a>
  &nbsp;·&nbsp;
  <a href="README.md">🇬🇧 Read in English</a>
</p>

---

## ✨ Fitur

<img src="docs/images/guide-id.png" alt="Halaman Panduan" width="100%">

### 📖 Panduan: offline, tanpa AI, gratis
- Pilih hero, atau biarkan aplikasi **mengikuti hero yang sedang kamu mainkan** (lewat Game State Integration Dota 2).
- **Upgrade Points** (Strange Exchange) untuk 80 poin penuh, versi *Umum / caster* atau *Hitter*, lengkap dengan urutan belinya.
- **Urutan skill populer**, per level.
- **Souvenir awal** diurutkan menurut win rate di difficulty Puppet King, berdampingan dengan angka dari analisis video thewondercow.
- **Item, antique dan augment** bertanda BAGUS atau KURANG untuk hero itu, dengan win rate dan pick rate.
- **Pilihan NPC**: apa yang diberikan tiap NPC, dan mana yang sebaiknya diambil.
- **Cek build**: membandingkan inventory kamu sekarang (dari GSI) dengan build yang sering menang.
- **Musuh Eldritch**: efek masing-masing dan cara menghadapinya.

### 🎁 Pemilih souvenir
<img src="docs/images/guide-picker-id.png" alt="Pemilih souvenir dan ranking item" width="100%">

- Pilih tiga souvenir yang ditawarkan, aplikasi langsung menyebut yang harus diambil beserta alasannya.

### 🎮 Overlay di atas game
<img src="docs/images/overlay-id.png" alt="Overlay dalam game: tab Coach dan Item" width="100%">

- Jendela kecil yang selalu di atas Dota 2 (set game ke **Borderless Window**), berisi hero, gold dan dua tab.
- **COACH**: jawaban F8 terakhir, tepat di depan mata, plus kolom untuk bertanya lagi.
- **ITEM**: item target beserta berapa bagian resepnya yang sudah kamu punya, dan semua upgrade yang bisa dibuat dari inventory.
- Bisa diubah ukurannya, ukuran teksnya, dibuat **klik tembus** (F6), atau disembunyikan (F7).

### 🤖 Coach AI (opsional)
<img src="docs/images/coach-id.png" alt="Halaman Coach AI" width="100%">

- Tekan **F8** saat shop atau pilihan souvenir terbuka. Coach melihat screenshot plus gold, item dan stage kamu secara langsung, lalu menjawab singkat: **apa yang dibeli, perlu pin atau tidak, apa yang dilewati, apa berikutnya**, lengkap dengan hitungan gold.
- Coach paham mode ini: cheat sheet hero, data augment, NPC dan boss dari file game, serta win rate per hero dari midwaystats.com.
- Tambahkan **aturanmu sendiri** (misalnya "Eul's sebelum atau saat Stage 3-3") dan catatan; update tidak pernah menimpanya.
- Butuh langganan Claude dan [Claude Code](https://claude.com/claude-code). Tanpa itu, semua fitur lain tetap jalan.

### 🧪 Resep item
<img src="docs/images/recipes-id.png" alt="Resep item" width="100%">

- Semua item shop Midway dan antique untuk hero kamu, dipecah sampai komponen dasar dan biaya resep.
- Komponen yang sudah kamu bawa **dicentang otomatis** dari GSI, jadi total menunjukkan sisa yang harus dibayar.
- Beri bintang untuk menjadikannya **target**; target tampil di tab ITEM overlay.

### ⬆️ Upgrade inventory
<img src="docs/images/upgrade-id.png" alt="Upgrade inventory" width="100%">

- Untuk tiap item yang kamu punya: semua item shop dan antique yang bisa dibuat darinya, sisa gold yang dibutuhkan, dan apakah gold kamu sudah cukup.
- Ada juga: **Cari Item** di semua item, **Souvenir Hero** per hero, dan **Tampilan & Tema** untuk mengganti warna.

### 🌐 Bahasa Indonesia atau English
<img src="docs/images/languages.png" alt="Halaman yang sama dalam Bahasa Indonesia dan English" width="100%">

- Ganti lewat **bendera** di bawah logo (atau di overlay). Coach AI ikut menjawab dalam bahasa yang dipilih.

### 🔄 Update sendiri
- Saat dibuka, aplikasi mengecek versi baru di GitHub. Satu klik untuk mengunduh, **mengecek file dengan SHA-256**, mengganti exe, lalu membuka ulang.
- Data game dan statistik punya tombol sendiri: **Perbarui data game** (item, augment, NPC, boss dari file Dota 2 terbaru) dan **Perbarui statistik** (win rate dari midwaystats.com).

---

## ⬇️ Unduh dan jalankan

Buka [rilis terbaru](https://github.com/RoocHelper/madness-mentor/releases/latest), lalu pilih salah satu:

| File | Untuk siapa |
|---|---|
| `MadnessMentor-portable.zip` | **Disarankan.** Ekstrak di mana saja (jangan di *Program Files*), lalu jalankan `MadnessMentor.exe`. Sudah termasuk panduan singkat. |
| `MadnessMentor.exe` | Aplikasinya saja, kalau sudah paham. |

Tidak perlu install. Semua yang disimpan aplikasi ada di folder `Mentor Data` di samping exe, jadi seluruh folder bisa dipindah atau disalin.

**Pertama kali:**
1. Buka **GSI & Pengaturan → Pasang GSI**, lalu restart Dota 2.
2. Set Dota 2 ke **Borderless Window**, supaya overlay bisa tampil di atas game.
3. Klik **Perbarui statistik** sekali (di menu Coach AI) untuk mengambil win rate per hero.
4. *(Opsional, untuk Coach AI)* pasang [Claude Code](https://claude.com/claude-code), lalu **Coach AI → Login Claude** sekali.

**Yang dibutuhkan:** Windows 10 atau 11 (64-bit) dan Microsoft Edge WebView2 (sudah ada di Windows 11 dan kebanyakan PC Windows 10).

> **Windows SmartScreen** mungkin menampilkan "Windows protected your PC", karena aplikasi ini tidak punya sertifikat berbayar. Klik **More info → Run anyway**.

---

## ⌨️ Hotkey

Bisa dipakai saat di dalam game:

| Tombol | Fungsi |
|---|---|
| `F8` | Tanya coach soal yang ada di layar (shop atau pilihan souvenir) |
| `Ctrl + F8` | Atur area screenshot (sekali saja, kalau HUD kamu tidak biasa) |
| `F7` / `Ctrl + Alt + I` | Tampilkan / sembunyikan overlay |
| `F6` / `Ctrl + Alt + O` | Klik tembus overlay on / off |

F8, F7, F6 dan Ctrl + F8 bisa diganti di `Mentor Data\config.json` (`hotkey_analisis`, `hotkey_tampil_sembunyi`, `hotkey_klik_tembus`, `hotkey_kalibrasi`).

---

## ❓ Pertanyaan

<details>
<summary><b>Apakah ada yang harus dibayar?</b></summary>

Tidak. Panduan, pemilih souvenir, resep, upgrade dan overlay gratis dan jalan offline. Hanya **Coach AI** yang butuh langganan Claude, karena memakai Claude Code di PC kamu.
</details>

<details>
<summary><b>Apakah akun Dota 2 bisa kena ban?</b></summary>

Aplikasi ini tidak menyentuh game. Ia membaca data yang dikirim Dota 2 sendiri lewat **Game State Integration**, fitur resmi yang memang dibuat untuk tool seperti ini, dan hanya mengambil screenshot saat kamu menekan F8. Overlay adalah jendela terpisah.
</details>

<details>
<summary><b>Hero, gold atau item tidak muncul?</b></summary>

Pasang GSI dari **GSI & Pengaturan** lalu restart Dota 2. Titik di kiri bawah berubah hijau saat data masuk. Kalau tetap abu-abu, pastikan port yang sama (tertera di halaman itu) tidak dipakai aplikasi lain.
</details>

<details>
<summary><b>Overlay tidak tampil di atas game?</b></summary>

Dota 2 harus berjalan di **Borderless Window**; jendela lain tidak bisa tampil di atas fullscreen eksklusif. Tekan F7 kalau overlay sedang tersembunyi.
</details>

<details>
<summary><b>Di mana pengaturan dan aturanku disimpan?</b></summary>

Di folder `Mentor Data` di samping `MadnessMentor.exe`. Aturan coach milikmu ditulis di `Mentor Data\aturan_tambahan.txt`; update tidak pernah menyentuh file itu maupun catatanmu.
</details>

<details>
<summary><b>Ada hero atau patch baru?</b></summary>

Klik **Perbarui data game** dan **Perbarui statistik** di menu Coach AI. Aplikasi mengambil file Dota 2 dan win rate terbaru, tanpa perlu update aplikasi.
</details>

---

## 🙏 Terima kasih

- **thewondercow**: analisis Midway of Madness dan cheat sheet hero, dipakai dengan izinnya. Dukung dia di [YouTube](https://www.youtube.com/watch?v=VjzXnWd2TuE) dan [Patreon](https://www.patreon.com/TheWonderCow).
- **[midwaystats.com](https://midwaystats.com)**: win rate item, augment, souvenir dan urutan skill per difficulty (dari data [OpenDota](https://www.opendota.com)). Tiap pengguna mengunduhnya sendiri hanya saat tombol diklik.
- **[SteamDatabase / GameTracking-Dota2](https://github.com/SteamDatabase/GameTracking-Dota2)**: file game Dota 2 (item, augment, souvenir, NPC, boss).
- Dibuat dengan [.NET](https://dotnet.microsoft.com) dan [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/); berkembang dari **Madness Item Helper by Williams**.

## 🛠️ Untuk developer

- Build: `dotnet publish src/MadnessMentor.csproj -c Release -o out` (.NET 10; bisa di Linux juga).
- Rilis: naikkan `<Version>` di `src/MadnessMentor.csproj`, tambahkan `notes/vX.Y.Z.md`, lalu push tag `vX.Y.Z` atau jalankan workflow **release**. GitHub Actions membuat exe, `.sha256` dan zip portable, lalu menerbitkan rilis; aplikasi yang sudah terpasang akan mengambilnya sendiri.

---

Madness Mentor adalah proyek buatan penggemar dan **tidak berafiliasi dengan Valve**. Dota 2 dan Midway of Madness adalah merek dagang Valve Corporation; semua aset game milik pemiliknya.
