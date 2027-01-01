using System.Collections.Generic;
using System.Text;

namespace RallyCar
{
    /// <summary>
    /// Junta o progresso guardado na conta com o que este aparelho mudou sem conseguir enviar. Trabalha só com os textos
    /// (linhas chave=valor de Profile.Export): não conhece a Unity nem o aparelho.
    /// Carros e mapas somam, peças compradas e recordes ficam com o melhor, e o resto fica com quem mudou por último.
    /// </summary>
    public static class AccountMerge
    {
        public const string Coins = "rally.moedas", Cars = "rally.carros", Maps = "rally.mapas", Parts = "rally.pecas.", Record = "rally.melhor", Packed = "rally.recordes";
        /// <summary>Último envio de cada aparelho que a conta já tem: "aparelho:número,...".</summary>
        public const string Sends = "rally.envios";
        const int MostDevices = 6;

        /// <summary>Linhas em um dicionário; os recordes empacotados voltam a ter uma chave cada.</summary>
        public static Dictionary<string, string> Parse(string text)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            foreach (string line in (text ?? "").Split('\n'))
            {
                int cut = line.IndexOf('=');
                if (cut < 1) continue;
                string key = line.Substring(0, cut), value = line.Substring(cut + 1);
                if (key != Packed) { d[key] = value; continue; }
                foreach (string r in value.Split(','))
                {
                    int colon = r.IndexOf(':');
                    if (colon > 0) d[Record + r.Substring(0, colon)] = r.Substring(colon + 1);
                }
            }
            return d;
        }

        static string Get(Dictionary<string, string> d, string key) { string v; return d.TryGetValue(key, out v) ? v : ""; }
        static int Number(string s, int otherwise) { int n; return int.TryParse(s, out n) ? n : otherwise; }

        /// <param name="server">O que está na conta agora.</param>
        /// <param name="known">O que a conta tinha quando este aparelho a viu pela última vez; vazio se não se sabe.</param>
        /// <param name="mine">O que está neste aparelho.</param>
        /// <param name="sent">Moedas que este aparelho tinha em cada envio: "número:moedas,...".</param>
        /// <param name="device">Nome deste aparelho em Sends.</param>
        public static string Merge(string server, string known, string mine, string sent, string device)
        {
            Dictionary<string, string> s = Parse(server), k = Parse(known), m = Parse(mine);
            StringBuilder t = new StringBuilder();
            // Moedas: as da conta mais o que entrou ou saiu aqui depois do último envio que chegou lá. Um envio que foi
            // gravado sem a resposta voltar não pode contar duas vezes: por isso a conta guarda o número dele.
            int there = Number(Get(s, Coins), 0), here = Number(Get(m, Coins), there), from = Number(Get(k, Coins), here);
            int last = Number(Find(Get(s, Sends), device), -1);
            if (last >= 0) from = Number(Find(sent, last.ToString()), from);
            long coins = (long)there + here - from;
            t.Append(Coins).Append('=').Append(coins < 0 ? 0 : coins > 99999999 ? 99999999 : coins);

            HashSet<string> keys = new HashSet<string>(s.Keys);
            keys.UnionWith(m.Keys);
            keys.Remove(Coins);
            foreach (string key in keys)
            {
                string a = Get(s, key), b = Get(k, key), c = Get(m, key), v;
                if (key == Sends) v = a;
                else if (key == Cars || key == Maps) v = Union(a, b, c);
                else if (key.StartsWith(Record)) { int x = Number(a, 0), y = Number(c, 0); v = (x <= 0 ? y : y <= 0 ? x : System.Math.Min(x, y)).ToString(); }
                else
                {
                    // Sem saber o que a conta tinha, só entra o que falta nela.
                    bool changed = k.Count > 0 ? c != b : a.Length == 0;
                    v = changed ? c : a;
                    if (key.StartsWith(Parts) && a.Length > 0 && c.Length > 0) v = Better(v, a, c);
                }
                if (v.Length > 0) t.Append('\n').Append(key).Append('=').Append(v);
            }
            return t.ToString();
        }

        /// <summary>Tudo que um dos dois tem, menos o que saiu daqui (carro aposentado, já pago de volta).</summary>
        static string Union(string server, string known, string mine)
        {
            List<string> all = new List<string>(), here = new List<string>(mine.Split(','));
            HashSet<string> before = new HashSet<string>(known.Split(','));
            foreach (string x in server.Split(',')) if (x.Length > 0 && (here.Contains(x) || !before.Contains(x))) all.Add(x);
            foreach (string x in here) if (x.Length > 0 && !all.Contains(x)) all.Add(x);
            return string.Join(",", all.ToArray());
        }

        /// <summary>Peças compradas em qualquer um dos lados, montadas como em "fitted".</summary>
        static string Better(string fitted, string a, string b)
        {
            CarParts f = CarParts.Load(fitted), x = CarParts.Load(a), y = CarParts.Load(b);
            for (int i = 0; i < CarParts.Count; i++) f.Owned[i] = System.Math.Max(x.Owned[i], y.Owned[i]);
            return f.Save();
        }

        /// <summary>Valor de "name" em uma lista "nome:valor,...".</summary>
        public static string Find(string list, string name)
        {
            foreach (string x in list.Split(',')) if (x.Length > name.Length && x[name.Length] == ':' && x.StartsWith(name, System.StringComparison.Ordinal)) return x.Substring(name.Length + 1);
            return "";
        }

        /// <summary>Põe ou troca um valor; o que mudou vai para o fim e a lista guarda só os "most" mais novos.</summary>
        public static string Put(string list, string name, int value, int most = MostDevices)
        {
            List<string> all = new List<string>();
            foreach (string x in list.Split(',')) if (x.IndexOf(':') > 0 && !x.StartsWith(name + ":", System.StringComparison.Ordinal)) all.Add(x);
            all.Add(name + ":" + value);
            if (all.Count > most) all.RemoveRange(0, all.Count - most);
            return string.Join(",", all.ToArray());
        }
    }
}
