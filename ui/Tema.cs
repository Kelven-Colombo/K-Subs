using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace KSubs
{
    /// <summary>Aplica o tema escuro (Tema.xaml) e a barra de título escura nas janelas.</summary>
    public static class Tema
    {
        static ResourceDictionary dicionario;

        public static ResourceDictionary Dicionario =>
            dicionario ??= (ResourceDictionary)Application.LoadComponent(new Uri("/KSubs;component/ui/Tema.xaml", UriKind.Relative));

        /// <summary>Chamar no construtor, antes do InitializeComponent.</summary>
        public static void Aplicar(Window janela)
        {
            janela.Resources.MergedDictionaries.Add(Dicionario);
            janela.SourceInitialized += (s, e) => BarraEscura(janela);
        }

        /// <summary>Para UserControls: chamar no construtor, antes do InitializeComponent.</summary>
        public static void AplicarRecursos(FrameworkElement elemento) =>
            elemento.Resources.MergedDictionaries.Add(Dicionario);

        public static Brush Pincel(string chave) => (Brush)Dicionario[chave];

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);

        static void BarraEscura(Window janela)
        {
            try
            {
                var h = new WindowInteropHelper(janela).Handle;
                int escuro = 1;
                DwmSetWindowAttribute(h, 20, ref escuro, 4);          // DWMWA_USE_IMMERSIVE_DARK_MODE
                int cor = 0x0020201E;                                 // #1E1E20 em BGR
                DwmSetWindowAttribute(h, 35, ref cor, 4);             // DWMWA_CAPTION_COLOR (Windows 11)
            }
            catch { }
        }

        public static void Abrir(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }
    }

    /// <summary>Etiqueta colorida mostrada nas linhas da lista.</summary>
    public class Pilula
    {
        public string Texto { get; set; }
        public Brush Fundo { get; set; }
        public Brush Cor { get; set; }

        public static Pilula Verde(string t) => new Pilula { Texto = t, Fundo = Tema.Pincel("PilVerdeFundo"), Cor = Tema.Pincel("Verde") };
        public static Pilula Azul(string t) => new Pilula { Texto = t, Fundo = Tema.Pincel("PilAzulFundo"), Cor = Tema.Pincel("PilAzulTexto") };
        public static Pilula Neutra(string t) => new Pilula { Texto = t, Fundo = Tema.Pincel("PilNeutraFundo"), Cor = Tema.Pincel("PilNeutraTexto") };
        public static Pilula Laranja(string t) => new Pilula { Texto = t, Fundo = Tema.Pincel("PilLaranjaFundo"), Cor = Tema.Pincel("Laranja") };
        public static Pilula Vermelha(string t) => new Pilula { Texto = t, Fundo = Tema.Pincel("PilVermelhaFundo"), Cor = Tema.Pincel("PilVermelhaTexto") };
    }
}
