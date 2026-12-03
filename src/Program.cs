using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Windows;

namespace KSubs
{
    static class Program
    {
        /// <summary>
        /// Uso:
        ///   KSubs.exe                      abre a tela inicial (buscar, histórico, configurações)
        ///   KSubs.exe "video.mkv"          baixa a melhor legenda
        ///   KSubs.exe --escolher "video"   mostra a lista para escolher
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
            var cfg = Config.Carregar();
            Tema.Usar(cfg.TemaApp);

            if (lista.Count == 0)
            {
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                return app.Run(new JanelaPrincipal(cfg));
            }

            var arquivo = lista[0];
            if (!File.Exists(arquivo))
            {
                Aviso($"Arquivo não encontrado:\n{arquivo}", MessageBoxImage.Warning);
                return 1;
            }

            if (string.IsNullOrWhiteSpace(cfg.ApiKey))
            {
                var ok = new JanelaConfig(cfg, primeiraVez: true).ShowDialog();
                if (ok != true || string.IsNullOrWhiteSpace(cfg.ApiKey)) return 1;
            }

            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            return app.Run(new JanelaBusca(cfg, Path.GetFullPath(arquivo), escolher));
        }

        static void Aviso(string texto, MessageBoxImage icone) =>
            MessageBox.Show(texto, "K-Subs", MessageBoxButton.OK, icone);

        static void Erro(Exception ex) =>
            Aviso("Ocorreu um erro inesperado:\n\n" + (ex?.Message ?? "desconhecido"), MessageBoxImage.Error);
    }
}
