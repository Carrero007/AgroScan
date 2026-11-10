using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace AgroScan.Controllers
{
    // Foto da hortaliça guardada direto no banco (Hortalicas.ImagemDados). Pasta só como fallback de fotos antigas.
    [ApiController]
    [Authorize]
    [Route("api/hortalicas")]
    public class HortalicaImagemController : ControllerBase
    {
        private readonly IConfiguration _c;
        private readonly IWebHostEnvironment _env;
        public HortalicaImagemController(IConfiguration c, IWebHostEnvironment env) { _c = c; _env = env; }
        private int Uid => int.TryParse(User.FindFirst("sub")?.Value, out var i) ? i : 0;
        private string Cs => _c.GetConnectionString("DefaultConnection")!;
        private string Pasta => Path.Combine(_env.ContentRootPath, "App_Data", "hortalicas");

        [HttpGet("imagens")]
        public IActionResult Ids()
        {
            var l = new List<int>();
            using var conn = new SqlConnection(Cs); conn.Open();
            using var c = new SqlCommand("SELECT HortalicaId FROM Hortalicas WHERE UsuarioId=@u AND (ImagemDados IS NOT NULL OR ImagemArquivo IS NOT NULL)", conn);
            c.Parameters.AddWithValue("@u", Uid);
            using var r = c.ExecuteReader();
            while (r.Read()) l.Add((int)r[0]);
            return Ok(l);
        }

        [HttpGet("{id:int}/imagem")]
        public IActionResult Baixar(int id)
        {
            using var conn = new SqlConnection(Cs); conn.Open();
            using var c = new SqlCommand("SELECT ImagemDados,ImagemMime,ImagemArquivo FROM Hortalicas WHERE HortalicaId=@i AND UsuarioId=@u", conn);
            c.Parameters.AddWithValue("@i", id); c.Parameters.AddWithValue("@u", Uid);
            using var r = c.ExecuteReader();
            if (!r.Read()) return NotFound();
            var mime = r["ImagemMime"] as string ?? "image/jpeg";
            if (r["ImagemDados"] is byte[] b) return File(b, mime);
            if (r["ImagemArquivo"] is string a && a != "")
            {
                var p = Path.Combine(Pasta, Path.GetFileName(a));
                if (System.IO.File.Exists(p)) return PhysicalFile(p, mime);
            }
            return NotFound();
        }

        [HttpPost("{id:int}/imagem")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> Enviar(int id, IFormFile imagem)
        {
            if (imagem == null || imagem.Length == 0) return BadRequest(new { erro = "Nenhuma imagem enviada." });
            if (imagem.Length > 4 * 1024 * 1024) return BadRequest(new { erro = "Imagem muito grande (máx. 4 MB)." });
            var mime = (imagem.ContentType ?? "").ToLowerInvariant();
            if (mime != "image/jpeg" && mime != "image/png" && mime != "image/webp") return BadRequest(new { erro = "Use JPG, PNG ou WEBP." });
            using var ms = new MemoryStream(); await imagem.CopyToAsync(ms);

            using var conn = new SqlConnection(Cs); conn.Open();
            string? antigo;
            using (var s = new SqlCommand("SELECT ImagemArquivo FROM Hortalicas WHERE HortalicaId=@i AND UsuarioId=@u", conn))
            {
                s.Parameters.AddWithValue("@i", id); s.Parameters.AddWithValue("@u", Uid);
                using var r = s.ExecuteReader();
                if (!r.Read()) return NotFound(new { erro = "Hortaliça não encontrada." });
                antigo = r[0] as string;
            }
            using (var u = new SqlCommand("UPDATE Hortalicas SET ImagemDados=@d,ImagemMime=@m,ImagemArquivo=NULL WHERE HortalicaId=@i AND UsuarioId=@u", conn))
            {
                u.Parameters.Add("@d", SqlDbType.VarBinary, -1).Value = ms.ToArray();
                u.Parameters.AddWithValue("@m", mime);
                u.Parameters.AddWithValue("@i", id); u.Parameters.AddWithValue("@u", Uid);
                u.ExecuteNonQuery();
            }
            if (!string.IsNullOrEmpty(antigo)) try { System.IO.File.Delete(Path.Combine(Pasta, Path.GetFileName(antigo))); } catch { }
            return Ok(new { sucesso = true });
        }

        [HttpDelete("{id:int}/imagem")]
        public IActionResult Remover(int id)
        {
            using var conn = new SqlConnection(Cs); conn.Open();
            using var u = new SqlCommand("UPDATE Hortalicas SET ImagemDados=NULL,ImagemArquivo=NULL,ImagemMime=NULL WHERE HortalicaId=@i AND UsuarioId=@u", conn);
            u.Parameters.AddWithValue("@i", id); u.Parameters.AddWithValue("@u", Uid);
            return u.ExecuteNonQuery() == 0 ? NotFound() : Ok(new { sucesso = true });
        }
    }
}
