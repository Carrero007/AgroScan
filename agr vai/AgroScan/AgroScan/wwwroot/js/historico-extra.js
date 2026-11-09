// Carregar DEPOIS de historico.js. Filtros/busca/período aplicados no servidor, antes da paginação.
(function () {
  const bar = document.querySelector('.filter-bar');
  if (bar) {
    bar.insertAdjacentHTML('beforeend',
      '<label for="filtroQ">Buscar:</label><input class="filter-select" id="filtroQ" type="search" placeholder="Hortaliça ou doença" style="min-width:200px">' +
      '<label for="filtroDias">Período:</label><select class="filter-select" id="filtroDias"><option value="">Todo o período</option><option value="7">7 dias</option><option value="30">30 dias</option><option value="90">90 dias</option></select>' +
      '<label for="filtroOrdem">Ordem:</label><select class="filter-select" id="filtroOrdem"><option value="desc">Mais recentes</option><option value="asc">Mais antigos</option></select>' +
      '<button class="btn-outline" id="btnLimpar" type="button">Limpar filtros</button>');
    let t; document.getElementById('filtroQ').addEventListener('input', () => { clearTimeout(t); t = setTimeout(() => carregarPagina(1), 350); });
    ['filtroDias', 'filtroOrdem'].forEach(id => document.getElementById(id).addEventListener('change', () => carregarPagina(1)));
    document.getElementById('btnLimpar').addEventListener('click', () => {
      ['filtroQ', 'filtroTipo', 'filtroGrav', 'filtroDias'].forEach(id => document.getElementById(id).value = '');
      document.getElementById('filtroOrdem').value = 'desc'; filtroHortalicaId = null;
      const b = document.getElementById('filtroHortalicaBadge'); if (b) b.style.display = 'none';
      history.replaceState(null, '', 'historico.html'); carregarPagina(1);
    });
  }
  const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  let seq = 0;
  window.carregarPagina = async function (pag) {
    if (pag < 1) pag = 1; paginaAtual = pag; const my = ++seq;
    const tb = document.getElementById('tableBody');
    tb.innerHTML = '<tr><td colspan="8"><div class="skeleton" style="height:13px;margin:14px 16px;"></div></td></tr>'.repeat(3);
    const v = id => document.getElementById(id)?.value || '';
    const p = new URLSearchParams({ pagina: pag, tamanho: TAM, ordem: v('filtroOrdem') || 'desc' });
    let filtrando = false;
    [['q', v('filtroQ').trim()], ['tipo', v('filtroTipo')], ['gravidade', v('filtroGrav')], ['dias', v('filtroDias')], ['hortalicaId', filtroHortalicaId || '']].forEach(([k, x]) => { if (x) { p.set(k, x); filtrando = true; } });
    try {
      const resp = await Auth.fetchAuth('/api/historico?' + p);
      if (my !== seq) return;
      if (!resp.ok) throw 0;
      const data = await resp.json(), lista = data.dados || [], total = data.total || 0, pags = Math.max(1, Math.ceil(total / TAM));
      if (pag > pags) return carregarPagina(pags);
      if (!lista.length) {
        tb.innerHTML = '<tr><td colspan="8"><div class="empty-state">' + (filtrando ? 'Nenhum diagnóstico com esses filtros. Tente limpar os filtros.' : 'Nenhum diagnóstico ainda. <a href="diagnosticar.html" style="color:var(--primary)">Faça o primeiro.</a>') + '</div></td></tr>';
        document.getElementById('paginfoText').textContent = '0 resultados'; document.getElementById('paginacaoBtns').innerHTML = ''; return;
      }
      tb.innerHTML = lista.map(d => `<tr data-id="${d.diagnosticoId}" data-json='${JSON.stringify(d).replace(/'/g, '&#39;')}'>
        <td class="c-date">${new Date(d.dataDiagnostico).toLocaleDateString('pt-BR')}</td>
        <td class="c-strong">${esc(d.hortalicaNome) || '—'}</td>
        <td><div class="c-strong">${esc(d.nomeDoenca) || '—'}</div><div class="c-sci">${esc(d.nomeCientifico)}</div></td>
        <td>${badgeTipo(d.tipoDiagnostico)}</td><td>${chipGrav(d.gravidade)}</td><td>${chipRisco(d.riscoPropagacao)}</td>
        <td><div class="conf-bar"><div class="conf-track"><div class="conf-fill" style="width:${d.confianca || 0}%"></div></div><span style="font-size:14px;">${d.confianca || 0}%</span></div></td>
        <td class="c-actions"><button class="pag-btn btn-row" onclick="abrirModal(${d.diagnosticoId})">Detalhes</button>
        <a class="pag-btn btn-row btn-row-primary" href="tratamento.html?diagnosticoId=${d.diagnosticoId}">Tratamento</a></td></tr>`).join('');
      document.getElementById('paginfoText').textContent = `${total} resultado${total !== 1 ? 's' : ''} · página ${pag} de ${pags}`;
      document.getElementById('paginacaoBtns').innerHTML =
        `<button class="pag-btn" aria-label="Página anterior" onclick="carregarPagina(${pag - 1})" ${pag <= 1 ? 'disabled' : ''}>‹</button><button class="pag-btn ativo">${pag}</button><button class="pag-btn" aria-label="Próxima página" onclick="carregarPagina(${pag + 1})" ${pag >= pags ? 'disabled' : ''}>›</button>`;
    } catch (e) {
      if (my !== seq) return;
      tb.innerHTML = '<tr><td colspan="8"><div class="empty-state" style="color:var(--destructive)">Não foi possível carregar o histórico. Verifique a conexão. <button class="btn-outline" onclick="carregarPagina(' + pag + ')">Tentar de novo</button></div></td></tr>';
    }
  };
  carregarPagina(1);
})();
