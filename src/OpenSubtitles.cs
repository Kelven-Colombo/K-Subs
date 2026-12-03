using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace KSubs
{
    public class ErroApi : Exception
    {
        public int Status { get; }
        public ErroApi(int status, string mensagem) : base(mensagem) { Status = status; }
    }

    /// <summary>Uma legenda encontrada na busca.</summary>
    public class Legenda
    {
        public string Id;
        public long FileId;
        public string NomeArquivo;
        public string Release;
        public string Idioma;
        public long Downloads;
        public double Nota;
        public long Votos;
        public bool Confiavel;
        public bool ParaSurdos;
        public bool TraduzidaPorIA;
        public bool TraducaoAutomatica;
        public bool SoPartesEstrangeiras;
        public bool BateHash;
        public double Fps;
        public int Cds = 1;
        public string Enviador;
        public string Url;
        public string TituloFilme;
        /// <summary>Nome da série (só em episódios; TituloFilme é o nome do episódio).</summary>
        public string TituloSerie;
        public string TituloObra => !string.IsNullOrWhiteSpace(TituloSerie) ? TituloSerie : TituloFilme;
        public int? Ano;
        public int? Temporada;
        public int? Episodio;
        public DateTime? Envio;

        // Preenchidos pelo ranking
        public double Pontos;
        public List<string> Motivos = new List<string>();

        public string Nome => !string.IsNullOrWhiteSpace(Release) ? Release : NomeArquivo;

        public static Legenda DeJson(Dictionary<string, object> d)
        {
            var a = d.Objeto("attributes");
            if (a == null) return null;
            var arquivos = a.Lista("files").ToList();
            if (arquivos.Count == 0) return null;
            var f = a.Objeto("feature_details");
            var enviador = a.Objeto("uploader");

            var l = new Legenda
            {
                Id = d.Texto("id"),
                FileId = arquivos[0].Inteiro("file_id") ?? 0,
                NomeArquivo = arquivos[0].Texto("file_name"),
                Release = a.Texto("release"),
                Idioma = a.Texto("language").ToLowerInvariant(), // a API devolve "pt-BR"
                Downloads = a.Inteiro("download_count") ?? 0,
                Nota = a.Numero("ratings"),
                Votos = a.Inteiro("votes") ?? 0,
                Confiavel = a.Booleano("from_trusted"),
                ParaSurdos = a.Booleano("hearing_impaired"),
                TraduzidaPorIA = a.Booleano("ai_translated"),
                TraducaoAutomatica = a.Booleano("machine_translated"),
                SoPartesEstrangeiras = a.Booleano("foreign_parts_only"),
                BateHash = a.Booleano("moviehash_match"),
                Fps = a.Numero("fps"),
                Cds = (int)(a.Inteiro("nb_cd") ?? arquivos.Count),
                Enviador = enviador.Texto("name"),
                Url = a.Texto("url"),
                TituloFilme = System.Net.WebUtility.HtmlDecode(f.Texto("title")), // vem com "&amp;"
                TituloSerie = System.Net.WebUtility.HtmlDecode(f.Texto("parent_title")),
                Ano = (int?)f.Inteiro("year"),
                Temporada = (int?)f.Inteiro("season_number"),
                Episodio = (int?)f.Inteiro("episode_number"),
            };
            if (DateTime.TryParse(a.Texto("upload_date"), out var envio)) l.Envio = envio;
            if (l.FileId == 0) return null;
            return l;
        }
    }

    public class PedidoDownload
    {
        public string Link;
        public string NomeArquivo;
        public int? Restantes;
        public string Renovacao;
    }

    public class ResultadoLogin
    {
        public string Token;
        public string BaseUrl;
        public int? DownloadsPermitidos;
        public string Nivel;
        public bool Vip;
    }

    /// <summary>Cliente da API REST do OpenSubtitles (api.opensubtitles.com/api/v1).</summary>
    public class OpenSubtitlesClient
    {
        public const string UserAgent = "KSubs v1.0";
        public const string ApiPadrao = "https://api.opensubtitles.com/api/v1";

        static readonly HttpClient Http = new HttpClient(new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            AllowAutoRedirect = true,
        })
        { Timeout = TimeSpan.FromSeconds(40) };

        readonly string apiKey;
        public string Token;
        public string BaseUrlDownload = ApiPadrao;

        public OpenSubtitlesClient(string apiKey) { this.apiKey = (apiKey ?? "").Trim(); }

        async Task<Dictionary<string, object>> Enviar(HttpMethod metodo, string url, object corpo, bool comToken)
        {
            for (int tentativa = 0; ; tentativa++)
            {
                using (var req = new HttpRequestMessage(metodo, url))
                {
                    req.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
                    req.Headers.TryAddWithoutValidation("Api-Key", apiKey);
                    req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    if (comToken && !string.IsNullOrEmpty(Token))
                        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
                    if (corpo != null)
                    {
                        req.Content = new StringContent(Json.Escrever(corpo), Encoding.UTF8);
                        req.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                    }

                    HttpResponseMessage resp;
                    try { resp = await Http.SendAsync(req).ConfigureAwait(false); }
                    catch (TaskCanceledException) { throw new ErroApi(0, "O OpenSubtitles demorou demais para responder. Tente de novo."); }
                    catch (HttpRequestException ex) { throw new ErroApi(0, "Sem conexão com o OpenSubtitles: " + (ex.InnerException?.Message ?? ex.Message)); }

                    using (resp)
                    {
                        int status = (int)resp.StatusCode;
                        var texto = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

                        // Limite de requisições por segundo: espera e tenta de novo
                        if ((status == 429 || status == 503) && tentativa < 3)
                        {
                            await Task.Delay(1200 * (tentativa + 1)).ConfigureAwait(false);
                            continue;
                        }

                        Dictionary<string, object> json = null;
                        try { json = Json.Ler(texto); } catch { }

                        if (!resp.IsSuccessStatusCode)
                            throw new ErroApi(status, TraduzirErro(status, json));
                        if (json == null)
                            throw new ErroApi(status, "Resposta inesperada do OpenSubtitles.");
                        return json;
                    }
                }
            }
        }

        static string TraduzirErro(int status, Dictionary<string, object> json)
        {
            var detalhe = json.Texto("message");
            var erros = json.Valor("errors") as System.Collections.IEnumerable;
            if (string.IsNullOrWhiteSpace(detalhe) && erros != null && !(erros is string))
                detalhe = string.Join("; ", erros.Cast<object>().Select(Convert.ToString));

            string msg;
            switch (status)
            {
                case 400: msg = "Requisição recusada pelo OpenSubtitles."; break;
                case 401: msg = "Usuário/senha incorretos ou login expirado."; break;
                case 403: msg = "Acesso negado. Confira se a API Key está correta."; break;
                case 406: msg = "Limite de downloads do dia atingido."; break;
                case 410: msg = "Link de download expirado."; break;
                case 429: msg = "Muitas requisições seguidas. Espere alguns segundos."; break;
                case 500: case 502: case 503: case 504: msg = "O OpenSubtitles está fora do ar ou instável no momento."; break;
                default: msg = $"Erro {status} do OpenSubtitles."; break;
            }
            return string.IsNullOrWhiteSpace(detalhe) ? msg : $"{msg}\n({detalhe.Trim()})";
        }

        /// <summary>
        /// GET /subtitles. Os parâmetros vão em ordem alfabética e minúsculos, como a API pede
        /// (senão ela responde com redirecionamento).
        /// </summary>
        public async Task<List<Legenda>> Buscar(IDictionary<string, string> parametros)
        {
            var query = string.Join("&", parametros
                .Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => kv.Key + "=" + Uri.EscapeDataString(kv.Value.Trim().ToLowerInvariant()).Replace("%20", "+")));

            var json = await Enviar(HttpMethod.Get, ApiPadrao + "/subtitles?" + query, null, false).ConfigureAwait(false);
            return json.Lista("data").Select(Legenda.DeJson).Where(l => l != null).ToList();
        }

        public async Task<ResultadoLogin> Login(string usuario, string senha)
        {
            var corpo = new Dictionary<string, object> { { "username", usuario }, { "password", senha } };
            var json = await Enviar(HttpMethod.Post, ApiPadrao + "/login", corpo, false).ConfigureAwait(false);
            var user = json.Objeto("user");
            var baseUrl = json.Texto("base_url");
            var r = new ResultadoLogin
            {
                Token = json.Texto("token"),
                BaseUrl = string.IsNullOrWhiteSpace(baseUrl) ? ApiPadrao : "https://" + baseUrl.Trim().TrimEnd('/') + "/api/v1",
                DownloadsPermitidos = (int?)user.Inteiro("allowed_downloads"),
                Nivel = user.Texto("level"),
                Vip = user.Booleano("vip"),
            };
            if (string.IsNullOrEmpty(r.Token)) throw new ErroApi(401, "O login não devolveu um token.");
            return r;
        }

        /// <summary>POST /download: devolve um link temporário (o download conta aqui).</summary>
        public async Task<PedidoDownload> PedirDownload(long fileId)
        {
            var corpo = new Dictionary<string, object> { { "file_id", fileId } };
            var json = await Enviar(HttpMethod.Post, BaseUrlDownload + "/download", corpo, true).ConfigureAwait(false);
            var link = json.Texto("link");
            if (string.IsNullOrWhiteSpace(link))
                throw new ErroApi(0, json.Texto("message") is string m && m.Length > 0 ? m : "O OpenSubtitles não devolveu o link do arquivo.");
            return new PedidoDownload
            {
                Link = link,
                NomeArquivo = json.Texto("file_name"),
                Restantes = (int?)json.Inteiro("remaining"),
                Renovacao = json.Texto("reset_time"),
            };
        }

        public async Task<byte[]> BaixarArquivo(string link)
        {
            using (var req = new HttpRequestMessage(HttpMethod.Get, link))
            {
                req.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
                using (var resp = await Http.SendAsync(req).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode)
                        throw new ErroApi((int)resp.StatusCode, $"Falha ao baixar o arquivo da legenda (erro {(int)resp.StatusCode}).");
                    return await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                }
            }
        }
    }
}
