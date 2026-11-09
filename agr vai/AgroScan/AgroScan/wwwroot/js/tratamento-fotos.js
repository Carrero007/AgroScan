// Evolução fotográfica do tratamento. Carregar DEPOIS de tratamento.js.
(function () {
  const urls = new Map();
  const fmt = d => new Date(d).toLocaleDateString('pt-BR');
  const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  async function src(id) {
    if (!urls.has(id)) { const r = await Auth.fetchAuth('/api/tratamento/foto/' + id); if (!r.ok) return ''; urls.set(id, URL.createObjectURL(await r.blob())); }
    return urls.get(id);
  }
  let fotos = [];
  async function carregar() {
    const sec = document.getElementById('fotosEvo'); if (!sec) return;
    try {
      const r = await Auth.fetchAuth(`/api/tratamento/${estadoAtual.diagnosticoId}/fotos`); if (!r.ok) throw 0;
      fotos = await r.json();
      await Promise.all(fotos.map(f => src(f.fotoId)));
      desenhar();
    } catch { sec.querySelector('.fe-lista').innerHTML = '<p class="fe-vazio">Não foi possível carregar as fotos.</p>'; }
  }
  function desenhar() {
    const sec = document.getElementById('fotosEvo'); if (!sec) return;
    sec.querySelector('.fe-lista').innerHTML = fotos.length ? fotos.map((f, i) => `<figure class="fe-item"><img src="${urls.get(f.fotoId)}" alt="Foto ${i + 1} da evolução, ${fmt(f.dataFoto)}"><figcaption><strong>${fmt(f.dataFoto)}</strong>${f.legenda ? '<br>' + esc(f.legenda) : ''}</figcaption><button type="button" class="fe-del" data-id="${f.fotoId}" aria-label="Excluir foto ${i + 1}">Excluir</button></figure>`).join('')
      : '<p class="fe-vazio">Nenhuma foto ainda. Registre a primeira para acompanhar a evolução da planta.</p>';
    const cmp = sec.querySelector('.fe-cmp');
    if (fotos.length < 2) { cmp.innerHTML = ''; return; }
    const opts = sel => fotos.map((f, i) => `<option value="${f.fotoId}" ${i === sel ? 'selected' : ''}>${fmt(f.dataFoto)}${f.legenda ? ' — ' + esc(f.legenda) : ''}</option>`).join('');
    cmp.innerHTML = `<h3>Comparar</h3><div class="fe-cmp-grid"><div><label for="cmpA">Antes</label><select id="cmpA">${opts(0)}</select><img id="imgA" alt="Foto anterior"></div><div><label for="cmpB">Depois</label><select id="cmpB">${opts(fotos.length - 1)}</select><img id="imgB" alt="Foto mais recente"></div></div>`;
    const up = () => { imgA.src = urls.get(+cmpA.value); imgB.src = urls.get(+cmpB.value); };
    cmpA.onchange = cmpB.onchange = up; up();
  }
  function montar() {
    const c = document.getElementById('conteudo');
    if (!c || document.getElementById('fotosEvo') || typeof estadoAtual === 'undefined' || !estadoAtual || !c.querySelector('.trat-timeline')) return;
    const s = document.createElement('section'); s.id = 'fotosEvo'; s.className = 'trat-timeline';
    s.innerHTML = `<h2>Evolução fotográfica</h2>
      <div class="fe-form"><label for="feArq">Nova foto</label><input type="file" id="feArq" accept="image/jpeg,image/png,image/webp" capture="environment">
      <label for="feLeg">Observação (opcional)</label><input type="text" id="feLeg" maxlength="200" placeholder="Ex: 3 dias após a calda">
      <button type="button" class="trat-btn trat-btn-primary" id="feEnviar">Registrar foto</button></div>
      <div class="fe-lista"><p class="fe-vazio">Carregando fotos...</p></div><div class="fe-cmp"></div>`;
    c.querySelector('.trat-timeline').after(s);
    s.querySelector('#feEnviar').onclick = e => UI.busy(e.currentTarget, async () => {
      const f = feArq.files[0]; if (!f) return UI.toast('Escolha uma foto primeiro.', 'aviso');
      if (f.size > 5 * 1024 * 1024) return UI.toast('Foto muito grande (máx. 5 MB).', 'erro');
      const fd = new FormData(); fd.append('foto', f); fd.append('legenda', feLeg.value.trim());
      const r = await Auth.fetchAuth(`/api/tratamento/${estadoAtual.diagnosticoId}/fotos`, { method: 'POST', body: fd, isMultipart: true });
      const d = await r.json().catch(() => ({}));
      if (!r.ok) return UI.toast(d.erro || 'Falha ao enviar a foto.', 'erro');
      feArq.value = ''; feLeg.value = ''; UI.toast('Foto registrada.', 'ok'); await carregar();
    }, 'Enviando...');
    s.addEventListener('click', e => {
      const b = e.target.closest('.fe-del'); if (!b || !confirm('Excluir esta foto?')) return;
      UI.busy(b, async () => {
        const r = await Auth.fetchAuth('/api/tratamento/foto/' + b.dataset.id, { method: 'DELETE' });
        if (r.ok) { urls.delete(+b.dataset.id); await carregar(); } else UI.toast('Não foi possível excluir.', 'erro');
      });
    });
    carregar();
  }
  new MutationObserver(montar).observe(document.getElementById('conteudo'), { childList: true });
  montar();
})();
