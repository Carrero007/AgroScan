using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace AgroScan.Controllers
{
    // Histórico com filtros no servidor. (Fotos agora vivem no FotosController, gravadas no banco.)
    [ApiController]
    [Authorize]
    public class ExtrasController : ControllerBase
    {
        private readonly IConfiguration _c;
        private readonly ILogger<ExtrasController> _log;
        public ExtrasController(IConfiguration c, ILogger<ExtrasController> log) { _c = c; _log = log; }

        private int Uid => int.TryParse(User.FindFirst("sub")?.Value, out var i) ? i : 0;
        private string Cs => _c.GetConnectionString("DefaultConnection")!;
        private static string? S(SqlDataReader r, string c) => r[c] == DBNull.Value ? null : r[c].ToString();

        [HttpGet("api/historico")]
        public IActionResult Historico(int pagina = 1, int tamanho = 15, string? q = null, string? tipo = null,
            string? gravidade = null, int? hortalicaId = null, int? dias = null, string? ordem = "desc")
        {
            if (pagina < 1) pagina = 1;
            if (tamanho < 1 || tamanho > 100) tamanho = 15;
            var w = "d.UsuarioId=@uid";
            var ps = new List<(string, object)> { ("@uid", Uid) };
            if (!string.IsNullOrWhiteSpace(q))
            {
                w += " AND (d.NomeDoenca LIKE @q OR d.NomeCientifico LIKE @q OR h.NomePopular LIKE @q OR h.NomeCientifico LIKE @q)";
                ps.Add(("@q", "%" + q.Trim() + "%"));
            }
            if (!string.IsNullOrWhiteSpace(tipo)) { w += " AND d.TipoDiagnostico=@tipo"; ps.Add(("@tipo", tipo)); }
            if (!string.IsNullOrWhiteSpace(gravidade)) { w += " AND d.Gravidade=@grav"; ps.Add(("@grav", gravidade)); }
            if (hortalicaId.HasValue) { w += " AND d.HortalicaId=@hid"; ps.Add(("@hid", hortalicaId.Value)); }
            if (dias.HasValue && dias > 0) { w += " AND d.DataDiagnostico>=DATEADD(DAY,-@dias,GETDATE())"; ps.Add(("@dias", dias.Value)); }
            var dir = ordem == "asc" ? "ASC" : "DESC";
            const string from = " FROM Diagnosticos d LEFT JOIN Hortalicas h ON h.HortalicaId=d.HortalicaId WHERE ";
            // Lista colunas explicitamente: NÃO carrega a imagem (ImagemBase64) em cada linha.
            const string cols = "d.DiagnosticoId,d.HortalicaId,d.TipoDiagnostico,d.NomeDoenca,d.NomeCientifico,d.AgenteCausador,d.Confianca,d.Gravidade,d.RiscoPropagacao,d.SintomasObservados,d.TratamentoEcologico,d.TratamentoQuimico,d.Prevencao,d.PlantasAfetadas,d.DataDiagnostico,h.NomePopular AS HortalicaNome";
            try
            {
                using var conn = new SqlConnection(Cs); conn.Open();
                int total;
                using (var cc = new SqlCommand("SELECT COUNT(*)" + from + w, conn))
                {
                    foreach (var (n, v) in ps) cc.Parameters.AddWithValue(n, v);
                    total = (int)cc.ExecuteScalar()!;
                }
                var lista = new List<object>();
                using var cmd = new SqlCommand($"SELECT {cols}{from}{w} ORDER BY d.DataDiagnostico {dir}, d.DiagnosticoId DESC OFFSET @off ROWS FETCH NEXT @tam ROWS ONLY", conn);
                foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v);
                cmd.Parameters.AddWithValue("@off", (pagina - 1) * tamanho);
                cmd.Parameters.AddWithValue("@tam", tamanho);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                    lista.Add(new
                    {
                        diagnosticoId = (int)r["DiagnosticoId"],
                        hortalicaId = r["HortalicaId"] == DBNull.Value ? (int?)null : (int)r["HortalicaId"],
                        hortalicaNome = S(r, "HortalicaNome"),
                        tipoDiagnostico = S(r, "TipoDiagnostico"),
                        nomeDoenca = S(r, "NomeDoenca"),
                        nomeCientifico = S(r, "NomeCientifico"),
                        agenteCausador = S(r, "AgenteCausador"),
                        confianca = r["Confianca"] == DBNull.Value ? 0 : (int)r["Confianca"],
                        gravidade = S(r, "Gravidade"),
                        riscoPropagacao = S(r, "RiscoPropagacao"),
                        sintomasObservados = S(r, "SintomasObservados"),
                        tratamentoEcologico = S(r, "TratamentoEcologico"),
                        tratamentoQuimico = S(r, "TratamentoQuimico"),
                        prevencao = S(r, "Prevencao"),
                        plantasAfetadas = S(r, "PlantasAfetadas"),
                        dataDiagnostico = (DateTime)r["DataDiagnostico"]
                    });
                return Ok(new { pagina, tamanhoPagina = tamanho, total, dados = lista });
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Erro no historico filtrado.");
                return StatusCode(500, new { erro = "Erro ao listar histórico." });
            }
        }
    }
}
