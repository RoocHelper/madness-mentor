// Madness Mentor — "Coach AI" page of the main window.
(function () {
  const { call, esc, renderAnswer, onState, onAnswer } = window.MM;
  const fmt = (n) => Number(n || 0).toLocaleString((window.MMLang && MMLang.get() === 'en' ? 'en-US' : 'id-ID'));
  let S = {}, logLen = -1, mounted = false;
  const $ = (id) => document.getElementById(id);

  const html = () => `
  <div id="coachRoot" class="col" style="gap:16px">
    <div class="head"><div><h1>Coach AI</h1><p id="cSub">Memuat…</p></div>
      <div class="row" style="gap:8px;align-items:center"><button class="btn sm" id="cFolder" title="Buka folder Mentor Data (catatan, aturan, riwayat)">Folder data</button><button class="btn sm" id="cNew" title="Hapus riwayat percakapan run ini">Run baru</button></div></div>

    <div class="card row" id="cUpdBanner" hidden style="gap:10px;align-items:center;border-color:var(--accent)"><b id="cUpdBTxt"></b><button class="btn sm pri" id="cUpdBGo">Update sekarang</button></div>

    <div class="row">
      <section class="card col" style="flex:1 1 360px;gap:10px">
        <div class="csec">Dari game (GSI)</div>
        <div class="row" style="gap:8px;align-items:center"><span class="dot" id="cGdot"></span><b id="cGtxt">Belum terhubung</b></div>
        <div class="row" style="gap:12px;align-items:baseline"><span class="ctitle" id="cHero">—</span><span class="gold" style="font-size:20px;font-weight:700" id="cGold"></span></div>
        <div class="k" id="cGline"></div>
        <div class="k">Pasang GSI dan folder Dota ada di menu <a href="#settings">GSI &amp; Pengaturan</a>.</div>
      </section>
      <section class="card col" style="flex:1 1 360px;gap:10px">
        <div class="csec">Screenshot</div>
        <div class="row" style="gap:8px"><button class="btn pri" id="cRun">Analisis sekarang</button><button class="btn sm" id="cCal">Kalibrasi</button><button class="btn sm" id="cFull" title="Hapus area, pakai layar penuh">Layar penuh</button></div>
        <div class="k" id="cArea"></div>
        <div class="k" id="cKeys"></div>
      </section>
    </div>

    <section class="card col" style="gap:10px">
      <div class="row" style="justify-content:space-between;align-items:center"><div class="csec">Akun AI</div><button class="btn sm" id="cRecheck" title="Periksa ulang status login dan kuota">Cek ulang</button></div>
      <div class="row gem" style="gap:10px;align-items:center"><span class="k">Dipakai:</span><div class="seg" id="cProv"><button data-p="claude">Claude</button><button data-p="gemini">Gemini</button></div></div>
      <div>
        <div class="arow"><span class="dot" id="cDC"></span><b>Claude</b><span class="k" id="cIC">memeriksa…</span><button class="btn sm" id="cLogC">Login Claude</button><button class="btn sm" id="cOutC" title="Keluar dari akun Claude">Logout</button></div>
        <div class="arow gem"><span class="dot" id="cDG"></span><b>Gemini</b><span class="k" id="cIG">memeriksa…</span><button class="btn sm" id="cLogG">Login Gemini</button><button class="btn sm" id="cOutG" title="Keluar dari akun Google di Antigravity">Logout</button></div>
      </div>
      <div class="switch gem" id="cFb"><i></i><span>Cadangan otomatis: kalau yang dipakai error atau kuotanya habis, jawaban diambil dari yang lain</span></div>
      <div class="csec" style="margin-top:4px">Model</div>
      <div id="cMC"><div class="seg" id="cSeg"><button data-m="hemat" title="Haiku: paling irit kuota, kurang teliti membaca shop">Hemat</button><button data-m="seimbang" title="Sonnet (effort rendah): disarankan">Seimbang</button><button data-m="teliti" title="Opus: paling teliti, paling boros kuota">Teliti</button></div>
        <div class="k" style="margin-top:6px">Seimbang disarankan. Hemat cukup untuk tanya singkat; Teliti untuk finale.</div></div>
      <div id="cMG" hidden><div class="seg" id="cGseg"></div><div class="k" style="margin-top:6px">Low lebih cepat; Medium lebih teliti tapi sedikit lebih lama.</div></div>
      <div class="note" id="cLres" hidden></div>
    </section>

    <section class="card col" style="gap:10px">
      <div class="csec">Hero</div>
      <input type="text" id="cHeroIn" placeholder="Otomatis dari GSI. Isi manual kalau GSI belum jalan, mis. Venomancer">
      <div class="row" style="justify-content:space-between;align-items:center;gap:8px"><span class="k" id="cGData">Data game offline</span><button class="btn sm" id="cGUpd" title="Unduh file game Dota terbaru (augment, souvenir, NPC, boss) dan simpan offline di Mentor Data">Perbarui data game</button></div>
      <div class="row" style="justify-content:space-between;align-items:center;gap:8px"><span class="k" id="cSData">Statistik midwaystats</span><button class="btn sm" id="cSUpd" title="Unduh win rate item, augment, souvenir, dan urutan skill per hero (Puppet King) dari midwaystats.com, simpan offline">Perbarui statistik</button></div>
    </section>

    <div class="row">
      <section class="card col" style="flex:1 1 360px;gap:8px"><div class="csec">Catatan tetap (semua run)</div><textarea id="cNotes" rows="8"></textarea></section>
      <section class="card col" style="flex:1 1 360px;gap:8px"><div class="csec">Catatan run ini</div><textarea id="cRunNotes" rows="8" placeholder="Souvenir yang diambil, rencana item, dll."></textarea></section>
    </div>

    <section class="card col" style="gap:10px">
      <div class="csec">Tanya</div>
      <div class="row" style="gap:8px;align-items:center;flex-wrap:nowrap"><input type="text" id="cQ" style="flex:1;min-width:0" placeholder='Mis. "build untuk Largo" atau "hero apa berikutnya?"'><label class="k" style="display:flex;gap:6px;align-items:center;white-space:nowrap"><input type="checkbox" id="cShot"> + screenshot</label><button class="btn pri" id="cAsk">Tanya</button></div>
      <div class="ans" id="cLive" hidden></div>
    </section>

    <section class="card col" style="gap:10px">
      <div class="csec">Riwayat jawaban</div>
      <div id="cLog" class="col" style="gap:10px"><div class="k">Belum ada jawaban.</div></div>
    </section>
    <section class="card col" style="gap:8px">
      <div class="row" style="justify-content:space-between;align-items:center"><div class="csec">Update aplikasi</div><span class="k"><span>Versi</span> <b id="cVer"></b></span></div>
      <div class="row" style="gap:8px;align-items:center;flex-wrap:wrap"><span class="k" id="cUpdTxt"></span><button class="btn sm pri" id="cUpdGo" hidden>Update sekarang</button><button class="btn sm" id="cUpdChk">Cek update</button><button class="btn sm" id="cUpdPage">Halaman rilis</button></div>
      <label class="k" style="display:flex;gap:6px;align-items:center"><input type="checkbox" id="cUpdAuto"><span>Cek update otomatis saat aplikasi dibuka</span></label>
      <div class="k" id="cUpdNotes" style="white-space:pre-wrap;max-height:160px;overflow:auto" data-no-tr hidden></div>
    </section>
    <div class="k" id="cFoot"></div>
  </div>`;

  function apply(s) {
    S = s;
    if (!mounted || !$('coachRoot')) return;
    $('cSub').textContent = s.backend_label || '';
    $('cGdot').className = 'dot ' + (s.gsi_ok ? 'ok' : 'warn');
    $('cGtxt').textContent = s.gsi_ok ? 'Terhubung' : 'Menunggu data dari Dota';
    $('cGline').textContent = s.gsi_ok ? (s.gsi_line || '') : 'Kalau GSI belum dipasang: menu GSI & Pengaturan → Pasang GSI, lalu restart Dota 2.';
    $('cHero').textContent = s.hero || '—';
    $('cVer').textContent = s.app_version || '';
    const upd = s.update_version;
    $('cUpdTxt').textContent = s.update_status || '';
    $('cUpdGo').hidden = !upd; $('cUpdGo').disabled = !!s.update_busy; $('cUpdChk').disabled = !!s.update_busy;
    $('cUpdAuto').checked = s.auto_update !== false;
    $('cUpdNotes').hidden = !upd || !s.update_notes; $('cUpdNotes').textContent = s.update_notes || '';
    $('cUpdBanner').hidden = !upd;
    $('cUpdBTxt').textContent = upd ? (s.update_busy ? (s.update_status || '') : T(`Versi ${upd} tersedia.`, `Version ${upd} is available.`)) : '';
    $('cUpdBGo').disabled = !!s.update_busy;
    if ($('cGData')) { $('cGData').textContent = s.game_data || 'Data game offline'; $('cGUpd').disabled = !!s.game_data_busy; $('cGUpd').textContent = s.game_data_busy ? 'Mengunduh…' : 'Perbarui data game'; }
    if ($('cSData')) { $('cSData').textContent = s.stats_busy ? (s.stats_progress || 'Mengunduh…') : (s.stats_data || 'Statistik midwaystats'); $('cSUpd').disabled = !!s.stats_busy; $('cSUpd').textContent = s.stats_busy ? 'Mengunduh…' : 'Perbarui statistik'; }
    $('cGold').innerHTML = s.gold != null ? '<span class="coin"></span>' + fmt(s.gold) : '';
    $('cArea').innerHTML = s.areas ? `<span class="tag free">${s.areas} area</span> screenshot dipotong` : '<span class="tag warn">Layar penuh</span> belum dikalibrasi';
    const hk = s.hotkeys || {};
    $('cKeys').innerHTML = `<kbd>${esc(hk.analisis || 'F8')}</kbd> analisis · <kbd>${esc(hk.kalibrasi || 'CTRL+F8')}</kbd> kalibrasi · <kbd>${esc(hk.overlay || 'F7')}</kbd> overlay · <kbd>${esc(hk.klik || 'F6')}</kbd> klik tembus`;
    document.querySelectorAll('#cSeg button').forEach((b) => b.classList.toggle('on', b.dataset.m === (s.model || 'seimbang')));
    const prov = s.provider || 'claude';
    document.querySelectorAll('#cProv button').forEach((b) => b.classList.toggle('on', b.dataset.p === prov));
    $('cMC').hidden = prov !== 'claude';
    $('cMG').hidden = prov !== 'gemini';
    document.querySelectorAll('#coachRoot .gem').forEach((el) => { el.style.display = s.gemini_enabled ? '' : 'none'; });
    $('cFb').classList.toggle('on', !!s.fallback);
    const acct = (k, dot, info, btn, out) => {
      const a = (s.accounts || {})[k] || {};
      $(dot).className = 'dot ' + (a.login ? 'ok' : (a.login === false ? 'warn' : ''));
      $(info).textContent = a.info || '';
      $(btn).hidden = a.terpasang === false;
      $(btn).textContent = (a.login ? 'Ganti akun ' : 'Login ') + (k === 'claude' ? 'Claude' : 'Gemini');
      $(btn).classList.toggle('pri', a.login === false);
      $(out).hidden = !a.login;
    };
    acct('claude', 'cDC', 'cIC', 'cLogC', 'cOutC');
    acct('gemini', 'cDG', 'cIG', 'cLogG', 'cOutG');
    const gm = s.gemini_models || [];
    const gkey = JSON.stringify(gm);
    if ($('cGseg').dataset.k !== gkey) {
      $('cGseg').dataset.k = gkey;
      $('cGseg').innerHTML = gm.map(([slug, name]) => `<button data-g="${esc(slug)}" title="${esc(name)}">${esc(String(name).replace(/^Gemini \d+ /, '').replace(/[()]/g, '').trim())}</button>`).join('');
      $('cGseg').querySelectorAll('button').forEach((b) => (b.onclick = () => call('set_gemini_model', b.dataset.g)));
    }
    $('cGseg').querySelectorAll('button').forEach((b) => b.classList.toggle('on', b.dataset.g === s.gemini_model));
    $('cRun').textContent = s.busy ? 'Batal (sedang menganalisis…)' : 'Analisis sekarang';
    $('cRun').classList.toggle('stop', !!s.busy);
    if (document.activeElement !== $('cHeroIn') && s.hero_manual != null) $('cHeroIn').value = s.hero_manual;
    if (s.notes != null && document.activeElement !== $('cNotes')) $('cNotes').value = s.notes;
    if (s.run_notes != null && document.activeElement !== $('cRunNotes')) $('cRunNotes').value = s.run_notes;
    $('cFoot').textContent = s.foot || '';
    if (!s.busy) $('cLive').hidden = true;
    const log = s.log || [];
    if (log.length !== logLen) {
      logLen = log.length;
      $('cLog').innerHTML = log.length ? log.slice().reverse().map((e) => `
        <div class="entry"><div class="meta"><span>${esc(e.time)}</span><span>${e.secs != null ? e.secs + ' dtk' : ''}</span></div>${e.detail ? `<div class="meta"><span>${esc(e.detail)}</span></div>` : ''}
        <div class="q">${esc(e.q)}</div><div class="ans">${e.err ? '<div class="err">⚠ ' + esc(e.a) + '</div>' : renderAnswer(e.a)}</div></div>`).join('')
        : '<div class="k">Belum ada jawaban.</div>';
    }
  }

  function showResult(r) { if (!r) return; const n = $('cLres'); n.hidden = false; n.textContent = r; }

  function mount() {
    mounted = true;
    const saveNotes = () => call('save_notes', $('cNotes').value, $('cRunNotes').value);
    $('cNotes').addEventListener('change', saveNotes);
    $('cRunNotes').addEventListener('change', saveNotes);
    $('cHeroIn').addEventListener('change', () => call('set_hero', $('cHeroIn').value));
    $('cNew').onclick = () => call('new_run');
    $('cFolder').onclick = () => call('open_folder');
    $('cGUpd').onclick = () => call('update_game_data');
    $('cSUpd').onclick = () => call('update_stats');
    $('cUpdGo').onclick = $('cUpdBGo').onclick = () => call('apply_update');
    $('cUpdChk').onclick = () => call('check_update');
    $('cUpdPage').onclick = () => call('open_releases');
    $('cUpdAuto').onchange = (e) => call('set_auto_update', e.target.checked);
    $('cRun').onclick = () => { if (S.busy) { call('cancel'); return; } saveNotes(); call('analyze'); };
    $('cCal').onclick = () => call('calibrate');
    $('cFull').onclick = () => call('reset_area');
    document.querySelectorAll('#cSeg button').forEach((b) => (b.onclick = () => call('set_model', b.dataset.m)));
    document.querySelectorAll('#cProv button').forEach((b) => (b.onclick = () => call('set_provider', b.dataset.p)));
    $('cFb').onclick = () => call('set_fallback', !S.fallback);
    $('cLogC').onclick = () => call('login', 'claude').then(showResult);
    $('cLogG').onclick = () => call('login', 'gemini').then(showResult);
    const doOut = (k, name) => { showResult(`Logout ${name}…`); call('logout', k).then(showResult); };
    $('cOutC').onclick = () => doOut('claude', 'Claude');
    $('cOutG').onclick = () => doOut('gemini', 'Gemini');
    $('cRecheck').onclick = () => { showResult('Memeriksa…'); call('refresh_accounts'); setTimeout(() => { $('cLres').hidden = true; }, 4000); };
    const ask = () => { const q = $('cQ').value.trim(); if (!q) return; saveNotes(); $('cQ').value = ''; call('ask', q, $('cShot').checked); };
    $('cAsk').onclick = ask;
    $('cQ').addEventListener('keydown', (e) => { if (e.key === 'Enter') ask(); });
    logLen = -1;
    call('get_state').then((s) => s && apply(s));
  }

  onState(apply);
  onAnswer((text, err, busy) => {
    if (!mounted || !$('cLive')) return;
    const el = $('cLive');
    if (busy && text) { el.hidden = false; el.innerHTML = renderAnswer(text); } else if (!busy) el.hidden = true;
  });

  window.COACH_PAGE = { html, mount, unmount() { mounted = false; }, isMounted: () => mounted && !!$('coachRoot') };
})();
