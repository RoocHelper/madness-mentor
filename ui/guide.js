// Madness Mentor — "Panduan / Guide" page: offline coaching without AI.
// Everything comes from the offline files (video statistics, midwaystats cache, game files) and live GSI.
(function () {
  const { call, onState } = window.MM;
  const MC = () => window.MC;
  const esc = (s) => String(s == null ? '' : s).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const $ = (id) => document.getElementById(id);
  const en = () => window.MMLang && MMLang.get() === 'en';
  let G = { data: null, sel: '', alloc: '', pick: ['', '', ''], npc: '', loading: false };
  let mounted = false, lastLive = null;

  // ---------------------------------------------------------------- static knowledge (bilingual)
  const HITTERS = new Set(['troll_warlord', 'sniper', 'muerta', 'windrunner', 'ursa', 'kez', 'gyrocopter', 'marci', 'legion_commander', 'arc_warden', 'mirana', 'hoodwink', 'spirit_breaker']);
  const ALLOC = {
    umum: [['Power', 18], ['Attack', 18], ['Spells', 20], ['Shop', 6], ['Fortune', 6], ['Resources', 6], ['Discounts', 6], ['Survival', 0]],
    hitter: [['Power', 18], ['Attack', 18], ['Discounts', 18], ['Resources', 8], ['Shop', 6], ['Fortune', 6], ['Spells', 6], ['Survival', 0]],
  };
  const ARMOR = ['Desolator', "Watcher's Gaze", 'Assault Cuirass', 'Solar Crest', 'Trickster Cloak', 'Ballista', 'Medallion of Courage'];
  const SUSTAIN = ['Satanic', 'Paladin Sword', 'Mask of Madness', 'Morbid Mask', 'Vladmir', 'Bloodstone', 'Heart of Tarrasque', 'Eternal Shroud'];
  const SAVE = ["Eul's Scepter", 'Wind Waker', 'Force Staff', 'Hurricane Pike', 'Black King Bar', 'Blink Dagger', 'Swift Blink', 'Arcane Blink', 'Overwhelming Blink', 'Ghost Scepter', 'Aeon Disk'];
  const ELDRITCH = [
    ['Deadly', '+25% damage', '+25% damage'],
    ['Quick', '+35% gerak, kebal slow, tembus unit', '+35% move speed, cannot be slowed, phases through units'],
    ['Shock', 'petir sekitar (450, stun 0.35s); saat mati meledak listrik', 'lightning around it (450, 0.35s stun); electric burst on death'],
    ['Burning', 'kolam api 6 detik; jangan berdiri di jejaknya', 'leaves fire pools for 6 s; do not stand in the trail'],
    ['Freezing', 'slow 25% dan -50% heal; saat mati membekukan area 500', '25% slow and -50% healing; freezes a 500 area on death'],
    ['Meteoric', 'meteor tiap 10s (channel 2.5s): keluar dari lingkaran', 'meteor every 10 s (2.5 s channel): leave the circle'],
    ['Flickering', 'blink 450 saat didekati', 'blinks 450 away when approached'],
    ['Bulwark', 'kebal 75% damage fisik dari depan: pukul dari samping/belakang', 'blocks 75% physical damage from the front: hit from the side or back'],
    ['Shell', 'barrier 50% HP, memantulkan spell tiap 10s', 'barrier of 50% HP, reflects spells every 10 s'],
    ['Swarm', 'memunculkan hingga 6 kloning tiap 5s', 'spawns up to 6 clones every 5 s'],
    ['Disabling ★', 'gelombang silence + mute + break 3s tiap 4s', 'wave of silence + mute + break (3 s) every 4 s'],
    ['Frenzied ★', 'aura: musuh +60 attack speed, 30% lifesteal; bunuh duluan', 'aura: enemies get +60 attack speed, 30% lifesteal; kill it first'],
    ['Reviving ★', 'hidup lagi setelah 3s', 'revives after 3 s'],
    ['Decaying ★', 'aura menyedot strength', 'aura drains strength'],
    ['Glimmering ★', 'invisible 3s tiap 8s', 'invisible for 3 s every 8 s'],
    ['Clumsy ★', 'jaring tiap 4s (root 2s): terus bergerak', 'nets every 4 s (2 s root): keep moving'],
    ['Explosive ★', 'saat mati meledak (400 radius): menjauh', 'explodes on death (400 radius): step away'],
    ['Drunk ★', '+50% gerak, 40% evasion', '+50% move speed, 40% evasion'],
    ['Petrifying ★', 'tatapan 1.5s membuatmu jadi batu: berbalik badan', 'its 1.5 s gaze petrifies you: turn away'],
    ['Unstable ★', 'bom menempel 5.5s (200% damage + stun): menjauh dari teman', 'sticky bomb 5.5 s (200% damage + stun): move away from allies'],
  ];
  const NPCS = ['Crumpy', 'Doozy', 'Recycleseus', 'Eggmund', 'Shifty', 'Smitty', 'Ditto', 'Asmodeal', 'Bashy', 'Tubby', 'Keeno', 'Zappy', 'Splashy', 'Fortuna', 'Pogo', 'Rubick'];

  // Indonesian words inside the data files → English (data text is written in Indonesian)
  const DATA_EN = [[/paling banyak dipakai/g, 'most picked'], [/paling sering diambil/g, 'most picked'], [/paling sering/g, 'most often'], [/\bkejar\b/g, 'chase'],
    [/\btapi\b/g, 'but'], [/TERBAIK/g, 'BEST'], [/JANGAN/g, 'AVOID'], [/\bdan\b/g, 'and'], [/\bsemua\b/g, 'all'], [/\bjelek\b/g, 'bad'], [/\bsering dipakai\b/g, 'often picked'],
    [/\bdi\b/g, 'at'], [/\buntuk\b/g, 'for'], [/\bsampel\b/g, 'sample']];
  const dt = (s) => { let t = String(s || ''); if (en()) DATA_EN.forEach(([re, r]) => { t = t.replace(re, r); }); return t; };

  // ---------------------------------------------------------------- parsing
  function seg(line, start, ends) {
    const i = line.indexOf(start); if (i < 0) return '';
    let rest = line.slice(i + start.length);
    let cut = rest.length;
    ends.forEach((e) => { const j = rest.indexOf(e); if (j >= 0 && j < cut) cut = j; });
    return rest.slice(0, cut).trim().replace(/\.$/, '');
  }
  function parseVideo(line) {
    const v = { wr: null, souvenirs: [], avoid: [], pairs: [], augs: [], npc: {} };
    if (!line) return v;
    const m = line.match(/\(WR (\d+)%/); if (m) v.wr = +m[1];
    const sv = seg(line, 'souvenir:', ['. Hindari', '. Pasangan', ' Pasangan:', '. Augment', ' Augment:']);
    const re = /([A-Z][A-Za-z'’ .-]+?) (\d+)\/(\d+|-)(?: \(([^)]*)\))?/g; let x;
    while ((x = re.exec(sv))) v.souvenirs.push({ name: x[1].trim(), all: +x[2], hp: x[3] === '-' ? null : +x[3], note: (x[4] || '') });
    const av = seg(line, 'Hindari', ['. Pasangan', ' Pasangan:', '. Augment']);
    const re2 = /([A-Z][A-Za-z'’ .-]+?)(?: \(H\+ (\d+)%\)| (\d+)\/(\d+))/g;
    while ((x = re2.exec(av))) v.avoid.push({ name: x[1].replace(/^(semua|yang)\s+/i, '').trim(), hp: x[2] ? +x[2] : (x[4] ? +x[4] : null) });
    const pr = seg(line, 'Pasangan:', ['. Augment', ' Augment:']);
    const re3 = /([A-Z][^,+|]+?)\+([A-Z][^,|]+?) (\d+)\/(\d+|-)/g;
    while ((x = re3.exec(pr))) v.pairs.push({ a: x[1].trim(), b: x[2].trim(), all: +x[3], hp: x[4] === '-' ? null : +x[4] });
    v.augs = seg(line, 'Augment:', ['. NPC', ' NPC:']).split(/,\s+(?=[A-Z])/).map((s) => s.trim()).filter(Boolean);
    const npc = seg(line, 'NPC:', ['\n']);
    const pos = [];
    NPCS.forEach((n) => { const r = new RegExp('\\b' + n + '\\b', 'g'); let y; while ((y = r.exec(npc))) pos.push([y.index, n]); });
    pos.sort((a, b) => a[0] - b[0]);
    pos.forEach(([p, n], i) => {
      const chunk = npc.slice(p + n.length, i + 1 < pos.length ? pos[i + 1][0] : npc.length);
      const opts = []; const r = /([A-Za-z][A-Za-z0-9 '+]*?)\s*([+-]\d+(?:\.\d+)?)/g; let y;
      while ((y = r.exec(chunk))) { const name = y[1].replace(/^(dan|atau)\s+/i, '').trim(); if (name) opts.push({ name: name.length > 2 && name === name.toUpperCase() ? name[0] + name.slice(1).toLowerCase() : name, v: +y[2] }); }
      if (opts.length) v.npc[n] = (v.npc[n] || []).concat(opts);
    });
    return v;
  }
  function parseNpcFx(text) {
    const out = {};
    (text || '').split(' | ').forEach((part) => {
      const i = part.indexOf(': '); if (i < 0) return;
      out[part.slice(0, i).trim()] = part.slice(i + 2).split('; ').map((o) => { const j = o.indexOf(' = '); return j < 0 ? { name: o, desc: '' } : { name: o.slice(0, j), desc: o.slice(j + 3) }; });
    });
    return out;
  }
  const norm = (s) => String(s || '').toLowerCase().replace(/[^a-z]/g, '');

  // midwaystats rows → good/bad lists relative to the base win rate
  function rank(rows, base, minPick) {
    if (!Array.isArray(rows) || base == null) return { good: [], bad: [] };
    const list = rows.filter((r) => (r.pick_rate || 0) >= minPick && (r.runs || 0) >= 40).map((r) => Object.assign({}, r, { diff: ((r.win_rate || 0) - base) * 100 }));
    return { good: list.filter((r) => r.diff > 0).sort((a, b) => b.diff - a.diff), bad: list.filter((r) => r.diff < 0).sort((a, b) => a.diff - b.diff) };
  }
  const pct = (v) => v == null ? '–' : Math.round(v * 100) + '%';
  const sgn = (d) => (d >= 0 ? '+' : '') + Math.round(d);

  // ---------------------------------------------------------------- rendering
  const html = () => `<div id="guideRoot" class="col" style="gap:16px">
    <div class="head"><div><h1>${T('Panduan', 'Guide')}</h1><p>${T('Mode offline tanpa AI: build, souvenir, item, NPC dan cek build dari data statistik + file game. Tidak butuh langganan.', 'Offline mode without AI: build, souvenirs, items, NPCs and build checks from statistics + game files. No subscription needed.')}</p></div>
      <div class="row" style="gap:8px;align-items:center"><select id="gHero" aria-label="Hero"></select><button class="btn sm" id="gReload">${T('Muat ulang', 'Reload')}</button></div></div>
    <div id="gBody" class="col" style="gap:16px"><div class="k">${T('Memuat…', 'Loading…')}</div></div>
  </div>`;

  function heroOptions() {
    const D = MC().D;
    const live = G.data && G.data.live_hero;
    return `<option value="">${T('Ikuti hero dari GSI', 'Follow hero from GSI')}${live ? ' (' + esc(MC().HERO[live] ? MC().HERO[live].name : live) + ')' : ''}</option>` +
      D.heroes.slice().sort((a, b) => a.name.localeCompare(b.name)).map((h) => `<option value="${h.id}" ${G.sel === h.id ? 'selected' : ''}>${esc(h.name)}</option>`).join('');
  }

  function card(title, body, extra) { return `<section class="card col" style="gap:10px;${extra || ''}"><div class="csec">${title}</div>${body}</section>`; }
  function table(head, rows) {
    return `<div style="overflow-x:auto"><table class="gtab"><thead><tr>${head.map((h) => `<th>${h}</th>`).join('')}</tr></thead><tbody>${rows.join('')}</tbody></table></div>`;
  }

  function render() {
    if (!mounted || !$('guideRoot')) return;
    $('gHero').innerHTML = heroOptions();
    const d = G.data;
    if (!d) { $('gBody').innerHTML = `<div class="k">${T('Memuat…', 'Loading…')}</div>`; return; }
    if (!d.hero) { $('gBody').innerHTML = card(T('Pilih hero', 'Choose a hero'), `<div class="k">${T('Belum ada hero dari GSI. Pilih hero di kanan atas, atau mulai game dengan GSI terpasang.', 'No hero from GSI yet. Pick a hero at the top right, or start a game with GSI installed.')}</div>`); return; }
    const v = parseVideo(d.video);
    const ms = d.ms || null;
    const fx = parseNpcFx(d.npc_fx);
    const H = MC().HERO[d.hero] || { name: d.name };
    const msHero = (d.ms_list || []).find((x) => norm(x.name) === norm(H.name) || (d.hero === 'windrunner' && norm(x.name) === 'windranger') || (d.hero === 'shredder' && norm(x.name) === 'timbersaw'));
    const lvlName = ['', 'Clown', 'Joker', 'Jester', 'Harlequin', 'Puppet King', 'Insanity'][d.level] || 'Puppet King';
    const parts = [];

    // header
    parts.push(`<div class="card row" style="gap:14px;align-items:center;flex-wrap:wrap">${MC().ph('thumb', H.name, 'heroes/' + d.hero)}<span class="ctitle">${esc(H.name)}</span>
      ${msHero ? `<span class="tag free">${lvlName}: ${pct(msHero.win_rate)} win · ${Number(msHero.runs).toLocaleString()} run</span>` : ''}
      ${v.wr != null ? `<span class="tag">${T('Semua difficulty (video)', 'All difficulties (video)')}: ${v.wr}%</span>` : ''}
      ${!ms ? `<span class="tag warn">${T('Statistik midwaystats belum diunduh: menu Coach AI → Perbarui statistik', 'midwaystats statistics not downloaded: Coach AI → Update statistics')}</span>` : (d.ms_src === 'all' ? `<span class="tag warn">${T('Sampel ' + lvlName + ' kecil: pakai semua difficulty', 'Small ' + lvlName + ' sample: using all difficulties')}</span>` : '')}
    </div>`);

    // upgrade points
    const mode = G.alloc || (HITTERS.has(d.hero) ? 'hitter' : 'umum');
    const alloc = ALLOC[mode];
    parts.push(card(T('Upgrade Points (Strange Exchange)', 'Upgrade Points (Strange Exchange)'), `
      <div class="seg" id="gAlloc"><button data-a="umum" class="${mode === 'umum' ? 'on' : ''}">${T('Umum / caster', 'General / caster')}</button><button data-a="hitter" class="${mode === 'hitter' ? 'on' : ''}">Hitter</button></div>
      <div class="row" style="gap:8px;flex-wrap:wrap">${alloc.map(([p, n]) => `<span class="tag ${n === 0 ? 'warn' : (n >= 18 ? 'free' : '')}" style="font-size:12px">${p} ${n}</span>`).join('')}</div>
      <div class="k">${T('Untuk 80 poin. Kurang dari 80? Urutan terbaik: Power 1-3 → Shop 1-4 → Power 4-7 → Resources 1-2 → Fortune 1-4 dan Spells 1-4 → Attack 1-8. Jangan beli Survival 1-4, Fortune 5-8, Shop 5-8.',
        'For 80 points. Fewer than 80? Best order: Power 1-3 → Shop 1-4 → Power 4-7 → Resources 1-2 → Fortune 1-4 and Spells 1-4 → Attack 1-8. Do not buy Survival 1-4, Fortune 5-8, Shop 5-8.')}</div>`));

    // skill order
    if (ms && ms.skills && Array.isArray(ms.skills.points)) {
      const names = {}; (ms.skills.abilities || []).forEach((a) => { names[a.ability_id] = a.name; });
      const seq = ms.skills.points.map((p) => { const k = Object.keys(p).sort((a, b) => p[b] - p[a])[0]; return names[k] || k; });
      parts.push(card(T('Urutan skill populer', 'Popular skill order'), `<div class="row" style="gap:6px;flex-wrap:wrap">${seq.map((s, i) => `<span class="tag" style="font-size:12px"><b>${i + 1}</b> ${esc(s)}</span>`).join('')}</div>`));
    }

    // starting souvenirs
    {
      const base = ms && ms.souvenirs ? ms.souvenirs.win_rate : null;
      const r = rank(ms && ms.souvenirs ? ms.souvenirs.starting : [], base, 0.03);
      const vBy = {}; v.souvenirs.forEach((s) => { vBy[norm(s.name)] = s; });
      const seen = new Set();
      const rows = r.good.concat(r.bad).map((x) => {
        seen.add(norm(x.name)); const vs = vBy[norm(x.name)];
        return `<tr class="${x.diff > 0 ? 'good' : 'bad'}"><td>${esc(x.name)}</td><td>${pct(x.win_rate)}</td><td>${sgn(x.diff)}</td><td>${pct(x.pick_rate)}</td><td>${vs ? vs.all + '% / ' + (vs.hp == null ? '–' : vs.hp + '%') : '–'}</td><td class="k">${vs ? esc(dt(vs.note)) : ''}</td></tr>`;
      });
      v.souvenirs.filter((s) => !seen.has(norm(s.name))).forEach((vs) => rows.push(`<tr><td>${esc(vs.name)}</td><td>–</td><td>–</td><td>–</td><td>${vs.all}% / ${vs.hp == null ? '–' : vs.hp + '%'}</td><td class="k">${esc(dt(vs.note))}</td></tr>`));
      const pairs = v.pairs.length ? `<div class="k"><b>${T('Pasangan terbaik (video)', 'Best pairs (video)')}:</b> ${v.pairs.map((p) => `${esc(p.a)} + ${esc(p.b)} <b>${p.all}%${p.hp != null ? '/' + p.hp + '%' : ''}</b>`).join(' · ')}</div>` : '';
      const avoid = v.avoid.length ? `<div class="k"><b>${T('Hindari', 'Avoid')}:</b> ${v.avoid.map((a) => esc(a.name) + (a.hp != null ? ` (H+ ${a.hp}%)` : '')).join(', ')}</div>` : '';
      parts.push(card(T('Souvenir awal', 'Starting souvenirs'), rows.length ? table([T('Souvenir', 'Souvenir'), lvlName, T('vs rata-rata', 'vs average'), 'Pick', T('Video semua/H+', 'Video all/H+'), T('Catatan', 'Note')], rows) + pairs + avoid
        : `<div class="k">${T('Belum ada data.', 'No data yet.')}</div>`));
    }

    // souvenir picker
    {
      const pool = MC().heroSouvenirs(d.hero);
      const all = pool.special.concat(pool.main, pool.flex);
      const opts = (i) => `<select data-pick="${i}"><option value="">—</option>${all.map((s) => `<option value="${esc(s.name)}" ${G.pick[i] === s.name ? 'selected' : ''}>${esc(s.name)}</option>`).join('')}</select>`;
      const scoreOf = (name) => {
        const n = norm(name);
        const st = ms && ms.souvenirs ? (ms.souvenirs.starting || []).concat(ms.souvenirs.later || []).find((x) => norm(x.name) === n) : null;
        const base = ms && ms.souvenirs ? ms.souvenirs.win_rate : null;
        const vs = v.souvenirs.find((x) => norm(x.name) === n);
        const av = v.avoid.find((x) => norm(x.name) === n);
        let score = 0, why = [];
        if (st && base != null && (st.runs || 0) >= 40) { const df = (st.win_rate - base) * 100; score += df; why.push(`${lvlName} ${pct(st.win_rate)} (${sgn(df)})`); }
        if (vs && vs.hp != null) { score += (vs.hp - 30) / 2; why.push(`video H+ ${vs.hp}%`); }
        if (av) { score -= 8; why.push(T('masuk daftar hindari', 'on the avoid list')); }
        const pair = G.data && v.pairs.find((p) => (norm(p.a) === n || norm(p.b) === n));
        if (pair) why.push(T('ada di pasangan terbaik', 'part of a best pair'));
        if (!why.length) why.push(T('tidak ada data', 'no data'));
        return { name, score, why };
      };
      const picked = G.pick.filter(Boolean).map(scoreOf).sort((a, b) => b.score - a.score);
      const res = picked.length ? `<div class="pickres"><b>${T('AMBIL', 'PICK')}: ${esc(picked[0].name)}</b>${picked.map((p) => `<div class="k">${esc(p.name)}: ${esc(p.why.join(' · '))}</div>`).join('')}</div>` : `<div class="k">${T('Pilih souvenir yang ditawarkan di game (maks. 3).', 'Pick the souvenirs offered in the game (up to 3).')}</div>`;
      parts.push(card(T('Pemilih souvenir', 'Souvenir picker'), `<div class="row" style="gap:8px;flex-wrap:wrap">${opts(0)}${opts(1)}${opts(2)}<button class="btn sm" id="gPickClr">${T('Kosongkan', 'Clear')}</button></div>${res}`));
    }

    // items & antiques
    if (ms && ms.items) {
      const f = rank(ms.items.final, ms.items.win_rate, 0.05);
      const a = rank(ms.items.artifacts, ms.items.win_rate, 0.05);
      const li = (x) => `<li><b>${esc(x.name)}</b> ${pct(x.win_rate)} <span class="${x.diff > 0 ? 'gpos' : 'gneg'}">${sgn(x.diff)}</span> <span class="k">pick ${pct(x.pick_rate)}</span></li>`;
      parts.push(card(T('Item akhir & antique', 'Final items & antiques'), `<div class="row" style="gap:18px;flex-wrap:wrap;align-items:flex-start">
        <div style="flex:1 1 240px"><div class="k">${T('BAGUS', 'GOOD')}</div><ul class="glist">${f.good.slice(0, 7).map(li).join('') || '<li class="k">–</li>'}</ul></div>
        <div style="flex:1 1 240px"><div class="k">${T('KURANG', 'WEAK')}</div><ul class="glist">${f.bad.slice(0, 5).map(li).join('') || '<li class="k">–</li>'}</ul></div>
        <div style="flex:1 1 240px"><div class="k">${T('Antique & komponen antique', 'Antiques & antique parts')}</div><ul class="glist">${a.good.slice(0, 5).map(li).join('')}${a.bad.slice(0, 2).map(li).join('') || ''}</ul></div></div>
        <div class="k">${T('Win rate dari game 30+ menit: item akhir mahal cenderung terlihat lebih bagus. Bandingkan item sejenis.', 'Win rates from 30+ minute games: expensive final items tend to look better. Compare similar items.')}</div>`));
    }

    // augments
    {
      const rows = [];
      if (ms && ms.augments) {
        const r = rank(ms.augments.rows, ms.augments.win_rate, 0.05);
        r.good.slice(0, 7).forEach((x) => rows.push(`<li><b>${esc(x.name)}</b> ${pct(x.win_rate)} <span class="gpos">${sgn(x.diff)}</span> <span class="k">pick ${pct(x.pick_rate)}${x.attrs && x.attrs[0] ? ' · ' + esc(x.attrs[0]) : ''}</span></li>`));
        r.bad.slice(0, 3).forEach((x) => rows.push(`<li><b>${esc(x.name)}</b> ${pct(x.win_rate)} <span class="gneg">${sgn(x.diff)}</span> <span class="k">pick ${pct(x.pick_rate)}</span></li>`));
      }
      const vids = v.augs.length ? `<div class="k"><b>${T('Augment terbaik (video)', 'Best augments (video)')}:</b> ${v.augs.map((s) => esc(dt(s))).join(' · ')}</div>` : '';
      const all = d.aug_skill ? `<details><summary class="k">${T('Semua augment skill dan nilainya (file game)', 'All ability augments and their values (game files)')}</summary><ul class="glist">${d.aug_skill.split(' | ').map((s) => `<li class="k">${esc(s)}</li>`).join('')}</ul></details>` : '';
      parts.push(card(T('Augment', 'Augments'), (rows.length ? `<ul class="glist">${rows.join('')}</ul>` : '') + vids + all));
    }

    // NPC helper
    {
      const names = NPCS.filter((n) => v.npc[n] || fx[n]);
      const sel = G.npc && names.includes(G.npc) ? G.npc : '';
      const rowsFor = (n) => {
        const vals = (v.npc[n] || []).slice().sort((a, b) => b.v - a.v);
        const effects = fx[n] || [];
        const best = vals[0];
        const fxRows = effects.map((e) => { const m = vals.find((x) => norm(e.name).includes(norm(x.name)) || norm(x.name).includes(norm(e.name))); return `<li><b>${esc(e.name)}</b>${m ? ` <span class="${m.v >= 0 ? 'gpos' : 'gneg'}">${m.v > 0 ? '+' : ''}${m.v}</span>` : ''} <span class="k">${esc(e.desc)}</span></li>`; });
        const extra = vals.filter((x) => !effects.some((e) => norm(e.name).includes(norm(x.name)) || norm(x.name).includes(norm(e.name)))).map((x) => `<li><b>${esc(x.name)}</b> <span class="${x.v >= 0 ? 'gpos' : 'gneg'}">${x.v > 0 ? '+' : ''}${x.v}</span></li>`);
        return `${best ? `<div class="pickres"><b>${best.v > 0 ? T('AMBIL', 'PICK') + ': ' + esc(best.name) : T('Semua opsi minus: pilih yang paling kecil ruginya', 'All options are negative: take the least bad one')}</b></div>` : ''}<ul class="glist">${fxRows.join('')}${extra.join('')}</ul>`;
      };
      const summary = names.map((n) => { const b = (v.npc[n] || []).slice().sort((a, c) => c.v - a.v)[0]; return `<button class="btn sm ${sel === n ? 'pri' : ''}" data-npc="${n}">${n}${b ? ` <span class="${b.v >= 0 ? 'gpos' : 'gneg'}">${esc(b.name)}</span>` : ''}</button>`; }).join('');
      parts.push(card(T('NPC (pilih yang muncul)', 'NPCs (pick the one that appears)'), `<div class="row" style="gap:6px;flex-wrap:wrap">${summary}</div>${sel ? rowsFor(sel) : `<div class="k">${T('Angka = perubahan win rate (poin persen) dibanding opsi lain di ronde yang sama, dari video thewondercow.', 'Numbers = win-rate change (percentage points) versus the other options in the same round, from thewondercow\'s video.')}</div>`}`));
    }

    // GSI build check
    {
      const inv = (d.inventory || []).map((x) => String(x).replace(/ x\d+$/, ''));
      const has = (list) => inv.find((i) => list.some((n) => i.toLowerCase().includes(n.toLowerCase())));
      const row = (ok, label, hint) => `<li>${ok ? '✅' : '⬜'} <b>${label}</b> <span class="k">${ok ? esc(ok) : hint}</span></li>`;
      const physical = HITTERS.has(d.hero);
      const items = inv.length ? `<ul class="glist">
        ${row(has(SAVE), T('Item penyelamat (kabur/kebal)', 'Escape / save item'), T("mis. Eul's Scepter, Force Staff, Black King Bar", "e.g. Eul's Scepter, Force Staff, Black King Bar"))}
        ${row(has(SUSTAIN), T('Sustain / lifesteal', 'Sustain / lifesteal'), T('mis. Satanic, Paladin Sword, Mask of Madness', 'e.g. Satanic, Paladin Sword, Mask of Madness'))}
        ${physical ? row(has(ARMOR), T('Jawaban armor 65 Cogliacci (sebelum Finale)', 'Answer to Cogliacci\'s 65 armor (before the Finale)'), T("Watcher's Gaze, Desolator, Assault Cuirass, Ballista", "Watcher's Gaze, Desolator, Assault Cuirass, Ballista")) : ''}
      </ul>` : `<div class="k">${T('Inventory belum terbaca dari GSI.', 'Inventory not read from GSI yet.')}</div>`;
      parts.push(card(T('Cek build (GSI)', 'Build check (GSI)'), items + `<div class="k">${T('Nyawa: masuk boss Stage 1/2 dengan minimal 3 nyawa cadangan di tim; masuk Encore dengan kurang dari 5 nyawa = kalah 90%+.', 'Lives: enter the Stage 1/2 bosses with at least 3 spare lives in the team; entering the Encore with fewer than 5 = 90%+ loss.')}</div>`));
    }

    // Eldritch enemies + bosses
    parts.push(card(T('Musuh Eldritch (★ = mulai Puppet King)', 'Eldritch enemies (★ = from Puppet King)'), `<ul class="glist">${ELDRITCH.map(([n, id, e]) => `<li><b>${n}</b> <span class="k">${esc(en() ? e : id)}</span></li>`).join('')}</ul>
      ${d.bosses ? `<div class="k"><b>Boss:</b> ${esc(d.bosses.replace(/HP dasar/g, en() ? 'base HP' : 'HP dasar'))}</div>` : ''}
      <div class="k">${T('Musuh Eldritch tidak wajib dilawan. Layak 1 kematian tim hanya untuk: 1 musuh Eldritch, naik 2→3 bintang, boss Stage 1.', 'Eldritch enemies are optional. Only worth one team death: one Eldritch enemy, going from 2 to 3 stars, the Stage 1 boss.')}</div>`));

    parts.push(`<div class="k">${T('Sumber: video & cheat sheet thewondercow (dengan izin), midwaystats.com (OpenDota), file game Dota 2 (SteamDatabase).', 'Sources: thewondercow\'s video & cheat sheets (with permission), midwaystats.com (OpenDota), Dota 2 game files (SteamDatabase).')}</div>`);
    $('gBody').innerHTML = parts.join('');
    wire();
  }

  function wire() {
    document.querySelectorAll('#gAlloc button').forEach((b) => (b.onclick = () => { G.alloc = b.dataset.a; render(); }));
    document.querySelectorAll('[data-pick]').forEach((s) => (s.onchange = () => { G.pick[+s.dataset.pick] = s.value; render(); }));
    if ($('gPickClr')) $('gPickClr').onclick = () => { G.pick = ['', '', '']; render(); };
    document.querySelectorAll('[data-npc]').forEach((b) => (b.onclick = () => { G.npc = G.npc === b.dataset.npc ? '' : b.dataset.npc; render(); }));
  }

  async function load() {
    if (G.loading) return; G.loading = true;
    try {
      const r = await call('guide_data', G.sel || '');
      if (r) {
        if (!G.data || G.data.hero !== r.hero) { G.pick = ['', '', '']; G.npc = ''; G.alloc = ''; }
        G.data = r;
      } else if (!G.data) G.data = { hero: G.sel || '', name: '', level: 5 };
    } finally { G.loading = false; }
    render();
  }

  function mount() {
    mounted = true;
    $('gHero').onchange = (e) => { G.sel = e.target.value; load(); };
    $('gReload').onclick = () => load();
    load();
    clearInterval(G.timer);
    G.timer = setInterval(() => { if (mounted && $('guideRoot') && !G.sel && !document.hidden) load(); }, 15000);
  }

  onState((s) => {
    if (!mounted || !$('guideRoot')) return;
    const live = s.hero || '';
    if (live !== lastLive) { lastLive = live; if (!G.sel) load(); }
  });

  window.GUIDE_PAGE = { html, mount, unmount() { mounted = false; }, isMounted: () => mounted && !!$('guideRoot') };
})();
