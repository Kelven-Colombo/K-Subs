using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace KSubs
{
    /// <summary>Junta os vídeos de arquivos e pastas para baixar legendas em lote.</summary>
    public static class Lote
    {
        static readonly string[] FormatosLegenda = { ".srt", ".ass", ".ssa", ".sub", ".vtt", ".smi" };
        static readonly Regex Amostra = new Regex(@"(^|[^a-z])sample([^a-z]|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static bool EhVideo(string caminho) =>
            MenuContexto.Extensoes.Contains(Path.GetExtension(caminho).ToLowerInvariant());

        /// <summary>Vídeos dos arquivos e pastas (com subpastas), sem repetir, em ordem natural (Ep 2 antes do Ep 10).</summary>
        public static List<string> Coletar(IEnumerable<string> caminhos)
        {
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var videos = new List<string>();
            foreach (var c in caminhos)
            {
                string cheio;
                try { cheio = Path.GetFullPath(c); } catch { continue; }
                IEnumerable<string> achados = File.Exists(cheio) ? new[] { cheio }
                    : Directory.Exists(cheio) ? Arquivos(cheio).Where(f => !EhAmostra(f))
                    : Enumerable.Empty<string>();
                foreach (var v in achados.Where(EhVideo))
                    if (vistos.Add(v)) videos.Add(v);
            }
            videos.Sort(StrCmpLogicalW);
            return videos;
        }

        static IEnumerable<string> Arquivos(string raiz)
        {
            var pilha = new Stack<string>();
            pilha.Push(raiz);
            while (pilha.Count > 0)
            {
                var pasta = pilha.Pop();
                string[] arquivos, pastas;
                try { arquivos = Directory.GetFiles(pasta); } catch { continue; }
                foreach (var a in arquivos) yield return a;
                try { pastas = Directory.GetDirectories(pasta); } catch { continue; }
                foreach (var p in pastas)
                {
                    try
                    {
                        var at = File.GetAttributes(p);
                        if ((at & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0) continue;
                    }
                    catch { continue; }
                    pilha.Push(p);
                }
            }
        }

        /// <summary>"sample.mkv" ou pasta "Sample" com vídeo pequeno: trecho de amostra que vem junto do release.</summary>
        static bool EhAmostra(string arquivo)
        {
            if (!Amostra.IsMatch(Path.GetFileNameWithoutExtension(arquivo)) &&
                !Amostra.IsMatch(Path.GetFileName(Path.GetDirectoryName(arquivo)) ?? "")) return false;
            try { return new FileInfo(arquivo).Length < 300L * 1024 * 1024; } catch { return false; }
        }

        /// <summary>A legenda que o K-Subs salvaria para este vídeo já existe? Devolve o caminho dela.</summary>
        public static string LegendaExistente(Config cfg, string video, string idioma)
        {
            var pasta = Path.GetDirectoryName(video);
            var nome = Path.GetFileNameWithoutExtension(video);
            var sufixos = new List<string> { "." + Idiomas.Por(idioma).Sufixo };
            if (idioma == "pt-br") sufixos.AddRange(new[] { "", ".pt", ".por", ".pob" });
            foreach (var s in sufixos)
                foreach (var ext in FormatosLegenda)
                {
                    var c = Path.Combine(pasta, nome + s + ext);
                    if (File.Exists(c)) return c;
                }
            return null;
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        static extern int StrCmpLogicalW(string a, string b);
    }
}
