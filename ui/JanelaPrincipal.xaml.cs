using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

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
            painelBusca.LoteSolicitado += AbrirLote;
            painelConfig.Carregar(cfg);
            AtualizarConta();
            AtualizarBotaoTema();
            Tema.Mudou += AtualizarBotaoTema;
            Closed += (s, e) => Tema.Mudou -= AtualizarBotaoTema;
            Closing += async (s, e) =>
            {
                if (fechando || navConfig.IsChecked != true || !painelConfig.TemAlteracoes()) return;
                e.Cancel = true;
                if (aviso.Visibility == Visibility.Visible) return;
                if (await ConfirmarSaidaConfig()) { fechando = true; Close(); }
            };
            Recolher(cfg.MenuRecolhido);

            if (string.IsNullOrWhiteSpace(cfg.ApiKey) || paginaInicial == "config")
            {
                navConfig.IsChecked = true;
                if (string.IsNullOrWhiteSpace(cfg.ApiKey))
                {
                    txtConfigSub.Text = "Para começar, cole sua API Key do OpenSubtitles (é grátis) e clique em Salvar.";
                    txtConfigSub.Foreground = Tema.Pincel("PilLaranjaTexto");
                }
            }

            Loaded += (s, e) =>
            {
                Topmost = true; Activate(); Topmost = false;
                Tema.Entrar(PaginaAtual);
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
            icConta.Foreground = Tema.Pincel(cfg.TemLogin ? "LadoAcento" : "LadoTexto2");
            txtConta.Text = cfg.TemLogin ? cfg.Usuario : "Sem login";
            txtCota.Text = cfg.Restantes.HasValue && cfg.RestantesEm.Date == DateTime.Today
                ? $"{cfg.Restantes} downloads restantes hoje"
                : "API Key configurada";
        }

        // ---------- Navegação ----------

        FrameworkElement PaginaAtual =>
            navHistorico.IsChecked == true ? pagHistorico : navConfig.IsChecked == true ? (FrameworkElement)pagConfig : pagBuscar;

        bool voltando, fechando;
        RadioButton navAnterior;

        void Nav_Checked(object sender, RoutedEventArgs e)
        {
            if (pagBuscar == null || voltando) return; // durante o InitializeComponent
            // Saindo das Configurações com alteração não salva: fica nelas e pergunta antes
            if (navAnterior == navConfig && sender != navConfig && painelConfig.TemAlteracoes())
            {
                var destino = (RadioButton)sender;
                voltando = true;
                navConfig.IsChecked = true;
                voltando = false;
                SairDasConfig(destino);
                return;
            }
            navAnterior = (RadioButton)sender;
            pagBuscar.Visibility = navBuscar.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            pagHistorico.Visibility = navHistorico.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            pagConfig.Visibility = navConfig.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            if (navHistorico.IsChecked == true) CarregarHistorico();
            if (navConfig.IsChecked == true) { painelConfig.Carregar(cfg); icSalvo.Text = ""; txtSalvo.Text = ""; }
            if (IsLoaded) Tema.Entrar(PaginaAtual);
        }

        async void SairDasConfig(RadioButton destino)
        {
            if (aviso.Visibility == Visibility.Visible) return;
            if (await ConfirmarSaidaConfig()) destino.IsChecked = true;
        }

        TaskCompletionSource<Button> respostaAviso;

        /// <summary>Devolve false se o usuário quer continuar nas Configurações.</summary>
        async Task<bool> ConfirmarSaidaConfig()
        {
            if (!painelConfig.TemAlteracoes()) return true;
            respostaAviso = new TaskCompletionSource<Button>();
            aviso.Visibility = Visibility.Visible;
            Tema.Entrar(avisoCartao, 16, 180);
            btnAvisoSalvar.Focus();
            var r = await respostaAviso.Task;
            aviso.Visibility = Visibility.Collapsed;

            if (r == btnAvisoSalvar)
            {
                if (!painelConfig.Salvar()) return false; // o painel mostra o motivo
                painelBusca.DefinirIdioma(cfg.Idioma);
                AtualizarConta();
                return true;
            }
            if (r == btnAvisoDescartar) { painelConfig.Carregar(cfg); return true; }
            return false;
        }

        void Aviso_Click(object sender, RoutedEventArgs e) => respostaAviso?.TrySetResult((Button)sender);

        void Aviso_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { respostaAviso?.TrySetResult(btnAvisoCancelar); e.Handled = true; }
        }

        async void AbrirLote(System.Collections.Generic.IList<string> caminhos)
        {
            var aberta = Application.Current.Windows.OfType<JanelaLote>().FirstOrDefault();
            if (aberta != null) { await aberta.Adicionar(caminhos); return; }
            var j = new JanelaLote(cfg, caminhos);
            j.Closed += (s, e) => AtualizarConta();
            j.Show();
        }

        // ---------- Menu lateral ----------

        readonly System.Collections.Generic.Dictionary<ButtonBase, object> nomes =
            new System.Collections.Generic.Dictionary<ButtonBase, object>();

        void Recolher(bool recolher)
        {
            colLado.Width = new GridLength(recolher ? 72 : 240);
            lado.Margin = recolher ? new Thickness(8, 22, 8, 16) : new Thickness(16, 22, 16, 16);
            logo.Margin = new Thickness(recolher ? 9 : 6, 0, 0, 0);
            var some = recolher ? Visibility.Collapsed : Visibility.Visible;
            logoTexto.Visibility = some;
            txtMenu.Visibility = recolher ? Visibility.Hidden : Visibility.Visible;
            cartaoConta.Visibility = some;
            txtVersao.Visibility = some;
            // Recolhido: só ícones, com o nome na dica
            if (nomes.Count == 0)
                foreach (var x in new ButtonBase[] { navBuscar, navHistorico, navConfig, btnRecolher }) nomes[x] = x.Content;
            foreach (var x in nomes)
            {
                x.Key.Content = recolher ? null : x.Value;
                x.Key.ToolTip = recolher ? x.Value : null;
            }
            btnRecolher.Tag = recolher ? "\uE76C" : "\uE76B";
            if (recolher) btnRecolher.ToolTip = "Abrir menu";
            AtualizarBotaoTema();
        }

        void Recolher_Click(object sender, RoutedEventArgs e)
        {
            cfg.MenuRecolhido = !cfg.MenuRecolhido;
            Recolher(cfg.MenuRecolhido);
            try { cfg.Salvar(); } catch { }
        }

        static readonly string[] Temas = { "sistema", "claro", "escuro" };

        void TemaLado_Click(object sender, RoutedEventArgs e)
        {
            var proximo = Temas[(Array.IndexOf(Temas, Tema.Preferencia) + 1) % Temas.Length];
            cfg.TemaApp = proximo;
            try { cfg.Salvar(); } catch { }
            Tema.Usar(proximo);
        }

        void AtualizarBotaoTema()
        {
            var nome = Tema.Preferencia == "claro" ? "Claro" : Tema.Preferencia == "escuro" ? "Escuro" : "Sistema";
            btnTema.Tag = Tema.Preferencia == "claro" ? "\uE706" : Tema.Preferencia == "escuro" ? "\uE708" : "\uE7F4";
            var texto = $"Tema: {nome}";
            if (colLado.Width.Value < 100) { btnTema.Content = null; btnTema.ToolTip = texto + " (clique para trocar)"; }
            else { btnTema.Content = texto; btnTema.ToolTip = null; }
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
