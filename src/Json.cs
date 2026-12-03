using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace KSubs
{
    /// <summary>Atalhos para ler o JSON "solto" (dicionários) devolvido pela API.</summary>
    static class Json
    {
        static readonly JavaScriptSerializer Serializador = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public static Dictionary<string, object> Ler(string texto) =>
            Serializador.DeserializeObject(texto) as Dictionary<string, object>;

        public static T Ler<T>(string texto) => Serializador.Deserialize<T>(texto);

        /// <summary>O JavaScriptSerializer devolve datas em UTC; o app trabalha no horário local.</summary>
        public static DateTime Local(DateTime d) => d.Kind == DateTimeKind.Utc ? d.ToLocalTime() : d;

        public static string Escrever(object obj) => Serializador.Serialize(obj);

        public static object Valor(this Dictionary<string, object> d, string chave) =>
            d != null && d.TryGetValue(chave, out var v) ? v : null;

        public static string Texto(this Dictionary<string, object> d, string chave) =>
            Convert.ToString(d.Valor(chave), CultureInfo.InvariantCulture);

        public static long? Inteiro(this Dictionary<string, object> d, string chave)
        {
            var v = d.Valor(chave);
            if (v == null || v is string s && s.Length == 0) return null;
            try { return Convert.ToInt64(v, CultureInfo.InvariantCulture); } catch { return null; }
        }

        public static double Numero(this Dictionary<string, object> d, string chave)
        {
            var v = d.Valor(chave);
            if (v == null) return 0;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return 0; }
        }

        public static bool Booleano(this Dictionary<string, object> d, string chave) =>
            d.Valor(chave) is bool b && b;

        public static Dictionary<string, object> Objeto(this Dictionary<string, object> d, string chave) =>
            d.Valor(chave) as Dictionary<string, object>;

        public static IEnumerable<Dictionary<string, object>> Lista(this Dictionary<string, object> d, string chave)
        {
            if (d.Valor(chave) is IEnumerable itens && !(itens is string))
                foreach (var item in itens)
                    if (item is Dictionary<string, object> obj) yield return obj;
        }
    }
}
