(function () {
    const ready = f => document.readyState === 'loading' ? document.addEventListener('DOMContentLoaded', f) : f();
    const lg = new Image(); lg.onload = () => document.documentElement.classList.add('has-logo'); lg.src = 'imagens/logo.png';
    ready(() => {
        const p = document.getElementById('previewImg'), i = document.getElementById('inputImagem');
        if (/identificar\.html/.test(location.pathname) && p && i) {
            const b = document.createElement('button'); b.type = 'button'; b.className = 'btn-outline btn-trocar'; b.style.cssText = 'display:none;margin-top:10px;width:100%'; b.textContent = 'Trocar foto'; p.after(b); b.onclick = () => i.click();
            const zn = document.getElementById('uploadZone'); const t = () => { const h = !!p.getAttribute('src'); b.style.display = h ? 'block' : 'none'; if (zn) zn.style.display = h ? 'none' : ''; }; new MutationObserver(t).observe(p, { attributes: true, attributeFilter: ['src'] }); t();
        }
        const bar = document.querySelector('.filter-bar');
        if (bar) { const w = () => bar.querySelectorAll(':scope>label').forEach(l => { const c = l.nextElementSibling; if (!c) return; const d = document.createElement('div'); d.className = 'fb-item'; l.before(d); d.append(l, c); }); w(); new MutationObserver(w).observe(bar, { childList: true }); }
        const g = document.getElementById('grid');
        if (g && typeof Auth !== 'undefined') {
            let at = null;
            const fix = () => { if (!at) return; const L = window._listaAtual || []; g.querySelectorAll('.h-card').forEach((c, k) => { const h = L[k], b = c.querySelector('.btn-card.primary'), d = h && at[h.id]; if (d && b) { b.textContent = 'Tratamento'; b.onclick = e => { e.stopPropagation(); location.href = 'tratamento.html?diagnosticoId=' + d }; } }); };
            const load = () => Auth.fetchAuth('/api/hortalicas/tratamentos-ativos').then(r => r.ok ? r.json() : []).catch(() => []).then(l => { at = Object.fromEntries(l.map(x => [x.hortalicaId, x.diagnosticoId])); fix(); });
            new MutationObserver(fix).observe(g, { childList: true }); load();
            window.addEventListener('pageshow', e => { if (e.persisted) load() });
        }
    });
})();