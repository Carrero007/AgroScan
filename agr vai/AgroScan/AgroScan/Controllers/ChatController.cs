using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace AgroScan.Controllers
{
    [ApiController]
    [Route("api/chat")]
    [Authorize]
    public class ChatController : ControllerBase
    {
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpFactory;
        private readonly ILogger<ChatController> _logger;
        private string Cs => _config.GetConnectionString("DefaultConnection")!;
        private int Uid => int.TryParse(User.FindFirst("sub")?.Value, out var i) ? i : 0;
        private const int DiasRetencao = 3;

        private const string SystemPrompt =
            "Você é o Sprout, mascote e assistente do AgroScan (sistema web de diagnóstico de pragas e doenças em hortaliças com IA). " +
            "Responda SEMPRE em português do Brasil, de forma simpática, clara e prática, em até 6 frases curtas. Texto simples, sem Markdown (sem asteriscos, títulos ou símbolos de lista); se precisar enumerar, use 'primeiro, segundo...' ou linhas começando com um hífen simples.\n" +
            "VOCÊ DEVE RESPONDER, com conteúdo útil e direto, qualquer pergunta sobre: horta e hortaliças, plantio, adubação e adubos (orgânica e mineral, composto, esterco, húmus, calagem, NPK), solo e pH, irrigação, poda, colheita, pragas, doenças, receitas agroecológicas (calda bordalesa, extrato de neem etc.), clima na lavoura e agricultura familiar. Esses temas NUNCA devem ser recusados.\n" +
            "Também explique o uso do AgroScan: Visão geral, Diagnosticar (escolher hortaliça do catálogo, enviar foto, contexto opcional, Analisar com IA, salvar no histórico), Identificar Hortaliça, Histórico (detalhes, PDF, e-mail, WhatsApp), Hortaliças (catálogo, fotos), Tratamento (checklist, fotos de evolução, marcar como curada) e perfil (nome, CEP, chave do Gemini).\n" +
            "Só recuse assuntos totalmente alheios (política, programação, esportes etc.), em uma frase, e puxe de volta para a horta. " +
            "Dê doses e quantidades aproximadas quando pedirem (ex.: quanto de esterco por m²), avisando que variam conforme solo e cultura. Em casos graves ou incertos, sugira consultar um agrônomo. Não invente funções que o sistema não tem. Nunca repita uma recusa anterior: se a pergunta for sobre cultivo, responda.";

        public ChatController(IConfiguration config, IHttpClientFactory httpFactory, ILogger<ChatController> logger)
        { _config = config; _httpFactory = httpFactory; _logger = logger; }

        private void Expurgar(SqlConnection c)
        {
            using var d = new SqlCommand("DELETE FROM ChatSessoes WHERE UltimaAtividade < DATEADD(DAY,-@d,GETDATE())", c);
            d.Parameters.AddWithValue("@d", DiasRetencao);
            d.ExecuteNonQuery();
        }
        private bool Dono(SqlConnection c, int sid)
        {
            using var q = new SqlCommand("SELECT COUNT(1) FROM ChatSessoes WHERE SessaoId=@s AND UsuarioId=@u", c);
            q.Parameters.AddWithValue("@s", sid); q.Parameters.AddWithValue("@u", Uid);
            return (int)q.ExecuteScalar()! > 0;
        }

        [HttpGet("sessoes")]
        public IActionResult Listar()
        {
            using var c = new SqlConnection(Cs); c.Open(); Expurgar(c);
            var l = new List<object>();
            using var q = new SqlCommand("SELECT SessaoId,Titulo,UltimaAtividade FROM ChatSessoes WHERE UsuarioId=@u ORDER BY UltimaAtividade DESC", c);
            q.Parameters.AddWithValue("@u", Uid);
            using var r = q.ExecuteReader();
            while (r.Read()) l.Add(new { id = (int)r[0], titulo = r[1].ToString(), ultimaAtividade = (DateTime)r[2] });
            return Ok(new { diasRetencao = DiasRetencao, sessoes = l });
        }

        [HttpPost("sessoes")]
        public IActionResult Nova()
        {
            using var c = new SqlConnection(Cs); c.Open();
            using var q = new SqlCommand("INSERT INTO ChatSessoes(UsuarioId) OUTPUT INSERTED.SessaoId VALUES(@u)", c);
            q.Parameters.AddWithValue("@u", Uid);
            return Ok(new { id = (int)q.ExecuteScalar()! });
        }

        [HttpGet("sessoes/{id:int}")]
        public IActionResult Mensagens(int id)
        {
            using var c = new SqlConnection(Cs); c.Open();
            if (!Dono(c, id)) return NotFound();
            var l = new List<object>();
            using var q = new SqlCommand("SELECT Role,Conteudo FROM ChatMensagens WHERE SessaoId=@s ORDER BY MensagemId", c);
            q.Parameters.AddWithValue("@s", id);
            using var r = q.ExecuteReader();
            while (r.Read()) l.Add(new { role = r[0].ToString(), content = r[1].ToString() });
            return Ok(l);
        }

        [HttpDelete("sessoes/{id:int}")]
        public IActionResult Excluir(int id)
        {
            using var c = new SqlConnection(Cs); c.Open();
            using var q = new SqlCommand("DELETE FROM ChatSessoes WHERE SessaoId=@s AND UsuarioId=@u", c);
            q.Parameters.AddWithValue("@s", id); q.Parameters.AddWithValue("@u", Uid);
            return q.ExecuteNonQuery() == 0 ? NotFound() : Ok(new { sucesso = true });
        }

        [HttpPost("sessoes/{id:int}/mensagens")]
        public async Task<IActionResult> Enviar(int id, [FromBody] ChatEnvio req)
        {
            var apiKey = _config["Groq:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(503, new { erro = "O Sprout está indisponível no momento." });
            var txt = (req?.Texto ?? "").Trim();
            if (txt.Length == 0) return BadRequest(new { erro = "Mensagem vazia." });
            if (txt.Length > 600) txt = txt[..600];

            var hist = new List<(string role, string content)>();
            using (var c = new SqlConnection(Cs))
            {
                c.Open();
                if (!Dono(c, id)) return NotFound(new { erro = "Conversa não encontrada ou expirada." });
                using var q = new SqlCommand("SELECT TOP 10 Role,Conteudo FROM ChatMensagens WHERE SessaoId=@s ORDER BY MensagemId DESC", c);
                q.Parameters.AddWithValue("@s", id);
                using var r = q.ExecuteReader();
                while (r.Read()) hist.Insert(0, (r[0].ToString()!, r[1].ToString()!));
            }

            var msgs = new List<object> { new { role = "system", content = SystemPrompt } };
            // ignora respostas antigas de recusa para não "contaminar" o contexto
            foreach (var (role, content) in hist)
                if (!(role == "assistant" && content.StartsWith("Desculpe, mas não")))
                    msgs.Add(new { role, content });
            msgs.Add(new { role = "user", content = txt });

            var payload = JsonSerializer.Serialize(new
            {
                model = _config["Groq:Model"] ?? "openai/gpt-oss-20b",
                messages = msgs,
                temperature = 0.5,
                max_completion_tokens = 1500,
                reasoning_effort = "medium"
            });

            try
            {
                var http = _httpFactory.CreateClient();
                http.Timeout = TimeSpan.FromSeconds(30);
                using var rq = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions");
                rq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                rq.Content = new StringContent(payload, Encoding.UTF8, "application/json");
                var resp = await http.SendAsync(rq);
                var raw = await resp.Content.ReadAsStringAsync();
                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Groq {Status}: {Body}", (int)resp.StatusCode, raw);
                    return StatusCode(resp.StatusCode == System.Net.HttpStatusCode.TooManyRequests ? 429 : 502,
                        new { erro = "O Sprout está ocupado. Tente de novo em instantes." });
                }
                using var doc = JsonDocument.Parse(raw);
                var resposta = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()?.Trim();
                if (string.IsNullOrWhiteSpace(resposta)) return StatusCode(502, new { erro = "O Sprout não conseguiu responder. Tente reformular." });

                using var c = new SqlConnection(Cs); c.Open();
                void Ins(string role, string t)
                {
                    using var i = new SqlCommand("INSERT INTO ChatMensagens(SessaoId,Role,Conteudo) VALUES(@s,@r,@t)", c);
                    i.Parameters.AddWithValue("@s", id); i.Parameters.AddWithValue("@r", role); i.Parameters.AddWithValue("@t", t);
                    i.ExecuteNonQuery();
                }
                Ins("user", txt); Ins("assistant", resposta);
                using var u = new SqlCommand(@"UPDATE ChatSessoes SET UltimaAtividade=GETDATE(),
                    Titulo=CASE WHEN Titulo='Nova conversa' THEN @t ELSE Titulo END WHERE SessaoId=@s", c);
                u.Parameters.AddWithValue("@s", id);
                u.Parameters.AddWithValue("@t", txt.Length > 40 ? txt[..40] + "…" : txt);
                u.ExecuteNonQuery();
                return Ok(new { resposta });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro no chat Sprout.");
                return StatusCode(500, new { erro = "Erro ao falar com o Sprout." });
            }
        }
    }

    public class ChatEnvio { public string? Texto { get; set; } }
}