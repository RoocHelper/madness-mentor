// Madness Item Helper — shared helpers (main window + overlay)
(function () {
  const esc = (s) => String(s == null ? '' : s).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const ini = (n) => String(n || '?').replace(/[^A-Za-z0-9 ]/g, ' ').split(' ').filter(Boolean).map((w) => w[0]).join('').slice(0, 2).toUpperCase() || '?';
  const svg = (d, color, size) => `<svg width="${size || 18}" height="${size || 18}" viewBox="0 0 24 24" fill="none" stroke="${color || '#E3A949'}" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${d}"></path></svg>`;
  const fmt = (n) => Number(n || 0).toLocaleString((window.MMLang && MMLang.get() === 'en' ? 'en-US' : 'id-ID'));
  const store = {
    get(k, d) { try { const v = localStorage.getItem('mih.' + k); return v == null ? d : JSON.parse(v); } catch (e) { return d; } },
    set(k, v) { try { localStorage.setItem('mih.' + k, JSON.stringify(v)); } catch (e) { /* ignore */ } }
  };

  // newer game data downloaded with "Update data" replaces the built-in copy
  let D = window.MC_DATA;
  const ov = store.get('dataOverride', null);
  if (ov && ov.version && ov.heroes && ov.shop && Date.parse(ov.version) > (Date.parse(D.version) || 0)) D = ov;

  // semua hero di pool sudah rilis: status lama 'soon' dianggap 'unlock'
  D.heroes.forEach((h) => { if (h.status === 'soon') h.status = 'unlock'; });
  const HERO = {}; D.heroes.forEach((h) => { HERO[h.id] = h; });
  const ITEMS = {};
  Object.values(D.shop || {}).forEach((x) => { ITEMS[x.id] = Object.assign({ kind: 'shop' }, x); });
  Object.values(D.antiques).forEach((x) => { ITEMS[x.id] = Object.assign({ kind: 'antique' }, x); });
  const itemName = (id) => (ITEMS[id] && ITEMS[id].name) || ((D.items || {})[id] || [])[0] || id.replace(/^item_(dc_)?/, '').split('_').map((w) => w ? w[0].toUpperCase() + w.slice(1) : '').join(' ');
  const itemCost = (id) => ((D.items || {})[id] || [])[1] || 0;

  // icon slot: initials underneath, real icon (extracted from the player's Dota files by the app) on top
  const ph = (cls, name, key) => {
    const v = window.MC_ICON_V;
    const img = v && key ? `<img src="https://icons.midway/${key}.png?v=${encodeURIComponent(v)}" alt="" loading="lazy" onerror="this.remove()">` : '';
    return `<span class="ph ${cls}" aria-hidden="true"><b>${esc(ini(name))}</b>${img}</span>`;
  };
  window.MC_ICON_V = store.get('iconV', null);

  // souvenirs: the ones that appear for only one hero are that hero's special souvenirs
  const SV_COUNT = {};
  D.heroes.forEach((h) => new Set((h.souvenirs || []).concat(h.flex || [])).forEach((x) => { SV_COUNT[x] = (SV_COUNT[x] || 0) + 1; }));
  function heroSouvenirs(heroId) {
    const h = HERO[heroId]; if (!h) return { special: [], main: [], flex: [] };
    const get = (id) => D.souvenirs[id];
    return {
      special: (h.souvenirs || []).filter((x) => SV_COUNT[x] === 1).map(get).filter(Boolean),
      main: (h.souvenirs || []).filter((x) => SV_COUNT[x] !== 1).map(get).filter(Boolean),
      flex: (h.flex || []).filter((x) => SV_COUNT[x] !== 1).map(get).filter(Boolean)
    };
  }

  // everything a hero can buy/build in the Midway shop
  function pool(heroId) {
    const h = HERO[heroId]; if (!h) return [];
    return (h.itemIds || []).concat(h.antiques || []).map((id) => ITEMS[id]).filter(Boolean);
  }

  // gold still needed for a recipe tree. `have` maps item id → how many you own; each owned copy is used once
  // (one Blade of Alacrity can't fill both Dragon Lance and Specialist's Array).
  function remaining(node, have) {
    const avail = {}; Object.keys(have || {}).forEach((k) => { avail[k] = +have[k] || 0; });
    return (function rem(n) {
      if (avail[n.id] > 0) { avail[n.id]--; return 0; }
      if (n.children && n.children.length) return (n.scroll || 0) + n.children.reduce((t, c) => t + rem(c), 0);
      return n.total || n.cost || 0;
    })(node);
  }
  const leaves = (n, out) => { out = out || []; if (!n.children || !n.children.length) out.push(n); else n.children.forEach((c) => leaves(c, out)); return out; };
  const ownedOrBuilt = (n, have) => !!have[n.id] || (n.children && n.children.length > 0 && n.children.every((c) => ownedOrBuilt(c, have)));
  function progress(id, have) {
    const it = ITEMS[id]; if (!it) return null;
    const parts = it.tree.children;
    const got = parts.filter((p) => ownedOrBuilt(p, have)).length;
    return { it, parts, got, total: parts.length, left: remaining(it.tree, have), done: !!have[id] };
  }

  // which pool items use `itemId` somewhere in their recipe → [{target, via:[intermediate names], left}]
  function upgradesOf(itemId, heroId, have) {
    const out = [];
    pool(heroId).forEach((P) => {
      if (P.id === itemId) return;
      let via = null;
      (function walk(n, path) {
        if (via) return;
        n.children.forEach((c) => { if (via) return; if (c.id === itemId) via = path.slice(); else walk(c, path.concat(c.name)); });
      })(P.tree, []);
      if (via) out.push({ target: P, via, left: remaining(P.tree, have) });
    });
    return out.sort((a, b) => a.left - b.left);
  }


  // ---------- whole-mode catalog: every shop item of every hero, every antique, and all their components ----------
  const ALL = {};      // id -> recipe node (the version with its components)
  const WHERE = {};    // id -> Set of hero ids that can get it (in their pool, or as a component of something in it)
  const walkAll = (n, fn) => { fn(n); (n.children || []).forEach((c) => walkAll(c, fn)); };
  Object.values(ITEMS).forEach((it) => walkAll(it.tree, (n) => { const cur = ALL[n.id]; if (!cur || (!(cur.children && cur.children.length) && n.children && n.children.length)) ALL[n.id] = ITEMS[n.id] ? ITEMS[n.id].tree : n; }));
  D.heroes.forEach((h) => pool(h.id).forEach((P) => walkAll(P.tree, (n) => { (WHERE[n.id] = WHERE[n.id] || new Set()).add(h.id); })));
  const kindOf = (id) => (ITEMS[id] ? ITEMS[id].kind : 'part');
  const availFor = (id, heroId) => !!(WHERE[id] && WHERE[id].has(heroId));
  const heroesFor = (id) => [...(WHERE[id] || [])].map((h) => HERO[h]).filter(Boolean).sort((a, b) => a.name.localeCompare(b.name));
  // every catalog item whose name matches, items this hero can get first
  function searchAll(q, heroId) {
    q = String(q || '').trim().toLowerCase();
    const rank = { shop: 0, antique: 1, part: 2 };
    return Object.values(ALL).filter((n) => !q || n.name.toLowerCase().includes(q)).sort((a, b) =>
      (heroId ? availFor(b.id, heroId) - availFor(a.id, heroId) : 0) || (q ? (b.name.toLowerCase().startsWith(q) - a.name.toLowerCase().startsWith(q)) : 0) ||
      (rank[kindOf(a.id)] - rank[kindOf(b.id)]) || a.name.localeCompare(b.name));
  }
  // every shop item / antique (any hero) that uses `itemId`; ok = this hero can get the result
  function usedInAll(itemId, heroId, have) {
    const out = [];
    Object.values(ITEMS).forEach((P) => {
      if (P.id === itemId) return;
      let found = false;
      walkAll(P.tree, (n) => { if (n !== P.tree && n.id === itemId) found = true; });
      if (found) out.push({ target: P, ok: !!heroId && pool(heroId).some((x) => x.id === P.id), left: remaining(P.tree, have) });
    });
    return out.sort((a, b) => (b.ok - a.ok) || a.left - b.left);
  }

  // ---------- themes ----------
  const DARK = { gold: '#F0B232', goldbg: 'rgba(240,178,50,.14)', teal: '#3BA55D', tealbg: 'rgba(59,165,93,.14)', tealline: 'rgba(59,165,93,.42)', tealtext: '#BDE8CB',
    warn: '#ED8A4C', warnbg: 'rgba(237,138,76,.12)', warnline: 'rgba(237,138,76,.42)', warntext: '#F7D3BC', ink: '#1A1408' };
  const LIGHT = { gold: '#A86A00', goldbg: 'rgba(240,178,50,.2)', teal: '#1F8B4C', tealbg: 'rgba(35,165,90,.12)', tealline: 'rgba(35,165,90,.38)', tealtext: '#155D33',
    warn: '#C2410C', warnbg: 'rgba(234,88,12,.08)', warnline: 'rgba(234,88,12,.35)', warntext: '#7C2D12', ink: '#1A1408' };
  const GLASS_DARK = { side: 'rgba(0,0,0,.26)', panel: 'rgba(0,0,0,.24)', panel2: 'rgba(0,0,0,.28)', line: 'rgba(255,255,255,.09)', line2: 'rgba(255,255,255,.16)',
    hover: 'rgba(255,255,255,.07)', sel: 'rgba(255,255,255,.13)', hl: 'rgba(255,255,255,.3)', ph1: 'rgba(255,255,255,.07)', ph2: 'rgba(255,255,255,.03)', deep: 'rgba(0,0,0,.5)', well: 'rgba(0,0,0,.3)',
    text: '#F4F2F7', muted: 'rgba(244,242,247,.74)', dim: 'rgba(244,242,247,.56)', sub: 'rgba(244,242,247,.88)', gold: '#FFD27A', teal: '#7BE3A8', tealtext: '#D5F5E3' };
  const GLASS_LIGHT = { side: 'rgba(255,255,255,.35)', panel: 'rgba(255,255,255,.55)', panel2: 'rgba(255,255,255,.78)', line: 'rgba(0,0,0,.08)', line2: 'rgba(0,0,0,.15)',
    hover: 'rgba(0,0,0,.05)', sel: 'rgba(0,0,0,.08)', hl: 'rgba(0,0,0,.28)', ph1: 'rgba(0,0,0,.06)', ph2: 'rgba(0,0,0,.03)', deep: '#2B2D31', well: 'rgba(255,255,255,.62)',
    text: '#1F1D24', muted: '#4E4A57', dim: '#6E6A78', sub: '#2E2B35', accink: '#FFFFFF' };
  const solid = (o) => o;
  const THEMES = [
    { id: 'midway', name: 'Midway', group: 'base', caption: '#241E2B', vars: { bg: '#2E2639', side: '#241E2B', panel: '#352B42', panel2: '#2A2232', line: '#4A3F52', line2: '#6B5D48',
      text: '#ECE3D2', muted: '#CBBFA8', dim: '#9A8E7B', sub: '#DCCFB6', hover: '#3B3244', sel: '#463A52', hl: '#A8977A', ph1: '#3A3046', ph2: '#30283A', deep: '#17131B', well: '#1F1A25',
      acc: '#D9A441', acc2: '#E8B85A', accbg: 'rgba(217,164,65,.18)', accink: '#24190A', gold: '#F5C542', goldbg: 'rgba(245,197,66,.10)', teal: '#5FAE6B', tealbg: 'rgba(95,174,107,.14)', tealline: 'rgba(95,174,107,.45)', tealtext: '#CFE9D2',
      warn: '#E0703F', warnbg: 'rgba(224,112,63,.12)', warnline: 'rgba(224,112,63,.45)', warntext: '#F5D2BF' } },
    { id: 'soft', name: 'Lembut', group: 'base', caption: '#1E1F22', vars: solid({ bg: '#313338', side: '#2B2D31', panel: '#2B2D31', panel2: '#232428', line: '#3A3C42', line2: '#474950',
      text: '#DBDEE1', muted: '#B5BAC1', dim: '#949BA4', sub: '#C9CDD2', hover: '#35373C', sel: '#404249', hl: '#5C5F66', ph1: '#2E3035', ph2: '#292B2F', deep: '#1E1F22', well: '#1E1F22',
      acc: '#5865F2', acc2: '#6D78F4', accbg: 'rgba(88,101,242,.2)', accink: '#FFFFFF' }) },
    { id: 'darker', name: 'Lebih gelap', group: 'base', caption: '#121214', vars: { bg: '#1A1B1E', side: '#121214', panel: '#1F2023', panel2: '#17181A', line: '#2A2B2F', line2: '#36373C',
      text: '#DBDEE1', muted: '#B0B4BB', dim: '#8E939B', sub: '#C9CDD2', hover: '#232428', sel: '#2C2D31', hl: '#4A4B50', ph1: '#222326', ph2: '#1D1E21', deep: '#0E0F10', well: '#111214',
      acc: '#5865F2', acc2: '#6D78F4', accbg: 'rgba(88,101,242,.2)', accink: '#FFFFFF' } },
    { id: 'black', name: 'Hitam', group: 'base', caption: '#000000', vars: { bg: '#000000', side: '#000000', panel: '#0E0E10', panel2: '#141416', line: '#1F1F22', line2: '#2A2A2E',
      text: '#E3E5E8', muted: '#AEB2B8', dim: '#82868D', sub: '#CDD0D4', hover: '#151517', sel: '#1E1E21', hl: '#3A3A3F', ph1: '#141416', ph2: '#101012', deep: '#000000', well: '#070708',
      acc: '#5865F2', acc2: '#6D78F4', accbg: 'rgba(88,101,242,.22)', accink: '#FFFFFF' } },
    { id: 'light', name: 'Terang', group: 'base', light: true, caption: '#E3E5E8', vars: { bg: '#FFFFFF', side: '#F2F3F5', panel: '#F2F3F5', panel2: '#FFFFFF', line: '#E3E5E8', line2: '#D4D7DC',
      text: '#060607', muted: '#4E5058', dim: '#6D6F78', sub: '#313338', hover: '#E8EAED', sel: '#DCDFE3', hl: '#B5BAC1', ph1: '#E3E5E8', ph2: '#DADDE1', deep: '#2B2D31', well: '#EBEDEF',
      acc: '#5865F2', acc2: '#4752C4', accbg: 'rgba(88,101,242,.12)', accink: '#FFFFFF' } },
    { id: 'carnival', name: 'Karnaval', group: 'base', caption: '#121019', vars: { bg: '#121019', side: '#19161F', panel: '#1F1B28', panel2: '#19161F', line: '#2E2939', line2: '#3A3448',
      text: '#ECE8F2', muted: '#A8A1B6', dim: '#8E879C', sub: '#C9C2D6', hover: '#221E2B', sel: '#2A2436', hl: '#57506A', ph1: '#241F2E', ph2: '#201B29', deep: '#0C0A11', well: '#0E0C14',
      acc: '#E3A949', acc2: '#F2C477', accbg: '#2E2616', accink: '#1A1408', gold: '#E3A949', goldbg: '#2E2616', teal: '#4BB3A4', tealbg: '#1A2A28', tealline: '#2F5550', tealtext: '#CDEBE6' } },
    // colour themes: a gradient behind see-through panels
    { id: 'dusk', name: 'Senja', group: 'color', grad: 'linear-gradient(135deg,#5B2A86 0%,#A63F7A 52%,#D9822B 100%)', caption: '#5B2A86', vars: { bg: '#7A3378', acc: '#FFB86B', acc2: '#FFCB91', accbg: 'rgba(255,184,107,.2)', accink: '#2A1405' } },
    { id: 'ocean', name: 'Lautan', group: 'color', grad: 'linear-gradient(160deg,#0B2A4A 0%,#145A75 55%,#1E8C84 100%)', caption: '#0B2A4A', vars: { bg: '#12445F', acc: '#5ED3C5', acc2: '#86E0D5', accbg: 'rgba(94,211,197,.2)', accink: '#062522' } },
    { id: 'forest', name: 'Hutan', group: 'color', grad: 'linear-gradient(160deg,#10261C 0%,#23452F 55%,#5A6B2E 100%)', caption: '#10261C', vars: { bg: '#1D3A28', acc: '#A3D977', acc2: '#BCE59A', accbg: 'rgba(163,217,119,.2)', accink: '#13240A' } },
    { id: 'ember', name: 'Bara', group: 'color', grad: 'linear-gradient(150deg,#5A1010 0%,#220707 58%,#050101 100%)', caption: '#3A0B0B', vars: { bg: '#2A0808', acc: '#FF7A6B', acc2: '#FF9C90', accbg: 'rgba(255,122,107,.2)', accink: '#2A0505' } },
    { id: 'midnight', name: 'Tengah malam', group: 'color', grad: 'linear-gradient(160deg,#16123A 0%,#2B2470 55%,#0E0B26 100%)', caption: '#16123A', vars: { bg: '#1E1950', acc: '#9A97FF', acc2: '#B5B3FF', accbg: 'rgba(154,151,255,.2)', accink: '#0E0B26' } },
    { id: 'rose', name: 'Mawar', group: 'color', grad: 'linear-gradient(150deg,#4A1F3C 0%,#7D2F57 55%,#B05A7A 100%)', caption: '#4A1F3C', vars: { bg: '#64284C', acc: '#FFA6CB', acc2: '#FFC2DC', accbg: 'rgba(255,166,203,.2)', accink: '#3A1029' } },
    { id: 'aurora', name: 'Aurora', group: 'color', grad: 'linear-gradient(140deg,#0B4F55 0%,#2D2A6E 55%,#6A2368 100%)', caption: '#0B4F55', vars: { bg: '#23395F', acc: '#6EF0D2', acc2: '#98F5E0', accbg: 'rgba(110,240,210,.18)', accink: '#06302A' } },
    { id: 'coffee', name: 'Kopi', group: 'color', grad: 'linear-gradient(160deg,#2A1C14 0%,#4A3222 55%,#6E4E2E 100%)', caption: '#2A1C14', vars: { bg: '#3C2A1D', acc: '#E8B77A', acc2: '#F0CB9C', accbg: 'rgba(232,183,122,.2)', accink: '#2A1A0C' } },
    { id: 'bigtop', name: 'Tenda emas', group: 'color', grad: 'linear-gradient(150deg,#2A1F48 0%,#4A2C5C 50%,#8A5A24 100%)', caption: '#2A1F48', vars: { bg: '#3B2A5C', acc: '#F2C477', acc2: '#F7D79F', accbg: 'rgba(242,196,119,.2)', accink: '#1A1408' } },
    { id: 'peach', name: 'Pagi', group: 'color', light: true, grad: 'linear-gradient(160deg,#FCE3D2 0%,#F8EDC5 100%)', caption: '#FCE3D2', vars: { bg: '#FAE8CC', acc: '#D9622B', acc2: '#BF5320', accbg: 'rgba(217,98,43,.14)' } },
    { id: 'lavender', name: 'Lavender', group: 'color', light: true, grad: 'linear-gradient(160deg,#DCD6F7 0%,#C9E4F5 100%)', caption: '#DCD6F7', vars: { bg: '#D2DDF6', acc: '#6A4FD8', acc2: '#5A40C2', accbg: 'rgba(106,79,216,.14)' } },
    { id: 'mint', name: 'Mint', group: 'color', light: true, grad: 'linear-gradient(160deg,#D4F1E4 0%,#E9F7D9 100%)', caption: '#D4F1E4', vars: { bg: '#DEF4DE', acc: '#1F8F6A', acc2: '#18785A', accbg: 'rgba(31,143,106,.14)' } }
  ];
  const THEME = {}; THEMES.forEach((t) => { THEME[t.id] = t; });
  function themeVars(t) {
    const base = t.light ? LIGHT : DARK;
    const glass = t.grad ? (t.light ? GLASS_LIGHT : GLASS_DARK) : {};
    return Object.assign({}, base, glass, t.vars, { bgimg: t.grad || 'none', solid: t.vars.bg, caption: t.caption });
  }
  function applyTheme(id) {
    const t = THEME[id] || THEME.midway;
    const v = themeVars(t); const r = document.documentElement;
    Object.keys(v).forEach((k) => r.style.setProperty('--' + k, v[k]));
    r.style.colorScheme = t.light ? 'light' : 'dark';
    r.dataset.theme = t.id;
    return t;
  }
  applyTheme(store.get('theme', 'midway'));

  // GSI → owned item ids with counts (inventory, backpack, stash)
  function gsiItems(g) {
    const out = {};
    const items = g && g.items;
    if (items && typeof items === 'object') Object.keys(items).forEach((k) => { const it = items[k]; if (it && it.name && it.name !== 'empty') out[it.name] = (out[it.name] || 0) + 1; });
    return out;
  }
  // combine sources without double counting: GSI counts, items added by hand, components ticked in a tree
  function ownedMap(gsiCounts, ticked, manual) {
    const o = {};
    Object.keys(ticked || {}).forEach((k) => { if (ticked[k]) o[k] = 1; });
    (manual || []).forEach((k) => { o[k] = Math.max(o[k] || 0, 1); });
    Object.keys(gsiCounts || {}).forEach((k) => { o[k] = Math.max(o[k] || 0, gsiCounts[k]); });
    return o;
  }
  const gsiHero = (g) => (g && g.hero && g.hero.name ? g.hero.name.replace('npc_dota_hero_', '') : null);

  const host = (window.chrome && window.chrome.webview) || null;
  const send = (msg) => { if (host) host.postMessage(msg); };
  window.MC = { ALL, WHERE, kindOf, availFor, heroesFor, searchAll, usedInAll, THEMES, THEME, themeVars, applyTheme, D, heroSouvenirs, esc, ini, svg, fmt, store, HERO, ITEMS, itemName, itemCost, ph, pool, remaining, leaves, progress, upgradesOf, gsiItems, ownedMap, gsiHero, ownedOrBuilt, host, send };
})();
