using UnityEngine;

namespace RallyCar
{
    /// <summary>Sons do lugar: cidade ao longe, mata, mar, vento aberto, pássaros, grilos, sapos e o carro comum do trânsito.</summary>
    public static class NatureSounds
    {
        const int Rate = SoundFactory.Rate;

        /// <summary>Cidade: o ronco distante de muitos carros, com um zumbido de rede elétrica por baixo.</summary>
        public static float[] City()
        {
            int n = Rate * 5, fade = Rate;
            float[] a = new float[n + fade];
            EngineSynth.Dice dice = new EngineSynth.Dice(301);
            float l1 = 0f, l2 = 0f, m = 0f, swell = 0f, pass = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float w = dice.Both();
                swell += (dice.Both() - swell) * 0.00012f;
                pass += (dice.Both() - pass) * 0.0004f;
                l1 += (w - l1) * 0.05f;
                l2 += (l1 - l2) * 0.05f;
                m += (w - m) * 0.16f;
                a[i] = l2 * 3f * (1f + swell * 22f) + (m - l1) * 0.16f * Mathf.Clamp(1f + pass * 30f, 0.2f, 2.5f) + 0.012f * Mathf.Sin(6.2831853f * 120f * i / Rate);
            }
            return EngineSynth.Even(SoundFactory.Loop(a, n, fade), 0.10f);
        }

