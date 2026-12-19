// Madness Mentor — bridge to the coach engine (C#) + answer renderer. Used by the main window, overlay and calibration.
(function () {
  const host = (window.chrome && window.chrome.webview) || null;
  const pending = {};
  let seq = 0;
  const listeners = { state: [], answer: [], tab: [] };

  function call(fn, ...args) {
    if (!host) return Promise.resolve(null);
    const id = ++seq;
    return new Promise((resolve) => {
      pending[id] = resolve;
      host.postMessage({ cmd: 'coach', fn, args, id });
      setTimeout(() => { if (pending[id]) { delete pending[id]; resolve(null); } }, 120000);
    });
  }

  if (host) host.addEventListener('message', (e) => {
    const m = e.data || {};
    if (m.type === 'coachReply') { const r = pending[m.id]; if (r) { delete pending[m.id]; r(m.result); } }
    else if (m.type === 'coachState') { const d = m.data || {}; if (window.MMLang && d.lang) MMLang.sync(d.lang); listeners.state.forEach((f) => f(d)); }
    else if (m.type === 'coachAnswer') listeners.answer.forEach((f) => f(m.text || '', !!m.error, !!m.busy));
    else if (m.type === 'coachTab') listeners.tab.forEach((f) => f());
  });

  const esc = (s) => String(s == null ? '' : s).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

  // AI answer → HTML: line 1 highlighted, ⚠ as warning, • as bullet, BELI/AMBIL bold.
  function renderAnswer(text) {
    const out = [];
    let first = true;
    String(text || '').replace(/\*\*/g, '').split(/\r?\n/).forEach((raw) => {
      const l = raw.replace(/^#{1,6}\s*/, '').trimEnd();
      if (!l.trim()) return;
      if (first) { out.push(`<div class="ahead">${esc(l)}</div>`); first = false; return; }
      if (/^\s*⚠/.test(l)) out.push(`<div class="awarn">${esc(l)}</div>`);
      else if (/^\s*([•\-*]|\d+\.)\s+/.test(l)) out.push(`<div class="ali">${esc(l.replace(/^\s*([•\-*]|\d+\.)\s+/, ''))}</div>`);
      else if (/^(BELI|AMBIL)\b/i.test(l)) out.push(`<div class="aline2">${esc(l)}</div>`);
      else out.push(`<div>${esc(l)}</div>`);
    });
    return out.join('');
  }

  window.MM = {
    host, call, esc, renderAnswer,
    onState(f) { listeners.state.push(f); },
    onAnswer(f) { listeners.answer.push(f); },
    onTab(f) { listeners.tab.push(f); }
  };
})();
