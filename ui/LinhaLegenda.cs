using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;

namespace KSubs
{
    /// <summary>Uma linha da lista de legendas.</summary>
    public class LinhaLegenda : INotifyPropertyChanged
    {
        static readonly CultureInfo PtBR = CultureInfo.GetCultureInfo("pt-BR");

        public Legenda Legenda { get; }
        public string Pontos { get; }
        public string Release { get; }
        public string NomeCompleto { get; }
        public string Detalhe { get; }
        public List<Pilula> Pilulas { get; }
        public bool Melhor { get; }

        bool baixada;
        public bool Baixada
        {
            get => baixada;
            set { baixada = value; Avisar(nameof(Baixada)); Avisar(nameof(TextoBotao)); }
        }
        public string TextoBotao => Baixada ? "Baixar de novo" : "Baixar";

        public LinhaLegenda(Legenda l, bool melhor, bool mostrarIdioma)
        {
            Legenda = l;
            Melhor = melhor;
            Pontos = l.Pontos.ToString("0", PtBR);
            Release = l.Nome;
            NomeCompleto = l.NomeArquivo == l.Nome ? l.Nome : $"{l.Nome}\n{l.NomeArquivo}";

            var partes = new List<string> { $"{l.Downloads.ToString("N0", PtBR)} downloads" };
            if (l.Votos > 0) partes.Add($"nota {l.Nota.ToString("0.0", PtBR)}");
            if (!string.IsNullOrWhiteSpace(l.Enviador)) partes.Add($"por {l.Enviador}");
            if (l.Envio.HasValue) partes.Add(l.Envio.Value.ToString("MM/yyyy", PtBR));
            if (!string.IsNullOrWhiteSpace(l.TituloFilme)) partes.Add(l.TituloFilme);
            Detalhe = string.Join("  ·  ", partes);

            Pilulas = new List<Pilula>();
            if (melhor) Pilulas.Add(Pilula.Azul("Melhor opção"));
            if (mostrarIdioma) Pilulas.Add(Pilula.Neutra(Idiomas.Por(l.Idioma).Nome));
            foreach (var m in l.Motivos) Pilulas.Add(CriarPilula(m));
        }

        static Pilula CriarPilula(string motivo)
        {
            switch (motivo)
            {
                case "Hash exato":
                case "Mesmo release": return Pilula.Verde(motivo);
                case "Confiável":
                case "Para surdos": return Pilula.Neutra(motivo);
                case "Outro episódio":
                case "Outro título":
                case "Tradução automática":
                case "Só partes estrangeiras": return Pilula.Vermelha(motivo);
            }
            if (motivo.StartsWith("Grupo")) return Pilula.Azul(motivo);
            if (motivo.EndsWith("CDs")) return Pilula.Vermelha(motivo);
            return Pilula.Laranja(motivo); // IA, Ano, Fonte, Portugal
        }

        public event PropertyChangedEventHandler PropertyChanged;
        void Avisar(string p) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
    }
}
