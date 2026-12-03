using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KSubs
{
    public class ItemHistorico
    {
        public DateTime Data { get; set; }
        /// <summary>Vídeo para o qual a legenda foi baixada (null numa busca só por texto).</summary>
        public string Video { get; set; }
        /// <summary>Arquivo de legenda gravado.</summary>
        public string Arquivo { get; set; }
        public string Release { get; set; }
        public string Idioma { get; set; }
        public bool Exata { get; set; }
        public string Titulo { get; set; }
    }

    /// <summary>Últimas legendas baixadas, em %APPDATA%\KSubs\historico.json.</summary>
    public static class Historico
    {
        const int Maximo = 300;
        static string Caminho => Path.Combine(Config.Pasta, "historico.json");

        public static List<ItemHistorico> Carregar()
        {
            try
            {
                if (File.Exists(Caminho))
                {
                    var lista = Json.Ler<List<ItemHistorico>>(File.ReadAllText(Caminho, Encoding.UTF8)) ?? new List<ItemHistorico>();
                    foreach (var i in lista) i.Data = Json.Local(i.Data);
                    return lista;
                }
            }
            catch { }
            return new List<ItemHistorico>();
        }

        public static void Adicionar(ItemHistorico item)
        {
            var lista = Carregar();
            lista.Insert(0, item);
            if (lista.Count > Maximo) lista.RemoveRange(Maximo, lista.Count - Maximo);
            Gravar(lista);
        }

        public static void Limpar() => Gravar(new List<ItemHistorico>());

        static void Gravar(List<ItemHistorico> lista)
        {
            Directory.CreateDirectory(Config.Pasta);
            File.WriteAllText(Caminho, Json.Escrever(lista), new UTF8Encoding(false));
        }
    }
}
