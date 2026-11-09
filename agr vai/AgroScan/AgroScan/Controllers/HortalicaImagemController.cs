using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace AgroScan.Controllers
{
    // Foto da hortaliça no catálogo. Arquivo em App_Data/hortalicas; banco guarda só o nome.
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

        // GET api/hortalicas/imagens -> ids das hortaliças do usuário que têm foto
        [HttpGet("imagens")]
        public IActionResult Ids()
        {
            var l = new List<int>();
            using var conn = new SqlConnection(Cs); conn.Open();
            using var c = new SqlCommand("SELECT HortalicaId FROM Hortalicas WHERE UsuarioId=@u AND ImagemArquivo IS NOT NULL", conn);
            c.Parameters.AddWithValue("@u", Uid);
            using var r = c.ExecuteReader();
            while (r.Read()) l.Add((int)r[0]);
            return Ok(l);
        }

        [HttpGet("{id:int}/imagem")]
        public IActionResult Baixar(int id)
        {
            using var conn = new SqlConnection(Cs); conn.Open();
            using var c = new SqlCommand("SELECT ImagemArquivo,ImagemMime FROM Hortalicas WHERE HortalicaId=@i AND UsuarioId=@u AND ImagemArquivo IS NOT NULL", conn);
            c.Parameters.AddWithValue("@i", id); c.Parameters.AddWithValue("@u", Uid);
            using var r = c.ExecuteReader();
            if (!r.Read()) return NotFound();
            var p = Path.Combine(Pasta, Path.GetFileName(r[0].ToString()!));
            return System.IO.File.Exists(p) ? PhysicalFile(p, r[1].ToString()!) : NotFound();
        }

        [HttpPost("{id:int}/imagem")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> Enviar(int id, IFormFile imagem)
        {
            if (imagem == null || imagem.Length == 0) return BadRequest(new { erro = "Nenhuma imagem enviada." });
            if (imagem.Length > 4 * 1024 * 1024) return BadRequest(new { erro = "Imagem muito grande (máx. 4 MB)." });
            var mime = (imagem.ContentType ?? "").ToLowerInvariant();
            var ext = mime switch { "image/jpeg" => ".jpg", "image/png" => ".png", "image/webp" => ".webp", _ => "" };
            if (ext == "") return BadRequest(new { erro = "Use JPG, PNG ou WEBP." });

            using var conn = new SqlConnection(Cs); conn.Open();
            string? antigo;
            using (var s = new SqlCommand("SELECT ImagemArquivo FROM Hortalicas WHERE HortalicaId=@i AND UsuarioId=@u", conn))
            {
                s.Parameters.AddWithValue("@i", id); s.Parameters.AddWithValue("@u", Uid);
                using var r = s.ExecuteReader();
                if (!r.Read()) return NotFound(new { erro = "Hortaliça não encontrada." });
                antigo = r[0] as string;
            }
            Directory.CreateDirectory(Pasta);
            var nome = Guid.NewGuid().ToString("N") + ext;
            await using (var fs = System.IO.File.Create(Path.Combine(Pasta, nome))) await imagem.CopyToAsync(fs);
            using (var u = new SqlCommand("UPDATE Hortalicas SET ImagemArquivo=@a,ImagemMime=@m WHERE HortalicaId=@i AND UsuarioId=@u", conn))
            {
                u.Parameters.AddWithValue("@a", nome); u.Parameters.AddWithValue("@m", mime);
                u.Parameters.AddWithValue("@i", id); u.Parameters.AddWithValue("@u", Uid);
                u.ExecuteNonQuery();
            }
            if (antigo != null) try { System.IO.File.Delete(Path.Combine(Pasta, Path.GetFileName(antigo))); } catch { }
            return Ok(new { sucesso = true });
        }

        [HttpDelete("{id:int}/imagem")]
        public IActionResult Remover(int id)
        {
            using var conn = new SqlConnection(Cs); conn.Open();
            string? antigo;
            using (var s = new SqlCommand("SELECT ImagemArquivo FROM Hortalicas WHERE HortalicaId=@i AND UsuarioId=@u", conn))
            {
                s.Parameters.AddWithValue("@i", id); s.Parameters.AddWithValue("@u", Uid);
                antigo = s.ExecuteScalar() as string;
            }
            using (var u = new SqlCommand("UPDATE Hortalicas SET ImagemArquivo=NULL,ImagemMime=NULL WHERE HortalicaId=@i AND UsuarioId=@u", conn))
            { u.Parameters.AddWithValue("@i", id); u.Parameters.AddWithValue("@u", Uid); if (u.ExecuteNonQuery() == 0) return NotFound(); }
            if (antigo != null) try { System.IO.File.Delete(Path.Combine(Pasta, Path.GetFileName(antigo))); } catch { }
            return Ok(new { sucesso = true });
        }
    }
}
