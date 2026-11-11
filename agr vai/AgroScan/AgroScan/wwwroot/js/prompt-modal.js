// prompt-modal.js — UI.ask(): substitui window.prompt por modal estilizado (usa os tokens do sistema).
(function () {
    const css = `
      .pm-b.d{background:var(--destructive,#c05040);color:#fff}
  .pm-ov{position:fixed;inset:0;z-index:3000;display:flex;align-items:center;justify-content:center;padding:20px;background:rgba(0,0,0,.6);backdrop-filter:blur(3px);opacity:0;transition:opacity .18s}
  .pm-ov.on{opacity:1}
  .pm-box{width:min(400px,100%);background:var(--card,#111);color:var(--foreground,#e8e8e8);border:1px solid var(--border,rgba(255,255,255,.1));border-radius:16px;padding:24px 22px 20px;box-shadow:0 24px 48px -12px rgba(0,0,0,.5);transform:translateY(10px) scale(.97);transition:transform .2s;font-family:'DM Sans',sans-serif}
  .pm-ov.on .pm-box{transform:none}
  .pm-t{font-size:18px;font-weight:700;margin:0 0 4px}
  .pm-d{font-size:15px;color:var(--muted-fg,#9a9a9a);line-height:1.5;margin:0 0 16px}
  .pm-in{width:100%;height:48px;padding:0 14px;border-radius:10px;background:var(--muted,#1a1a1a);border:1px solid var(--input,rgba(255,255,255,.1));color:var(--foreground,#e8e8e8);font:inherit;font-size:16px;outline:none}
  .pm-in:focus{border-color:var(--ring,#4a7a58);box-shadow:0 0 0 3px color-mix(in oklch,var(--ring,#4a7a58) 20%,transparent)}
  .pm-in.bad{border-color:var(--destructive,#c05040)}
  .pm-err{min-height:18px;margin:6px 0 0;font-size:14px;color:var(--destructive,#c05040)}
  .pm-act{display:flex;gap:10px;margin-top:12px}
  .pm-b{flex:1;height:46px;border-radius:10px;border:0;font:inherit;font-size:15.5px;font-weight:700;cursor:pointer}
  .pm-b.g{background:var(--muted,#1a1a1a);color:var(--foreground,#e8e8e8)}
  .pm-b.p{background:var(--primary,#4a7a58);color:var(--primary-fg,#e8e8e8)}
  .pm-b:active{transform:scale(.97)}
  @media(max-width:700px){.pm-ov{align-items:flex-end;padding:0}.pm-box{width:100%;border-radius:18px 18px 0 0;padding-bottom:calc(20px + env(safe-area-inset-bottom))}}
  @media(prefers-reduced-motion:reduce){.pm-ov,.pm-box{transition:none}}`;
    const st = document.createElement('style'); st.textContent = css; document.head.appendChild(st);

    // Retorna Promise: string (confirmou; pode ser '' se opcional) ou null (cancelou).
    function ask(o) {
        o = o || {};
        return new Promise(resolve => {
            const ov = document.createElement('div'); ov.className = 'pm-ov';
            ov.innerHTML = `<div class="pm-box" role="dialog" aria-modal="true" aria-labelledby="pmT">
        <h2 class="pm-t" id="pmT"></h2><p class="pm-d"></p>
        <input class="pm-in" id="pmIn" autocomplete="off"><p class="pm-err" role="alert"></p>
        <div class="pm-act"><button type="button" class="pm-b g"></button><button type="button" class="pm-b p"></button></div></div>`;
            const $ = s => ov.querySelector(s);
            $('.pm-t').textContent = o.title || '';
            $('.pm-d').textContent = o.description || '';
            const inp = $('.pm-in');
            inp.type = o.type || 'text'; inp.placeholder = o.placeholder || '';
            if (o.inputmode) inp.inputMode = o.inputmode;
            if (o.enterkeyhint) inp.setAttribute('enterkeyhint', o.enterkeyhint);
            inp.setAttribute('aria-label', o.label || o.title || '');
            const [bc, bo] = ov.querySelectorAll('.pm-b');
            bc.textContent = o.cancelText || 'Cancelar'; bo.textContent = o.confirmText || 'OK';
            if (o.mask) inp.addEventListener('input', () => { inp.value = o.mask(inp.value); });
            inp.addEventListener('input', () => { inp.classList.remove('bad'); $('.pm-err').textContent = ''; });

            function close(v) {
                document.removeEventListener('keydown', key);
                ov.classList.remove('on'); setTimeout(() => ov.remove(), 180); resolve(v);
            }
            function ok() {
                const v = inp.value.trim();
                const msg = o.validate ? o.validate(v) : '';
                if (msg) { inp.classList.add('bad'); $('.pm-err').textContent = msg; inp.focus(); return; }
                close(v);
            }
            function key(e) { if (e.key === 'Escape') close(null); else if (e.key === 'Enter') { e.preventDefault(); ok(); } }
            bc.onclick = () => close(null); bo.onclick = ok;
            ov.addEventListener('click', e => { if (e.target === ov) close(null); });
            document.addEventListener('keydown', key);
            document.body.appendChild(ov);
            requestAnimationFrame(() => { ov.classList.add('on'); inp.focus(); });
        });
    }
    // Retorna Promise<boolean>. o.danger = botão vermelho.
    function confirmDlg(o) {
        o = o || {};
        return new Promise(resolve => {
            const ov = document.createElement('div'); ov.className = 'pm-ov';
            ov.innerHTML = `<div class="pm-box" role="alertdialog" aria-modal="true" aria-labelledby="pmT">
        <h2 class="pm-t" id="pmT"></h2><p class="pm-d" style="margin-bottom:8px"></p>
        <div class="pm-act"><button type="button" class="pm-b g"></button><button type="button" class="pm-b ${o.danger ? 'd' : 'p'}"></button></div></div>`;
            ov.querySelector('.pm-t').textContent = o.title || 'Confirmar';
            ov.querySelector('.pm-d').textContent = o.description || '';
            const [bc, bo] = ov.querySelectorAll('.pm-b');
            bc.textContent = o.cancelText || 'Cancelar'; bo.textContent = o.confirmText || 'Confirmar';
            function close(v) { document.removeEventListener('keydown', key); ov.classList.remove('on'); setTimeout(() => ov.remove(), 180); resolve(v); }
            function key(e) { if (e.key === 'Escape') close(false); }
            bc.onclick = () => close(false); bo.onclick = () => close(true);
            ov.addEventListener('click', e => { if (e.target === ov) close(false); });
            document.addEventListener('keydown', key);
            document.body.appendChild(ov);
            requestAnimationFrame(() => { ov.classList.add('on'); (o.danger ? bc : bo).focus(); });
        });
    }
    window.UI = Object.assign(window.UI || {}, { ask, confirm: confirmDlg });
})();