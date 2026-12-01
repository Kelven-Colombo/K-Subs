using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace KSubs
{
    /// <summary>O que dá para descobrir sobre o vídeo só pelo arquivo: hash e pistas do nome.</summary>
    public class InfoArquivo
    {
        public string Caminho;
        public string Pasta;
        public string NomeBase;      // nome sem extensão
        public long Tamanho;
        public string Hash;          // hash do OpenSubtitles (null se o arquivo for pequeno demais)
        public string Titulo = "";
        public int? Ano;
        public int? Temporada;
        public int? Episodio;
        public string Grupo;         // grupo do release (ex.: "ntb", "yts")
        public string Fonte;         // bluray, web, hdtv, dvd...
        public string Resolucao;     // 2160p, 1080p...
        public HashSet<string> Tokens = new HashSet<string>();

        public bool EhSerie => Temporada.HasValue && Episodio.HasValue;

        public string Descricao
        {
            get
            {
                var s = string.IsNullOrEmpty(Titulo)
                    ? NomeBase
                    : System.Globalization.CultureInfo.GetCultureInfo("pt-BR").TextInfo.ToTitleCase(Titulo);
                if (EhSerie) s += $" — T{Temporada:00}E{Episodio:00}";
                else if (Ano.HasValue) s += $" ({Ano})";
                return s;
            }
        }

        // Palavras que marcam o fim do título num nome de release
        static readonly Regex MarcasDeQualidade = new Regex(
            @"\b(2160p|1080p|1080i|720p|576p|480p|4k|uhd|hdr|hdr10|dv|bluray|bdrip|brrip|bdremux|remux|webdl|webrip|web|hdtv|pdtv|dvdrip|dvd|dvdscr|hdrip|hdcam|cam|ts|x264|x265|h264|h265|hevc|avc|xvid|divx|aac|ac3|dts|ddp?5|atmos|proper|repack|extended|unrated|remastered|directors|imax|dublado|legendado|dual|nacional|multi|nf|amzn|dsnp|hmax|atvp|pcok|hulu|max)\b",
            RegexOptions.Compiled);

        static readonly Regex TemporadaEpisodio = new Regex(@"\bs(\d{1,2})\s?e(\d{1,3})\b", RegexOptions.Compiled);
        static readonly Regex TemporadaEpisodioX = new Regex(@"\b(\d{1,2})x(\d{2,3})\b", RegexOptions.Compiled);
        static readonly Regex AnoRegex = new Regex(@"\b(19[2-9]\d|20[0-4]\d)\b", RegexOptions.Compiled);
        static readonly Regex ResolucaoRegex = new Regex(@"\b(2160p|1080p|1080i|720p|576p|480p)\b", RegexOptions.Compiled);

        public static InfoArquivo Analisar(string caminho)
        {
            var info = new InfoArquivo
            {
                Caminho = caminho,
                Pasta = Path.GetDirectoryName(caminho),
                NomeBase = Path.GetFileNameWithoutExtension(caminho),
                Tamanho = new FileInfo(caminho).Length,
            };

            try { info.Hash = HashOpenSubtitles.Calcular(caminho); } catch { info.Hash = null; }

            AnalisarNome(info, info.NomeBase);

            // "S01E02.mkv" ou "02.mkv": o título está no nome da pasta
            if (string.IsNullOrWhiteSpace(info.Titulo))
            {
                var pasta = new DirectoryInfo(info.Pasta);
                var temp = new InfoArquivo();
                AnalisarNome(temp, pasta.Name);
                // Pasta "Season 2" / "Temporada 02" / "S02": o título está na pasta de cima
                if (Regex.IsMatch(temp.Titulo, @"^(season|temporada|s|t)\s?\d{1,2}$")) temp.Titulo = "";
                if (string.IsNullOrWhiteSpace(temp.Titulo) && pasta.Parent != null)
                    AnalisarNome(temp, pasta.Parent.Name);
                info.Titulo = temp.Titulo;
                info.Ano ??= temp.Ano;
                info.Temporada ??= temp.Temporada;
            }
            return info;
        }

        /// <summary>Unifica as variações comuns (WEB-DL, Web.Rip, Blu-Ray...) e deixa tudo minúsculo.</summary>
        public static string Normalizar(string nome)
        {
            var s = nome.ToLowerInvariant();
            s = Regex.Replace(s, @"web[\s._-]?dl", "webdl");
            s = Regex.Replace(s, @"web[\s._-]?rip", "webrip");
            s = Regex.Replace(s, @"blu[\s._-]?ray", "bluray");
            s = Regex.Replace(s, @"hd[\s._-]?tv", "hdtv");
            s = Regex.Replace(s, @"dvd[\s._-]?rip", "dvdrip");
            s = Regex.Replace(s, @"[hx][\s._-]?26([45])", "x26$1");
            return s;
        }

        public static HashSet<string> Tokenizar(string texto)
        {
            var s = Normalizar(texto ?? "");
            return new HashSet<string>(Regex.Split(s, @"[^a-z0-9]+").Where(t => t.Length > 0));
        }

        static void AnalisarNome(InfoArquivo info, string nome)
        {
            var norm = Normalizar(nome);
            var limpo = Regex.Replace(norm, @"[._\[\](){}+]", " ");
            limpo = Regex.Replace(limpo, @"\s+", " ").Trim();

            int corte = limpo.Length;

            var se = TemporadaEpisodio.Match(limpo);
            if (!se.Success) se = TemporadaEpisodioX.Match(limpo);
            if (se.Success)
            {
                info.Temporada = int.Parse(se.Groups[1].Value);
                info.Episodio = int.Parse(se.Groups[2].Value);
                corte = Math.Min(corte, se.Index);
            }
            else
            {
                var soTemporada = Regex.Match(limpo, @"\b(?:s|temporada\s?|season\s?)(\d{1,2})\b");
                if (soTemporada.Success) info.Temporada = int.Parse(soTemporada.Groups[1].Value);
            }

            // Ano: ignora um ano no começo (o filme "1917", "2012"...), a não ser que seja a única coisa
            foreach (Match m in AnoRegex.Matches(limpo))
            {
                if (m.Index == 0 && limpo.Length > 4) continue;
                info.Ano = int.Parse(m.Value);
                corte = Math.Min(corte, m.Index);
                break;
            }

            var q = MarcasDeQualidade.Match(limpo);
            if (q.Success) corte = Math.Min(corte, q.Index);

            var titulo = limpo.Substring(0, corte).Trim(' ', '-');
            // remove "www.site.com -" e tags de site no início
            titulo = Regex.Replace(titulo, @"^(www\s\S+\s(com|org|net)(\s\w{2})?\s*-?\s*)", "").Trim();
            if (titulo.Length > 0) info.Titulo = titulo;

            var r = ResolucaoRegex.Match(limpo);
            if (r.Success) info.Resolucao = r.Value;

            info.Fonte = DetectarFonte(norm);

            var grupo = Regex.Match(norm, @"-([a-z0-9]{2,15})(\s*\[[^\]]*\])?\s*$");
            if (grupo.Success && grupo.Groups[1].Value != "dl") info.Grupo = grupo.Groups[1].Value;

            info.Tokens.UnionWith(Tokenizar(nome));
        }

        public static string DetectarFonte(string normalizado)
        {
            var t = Regex.Split(normalizado, @"[^a-z0-9]+");
            bool tem(params string[] xs) => xs.Any(x => t.Contains(x));
            if (tem("bluray", "bdrip", "brrip", "bdremux", "remux", "bd")) return "bluray";
            if (tem("webdl", "webrip", "web", "amzn", "nf", "dsnp", "hmax", "atvp", "pcok")) return "web";
            if (tem("hdtv", "pdtv")) return "hdtv";
            if (tem("dvdrip", "dvd", "dvdscr", "dvd5", "dvd9")) return "dvd";
            if (tem("hdcam", "cam", "ts", "telesync")) return "cam";
            return null;
        }
    }

    /// <summary>
    /// Hash usado pelo OpenSubtitles: tamanho do arquivo + soma (64 bits, ignorando overflow)
    /// dos primeiros e dos últimos 64 KB, lidos como inteiros little-endian.
    /// </summary>
    public static class HashOpenSubtitles
    {
        const int Bloco = 65536;

        public static string Calcular(string caminho)
        {
            using (var fs = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                long tamanho = fs.Length;
                if (tamanho < Bloco) throw new InvalidOperationException("Arquivo pequeno demais para calcular o hash.");

                ulong hash = (ulong)tamanho;
                var buffer = new byte[Bloco];

                LerTudo(fs, buffer);
                hash = Somar(hash, buffer);

                fs.Seek(tamanho - Bloco, SeekOrigin.Begin);
                LerTudo(fs, buffer);
                hash = Somar(hash, buffer);

                return hash.ToString("x16");
            }
        }

        static ulong Somar(ulong hash, byte[] buffer)
        {
            unchecked
            {
                for (int i = 0; i < buffer.Length; i += 8)
                    hash += BitConverter.ToUInt64(buffer, i);
            }
            return hash;
        }

        static void LerTudo(Stream s, byte[] buffer)
        {
            int lido = 0;
            while (lido < buffer.Length)
            {
                int n = s.Read(buffer, lido, buffer.Length - lido);
                if (n <= 0) throw new EndOfStreamException();
                lido += n;
            }
        }
    }
}
