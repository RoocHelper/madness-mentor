/* Madness Mentor — language switch (Indonesian / English).
   The app is written in Indonesian. In English mode this file translates the visible text
   (text nodes + title/placeholder/aria-label) with a dictionary, also for content rendered later
   (MutationObserver). Elements inside [data-no-tr] (coach answers, notes) are never touched.
   New code can also call T('indonesian', 'english') directly. */
(function () {
  'use strict';
  const KEY = 'mm_lang';
  let lang = 'id';
  try { lang = localStorage.getItem(KEY) === 'en' ? 'en' : 'id'; } catch (e) { }
  document.documentElement.lang = lang;

  const D = {
    // ---- navigation & brand
    'Menu utama': 'Main menu', 'Coach AI': 'Coach AI', 'Panduan': 'Guide', 'Resep Item': 'Item Recipes', 'Cari Item': 'Item Search',
    'Upgrade Inventory': 'Inventory Upgrades', 'Souvenir Hero': 'Hero Souvenirs', 'Tampilan & Tema': 'Look & Theme',
    'GSI & Pengaturan': 'GSI & Settings', 'GSI &amp; Pengaturan': 'GSI & Settings',
    'GSI belum terpasang': 'GSI not installed', 'GSI terpasang, menunggu game': 'GSI installed, waiting for a game', 'GSI: data masuk': 'GSI: receiving data',
    'Buka / tutup overlay': 'Open / close overlay', 'Mode browser (tanpa GSI)': 'Browser mode (no GSI)', 'Gold:': 'Gold:',
    'Gratis': 'Free', 'Hero lain': 'Other heroes', 'Pilih hero': 'Choose hero', 'ikuti hero dari GSI': 'follow hero from GSI',
    // ---- coach page
    'Folder data': 'Data folder', 'Run baru': 'New run', 'Dari game (GSI)': 'From the game (GSI)', 'Terhubung': 'Connected', 'Belum terhubung': 'Not connected',
    'Pasang GSI dan folder Dota ada di menu': 'Install GSI and set the Dota folder in', 'Screenshot': 'Screenshot', 'Analisis sekarang': 'Analyze now',
    'Kalibrasi': 'Calibrate', 'Layar penuh': 'Full screen', 'belum dikalibrasi': 'not calibrated', 'analisis ·': 'analyze ·', 'kalibrasi ·': 'calibrate ·',
    'overlay ·': 'overlay ·', 'klik tembus': 'click-through', 'Akun AI': 'AI account', 'Cek ulang': 'Recheck', 'Dipakai:': 'Using:',
    'sudah login': 'logged in', 'belum login': 'not logged in', 'belum terpasang': 'not installed', 'memeriksa…': 'checking…',
    'Ganti akun Claude': 'Switch Claude account', 'Login Claude': 'Login Claude', 'Logout': 'Logout',
    'Model': 'Model', 'Hemat': 'Saver', 'Seimbang': 'Balanced', 'Teliti': 'Thorough',
    'Seimbang disarankan. Hemat cukup untuk tanya singkat; Teliti untuk finale.': 'Balanced is recommended. Saver is fine for short questions; Thorough for the finale.',
    'Data game offline': 'Offline game data', 'Data game offline: bawaan aplikasi': 'Offline game data: built-in', 'Perbarui data game': 'Update game data',
    'Statistik midwaystats': 'midwaystats statistics', 'Statistik midwaystats: belum diunduh': 'midwaystats statistics: not downloaded yet', 'Perbarui statistik': 'Update statistics',
    'Mengunduh…': 'Downloading…', 'Mulai…': 'Starting…',
    'Catatan tetap (semua run)': 'Fixed notes (all runs)', 'Catatan run ini': 'Notes for this run', 'Tanya': 'Ask', '+ screenshot': '+ screenshot',
    'Riwayat jawaban': 'Answer history', 'Belum ada jawaban.': 'No answer yet.', 'Memuat…': 'Loading…',
    'Buka folder Mentor Data (catatan, aturan, riwayat)': 'Open the Mentor Data folder (notes, rules, history)',
    'Hapus riwayat percakapan run ini': 'Clear the conversation history of this run', 'Hapus area, pakai layar penuh': 'Remove areas, use the full screen',
    'Periksa ulang status login dan kuota': 'Recheck login status and quota', 'Keluar dari akun Claude': 'Log out of the Claude account',
    'Haiku: paling irit kuota, kurang teliti membaca shop': 'Haiku: uses the least quota, reads the shop less carefully',
    'Sonnet (effort rendah): disarankan': 'Sonnet (low effort): recommended', 'Opus: paling teliti, paling boros kuota': 'Opus: most thorough, uses the most quota',
    'Otomatis dari GSI. Isi manual kalau GSI belum jalan, mis. Venomancer': 'Automatic from GSI. Type it if GSI is not running, e.g. Venomancer',
    'Unduh file game Dota terbaru (augment, souvenir, NPC, boss) dan simpan offline di Mentor Data': 'Download the latest Dota game files (augments, souvenirs, NPCs, bosses) and keep them offline in Mentor Data',
    'Unduh win rate item, augment, souvenir, dan urutan skill per hero (Puppet King) dari midwaystats.com, simpan offline': 'Download item, augment, souvenir win rates and skill order per hero (Puppet King) from midwaystats.com, kept offline',
    'Souvenir yang diambil, rencana item, dll.': 'Souvenirs taken, item plan, etc.', 'Mis. "build untuk Largo" atau "hero apa berikutnya?"': 'E.g. "build for Largo" or "which hero next?"',
    'Cadangan otomatis: kalau yang dipakai error atau kuotanya habis, jawaban diambil dari yang lain': 'Automatic backup: if the chosen AI fails or runs out of quota, the other one answers',
    'Analisis': 'Analysis', 'Kirim': 'Send', 'Menunggu data dari Dota': 'Waiting for data from Dota',
    'Kalau GSI belum dipasang: menu GSI & Pengaturan → Pasang GSI, lalu restart Dota 2.': 'If GSI is not installed yet: GSI & Settings → Install GSI, then restart Dota 2.',
    'Batal (sedang menganalisis…)': 'Cancel (analyzing…)', 'screenshot dipotong': 'screenshot cropped', 'area': 'area',
    'Tekan F8 saat shop atau pilihan souvenir terbuka, atau ketik pertanyaan di bawah.': 'Press F8 while the shop or a souvenir choice is open, or type a question below.',
    // ---- updates & language
    'Update aplikasi': 'App update', 'Versi': 'Version', 'Cek update': 'Check for updates', 'Update sekarang': 'Update now',
    'Cek update otomatis saat aplikasi dibuka': 'Check for updates when the app starts', 'Halaman rilis': 'Releases page', 'Bahasa': 'Language',
    // ---- recipes / search / upgrade / souvenirs
    'Semua item toko Midway dan antique untuk hero ini, lengkap sampai komponen dasar dan biaya resep.': 'All Midway shop items and antiques for this hero, down to the basic components and recipe cost.',
    'Semua item di Midway of Madness: item toko, antique, dan semua komponennya. Halaman Resep tidak berubah.': 'Every item in Midway of Madness: shop items, antiques and all their components. The Recipes page is unchanged.',
    'dari GSI': 'from GSI', 'ditambah manual': 'added manually', 'manual': 'manual', 'Semua': 'All', 'Toko': 'Shop', 'Item toko': 'Shop items', 'Cari item…': 'Search items…', 'toko': 'shop', 'Antique': 'Antique', 'antique': 'antique', 'Komponen': 'Components', 'komponen': 'component', 'item toko': 'shop item',
    '= hanya untuk sebagian hero': '= only for some heroes', 'dimiliki': 'owned', 'Tidak ada item.': 'No items.', 'Total gold': 'Total gold', 'Sisa:': 'Left:', 'sisa': 'left',
    'gold cukup ✓': 'enough gold ✓', '✓ cukup': '✓ enough',
    'POHON RESEP · centang yang sudah kamu punya': 'RECIPE TREE · tick what you already have',
    'POHON RESEP · centang yang sudah kamu punya (item dari GSI tercentang otomatis)': 'RECIPE TREE · tick what you already have (GSI items are ticked automatically)',
    'Kosongkan centang': 'Clear ticks', 'Pilih item di kiri.': 'Pick an item on the left.', 'Kosongkan': 'Clear',
    '☆ Jadikan target overlay': '☆ Make overlay target', '★ Hapus dari target': '★ Remove from target', 'Target overlay': 'Overlay target', 'Tambah ke target': 'Add to target', 'Hapus dari target': 'Remove from target',
    'Tekan ★ di samping item (maks. 6). Target tampil di overlay lengkap dengan komponen bertingkat.': 'Press ★ next to an item (max 6). Targets show in the overlay with their component tree.',
    'Cari semua item… (mis. mage slayer)': 'Search all items… (e.g. mage slayer)', 'Cari semua item': 'Search all items', 'mis. Dragon Lance, Broadsword…': 'e.g. Dragon Lance, Broadsword…',
    'Inventory': 'Inventory', 'live GSI': 'live GSI', '+ tambah': '+ add',
    'Belum ada item. Saat main, inventory terbaca otomatis dari GSI. Atau tambahkan manual di bawah.': 'No items yet. While playing, the inventory is read from GSI. Or add items manually below.',
    'Tambah item manual': 'Add item manually', 'Kosongkan item manual': 'Clear manual items',
    'Tambahkan item atau mulai run untuk melihat petunjuk upgrade.': 'Add items or start a run to see upgrade hints.',
    'Tidak dipakai di resep toko Midway hero ini (item jadi, atau dijual).': 'Not used in this hero\'s Midway shop recipes (finished item, or sell it).',
    'Tidak ada yang cocok.': 'Nothing matches.', 'Tidak ada item dengan nama itu.': 'No item with that name.',
    '⚠ Item ini hanya muncul untuk': '⚠ This item only appears for', '— tidak semua hero bisa membelinya di Midway.': '— not every hero can buy it in Midway.',
    'Pool utama': 'Main pool', 'Pool Flex': 'Flex pool', 'Hanya bisa didapat oleh hero ini — biasanya mengubah skill hero.': 'Only this hero can get these — they usually change the hero\'s abilities.',
    'Angka dari file game. "?" berarti nilainya bergantung pada level/skill dan tidak tercantum di file.': 'Numbers from the game files. "?" means the value depends on level/ability and is not in the files.',
    'Cari: attack speed, lifesteal…': 'Search: attack speed, lifesteal…', 'Cari souvenir': 'Search souvenirs', 'hero': 'hero', 'item': 'item', 'dari': 'of',
    // ---- look & theme
    'Pilih warna aplikasi. Tema ikut dipakai overlay dan title bar jendela.': 'Choose the app colors. The theme is also used by the overlay and the window title bar.',
    'Tema dasar': 'Base theme', 'Tema warna': 'Color theme', 'Gradasi di belakang panel yang sedikit tembus pandang.': 'A gradient behind slightly see-through panels.',
    'Transparansi overlay': 'Overlay transparency', 'Lembut': 'Soft', 'Lebih gelap': 'Darker', 'Hitam': 'Black', 'Terang': 'Light', 'Karnaval': 'Carnival',
    // ---- settings
    'Game State Integration adalah fitur resmi Valve — aplikasi hanya menerima data yang dikirim Dota 2, tidak membaca memori game.': 'Game State Integration is an official Valve feature — the app only receives data that Dota 2 sends; it does not read game memory.',
    'Game State Integration': 'Game State Integration', 'Folder Dota 2': 'Dota 2 folder', 'tidak ditemukan': 'not found', 'File konfigurasi GSI': 'GSI config file',
    'belum': 'not yet', 'terpasang': 'installed', 'Listener lokal': 'Local listener', 'mati': 'off', 'live': 'live', 'Data terakhir': 'Last data',
    'Pasang GSI': 'Install GSI', 'Hapus GSI': 'Remove GSI', 'Pilih folder Dota 2…': 'Choose Dota 2 folder…', 'Setelah memasang,': 'After installing,', 'restart Dota 2': 'restart Dota 2',
    '. Aplikasi ini memakai port 3012 (sama dengan Midway Coach versi lama, jadi file GSI lama tetap terpakai). Jangan jalankan Midway Coach versi lama bersamaan.': '. This app uses port 3012. Do not run an older Midway Coach at the same time.',
    'Data GSI mentah': 'Raw GSI data', 'Belum ada data.': 'No data yet.', 'Overlay': 'Overlay', 'Overlay tampil di atas Dota 2 bila game memakai mode': 'The overlay shows on top of Dota 2 when the game uses',
    'Borderless Window': 'Borderless Window', 'Tampilkan / sembunyikan': 'Show / hide', 'Klik tembus on/off': 'Click-through on/off', 'Hotkey': 'Hotkey', 'Fungsi': 'Action',
    'Tampilkan / sembunyikan overlay': 'Show / hide overlay', 'Klik tembus on/off — eksperimental': 'Click-through on/off — experimental',
    'Coach: analisis layar sekarang': 'Coach: analyze the screen now', 'Coach: kalibrasi area screenshot': 'Coach: calibrate the screenshot area',
    'Overlay tampil/sembunyi · klik tembus': 'Overlay show/hide · click-through', 'Transparansi overlay & tema warna: menu': 'Overlay transparency & color theme: menu',
    'Ukuran overlay: tarik pojok kanan bawah overlay. Ukuran tulisan: tombol A− / A+ di overlay. Tombol ⟲ mengembalikan tinggi otomatis.': 'Overlay size: drag the bottom-right corner of the overlay. Text size: the A− / A+ buttons in the overlay. ⟲ restores the automatic height.',
    'Data & ikon': 'Data & icons', 'Data item': 'Item data', 'Ikon': 'Icons', 'menunggu…': 'waiting…', 'Update data item (GitHub)': 'Update item data (GitHub)',
    'Muat ulang ikon dari Dota': 'Reload icons from Dota', 'Reset data lokal': 'Reset local data', 'Batalkan': 'Cancel',
    'Data item, resep dan pool toko per hero diambil dari file game Dota 2 yang dipublikasikan SteamDatabase di GitHub.': 'Item data, recipes and shop pools per hero come from the Dota 2 game files published by SteamDatabase on GitHub.',
    'Kamu membuka UI di browser biasa. GSI, overlay dan ikon hanya aktif di aplikasi Windows.': 'You opened the UI in a normal browser. GSI, overlay and icons only work in the Windows app.',
    'Mengolah data game…': 'Processing game data…', 'Format data game berubah — update dibatalkan supaya data lama tetap aman.': 'The game data format changed — update cancelled so the old data stays safe.',
    // ---- overlay
    'COACH': 'COACH', 'ITEM': 'ITEM', '▶ Analisis': '▶ Analyze', 'Belum ada target — cari item di atas lalu tekan ☆.': 'No target yet — search an item above, then press ☆.',
    'Inventory kosong / belum terbaca.': 'Inventory empty / not read yet.', 'GSI belum ada data': 'No GSI data yet', 'Perkecil tulisan': 'Smaller text', 'Perbesar tulisan': 'Larger text',
    'Tinggi otomatis': 'Automatic height', 'Analisis layar sekarang (F8)': 'Analyze the screen now (F8)', '· klik untuk ganti model': '· click to change model',
    'Sembunyikan overlay (F7)': 'Hide overlay (F7)', 'Tanya… (Enter)': 'Ask… (Enter)', 'Sertakan screenshot area yang dikalibrasi': 'Include a screenshot of the calibrated area',
    'Cari item': 'Search items', 'Hapus pencarian': 'Clear search', 'Tarik untuk mengubah ukuran': 'Drag to resize', 'Ciutkan / buka overlay': 'Collapse / expand overlay',
    'Klik tembus ON — Ctrl+Alt+O untuk mematikan.': 'Click-through ON — Ctrl+Alt+O to turn it off.', 'bisa jadi:': 'can build:', 'upgrade': 'upgrade',
    'Tidak ada item dengan nama itu di Midway.': 'No item with that name in Midway.',
    // ---- calibration
    'Area screenshot': 'Screenshot area', 'Hapus terakhir': 'Remove last', 'Simpan (Enter)': 'Save (Enter)', 'Batal (Esc)': 'Cancel (Esc)', 'Klik kanan juga bisa': 'Right-click also works',
    'Tarik kotak di bagian yang mau dikirim ke AI: panel shop (dari "UP NEXT" sampai LIVES) dan HUD bawah (gold, Re-roll, stat, inventory, souvenir). Boleh beberapa kotak.': 'Drag boxes over the parts to send to the AI: the shop panel (from "UP NEXT" to LIVES) and the bottom HUD (gold, Re-roll, stats, inventory, souvenirs). Several boxes are fine.',
  };

  const RULES = [
    [/^([\d.,]+) gold · item toko( ·)?$/, '$1 gold · shop item$2'],
    [/^([\d.,]+) gold · toko( ·)?$/, '$1 gold · shop$2'],
    [/^(\d+) dtk$/, '$1 s'],
    [/^(\d+) kemungkinan upgrade$/, '$1 possible upgrade(s)'],
    [/^lewat (.+)$/, 'via $1'],
    [/^([\d.,]+) gold · antique( ·)?$/, '$1 gold · antique$2'],
    [/^([\d.,]+) gold · komponen( ·)?$/, '$1 gold · component$2'],
    [/^Sudah punya (.+)$/, 'Already have $1'],
    [/^Souvenir khusus milik (.+) \(hanya muncul untuk hero ini\), lalu pool utama dan Flex\.$/, '$1\'s signature souvenirs (only for this hero), then the main and Flex pools.'],
    [/^Souvenir khusus (.+)$/, '$1 signature souvenirs'],
    [/^Item yang kamu punya → semua item toko Midway & antique (.+) yang bisa dibuat darinya\.$/, 'Items you own → every Midway shop item & $1 antique you can build from them.'],
    [/^(\d+) item ·$/, '$1 items ·'],
    [/^(\d+) item · versi (.+)$/, '$1 items · version $2'],
    [/^▾ INVENTORY → BISA JADI \((\d+)\)$/, '▾ INVENTORY → CAN BUILD ($1)'],
    [/^▸ INVENTORY → BISA JADI \((\d+)\)$/, '▸ INVENTORY → CAN BUILD ($1)'],
    [/^Tidak muncul untuk (.+)$/, 'Not offered to $1'],
    [/^Hapus (.+)$/, 'Remove $1'],
    [/^Tema (.+)$/, 'Theme $1'],
    [/^Mengunduh data game (\d+)\/(\d+)…$/, 'Downloading game data $1/$2…'],
    [/^Mengunduh statistik (\d+)\/(\d+)…$/, 'Downloading statistics $1/$2…'],
    [/^Selesai — (\d+) hero, (\d+) antique\. Memuat ulang…$/, 'Done — $1 heroes, $2 antiques. Reloading…'],
    [/^(\d+) dtk lalu$/, '$1 s ago'], [/^(\d+) detik lalu$/, '$1 s ago'],
    [/^(\d+) area screenshot dipotong$/, '$1 screenshot area(s) cropped'],
    [/^Data game offline: diperbarui (.+)$/, 'Offline game data: updated $1'],
    [/^Statistik midwaystats: diperbarui (.+)$/, 'midwaystats statistics: updated $1'],
  ];

  function tr(s) {
    if (lang !== 'en' || !s) return s;
    const k = s.trim();
    if (!k) return s;
    let v = D[k];
    if (v === undefined) {
      for (const [re, rep] of RULES) { if (re.test(k)) { v = k.replace(re, rep); break; } }
    }
    return v === undefined || v === k ? s : s.replace(k, v);
  }

  const SKIP = new Set(['SCRIPT', 'STYLE', 'TEXTAREA']);
  const ATTRS = ['title', 'placeholder', 'aria-label'];
  function skip(el) { return !el || SKIP.has(el.tagName) || (el.closest && el.closest('[data-no-tr], .ans:not(.ph-ans), .q')); }
  function doText(n) { if (!skip(n.parentElement)) { const t = tr(n.nodeValue); if (t !== n.nodeValue) n.nodeValue = t; } }
  function doAttrs(el) { if (!el || (el.closest && el.closest('[data-no-tr], .ans:not(.ph-ans), .q'))) return; for (const a of ATTRS) { const v = el.getAttribute(a); if (v) { const t = tr(v); if (t !== v) el.setAttribute(a, t); } } if (el.tagName === 'OPTGROUP' && el.label) { const t = tr(el.label); if (t !== el.label) el.label = t; } }
  function walk(root) {
    if (lang !== 'en' || !root) return;
    if (root.nodeType === 3) { doText(root); return; }
    if (root.nodeType !== 1) return;
    doAttrs(root);
    const w = document.createTreeWalker(root, NodeFilter.SHOW_TEXT | NodeFilter.SHOW_ELEMENT);
    let n;
    while ((n = w.nextNode())) { if (n.nodeType === 3) doText(n); else doAttrs(n); }
  }

  function start() {
    if (lang !== 'en') return;
    if (document.title) document.title = tr(document.title);
    walk(document.body);
    new MutationObserver((ms) => {
      for (const m of ms) {
        if (m.type === 'characterData') doText(m.target);
        else if (m.type === 'attributes') doAttrs(m.target);
        else m.addedNodes.forEach(walk);
      }
    }).observe(document.body, { subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: ATTRS });
  }
  if (document.body) start(); else document.addEventListener('DOMContentLoaded', start);

  // ---- flags (Windows has no flag emoji, so small SVGs)
  const FLAG = {
    id: '<svg width="20" height="14" viewBox="0 0 20 14" aria-hidden="true"><rect width="20" height="7" fill="#d4202b"/><rect y="7" width="20" height="7" fill="#fff"/><rect width="20" height="14" fill="none" stroke="rgba(0,0,0,.25)"/></svg>',
    en: '<svg width="20" height="14" viewBox="0 0 60 42" aria-hidden="true"><rect width="60" height="42" fill="#012169"/><path d="M0,0 60,42M60,0 0,42" stroke="#fff" stroke-width="8"/><path d="M0,0 60,42M60,0 0,42" stroke="#C8102E" stroke-width="3"/><path d="M30,0V42M0,21H60" stroke="#fff" stroke-width="12"/><path d="M30,0V42M0,21H60" stroke="#C8102E" stroke-width="7"/></svg>',
  };

  function setLang(l) {
    l = l === 'en' ? 'en' : 'id';
    try { localStorage.setItem(KEY, l); } catch (e) { }
    let done = false; const go = () => { if (!done) { done = true; location.reload(); } };
    try { if (window.MM && MM.call) Promise.resolve(MM.call('set_lang', l)).then(go, go); else go(); } catch (e) { go(); }
    setTimeout(go, 1500);
  }

  window.T = (id, en) => (lang === 'en' ? (en !== undefined ? en : (D[id] !== undefined ? D[id] : id)) : id);
  window.MMLang = {
    get: () => lang,
    set: setLang,
    tr,
    /** Two flag buttons; the active language is highlighted. */
    toggleHtml: (single) => single
      ? `<span class="langtog"><button type="button" data-lang="${lang === 'en' ? 'id' : 'en'}" class="on" title="${lang === 'en' ? 'Bahasa Indonesia' : 'English'}">${FLAG[lang]}</button></span>`
      : `<span class="langtog" role="group" aria-label="Language">` +
        ['id', 'en'].map((l) => `<button type="button" data-lang="${l}" class="${l === lang ? 'on' : ''}" title="${l === 'id' ? 'Bahasa Indonesia' : 'English'}">${FLAG[l]}</button>`).join('') + `</span>`,
    /** Coach state carries the language saved in config.json: follow it if another window changed it. */
    sync: (code) => { if ((code === 'en' || code === 'id') && code !== lang) { try { localStorage.setItem(KEY, code); } catch (e) { } location.reload(); } },
  };
  document.addEventListener('click', (e) => {
    const b = e.target.closest && e.target.closest('[data-lang]');
    if (b) { e.preventDefault(); e.stopPropagation(); setLang(b.getAttribute('data-lang')); }
  }, true);
})();
