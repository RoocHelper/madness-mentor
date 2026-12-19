// Updater: game data (items, recipes, hero shop pools) from SteamDatabase/GameTracking-Dota2 on GitHub.
(function () {
  const GH = 'https://raw.githubusercontent.com/SteamDatabase/GameTracking-Dota2/master/';
  const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
  let cancelled = false;
  const check = () => { if (cancelled) throw new Error('Dibatalkan.'); };

  // ---------------- Game data (GitHub) ----------------
  function kv1(text) {
    const toks = []; let i = 0; const n = text.length;
    while (i < n) {
      const c = text[i];
      if (c === ' ' || c === '\t' || c === '\r' || c === '\n' || c === '﻿') { i++; continue; }
      if (c === '/' && text[i + 1] === '/') { const j = text.indexOf('\n', i); i = j < 0 ? n : j; continue; }
      if (c === '{' || c === '}') { toks.push(c); i++; continue; }
      if (c === '"') {
        let j = i + 1, buf = '';
        while (j < n && text[j] !== '"') {
          if (text[j] === '\\' && j + 1 < n) { const x = text[j + 1]; buf += x === 'n' ? '\n' : x === 't' ? '\t' : x; j += 2; } else { buf += text[j]; j++; }
        }
        toks.push({ s: buf }); i = j + 1; continue;
      }
      let j = i; while (j < n && !' \t\r\n{}"'.includes(text[j])) j++;
      toks.push({ s: text.slice(i, j) }); i = j;
    }
    let pos = 0;
    function block() {
      const d = {};
      while (pos < toks.length) {
        const t = toks[pos];
        if (t === '}') { pos++; return d; }
        const key = t.s; pos++;
        if (pos >= toks.length) break;
        const v = toks[pos]; let val;
        if (v === '{') { pos++; val = block(); }
        else { val = v.s; pos++; if (pos < toks.length && typeof toks[pos] === 'object' && toks[pos].s.startsWith('[')) pos++; }
        if (!(key in d)) d[key] = val; else if (typeof d[key] === 'object' && typeof val === 'object') Object.assign(d[key], val);
      }
      return d;
    }
    return block();
  }
  function kv3(text) {
    text = text.replace(/<!--[\s\S]*?-->/g, '').replace(/\/\/[^\n]*/g, '');
    const toks = text.match(/"(?:[^"\\]|\\.)*"|[{}\[\]=,]|[^\s{}\[\]=,"]+/g) || [];
    let pos = 0;
    function val() {
      const t = toks[pos];
      if (t === '{') { pos++; const d = {}; while (toks[pos] !== '}') { const k = toks[pos].replace(/^"|"$/g, ''); pos += 2; d[k] = val(); if (toks[pos] === ',') pos++; } pos++; return d; }
      if (t === '[') { pos++; const a = []; while (toks[pos] !== ']') { a.push(val()); if (toks[pos] === ',') pos++; } pos++; return a; }
      pos++; return t.startsWith('"') ? t.slice(1, -1) : t;
    }
    return val();
  }

  async function gh(path) {
    check();
    const r = await fetch(GH + path, { cache: 'no-store' });
    if (!r.ok) throw new Error('GitHub menjawab ' + r.status + ' untuk ' + path.split('/').pop());
    return r.text();
  }

  async function updateGameData(progress) {
    const cur = window.MC.D;
    const files = {
      pool: 'game/dota/pak01_dir/scripts/dark_carnival_game_mode_item_pool.vdata',
      custom: 'game/dota_addons/dark_carnival/scripts/npc/npc_items_custom.txt',
      relics: 'game/dota_addons/dark_carnival/scripts/npc/npc_items_relics.txt',
      core: 'game/dota/pak01_dir/scripts/npc/items.txt',
      locCore: 'game/dota/pak01_dir/resource/localization/abilities_english.txt',
      locDc: 'game/dota/pak01_dir/resource/localization/dark_carnival_game_mode_english.txt',
      locAddon: 'game/dota_addons/dark_carnival/resource/addon_english.txt',
      ids: 'game/dota/pak01_dir/scripts/npc/npc_ability_ids.txt',
      idsDc: 'game/dota/pak01_dir/scripts/npc/dark_carnival_addon_copy/npc_ability_ids_dark_carnival_addon.txt'
    };
    const raw = {}; const keys = Object.keys(files);
    // text files can move between Dota updates: a missing localization file is skipped, not fatal
    const optional = new Set(['locDc', 'locAddon']);
    for (let i = 0; i < keys.length; i++) {
      progress(`Mengunduh data game ${i + 1}/${keys.length}…`, 0.05 + 0.6 * i / keys.length);
      try { raw[keys[i]] = await gh(files[keys[i]]); } catch (e) { if (!optional.has(keys[i]) || cancelled) throw e; raw[keys[i]] = ''; }
    }
    progress('Mengolah data game…', 0.7);
    await sleep(30);
    const unwrap = (d) => d.DOTAAbilities || d;
    const ITEMS = Object.assign({}, unwrap(kv1(raw.core)), unwrap(kv1(raw.custom)), unwrap(kv1(raw.relics)));
    const loc = {};
    [raw.locCore, raw.locDc, raw.locAddon].filter(Boolean).forEach((t) => { const d = kv1(t); const tk = (d.lang || d).Tokens || {}; Object.keys(tk).forEach((k) => { if (typeof tk[k] === 'string') loc[k.toLowerCase()] = tk[k]; }); });
    const title = (s) => s.split('_').filter(Boolean).map((w) => w[0].toUpperCase() + w.slice(1)).join(' ');
    const nameOf = (it) => loc[('dota_tooltip_ability_' + it).toLowerCase()] || title(it.replace(/^item_(dc_)?/, ''));
    const costOf = (it) => Math.round(+((ITEMS[it] || {}).ItemCost || 0)) || 0;
    function valuesOf(it) {
      const d = ITEMS[it] || {}, out = {};
      const av = d.AbilityValues;
      if (av && typeof av === 'object') Object.keys(av).forEach((k) => { let v = av[k]; if (v && typeof v === 'object') v = v.value || ''; out[k.toLowerCase()] = String(v); });
      const sp = d.AbilitySpecial;
      if (sp && typeof sp === 'object') Object.values(sp).forEach((b) => { if (b && typeof b === 'object') Object.keys(b).forEach((k) => { if (k !== 'var_type' && typeof b[k] === 'string' && !(k.toLowerCase() in out)) out[k.toLowerCase()] = b[k]; }); });
      return out;
    }
    const fmtVal = (v) => v.trim().split(/\s+/).map((x) => { const f = parseFloat(x); return isNaN(f) ? x : String(Math.round(f * 1000) / 1000); }).join('/') || '?';
    function descOf(it) {
      const rawD = loc[('dota_tooltip_ability_' + it + '_description').toLowerCase()] || '';
      if (!rawD) return '';
      const vals = valuesOf(it);
      let s = rawD.replace(/%([A-Za-z0-9_]*)%/g, (m, k) => k === '' ? '%' : (k.toLowerCase() in vals ? fmtVal(vals[k.toLowerCase()]) : '?'));
      s = s.replace(/%%/g, '%').replace(/<h1>(.*?)<\/h1>/gi, '\n$1 — ').replace(/<br\s*\/?>/gi, '\n').replace(/<[^>]+>/g, '').replace(/[ \t]+/g, ' ').replace(/\n\s*\n+/g, '\n').trim();
      return s;
    }
    const recipeBy = {};
    Object.keys(ITEMS).forEach((k) => { const v = ITEMS[k]; if (k.startsWith('item_recipe_') && v && v.ItemResult && !recipeBy[v.ItemResult]) recipeBy[v.ItemResult] = [k, v]; });
    function tree(it, depth, seen) {
      seen = new Set(seen || []); seen.add(it);
      const r = recipeBy[it];
      const node = { id: it, name: nameOf(it), cost: costOf(it), children: [], scroll: 0 };
      if (r && depth < 4) {
        const reqs = r[1].ItemRequirements || {};
        const opts = Object.keys(reqs).sort().map((k) => String(reqs[k]).split(';').map((c) => c.trim().replace('*', '')).filter((c) => c && !c.startsWith('item_recipe_')));
        node.scroll = costOf(r[0]);
        node.alt = opts.slice(1).map((o) => o.map(nameOf));
        (opts[0] || []).forEach((c) => { if (!seen.has(c)) node.children.push(tree(c, depth + 1, seen)); });
        node.total = node.children.reduce((s, c) => s + c.total, 0) + node.scroll;
      } else node.total = node.cost;
      return node;
    }
    const pool = kv3(raw.pool);
    const curHero = {}; cur.heroes.forEach((h) => { curHero[h.id] = h; });
    const heroes = []; const antIds = [], svIds = [];
    Object.keys(pool).forEach((k) => {
      const h = pool[k];
      if (!h || typeof h !== 'object' || !h.m_sHeroName) return;
      const hid = h.m_sHeroName.replace('npc_dota_hero_', '');
      const g = (f) => ((h[f] || {}).m_vecItemNames) || [];
      const ants = g('m_Antiques'), sv = g('m_Souvenirs'), flex = g('m_FlexSouvenirPool'), items = g('m_Items');
      ants.forEach((a) => { if (!antIds.includes(a)) antIds.push(a); });
      sv.concat(flex).forEach((s) => { if (!svIds.includes(s)) svIds.push(s); });
      const old = curHero[hid] || {};
      const NUMS = { dawnbreaker: 135, bex: 150 };
      heroes.push({ id: hid, name: old.name || title(hid), status: (old.status && old.status !== 'soon') ? old.status : 'unlock', num: old.num || NUMS[hid], antiques: ants, souvenirs: sv, flex, items: items.map(nameOf), itemIds: items });
    });
    if (heroes.length < 10 || antIds.length < 5) throw new Error('Format data game berubah — update dibatalkan supaya data lama tetap aman.');
    const antiques = {};
    antIds.forEach((a) => {
      const t = tree(a, 0);
      const old = cur.antiques[a];
      antiques[a] = { id: a, name: nameOf(a), desc: descOf(a) || (old && old.desc) || '', tree: t, total: t.total, scroll: t.scroll, heroes: heroes.filter((h) => h.antiques.includes(a)).map((h) => h.id) };
      if (old && (a === 'item_necronomicon_4' || /devils_will/.test(a))) { antiques[a].total = old.total; antiques[a].tree = old.tree; }
    });
    const souvenirs = {}; svIds.forEach((s) => { souvenirs[s] = { id: s, name: nameOf(s), desc: descOf(s) }; });
    const shop = {};
    heroes.forEach((h) => h.itemIds.forEach((it) => {
      if (shop[it] || antiques[it]) return;
      const t = tree(it, 0);
      shop[it] = { id: it, name: nameOf(it), desc: descOf(it), tree: t, total: t.total, scroll: t.scroll, heroes: heroes.filter((x) => x.itemIds.includes(it)).map((x) => x.id) };
    }));
    const rev = {};
    (function walkAll() { Object.keys(antiques).forEach((a) => { (function w(n) { n.children.forEach((c) => { (rev[c.name] = rev[c.name] || new Set()).add(a); w(c); }); })(antiques[a].tree); }); })();
    const reverse = {}; Object.keys(rev).sort().forEach((k) => { reverse[k] = [...rev[k]].sort(); });
    const ids = {};
    [raw.ids, raw.idsDc].forEach((t) => { (function c(d) { Object.keys(d).forEach((k) => { const v = d[k]; if (v && typeof v === 'object') c(v); else if (/^\d+$/.test(v) && !(k in ids)) ids[k] = +v; }); })(kv1(t)); });
    const abil = {}, itemIds = {}, items = {};
    const prefixes = heroes.map((h) => h.id + '_');
    Object.keys(ids).forEach((nm) => {
      const id = ids[nm];
      if (!nm.startsWith('item_') && prefixes.some((p) => nm.startsWith(p)) && !nm.includes('special_bonus')) { const lab = loc[('dota_tooltip_ability_' + nm).toLowerCase()]; if (lab) abil[id] = [nm, lab]; }
      if (nm.startsWith('item_') && !nm.startsWith('item_recipe') && !nm.includes('affix') && !(nm.includes('dark_carnival_') && !nm.includes('relic'))) { itemIds[id] = nm; items[nm] = [nameOf(nm), costOf(nm)]; }
    });
    const textures = {};
    Object.keys(items).forEach((it) => { const t = (ITEMS[it] || {}).AbilityTextureName; if (t) textures[it] = t; });
    const data = { source: cur.source, version: new Date().toISOString(), heroes, antiques, shop, souvenirs, reverse, abil, itemIds, items };
    window.MC.store.set('dataOverride', data);
    progress('Data game diperbarui.', 1);
    return { heroes: heroes.length, antiques: Object.keys(antiques).length, souvenirs: Object.keys(souvenirs).length, textures };
  }

  window.MC_UPDATE = {
    cancel() { cancelled = true; },
    async run(progress) {
      cancelled = false;
      return { data: await updateGameData(progress) };
    }
  };
})();
