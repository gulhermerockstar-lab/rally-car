using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Peças compradas com moedas. Cada uma tem níveis: 0 é a de fábrica. "Owned" é o nível mais alto comprado e
    /// "Fitted" o que está montado, que pode ser qualquer um até ele. As peças mudam a ficha do carro (força, giro,
    /// peso, pneus) e também o som e o fogo do escapamento.
    /// </summary>
    public class CarParts
    {
        public const int Engine = 0, Turbo = 1, Exhaust = 2, Gearbox = 3, Tyres = 4, Brakes = 5, Suspension = 6, Weight = 7, Count = 8;

        public static readonly string[] Names = { "MOTOR", "TURBO", "ESCAPAMENTO", "CÂMBIO", "PNEUS", "FREIOS", "SUSPENSÃO", "PESO" };
        public static readonly string[][] Levels =
        {
            new[] { "ORIGINAL", "PREPARADO", "FORJADO", "TROCA: 6 CIL.", "TROCA: V8" },
            new[] { "ORIGINAL", "ESPORTIVO", "GRANDE", "BITURBO" },
            new[] { "ORIGINAL", "ESPORTIVO", "RETO", "ANTI-LAG" },
            new[] { "ORIGINAL", "ESPORTIVO", "SEQUENCIAL", "DE COMPETIÇÃO" },
            new[] { "ORIGINAIS", "MACIOS", "DE RALLY", "DE COMPETIÇÃO" },
            new[] { "ORIGINAIS", "VENTILADOS", "6 PISTÕES" },
            new[] { "ORIGINAL", "ESPORTIVA", "DE COMPETIÇÃO" },
            new[] { "ORIGINAL", "ALIVIADO", "FIBRA DE CARBONO" }
        };
        public static readonly string[][] Effects =
        {
            new[] { "", "+12% de força", "+22% de força, gira mais alto", "+36% de força, ronco de 6 cilindros", "+50% de força, ronco de V8" },
            new[] { "", "+8% de força, assobio", "+17% de força, enche mais devagar", "+26% de força, enche rápido" },
            new[] { "", "+3% de força, ronco mais forte", "+6% de força, estouros e fogo", "+8% de força, muito fogo" },
            new[] { "", "Trocas mais rápidas", "Trocas bem rápidas, mais final", "Trocas instantâneas, mais final" },
            new[] { "", "+4% de aderência", "+8% de aderência, melhor na lama", "+13% de aderência" },
            new[] { "", "Freia 15% mais", "Freia 30% mais" },
            new[] { "", "Inclina menos na curva", "Firme e estável, aterrissa melhor" },
            new[] { "", "6% mais leve", "12% mais leve" }
        };
        static readonly int[][] Prices =
        {
            new[] { 0, 500, 1200, 2400, 4000 }, new[] { 0, 400, 1000, 2200 }, new[] { 0, 250, 600, 1400 }, new[] { 0, 350, 900, 1900 },
            new[] { 0, 300, 700, 1500 }, new[] { 0, 250, 700 }, new[] { 0, 300, 800 }, new[] { 0, 500, 1300 }
        };

        public static string LevelName(CarSpec car, int part, int level) { return part == Engine && level > 2 ? level == 3 ? Kit.Of(car).Swap1 : Kit.Of(car).Swap2 : Levels[part][level]; }
        public static string Effect(CarSpec car, int part, int level) 
        {
            if (level == 0) return "";
            Kit k = Kit.Of(car);
            // A mesma peça rende diferente em cada carro: a ficha mostra o ganho deste aqui.
            if (part == Engine) return "+" + Percent(EngineGain(k, level)) + "% de força" + (level == 2 ? ", gira mais alto" : level > 2 ? ", ronco de " + (level == 3 ? k.Cyl1 : k.Cyl2) + " cilindros" : "");
            if (part == Turbo) return "+" + Percent(Gain(TurboForce[level], k.Turbo)) + "% de força" + (level == 1 ? ", assobio" : level == 2 ? ", enche mais devagar" : ", enche rápido");
            if (part == Tyres) return "+" + Percent(Gain(TyreGrip[level], k.Tyres)) + "% de aderência" + (level == 2 ? ", melhor na lama" : "");
            if (part == Weight) return Mathf.RoundToInt(6f * level * k.Weight) + "% mais leve";
            return Effects[part][level];
        }

        static int Percent(float gain) { return Mathf.RoundToInt((gain - 1f) * 100f); }
        static float Gain(float force, float yield) { return 1f + (force - 1f) * yield; }
        static float EngineGain(Kit k, int level) { return level == 3 ? k.Force1 : level == 4 ? k.Force2 : Gain(EngineForce[level], k.Engine); }

        public readonly int[] Owned = new int[Count], Fitted = new int[Count];

        public static int Top(int part) { return Levels[part].Length - 1; }

        /// <summary>Preço do nível: carro caro usa peça mais cara.</summary>
        public static int Price(CarSpec car, int part, int level)
        {
            return Mathf.RoundToInt(Prices[part][level] * (1f + car.Price / 12000f) / 10f) * 10;
        }

        /// <summary>Próximo nível à venda, ou -1 se já tem tudo.</summary>
        public int Next(int part) { return Owned[part] < Top(part) ? Owned[part] + 1 : -1; }

        public bool Stock { get { for (int i = 0; i < Count; i++) if (Fitted[i] != 0) return false; return true; } }

        /// <summary>Quanto o carro está preparado, de 0 a 1.</summary>
        public float Stage
        {
            get
            {
                float s = 0f;
                for (int i = 0; i < Count; i++) s += Fitted[i] / (float)Top(i);
                return s / Count;
            }
        }

        /// <summary>Peças de um adversário, em média no nível pedido.</summary>
        public static CarParts Random(float stage, System.Random random)
        {
            CarParts p = new CarParts();
            for (int i = 0; i < Count; i++)
                p.Fitted[i] = p.Owned[i] = Mathf.Clamp(Mathf.RoundToInt(Top(i) * (stage + ((float)random.NextDouble() - 0.5f) * 0.5f * Mathf.Min(1f, stage * 4f))), 0, Top(i));
            return p;
        }

        // ------------------------------------------------------------ gravação
        public string Save()
        {
            char[] c = new char[Count * 2 + 1];
            for (int i = 0; i < Count; i++) { c[i] = (char)('0' + Owned[i]); c[Count + 1 + i] = (char)('0' + Fitted[i]); }
            c[Count] = '-';
            return new string(c);
        }

        /// <summary>Lê o texto salvo; qualquer coisa fora do formato vira carro de fábrica.</summary>
        public static CarParts Load(string text)
        {
            CarParts p = new CarParts();
            if (text == null || text.Length != Count * 2 + 1) return p;
            for (int i = 0; i < Count; i++)
            {
                p.Owned[i] = Mathf.Clamp(text[i] - '0', 0, Top(i));
                p.Fitted[i] = Mathf.Clamp(text[Count + 1 + i] - '0', 0, p.Owned[i]);
            }
            return p;
        }

        // ------------------------------------------------------------ efeito no carro
        static readonly float[] EngineForce = { 1f, 1.12f, 1.22f, 1.36f, 1.50f }, TurboForce = { 1f, 1.08f, 1.17f, 1.26f }, ExhaustForce = { 1f, 1.03f, 1.06f, 1.08f }, TyreGrip = { 1f, 1.04f, 1.08f, 1.13f };

        /// <summary>Ficha do carro com as peças montadas.</summary>
        public CarSpec Apply(CarSpec stock)
        {
            CarSpec s = stock.Copy();
            int e = Fitted[Engine], t = Fitted[Turbo], x = Fitted[Exhaust], g = Fitted[Gearbox], w = Fitted[Weight], b = Fitted[Suspension];
            Kit k = Kit.Of(stock);
            s.Torque *= EngineGain(k, e) * Gain(TurboForce[t], k.Turbo) * ExhaustForce[x];
            s.Redline += e == 1 ? 200f : e == 2 ? 600f : e == 3 ? 400f : 0f;
            // Troca de motor: muda o número de cilindros, o ronco e um pouco do peso.
            if (e == 3) { s.Cylinders = k.Cyl1; s.Depth = Mathf.Max(stock.Depth, 1.05f); s.Rough = k.Cyl1 == 8 ? 0.8f : 0.22f; s.Mass += 25f; }
            else if (e == 4) { s.Cylinders = k.Cyl2; s.Depth = Mathf.Max(stock.Depth, k.Cyl2 == 8 ? 1.45f : 1.2f); s.Rough = k.Cyl2 == 8 ? 0.95f : 0.35f; s.Mass += 60f; }
            if (e >= 3) s.Diesel = (e == 3 ? k.Swap1 : k.Swap2).Contains("DIESEL");
            s.Turbo = t == 0 ? stock.Turbo : Mathf.Max(stock.Turbo, 0.6f) + 0.35f * t;
            s.Spool = t == 2 ? 0.95f : t == 3 ? 2.6f : 1.6f;
            s.Loud = x == 0 ? 0f : 0.25f + 0.25f * x;
            s.Flames = x == 0 ? 0.25f : x == 1 ? 0.5f : x == 2 ? 0.8f : 1f;
            if (t > 0) s.Flames = Mathf.Min(1f, s.Flames + 0.1f);
            s.AntiLag = x == 3;
            s.PipeSize = 1f + 0.16f * x;
            s.ShiftTime = g == 0 ? stock.ShiftTime : g == 1 ? 0.11f : g == 2 ? 0.07f : 0.035f;
            // Câmbio melhor aproveita a força extra na velocidade final.
            s.FinalDrive *= g == 2 ? 0.96f : g == 3 ? 0.92f : 1f;
            s.Grip *= Gain(TyreGrip[Fitted[Tyres]], k.Tyres);
            if (Fitted[Tyres] == 2) s.OffRoad = Mathf.Min(0.8f, s.OffRoad + 0.18f);
            s.Brakes *= 1f + 0.15f * Fitted[Brakes];
            s.AntiRoll *= 1f + 0.22f * b;
            s.Damper *= 1f + 0.12f * b;
            s.MassHeight -= 0.02f * b;
            s.Mass *= 1f - 0.06f * w * k.Weight;
            // Tudo que muda o som do motor; carros iguais dividem a mesma voz.
            s.Voice = stock.Key + "." + e + "." + x;
            return s;
        }
    }
}
