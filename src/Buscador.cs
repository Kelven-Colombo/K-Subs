using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KSubs
{
    public class LegendaSalva
    {
        public string Caminho;
        public int? Restantes;
        public string Renovacao;
        public string Backup;
    }

    /// <summary>O que procurar: título/temporada/episódio/ano + idioma, e opcionalmente o arquivo de vídeo.</summary>
    public class Consulta
    {
        public string Titulo;
        public int? Ano;
        public int? Temporada;
        public int? Episodio;
        public string Idioma = "pt-br";
        /// <summary>Vídeo de referência (hash e nome do release). Pode ser null numa busca só por texto.</summary>
        public InfoArquivo Arquivo;

        public bool EhSerie => Temporada.HasValue && Episodio.HasValue;

        public static Consulta DoArquivo(InfoArquivo info, string idioma) => new Consulta
        {
            Titulo = info.Titulo,
            Ano = info.EhSerie ? null : info.Ano,
            Temporada = info.Temporada,
            Episodio = info.Episodio,
            Idioma = idioma,
            Arquivo = info,
        };

        public string Descricao
        {
            get
            {
                var s = Titulo ?? "";
                if (EhSerie) s += $" T{Temporada:00}E{Episodio:00}";
                else if (Ano.HasValue) s += $" ({Ano})";
                return s.Trim();
            }
        }
    }

    /// <summary>Busca, ordena pela melhor compatibilidade e salva a legenda.</summary>
    public class Buscador
    {
        readonly Config cfg;
        readonly OpenSubtitlesClient api;

        public Buscador(Config cfg)
        {
            this.cfg = cfg;
            api = new OpenSubtitlesClient(cfg.ApiKey);
        }

        string ParametroIdiomas(string idioma) =>
            idioma == "pt-br" && cfg.IncluirPtPt ? "pt-br,pt-pt" : idioma;

        public async Task<List<Legenda>> Buscar(Consulta c, IProgress<string> progresso = null)
        {
            var idiomas = ParametroIdiomas(c.Idioma);
            var info = c.Arquivo;
            var todas = new Dictionary<string, Legenda>();
            void juntar(IEnumerable<Legenda> ls) { foreach (var l in ls) if (!todas.ContainsKey(l.Id)) todas[l.Id] = l; }

            // 1) Pelo hash do arquivo: é a busca mais certeira (legenda feita para esse release exato)
            if (info?.Hash != null)
            {
                progresso?.Report("Procurando pelo hash do arquivo...");
                juntar(await api.Buscar(new Dictionary<string, string>
                {
                    ["languages"] = idiomas,
                    ["moviehash"] = info.Hash,
                }));
            }

            // 2) Pelo título (+ temporada/episódio ou ano)
            if (!string.IsNullOrWhiteSpace(c.Titulo))
            {
                progresso?.Report($"Procurando por \"{c.Descricao}\"...");
                var p = new Dictionary<string, string>
                {
                    ["languages"] = idiomas,
                    ["query"] = c.Titulo,
                };
                if (c.Temporada.HasValue) p["season_number"] = c.Temporada.ToString();
                if (c.Episodio.HasValue) p["episode_number"] = c.Episodio.ToString();
                if (c.EhSerie) p["type"] = "episode";
                else if (c.Ano.HasValue) p["year"] = c.Ano.ToString();

                var porTitulo = await api.Buscar(p);
                // Ano às vezes não bate (lançamento x estreia): tenta sem ele
                if (porTitulo.Count == 0 && p.Remove("year"))
                    porTitulo = await api.Buscar(p);
                juntar(porTitulo);
            }

            // 3) Último recurso: o nome inteiro do arquivo
            if (todas.Count == 0 && info != null)
            {
                progresso?.Report("Procurando pelo nome do arquivo...");
                juntar(await api.Buscar(new Dictionary<string, string>
                {
                    ["languages"] = idiomas,
                    ["query"] = InfoArquivo.Normalizar(info.NomeBase).Replace('.', ' ').Replace('_', ' '),
                }));
            }

            var lista = todas.Values.ToList();
            foreach (var l in lista) Ranking.Pontuar(l, c, cfg);
            Ranking.PenalizarOutrosTitulos(lista, c.Titulo);
            return lista
                .Where(l => l.Pontos > -2000)          // episódio errado, etc.
                .OrderByDescending(l => l.Pontos)
                .ThenByDescending(l => l.Downloads)
                .ToList();
        }

        async Task GarantirLogin()
        {
            if (!cfg.TemLogin) { api.Token = null; api.BaseUrlDownload = OpenSubtitlesClient.ApiPadrao; return; }

            if (string.IsNullOrEmpty(cfg.Token) || DateTime.Now >= cfg.TokenValidade)
            {
                var r = await api.Login(cfg.Usuario, cfg.LerSenha());
                cfg.Token = r.Token;
                cfg.TokenBaseUrl = r.BaseUrl;
                cfg.TokenValidade = DateTime.Now.AddHours(20); // o token vale 24h
                try { cfg.Salvar(); } catch { }
            }
            api.Token = cfg.Token;
            api.BaseUrlDownload = string.IsNullOrEmpty(cfg.TokenBaseUrl) ? OpenSubtitlesClient.ApiPadrao : cfg.TokenBaseUrl;
        }

        /// <summary>Salva ao lado do vídeo, com o mesmo nome dele.</summary>
        public Task<LegendaSalva> Baixar(Legenda legenda, InfoArquivo info, IProgress<string> progresso = null) =>
            Baixar(legenda, info.Pasta, info.NomeBase, false, info.Caminho, progresso);

        /// <summary>
        /// Baixa e grava em pasta\nomeBase[.idioma].ext. Com nomeExato, não acrescenta o idioma ao nome
        /// (o usuário escolheu o nome no "Salvar como").
        /// </summary>
        public async Task<LegendaSalva> Baixar(Legenda legenda, string pasta, string nomeBase, bool nomeExato,
            string video, IProgress<string> progresso = null)
        {
            var idioma = Idiomas.Por(legenda.Idioma);
            // Idioma no nome: se o usuário pediu, ou se não for pt-BR (para não sobrescrever a legenda em português)
            var sufixo = !nomeExato && (cfg.SufixoIdioma || legenda.Idioma != "pt-br") ? "." + idioma.Sufixo : "";

            // A mesma legenda pedida de novo em poucos segundos (clique duplo, menu disparado duas vezes):
            // devolve a que acabou de ser salva em vez de gastar mais um download da cota.
            var recente = Historico.Carregar().FirstOrDefault(h =>
                (DateTime.Now - h.Data).TotalSeconds < 30 && h.Release == legenda.Nome &&
                h.Arquivo != null && File.Exists(h.Arquivo) &&
                string.Equals(Path.GetDirectoryName(h.Arquivo), pasta, StringComparison.OrdinalIgnoreCase) &&
                Path.GetFileName(h.Arquivo).StartsWith(nomeBase + sufixo + ".", StringComparison.OrdinalIgnoreCase));
            if (recente != null)
                return new LegendaSalva { Caminho = recente.Arquivo, Restantes = cfg.Restantes };

            progresso?.Report("Pedindo o arquivo ao OpenSubtitles...");
            await GarantirLogin();

            PedidoDownload pedido;
            try
            {
                pedido = await api.PedirDownload(legenda.FileId);
            }
            catch (ErroApi ex) when (ex.Status == 401 && cfg.TemLogin)
            {
                // Token venceu antes da hora: faz login de novo e tenta mais uma vez
                cfg.LimparToken();
                await GarantirLogin();
                pedido = await api.PedirDownload(legenda.FileId);
            }

            progresso?.Report("Baixando a legenda...");
            var bytes = await api.BaixarArquivo(pedido.Link);

            var ext = Path.GetExtension(pedido.NomeArquivo ?? legenda.NomeArquivo ?? "");
            if (string.IsNullOrEmpty(ext) || ext.Length > 5) ext = ".srt";
            ext = ext.ToLowerInvariant();

            var destino = Path.Combine(pasta, nomeBase + sufixo + ext);

            string backup = null;
            if (File.Exists(destino))
            {
                backup = destino + ".bak";
                File.Copy(destino, backup, true);
            }

            File.WriteAllBytes(destino, Converter(bytes, ext, idioma));

            if (pedido.Restantes.HasValue)
            {
                cfg.Restantes = pedido.Restantes.Value;
                cfg.RestantesEm = DateTime.Now;
                try { cfg.Salvar(); } catch { }
            }

            try
            {
                Historico.Adicionar(new ItemHistorico
                {
                    Data = DateTime.Now,
                    Video = video,
                    Arquivo = destino,
                    Release = legenda.Nome,
                    Idioma = legenda.Idioma,
                    Exata = legenda.BateHash,
                    Titulo = legenda.TituloFilme,
                });
            }
            catch { /* histórico é opcional */ }

            return new LegendaSalva { Caminho = destino, Restantes = pedido.Restantes, Renovacao = pedido.Renovacao, Backup = backup };
        }

        static readonly string[] FormatosTexto = { ".srt", ".ssa", ".ass", ".sub", ".vtt", ".smi", ".txt" };

        /// <summary>O OpenSubtitles entrega em UTF-8; regrava na codificação escolhida.</summary>
        byte[] Converter(byte[] bytes, string ext, Idioma idioma)
        {
            if (!FormatosTexto.Contains(ext)) return bytes;

            var texto = new UTF8Encoding(false).GetString(bytes).TrimStart('﻿');
            texto = texto.Replace("\r\n", "\n").Replace("\n", "\r\n");

            Encoding destino;
            switch (cfg.Codificacao)
            {
                // ANSI (Windows-1252) só serve para idiomas de alfabeto latino
                case "ansi" when idioma.Latino: destino = Encoding.GetEncoding(1252); break;
                case "utf8": destino = new UTF8Encoding(false); break;
                default: destino = new UTF8Encoding(true); break;
            }
            var preambulo = destino.GetPreamble();
            var corpo = destino.GetBytes(texto);
            return preambulo.Concat(corpo).ToArray();
        }
    }

    /// <summary>Dá uma nota para cada legenda: quanto maior, mais provável que sincronize com o arquivo.</summary>
    public static class Ranking
    {
        static readonly HashSet<string> Artigos = new HashSet<string> { "the", "a", "an", "o", "os", "as" };

        /// <summary>Palavras do título, sem acento, sem artigos e sem ano: "Duna: Parte Dois (2024)" = {duna, parte, dois}.</summary>
        static HashSet<string> PalavrasTitulo(string titulo) => new HashSet<string>(SequenciaTitulo(titulo));

        /// <summary>Palavras na ordem, sem acento, sem artigos e sem ano.</summary>
        static List<string> SequenciaTitulo(string titulo)
        {
            var semAcento = new string((titulo ?? "").Normalize(System.Text.NormalizationForm.FormD)
                .Where(ch => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)
                .ToArray());
            return System.Text.RegularExpressions.Regex.Split(semAcento.ToLowerInvariant().Replace("&", " and "), "[^a-z0-9]+")
                .Where(t => t.Length > 0 && !Artigos.Contains(t) && !System.Text.RegularExpressions.Regex.IsMatch(t, @"^(19|20)\d\d$"))
                .ToList();
        }

        /// <summary>O nome do release começa com o título buscado ("Duna.Parte.Dois.2024.1080p" para "Duna Parte Dois").</summary>
        static bool ReleaseComeca(string consulta, string release)
        {
            var q = SequenciaTitulo(consulta);
            var r = SequenciaTitulo(release);
            return q.Count > 0 && r.Count >= q.Count && q.SequenceEqual(r.Take(q.Count));
        }

        public static bool MesmoTitulo(string consulta, string obra)
        {
            var a = PalavrasTitulo(consulta);
            return a.Count > 0 && a.SetEquals(PalavrasTitulo(obra));
        }

        /// <summary>
        /// Quando alguma legenda é exatamente da obra buscada, as de obras com outro nome
        /// ("To End All War: Oppenheimer" numa busca por "Oppenheimer") descem na lista.
        /// Se nenhuma bate (título traduzido, nome de arquivo estranho), não mexe em nada.
        /// </summary>
        public static void PenalizarOutrosTitulos(List<Legenda> lista, string titulo)
        {
            if (string.IsNullOrWhiteSpace(titulo)) return;
            // Obras aceitas: o título oficial bate, ou algum release dela começa com o título digitado
            // (títulos em português: "Duna Parte Dois" aceita a obra "Dune: Part Two").
            var aceitas = new HashSet<string>(lista
                .Where(l => !string.IsNullOrWhiteSpace(l.TituloObra) &&
                            (MesmoTitulo(titulo, l.TituloObra) || ReleaseComeca(titulo, l.Nome)))
                .Select(l => l.TituloObra), StringComparer.OrdinalIgnoreCase);
            if (aceitas.Count == 0) return;
            foreach (var l in lista)
            {
                if (l.BateHash || string.IsNullOrWhiteSpace(l.TituloObra) || aceitas.Contains(l.TituloObra)) continue;
                l.Pontos -= 150;
                l.Motivos.Add("Outro título");
            }
        }

        public static void Pontuar(Legenda l, Consulta c, Config cfg)
        {
            l.Motivos.Clear();
            double p = 0;
            var a = c.Arquivo;

            if (l.BateHash) { p += 1000; l.Motivos.Add("Hash exato"); }

            // Episódio/temporada errados = descartada
            if (c.EhSerie && l.Temporada.HasValue && l.Episodio.HasValue &&
                (l.Temporada != c.Temporada || l.Episodio != c.Episodio) && !l.BateHash)
            {
                p -= 5000;
                l.Motivos.Add("Outro episódio");
            }
            if (!c.EhSerie && c.Ano.HasValue && l.Ano.HasValue && l.Ano > 0 && Math.Abs(l.Ano.Value - c.Ano.Value) > 1 && !l.BateHash)
            {
                p -= 400;
                l.Motivos.Add($"Ano {l.Ano}");
            }

            var tokensLegenda = InfoArquivo.Tokenizar((l.Release ?? "") + " " + Path.GetFileNameWithoutExtension(l.NomeArquivo ?? ""));

            if (a != null)
            {
                // Semelhança do nome do release com o nome do arquivo
                if (a.Tokens.Count > 0 && tokensLegenda.Count > 0)
                {
                    var comuns = a.Tokens.Intersect(tokensLegenda).Count();
                    var uniao = a.Tokens.Union(tokensLegenda).Count();
                    var similaridade = (double)comuns / uniao;
                    p += similaridade * 250;
                    if (similaridade >= 0.75) l.Motivos.Add("Mesmo release");
                }

                if (!string.IsNullOrEmpty(a.Grupo) && tokensLegenda.Contains(a.Grupo)) { p += 80; l.Motivos.Add("Grupo " + a.Grupo.ToUpperInvariant()); }

                var fonteLegenda = InfoArquivo.DetectarFonte(InfoArquivo.Normalizar(l.Release ?? ""));
                if (a.Fonte != null && fonteLegenda != null)
                {
                    if (a.Fonte == fonteLegenda) p += 50;
                    else { p -= 40; l.Motivos.Add("Fonte " + fonteLegenda.ToUpperInvariant()); }
                }
                if (a.Resolucao != null && tokensLegenda.Contains(a.Resolucao)) p += 10;
            }
            else if (!string.IsNullOrWhiteSpace(c.Titulo))
            {
                // Busca só por texto: premia releases que contêm as palavras do título
                var tokensTitulo = InfoArquivo.Tokenizar(c.Titulo);
                if (tokensTitulo.Count > 0)
                    p += 60.0 * tokensTitulo.Count(tokensLegenda.Contains) / tokensTitulo.Count;
            }

            if (l.Confiavel) { p += 25; l.Motivos.Add("Confiável"); }
            if (l.ParaSurdos) { p -= cfg.EvitarSurdos ? 25 : 0; l.Motivos.Add("Para surdos"); }
            if (l.TraduzidaPorIA) { p -= 70; l.Motivos.Add("IA"); }
            if (l.TraducaoAutomatica) { p -= 200; l.Motivos.Add("Tradução automática"); }
            if (l.SoPartesEstrangeiras) { p -= 500; l.Motivos.Add("Só partes estrangeiras"); }
            if (l.Cds > 1) { p -= 600; l.Motivos.Add($"{l.Cds} CDs"); }
            if (c.Idioma == "pt-br" && l.Idioma == "pt-pt") { p -= 300; l.Motivos.Add("Portugal"); }

            // Popularidade e avaliação como desempate
            p += Math.Log10(l.Downloads + 1) * 10;
            if (l.Votos > 0) p += (l.Nota - 5) * 3;

            l.Pontos = Math.Round(p);
        }
    }
}
