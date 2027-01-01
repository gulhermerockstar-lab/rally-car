using System;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Tipos de veículo do trânsito: medidas, peso, jeito de andar e com que frequência aparecem. Os de "Ready" vêm de modelos
    /// prontos (TrafficModels, Ferramentas/transito.py, CREDITOS.md); os outros são os carros de rua do próprio jogo.
    /// </summary>
    public class TrafficKind
    {
        public string Key;
        public bool Ready;
        /// <summary>Frequência nas ruas da cidade e nas estradas.</summary>
        public float City, Road;
        /// <summary>Só um de cada vez na rua.</summary>
        public bool Single;
        /// <summary>Massa em kg, velocidade máxima em m/s, arrancada e freada confortável em m/s², e segundos de distância do da frente.</summary>
        public float Mass = 1300f, Top = 60f, Pull = 2.1f, Ease = 2.6f, Headway = 1.25f;
        /// <summary>Quanto da velocidade das curvas ele usa.</summary>
        public float Bend = 1f;
        /// <summary>Meio comprimento, meia largura e onde ficam os eixos, em metros.</summary>
        public float Half = 2.2f, Wide = 0.95f, Front = 1.3f, Rear = -1.3f;
        /// <summary>Caminhões e ônibus: ficam na faixa da direita e têm a voz mais grossa.</summary>
        public bool Heavy { get { return Mass > 3000f; } }
        /// <summary>Cores sorteadas; null = a cor de sempre daquele veículo.</summary>
        public Color[] Paints;
        /// <summary>Luzes do teto: 0 = não tem, 1 = vermelha e azul, 2 = azul, 3 = vermelha.</summary>
        public int Beacon;

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

        /// <summary>Carros comuns: branco, prata, cinza e preto são a maioria, como na rua.</summary>
        static readonly Color[] Common =
        {
            C(0.80f, 0.80f, 0.79f), C(0.80f, 0.80f, 0.79f), C(0.46f, 0.48f, 0.50f), C(0.46f, 0.48f, 0.50f), C(0.03f, 0.03f, 0.034f), C(0.03f, 0.03f, 0.034f), C(0.17f, 0.18f, 0.20f),
            C(0.46f, 0.03f, 0.03f), C(0.04f, 0.10f, 0.30f), C(0.10f, 0.20f, 0.14f), C(0.52f, 0.44f, 0.32f), C(0.62f, 0.34f, 0.06f), C(0.10f, 0.28f, 0.42f), C(0.30f, 0.06f, 0.10f)
        };
        static readonly Color[] Work = { C(0.82f, 0.82f, 0.81f), C(0.82f, 0.82f, 0.81f), C(0.62f, 0.06f, 0.04f), C(0.05f, 0.16f, 0.42f), C(0.72f, 0.48f, 0.04f), C(0.06f, 0.26f, 0.16f), C(0.44f, 0.46f, 0.48f) };
        static readonly Color[] Bus = { C(0.05f, 0.22f, 0.52f), C(0.60f, 0.05f, 0.04f), C(0.05f, 0.34f, 0.18f), C(0.72f, 0.36f, 0.03f) };
        static readonly Color[] Waste = { C(0.76f, 0.30f, 0.03f), C(0.07f, 0.34f, 0.16f), C(0.36f, 0.42f, 0.44f) };

        /// <summary>A ordem dos sete primeiros é a dos carros do próprio jogo; as medidas deles vêm da ficha.</summary>
        public static readonly TrafficKind[] All =
        {
            Own("sedanovo", 9f, 11f), Own("familia", 6f, 8f), Own("vovozinho", 4f, 3f), Own("carregatudo", 3f, 5f), Own("madame", 4f, 5f), Own("patraofino", 3f, 4f), Own("cabrito", 3f, 4f),
            new TrafficKind { Key = "hatch", Ready = true, City = 9f, Road = 8f, Mass = 1050f, Half = 2.04f, Wide = 0.84f, Front = 1.20f, Rear = -1.31f, Paints = Common },
            new TrafficKind { Key = "minivan", Ready = true, City = 5f, Road = 6f, Mass = 1650f, Half = 2.45f, Wide = 0.93f, Front = 1.53f, Rear = -1.53f, Paints = Common, Pull = 1.9f },
            new TrafficKind { Key = "utilitario", Ready = true, City = 6f, Road = 7f, Mass = 1800f, Half = 2.30f, Wide = 0.95f, Front = 1.55f, Rear = -1.34f, Paints = Common },
            new TrafficKind { Key = "executivo", Ready = true, City = 4f, Road = 5f, Mass = 1750f, Half = 2.45f, Wide = 0.92f, Front = 1.58f, Rear = -1.27f, Paints = Common },
            new TrafficKind { Key = "perua", Ready = true, City = 4f, Road = 5f, Mass = 1600f, Half = 2.47f, Wide = 0.90f, Front = 1.56f, Rear = -1.30f, Paints = Common, Pull = 1.8f },
            new TrafficKind { Key = "picape", Ready = true, City = 5f, Road = 8f, Mass = 2100f, Half = 2.70f, Wide = 0.92f, Front = 1.85f, Rear = -1.63f, Paints = Common },
            new TrafficKind { Key = "furgao", Ready = true, City = 6f, Road = 4f, Mass = 1250f, Half = 1.82f, Wide = 0.82f, Front = 0.90f, Rear = -1.12f, Paints = Work, Pull = 1.7f, Top = 25f },
            new TrafficKind { Key = "bau", Ready = true, City = 5f, Road = 8f, Mass = 5200f, Half = 3.36f, Wide = 1.06f, Front = 2.24f, Rear = -1.51f, Paints = Work, Pull = 1.3f, Ease = 2.2f, Headway = 1.7f, Top = 21f, Bend = 0.88f },
            new TrafficKind { Key = "carroceria", Ready = true, City = 3f, Road = 8f, Mass = 6500f, Half = 3.75f, Wide = 1.17f, Front = 2.46f, Rear = -1.74f, Paints = Work, Pull = 1.15f, Ease = 2.1f, Headway = 1.8f, Top = 20f, Bend = 0.85f },
            new TrafficKind { Key = "taxi", Ready = true, City = 8f, Road = 3f, Mass = 1450f, Half = 2.29f, Wide = 0.92f, Front = 1.44f, Rear = -1.44f },
            new TrafficKind { Key = "policia", Ready = true, City = 3f, Road = 3f, Mass = 1700f, Half = 2.38f, Wide = 0.94f, Front = 1.43f, Rear = -1.43f, Beacon = 1, Single = true, Pull = 2.5f },
            new TrafficKind { Key = "ambulancia", Ready = true, City = 2.5f, Road = 2f, Mass = 3400f, Half = 3.00f, Wide = 1.08f, Front = 1.95f, Rear = -1.55f, Beacon = 2, Single = true, Pull = 1.8f, Headway = 1.4f, Bend = 0.94f },
            new TrafficKind { Key = "bombeiro", Ready = true, City = 2f, Road = 1.5f, Mass = 11000f, Half = 4.17f, Wide = 1.22f, Front = 2.09f, Rear = -2.20f, Beacon = 3, Single = true, Pull = 1.4f, Ease = 2.2f, Headway = 1.7f, Top = 23f, Bend = 0.85f },
            new TrafficKind { Key = "lixo", Ready = true, City = 3f, Road = 1f, Mass = 9500f, Half = 4.00f, Wide = 1.25f, Front = 2.95f, Rear = -1.43f, Paints = Waste, Single = true, Pull = 1.1f, Ease = 2.1f, Headway = 1.8f, Top = 17f, Bend = 0.82f },
            new TrafficKind { Key = "onibus", Ready = true, City = 6f, Road = 2f, Mass = 10500f, Half = 5.50f, Wide = 1.24f, Front = 3.35f, Rear = -2.70f, Paints = Bus, Pull = 1.15f, Ease = 2.0f, Headway = 1.8f, Top = 19f, Bend = 0.80f },
            new TrafficKind { Key = "escolar", Ready = true, City = 2.5f, Road = 2f, Mass = 7000f, Half = 4.38f, Wide = 1.17f, Front = 3.65f, Rear = -2.15f, Single = true, Pull = 1.2f, Ease = 2.1f, Headway = 1.8f, Top = 19f, Bend = 0.82f }
        };

        static TrafficKind Own(string key, float city, float road)
        {
            CarSpec s = Array.Find(CarSpec.All, c => c.Key == key);
            return new TrafficKind
            {
                Key = key, City = city, Road = road, Mass = s.Mass, Paints = Common, Front = s.FrontAxle, Rear = s.RearAxle,
                Half = Mathf.Max(s.Keys[s.Keys.Length - 1][0], -s.Keys[0][0]), Wide = Mathf.Max(0.9f, s.HalfTrack + s.TyreWidth * 0.5f)
            };
        }

        static readonly float cityTotal = Sum(true), roadTotal = Sum(false);
        static float Sum(bool city) { float t = 0f; for (int i = 0; i < All.Length; i++) t += city ? All[i].City : All[i].Road; return t; }

        /// <summary>Sorteia um tipo; "pick" vai de 0 a 1.</summary>
        public static int Pick(float pick, bool city)
        {
            pick *= city ? cityTotal : roadTotal;
            for (int i = 0; i < All.Length; i++) { pick -= city ? All[i].City : All[i].Road; if (pick <= 0f) return i; }
            return 0;
        }
    }
}
