using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace KSubs
{
    public enum EstadoVideo { Fila, JaTem, Processando, Baixada, Conferir, SemLegenda, Erro, Parado }

    /// <summary>Um vídeo da lista do lote.</summary>
    public class LinhaVideo : INotifyPropertyChanged
    {
        public string Caminho { get; }
        public string Nome { get; }
        public EstadoVideo Estado { get; private set; }
        public string Texto { get; private set; }
        public string Icone { get; private set; }
        public Brush CorIcone { get; private set; }
        public string DicaIcone { get; private set; }
        public List<Pilula> Pilulas { get; private set; } = new List<Pilula>();
        /// <summary>Legenda salva (ou a que já existia).</summary>
        public string Legenda { get; private set; }
        public Visibility VisMostrar => Legenda != null && File.Exists(Legenda) ? Visibility.Visible : Visibility.Collapsed;
        public Visibility VisEscolher => Estado == EstadoVideo.Processando ? Visibility.Collapsed : Visibility.Visible;

        public LinhaVideo(string caminho, string raiz)
        {
            Caminho = caminho;
            // Nas pastas, mostra o caminho a partir da pasta escolhida ("Season 1\S01E02.mkv")
            Nome = raiz != null && caminho.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)
                ? caminho.Substring(raiz.Length).TrimStart('\\') : Path.GetFileName(caminho);
            Definir(EstadoVideo.Fila, "Na fila");
        }

        public void Definir(EstadoVideo estado, string texto, string legenda = null, params Pilula[] pilulas)
        {
            Estado = estado;
            Texto = texto;
            if (legenda != null || estado == EstadoVideo.Fila) Legenda = legenda;
            Pilulas = pilulas.ToList();
            (Icone, CorIcone, DicaIcone) = Aparencia(estado);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        }

        public void Progresso(string texto)
        {
            Texto = texto;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Texto)));
        }

        static (string, Brush, string) Aparencia(EstadoVideo e)
        {
            switch (e)
            {
                case EstadoVideo.Fila: return ("", Tema.Pincel("Texto3"), "Na fila");
                case EstadoVideo.Processando: return ("", Tema.Pincel("Acento"), "Procurando");
                case EstadoVideo.Baixada: return ("", Tema.Pincel("Verde"), "Feita exatamente para o arquivo (hash)");
                case EstadoVideo.Conferir: return ("", Tema.Pincel("Laranja"), "Não bateu pelo hash: confira a sincronia");
                case EstadoVideo.JaTem: return ("", Tema.Pincel("Texto3"), "Já tinha legenda");
                case EstadoVideo.SemLegenda: return ("", Tema.Pincel("Texto3"), "Nenhuma legenda encontrada");
                case EstadoVideo.Erro: return ("", Tema.Pincel("Vermelho"), "Erro");
                default: return ("", Tema.Pincel("Texto3"), "Parado");
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }

    /// <summary>Baixa a melhor legenda de vários vídeos (arquivos selecionados ou pastas inteiras), um por vez.</summary>
    public partial class JanelaLote : Window
    {
        readonly Config cfg;
        readonly ObservableCollection<LinhaVideo> linhas = new ObservableCollection<LinhaVideo>();
        readonly List<string> origens = new List<string>();
        bool rodando, parar, coletando;

        public JanelaLote(Config cfg, IEnumerable<string> caminhos)
        {
            this.cfg = cfg;
            Tema.Aplicar(this);
            InitializeComponent();

            cmbIdioma.ItemsSource = Idiomas.Todos;
            cmbIdioma.SelectedItem = Idiomas.Todos.FirstOrDefault(i => i.Codigo == cfg.Idioma) ?? Idiomas.Todos[0];
            chkPular.IsChecked = cfg.LotePular;
            lista.ItemsSource = linhas;
            AtualizarRodape();

            var iniciais = caminhos.ToList();
            Loaded += async (s, e) =>
            {
                Topmost = true; Activate(); Topmost = false;
                Tema.Entrar(raiz);
                await Adicionar(iniciais);
            };
        }

        /// <summary>"português (Brasil)"</summary>
        string NomeIdioma { get { var n = Idiomas.Por(IdiomaAtual).Nome; return char.ToLowerInvariant(n[0]) + n.Substring(1); } }

        string IdiomaAtual => (cmbIdioma.SelectedItem as Idioma)?.Codigo ?? "pt-br";

        /// <summary>Acrescenta arquivos e pastas (também enquanto baixa).</summary>
        public async Task Adicionar(IList<string> caminhos)
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            origens.AddRange(caminhos);
            AtualizarInfo();

            coletando = true;
            if (!rodando) Status("", "Acento", "Procurando vídeos...");
            List<string> videos;
            try { videos = await Task.Run(() => Lote.Coletar(caminhos)); }
            finally { coletando = false; }

            // Uma pasta só: os nomes aparecem relativos a ela
            var raizPasta = origens.Count == 1 && Directory.Exists(origens[0]) ? origens[0] : null;
            var existentes = new HashSet<string>(linhas.Select(l => l.Caminho), StringComparer.OrdinalIgnoreCase);
            foreach (var v in videos.Where(v => !existentes.Contains(v)))
                linhas.Add(new LinhaVideo(v, raizPasta));

            MarcarExistentes();
            AtualizarInfo();
            if (rodando) { AtualizarAndamento(); return; }
            Preparar(automatico: true);
        }

        void AtualizarInfo()
        {
            string onde;
            if (origens.Count == 1) onde = Directory.Exists(origens[0]) ? $"na pasta {Path.GetFileName(origens[0].TrimEnd('\\'))}" : "";
            else if (origens.Select(o => File.Exists(o) ? Path.GetDirectoryName(o) : o).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1)
                onde = $"em {Path.GetFileName((File.Exists(origens[0]) ? Path.GetDirectoryName(origens[0]) : origens[0]).TrimEnd('\\'))}";
            else onde = "";
            txtInfo.Text = (linhas.Count == 1 ? "1 vídeo" : $"{linhas.Count} vídeos") + (onde.Length > 0 ? " " + onde : "")
                           + ". A melhor legenda de cada um é salva ao lado dele, com o mesmo nome.";
            txtSecao.Text = linhas.Count == 0 ? "VÍDEOS" : $"VÍDEOS  ·  {linhas.Count}";
            painelVazio.Visibility = linhas.Count == 0 && !coletando ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Vídeos ainda não processados: marca os que já têm legenda (se a opção estiver ligada).</summary>
        void MarcarExistentes()
        {
            foreach (var l in linhas.Where(l => l.Estado == EstadoVideo.Fila || l.Estado == EstadoVideo.JaTem || l.Estado == EstadoVideo.Parado))
            {
                var existente = chkPular.IsChecked == true ? Lote.LegendaExistente(cfg, l.Caminho, IdiomaAtual) : null;
                if (existente != null) l.Definir(EstadoVideo.JaTem, "Já tem legenda: " + Path.GetFileName(existente), existente);
                else if (l.Estado != EstadoVideo.Fila) l.Definir(EstadoVideo.Fila, "Na fila");
            }
        }

        int NaFila => linhas.Count(l => l.Estado == EstadoVideo.Fila);

        int? RestantesHoje => cfg.Restantes.HasValue && cfg.RestantesEm.Date == DateTime.Today ? cfg.Restantes : null;

        /// <summary>Começa sozinho, a não ser que faltem downloads no dia para todos.</summary>
        void Preparar(bool automatico)
        {
            var fila = NaFila;
            var jaTem = linhas.Count(l => l.Estado == EstadoVideo.JaTem);
            btnAcao.Content = "Baixar legendas";
            btnAcao.IsEnabled = fila > 0;
            barra.Visibility = Visibility.Collapsed;

            if (linhas.Count == 0)
            {
                Status("", "Laranja", "Nenhum vídeo encontrado", "Arraste uma pasta com vídeos ou selecione os arquivos.");
                return;
            }
            if (fila == 0)
            {
                Status("", "Verde", "Nada para baixar", jaTem > 0 ? "Todos os vídeos já têm legenda neste idioma." : null);
                return;
            }
            var restantes = RestantesHoje;
            if (restantes.HasValue && fila > restantes.Value)
            {
                Status("", "Laranja", $"{Plural(fila, "vídeo", "vídeos")} para baixar, mas só {Plural(restantes.Value, "download restante", "downloads restantes")} hoje",
                    "Os primeiros da lista serão baixados até acabar o limite. O resto fica para amanhã.");
                return;
            }
            if (automatico) _ = Processar();
            else Status("", "Acento", $"{Plural(fila, "vídeo", "vídeos")} para baixar");
        }

        async Task Processar()
        {
            if (rodando) return;
            rodando = true;
            parar = false;
            btnAcao.Content = "Parar";
            btnAcao.IsEnabled = true;
            barra.Visibility = Visibility.Visible;
            cmbIdioma.IsEnabled = chkPular.IsEnabled = false;
            var buscador = new Buscador(cfg);
            string motivoParada = null;

            LinhaVideo linha;
            while (!parar && (linha = linhas.FirstOrDefault(l => l.Estado == EstadoVideo.Fila)) != null)
            {
                AtualizarAndamento();
                linha.Definir(EstadoVideo.Processando, "Lendo o arquivo...");
                lista.ScrollIntoView(linha);
                try
                {
                    var existente = chkPular.IsChecked == true ? Lote.LegendaExistente(cfg, linha.Caminho, IdiomaAtual) : null;
                    if (existente != null) { linha.Definir(EstadoVideo.JaTem, "Já tem legenda: " + Path.GetFileName(existente), existente); continue; }
                    if (!File.Exists(linha.Caminho)) { linha.Definir(EstadoVideo.Erro, "O vídeo não está mais nesta pasta"); continue; }

                    var info = await Task.Run(() => InfoArquivo.Analisar(linha.Caminho));
                    var progresso = new Progress<string>(linha.Progresso);
                    var legendas = await buscador.Buscar(Consulta.DoArquivo(info, IdiomaAtual), progresso);
                    if (legendas.Count == 0)
                    {
                        linha.Definir(EstadoVideo.SemLegenda, $"Nenhuma legenda em {NomeIdioma} para \"{info.Descricao}\"");
                        continue;
                    }
                    var melhor = legendas[0];
                    var salva = await buscador.Baixar(melhor, info, progresso);
                    MarcarBaixada(linha, melhor, salva);
                    AtualizarRodape();
                }
                catch (ErroApi ex) when (ex.Status == 406)
                {
                    linha.Definir(EstadoVideo.Parado, "Limite de downloads do dia atingido");
                    motivoParada = cfg.TemLogin ? "Acabaram os downloads de hoje."
                        : "Acabaram os downloads de hoje. Entre com sua conta do OpenSubtitles em Configurações para ter mais.";
                    parar = true;
                }
                catch (ErroApi ex) when (ex.Status == 401 || ex.Status == 403)
                {
                    var (t, d) = PainelBusca.DescreverErro(ex);
                    linha.Definir(EstadoVideo.Erro, t);
                    motivoParada = d ?? t;
                    parar = true;
                }
                catch (Exception ex)
                {
                    var (t, d) = PainelBusca.DescreverErro(ex);
                    linha.Definir(EstadoVideo.Erro, d != null ? $"{t}: {d}" : t);
                }
            }

            foreach (var l in linhas.Where(l => l.Estado == EstadoVideo.Fila && parar))
                l.Definir(EstadoVideo.Parado, motivoParada != null ? "Não baixada: " + motivoParada.Split('.')[0].ToLowerInvariant() : "Parado antes de baixar");

            rodando = false;
            cmbIdioma.IsEnabled = chkPular.IsEnabled = true;
            barra.Visibility = Visibility.Collapsed;
            Resumo(motivoParada);
        }

        void MarcarBaixada(LinhaVideo linha, Legenda l, LegendaSalva salva)
        {
            var pilulas = new List<Pilula> { l.BateHash ? Pilula.Verde("Hash exato") : Pilula.Laranja("Conferir sincronia") };
            if (l.Idioma != IdiomaAtual) pilulas.Add(Pilula.Neutra(Idiomas.Por(l.Idioma).Nome));
            if (salva.Backup != null) pilulas.Add(Pilula.Neutra("Anterior em .bak"));
            linha.Definir(l.BateHash ? EstadoVideo.Baixada : EstadoVideo.Conferir,
                $"{Path.GetFileName(salva.Caminho)}  ·  {l.Nome}", salva.Caminho, pilulas.ToArray());
        }

        void AtualizarAndamento()
        {
            var total = linhas.Count(l => l.Estado != EstadoVideo.JaTem);
            var feitos = linhas.Count(l => l.Estado != EstadoVideo.JaTem && l.Estado != EstadoVideo.Fila && l.Estado != EstadoVideo.Processando);
            barra.IsIndeterminate = false;
            barra.Maximum = Math.Max(total, 1);
            barra.Value = feitos;
            Status("", "Acento", parar ? "Parando depois deste vídeo..." : $"Baixando {Math.Min(feitos + 1, total)} de {total}",
                Contagem());
        }

        string Contagem()
        {
            int n(EstadoVideo e) => linhas.Count(l => l.Estado == e);
            var partes = new List<string>();
            var baixadas = n(EstadoVideo.Baixada) + n(EstadoVideo.Conferir);
            var conferir = n(EstadoVideo.Conferir);
            if (baixadas > 0) partes.Add(Plural(baixadas, "baixada", "baixadas") +
                (conferir == 0 ? "" : conferir == baixadas ? " sem hash (confira a sincronia)" : $", {conferir} sem hash (confira a sincronia)"));
            if (n(EstadoVideo.JaTem) > 0) partes.Add(Plural(n(EstadoVideo.JaTem), "já tinha legenda", "já tinham legenda"));
            if (n(EstadoVideo.SemLegenda) > 0) partes.Add($"{n(EstadoVideo.SemLegenda)} sem legenda no site");
            if (n(EstadoVideo.Erro) > 0) partes.Add(Plural(n(EstadoVideo.Erro), "erro", "erros"));
            if (n(EstadoVideo.Parado) > 0) partes.Add(Plural(n(EstadoVideo.Parado), "não baixada", "não baixadas"));
            return partes.Count == 0 ? null : string.Join("  ·  ", partes);
        }

        void Resumo(string motivoParada)
        {
            var parados = linhas.Count(l => l.Estado == EstadoVideo.Parado);
            var erros = linhas.Count(l => l.Estado == EstadoVideo.Erro);
            if (motivoParada != null)
                Status("", "Laranja", motivoParada.Split('.')[0], Juntar(Contagem(), motivoParada.Contains(". ") ? motivoParada.Substring(motivoParada.IndexOf(". ") + 2) : null));
            else if (parados > 0) Status("", "Texto3", "Parado", Contagem());
            else if (erros > 0) Status("", "Laranja", "Terminou com erros", Contagem());
            else Status("", "Verde", "Pronto", Contagem());

            var fila = linhas.Count(l => l.Estado == EstadoVideo.Fila || l.Estado == EstadoVideo.Parado);
            btnAcao.Content = parados > 0 ? "Continuar" : "Baixar legendas";
            btnAcao.IsEnabled = fila > 0;
        }

        static string Juntar(string a, string b) => a == null ? b : b == null ? a : a + "\n" + b;

        static string Plural(int n, string um, string varios) => n == 1 ? $"1 {um}" : $"{n} {varios}";

        void Status(string icone, string cor, string texto, string detalhe = null)
        {
            icStatus.Text = icone;
            icStatus.Foreground = Tema.Pincel(cor);
            txtStatus.Text = texto;
            txtStatus2.Text = detalhe ?? "";
            txtStatus2.Visibility = string.IsNullOrEmpty(detalhe) ? Visibility.Collapsed : Visibility.Visible;
        }

        void AtualizarRodape()
        {
            var conta = cfg.TemLogin ? "Conta " + cfg.Usuario : "Sem login";
            txtRodape.Text = RestantesHoje.HasValue ? $"{conta}  ·  {RestantesHoje} downloads restantes hoje" : conta;
        }

        // ---------- Ações ----------

        async void Acao_Click(object sender, RoutedEventArgs e)
        {
            if (rodando)
            {
                parar = true;
                btnAcao.IsEnabled = false;
                AtualizarAndamento();
                return;
            }
            foreach (var l in linhas.Where(l => l.Estado == EstadoVideo.Parado)) l.Definir(EstadoVideo.Fila, "Na fila");
            MarcarExistentes();
            await Processar();
        }

        void Opcao_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded || rodando) return;
            if (sender == chkPular)
            {
                cfg.LotePular = chkPular.IsChecked == true;
                try { cfg.Salvar(); } catch { }
            }
            MarcarExistentes();
            Preparar(automatico: false);
        }

        void Mostrar_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is LinhaVideo l && l.Legenda != null && File.Exists(l.Legenda))
                try { Process.Start("explorer.exe", $"/select,\"{l.Legenda}\""); } catch { }
        }

        void Escolher_Click(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.DataContext is LinhaVideo l) || !File.Exists(l.Caminho)) return;
            var j = new JanelaBusca(cfg, l.Caminho, true) { Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            j.painel.DefinirIdioma(IdiomaAtual);
            j.painel.LegendaBaixada += (legenda, salva) =>
            {
                if (l.Estado != EstadoVideo.Processando) MarcarBaixada(l, legenda, salva);
                AtualizarRodape();
                if (!rodando) Resumo(null);
            };
            j.Show();
        }

        void Fechar_Click(object sender, RoutedEventArgs e) => Close();

        protected override void OnClosing(CancelEventArgs e)
        {
            parar = true;
            base.OnClosing(e);
        }
    }
}
