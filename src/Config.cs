using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace KSubs
{
    /// <summary>Configurações salvas em %APPDATA%\KSubs\config.json.</summary>
    public class Config
    {
        public string ApiKey { get; set; } = "";
        public string Usuario { get; set; } = "";
        /// <summary>Senha criptografada com DPAPI (só o usuário atual do Windows consegue ler).</summary>
        public string SenhaProtegida { get; set; } = "";
        public string Token { get; set; } = "";
        public string TokenBaseUrl { get; set; } = "";
        public DateTime TokenValidade { get; set; } = DateTime.MinValue;

        /// <summary>Salvar como "Filme.pt-BR.srt" em vez de "Filme.srt".</summary>
        public bool SufixoIdioma { get; set; } = false;
        /// <summary>utf8bom, utf8 ou ansi.</summary>
        public string Codificacao { get; set; } = "utf8bom";
        public bool IncluirPtPt { get; set; } = false;
        public bool EvitarSurdos { get; set; } = true;
        public bool FecharAutomaticamente { get; set; } = true;
        /// <summary>Idioma padrão das legendas (código da API).</summary>
        public string Idioma { get; set; } = "pt-br";
        /// <summary>Aparência: sistema, claro ou escuro.</summary>
        public string TemaApp { get; set; } = "sistema";
        /// <summary>Menu lateral só com ícones.</summary>
        public bool MenuRecolhido { get; set; } = false;
        /// <summary>Lote: não baixa para vídeos que já têm legenda no idioma.</summary>
        public bool LotePular { get; set; } = true;

        /// <summary>Downloads restantes informados pelo último download (e quando).</summary>
        public int? Restantes { get; set; }
        public DateTime RestantesEm { get; set; } = DateTime.MinValue;

        public static string Pasta =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KSubs");

        static string Arquivo => Path.Combine(Pasta, "config.json");

        public static Config Carregar()
        {
            try
            {
                if (File.Exists(Arquivo))
                {
                    var c = Json.Ler<Config>(File.ReadAllText(Arquivo, Encoding.UTF8)) ?? new Config();
                    c.TokenValidade = Json.Local(c.TokenValidade);
                    c.RestantesEm = Json.Local(c.RestantesEm);
                    return c;
                }
            }
            catch { /* config corrompida: recomeça do zero */ }
            return new Config();
        }

        public void Salvar()
        {
            Directory.CreateDirectory(Pasta);
            File.WriteAllText(Arquivo, Json.Escrever(this), new UTF8Encoding(false));
        }

        public string LerSenha()
        {
            if (string.IsNullOrEmpty(SenhaProtegida)) return "";
            try
            {
                var bytes = ProtectedData.Unprotect(Convert.FromBase64String(SenhaProtegida), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(bytes);
            }
            catch { return ""; }
        }

        public void DefinirSenha(string senha)
        {
            SenhaProtegida = string.IsNullOrEmpty(senha)
                ? ""
                : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(senha), null, DataProtectionScope.CurrentUser));
        }

        public bool TemLogin => !string.IsNullOrWhiteSpace(Usuario) && !string.IsNullOrEmpty(SenhaProtegida);

        public void LimparToken()
        {
            Token = "";
            TokenBaseUrl = "";
            TokenValidade = DateTime.MinValue;
        }
    }
}
