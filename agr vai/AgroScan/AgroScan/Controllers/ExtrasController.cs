using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace AgroScan.Controllers
{
    // Histórico com filtros no servidor + fotos de evolução do tratamento.
    // Fotos ficam em disco (App_Data/fotos); o banco guarda só o nome do arquivo.
    [ApiController]
    [Authorize]
    public class ExtrasController : ControllerBase
    {
        private readonly IConfiguration _c;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<ExtrasController> _log;
        public ExtrasController(IConfiguration c, IWebHostEnvironment env, ILogger<ExtrasController> log) { _c = c; _env = env; _log = log; }

        private int Uid => int.TryParse(User.FindFirst("sub")?.Value, out var i) ? i : 0;
        private string Cs => _c.GetConnectionString("DefaultConnection")!;
        private string Pasta => Path.Combine(_env.ContentRootPath, "App_Data", "fotos");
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
                using var cmd = new SqlCommand($"SELECT d.*, h.NomePopular AS HortalicaNome{from}{w} ORDER BY d.DataDiagnostico {dir}, d.DiagnosticoId DESC OFFSET @off ROWS FETCH NEXT @tam ROWS ONLY", conn);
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

        private bool Dono(SqlConnection conn, int diagId)
        {
            using var c = new SqlCommand("SELECT COUNT(1) FROM Diagnosticos WHERE DiagnosticoId=@d AND UsuarioId=@u", conn);
            c.Parameters.AddWithValue("@d", diagId); c.Parameters.AddWithValue("@u", Uid);
            return (int)c.ExecuteScalar()! > 0;
        }

        [HttpGet("api/tratamento/{diagnosticoId:int}/fotos")]
        public IActionResult ListarFotos(int diagnosticoId)
        {
            using var conn = new SqlConnection(Cs); conn.Open();
            if (!Dono(conn, diagnosticoId)) return NotFound(new { erro = "Diagnóstico não encontrado." });
            var l = new List<object>();
            using var c = new SqlCommand("SELECT FotoId,Legenda,DataFoto FROM TratamentoFotos WHERE DiagnosticoId=@d ORDER BY DataFoto,FotoId", conn);
            c.Parameters.AddWithValue("@d", diagnosticoId);
            using var r = c.ExecuteReader();
            while (r.Read()) l.Add(new { fotoId = (int)r["FotoId"], legenda = S(r, "Legenda"), dataFoto = (DateTime)r["DataFoto"] });
            return Ok(l);
        }

        [HttpPost("api/tratamento/{diagnosticoId:int}/fotos")]
        [RequestSizeLimit(8 * 1024 * 1024)]
        public async Task<IActionResult> EnviarFoto(int diagnosticoId, IFormFile foto, [FromForm] string? legenda)
        {
            if (foto == null || foto.Length == 0) return BadRequest(new { erro = "Nenhuma foto enviada." });
            if (foto.Length > 5 * 1024 * 1024) return BadRequest(new { erro = "Foto muito grande (máx. 5 MB)." });
            var mime = (foto.ContentType ?? "").ToLowerInvariant();
            var ext = mime switch { "image/jpeg" => ".jpg", "image/png" => ".png", "image/webp" => ".webp", _ => "" };
            if (ext == "") return BadRequest(new { erro = "Use JPG, PNG ou WEBP." });

            using var conn = new SqlConnection(Cs); conn.Open();
            if (!Dono(conn, diagnosticoId)) return NotFound(new { erro = "Diagnóstico não encontrado." });
            using (var cc = new SqlCommand("SELECT COUNT(1) FROM TratamentoFotos WHERE DiagnosticoId=@d", conn))
            {
                cc.Parameters.AddWithValue("@d", diagnosticoId);
                if ((int)cc.ExecuteScalar()! >= 30) return BadRequest(new { erro = "Limite de 30 fotos por tratamento." });
            }
            Directory.CreateDirectory(Pasta);
            var nome = Guid.NewGuid().ToString("N") + ext;
            await using (var fs = System.IO.File.Create(Path.Combine(Pasta, nome))) await foto.CopyToAsync(fs);
            if (legenda != null && legenda.Length > 200) legenda = legenda[..200];
            using var ins = new SqlCommand("INSERT INTO TratamentoFotos(DiagnosticoId,Arquivo,Mime,Legenda) OUTPUT INSERTED.FotoId VALUES(@d,@a,@m,@l)", conn);
            ins.Parameters.AddWithValue("@d", diagnosticoId); ins.Parameters.AddWithValue("@a", nome);
            ins.Parameters.AddWithValue("@m", mime); ins.Parameters.AddWithValue("@l", (object?)legenda ?? DBNull.Value);
            return Ok(new { sucesso = true, fotoId = (int)ins.ExecuteScalar()! });
        }

        [HttpGet("api/tratamento/foto/{fotoId:int}")]
        public IActionResult BaixarFoto(int fotoId)
        {
            using var conn = new SqlConnection(Cs); conn.Open();
            using var c = new SqlCommand(@"SELECT f.Arquivo,f.Mime FROM TratamentoFotos f JOIN Diagnosticos d ON d.DiagnosticoId=f.DiagnosticoId
                WHERE f.FotoId=@f AND d.UsuarioId=@u", conn);
            c.Parameters.AddWithValue("@f", fotoId); c.Parameters.AddWithValue("@u", Uid);
            using var r = c.ExecuteReader();
            if (!r.Read()) return NotFound();
            var path = Path.Combine(Pasta, Path.GetFileName(r["Arquivo"].ToString()!));
            if (!System.IO.File.Exists(path)) return NotFound();
            return PhysicalFile(path, r["Mime"].ToString()!);
        }

        [HttpDelete("api/tratamento/foto/{fotoId:int}")]
        public IActionResult ExcluirFoto(int fotoId)
        {
            using var conn = new SqlConnection(Cs); conn.Open();
            string? arq;
            using (var c = new SqlCommand(@"SELECT f.Arquivo FROM TratamentoFotos f JOIN Diagnosticos d ON d.DiagnosticoId=f.DiagnosticoId
                WHERE f.FotoId=@f AND d.UsuarioId=@u", conn))
            {
                c.Parameters.AddWithValue("@f", fotoId); c.Parameters.AddWithValue("@u", Uid);
                arq = c.ExecuteScalar() as string;
            }
            if (arq == null) return NotFound();
            using (var d = new SqlCommand("DELETE FROM TratamentoFotos WHERE FotoId=@f", conn)) { d.Parameters.AddWithValue("@f", fotoId); d.ExecuteNonQuery(); }
            try { System.IO.File.Delete(Path.Combine(Pasta, Path.GetFileName(arq))); } catch { }
            return Ok(new { sucesso = true });
        }
    }
}
