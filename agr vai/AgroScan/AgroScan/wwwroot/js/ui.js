// ui.js — feedback global: toasts (substitui alert nativo), rótulos acessíveis, aviso de rede.
(function () {
  function box() { let b = document.getElementById('toasts'); if (!b) { b = document.createElement('div'); b.id = 'toasts'; b.setAttribute('aria-live', 'polite'); document.body.appendChild(b); } return b; }
  function toast(msg, tipo) {
    const t = document.createElement('div'); t.className = 'toast toast-' + (tipo || 'info'); t.setAttribute('role', tipo === 'erro' ? 'alert' : 'status');
    t.textContent = msg;
    box().appendChild(t); setTimeout(() => { t.classList.add('out'); setTimeout(() => t.remove(), 250); }, tipo === 'erro' ? 6000 : 3500);
  }
  async function busy(btn, fn, txt) {
    if (!btn || btn.disabled) return; const h = btn.innerHTML; btn.disabled = true; if (txt) btn.textContent = txt;
    try { return await fn(); } finally { btn.disabled = false; btn.innerHTML = h; }
  }
  window.UI = { toast, busy };
  window.alert = m => { m = String(m); toast(m.replace(/^Erro:\s*/i, ''), /erro|falha|não foi|inválid|muito/i.test(m) ? 'erro' : 'info'); };
  window.addEventListener('offline', () => toast('Você está sem conexão com a internet.', 'aviso'));
  window.addEventListener('online', () => toast('Conexão restabelecida.', 'ok'));
  document.addEventListener('DOMContentLoaded', () => {
    let n = 0;
    document.querySelectorAll('label:not([for])').forEach(l => {
      const f = l.closest('.field, .modal-item, .modal-block'); const i = f && f.querySelector('input,select,textarea');
      if (i) { if (!i.id) i.id = 'auto_f' + (++n); l.htmlFor = i.id; }
    });
    document.querySelectorAll('.icon-btn[title]:not([aria-label])').forEach(b => b.setAttribute('aria-label', b.title));
  });
})();
var l = document.createElement('link'); l.rel = 'stylesheet'; l.href = 'css/mobile.css'; document.head.appendChild(l); var s = document.createElement('script'); s.src = 'js/mobile.js'; document.head.appendChild(s);
if (!document.querySelector('script[src$="prompt-modal.js"]')) { var pm = document.createElement('script'); pm.src = 'js/prompt-modal.js'; document.head.appendChild(pm); }