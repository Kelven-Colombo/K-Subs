using System;
using System.Windows;

namespace KSubs
{
    /// <summary>Janela de configurações (primeira execução pelo clique direito, sem API Key).</summary>
    public partial class JanelaConfig : Window
    {
        readonly Config cfg;

        public JanelaConfig(Config cfg, bool primeiraVez = false)
        {
            this.cfg = cfg;
            Tema.Aplicar(this);
            InitializeComponent();
            txtVersao.Text = "K-Subs " + Versao.Texto;
            painel.Carregar(cfg);

            if (primeiraVez)
            {
                txtSub.Text = "Para começar, cole sua API Key do OpenSubtitles (é grátis) e clique em Salvar.";
                txtSub.Foreground = Tema.Pincel("PilLaranjaTexto");
            }

            Loaded += (s, e) =>
            {
                if (Owner == null) { Topmost = true; Activate(); Topmost = false; }
                Tema.Entrar(raiz);
                if (primeiraVez || string.IsNullOrEmpty(cfg.ApiKey)) painel.FocarApiKey();
            };
        }

        void Salvar_Click(object sender, RoutedEventArgs e)
        {
            if (painel.Salvar()) Fechar(true);
        }

        void Cancelar_Click(object sender, RoutedEventArgs e)
        {
            Fechar(false);
        }

        void Fechar(bool ok)
        {
            // DialogResult só existe quando a janela foi aberta com ShowDialog
            try { DialogResult = ok; } catch (InvalidOperationException) { Close(); }
        }
    }

    public static class Versao
    {
        public static string Texto
        {
            get
            {
                var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                return $"{v.Major}.{v.Minor}.{v.Build}";
            }
        }
    }
}
