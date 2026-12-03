using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace KSubs
{
    /// <summary>
    /// Instala o programa em %LOCALAPPDATA%\Programs\KSubs e cria o submenu
    /// "K-Subs" no clique direito dos vídeos. Tudo em HKCU: não pede administrador.
    /// </summary>
    public static class MenuContexto
    {
        const string Chave = "KSubs";
        const string ChaveDesinstalar = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\KSubs";

        public static readonly string[] Extensoes =
        {
            ".mkv", ".mp4", ".avi", ".m4v", ".mov", ".wmv", ".mpg", ".mpeg", ".ts", ".m2ts",
            ".mts", ".webm", ".flv", ".divx", ".xvid", ".ogm", ".ogv", ".3gp", ".vob", ".rmvb", ".asf",
        };

        public static string PastaInstalacao =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "KSubs");

        public static string ExeInstalado => Path.Combine(PastaInstalacao, "KSubs.exe");

        static string Atalho =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "K-Subs.lnk");

        static string ChaveExtensao(string ext) => $@"Software\Classes\SystemFileAssociations\{ext}\shell\{Chave}";

        // Clique direito numa pasta e no fundo de uma pasta aberta
        static readonly string ChavePasta = $@"Software\Classes\Directory\shell\{Chave}";
        static readonly string ChaveFundoPasta = $@"Software\Classes\Directory\Background\shell\{Chave}";

        public static bool Instalado
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(ChaveExtensao(".mkv")))
                    return k != null;
            }
        }

        /// <summary>Copia o .exe para a pasta de programas do usuário e registra o menu. Devolve o caminho do .exe.</summary>
        public static string Instalar()
        {
            var atual = Process.GetCurrentProcess().MainModule.FileName;
            var exe = ExeInstalado;

            if (!string.Equals(Path.GetFullPath(atual), Path.GetFullPath(exe), StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(PastaInstalacao);
                // Sobras de atualizações anteriores (as que ainda estiverem abertas ficam para a próxima)
                foreach (var sobra in Directory.GetFiles(PastaInstalacao, "KSubs.exe*.old"))
                    try { File.Delete(sobra); } catch { }
                try { File.Copy(atual, exe, true); }
                catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && File.Exists(exe))
                {
                    // Versão anterior aberta: o Windows deixa renomear um .exe em uso.
                    // Nome único, porque outra versão ainda mais antiga também pode estar aberta.
                    var antigo = $"{exe}.{Guid.NewGuid():N}.old";
                    File.Move(exe, antigo);
                    try { File.Copy(atual, exe, true); }
                    catch
                    {
                        // Não deixa o menu apontando para um .exe que sumiu
                        try { if (File.Exists(exe)) File.Delete(exe); File.Move(antigo, exe); } catch { }
                        throw;
                    }
                }
            }

            var icone = $"\"{exe}\",0";
            foreach (var ext in Extensoes)
            {
                Registry.CurrentUser.DeleteSubKeyTree(ChaveExtensao(ext), false);
                using (var k = Registry.CurrentUser.CreateSubKey(ChaveExtensao(ext)))
                {
                    k.SetValue("MUIVerb", "K-Subs");
                    k.SetValue("Icon", icone);
                    k.SetValue("SubCommands", "");
                    // Sem limite de 15 arquivos selecionados; todos caem numa janela só (ver Instancia)
                    k.SetValue("MultiSelectModel", "Player");
                    Comando(k, "01baixar", "Baixar a melhor legenda", $"\"{exe}\" \"%1\"", icone, false);
                    Comando(k, "02escolher", "Escolher a legenda...", $"\"{exe}\" --escolher \"%1\"", icone, false);
                    Comando(k, "03abrir", "Abrir o K-Subs", $"\"{exe}\"", null, true);
                }
            }

            foreach (var (chave, arg) in new[] { (ChavePasta, "%1"), (ChaveFundoPasta, "%V") })
            {
                Registry.CurrentUser.DeleteSubKeyTree(chave, false);
                using (var k = Registry.CurrentUser.CreateSubKey(chave))
                {
                    k.SetValue("MUIVerb", "K-Subs");
                    k.SetValue("Icon", icone);
                    k.SetValue("SubCommands", "");
                    k.SetValue("MultiSelectModel", "Player");
                    Comando(k, "01lote", "Baixar as legendas da pasta", $"\"{exe}\" --lote \"{arg}\"", icone, false);
                    Comando(k, "03abrir", "Abrir o K-Subs", $"\"{exe}\"", null, true);
                }
            }

            using (var u = Registry.CurrentUser.CreateSubKey(ChaveDesinstalar))
            {
                u.SetValue("DisplayName", "K-Subs");
                u.SetValue("DisplayIcon", exe);
                u.SetValue("DisplayVersion", System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
                u.SetValue("Publisher", "K-Subs");
                u.SetValue("InstallLocation", PastaInstalacao);
                u.SetValue("UninstallString", $"\"{exe}\" --desinstalar");
                u.SetValue("NoModify", 1, RegistryValueKind.DWord);
                u.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                u.SetValue("EstimatedSize", (int)(new FileInfo(exe).Length / 1024), RegistryValueKind.DWord);
            }

            try { CriarAtalho(exe); } catch { /* atalho é opcional */ }
            AvisarExplorer();
            return exe;
        }

        static void Comando(RegistryKey pai, string id, string texto, string comando, string icone, bool separadorAntes)
        {
            using (var k = pai.CreateSubKey($@"shell\{id}"))
            {
                k.SetValue("MUIVerb", texto);
                if (icone != null) k.SetValue("Icon", icone);
                if (separadorAntes) k.SetValue("CommandFlags", 0x20, RegistryValueKind.DWord); // ECF_SEPARATORBEFORE
                k.SetValue("MultiSelectModel", "Player");
                using (var c = k.CreateSubKey("command"))
                    c.SetValue("", comando);
            }
        }

        public static void RemoverMenu()
        {
            foreach (var ext in Extensoes)
                Registry.CurrentUser.DeleteSubKeyTree(ChaveExtensao(ext), false);
            Registry.CurrentUser.DeleteSubKeyTree(ChavePasta, false);
            Registry.CurrentUser.DeleteSubKeyTree(ChaveFundoPasta, false);
            AvisarExplorer();
        }

        /// <summary>Remove menu, atalho, entrada em "Aplicativos instalados", configurações e o próprio .exe.</summary>
        public static void DesinstalarTudo()
        {
            RemoverMenu();
            Registry.CurrentUser.DeleteSubKeyTree(ChaveDesinstalar, false);
            try { if (File.Exists(Atalho)) File.Delete(Atalho); } catch { }
            try { if (Directory.Exists(Config.Pasta)) Directory.Delete(Config.Pasta, true); } catch { }

            // O .exe em uso não pode se apagar: pede para o cmd apagar a pasta daqui a 2 segundos
            if (Directory.Exists(PastaInstalacao))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{PastaInstalacao}\"",
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    UseShellExecute = false,
                });
            }
        }

        static void CriarAtalho(string exe)
        {
            var tipo = Type.GetTypeFromProgID("WScript.Shell");
            dynamic shell = Activator.CreateInstance(tipo);
            try
            {
                dynamic atalho = shell.CreateShortcut(Atalho);
                atalho.TargetPath = exe;
                atalho.WorkingDirectory = PastaInstalacao;
                atalho.Description = "Buscar legendas com o K-Subs";
                atalho.IconLocation = exe + ",0";
                atalho.Save();
                Marshal.FinalReleaseComObject(atalho);
            }
            finally { Marshal.FinalReleaseComObject(shell); }
        }

        [DllImport("shell32.dll")]
        static extern void SHChangeNotify(int eventId, int flags, IntPtr item1, IntPtr item2);

        static void AvisarExplorer()
        {
            try { SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); } catch { } // SHCNE_ASSOCCHANGED
        }
    }
}
