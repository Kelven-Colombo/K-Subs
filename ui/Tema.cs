using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

namespace KSubs
{
    /// <summary>
    /// Tema claro/escuro (padrão visual: azul-noite no escuro, branco azulado no claro).
    /// Os pincéis do Tema.xaml são sempre os mesmos objetos: trocar de tema muda a cor de cada um
    /// no lugar, então tudo o que já está na tela (inclusive pincéis pegos pelo código) acompanha.
    /// </summary>
    public static class Tema
    {
        static ResourceDictionary dicionario;
        static readonly List<WeakReference<Window>> janelas = new List<WeakReference<Window>>();
        static string preferencia = "sistema";
        static bool ouvindoSistema;

        /// <summary>"sistema", "claro" ou "escuro", como o usuário escolheu.</summary>
        public static string Preferencia => preferencia;

        /// <summary>O tema mudou (para os seletores de tema ficarem em sincronia).</summary>
        public static event Action Mudou;

        /// <summary>O tema em uso agora (já resolvido o "sistema").</summary>
        public static bool Claro { get; private set; }

        public static ResourceDictionary Dicionario =>
            dicionario ??= (ResourceDictionary)Application.LoadComponent(new Uri("/KSubs;component/ui/Tema.xaml", UriKind.Relative));

        // Chave → (escuro, claro). Formato #AARRGGBB ou #RRGGBB.
        static readonly Dictionary<string, (string Escuro, string Claro)> Cores = new Dictionary<string, (string, string)>
        {
            ["Fundo"] = ("#0A101D", "#F4F6FB"),
            ["FundoCartao"] = ("#1A2440", "#FFFFFF"),
            ["Campo"] = ("#1A2440", "#FFFFFF"),
            ["Elevado"] = ("#273354", "#FFFFFF"),
            ["Linha"] = ("#3C4A73", "#DBE1EC"),
            ["BordaCartao"] = ("#1AFFFFFF", "#DBE1EC"),
            ["Texto"] = ("#E9EDF5", "#101828"),
            ["Texto2"] = ("#C2CAD9", "#47536B"),
            ["Texto3"] = ("#A6B3CB", "#606D86"),
            ["Desligado"] = ("#8796B3", "#939EB4"),

            ["Acento"] = ("#4CC9F0", "#2753B8"),
            ["Foco"] = ("#4CC9F0", "#5B86E5"),
            ["Hover"] = ("#1A3373", "#DBE6FD"),
            ["HoverBorda"] = ("#5B86E5", "#8FB0F5"),
            ["Selecao"] = ("#10263F", "#EFF4FF"),
            ["LigadoFundo"] = ("#10263F", "#EFF4FF"),
            ["LigadoTexto"] = ("#D9F4FD", "#1A3373"),
            ["LigadoBorda"] = ("#4CC9F0", "#2753B8"),
            ["Marca"] = ("#3668D6", "#3668D6"),

            ["Verde"] = ("#00BC7D", "#00A36C"),
            ["Laranja"] = ("#FFB900", "#D08700"),
            ["Vermelho"] = ("#FB2C36", "#E7000B"),

            ["PilVerdeFundo"] = ("#2E00BC7D", "#D0FAE5"),
            ["PilVerdeTexto"] = ("#A4F4CF", "#006045"),
            ["PilAzulFundo"] = ("#383668D6", "#DBE6FD"),
            ["PilAzulTexto"] = ("#B9CDFA", "#1A3373"),
            ["PilNeutraFundo"] = ("#3C4A73", "#E9EDF5"),
            ["PilNeutraTexto"] = ("#E9EDF5", "#47536B"),
            ["PilLaranjaFundo"] = ("#2EFFB900", "#FEF3C6"),
            ["PilLaranjaTexto"] = ("#FEE685", "#7B3306"),
            ["PilVermelhaFundo"] = ("#2EFB2C36", "#FFE2E2"),
            ["PilVermelhaTexto"] = ("#FFC9C9", "#9F0712"),

            ["Trilho"] = ("#3C4A73", "#C2CAD9"),
            ["CorPolegar"] = ("#3C4A73", "#C2CAD9"),
        };

        // Degradês: chave → (escuro, claro), cada um com as cores das paradas
        static readonly Dictionary<string, (string[] Escuro, string[] Claro)> Degrades = new Dictionary<string, (string[], string[])>
        {
            ["Principal"] = (new[] { "#3668D6", "#2753B8" }, new[] { "#3668D6", "#2753B8" }),
            ["Lateral"] = (new[] { "#0D1526", "#0A101E" }, new[] { "#16244C", "#0F1A39" }),
            // Luz de fundo: marca no canto superior direito, brilho no inferior esquerdo
            ["LuzFundo1"] = (new[] { "#423668D6", "#003668D6" }, new[] { "#295B86E5", "#005B86E5" }),
            ["LuzFundo2"] = (new[] { "#174CC9F0", "#004CC9F0" }, new[] { "#1A4CC9F0", "#004CC9F0" }),
        };

