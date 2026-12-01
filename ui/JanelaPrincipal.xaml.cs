using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace KSubs
{
    /// <summary>Uma linha do histórico, pronta para exibir.</summary>
    public class LinhaHistorico
    {
        public ItemHistorico Item { get; }
        public string Titulo { get; }
        public string Release { get; }
        public string Detalhe { get; }
        public string Video => Item.Video;
        public string Arquivo => Item.Arquivo;
        public bool ArquivoExiste { get; }
        public Visibility VisibilidadeTrocar { get; }
        public string Icone { get; }
        public Brush CorIcone { get; }
        public string DicaIcone { get; }

        public LinhaHistorico(ItemHistorico i)
        {
            Item = i;
            var pt = CultureInfo.GetCultureInfo("pt-BR");
            Titulo = !string.IsNullOrEmpty(i.Video) ? Path.GetFileName(i.Video)
                   : !string.IsNullOrEmpty(i.Titulo) ? i.Titulo
                   : Path.GetFileName(i.Arquivo);
            Release = i.Release;
            ArquivoExiste = File.Exists(i.Arquivo);
            Detalhe = string.Join("  ·  ",
                i.Data.ToString("dd/MM/yyyy HH:mm", pt),
                Idiomas.Por(i.Idioma).Nome,
                ArquivoExiste ? Path.GetFileName(i.Arquivo) : "arquivo não encontrado");
            VisibilidadeTrocar = !string.IsNullOrEmpty(i.Video) && File.Exists(i.Video) ? Visibility.Visible : Visibility.Collapsed;

            if (i.Exata) { Icone = ""; CorIcone = Tema.Pincel("Verde"); DicaIcone = "Feita exatamente para o arquivo (hash)"; }
            else if (!string.IsNullOrEmpty(i.Video)) { Icone = ""; CorIcone = Tema.Pincel("Laranja"); DicaIcone = "Não bateu pelo hash: talvez precise conferir a sincronia"; }
            else { Icone = ""; CorIcone = Tema.Pincel("Texto2"); DicaIcone = "Baixada pela busca por título"; }
        }

        public bool Contem(string termo) =>
            new[] { Titulo, Release, Item.Arquivo, Item.Titulo }.Any(s => s != null && s.IndexOf(termo, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    /// <summary>Tela inicial: Buscar, Histórico e Configurações.</summary>
    public partial class JanelaPrincipal : Window
    {
        readonly Config cfg;

        public JanelaPrincipal(Config cfg, string paginaInicial = null)
        {
            this.cfg = cfg;
            Tema.Aplicar(this);
            InitializeComponent();

            txtVersao.Text = "Versão " + Versao.Texto;
            painelBusca.Iniciar(cfg, telaInicial: true);
            painelBusca.LegendaBaixada += (l, r) => AtualizarConta();
            painelConfig.Carregar(cfg);
            AtualizarConta();

            if (string.IsNullOrWhiteSpace(cfg.ApiKey) || paginaInicial == "config")
            {
                navConfig.IsChecked = true;
                if (string.IsNullOrWhiteSpace(cfg.ApiKey))
                {
                    txtConfigSub.Text = "Para começar, cole sua API Key do OpenSubtitles (é grátis) e clique em Salvar.";
                    txtConfigSub.Foreground = Tema.Pincel("Laranja");
                }
            }

            Loaded += (s, e) =>
            {
                Topmost = true; Activate(); Topmost = false;
                if (navConfig.IsChecked == true) painelConfig.FocarApiKey();
                else painelBusca.FocarTitulo();
            };
        }

        void AtualizarConta()
        {
            if (string.IsNullOrWhiteSpace(cfg.ApiKey))
            {
                txtConta.Text = "Sem API Key";
                icConta.Foreground = Tema.Pincel("Laranja");
                txtCota.Text = "Configure para buscar";
                return;
            }
            icConta.Foreground = Tema.Pincel(cfg.TemLogin ? "Acento" : "Texto2");
            txtConta.Text = cfg.TemLogin ? cfg.Usuario : "Sem login";
            txtCota.Text = cfg.Restantes.HasValue && cfg.RestantesEm.Date == DateTime.Today
                ? $"{cfg.Restantes} downloads restantes hoje"
                : "API Key configurada";
        }

        // ---------- Navegação ----------

        void Nav_Checked(object sender, RoutedEventArgs e)
        {
            if (pagBuscar == null) return; // durante o InitializeComponent
            pagBuscar.Visibility = navBuscar.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            pagHistorico.Visibility = navHistorico.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            pagConfig.Visibility = navConfig.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            if (navHistorico.IsChecked == true) CarregarHistorico();
            if (navConfig.IsChecked == true) { painelConfig.Carregar(cfg); icSalvo.Text = ""; txtSalvo.Text = ""; }
        }

        // ---------- Histórico ----------

        void CarregarHistorico()
        {
            var termo = txtHistFiltro.Text.Trim();
            var todos = Historico.Carregar().Select(i => new LinhaHistorico(i)).ToList();
            var itens = termo.Length == 0 ? todos : todos.Where(l => l.Contem(termo)).ToList();
            listaHistorico.ItemsSource = itens;
            txtHistSecao.Text = todos.Count == 0 ? "DOWNLOADS" : $"DOWNLOADS  ·  {todos.Count}";
            histVazio.Visibility = itens.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            txtHistVazio.Text = todos.Count == 0 ? "Nenhuma legenda baixada ainda." : "Nada encontrado com esse filtro.";
        }

        void HistFiltro_Changed(object sender, RoutedEventArgs e) => CarregarHistorico();

        void HistMostrar_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is LinhaHistorico l && File.Exists(l.Arquivo))
                try { Process.Start("explorer.exe", $"/select,\"{l.Arquivo}\""); } catch { }
        }

        async void HistTrocar_Click(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.DataContext is LinhaHistorico l) || !File.Exists(l.Video)) return;
            navBuscar.IsChecked = true;
            painelBusca.DefinirIdioma(l.Item.Idioma);
            await painelBusca.AbrirArquivo(l.Video, false);
        }

        void HistLimpar_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(this, "Apagar o histórico de downloads?\nAs legendas baixadas continuam nas pastas.",
                    "K-Subs", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try { Historico.Limpar(); } catch { }
            CarregarHistorico();
        }

        // ---------- Configurações ----------

        void ConfigSalvar_Click(object sender, RoutedEventArgs e)
        {
            if (!painelConfig.Salvar()) return;
            icSalvo.Text = "";
            txtSalvo.Text = "Configurações salvas";
            txtConfigSub.Text = "Conta do OpenSubtitles, preferências das legendas e o menu de contexto do Windows.";
            txtConfigSub.Foreground = Tema.Pincel("Texto2");
            painelBusca.DefinirIdioma(cfg.Idioma);
            AtualizarConta();
        }

        void ConfigDesfazer_Click(object sender, RoutedEventArgs e)
        {
            painelConfig.Carregar(cfg);
            icSalvo.Text = "";
            txtSalvo.Text = "Alterações desfeitas";
        }
    }
}
