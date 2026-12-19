(function () {
  const { ALL, kindOf, availFor, heroesFor, searchAll, usedInAll, THEMES, THEME, themeVars, applyTheme, D, heroSouvenirs, esc, svg, fmt, store, HERO, ITEMS, itemName, itemCost, ph, pool, remaining, progress, upgradesOf, gsiItems, ownedMap, gsiHero, host, send } = window.MC;
  const MAXT = 6;

  const S = {
    route: (location.hash || '#coach').slice(1),
    hero: store.get('hero', 'gyrocopter'),
    autoHero: store.get('autoHero', true),
    item: store.get('item', null),
    filter: 'all', q: '',
    have: store.get('have', {}),
    inv: store.get('inv', []),
    targets: store.get('targets', []).filter((id) => ITEMS[id]),
    invQ: '', svQ: '', resetArm: false,
    gq: '', gFilter: 'all', gOnly: false, gItem: store.get('gItem', null),
    theme: store.get('theme', 'midway'), ovOpacity: store.get('ovOpacity', 100),
    gsi: null, gsiAt: 0, icons: null,
    hostInfo: { connected: !!host },
    upd: { running: false, text: '', frac: 0, msg: '', ok: null }
  };
  const save = (...k) => k.forEach((x) => store.set(x, S[x]));
  const live = () => S.gsi && Date.now() - S.gsiAt < 15000;
  const liveGold = () => (live() && S.gsi.player && S.gsi.player.gold != null ? S.gsi.player.gold : null);
  const curHero = () => { const g = live() ? gsiHero(S.gsi) : null; return (S.autoHero && g && HERO[g]) ? g : S.hero; };
  // what the player owns: GSI inventory + items typed in manually + components ticked in a recipe tree
  const owned = () => ownedMap(live() ? gsiItems(S.gsi) : {}, S.have, S.inv);
  const invList = () => { const ids = new Set(S.inv); if (live()) Object.keys(gsiItems(S.gsi)).forEach((id) => ids.add(id)); return [...ids]; };

  // ---------------- nav ----------------
  const NAV = [
    ['coach', 'Coach AI', 'M4 5h16v11H9l-5 4zM8 9h8M8 12h5'],
    ['guide', 'Panduan', 'M5 4h10a4 4 0 0 1 4 4v12H9a4 4 0 0 1-4-4zM9 8h6M9 12h6M9 16h3'],
    ['items', 'Resep Item', 'M6 3h12l-2 7H8zM8 10v10h8V10'],
    ['search', 'Cari Item', 'M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM20 20l-4-4'],
    ['upgrade', 'Upgrade Inventory', 'M12 19V5M5 12l7-7 7 7'],
    ['souvenir', 'Souvenir Hero', 'M12 3l2.6 5.3 5.9.9-4.3 4.1 1 5.8L12 16.8 6.8 19.1l1-5.8L3.5 9.2l5.9-.9z'],
    ['look', 'Tampilan & Tema', 'M12 3a9 9 0 1 0 0 18c1 0 1.6-.8 1.6-1.6 0-.5-.2-.8-.5-1.2-.3-.4-.5-.7-.5-1.2 0-.9.7-1.6 1.6-1.6H16a5 5 0 0 0 5-5c0-4-4-7.4-9-7.4zM7.5 12.5h.01M9.5 8.5h.01M14.5 8.5h.01'],
    ['settings', 'GSI & Pengaturan', 'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8zM4 12h2M18 12h2M12 4v2M12 18v2']
  ];
  function renderNav() {
    const h = HERO[curHero()];
    document.getElementById('nav').innerHTML = `
      <div class="brand" style="display:flex;align-items:center;gap:10px"><img src="ikon.svg" width="34" height="34" alt=""><span class="brandname" style="line-height:1.15;color:var(--text)">Madness<br><span>Mentor</span></span></div>
      <div class="brandsub">by Williams · Midway of Madness</div>
      <div style="margin:2px 0 6px">${window.MMLang ? MMLang.toggleHtml() : ''}</div>
      ${NAV.map(([id, label, d]) => `<a href="#${id}" class="${S.route === id ? 'on' : ''}">${svg(d, 'currentColor', 16)}${label}</a>`).join('')}
      <div class="sidefoot">
        ${h ? `<div style="display:flex;align-items:center;gap:8px;color:var(--text)">${ph('av', h.name, 'heroes/' + h.id)}${esc(h.name)}</div>` : ''}
        <div style="display:flex;align-items:center;gap:8px"><span class="dot ${live() ? 'ok' : (S.hostInfo.gsiInstalled ? 'warn' : '')}"></span>${live() ? 'GSI: data masuk' : (S.hostInfo.gsiInstalled ? 'GSI terpasang, menunggu game' : 'GSI belum terpasang')}</div>
        ${liveGold() != null ? `<div>Gold: <b class="gold">${fmt(liveGold())}</b></div>` : ''}
        ${host ? '<button class="btn sm" data-act="overlay">Buka / tutup overlay</button>' : '<div class="dim">Mode browser (tanpa GSI)</div>'}
      </div>`;
  }

  function heroSelect() {
    const groups = [['free', 'Gratis'], ['other', 'Hero lain']];
    return `<select data-in="hero" aria-label="Pilih hero" ${S.autoHero && live() && gsiHero(S.gsi) ? 'disabled' : ''}>${groups.map(([st, lab]) => `<optgroup label="${lab}">${D.heroes.filter((h) => (h.status === 'free') === (st === 'free')).sort((a, b) => a.name.localeCompare(b.name)).map((h) => `<option value="${h.id}" ${curHero() === h.id ? 'selected' : ''}>${esc(h.name)}</option>`).join('')}</optgroup>`).join('')}</select>
      <label class="k" style="display:flex;gap:6px;align-items:center"><input type="checkbox" data-in="autoHero" ${S.autoHero ? 'checked' : ''}>ikuti hero dari GSI</label>`;
  }
  const kindTag = (it) => it.kind === 'antique' ? '<span class="tag unlock">antique</span>' : '<span class="tag">toko</span>';
  const tgtBtn = (id) => `<button class="tgt ${S.targets.includes(id) ? 'on' : ''}" data-act="target" data-arg="${id}" title="Target overlay" aria-label="${S.targets.includes(id) ? 'Hapus dari' : 'Tambah ke'} target">${S.targets.includes(id) ? '★' : '☆'}</button>`;

  // ---------------- page: recipes ----------------
  function treeHtml(node, depth, have) {
    const leaf = !node.children || !node.children.length;
    const got = !!have[node.id];
    return `<div class="tn ${got ? 'have' : ''}" style="margin-left:${depth * 26}px">
        ${depth ? `<input type="checkbox" data-in="have" data-id="${esc(node.id)}" ${got ? 'checked' : ''} aria-label="Sudah punya ${esc(node.name)}">` : ''}
        ${ph(depth ? 'itemsm' : 'item', node.name, 'items/' + node.id)}
        <span class="nm" style="${depth ? '' : 'font-weight:600'}">${esc(node.name)}</span>
        <span class="c">${leaf ? fmt(node.total || node.cost) + ' g' : (node.scroll ? T('resep ', 'recipe ') + fmt(node.scroll) + ' · total ' + fmt(node.total) : 'total ' + fmt(node.total))}</span>
      </div>${leaf || (got && depth) ? '' : node.children.map((c) => treeHtml(c, depth + 1, have)).join('')}
      ${node.alt && node.alt.length && depth === 0 ? `<div class="k" style="margin-left:26px">Resep alternatif: ${node.alt.map((o) => esc(o.join(' + '))).join(' · ')}</div>` : ''}`;
  }
  function items() {
    const hid = curHero(); const h = HERO[hid];
    const all = pool(hid).sort((a, b) => a.total - b.total);
    const q = S.q.trim().toLowerCase();
    const list = all.filter((x) => (S.filter === 'all' || x.kind === S.filter) && (!q || x.name.toLowerCase().includes(q)));
    if (!S.item || !all.some((x) => x.id === S.item)) S.item = list[0] && list[0].id;
    const it = ITEMS[S.item]; const have = owned();
    const left = it ? remaining(it.tree, have) : 0;
    const usedIn = it ? upgradesOf(it.id, hid, have) : [];
    return `
    <div class="head"><div><h1>Resep Item</h1><p>Semua item toko Midway dan antique untuk hero ini, lengkap sampai komponen dasar dan biaya resep.</p></div>
      <div class="row" style="align-items:center;gap:10px">${h ? ph('av', h.name, 'heroes/' + h.id) : ''}${heroSelect()}</div></div>
    ${targetsBar()}
    <div class="row">
      <section class="col" style="flex:1 1 270px;max-width:320px;gap:8px">
        <input type="text" data-in="q" value="${esc(S.q)}" placeholder="Cari item…" aria-label="Cari item">
        <div class="row" style="gap:6px">${[['all', 'Semua'], ['shop', 'Item toko'], ['antique', 'Antique']].map(([k, l]) => `<button class="pill ${S.filter === k ? 'on' : ''}" data-act="filter" data-arg="${k}">${l}</button>`).join('')}</div>
        <div class="list">${list.map((x) => `<div class="lirow"><button class="li ${x.id === S.item ? 'on' : ''}" data-act="pick" data-arg="${x.id}">${ph('item', x.name, 'items/' + x.id)}<span style="flex:1;min-width:0"><span class="t" style="display:block">${esc(x.name)}</span><span class="s">${fmt(x.total)} gold · ${x.kind === 'antique' ? 'antique' : 'toko'}${have[x.id] ? ' · <span style="color:var(--teal)">dimiliki</span>' : ''}</span></span></button>${tgtBtn(x.id)}</div>`).join('') || '<div class="empty">Tidak ada item.</div>'}</div>
      </section>
      ${it ? `<section class="card col" style="flex:2 1 460px;min-width:0;gap:14px">
        <div style="display:flex;gap:16px;align-items:flex-start;flex-wrap:wrap">
          ${ph('itembig', it.name, 'items/' + it.id)}
          <div style="flex:1 1 260px;min-width:0"><div style="display:flex;gap:8px;align-items:center"><h2 style="font-size:22px">${esc(it.name)}</h2>${kindTag(it)}</div><div class="desc" style="margin-top:6px">${esc(it.desc)}</div></div>
          <div class="card flat" style="padding:10px 14px;text-align:right"><div class="k">Total gold</div><div class="gold" style="font-size:22px;font-weight:700">${fmt(it.total)}</div><div class="k">Sisa: <b style="color:var(--text)">${fmt(left)}</b></div>${liveGold() != null ? `<div class="k">${liveGold() >= left ? '<span style="color:var(--teal)">gold cukup ✓</span>' : 'kurang ' + fmt(left - liveGold())}</div>` : ''}</div>
        </div>
        <div class="k" style="letter-spacing:.08em">POHON RESEP · centang yang sudah kamu punya (item dari GSI tercentang otomatis)</div>
        <div class="tree">${treeHtml(it.tree, 0, have)}</div>
        <div class="row" style="gap:10px">
          <button class="btn pri" data-act="target" data-arg="${it.id}">${S.targets.includes(it.id) ? '★ Hapus dari target' : '☆ Jadikan target overlay'}</button>
          <button class="btn" data-act="clear-have" data-arg="${it.id}">Kosongkan centang</button>
        </div>
        ${usedIn.length ? `<div><div class="k" style="letter-spacing:.08em;margin-bottom:6px">${esc(it.name.toUpperCase())} BISA DI-UPGRADE JADI</div><div class="parts">${usedIn.map((u) => `<a href="#items" data-act="pick" data-arg="${u.target.id}" class="chip" style="color:var(--text)">${ph('itemsm', u.target.name, 'items/' + u.target.id)}${esc(u.target.name)}<span class="k">sisa ${fmt(u.left)}</span></a>`).join('')}</div></div>` : ''}
      </section>` : '<section class="card" style="flex:2 1 460px">Pilih item di kiri.</section>'}
    </div>`;
  }
  function targetsBar() {
    const have = owned();
    return `<div class="card" style="display:flex;flex-wrap:wrap;gap:8px;align-items:center;padding:12px 14px">
      <span style="font-weight:600;margin-right:4px">Target overlay ${S.targets.length}/${MAXT}</span>
      ${S.targets.length ? S.targets.map((id) => { const p = progress(id, have); return `<span class="chip">${ph('itemsm', p.it.name, 'items/' + id)}<a href="#items" data-act="pick" data-arg="${id}" style="color:var(--text)">${esc(p.it.name)}</a><span class="k">${p.got}/${p.total}</span><button data-act="untarget" data-arg="${id}" aria-label="Hapus ${esc(p.it.name)} dari target">×</button></span>`; }).join('') + '<button class="btn sm" data-act="clear-targets" style="margin-left:auto">Kosongkan</button>' : '<span class="k">Tekan ★ di samping item (maks. 6). Target tampil di overlay lengkap dengan komponen bertingkat.</span>'}
    </div>`;
  }

  // ---------------- page: inventory upgrades ----------------
  function upgrade() {
    const hid = curHero(); const h = HERO[hid]; const have = owned(); const gold = liveGold();
    const inv = invList();
    const q = S.invQ.trim().toLowerCase();
    const allNames = {};
    pool(hid).forEach((P) => (function w(n) { allNames[n.id] = n.name; n.children.forEach(w); })(P.tree));
    const hits = q ? Object.keys(allNames).filter((id) => allNames[id].toLowerCase().includes(q) && !S.inv.includes(id)).slice(0, 8) : [];
    const gsiInv = live() ? gsiItems(S.gsi) : {};
    return `
    <div class="head"><div><h1>Upgrade Inventory</h1><p>Item yang kamu punya → semua item toko Midway & antique ${h ? esc(h.name) : ''} yang bisa dibuat darinya.</p></div>
      <div class="row" style="align-items:center;gap:10px">${h ? ph('av', h.name, 'heroes/' + h.id) : ''}${heroSelect()}</div></div>
    <div class="row">
      <section class="card col" style="flex:1 1 300px;max-width:360px;gap:10px">
        <h3>Inventory ${live() ? '<span class="tag free">live GSI</span>' : ''}</h3>
        ${inv.length ? inv.map((id) => `<div style="display:flex;gap:10px;align-items:center">${ph('item', itemName(id), 'items/' + id)}<span style="flex:1;min-width:0">${esc(itemName(id))}<div class="k">${gsiInv[id] ? 'dari GSI' : 'ditambah manual'}</div></span>${S.inv.includes(id) ? `<button class="btn sm" data-act="inv-del" data-arg="${id}" aria-label="Hapus ${esc(itemName(id))}">×</button>` : ''}</div>`).join('') : '<div class="empty">Belum ada item. Saat main, inventory terbaca otomatis dari GSI. Atau tambahkan manual di bawah.</div>'}
        <label for="invq" class="k" style="margin-top:6px">Tambah item manual</label>
        <input id="invq" type="text" data-in="invQ" value="${esc(S.invQ)}" placeholder="mis. Dragon Lance, Broadsword…">
        ${hits.map((id) => `<button class="li" data-act="inv-add" data-arg="${id}">${ph('itemsm', allNames[id], 'items/' + id)}<span class="t">${esc(allNames[id])}</span><span class="k" style="margin-left:auto">+ tambah</span></button>`).join('')}
        ${S.inv.length ? '<button class="btn sm" data-act="inv-clear" style="align-self:flex-start">Kosongkan item manual</button>' : ''}
      </section>
      <section class="col" style="flex:2 1 460px;min-width:0;gap:12px">
        ${inv.length ? inv.map((id) => {
          const ups = upgradesOf(id, hid, have);
          return `<div class="card col" style="gap:10px">
            <div style="display:flex;gap:10px;align-items:center">${ph('item', itemName(id), 'items/' + id)}<b style="font-size:16px">${esc(itemName(id))}</b><span class="k">${ups.length ? ups.length + ' kemungkinan upgrade' : ''}</span></div>
            ${ups.length ? ups.map((u) => `<div style="display:flex;gap:10px;align-items:center;flex-wrap:wrap">
              <span class="dim">→</span>${ph('itemsm', u.target.name, 'items/' + u.target.id)}
              <a href="#items" data-act="pick" data-arg="${u.target.id}" style="color:var(--text);font-weight:600">${esc(u.target.name)}</a>${u.target.kind === 'antique' ? '<span class="tag unlock">antique</span>' : ''}
              ${u.via.length ? `<span class="k">lewat ${u.via.map(esc).join(' → ')}</span>` : ''}
              <span style="margin-left:auto" class="k">sisa <b style="color:var(--text)">${fmt(u.left)}</b> g ${gold != null ? (gold >= u.left ? '<span style="color:var(--teal)">✓ cukup</span>' : '') : ''}</span>${tgtBtn(u.target.id).replace('class="tgt', 'style="width:32px;height:32px" class="tgt')}
            </div>`).join('') : '<div class="k">Tidak dipakai di resep toko Midway hero ini (item jadi, atau dijual).</div>'}
          </div>`;
        }).join('') : '<div class="card empty">Tambahkan item atau mulai run untuk melihat petunjuk upgrade.</div>'}
      </section>
    </div>`;
  }

  // ---------------- page: souvenirs ----------------
  function souvenir() {
    const hid = curHero(); const h = HERO[hid]; const sv = heroSouvenirs(hid);
    const q = S.svQ.trim().toLowerCase();
    const ok = (x) => !q || x.name.toLowerCase().includes(q) || (x.desc || '').toLowerCase().includes(q);
    const card = (x, special) => `<div class="sv" style="display:flex;gap:12px;align-items:flex-start;${special ? 'border-color:var(--gold);background:var(--goldbg)' : ''}">${ph('item', x.name, 'items/' + x.id)}<div style="min-width:0"><div class="t">${special ? '⭐ ' : ''}${esc(x.name)}</div><div class="d">${esc(x.desc)}</div></div></div>`;
    const sec = (title, list, special, note) => { const l = list.filter(ok); return `<h2>${title} <span class="muted" style="font-size:13px;font-weight:400">${l.length}</span></h2>${note ? `<div class="k">${note}</div>` : ''}<div class="grid g3">${l.map((x) => card(x, special)).join('') || '<div class="empty">Tidak ada yang cocok.</div>'}</div>`; };
    return `
    <div class="head"><div><h1>Souvenir Hero</h1><p>Souvenir khusus milik ${h ? esc(h.name) : 'hero'} (hanya muncul untuk hero ini), lalu pool utama dan Flex.</p></div>
      <div class="row" style="align-items:center;gap:10px">${h ? ph('av', h.name, 'heroes/' + h.id) : ''}${heroSelect()}<input type="text" data-in="svQ" value="${esc(S.svQ)}" placeholder="Cari: attack speed, lifesteal…" aria-label="Cari souvenir" style="width:230px"></div></div>
    ${sec('Souvenir khusus ' + esc(h ? h.name : ''), sv.special, true, 'Hanya bisa didapat oleh hero ini — biasanya mengubah skill hero.')}
    ${sec('Pool utama', sv.main, false)}
    ${sec('Pool Flex', sv.flex, false)}
    <div class="k">Angka dari file game. "?" berarti nilainya bergantung pada level/skill dan tidak tercantum di file.</div>`;
  }


  // ---------------- page: search every item in the mode ----------------
  const KIND_LABEL = { shop: 'item toko', antique: 'antique', part: 'komponen' };
  // how many heroes can get an item; items for only some heroes get a notice
  const NHERO = D.heroes.length;
  const limited = (id) => { const n = heroesFor(id).length; return n > 0 && n < NHERO ? n : 0; };
  const limitTag = (id) => { const n = limited(id); return n ? ` · <span style="color:var(--warn)">⚠ ${n} hero</span>` : ''; };
  function search() {
    const have = owned(); const gold = liveGold();
    let list = searchAll(S.gq, null).filter((n) => S.gFilter === 'all' || kindOf(n.id) === S.gFilter);
    const total = list.length; list = list.slice(0, 250);
    if (!S.gItem || !ALL[S.gItem]) S.gItem = list[0] && list[0].id;
    const n = ALL[S.gItem]; const it = n && ITEMS[n.id];
    const nLim = n ? limited(n.id) : 0;
    const used = n ? usedInAll(n.id, null, have) : [];
    const left = n ? remaining(n, have) : 0;
    const cost = n ? (n.total || n.cost || 0) : 0;
    return `
    <div class="head"><div><h1>Cari Item</h1><p>Semua item di Midway of Madness: item toko, antique, dan semua komponennya. Halaman Resep tidak berubah.</p></div></div>
    <div class="row">
      <section class="col" style="flex:1 1 280px;max-width:340px;gap:8px">
        <input type="text" data-in="gq" value="${esc(S.gq)}" placeholder="Cari semua item… (mis. mage slayer)" aria-label="Cari semua item">
        <div class="row" style="gap:6px">${[['all', 'Semua'], ['shop', 'Toko'], ['antique', 'Antique'], ['part', 'Komponen']].map(([k, l]) => `<button class="pill ${S.gFilter === k ? 'on' : ''}" data-act="gfilter" data-arg="${k}">${l}</button>`).join('')}</div>
        <div class="k">${total} item${total > list.length ? ' · tampil ' + list.length + ', ketik lebih spesifik' : ''} · <span style="color:var(--warn)">⚠</span> = hanya untuk sebagian hero</div>
        <div class="list">${list.map((x) => `<div class="lirow"><button class="li ${x.id === S.gItem ? 'on' : ''}" data-act="gpick" data-arg="${x.id}">${ph('item', x.name, 'items/' + x.id)}<span style="flex:1;min-width:0"><span class="t" style="display:block">${esc(x.name)}</span><span class="s">${fmt(x.total || x.cost)} gold · ${KIND_LABEL[kindOf(x.id)]}${have[x.id] ? ' · <span style="color:var(--teal)">dimiliki</span>' : ''}${limitTag(x.id)}</span></span></button>${ITEMS[x.id] ? tgtBtn(x.id) : ''}</div>`).join('') || '<div class="empty">Tidak ada item dengan nama itu.</div>'}</div>
      </section>
      ${n ? `<section class="card col" style="flex:2 1 460px;min-width:0;gap:14px">
        <div style="display:flex;gap:16px;align-items:flex-start;flex-wrap:wrap">
          ${ph('itembig', n.name, 'items/' + n.id)}
          <div style="flex:1 1 260px;min-width:0"><div style="display:flex;gap:8px;align-items:center;flex-wrap:wrap"><h2 style="font-size:22px">${esc(n.name)}</h2><span class="tag ${kindOf(n.id) === 'antique' ? 'unlock' : ''}">${KIND_LABEL[kindOf(n.id)]}</span></div>
            ${it && it.desc ? `<div class="desc" style="margin-top:6px">${esc(it.desc)}</div>` : ''}</div>
          <div class="card flat" style="padding:10px 14px;text-align:right"><div class="k">Total gold</div><div class="gold" style="font-size:22px;font-weight:700">${fmt(cost)}</div><div class="k">Sisa: <b style="color:var(--text)">${fmt(left)}</b></div>${gold != null ? `<div class="k">${gold >= left ? '<span style="color:var(--teal)">gold cukup ✓</span>' : 'kurang ' + fmt(left - gold)}</div>` : ''}</div>
        </div>
        ${nLim ? `<div class="note warn">⚠ Item ini hanya muncul untuk <b>${nLim} dari ${NHERO} hero</b> — tidak semua hero bisa membelinya di Midway.</div>` : ''}
        ${n.children && n.children.length ? `<div class="k" style="letter-spacing:.08em">POHON RESEP · centang yang sudah kamu punya</div><div class="tree">${treeHtml(n, 0, have)}</div>` : `<div class="k">Komponen dasar — dibeli langsung di toko (${fmt(cost)} gold).</div>`}
        ${it ? `<div class="row" style="gap:10px"><button class="btn pri" data-act="target" data-arg="${it.id}">${S.targets.includes(it.id) ? '★ Hapus dari target' : '☆ Jadikan target overlay'}</button></div>` : ''}
        ${nLim ? `<div><div class="k" style="letter-spacing:.08em;margin-bottom:8px">HERO YANG BISA MEMAKAINYA (${nLim})</div><div class="herogrid">${heroesFor(n.id).map((x) => `<div class="herot" title="${esc(x.name)}">${ph('thumb', x.name, 'heroes/' + x.id)}<span>${esc(x.name)}</span></div>`).join('')}</div></div>` : ''}
        ${used.length ? `<div><div class="k" style="letter-spacing:.08em;margin-bottom:6px">DIPAKAI UNTUK MEMBUAT</div><div class="parts">${used.map((u) => { const m = limited(u.target.id); return `<a href="#search" data-act="gpick" data-arg="${u.target.id}" class="chip" style="color:var(--text)">${ph('itemsm', u.target.name, 'items/' + u.target.id)}${esc(u.target.name)}<span class="k">sisa ${fmt(u.left)}${m ? ` · <span style="color:var(--warn)">⚠ ${m} hero</span>` : ''}</span></a>`; }).join('')}</div></div>` : ''}
      </section>` : '<section class="card" style="flex:2 1 460px">Pilih item di kiri.</section>'}
    </div>`;
  }

  // ---------------- page: look & themes ----------------
  function look() {
    const sw = (t) => { const v = themeVars(t); return `<button class="swb ${S.theme === t.id ? 'on' : ''}" data-act="theme" data-arg="${t.id}" title="${esc(t.name)}" aria-label="Tema ${esc(t.name)}" aria-pressed="${S.theme === t.id}"><span class="chipc" style="background-color:${v.bg};background-image:${v.bgimg}"><i style="background:${v.acc}"></i></span>${esc(t.name)}</button>`; };
    return `
    <div class="head"><div><h1>Tampilan & Tema</h1><p>Pilih warna aplikasi. Tema ikut dipakai overlay dan title bar jendela.</p></div></div>
    <section class="card col" style="gap:14px">
      <h2>Tema dasar</h2>
      <div class="sw">${THEMES.filter((t) => t.group === 'base').map(sw).join('')}</div>
      <h2 style="margin-top:6px">Tema warna</h2>
      <div class="k">Gradasi di belakang panel yang sedikit tembus pandang.</div>
      <div class="sw">${THEMES.filter((t) => t.group === 'color').map(sw).join('')}</div>
    </section>
    <section class="card col" style="gap:10px;max-width:560px">
      <h2>Transparansi overlay</h2>
      <div style="display:flex;gap:14px;align-items:center"><input type="range" min="30" max="100" step="5" value="${S.ovOpacity}" data-in="ovOpacity" aria-label="Transparansi overlay"><b id="opv" style="min-width:48px;text-align:right">${S.ovOpacity}%</b></div>
      <div class="k">100% = tidak tembus pandang. Makin kecil, makin terlihat game di belakang overlay.${host ? '' : ' (Hanya berlaku di aplikasi Windows.)'}</div>
    </section>`;
  }

  // ---------------- page: settings ----------------
  function settings() {
    const hi = S.hostInfo; const u = S.upd;
    return `
    <div class="head"><div><h1>GSI & Pengaturan</h1><p>Game State Integration adalah fitur resmi Valve — aplikasi hanya menerima data yang dikirim Dota 2, tidak membaca memori game.</p></div></div>
    ${!host ? '<div class="note warn">Kamu membuka UI di browser biasa. GSI, overlay dan ikon hanya aktif di aplikasi Windows.</div>' : ''}
    <div class="row">
      <section class="card col" style="flex:1 1 420px;gap:12px">
        <h2>Game State Integration</h2>
        <div class="stat"><span>Folder Dota 2</span><span class="muted" style="text-align:right;max-width:60%;word-break:break-all">${esc(hi.dotaPath || 'tidak ditemukan')}</span></div>
        <div class="stat"><span>File konfigurasi GSI</span><span>${hi.gsiInstalled ? '<span class="tag free">terpasang</span>' : '<span class="tag">belum</span>'}</span></div>
        <div class="stat"><span>Listener lokal</span><span>${hi.listening ? '<span class="tag free">127.0.0.1:' + hi.port + '</span>' : '<span class="tag">mati</span>'}</span></div>
        <div class="stat"><span>Data terakhir</span><span>${S.gsiAt ? new Date(S.gsiAt).toLocaleTimeString((window.MMLang && MMLang.get() === 'en' ? 'en-US' : 'id-ID')) : '—'} ${live() ? '<span class="tag free">live</span>' : ''}</span></div>
        <div class="row" style="gap:8px">
          <button class="btn pri" data-act="gsi-install" ${host ? '' : 'disabled'}>${hi.gsiInstalled ? 'Pasang ulang GSI' : 'Pasang GSI'}</button>
          <button class="btn" data-act="gsi-pick" ${host ? '' : 'disabled'}>Pilih folder Dota 2…</button>
          ${hi.gsiInstalled ? '<button class="btn" data-act="gsi-remove">Hapus GSI</button>' : ''}
        </div>
        <div class="k">Setelah memasang, <b>restart Dota 2</b>. Aplikasi ini memakai port ${hi.port || 3012} (sama dengan Midway Coach versi lama, jadi file GSI lama tetap terpakai). Jangan jalankan Midway Coach versi lama bersamaan.</div>
        ${hi.message ? `<div class="note ${hi.ok === false ? 'warn' : ''}">${esc(hi.message)}</div>` : ''}
      </section>
      <section class="card col" style="flex:1 1 420px;min-width:0;gap:10px">
        <h2>Data GSI mentah</h2>
        <pre class="raw">${S.gsi ? esc(JSON.stringify(S.gsi, null, 1)) : 'Belum ada data.'}</pre>
      </section>
    </div>
    <div class="row">
      <section class="card col" style="flex:1 1 420px;gap:10px">
        <h2>Overlay</h2>
        <div class="k">Overlay tampil di atas Dota 2 bila game memakai mode <b>Borderless Window</b>.</div>
        <div class="row" style="gap:8px"><button class="btn pri" data-act="overlay" ${host ? '' : 'disabled'}>Tampilkan / sembunyikan</button><button class="btn" data-act="clickthrough" ${host ? '' : 'disabled'}>Klik tembus on/off</button></div>
        <table class="t"><tr><th>Hotkey</th><th>Fungsi</th></tr>
          <tr><td><kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>I</kbd></td><td>Tampilkan / sembunyikan overlay</td></tr>
          <tr><td><kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>O</kbd></td><td>Klik tembus on/off — eksperimental</td></tr>
          <tr><td><kbd>F8</kbd></td><td>Coach: analisis layar sekarang</td></tr>
          <tr><td><kbd>Ctrl</kbd>+<kbd>F8</kbd></td><td>Coach: kalibrasi area screenshot</td></tr>
          <tr><td><kbd>F7</kbd> / <kbd>F6</kbd></td><td>Overlay tampil/sembunyi · klik tembus</td></tr></table>
        <div class="k">Transparansi overlay & tema warna: menu <a href="#look">Tampilan & Tema</a>.</div>
        <div class="k">Ukuran overlay: tarik pojok kanan bawah overlay. Ukuran tulisan: tombol A− / A+ di overlay. Tombol ⟲ mengembalikan tinggi otomatis.</div>
      </section>
      <section class="card col" style="flex:1 1 420px;gap:10px">
        <h2>Data & ikon</h2>
        <div class="stat"><span>Data item</span><span class="muted">${Object.keys(ITEMS).length} item · versi ${esc(String(D.version || '').slice(0, 16).replace('T', ' '))}</span></div>
        <div class="stat"><span>Ikon</span><span class="muted" style="text-align:right;max-width:65%">${esc((S.icons && S.icons.msg) || (host ? 'menunggu…' : 'hanya di aplikasi Windows'))}</span></div>
        <div class="row" style="gap:8px">
          <button class="btn pri" data-act="upd" ${u.running ? 'disabled' : ''}>Update data item (GitHub)</button>
          ${u.running ? '<button class="btn" data-act="upd-cancel">Batalkan</button>' : ''}
          <button class="btn" data-act="rebuild-icons" ${host ? '' : 'disabled'}>Muat ulang ikon dari Dota</button>
          <button class="btn" data-act="reset-all">${S.resetArm ? 'Klik lagi untuk menghapus data lokal' : 'Reset data lokal'}</button>
        </div>
        ${u.running || u.msg ? `<div class="bar"><div id="upd-bar" style="width:${Math.round((u.frac || 0) * 100)}%;background:var(--gold)"></div></div><div class="k" id="upd-text">${esc(u.running ? u.text : '')}</div>` : ''}
        ${u.msg ? `<div class="note ${u.ok === false ? 'warn' : ''}">${esc(u.msg)}</div>` : ''}
        <div class="k">Data item, resep dan pool toko per hero diambil dari file game Dota 2 yang dipublikasikan SteamDatabase di GitHub.</div>
      </section>
    </div>`;
  }

  const coach = () => window.COACH_PAGE.html();
  const guide = () => window.GUIDE_PAGE.html();
  const PAGES = { coach, guide, items, search, upgrade, souvenir, look, settings };
  function render(keepFocus) {
    if (!PAGES[S.route]) S.route = 'coach';
    renderNav();
    const main = document.getElementById('main');
    // the Coach page keeps its own DOM (inputs, notes): build it once, then it updates itself
    if (S.route === 'coach') {
      window.GUIDE_PAGE.unmount();
      if (!window.COACH_PAGE.isMounted()) { main.innerHTML = coach(); main.scrollTop = 0; window.COACH_PAGE.mount(); }
      return;
    }
    window.COACH_PAGE.unmount();
    if (S.route === 'guide') {
      if (!window.GUIDE_PAGE.isMounted()) { main.innerHTML = guide(); main.scrollTop = 0; window.GUIDE_PAGE.mount(); }
      return;
    }
    window.GUIDE_PAGE.unmount();
    const act = document.activeElement;
    const focusKey = act && act.getAttribute && act.getAttribute('data-in');
    const selStart = act && act.selectionStart;
    const top = main.scrollTop;
    main.innerHTML = PAGES[S.route]();
    main.scrollTop = keepFocus ? top : 0;
    if (keepFocus && focusKey && act.type === 'text') {
      const el = main.querySelector(`[data-in="${focusKey}"]`);
      if (el) { el.focus(); try { el.setSelectionRange(selStart, selStart); } catch (e) { /* ignore */ } }
    }
  }
  const typing = () => { const a = document.activeElement; return !!(a && a.tagName === 'INPUT' && a.type === 'text'); };

  async function runUpdate() {
    if (!window.MC_UPDATE || S.upd.running) return;
    S.upd = { running: true, text: 'Memulai…', frac: 0, msg: '', ok: null }; render(true);
    try {
      const res = await window.MC_UPDATE.run((t, f) => { S.upd.text = t; S.upd.frac = f; const b = document.getElementById('upd-bar'), x = document.getElementById('upd-text'); if (b) b.style.width = Math.round(f * 100) + '%'; if (x) x.textContent = t; });
      S.upd = { running: false, text: '', frac: 1, msg: `Selesai — ${res.data.heroes} hero, ${res.data.antiques} antique. Memuat ulang…`, ok: true };
      send({ cmd: 'iconsExtra', items: res.data.textures }); render(true); setTimeout(() => location.reload(), 1500); return;
    } catch (e) { S.upd = { running: false, text: '', frac: 0, msg: 'Update berhenti: ' + (e && e.message || e), ok: false }; }
    render(true);
  }

  const ACTIONS = {
    pick(arg) { S.item = arg; save('item'); if (S.route !== 'items') location.hash = '#items'; },
    filter(arg) { S.filter = arg; },
    gfilter(arg) { S.gFilter = arg; },
    gpick(arg) { S.gItem = arg; save('gItem'); if (S.route !== 'search') location.hash = '#search'; },
    theme(arg) { S.theme = arg; save('theme'); sendTheme(applyTheme(arg)); },
    target(arg) { if (S.targets.includes(arg)) S.targets = S.targets.filter((x) => x !== arg); else if (S.targets.length < MAXT) S.targets = S.targets.concat(arg); save('targets'); send({ cmd: 'sync' }); },
    untarget(arg) { S.targets = S.targets.filter((x) => x !== arg); save('targets'); send({ cmd: 'sync' }); },
    'clear-targets'() { S.targets = []; save('targets'); send({ cmd: 'sync' }); },
    'clear-have'(arg) { const ids = []; (function w(n) { ids.push(n.id); n.children.forEach(w); })(ITEMS[arg].tree); S.have = Object.assign({}, S.have); ids.forEach((i) => delete S.have[i]); save('have'); send({ cmd: 'sync' }); },
    'inv-add'(arg) { if (!S.inv.includes(arg)) S.inv = S.inv.concat(arg); S.invQ = ''; save('inv'); send({ cmd: 'sync' }); },
    'inv-del'(arg) { S.inv = S.inv.filter((x) => x !== arg); save('inv'); send({ cmd: 'sync' }); },
    'inv-clear'() { S.inv = []; save('inv'); send({ cmd: 'sync' }); },
    overlay() { send({ cmd: 'toggleOverlay' }); },
    clickthrough() { send({ cmd: 'toggleClickThrough' }); },
    'gsi-install'() { send({ cmd: 'installGsi' }); },
    'gsi-pick'() { send({ cmd: 'pickDotaFolder' }); },
    'gsi-remove'() { send({ cmd: 'removeGsi' }); },
    'rebuild-icons'() { send({ cmd: 'rebuildIcons' }); },
    upd() { runUpdate(); },
    'upd-cancel'() { if (window.MC_UPDATE) window.MC_UPDATE.cancel(); },
    'reset-all'() { if (!S.resetArm) { S.resetArm = true; return; } Object.keys(localStorage).filter((k) => k.startsWith('mih.')).forEach((k) => localStorage.removeItem(k)); location.reload(); }
  };
  document.addEventListener('click', (e) => {
    const el = e.target.closest('[data-act]'); if (!el) return;
    const fn = ACTIONS[el.dataset.act]; if (!fn) return;
    if (el.tagName === 'A') e.preventDefault();
    if (el.dataset.act !== 'reset-all') S.resetArm = false;
    fn(el.dataset.arg, el); render(true);
  });
  function sendTheme(t) {
    const v = themeVars(t);
    send({ cmd: 'theme', caption: v.caption, text: /^#/.test(v.text) ? v.text : (t.light ? '#1F1D24' : '#F4F2F7'), light: !!t.light });
  }
  function onInput(e) {
    const el = e.target, k = el.getAttribute && el.getAttribute('data-in'); if (!k) return;
    if (k === 'ovOpacity') {
      S.ovOpacity = +el.value; save('ovOpacity');
      const b = document.getElementById('opv'); if (b) b.textContent = S.ovOpacity + '%';
      send({ cmd: 'overlayOpacity', v: S.ovOpacity }); return;
    }
    const typed = el.type === 'text';
    if (typed !== (e.type === 'input')) return;
    switch (k) {
      case 'hero': S.hero = el.value; save('hero'); break;
      case 'autoHero': S.autoHero = el.checked; save('autoHero'); break;
      case 'have': S.have = Object.assign({}, S.have); if (el.checked) S.have[el.dataset.id] = true; else delete S.have[el.dataset.id]; save('have'); send({ cmd: 'sync' }); break;
      case 'q': S.q = el.value; break;
      case 'invQ': S.invQ = el.value; break;
      case 'svQ': S.svQ = el.value; break;
      case 'gq': S.gq = el.value; break;
      case 'gOnly': S.gOnly = el.checked; break;
      default: return;
    }
    render(true);
  }
  document.addEventListener('input', onInput);
  document.addEventListener('change', onInput);
  // the overlay can change targets too: pick up its changes
  window.addEventListener('storage', (e) => {
    if (!e.key || !e.key.startsWith('mih.')) return;
    S.targets = store.get('targets', []).filter((id) => ITEMS[id]); S.have = store.get('have', {}); S.inv = store.get('inv', []);
    if (!typing()) render(true); else renderNav();
  });
  window.addEventListener('hashchange', () => { S.route = (location.hash || '#coach').slice(1); render(false); });

  if (host) {
    host.addEventListener('message', (e) => {
      const m = e.data || {};
      if (m.type === 'gsi') {
        const wasLive = live();
        S.gsi = m.data; S.gsiAt = Date.now();
        // redraw only when something we show changed (gold, hero, items)
        const sig = JSON.stringify([m.data && m.data.player && m.data.player.gold, gsiHero(m.data), Object.keys(gsiItems(m.data)).sort()]);
        if (sig !== S.gsiSig || !wasLive) { S.gsiSig = sig; if (!typing() && S.route !== 'settings') render(true); else renderNav(); }
        if (S.route === 'settings' && !typing()) { const pre = document.querySelector('pre.raw'); if (pre) pre.textContent = JSON.stringify(m.data, null, 1); }
      }
      else if (m.type === 'status') { S.hostInfo = Object.assign({ connected: true }, m.data); render(true); }
      else if (m.type === 'icons') { if (m.v) { window.MC_ICON_V = m.v; store.set('iconV', m.v); } S.icons = m; render(true); }
    });
    send({ cmd: 'hello' });
    sendTheme(THEME[S.theme] || THEME.midway);
    send({ cmd: 'overlayOpacity', v: S.ovOpacity });
  }
  setInterval(() => { if (S.gsiAt && Date.now() - S.gsiAt > 15000 && Date.now() - S.gsiAt < 17000 && !typing()) render(true); }, 2000);
  render(false);
})();
