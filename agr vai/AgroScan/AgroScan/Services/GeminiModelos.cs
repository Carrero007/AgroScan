using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AgroScan.Services
{
    /// <summary>Descobre, pela própria chave, o melhor modelo Gemini Flash disponível.</summary>
    public static class GeminiModelos
    {
        private static readonly ConcurrentDictionary<string, (List<string> lista, DateTime exp)> CacheLista = new();
        private static readonly Regex Rx = new(@"^gemini-(\d+(?:\.\d+)?)-flash(-preview[\w\-]*)?$", RegexOptions.Compiled);

        private static string Hash(string k) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(k)));

        /// <summary>Consulta a API. Retorna status e a lista de modelos Flash utilizáveis, do melhor para o pior.</summary>
        public static async Task<(HttpStatusCode status, List<string> modelos)> ListarTodosAsync(HttpClient http, string key)
        {
            var lista = new List<(string nome, double score)>();
            using var rq = new HttpRequestMessage(HttpMethod.Get,
                "https://generativelanguage.googleapis.com/v1beta/models?pageSize=1000");
            rq.Headers.Add("x-goog-api-key", key);
            using var resp = await http.SendAsync(rq);
            if (!resp.IsSuccessStatusCode) return (resp.StatusCode, new());

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            if (!doc.RootElement.TryGetProperty("models", out var models)) return (resp.StatusCode, new());

            foreach (var m in models.EnumerateArray())
            {
                var nome = (m.GetProperty("name").GetString() ?? "").Replace("models/", "");
                var match = Rx.Match(nome);
                if (!match.Success) continue;
                if (!m.TryGetProperty("supportedGenerationMethods", out var met)
                    || !met.EnumerateArray().Any(x => x.GetString() == "generateContent")) continue;
                lista.Add((nome, double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)
                                 + (match.Groups[2].Success ? 0 : 0.001)));
            }
            return (resp.StatusCode, lista.OrderByDescending(x => x.score).Select(x => x.nome).ToList());
        }

        // Usado pelo UsuarioController: devolve só o melhor.
        public static async Task<(HttpStatusCode status, string? modelo)> ListarAsync(HttpClient http, string key)
        {
            var (s, l) = await ListarTodosAsync(http, key);
            return (s, l.FirstOrDefault());
        }

        /// <summary>Modelos a tentar com essa chave, em ordem (cache 6h). Sempre termina no fallback.</summary>
        public static async Task<List<string>> ResolverListaAsync(HttpClient http, string key, string fallback)
        {
            var h = Hash(key);
            if (CacheLista.TryGetValue(h, out var c) && c.exp > DateTime.UtcNow) return c.lista;
            var lista = new List<string>();
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var (_, l) = await ListarTodosAsync(http, key).WaitAsync(cts.Token);
                lista = l;
            }
            catch { }
            if (!lista.Contains(fallback)) lista.Add(fallback);
            if (lista.Count > 1) CacheLista[h] = (lista, DateTime.UtcNow.AddHours(6));
            return lista;
        }
    }
}