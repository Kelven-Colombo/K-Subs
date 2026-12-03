using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace KSubs
{
    /// <summary>
    /// Busca completa: campos (título, temporada, episódio, ano, idioma), status, filtros,
    /// ordenação e lista. Usado na tela inicial e na janela do menu de contexto.
    /// </summary>
    public partial class PainelBusca : UserControl
    {
        Config cfg;
        List<LinhaLegenda> todas = new List<LinhaLegenda>();
        Consulta ultimaConsulta;
        string ultimaSalva;
        bool ocupado;
        bool modoTelaInicial;

        public InfoArquivo Arquivo { get; private set; }

        /// <summary>O vídeo foi lido (para o cabeçalho da janela).</summary>
        public event Action<InfoArquivo> ArquivoAnalisado;
        /// <summary>O filme foi reconhecido pelo hash: título oficial.</summary>
        public event Action<string> TituloReconhecido;
        /// <summary>Uma legenda foi salva.</summary>
        public event Action<Legenda, LegendaSalva> LegendaBaixada;
        /// <summary>Vários vídeos ou uma pasta (tela inicial): baixar em lote.</summary>
        public event Action<IList<string>> LoteSolicitado;

        public PainelBusca()
        {
            Tema.AplicarRecursos(this);
            InitializeComponent();
            cmbIdioma.ItemsSource = Idiomas.Todos;
            cmbOrdem.SelectedIndex = 0;
            Atualizar();
        }

        public void Iniciar(Config config, bool telaInicial)
        {
            cfg = config;
            modoTelaInicial = telaInicial;
            cartaoArquivo.Visibility = telaInicial ? Visibility.Visible : Visibility.Collapsed;
            DefinirIdioma(cfg.Idioma);
            if (telaInicial)
                Status(Estado.Pronto, "Pronto para buscar",
                    "Digite o título e clique em Buscar, ou arraste um vídeo para achar a legenda exata dele.");
            AtualizarCartaoArquivo();
        }

        public void DefinirIdioma(string codigo) =>
            cmbIdioma.SelectedItem = Idiomas.Todos.FirstOrDefault(i => i.Codigo == codigo) ?? Idiomas.Todos[0];

        string IdiomaAtual => (cmbIdioma.SelectedItem as Idioma)?.Codigo ?? "pt-br";

        public void FocarTitulo() => txtTitulo.Focus();

        // ---------- Arquivo de vídeo ----------

        /// <summary>Lê o vídeo, preenche os campos e busca. Com baixarMelhor, já baixa a primeira.</summary>
        public async Task AbrirArquivo(string caminho, bool baixarMelhor)
        {
            if (ocupado) return;
            Ocupado(true);
            try
            {
                Status(Estado.Buscando, "Lendo o arquivo...");
                Arquivo = await Task.Run(() => InfoArquivo.Analisar(caminho));
                AtualizarCartaoArquivo();
                ArquivoAnalisado?.Invoke(Arquivo);
                PreencherCampos(Consulta.DoArquivo(Arquivo, IdiomaAtual));
            }
            catch (Exception ex)
            {
                Erro(ex);
                Ocupado(false);
                return;
            }
            Ocupado(false);
            await Executar(baixarMelhor);
        }

        void AtualizarCartaoArquivo()
        {
            if (!modoTelaInicial) return;
            if (Arquivo == null)
            {
                icArquivo.Text = "";
                txtArquivoTitulo.Text = "Arraste um vídeo ou uma pasta para cá";
                txtArquivoInfo.Text = "Acha a legenda feita exatamente para o vídeo e salva com o nome certo. Com uma pasta, baixa todas.";
                txtArquivoInfo.ToolTip = null;
                btnRemoverArquivo.Visibility = Visibility.Collapsed;
            }
            else
            {
                icArquivo.Text = "";
                txtArquivoTitulo.Text = Path.GetFileName(Arquivo.Caminho);
                txtArquivoInfo.Text = DescreverArquivo(Arquivo) + "  ·  " + Arquivo.Pasta;
                txtArquivoInfo.ToolTip = Arquivo.Caminho;
                btnRemoverArquivo.Visibility = Visibility.Visible;
            }
        }

        public static string DescreverArquivo(InfoArquivo a)
        {
            var partes = new List<string>();
            if (a.EhSerie) partes.Add($"Temporada {a.Temporada}, episódio {a.Episodio}");
            else if (a.Ano.HasValue) partes.Add(a.Ano.ToString());
            if (a.Resolucao != null) partes.Add(a.Resolucao);
            if (a.Fonte != null) partes.Add(NomeFonte(a.Fonte));
            if (a.Grupo != null) partes.Add("grupo " + a.Grupo.ToUpperInvariant());
            partes.Add(Tamanho(a.Tamanho));
            return string.Join("  ·  ", partes);
        }

        static string NomeFonte(string f)
        {
            switch (f)
            {
                case "bluray": return "BluRay";
                case "web": return "WEB";
                case "hdtv": return "HDTV";
                case "dvd": return "DVD";
                case "cam": return "CAM";
                default: return f.ToUpperInvariant();
            }
        }

        static string Tamanho(long bytes)
        {
            var pt = CultureInfo.GetCultureInfo("pt-BR");
            double gb = bytes / 1024d / 1024d / 1024d;
            return gb >= 1 ? gb.ToString("0.0", pt) + " GB" : (bytes / 1024d / 1024d).ToString("0", pt) + " MB";
        }

        // ---------- Campos ----------

        void PreencherCampos(Consulta c)
        {
            var ti = CultureInfo.GetCultureInfo("pt-BR").TextInfo;
            txtTitulo.Text = string.IsNullOrEmpty(c.Titulo) ? "" : ti.ToTitleCase(c.Titulo);
            txtTemporada.Text = c.Temporada?.ToString() ?? "";
            txtEpisodio.Text = c.Episodio?.ToString() ?? "";
            txtAno.Text = c.Ano?.ToString() ?? "";
        }

        static int? Numero(TextBox t) =>
            int.TryParse(t.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= 0 ? n : (int?)null;

        Consulta LerCampos() => new Consulta
        {
            Titulo = txtTitulo.Text.Trim(),
            Temporada = Numero(txtTemporada),
            Episodio = Numero(txtEpisodio),
            Ano = Numero(txtAno),
            Idioma = IdiomaAtual,
            Arquivo = Arquivo,
        };

        // ---------- Busca ----------

        async Task Executar(bool baixarMelhor)
        {
            if (ocupado) return;
            var c = LerCampos();
            if (string.IsNullOrWhiteSpace(c.Titulo) && Arquivo == null)
            {
                Status(Estado.Aviso, "Digite o título do filme ou série", "Ou arraste um vídeo para a janela.");
                txtTitulo.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(cfg.ApiKey))
            {
                Status(Estado.Erro, "Falta a API Key do OpenSubtitles", "Cole a chave em Configurações para poder buscar.");
                return;
            }

            Ocupado(true);
            try
            {
                var progresso = new Progress<string>(m => Status(Estado.Buscando, m));
                var legendas = await new Buscador(cfg).Buscar(c, progresso);
                ultimaConsulta = c;

                bool variosIdiomas = legendas.Select(l => l.Idioma).Distinct().Count() > 1;
                todas = legendas.Select((l, i) => new LinhaLegenda(l, i == 0 && l.Pontos > 0, variosIdiomas)).ToList();
                LimparFiltros();
                Atualizar();

                var oficial = legendas.FirstOrDefault(l => l.BateHash && !string.IsNullOrWhiteSpace(l.TituloFilme));
                if (oficial != null && !c.EhSerie)
                    TituloReconhecido?.Invoke(oficial.Ano > 0 && !oficial.TituloFilme.Contains(oficial.Ano.ToString())
                        ? $"{oficial.TituloFilme} ({oficial.Ano})" : oficial.TituloFilme);

                var nomeIdioma = Idiomas.Por(c.Idioma).Nome;
                nomeIdioma = char.ToLowerInvariant(nomeIdioma[0]) + nomeIdioma.Substring(1); // "português (Brasil)"
                if (legendas.Count == 0)
                {
                    Status(Estado.Aviso, $"Nenhuma legenda em {nomeIdioma} encontrada",
                        "Confira o título, tire o ano ou o episódio, ou tente outro idioma.");
                    return;
                }

                if (baixarMelhor)
                {
                    Ocupado(false);
                    await Baixar(todas[0]);
                    return;
                }

                var exatas = legendas.Count(l => l.BateHash);
                string detalhe;
                if (Arquivo == null) detalhe = "Escolha uma e clique em Baixar. Você escolhe onde salvar.";
                else if (exatas > 0) detalhe = $"{exatas} feita(s) exatamente para este arquivo (hash). Escolha uma e clique em Baixar.";
                else detalhe = "Nenhuma foi feita exatamente para este arquivo; as primeiras são as mais parecidas.";
                Status(Estado.Pronto, $"{legendas.Count} legenda(s) em {nomeIdioma}", detalhe);
                lista.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                Erro(ex);
            }
            finally
            {
                Ocupado(false);
            }
        }

        async Task Baixar(LinhaLegenda linha)
        {
            if (ocupado || linha == null) return;
            var l = linha.Legenda;

            string pasta = null, nome = null;
            if (Arquivo == null)
            {
                // Busca só por texto: pergunta onde salvar
                var sugestao = NomeSeguro(l.Nome) + "." + Idiomas.Por(l.Idioma).Sufixo;
                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "Salvar legenda",
                    FileName = sugestao,
                    DefaultExt = ".srt",
                    AddExtension = true,
                    Filter = "Legenda SubRip (*.srt)|*.srt|Todos os arquivos (*.*)|*.*",
                    InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
                };
                if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;
                pasta = Path.GetDirectoryName(dlg.FileName);
                nome = Path.GetFileNameWithoutExtension(dlg.FileName);
            }

            Ocupado(true);
            try
            {
                var progresso = new Progress<string>(m => Status(Estado.Buscando, m));
                var buscador = new Buscador(cfg);
                var r = Arquivo != null
                    ? await buscador.Baixar(l, Arquivo, progresso)
                    : await buscador.Baixar(l, pasta, nome, true, null, progresso);

                linha.Baixada = true;
                lista.SelectedItem = linha;
                lista.ScrollIntoView(linha);
                ultimaSalva = r.Caminho;
                btnPasta.Visibility = Visibility.Visible;

                var extra = new List<string>();
                if (r.Backup != null) extra.Add("A legenda que já existia foi guardada como .bak.");
                if (Arquivo == null)
                {
                    Status(Estado.Sucesso, $"Legenda salva: {Path.GetFileName(r.Caminho)}", string.Join(" ", extra));
                }
                else if (l.BateHash)
                {
                    extra.Insert(0, "Feita exatamente para este arquivo: deve sincronizar certinho.");
                    Status(Estado.Sucesso, $"Legenda salva: {Path.GetFileName(r.Caminho)}", string.Join(" ", extra));
                }
                else
                {
                    extra.Insert(0, "Não é do mesmo release (hash): confira a sincronia. Se estiver fora, tente outra da lista.");
                    Status(Estado.Aviso, $"Legenda salva: {Path.GetFileName(r.Caminho)}", string.Join(" ", extra));
                }
                LegendaBaixada?.Invoke(l, r);
            }
            catch (Exception ex)
            {
                Erro(ex);
                if (ex is ErroApi api && api.Status == 406 && !cfg.TemLogin)
                    txtStatus2.Text += " Entre com sua conta do OpenSubtitles em Configurações para ter mais downloads.";
            }
            finally
            {
                Ocupado(false);
            }
        }

        static string NomeSeguro(string nome)
        {
            var s = new string((nome ?? "legenda").Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? ' ' : ch).ToArray()).Trim();
            if (s.EndsWith(".srt", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4);
            return s.Length > 120 ? s.Substring(0, 120) : (s.Length == 0 ? "legenda" : s);
        }

        // ---------- Filtros ----------

        void LimparFiltros()
        {
            txtFiltro.Text = "";
            chkHash.IsChecked = chkConfiavel.IsChecked = chkSemIA.IsChecked = chkSemSurdos.IsChecked = false;
            cmbOrdem.SelectedIndex = 0;
        }

        void Atualizar()
        {
            if (lista == null) return; // durante o InitializeComponent

            IEnumerable<LinhaLegenda> q = todas;
            var termo = txtFiltro.Text.Trim();
            if (termo.Length > 0)
                q = q.Where(x => Contem(x.Legenda.Nome, termo) || Contem(x.Legenda.NomeArquivo, termo)
                                 || Contem(x.Legenda.Enviador, termo) || Contem(x.Legenda.TituloFilme, termo));
            if (chkHash.IsChecked == true) q = q.Where(x => x.Legenda.BateHash);
            if (chkConfiavel.IsChecked == true) q = q.Where(x => x.Legenda.Confiavel);
            if (chkSemIA.IsChecked == true) q = q.Where(x => !x.Legenda.TraduzidaPorIA && !x.Legenda.TraducaoAutomatica);
            if (chkSemSurdos.IsChecked == true) q = q.Where(x => !x.Legenda.ParaSurdos);

            switch (cmbOrdem.SelectedIndex)
            {
                case 1: q = q.OrderByDescending(x => x.Legenda.Downloads); break;
                case 2: q = q.OrderByDescending(x => x.Legenda.Votos > 0 ? x.Legenda.Nota : -1).ThenByDescending(x => x.Legenda.Votos); break;
                case 3: q = q.OrderByDescending(x => x.Legenda.Envio ?? DateTime.MinValue); break;
                default: q = q.OrderByDescending(x => x.Legenda.Pontos).ThenByDescending(x => x.Legenda.Downloads); break;
            }

            var selecionada = lista.SelectedItem;
            var resultado = q.ToList();
            lista.ItemsSource = resultado;
            if (selecionada != null && resultado.Contains(selecionada)) lista.SelectedItem = selecionada;

            txtSecao.Text = todas.Count == 0 ? "LEGENDAS"
                : resultado.Count == todas.Count ? $"LEGENDAS  ·  {todas.Count}"
                : $"LEGENDAS  ·  {resultado.Count} DE {todas.Count}";

            chkHash.Visibility = Arquivo != null ? Visibility.Visible : Visibility.Collapsed;

            painelVazio.Visibility = resultado.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (todas.Count == 0)
            {
                icVazio.Text = ultimaConsulta == null ? "" : "";
                txtVazio.Text = ultimaConsulta == null
                    ? "Os resultados aparecem aqui."
                    : "Nenhuma legenda encontrada.";
                btnVazioSite.Visibility = ultimaConsulta == null ? Visibility.Collapsed : Visibility.Visible;
            }
            else
            {
                icVazio.Text = "";
                txtVazio.Text = "Nenhuma legenda com esses filtros.";
                btnVazioSite.Visibility = Visibility.Collapsed;
            }
        }

        static bool Contem(string texto, string termo) =>
            texto != null && texto.IndexOf(termo, StringComparison.OrdinalIgnoreCase) >= 0;

        // ---------- Estado visual ----------

        enum Estado { Buscando, Pronto, Sucesso, Aviso, Erro }

        void Status(Estado estado, string texto, string detalhe = null)
        {
            txtStatus.Text = texto.Replace("\n", " ");
            txtStatus2.Text = detalhe ?? "";
            txtStatus2.Visibility = string.IsNullOrEmpty(detalhe) ? Visibility.Collapsed : Visibility.Visible;

            string icone, cor;
            switch (estado)
            {
                case Estado.Sucesso: icone = ""; cor = "Verde"; break;
                case Estado.Aviso: icone = ""; cor = "Laranja"; break;
                case Estado.Erro: icone = ""; cor = "Vermelho"; break;
                case Estado.Pronto: icone = ""; cor = "Acento"; break;
                default: icone = ""; cor = "Acento"; break;
            }
            icStatus.Text = icone;
            icStatus.Foreground = Tema.Pincel(cor);
        }

        void Erro(Exception ex)
        {
            var (titulo, detalhe) = DescreverErro(ex);
            Status(Estado.Erro, titulo, detalhe);
        }

        /// <summary>Título e detalhe de um erro, em português, para mostrar ao usuário.</summary>
        public static (string Titulo, string Detalhe) DescreverErro(Exception ex)
        {
            string titulo, detalhe = null;
            if (ex is ErroApi api)
            {
                var partes = api.Message.Split(new[] { '\n' }, 2);
                titulo = partes[0];
                if (partes.Length > 1) detalhe = partes[1].Trim('(', ')', ' ');
                if (api.Status == 401 || api.Status == 403)
                    detalhe = (detalhe != null ? detalhe + ". " : "") + "Abra as Configurações e confira a API Key e o login.";
            }
            else if (ex is UnauthorizedAccessException) titulo = "Sem permissão para gravar a legenda nesta pasta";
            else if (ex is IOException) { titulo = "Erro ao ler ou gravar o arquivo"; detalhe = ex.Message; }
            else { titulo = "Algo deu errado"; detalhe = ex.Message; }
            return (titulo, detalhe);
        }

        void Ocupado(bool sim)
        {
            ocupado = sim;
            barra.Visibility = sim ? Visibility.Visible : Visibility.Collapsed;
            btnBuscar.IsEnabled = !sim;
            Cursor = sim ? Cursors.AppStarting : null;
        }

        // ---------- Site ----------

        public void AbrirSite()
        {
            if (lista.SelectedItem is LinhaLegenda linha && !string.IsNullOrEmpty(linha.Legenda.Url))
            {
                Tema.Abrir(linha.Legenda.Url);
                return;
            }
            var c = LerCampos();
            var termo = !string.IsNullOrWhiteSpace(c.Titulo)
                ? (c.EhSerie ? $"{c.Titulo} s{c.Temporada:00}e{c.Episodio:00}" : c.Titulo)
                : Arquivo != null ? Arquivo.NomeBase : "";
            var org = Idiomas.Por(c.Idioma).CodigoOrg;
            Tema.Abrir($"https://www.opensubtitles.org/pb/search2/sublanguageid-{org}/moviename-" + Uri.EscapeDataString(termo));
        }

        // ---------- Eventos ----------

        async void Buscar_Click(object sender, RoutedEventArgs e) => await Executar(false);

        async void Campo_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            await Executar(false);
        }

        void Filtro_Changed(object sender, RoutedEventArgs e) => Atualizar();

        async void BaixarLinha_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is LinhaLegenda linha)
                await Baixar(linha);
        }

        async void Lista_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(lista, d) is ListBoxItem item)
                await Baixar(item.DataContext as LinhaLegenda);
        }

        async void Lista_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && lista.SelectedItem is LinhaLegenda linha)
            {
                e.Handled = true;
                await Baixar(linha);
            }
        }

        void Pasta_Click(object sender, RoutedEventArgs e)
        {
            if (ultimaSalva == null) return;
            try { Process.Start("explorer.exe", $"/select,\"{ultimaSalva}\""); } catch { }
        }

        void Site_Click(object sender, RoutedEventArgs e) => AbrirSite();

        async void EscolherArquivo_Click(object sender, RoutedEventArgs e)
        {
            var exts = string.Join(";", MenuContexto.Extensoes.Select(x => "*" + x));
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Escolher vídeo (selecione vários para baixar em lote)",
                Filter = $"Vídeos ({exts})|{exts}|Todos os arquivos (*.*)|*.*",
                Multiselect = true,
            };
            if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;
            if (dlg.FileNames.Length > 1) LoteSolicitado?.Invoke(dlg.FileNames);
            else await AbrirArquivo(dlg.FileName, false);
        }

        void EscolherPasta_Click(object sender, RoutedEventArgs e)
        {
            var pasta = KSubs.EscolherPasta.Mostrar(Window.GetWindow(this), "Escolher a pasta com os vídeos");
            if (pasta != null) LoteSolicitado?.Invoke(new[] { pasta });
        }

        void RemoverArquivo_Click(object sender, RoutedEventArgs e)
        {
            Arquivo = null;
            chkHash.IsChecked = false; // o filtro some da tela sem vídeo: não pode continuar valendo
            AtualizarCartaoArquivo();
            Atualizar();
            Status(Estado.Pronto, "Vídeo removido", "A próxima busca é só pelo título; você escolhe onde salvar a legenda.");
        }

        // Arrastar e soltar (tela inicial). Eventos Preview: os campos de texto recusariam o arquivo.
        // Arrastar texto para um campo continua com o comportamento normal dele.
        static bool TemArquivo(DragEventArgs e) => e.Data.GetDataPresent(DataFormats.FileDrop);

        protected override void OnPreviewDragEnter(DragEventArgs e) => OnPreviewDragOver(e);

        protected override void OnPreviewDragOver(DragEventArgs e)
        {
            if (!TemArquivo(e)) return;
            e.Effects = modoTelaInicial && !ocupado ? DragDropEffects.Copy : DragDropEffects.None;
            if (modoTelaInicial) bordaArquivo.Stroke = Tema.Pincel("Acento");
            e.Handled = true;
        }

        protected override void OnDragLeave(DragEventArgs e) => RestaurarBorda();

        void RestaurarBorda() => bordaArquivo.Stroke = Tema.Pincel("Linha");

        protected override async void OnPreviewDrop(DragEventArgs e)
        {
            RestaurarBorda();
            if (!TemArquivo(e)) return;
            e.Handled = true;
            if (!modoTelaInicial || !(e.Data.GetData(DataFormats.FileDrop) is string[] arquivos)) return;
            if (arquivos.Length > 1 || arquivos.Any(Directory.Exists)) { LoteSolicitado?.Invoke(arquivos); return; }
            var video = arquivos.FirstOrDefault(File.Exists);
            if (video != null) await AbrirArquivo(video, false);
        }
    }
}
