// Evolução fotográfica + foto do diagnóstico. Carregar DEPOIS de tratamento.js. Fotos ficam no banco.
(function () {
  const urls = new Map(); let diagOk = false;
  const fmt = d => d ? new Date(d).toLocaleDateString('pt-BR') : 'Diagnóstico';
  const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  async function get(key, path) {
    if (!urls.has(key)) { const r = await Auth.fetchAuth(path); if (!r.ok) return ''; urls.set(key, URL.createObjectURL(await r.blob())); }
    return urls.get(key);
  }
  const src = id => get(id, '/api/tratamento/foto/' + id);
  function reduzir(file) {
    return new Promise((ok, err) => {
      const img = new Image(), u = URL.createObjectURL(file);
      img.onload = () => { const s = Math.min(1, 1000 / Math.max(img.width, img.height)), c = document.createElement('canvas');
        c.width = Math.round(img.width * s); c.height = Math.round(img.height * s);
        c.getContext('2d').drawImage(img, 0, 0, c.width, c.height); URL.revokeObjectURL(u);
        c.toBlob(b => b ? ok(b) : err(), 'image/jpeg', .8); };
      img.onerror = () => { URL.revokeObjectURL(u); err(); }; img.src = u;
    });
  }
  let fotos = [];
  const all = () => diagOk ? [{ fotoId: 'diag', dataFoto: null, legenda: 'Foto do diagnóstico' }, ...fotos] : fotos;
  async function carregarDiag() {
    const fig = document.querySelector('#fotosEvo .fe-diag'); if (!fig) return;
    const u = await get('diag', `/api/tratamento/${estadoAtual.diagnosticoId}/imagem`).catch(() => '');
    diagOk = !!u; if (u) { fig.querySelector('img').src = u; fig.hidden = false; }
  }
  async function carregar() {
    const sec = document.getElementById('fotosEvo'); if (!sec) return;
    try {
      await carregarDiag();
      const r = await Auth.fetchAuth(`/api/tratamento/${estadoAtual.diagnosticoId}/fotos`); if (!r.ok) throw 0;
      fotos = await r.json(); await Promise.all(fotos.map(f => src(f.fotoId))); desenhar();
    } catch { sec.querySelector('.fe-lista').innerHTML = '<p class="fe-vazio">Não foi possível carregar as fotos.</p>'; }
  }
  function desenhar() {
    const sec = document.getElementById('fotosEvo'); if (!sec) return;
    sec.querySelector('.fe-lista').innerHTML = fotos.length ? fotos.map((f, i) => `<figure class="fe-item"><img src="${urls.get(f.fotoId)}" alt="Foto ${i + 1}, ${fmt(f.dataFoto)}"><figcaption><strong>${fmt(f.dataFoto)}</strong>${f.legenda ? '<br>' + esc(f.legenda) : ''}</figcaption><button type="button" class="fe-del" data-id="${f.fotoId}">Excluir</button></figure>`).join('')
      : '<p class="fe-vazio">Nenhuma foto ainda. Registre a primeira para acompanhar a evolução da planta.</p>';
    const cmp = sec.querySelector('.fe-cmp'), L = all();
    if (L.length < 2) { cmp.innerHTML = ''; return; }
    const opts = sel => L.map((f, i) => `<option value="${f.fotoId}" ${i === sel ? 'selected' : ''}>${fmt(f.dataFoto)}${f.legenda && f.dataFoto ? ' — ' + esc(f.legenda) : ''}</option>`).join('');
    cmp.innerHTML = `<h3>Comparar</h3><div class="fe-cmp-grid"><div><label for="cmpA">Antes</label><select id="cmpA">${opts(0)}</select><img id="imgA" alt="Antes"></div><div><label for="cmpB">Depois</label><select id="cmpB">${opts(L.length - 1)}</select><img id="imgB" alt="Depois"></div></div>`;
    const k = v => v === 'diag' ? 'diag' : +v;
    const up = () => { imgA.src = urls.get(k(cmpA.value)); imgB.src = urls.get(k(cmpB.value)); };
    cmpA.onchange = cmpB.onchange = up; up();
  }
  function montar() {
    const c = document.getElementById('conteudo');
    if (!c || document.getElementById('fotosEvo') || typeof estadoAtual === 'undefined' || !estadoAtual || !c.querySelector('.trat-timeline')) return;
    const s = document.createElement('section'); s.id = 'fotosEvo'; s.className = 'trat-timeline';
    s.innerHTML = `<h2>Evolução fotográfica</h2>
      <figure class="fe-diag" hidden><img alt="Foto usada no diagnóstico"><figcaption>Foto usada no diagnóstico</figcaption></figure>
      <div class="fe-form"><label for="feArq">Nova foto</label><input type="file" id="feArq" accept="image/jpeg,image/png,image/webp" capture="environment">
      <label for="feLeg">Observação (opcional)</label><input type="text" id="feLeg" maxlength="200" placeholder="Ex: 3 dias após a calda">
      <button type="button" class="trat-btn trat-btn-primary" id="feEnviar">Registrar foto</button></div>
      <div class="fe-lista"><p class="fe-vazio">Carregando fotos...</p></div><div class="fe-cmp"></div>`;
    c.querySelector('.trat-timeline').after(s);
    s.querySelector('#feEnviar').onclick = e => UI.busy(e.currentTarget, async () => {
      const f = feArq.files[0]; if (!f) return UI.toast('Escolha uma foto primeiro.', 'aviso');
      let blob; try { blob = await reduzir(f); } catch { return UI.toast('Imagem inválida.', 'erro'); }
      const fd = new FormData(); fd.append('foto', blob, 'foto.jpg'); fd.append('legenda', feLeg.value.trim());
      const r = await Auth.fetchAuth(`/api/tratamento/${estadoAtual.diagnosticoId}/fotos`, { method: 'POST', body: fd, isMultipart: true });
      const d = await r.json().catch(() => ({}));
      if (!r.ok) return UI.toast(d.erro || 'Falha ao enviar a foto.', 'erro');
      feArq.value = ''; feLeg.value = ''; UI.toast('Foto registrada.', 'ok'); await carregar();
    }, 'Enviando...');
      s.addEventListener('click', async e => {
          const b = e.target.closest('.fe-del'); if (!b) return;
          if (!await UI.confirm({ title: 'Excluir foto?', description: 'Esta foto será removida do acompanhamento.', confirmText: 'Excluir', danger: true })) return;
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
