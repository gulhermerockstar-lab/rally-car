using System.Collections.Generic;

namespace RallyCar
{
    /// <summary>
    /// Nomes zoados dos veículos, sorteados: um bicho ou objeto mais um defeito, no gênero certo ("VESPA PERNILONGA",
    /// "JEGUE TURBINADO"). A mesma semente dá sempre os mesmos nomes, e nenhum se repete.
    /// </summary>
    public static class Nicknames
    {
        static readonly string[] She =
        {
            "VESPA", "LESMA", "BARATA", "COXINHA", "MARMITA", "CAPIVARA", "LACRAIA", "GALINHA", "MUTUCA", "GELADEIRA", "PAMONHA", "TANAJURA", "LAGARTIXA", "MARRECA", "CHALEIRA",
            "PEREBA", "JAMANTA", "ROLINHA", "CANOA", "MULA", "PANELA", "JABUTICABA", "TAPIOCA", "MORTADELA", "CIGARRA", "PIRANHA", "MINHOCA", "COTIA", "GAMBIARRA", "BATEDEIRA"
        };
        static readonly string[] He =
        {
            "JEGUE", "TATU", "URUBU", "PASTEL", "CHINELO", "PERNILONGO", "GAMBÁ", "BODE", "CALANGO", "BOTIJÃO", "FOGÃO", "MARIMBONDO", "CABRITO", "SAPO", "TORRESMO",
            "PICOLÉ", "TAMANCO", "BESOURO", "JACARÉ", "PINGUIM", "CUSCUZ", "PENICO", "GRILO", "ESCORPIÃO", "TIJOLO", "PAPAGAIO", "JABUTI", "CARAMUJO", "ABACATE", "TROVÃO"
        };
        // Terminação trocada conforme o gênero: * vira A ou O.
        static readonly string[] Flaws =
        {
            "PERNILONG*", "TURBINAD*", "MANC*", "CARECA", "ESTRESSAD*", "ENFERRUJAD*", "TORT*", "BANGUELA", "ASSANHAD*", "INVOCAD*", "ATRASAD*", "FUMACENT*", "PELAD*", "CANSAD*", "ENFEZAD*",
            "TREMID*", "VOADOR+", "FEDORENT*", "GULOS*", "MALUC*", "BARRIGUD*", "DESCALÇ*", "ENDIVIDAD*", "RADIOATIV*", "SEM FREIO", "DO AGRESTE", "ATÔMIC*", "ENSABOAD*", "PIRATA", "GOURMET",
            "DE PIJAMA", "NARIGUD*", "RABUGENT*", "SUAD*", "QUEIMAD*", "PREGUIÇOS*", "CABELUD*", "DO PARAGUAI", "BÊBAD* DE SONO", "AMASSAD*"
        };
        static readonly string[] Shops = { "OFICINA DO ZÉ", "FUNDO DE QUINTAL", "MECÂNICA SÓ JESUS", "FERRO VELHO S.A.", "GAMBIARRA MOTORS", "TIA NEIDE RACING", "BOTECO GARAGE", "PRESTAÇÃO MOTORS", "GRAXA & CIA", "DESMANCHE VIP" };

        static List<string> Shuffle(IEnumerable<string> from, System.Random dice)
        {
            List<string> all = new List<string>(from);
            for (int i = all.Count - 1; i > 0; i--) { int k = dice.Next(i + 1); string t = all[i]; all[i] = all[k]; all[k] = t; }
            return all;
        }

        /// <summary>Sorteia um nome para cada um. Os substantivos e os defeitos não se repetem até a lista acabar.</summary>
        public static string[] Draw(int count, int seed)
        {
            System.Random dice = new System.Random(seed);
            List<string> nouns = new List<string>(), flaws = Shuffle(Flaws, dice);
            foreach (string s in She) nouns.Add(s + "|A");
            foreach (string s in He) nouns.Add(s + "|O");
            nouns = Shuffle(nouns, dice);
            string[] names = new string[count];
            for (int i = 0; i < count; i++)
            {
                string[] noun = nouns[i % nouns.Count].Split('|');
                // Na segunda passada o deslocamento muda o par, e nenhum nome inteiro se repete. 
                string flaw = flaws[(i + i / flaws.Count) % flaws.Count];
                bool she = noun[1] == "A";
                names[i] = noun[0] + " " + flaw.Replace("*", noun[1]).Replace("+", she ? "A" : "");
            }
            return names;
        }

        /// <summary>Troca o nome e a oficina de todos os veículos.</summary>
        public static void Apply(int seed)
        {
            string[] names = Draw(CarSpec.All.Length, seed);
            for (int i = 0; i < names.Length; i++)
            {
                CarSpec.All[i].Name = names[i];
                CarSpec.All[i].Brand = Shops[((seed + i * 7) % Shops.Length + Shops.Length) % Shops.Length];
            }
        }

        /// <summary>Primeira palavra, sem acento: é o que vai na placa do carro.</summary>
        public static string Plate(string name)
        {
            string s = (name ?? "").Split(' ')[0];
            const string from = "ÁÀÂÃÉÊÍÓÔÕÚÇ", to = "AAAAEEIOOOUC";
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            foreach (char c in s) { int k = from.IndexOf(c); b.Append(k < 0 ? c : to[k]); }
            return b.ToString();
        }
    }
}
