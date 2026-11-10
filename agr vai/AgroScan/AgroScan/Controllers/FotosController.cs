using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace AgroScan.Controllers
{
    // Fotos de tratamento (no banco), foto do diagnóstico e tratamentos ativos por hortaliça.
    [ApiController]
    [Authorize]
    public class FotosController : ControllerBase
    {
        private readonly IConfiguration _c;
        private readonly IWebHostEnvironment _env;
        public FotosController(IConfiguration c, IWebHostEnvironment env) { _c = c; _env = env; }
        private int Uid => int.TryParse(User.FindFirst("sub")?.Value, out var i) ? i : 0;
        private string Cs => _c.GetConnectionString("DefaultConnection")!;
        private static string? S(SqlDataReader r, string c) => r[c] == DBNull.Value ? null : r[c].ToString();

        private bool Dono(SqlConnection conn, int diagId)
        {
            using var c = new SqlCommand("SELECT COUNT(1) FROM Diagnosticos WHERE DiagnosticoId=@d AND UsuarioId=@u", conn);
            c.Parameters.AddWithValue("@d", diagId); c.Parameters.AddWithValue("@u", Uid);
            return (int)c.ExecuteScalar()! > 0;
        }

        [HttpGet("api/hortalicas/tratamentos-ativos")]
        public IActionResult Ativos()
        {
            var l = new List<object>();
            using var conn = new SqlConnection(Cs); conn.Open();
            using var c = new SqlCommand("SELECT HortalicaId, MAX(DiagnosticoId) FROM Diagnosticos WHERE UsuarioId=@u AND ISNULL(StatusTratamento,'') <> 'curada' AND HortalicaId IS NOT NULL GROUP BY HortalicaId", conn);
            c.Parameters.AddWithValue("@u", Uid);
            using var r = c.ExecuteReader();
            while (r.Read()) l.Add(new { hortalicaId = (int)r[0], diagnosticoId = (int)r[1] });
            return Ok(l);
        }

        [HttpGet("api/tratamento/{diagnosticoId:int}/imagem")]
        public IActionResult ImagemDiagnostico(int diagnosticoId)
        {
            using var conn = new SqlConnection(Cs); conn.Open();
            using var c = new SqlCommand("SELECT ImagemBase64 FROM Diagnosticos WHERE DiagnosticoId=@d AND UsuarioId=@u", conn);
            c.Parameters.AddWithValue("@d", diagnosticoId); c.Parameters.AddWithValue("@u", Uid);
            var v = c.ExecuteScalar() as string;
            if (string.IsNullOrWhiteSpace(v)) return NotFound();
            var i = v.IndexOf(',');
            if (v.StartsWith("data:") && i >= 0) v = v[(i + 1)..];
            try { return File(Convert.FromBase64String(v), "image/jpeg"); } catch { return NotFound(); }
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
            if (mime != "image/jpeg" && mime != "image/png" && mime != "image/webp") return BadRequest(new { erro = "Use JPG, PNG ou WEBP." });
            using var ms = new MemoryStream(); await foto.CopyToAsync(ms);

            using var conn = new SqlConnection(Cs); conn.Open();
            if (!Dono(conn, diagnosticoId)) return NotFound(new { erro = "Diagnóstico não encontrado." });
            using (var cc = new SqlCommand("SELECT COUNT(1) FROM TratamentoFotos WHERE DiagnosticoId=@d", conn))
            {
                cc.Parameters.AddWithValue("@d", diagnosticoId);
                if ((int)cc.ExecuteScalar()! >= 30) return BadRequest(new { erro = "Limite de 30 fotos por tratamento." });
            }
            if (legenda != null && legenda.Length > 200) legenda = legenda[..200];
            using var ins = new SqlCommand("INSERT INTO TratamentoFotos(DiagnosticoId,Arquivo,Mime,Legenda,Dados) OUTPUT INSERTED.FotoId VALUES(@d,'',@m,@l,@b)", conn);
            ins.Parameters.AddWithValue("@d", diagnosticoId); ins.Parameters.AddWithValue("@m", mime);
            ins.Parameters.AddWithValue("@l", (object?)legenda ?? DBNull.Value);
            ins.Parameters.Add("@b", SqlDbType.VarBinary, -1).Value = ms.ToArray();
            return Ok(new { sucesso = true, fotoId = (int)ins.ExecuteScalar()! });
        }

        [HttpGet("api/tratamento/foto/{fotoId:int}")]
        public IActionResult BaixarFoto(int fotoId)
        {
            using var conn = new SqlConnection(Cs); conn.Open();
            using var c = new SqlCommand(@"SELECT f.Dados,f.Mime,f.Arquivo FROM TratamentoFotos f JOIN Diagnosticos d ON d.DiagnosticoId=f.DiagnosticoId
                WHERE f.FotoId=@f AND d.UsuarioId=@u", conn);
            c.Parameters.AddWithValue("@f", fotoId); c.Parameters.AddWithValue("@u", Uid);
            using var r = c.ExecuteReader();
            if (!r.Read()) return NotFound();
            var mime = r["Mime"].ToString()!;
            if (r["Dados"] is byte[] b) return File(b, mime);
            var a = r["Arquivo"] as string;
            if (!string.IsNullOrEmpty(a))
            {
                var p = Path.Combine(_env.ContentRootPath, "App_Data", "fotos", Path.GetFileName(a));
                if (System.IO.File.Exists(p)) return PhysicalFile(p, mime);
            }
            return NotFound();
        }

        [HttpDelete("api/tratamento/foto/{fotoId:int}")]
        public IActionResult ExcluirFoto(int fotoId)
        {
            using var conn = new SqlConnection(Cs); conn.Open();
            string? arq;
            using (var c = new SqlCommand(@"SELECT ISNULL(f.Arquivo,'') FROM TratamentoFotos f JOIN Diagnosticos d ON d.DiagnosticoId=f.DiagnosticoId
                WHERE f.FotoId=@f AND d.UsuarioId=@u", conn))
            {
                c.Parameters.AddWithValue("@f", fotoId); c.Parameters.AddWithValue("@u", Uid);
                arq = c.ExecuteScalar() as string;
            }
            if (arq == null) return NotFound();
            using (var d = new SqlCommand("DELETE FROM TratamentoFotos WHERE FotoId=@f", conn)) { d.Parameters.AddWithValue("@f", fotoId); d.ExecuteNonQuery(); }
            if (arq != "") try { System.IO.File.Delete(Path.Combine(_env.ContentRootPath, "App_Data", "fotos", Path.GetFileName(arq))); } catch { }
            return Ok(new { sucesso = true });
        }
    }
}
