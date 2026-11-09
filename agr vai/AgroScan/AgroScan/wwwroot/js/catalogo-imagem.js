// Foto da hortaliça no catálogo. Usar em hortalicas.html E identificar.html (depois dos scripts da página, com defer).
(function () {
  const urls = new Map();
  function reduzir(blob) { // reduz p/ 900px JPEG: economiza dados e espaço
    return new Promise((ok, err) => {
      const img = new Image(); const u = URL.createObjectURL(blob);
      img.onload = () => {
        const s = Math.min(1, 900 / Math.max(img.width, img.height)), c = document.createElement('canvas');
        c.width = Math.round(img.width * s); c.height = Math.round(img.height * s);
        c.getContext('2d').drawImage(img, 0, 0, c.width, c.height); URL.revokeObjectURL(u);
        c.toBlob(b => b ? ok(b) : err(), 'image/jpeg', .82);
      };
      img.onerror = () => { URL.revokeObjectURL(u); err(); }; img.src = u;
    });
  }
  async function enviar(id, blob) {
    const fd = new FormData(); fd.append('imagem', await reduzir(blob), 'foto.jpg');
    const r = await Auth.fetchAuth(`/api/hortalicas/${id}/imagem`, { method: 'POST', body: fd, isMultipart: true });
    if (!r.ok) throw new Error((await r.json().catch(() => ({}))).erro || 'Falha ao enviar a foto.');
    urls.delete(id);
  }

  // ── CATÁLOGO ──
  if (document.getElementById('grid') && typeof renderGrid === 'function') {
    let ids = new Set(), carregado = false;
    const idsP = () => Auth.fetchAuth('/api/hortalicas/imagens').then(r => r.ok ? r.json() : []).catch(() => []).then(l => { ids = new Set(l); carregado = true; });
    async function url(id) {
      if (!urls.has(id)) { const r = await Auth.fetchAuth(`/api/hortalicas/${id}/imagem`); if (!r.ok) return ''; urls.set(id, URL.createObjectURL(await r.blob())); }
      return urls.get(id);
    }
    const orig = window.renderGrid;
    window.renderGrid = function (lista) { orig(lista); carregado ? decorar() : idsP().then(decorar); };
    const seletor = document.createElement('input'); seletor.type = 'file'; seletor.accept = 'image/jpeg,image/png,image/webp'; seletor.hidden = true; document.body.appendChild(seletor);
    let alvo = null;
    seletor.onchange = async () => {
      const f = seletor.files[0]; seletor.value = ''; if (!f || !alvo) return;
      UI.toast('Enviando foto...', 'info');
      try { await enviar(alvo, f); ids.add(alvo); UI.toast('Foto atualizada.', 'ok'); decorar(true); }
      catch (e) { UI.toast(e.message || 'Não foi possível enviar a foto.', 'erro'); }
    };
    function decorar(forcar) {
      const lista = window._listaAtual || [];
      document.querySelectorAll('#grid .h-card').forEach((c, i) => {
        const h = lista[i]; if (!h) return;
        let t = c.querySelector('.h-thumb');
        if (t && !forcar) return;
        if (!t) { t = document.createElement('div'); t.className = 'h-thumb'; c.prepend(t); }
        const tem = ids.has(h.id);
        t.innerHTML = (tem ? `<img alt="Foto de ${h.nome.replace(/"/g, '')}">` : '<div class="h-thumb-vazio">Sem foto</div>') +
          `<button type="button" class="h-thumb-btn">${tem ? 'Trocar foto' : 'Adicionar foto'}</button>`;
        t.querySelector('button').onclick = e => { e.stopPropagation(); alvo = h.id; seletor.click(); };
        if (tem) url(h.id).then(u => { const im = t.querySelector('img'); if (im && u) im.src = u; });
      });
    }
  }

  // ── IDENTIFICAR: salva a foto junto com a hortaliça ──
  if (typeof salvarHortalica === 'function' && document.getElementById('btnIdent')) {
    const orig = window.salvarHortalica;
    window.salvarHortalica = async function () {
      await orig();
      const b = document.getElementById('btnSalvarHt');
      if (!b || !b.classList.contains('salvo') || typeof imagemBase64 === 'undefined' || !imagemBase64) return;
      try {
        const nc = (window._resultadoAtual?.nomeCientifico || '').trim().toLowerCase();
        const lista = await (await Auth.fetchAuth('/api/hortalicas')).json();
        const h = lista.find(x => (x.nomeCientifico || '').trim().toLowerCase() === nc); if (!h) return;
        const tem = await (await Auth.fetchAuth('/api/hortalicas/imagens')).json();
        if (tem.includes(h.hortalicaId)) return; // já tem foto: não sobrescreve (troque no catálogo)
        await enviar(h.hortalicaId, await (await fetch(`data:${mimeType};base64,${imagemBase64}`)).blob());
        b.textContent = 'Salvo no catálogo com a foto';
      } catch { UI.toast('A hortaliça foi salva, mas a foto não. Adicione pelo catálogo.', 'aviso'); }
    };
  }
})();