        /// <summary>Folhas no vento: chiado leve que vai e vem.</summary>
        public static float[] Leaves()
        {
            int n = Rate * 5, fade = Rate;
            float[] a = new float[n + fade];
            EngineSynth.Dice dice = new EngineSynth.Dice(302);
            float h = 0f, l = 0f, gust = 0f, flutter = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float w = dice.Both();
                h += (w - h) * 0.55f;
                l += (h - l) * 0.16f;
                gust += (dice.Both() - gust) * 0.00010f;
                flutter += (dice.Both() - flutter) * 0.004f;
                a[i] = (h - l) * Mathf.Clamp(0.75f + gust * 55f + flutter * 4f, 0.15f, 2.2f) + l * 0.35f;
            }
            return EngineSynth.Even(SoundFactory.Loop(a, n, fade), 0.11f);
        }

        /// <summary>Mar: três ondas por volta, cada uma cresce, quebra e escorre de volta.</summary>
        public static float[] Sea()
        {
            int n = Rate * 9, fade = Rate;
            float[] a = new float[n + fade];
            EngineSynth.Dice dice = new EngineSynth.Dice(303);
            float h = 0f, l = 0f, d = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float w = dice.Both(), t = (i % n) / (float)n * 3f, k = (int)t, u = t - k, size = 0.75f + 0.25f * Noise.Hash((int)k, 5);
                float rise = u < 0.34f ? Mathf.Pow(u / 0.34f, 2.4f) : Mathf.Exp(-(u - 0.34f) * 4.2f), foam = u > 0.30f ? Mathf.Exp(-(u - 0.30f) * 2.6f) * Mathf.Clamp01((u - 0.30f) * 14f) : 0f;
                h += (w - h) * 0.5f;
                l += (w - l) * 0.10f;
                d += (l - d) * 0.06f;
                a[i] = (d * 3.0f * (0.25f + rise) + (l - d) * (0.10f + rise * 0.8f) + (h - l) * (0.04f + foam * 0.55f)) * size;
            }
            return EngineSynth.Even(SoundFactory.Loop(a, n, fade), 0.13f);
        }

        /// <summary>Vento aberto de serra, deserto ou campo de neve: uivo largo com rajadas.</summary>
        public static float[] Breeze()
        {
            int n = Rate * 6, fade = Rate;
            float[] a = new float[n + fade];
            EngineSynth.Dice dice = new EngineSynth.Dice(304);
            float gust = 0f, x1 = 0f, x2 = 0f, low = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float w = dice.Both();
                gust += (dice.Both() - gust) * 0.00012f;
                float g = Mathf.Clamp(0.5f + gust * 26f, 0.05f, 1.2f), f = (240f + 260f * g) * 6.2831853f / Rate;
                const float r = 0.987f;
                float y = w * 0.02f + 2f * r * (1f - f * f * 0.5f) * x1 - r * r * x2;
                x2 = x1;
                x1 = y;
                low += (w - low) * 0.03f;
                a[i] = y * g * g * 1.1f + low * g * 0.9f;
            }
            return EngineSynth.Even(SoundFactory.Loop(a, n, fade), 0.11f);
        }

        /// <summary>Noite: três grilos em ritmos diferentes e um fundo de insetos.</summary>
        public static float[] Crickets()
        {
            int n = Rate * 6;
            float[] a = new float[n];
            EngineSynth.Dice dice = new EngineSynth.Dice(305);
            // Cada grilo repete um número inteiro de vezes na volta do laço.
            int[] calls = { 9, 7, 13 };
            float[] hertz = { 4200f, 4750f, 3900f }, loud = { 1f, 0.55f, 0.35f };
            for (int c = 0; c < 3; c++)
                for (int k = 0; k < calls[c]; k++)
                {
                    int from = (int)((k + 0.15f * dice.Next()) * n / calls[c]);
                    int chirps = 3 + (int)(dice.Next() * 2.99f);
                    for (int j = 0; j < chirps; j++)
                    {
                        int at = from + j * (Rate * 42 / 1000), length = Rate * 27 / 1000;
                        for (int i = 0; i < length; i++)
                        {
                            float t = (float)i / length;
                            a[(at + i) % n] += Mathf.Sin(6.2831853f * hertz[c] * i / Rate) * Mathf.Sin(t * Mathf.PI) * loud[c] * (0.8f + 0.2f * Mathf.Sin(t * 50f));
                        }
                    }
                }
            float h = 0f, l = 0f;
            for (int i = 0; i < n; i++) { float w = Noise.Hash(i, 306) * 2f - 1f; h += (w - h) * 0.85f; l += (h - l) * 0.5f; a[i] += (h - l) * 0.05f; }
            return EngineSynth.Even(a, 0.10f);
        }

        /// <summary>Canto de pássaro: frases de assobios que deslizam. Cada "kind" é uma espécie.</summary>
        public static float[] Bird(int kind)
        {
            EngineSynth.Dice dice = new EngineSynth.Dice(320 + kind);
            float[] hertz = { 3100f, 2300f, 4300f, 1250f }, span = { 0.10f, 0.20f, 0.055f, 0.34f }, slide = { 0.28f, -0.22f, 0.50f, -0.10f }, gap = { 0.05f, 0.11f, 0.035f, 0.30f };
            int[] notes = { 6, 3, 11, 2 };
            kind = Mathf.Clamp(kind, 0, 3);
            int n = (int)(Rate * (notes[kind] * (span[kind] + gap[kind]) + 0.25f));
            float[] a = new float[n];
            float at = 0.01f;
            for (int k = 0; k < notes[kind]; k++)
            {
                float f0 = hertz[kind] * (1f + 0.16f * dice.Both()), length = span[kind] * (0.8f + 0.4f * dice.Next()), bend = slide[kind] * (0.6f + 0.8f * dice.Next()), phase = 0f;
                int from = (int)(at * Rate), m = (int)(length * Rate);
                for (int i = 0; i < m && from + i < n; i++)
                {
                    float t = (float)i / m;
                    phase += 6.2831853f * f0 * (1f + bend * (t - 0.5f) + 0.018f * Mathf.Sin(t * 60f)) / Rate;
                    a[from + i] += (Mathf.Sin(phase) + 0.14f * Mathf.Sin(phase * 2f)) * Mathf.Pow(Mathf.Sin(t * Mathf.PI), 0.7f) * (0.7f + 0.3f * dice.Next() * (k % 2));
                }
                at += length + gap[kind] * (0.7f + 0.6f * dice.Next());
            }
            // Um pouco do eco da mata.
            int echo = Rate * 83 / 1000;
            for (int i = echo; i < n; i++) a[i] += a[i - echo] * 0.20f;
            return SoundFactory.Normalize(a, 0.7f);
        }

        /// <summary>Buzina distante, para a cidade.</summary>
        public static float[] Horn()
        {
            int n = Rate * 55 / 100;
            float[] a = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, e = Mathf.Clamp01(t * 45f) * Mathf.Clamp01((0.50f - t) * 22f);
                float x = 0f;
                for (int h = 1; h < 7; h++) x += (Mathf.Sin(6.2831853f * 392f * h * t) + 0.9f * Mathf.Sin(6.2831853f * 494f * h * t)) / h;
                a[i] = SoundFactory.Shape(x) * e;
            }
            return SoundFactory.Normalize(a, 0.6f);
        }

        /// <summary>Carro comum passando: motor pequeno em giro baixo e pneus. O tom sobe com a velocidade.</summary>
        public static float[] Passing()
        {
            CarSpec plain = new CarSpec { Cylinders = 4, Depth = 1f, Rough = 0.5f, Loud = 0f, Redline = 6500f };
            float[] motor = EngineSynth.Exhaust(plain, 2300f, 0.45f).Data, road = RoadSounds.Asphalt();
            float[] o = new float[motor.Length];
            // O pneu entra com emenda própria no tamanho do laço do motor.
            int fade = Mathf.Min(Rate / 5, road.Length - motor.Length);
            float[] wheels = fade > 0 ? SoundFactory.Loop(road, motor.Length, fade) : road;
            for (int i = 0; i < o.Length; i++) o[i] = motor[i] * 0.55f + wheels[i % wheels.Length] * 1.25f;
            return EngineSynth.Even(o, 0.20f);
        }
    }
}
