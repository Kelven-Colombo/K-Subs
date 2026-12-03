using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace KSubs
{
    /// <summary>Janela aberta pelo menu de contexto: busca para o vídeo, mostra as opções e baixa.</summary>
    public partial class JanelaBusca : Window
    {
        readonly Config cfg;
        readonly string caminho;
        readonly bool modoEscolha;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        int contagem;

        public JanelaBusca(Config cfg, string caminho, bool modoEscolha)
        {
            this.cfg = cfg;
            this.caminho = caminho;
            this.modoEscolha = modoEscolha;

            Tema.Aplicar(this);
            InitializeComponent();
            painel.Iniciar(cfg, telaInicial: false);

            txtTitulo.Text = Path.GetFileNameWithoutExtension(caminho);
            txtArquivo.Text = Path.GetFileName(caminho);
            txtArquivo.ToolTip = caminho;
            AtualizarRodape();

            painel.ArquivoAnalisado += info =>
            {
                txtTitulo.Text = info.Descricao;
                txtInfo.Text = PainelBusca.DescreverArquivo(info);
                Title = $"{info.Descricao} — K-Subs";
            };
            painel.TituloReconhecido += titulo =>
            {
                txtTitulo.Text = titulo;
                Title = $"{titulo} — K-Subs";
            };
            painel.LegendaBaixada += (legenda, salva) =>
            {
                AtualizarRodape();
                if (!modoEscolha && cfg.FecharAutomaticamente && legenda.BateHash && contagem == 0)
                {
                    contagem = 6;
                    btnFechar.Content = $"Fechar ({contagem})";
                    timer.Start();
                }
            };

            timer.Tick += (s, e) =>
            {
                contagem--;
                if (contagem <= 0) { timer.Stop(); Close(); }
                else btnFechar.Content = $"Fechar ({contagem})";
            };
            PreviewMouseDown += (s, e) => { if (!ReferenceEquals(e.OriginalSource, btnFechar)) PararContagem(); };
            PreviewKeyDown += (s, e) => PararContagem();

            Loaded += async (s, e) =>
            {
                // Aberta pelo Explorer, a janela às vezes nasce atrás dele
                Topmost = true; Activate(); Topmost = false;
                Tema.Entrar(raiz);
                await painel.AbrirArquivo(caminho, baixarMelhor: !modoEscolha);
            };
        }

        void AtualizarRodape()
        {
            var conta = cfg.TemLogin ? "Conta " + cfg.Usuario : "Sem login";
            txtRodape.Text = cfg.Restantes.HasValue && cfg.RestantesEm.Date == DateTime.Today
                ? $"{conta}  ·  {cfg.Restantes} downloads restantes hoje"
                : conta;
        }

        void PararContagem()
        {
            if (!timer.IsEnabled) return;
            timer.Stop();
            btnFechar.Content = "Fechar";
        }

        void AbrirApp_Click(object sender, RoutedEventArgs e)
        {
            try { Process.Start(Process.GetCurrentProcess().MainModule.FileName); } catch { }
        }

        void Site_Click(object sender, RoutedEventArgs e) => painel.AbrirSite();

        void Fechar_Click(object sender, RoutedEventArgs e) => Close();
    }
}
