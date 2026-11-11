// Sprout — chatbot mascote do AgroScan (híbrido: botões rápidos + IA Groq via /api/chat)
(function () {
    const IMG = 'imagens/sprout.png'; // <- troque pelo caminho da sua imagem
    const RAPIDAS = {
        'Como diagnosticar?': 'Vá em Diagnosticar, escolha a hortaliça do seu catálogo, envie a foto, preencha o contexto (opcional, ajuda na precisão) e clique em Analisar com IA. Depois é só salvar no histórico.',
        'Cadastrar hortaliça': 'Em Hortaliças, clique em + Adicionar hortaliça. Ou use Identificar por foto e depois Salvar no catálogo.',
        'Chave do Gemini': 'Clique no lápis ao lado do seu nome (barra lateral), cole a chave que começa com AIza ou AQ. em Chave de API do Gemini e clique em Salvar chave.',
        'Acompanhar tratamento': 'No Histórico, clique em Tratamento no diagnóstico. Marque as etapas do checklist; ao concluir todas, marque como curada.',
        'Enviar relatório': 'No Histórico, abra Detalhes: lá há os ícones para baixar PDF, enviar por e-mail ou WhatsApp.'
    };
    const hist = [];
    let ocupado = false;

    const css = `
    .sp-bubble{position:fixed;right:20px;bottom:20px;width:56px;height:56px;border-radius:50%;border:2px solid var(--primary,#5a8a6a);background:var(--card,#faf7f2);padding:0;cursor:pointer;z-index:90;overflow:hidden;box-shadow:0 4px 14px rgba(0,0,0,.25);transition:transform .15s}
    .sp-bubble:hover{transform:scale(1.07)}
    .sp-bubble img{width:100%;height:100%;object-fit:cover}
    .sp-panel{position:fixed;right:20px;bottom:88px;width:340px;height:min(480px,70vh);display:none;flex-direction:column;background:var(--card,#faf7f2);color:var(--foreground,#2a2a24);border:1px solid var(--border,#ddd8ce);border-radius:14px;box-shadow:0 10px 30px rgba(0,0,0,.28);z-index:90;overflow:hidden;font-family:'DM Sans',sans-serif}
    .sp-panel.open{display:flex;animation:spIn .18s ease}
    @keyframes spIn{from{opacity:0;transform:translateY(8px)}to{opacity:1;transform:none}}
    .sp-head{display:flex;align-items:center;gap:10px;padding:10px 14px;border-bottom:1px solid var(--border,#ddd8ce);font-weight:600;font-size:16px}
    .sp-head img{width:30px;height:30px;border-radius:50%;object-fit:cover}
    .sp-head button{margin-left:auto;background:none;border:none;color:var(--muted-fg,#7a7060);font-size:22px;cursor:pointer;line-height:1}
    .sp-msgs{flex:1;overflow-y:auto;padding:12px;display:flex;flex-direction:column;gap:8px}
    .sp-m{max-width:85%;padding:8px 12px;border-radius:12px;font-size:15px;line-height:1.45;white-space:pre-wrap;word-wrap:break-word}
    .sp-m.bot{background:var(--muted,#ede8df);align-self:flex-start}
    .sp-m.me{background:var(--primary,#5a8a6a);color:var(--primary-fg,#f5f0e8);align-self:flex-end}
    .sp-quick{display:flex;flex-wrap:wrap;gap:6px;padding:0 12px 8px}
    .sp-quick button{border:1px solid var(--border,#ddd8ce);background:transparent;color:var(--foreground,#2a2a24);border-radius:99px;padding:5px 11px;font-size:13.5px;cursor:pointer}
    .sp-quick button:hover{border-color:var(--primary,#5a8a6a);color:var(--primary,#5a8a6a)}
    .sp-form{display:flex;gap:6px;padding:10px;border-top:1px solid var(--border,#ddd8ce)}
    .sp-form input{flex:1;height:38px;padding:0 12px;border-radius:10px;border:1px solid var(--input,#ddd8ce);background:var(--muted,#ede8df);color:var(--foreground,#2a2a24);font:inherit;font-size:15px;outline:none}
    .sp-form input:focus{border-color:var(--ring,#5a8a6a)}
    .sp-form button{height:38px;padding:0 14px;border:none;border-radius:10px;background:var(--primary,#5a8a6a);color:var(--primary-fg,#f5f0e8);font-weight:600;cursor:pointer}
    .sp-form button:disabled{opacity:.6;cursor:default}
    @media(max-width:480px){.sp-panel{right:12px;width:calc(100vw - 24px);bottom:80px}.sp-bubble{right:12px;bottom:12px}}`;

    function el(tag, cls, txt) { const e = document.createElement(tag); if (cls) e.className = cls; if (txt) e.textContent = txt; return e; }


    function md(t) {
        return String(t || '')
            .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
            .replace(/^\s*[*\-]\s+/gm, '• ')
            .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
            .replace(/\*(.+?)\*/g, '<em>$1</em>');
    }
    function init() {
        const st = el('style'); st.textContent = css; document.head.appendChild(st);

        const bubble = el('button', 'sp-bubble'); bubble.title = 'Falar com o Sprout'; bubble.setAttribute('aria-label', 'Abrir chat do Sprout');
        const bi = el('img'); bi.src = IMG; bi.alt = 'Sprout'; bubble.appendChild(bi);

        const panel = el('div', 'sp-panel');
        const head = el('div', 'sp-head');
        const hi = el('img'); hi.src = IMG; hi.alt = '';
        const close = el('button', '', '×'); close.setAttribute('aria-label', 'Fechar');
        head.append(hi, el('span', '', 'Sprout'), close);

        const msgs = el('div', 'sp-msgs');
        const quick = el('div', 'sp-quick');
        const form = el('form', 'sp-form');
        const input = el('input'); input.placeholder = 'Pergunte ao Sprout...'; input.maxLength = 500; input.autocomplete = 'off';
        const send = el('button', '', 'Enviar'); send.type = 'submit';
        form.append(input, send);
        panel.append(head, msgs, quick, form);
        document.body.append(panel, bubble);

        function add(txt, tipo) { const m = el('div', 'sp-m ' + tipo); if (tipo === 'bot') m.innerHTML = md(txt); else m.textContent = txt; msgs.appendChild(m); msgs.scrollTop = msgs.scrollHeight; return m; }
        add('Oi! Eu sou o Sprout. Posso te ajudar a usar o AgroScan ou tirar dúvidas sobre hortaliças e cultivo.', 'bot');

        Object.keys(RAPIDAS).forEach(k => {
            const b = el('button', '', k); b.type = 'button';
            b.onclick = () => { add(k, 'me'); add(RAPIDAS[k], 'bot'); };
            quick.appendChild(b);
        });

        async function perguntar(txt) {
            if (ocupado || !txt) return;
            ocupado = true; send.disabled = true;
            add(txt, 'me'); hist.push({ role: 'user', content: txt });
            const loading = add('...', 'bot');
            try {
                const r = await Auth.fetchAuth('/api/chat', { method: 'POST', body: JSON.stringify({ messages: hist }) });
                const d = await r.json().catch(() => ({}));
                const resp = r.ok ? d.resposta : (d.erro || 'Não consegui responder agora.');
                loading.textContent = resp || 'Sem resposta.';
                if (r.ok && resp) hist.push({ role: 'assistant', content: resp });
                else hist.pop();
            } catch { loading.textContent = 'Falha de conexão.'; hist.pop(); }
            ocupado = false; send.disabled = false; msgs.scrollTop = msgs.scrollHeight;
        }

        form.onsubmit = e => { e.preventDefault(); const t = input.value.trim(); input.value = ''; perguntar(t); };
        const toggle = () => { panel.classList.toggle('open'); if (panel.classList.contains('open')) input.focus(); };
        bubble.onclick = toggle; close.onclick = toggle;
        document.addEventListener('keydown', e => { if (e.key === 'Escape') panel.classList.remove('open'); });
    }

    if (typeof Auth === 'undefined' || !Auth.estaLogado()) return;
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init); else init();
})();