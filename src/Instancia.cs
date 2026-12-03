using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace KSubs
{
    /// <summary>
    /// Com vários vídeos selecionados, o Explorer abre um K-Subs para cada um. O primeiro fica
    /// como principal e os outros só entregam o caminho para ele (por um named pipe) e fecham,
    /// para tudo cair numa janela só.
    /// </summary>
    public static class Instancia
    {
        static Mutex mutex;
        static readonly string Nome = "KSubs-" + (WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName)
                                      + "-" + System.Diagnostics.Process.GetCurrentProcess().SessionId;

        /// <summary>true: este processo é o principal. false: os caminhos foram entregues a outro K-Subs aberto.</summary>
        public static bool Assumir(bool lote, IList<string> caminhos)
        {
            mutex = new Mutex(false, @"Local\" + Nome);
            if (Pegar(0)) return true;
            if (Enviar(lote, caminhos)) return false;
            // O principal está fechando: espera ele soltar e assume
            return Pegar(4000) || !Enviar(lote, caminhos);
        }

        static bool Pegar(int ms)
        {
            try { return mutex.WaitOne(ms); }
            catch (AbandonedMutexException) { return true; }
        }

        static bool Enviar(bool lote, IList<string> caminhos)
        {
            try
            {
                using (var c = new NamedPipeClientStream(".", Nome, PipeDirection.Out))
                {
                    c.Connect(5000);
                    using (var w = new StreamWriter(c, new UTF8Encoding(false)))
                    {
                        w.WriteLine(lote ? "lote" : "baixar");
                        foreach (var x in caminhos) w.WriteLine(x);
                    }
                }
                return true;
            }
            catch { return false; }
        }

        /// <summary>Recebe os caminhos dos outros K-Subs (em outra thread) e chama recebido(lote, caminhos).</summary>
        public static void Ouvir(Action<bool, List<string>> recebido)
        {
            var t = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        using (var s = new NamedPipeServerStream(Nome, PipeDirection.In, 1))
                        {
                            s.WaitForConnection();
                            using (var r = new StreamReader(s, Encoding.UTF8))
                            {
                                var modo = r.ReadLine();
                                var lista = new List<string>();
                                string linha;
                                while ((linha = r.ReadLine()) != null)
                                    if (linha.Length > 0) lista.Add(linha);
                                if (lista.Count > 0) recebido(modo == "lote", lista);
                            }
                        }
                    }
                    catch { Thread.Sleep(200); }
                }
            }) { IsBackground = true, Name = "KSubs-pipe" };
            t.Start();
        }
    }
}
