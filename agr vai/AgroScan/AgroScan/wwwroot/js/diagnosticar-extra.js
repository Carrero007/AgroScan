// Carregar DEPOIS de diagnosticar.js: fluxo guiado, trocar/remover foto, anti-duplo-envio, resultado mais claro.
(function () {
  document.querySelectorAll('.upload-panel > .card > .card-header').forEach((h, i) => h.insertAdjacentHTML('afterbegin', `<span class="step-badge" aria-hidden="true">${i + 1}</span>`));
  document.getElementById('uploadZone')?.parentElement?.insertAdjacentHTML('afterbegin', '<ul class="foto-dicas"><li>Use luz natural, sem sombra forte.</li><li>Foque na parte afetada (folha, caule ou fruto).</li><li>Uma folha por foto, bem nítida e sem zoom borrado.</li></ul>');
  const prev = document.getElementById('previewImg');
  prev.alt = 'Pré-visualização da foto da planta';
  const bt = document.createElement('button'); bt.type = 'button'; bt.className = 'btn-outline'; bt.style.cssText = 'display:none;margin-top:10px;width:100%'; bt.textContent = 'Remover / trocar foto';
  prev.after(bt);
  prev.addEventListener('load', () => bt.style.display = 'block');
  bt.onclick = () => {
    imagemBase64 = null; nomeArquivo = null; prev.removeAttribute('src'); prev.style.display = 'none'; bt.style.display = 'none';
    ['.upload-icon', '.upload-label', '.upload-hint'].forEach(s => { const e = zona.querySelector(s); if (e) e.style.display = ''; });
    document.getElementById('inputImagem').value = ''; document.getElementById('btnAnalisar').disabled = true;
    atualizarQualidade(); UI.toast('Foto removida. Escolha outra.', 'info');
  };
  const orig = window.diagnosticar; let rodando = false;
  window.diagnosticar = async function () {
    if (rodando) return;
    if (imagemBase64 && !hortalicaIdSelecionada) document.getElementById('hortalicaSelect').focus();
    rodando = true;
    const msgs = ['Enviando imagem...', 'Analisando sintomas...', 'Consultando base agronômica...', 'Montando recomendações...'];
    let i = 0; const t = setInterval(() => { const h = document.querySelector('#resultPanel h3'); if (h && /\.\.\.$/.test(h.textContent)) h.textContent = msgs[Math.min(++i, msgs.length - 1)]; }, 3500);
    try { await orig(); } finally { clearInterval(t); rodando = false; }
  };
  const rr = window.renderizarResultado;
  window.renderizarResultado = function (d) {
    rr(d);
    const hero = document.querySelector('#resultPanel .result-hero'); if (!hero) return;
    const lv = n => n >= 7 ? 'Alta' : n >= 4 ? 'Média' : 'Baixa';
    const ms = hero.querySelectorAll('.r-metric .mv');
    if (ms[1]) ms[1].textContent += ` (${lv(d.gravidadeNivel)})`;
    if (ms[2]) ms[2].textContent += ` (${lv(d.riscoPropagacaoNivel)})`;
    hero.insertAdjacentHTML('afterend', `<p class="ai-note">A confiança de ${d.confianca || 0}% é uma estimativa da IA a partir da foto, não uma garantia. Confirme com um agrônomo antes de aplicar produtos químicos.</p>`);
    document.querySelector('#resultPanel .btn-salvar')?.parentElement?.insertAdjacentHTML('beforebegin', '<div class="prox-passos"><strong>O que fazer agora</strong><ol><li>Salve no histórico.</li><li>Siga o protocolo de tratamento acima, começando pelo passo 1.</li><li>Acompanhe o progresso e registre fotos em <a href="historico.html">Histórico → Tratamento</a>.</li></ol></div>');
  };
})();
(function () {
    const fa = Auth.fetchAuth;
    const red = () => new Promise(ok => { const i = new Image(); i.onload = () => { const s = Math.min(1, 800 / Math.max(i.width, i.height)), c = document.createElement('canvas'); c.width = Math.round(i.width * s); c.height = Math.round(i.height * s); c.getContext('2d').drawImage(i, 0, 0, c.width, c.height); ok(c.toDataURL('image/jpeg', .75).split(',')[1]); }; i.onerror = () => ok(null); i.src = 'data:' + mimeType + ';base64,' + imagemBase64; });
    Auth.fetchAuth = async (u, o = {}) => { if (String(u).includes('/api/diagnostico/salvar') && imagemBase64) { try { const b = JSON.parse(o.body); b.imagemBase64 = await red(); o = { ...o, body: JSON.stringify(b) }; } catch { } } return fa(u, o); };
})();