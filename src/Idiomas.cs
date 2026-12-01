using System.Linq;

namespace KSubs
{
    public class Idioma
    {
        /// <summary>Código usado pela API (ex.: "pt-br").</summary>
        public string Codigo { get; }
        public string Nome { get; }
        /// <summary>Código usado no nome do arquivo (ex.: "Filme.pt-BR.srt").</summary>
        public string Sufixo { get; }
        /// <summary>Alfabeto latino: pode ser gravado em ANSI (Windows-1252).</summary>
        public bool Latino { get; }
        /// <summary>Código de 3 letras usado nas buscas do opensubtitles.org.</summary>
        public string CodigoOrg { get; }

        public Idioma(string codigo, string nome, string sufixo, string org, bool latino = true)
        {
            Codigo = codigo; Nome = nome; Sufixo = sufixo; CodigoOrg = org; Latino = latino;
        }

        public override string ToString() => Nome;
    }

    public static class Idiomas
    {
        public static readonly Idioma[] Todos =
        {
            new Idioma("pt-br", "Português (Brasil)", "pt-BR", "pob"),
            new Idioma("pt-pt", "Português (Portugal)", "pt-PT", "por"),
            new Idioma("en", "Inglês", "en", "eng"),
            new Idioma("es", "Espanhol", "es", "spa"),
            new Idioma("fr", "Francês", "fr", "fre"),
            new Idioma("it", "Italiano", "it", "ita"),
            new Idioma("de", "Alemão", "de", "ger"),
            new Idioma("nl", "Holandês", "nl", "dut"),
            new Idioma("pl", "Polonês", "pl", "pol"),
            new Idioma("tr", "Turco", "tr", "tur"),
            new Idioma("ru", "Russo", "ru", "rus", false),
            new Idioma("ja", "Japonês", "ja", "jpn", false),
            new Idioma("ko", "Coreano", "ko", "kor", false),
            new Idioma("zh-cn", "Chinês (simplificado)", "zh", "chi", false),
            new Idioma("ar", "Árabe", "ar", "ara", false),
        };

        public static Idioma Por(string codigo)
        {
            codigo = (codigo ?? "").ToLowerInvariant();
            return Todos.FirstOrDefault(i => i.Codigo == codigo)
                   ?? new Idioma(codigo, codigo, codigo, "all", false);
        }
    }
}
