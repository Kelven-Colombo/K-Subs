using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Windows;
using System.Windows.Threading;

namespace KSubs
{
    static class Program
    {
        /// <summary>
        /// Uso:
        ///   KSubs.exe                      abre a tela inicial (buscar, histórico, configurações)
        ///   KSubs.exe "video.mkv"          baixa a melhor legenda
        ///   KSubs.exe --escolher "video"   mostra a lista para escolher
        ///   KSubs.exe --lote "pasta" ...   baixa a melhor legenda de cada vídeo (pastas com subpastas)
        ///   KSubs.exe --instalar [--silencioso]
        ///   KSubs.exe --desinstalar [--silencioso]
        /// </summary>
        [STAThread]
        static int Main(string[] args)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (s, e) => { Erro(e.Exception); e.Handled = true; };

            var lista = args.ToList();
            bool silencioso = lista.Remove("--silencioso");

            if (lista.Remove("--instalar"))
            {
                try
                {
                    var exe = MenuContexto.Instalar();
                    if (!silencioso) Aviso($"K-Subs instalado no menu de contexto.\n\n{exe}", MessageBoxImage.Information);
                    return 0;
                }
                catch (Exception ex) { if (!silencioso) Erro(ex); return 1; }
            }

            if (lista.Remove("--desinstalar"))
            {
                if (!silencioso && MessageBox.Show("Remover o K-Subs do computador?\n(menu de contexto, atalho e configurações)",
                        "K-Subs", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                    return 1;
                MenuContexto.DesinstalarTudo();
                if (!silencioso) Aviso("K-Subs foi removido.", MessageBoxImage.Information);
                return 0;
            }

            bool escolher = lista.Remove("--escolher");
            bool lote = lista.Remove("--lote");
            var cfg = Config.Carregar();
            Tema.Usar(cfg.TemaApp);

            if (lista.Count == 0)
            {
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                return app.Run(new JanelaPrincipal(cfg));
            }

            if (escolher)
            {
                var arquivo = lista[0];
                if (!File.Exists(arquivo))
                {
                    Aviso($"Arquivo não encontrado:\n{arquivo}", MessageBoxImage.Warning);
                    return 1;
                }
                if (!GarantirApiKey(cfg)) return 1;
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                return app.Run(new JanelaBusca(cfg, Path.GetFullPath(arquivo), true));
            }

            // Vários vídeos selecionados abrem um processo cada: o primeiro recebe os caminhos dos outros
            var caminhos = lista.Select(c => { try { return Path.GetFullPath(c); } catch { return c; } }).ToList();
            if (!Instancia.Assumir(lote, caminhos)) return 0;

            Program.cfg = cfg;
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Receber(lote, caminhos);
            Instancia.Ouvir((l, c) => app.Dispatcher.BeginInvoke(new Action(() => Receber(l, c))));
            return app.Run();
        }

        static Config cfg;
        static readonly List<string> pendentes = new List<string>();
        static bool pendenteLote;
        static DispatcherTimer espera;

        /// <summary>Junta o que chega em ~0,6 s (o Explorer abre um processo por arquivo) e abre a janela certa.</summary>
        static void Receber(bool lote, List<string> caminhos)
        {
            pendentes.AddRange(caminhos);
            pendenteLote |= lote;
            if (espera == null)
            {
                espera = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
                espera.Tick += (s, e) => { espera.Stop(); AbrirPendentes(); };
            }
            espera.Stop();
            espera.Start();
        }

        static void AbrirPendentes()
        {
            var caminhos = pendentes.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var lote = pendenteLote;
            pendentes.Clear();
            pendenteLote = false;

            try
            {
                if (caminhos.Count > 0 && GarantirApiKey(cfg))
                {
                    var aberta = Application.Current.Windows.OfType<JanelaLote>().FirstOrDefault();
                    if (aberta != null) aberta.Adicionar(caminhos);
                    else if (!lote && caminhos.Count == 1 && !Directory.Exists(caminhos[0]))
                    {
                        if (File.Exists(caminhos[0])) Mostrar(new JanelaBusca(cfg, caminhos[0], false));
                        else Aviso($"Arquivo não encontrado:\n{caminhos[0]}", MessageBoxImage.Warning);
                    }
                    else Mostrar(new JanelaLote(cfg, caminhos));
                }
            }
            catch (Exception ex) { Erro(ex); }

            if (Application.Current.Windows.Count == 0) Application.Current.Shutdown();
        }

        static void Mostrar(Window j)
        {
            j.Closed += (s, e) => { if (Application.Current.Windows.Count == 0) Application.Current.Shutdown(); };
            j.Show();
        }

        static bool GarantirApiKey(Config cfg)
        {
            if (!string.IsNullOrWhiteSpace(cfg.ApiKey)) return true;
            var ok = new JanelaConfig(cfg, primeiraVez: true).ShowDialog();
            return ok == true && !string.IsNullOrWhiteSpace(cfg.ApiKey);
        }

        static void Aviso(string texto, MessageBoxImage icone) =>
            MessageBox.Show(texto, "K-Subs", MessageBoxButton.OK, icone);

        static void Erro(Exception ex) =>
            Aviso("Ocorreu um erro inesperado:\n\n" + (ex?.Message ?? "desconhecido"), MessageBoxImage.Error);
    }
}