        /// <summary>Chamar no construtor, antes do InitializeComponent.</summary>
        public static void Aplicar(Window janela)
        {
            janela.Resources.MergedDictionaries.Add(Dicionario);
            janelas.Add(new WeakReference<Window>(janela));
            janela.SourceInitialized += (s, e) => AjustarBarra(janela);
        }

        /// <summary>Para UserControls: chamar no construtor, antes do InitializeComponent.</summary>
        public static void AplicarRecursos(FrameworkElement elemento) =>
            elemento.Resources.MergedDictionaries.Add(Dicionario);

        public static Brush Pincel(string chave) => (Brush)Dicionario[chave];

        /// <summary>"sistema", "claro" ou "escuro". Pode ser chamado a qualquer momento: as janelas abertas acompanham.</summary>
        public static void Usar(string tema)
        {
            preferencia = tema == "claro" || tema == "escuro" ? tema : "sistema";
            if (!ouvindoSistema)
            {
                ouvindoSistema = true;
                SystemEvents.UserPreferenceChanged += (s, e) =>
                {
                    if (preferencia == "sistema" && e.Category == UserPreferenceCategory.General)
                        Application.Current?.Dispatcher.BeginInvoke(new Action(() => Usar("sistema")));
                };
            }
            Pintar(preferencia == "claro" || (preferencia == "sistema" && SistemaClaro()));
            Mudou?.Invoke();
        }

        /// <summary>Entrada de tela: aparece e sobe alguns pixels (200 ms). Respeita "efeitos de animação" do Windows.</summary>
        public static void Entrar(UIElement el, double deslocamento = 6, int ms = 200)
        {
            if (el == null || !SystemParameters.ClientAreaAnimation) return;
            var t = new TranslateTransform();
            el.RenderTransform = t;
            var curva = new CubicEase { EasingMode = EasingMode.EaseOut };
            var dur = TimeSpan.FromMilliseconds(ms);
            el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = curva });
            t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(deslocamento, 0, dur) { EasingFunction = curva });
        }

        static bool SistemaClaro()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return k?.GetValue("AppsUseLightTheme") is int v && v != 0;
            }
            catch { return false; }
        }

        static void Pintar(bool claro)
        {
            Claro = claro;
            foreach (var c in Cores)
                if (Dicionario[c.Key] is SolidColorBrush p && !p.IsFrozen)
                    p.Color = Cor(claro ? c.Value.Claro : c.Value.Escuro);
            foreach (var d in Degrades)
                if (Dicionario[d.Key] is GradientBrush g && !g.IsFrozen)
                {
                    var cores = claro ? d.Value.Claro : d.Value.Escuro;
                    for (int i = 0; i < g.GradientStops.Count && i < cores.Length; i++)
                        g.GradientStops[i].Color = Cor(cores[i]);
                }

            janelas.RemoveAll(w => !w.TryGetTarget(out _));
            foreach (var w in janelas)
                if (w.TryGetTarget(out var j)) AjustarBarra(j);
        }

        static Color Cor(string hex) => (Color)ColorConverter.ConvertFromString(hex);

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);

        /// <summary>Barra de título na cor do fundo, escura ou clara, e cantos arredondados no Windows 11.</summary>
        static void AjustarBarra(Window janela)
        {
            try
            {
                var h = new WindowInteropHelper(janela).Handle;
                if (h == IntPtr.Zero) return;
                int escuro = Claro ? 0 : 1;
                DwmSetWindowAttribute(h, 20, ref escuro, 4);          // DWMWA_USE_IMMERSIVE_DARK_MODE
                var f = ((SolidColorBrush)Pincel("Fundo")).Color;
                int cor = f.R | (f.G << 8) | (f.B << 16);             // COLORREF (BGR)
                DwmSetWindowAttribute(h, 35, ref cor, 4);             // DWMWA_CAPTION_COLOR (Windows 11)
                int canto = 2;
                DwmSetWindowAttribute(h, 33, ref canto, 4);           // DWMWA_WINDOW_CORNER_PREFERENCE = arredondado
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

        static Pilula Nova(string t, string cor) =>
            new Pilula { Texto = t, Fundo = Tema.Pincel($"Pil{cor}Fundo"), Cor = Tema.Pincel($"Pil{cor}Texto") };

        public static Pilula Verde(string t) => Nova(t, "Verde");
        public static Pilula Azul(string t) => Nova(t, "Azul");
        public static Pilula Neutra(string t) => Nova(t, "Neutra");
        public static Pilula Laranja(string t) => Nova(t, "Laranja");
        public static Pilula Vermelha(string t) => Nova(t, "Vermelha");
    }
}
