using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace KSubs
{
    /// <summary>Conteúdo das configurações (usado na tela inicial e na janela de primeira execução).</summary>
    public partial class PainelConfig : UserControl
    {
        Config cfg;

        public PainelConfig()
        {
            Tema.AplicarRecursos(this);
            InitializeComponent();
            cmbIdioma.ItemsSource = Idiomas.Todos;
            Tema.Mudou += SincronizarTema;
            Unloaded += (s, e) => Tema.Mudou -= SincronizarTema;
            Loaded += (s, e) => { Tema.Mudou -= SincronizarTema; Tema.Mudou += SincronizarTema; };
        }

        public void Carregar(Config config)
        {
            cfg = config;
            txtApiKey.Text = cfg.ApiKey;
            txtUsuario.Text = cfg.Usuario;
            txtSenha.Password = cfg.LerSenha();
            cmbIdioma.SelectedItem = Idiomas.Todos.FirstOrDefault(i => i.Codigo == cfg.Idioma) ?? Idiomas.Todos[0];
            chkSufixo.IsChecked = cfg.SufixoIdioma;
            chkSurdos.IsChecked = cfg.EvitarSurdos;
            chkPtPt.IsChecked = cfg.IncluirPtPt;
            chkFechar.IsChecked = cfg.FecharAutomaticamente;
            rbUtf8Bom.IsChecked = cfg.Codificacao != "utf8" && cfg.Codificacao != "ansi";
            rbUtf8.IsChecked = cfg.Codificacao == "utf8";
            rbAnsi.IsChecked = cfg.Codificacao == "ansi";
            carregando = true;
            rbTemaClaro.IsChecked = cfg.TemaApp == "claro";
            rbTemaEscuro.IsChecked = cfg.TemaApp == "escuro";
            rbTemaSistema.IsChecked = cfg.TemaApp != "claro" && cfg.TemaApp != "escuro";
            carregando = false;
            icTeste.Text = "";
            txtTeste.Text = "";
            AtualizarMenu();
        }

        public void FocarApiKey() => txtApiKey.Focus();

        bool carregando;

        string TemaEscolhido => rbTemaClaro.IsChecked == true ? "claro" : rbTemaEscuro.IsChecked == true ? "escuro" : "sistema";

        // O tema vale na hora e fica gravado (não depende do Salvar)
        void Tema_Checked(object sender, RoutedEventArgs e)
        {
            if (carregando || rbTemaSistema == null || cfg == null) return;
            cfg.TemaApp = TemaEscolhido;
            try { cfg.Salvar(); } catch { }
            Tema.Usar(cfg.TemaApp);
        }

        /// <summary>Algum campo foi mudado e não salvo?</summary>
        public bool TemAlteracoes()
        {
            if (cfg == null) return false;
            var cod = rbAnsi.IsChecked == true ? "ansi" : rbUtf8.IsChecked == true ? "utf8" : "utf8bom";
            var codCfg = cfg.Codificacao == "utf8" || cfg.Codificacao == "ansi" ? cfg.Codificacao : "utf8bom";
            return txtApiKey.Text.Trim() != (cfg.ApiKey ?? "")
                || txtUsuario.Text.Trim() != (cfg.Usuario ?? "")
                || txtSenha.Password != cfg.LerSenha()
                || ((cmbIdioma.SelectedItem as Idioma)?.Codigo ?? "pt-br") != cfg.Idioma
                || (chkSufixo.IsChecked == true) != cfg.SufixoIdioma
                || (chkSurdos.IsChecked == true) != cfg.EvitarSurdos
                || (chkPtPt.IsChecked == true) != cfg.IncluirPtPt
                || (chkFechar.IsChecked == true) != cfg.FecharAutomaticamente
                || cod != codCfg;
        }

        void SincronizarTema()
        {
            carregando = true;
            rbTemaClaro.IsChecked = Tema.Preferencia == "claro";
            rbTemaEscuro.IsChecked = Tema.Preferencia == "escuro";
            rbTemaSistema.IsChecked = Tema.Preferencia == "sistema";
            carregando = false;
        }

        /// <summary>Valida e grava. Devolve false (e mostra o motivo) se não deu.</summary>
        public bool Salvar()
        {
            if (string.IsNullOrWhiteSpace(txtApiKey.Text))
            {
                Resultado(false, "Sem a API Key não dá para buscar legendas.");
                txtApiKey.Focus();
                return false;
            }

            var usuario = txtUsuario.Text.Trim();
            var chave = txtApiKey.Text.Trim();
            if (usuario != cfg.Usuario || txtSenha.Password != cfg.LerSenha() || chave != cfg.ApiKey)
                cfg.LimparToken();
            cfg.ApiKey = chave;
            cfg.Usuario = usuario;
            cfg.DefinirSenha(txtSenha.Password);
            cfg.Idioma = (cmbIdioma.SelectedItem as Idioma)?.Codigo ?? "pt-br";
            cfg.SufixoIdioma = chkSufixo.IsChecked == true;
            cfg.EvitarSurdos = chkSurdos.IsChecked == true;
            cfg.IncluirPtPt = chkPtPt.IsChecked == true;
            cfg.FecharAutomaticamente = chkFechar.IsChecked == true;
            cfg.Codificacao = rbAnsi.IsChecked == true ? "ansi" : rbUtf8.IsChecked == true ? "utf8" : "utf8bom";

            try { cfg.Salvar(); }
            catch (Exception ex)
            {
                Resultado(false, "Não foi possível salvar: " + ex.Message);
                return false;
            }
            return true;
        }

        // ---------- Conta ----------

        async void Testar_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtApiKey.Text)) { Resultado(false, "Cole a API Key primeiro."); return; }
            btnTestar.IsEnabled = false;
            icTeste.Text = "";
            txtTeste.Text = "Testando...";
            txtTeste.Foreground = Tema.Pincel("Texto2");
            try
            {
                var api = new OpenSubtitlesClient(txtApiKey.Text);
                if (!string.IsNullOrWhiteSpace(txtUsuario.Text) && txtSenha.Password.Length > 0)
                {
                    var r = await api.Login(txtUsuario.Text.Trim(), txtSenha.Password);
                    var limite = r.DownloadsPermitidos.HasValue ? $"{r.DownloadsPermitidos} downloads por dia" : "login OK";
                    Resultado(true, $"Conectado como {txtUsuario.Text.Trim()} ({(r.Vip ? "VIP" : r.Nivel)}) · {limite}");
                }
                else
                {
                    // Termo aleatório: buscas comuns vêm do cache e não validam a chave
                    var termo = "ksubs" + new Random().Next(100000, 999999);
                    await api.Buscar(new Dictionary<string, string> { ["languages"] = "pt-br", ["query"] = termo });
                    Resultado(true, "API Key válida (sem login)");
                }
            }
            catch (Exception ex)
            {
                Resultado(false, ex.Message.Replace("\n", " "));
            }
            finally { btnTestar.IsEnabled = true; }
        }

        public void Resultado(bool ok, string texto)
        {
            icTeste.Text = ok ? "" : "";
            icTeste.Foreground = Tema.Pincel(ok ? "Verde" : "Vermelho");
            txtTeste.Text = texto;
            txtTeste.Foreground = Tema.Pincel(ok ? "Texto" : "PilVermelhaTexto");
        }

        void AjudaApiKey_Click(object sender, RoutedEventArgs e)
        {
            var r = MessageBox.Show(Window.GetWindow(this),
                "1. Crie uma conta grátis em opensubtitles.com (ou entre com a sua).\n" +
                "2. Abra \"API Consumers\" e clique em \"New consumer\".\n" +
                "3. Dê um nome só com letras e números (ex.: KSubs) e salve.\n" +
                "4. Copie a \"API Key\" gerada e cole aqui.\n\n" +
                "Abrir a página agora?",
                "Como conseguir a API Key", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (r == MessageBoxResult.Yes) Tema.Abrir("https://www.opensubtitles.com/pt-BR/consumers");
        }

        // ---------- Menu de contexto ----------

        void AtualizarMenu(string mensagem = null)
        {
            bool instalado = MenuContexto.Instalado;
            pilMenu.Background = Tema.Pincel(instalado ? "PilVerdeFundo" : "PilNeutraFundo");
            txtPilMenu.Foreground = Tema.Pincel(instalado ? "PilVerdeTexto" : "PilNeutraTexto");
            txtPilMenu.Text = instalado ? "Instalado" : "Não instalado";
            txtMenu.Text = mensagem ?? (instalado
                ? "No Windows 11 fica em \"Mostrar mais opções\" (ou Shift + clique direito), a menos que o menu clássico esteja ativo."
                : "Instale para baixar legendas clicando com o botão direito nos vídeos. Não precisa de administrador.");
            btnInstalar.Content = instalado ? "Reinstalar" : "Instalar";
            btnRemover.IsEnabled = instalado;
        }

        void Instalar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var exe = MenuContexto.Instalar();
                AtualizarMenu("Pronto! Clique com o botão direito num vídeo e escolha K-Subs. Programa em: " + exe);
            }
            catch (Exception ex)
            {
                AtualizarMenu("Não foi possível instalar: " + ex.Message);
            }
        }

        void Remover_Click(object sender, RoutedEventArgs e)
        {
            try { MenuContexto.RemoverMenu(); AtualizarMenu("Removido do menu de contexto."); }
            catch (Exception ex) { AtualizarMenu("Não foi possível remover: " + ex.Message); }
        }
    }
}
