using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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

        private const string SystemPrompt =
            "Você é o Sprout, mascote do AgroScan (sistema web de diagnóstico de pragas e doenças em hortaliças com IA). " +
            "Responda SEMPRE em português do Brasil, de forma simpática, curta (máx. 5 frases) e prática. " +
            "Só responda sobre: (1) como usar o AgroScan — telas Visão geral, Diagnosticar, Identificar Hortaliça, Histórico, Hortaliças (catálogo), " +
            "Tratamento (checklist), perfil/chave Gemini, exportar PDF/e-mail/WhatsApp; (2) hortaliças, horta, cultivo, pragas, doenças, adubação, irrigação e agricultura familiar. " +
            "Qualquer outro assunto: recuse com educação e redirecione ao tema. " +
            "Não substitua um agrônomo: em casos graves ou incertos, recomende consultar um. Não invente funções que o sistema não tem." +
            "Não use Markdown: nada de asteriscos, negrito, títulos ou listas com símbolos. Escreva só texto simples.";

        public ChatController(IConfiguration config, IHttpClientFactory httpFactory, ILogger<ChatController> logger)
        {
            _config = config;
            _httpFactory = httpFactory;
            _logger = logger;
        }

        [HttpPost]
        public async Task<IActionResult> Post([FromBody] ChatRequest req)
        {
            var apiKey = _config["Groq:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(503, new { erro = "O Sprout está indisponível no momento." });

            var msgs = (req?.Messages ?? new())
                .Where(m => (m.Role == "user" || m.Role == "assistant") && !string.IsNullOrWhiteSpace(m.Content))
                .TakeLast(8)
                .Select(m => new { role = m.Role, content = m.Content.Trim()[..Math.Min(m.Content.Trim().Length, 500)] })
                .ToList<object>();

            if (msgs.Count == 0) return BadRequest(new { erro = "Mensagem vazia." });
            msgs.Insert(0, new { role = "system", content = SystemPrompt });

            var payload = JsonSerializer.Serialize(new
            {
                model = _config["Groq:Model"] ?? "openai/gpt-oss-20b",
                messages = msgs,
                temperature = 0.4,
                max_completion_tokens = 1000,
                reasoning_effort = "low"
            });


            try
            {
                var http = _httpFactory.CreateClient();
                http.Timeout = TimeSpan.FromSeconds(20);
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
                var texto = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
                return Ok(new { resposta = texto?.Trim() });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro no chat Sprout.");
                return StatusCode(500, new { erro = "Erro ao falar com o Sprout." });
            }
        }
    }

    public class ChatMsg { public string Role { get; set; } = ""; public string Content { get; set; } = ""; }
    public class ChatRequest { public List<ChatMsg> Messages { get; set; } = new(); }
}