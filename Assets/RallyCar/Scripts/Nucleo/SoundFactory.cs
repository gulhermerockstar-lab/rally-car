using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Sons sintetizados na hora: nada é baixado. Os laços são montados com períodos inteiros ou com emenda cruzada,
    /// para repetir sem estalo.
    /// </summary>
    public static class SoundFactory
    {
        public const int Rate = 22050;
        /// <summary>Laço de motor e o giro exato em que foi gravado; o tom é ajustado por RPM / Rpm.</summary>
        public class EngineLoop { public float[] Data; public float Rpm; public int Cycles; }

        /// <summary>Ronco do escapamento em um giro e uma carga; as outras camadas do motor estão em EngineSynth.</summary>
        /// <param name="load">0 = sem acelerador (abafado); 1 = carga total (aberto e rouco).</param>
        public static EngineLoop Engine(CarSpec spec, float rpm, float load) { return EngineSynth.Exhaust(spec, rpm, load); }

        /// <summary>Filtro ressonante aplicado em círculo: duas passagens, para o começo já ouvir o fim do laço.</summary>
        public static void Resonate(float[] from, float[] into, float hertz, float q, float gain)
        {
            float w = 6.2831853f * hertz / Rate, alpha = Mathf.Sin(w) / (2f * q), a0 = 1f + alpha;
            float b = alpha / a0, a1 = -2f * Mathf.Cos(w) / a0, a2 = (1f - alpha) / a0;
            float x1 = 0f, x2 = 0f, y1 = 0f, y2 = 0f;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < from.Length; i++)
                {
                    float x = from[i], y = b * (x - x2) - a1 * y1 - a2 * y2;
                    x2 = x1; x1 = x; y2 = y1; y1 = y;
                    if (pass == 1) into[i] += y * gain * q;
                }
        }

        /// <summary>Fator que leva o volume médio do sinal até "level".</summary>
        public static float Drive(float[] a, float level)
        {
            float sum = 0f;
            for (int i = 0; i < a.Length; i++) sum += a[i] * a[i];
            return level / Mathf.Sqrt(Mathf.Max(sum / a.Length, 1e-9f));
        }

        /// <summary>Assobio da turbina: agudo com ar por cima.</summary>
        public static float[] Turbo()
        {
            int n = Rate;
            float[] a = new float[n];
            float low = 0f, band = 0f;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / n, w = Noise.Hash(i, 71) * 2f - 1f;
                    low += (w - low) * 0.55f;
                    band += (low - band) * 0.25f;
                    float whistle = Mathf.Sin(6.2831853f * 2600f * t + 1.2f * Mathf.Sin(6.2831853f * 7f * t)) + 0.35f * Mathf.Sin(6.2831853f * 3900f * t);
                    a[i] = whistle * 0.5f + (low - band) * 0.9f;
                }
            return Normalize(a, 0.7f);
        }

        /// <summary>Alívio da turbina ao soltar o acelerador: sopro que desce em ondas.</summary>
        public static float[] BlowOff()
        {
            int n = Rate * 45 / 100;
            float[] a = new float[n];
            float low = 0f, base1 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, w = Noise.Hash(i, 72) * 2f - 1f;
                low += (w - low) * Mathf.Lerp(0.75f, 0.18f, Mathf.Clamp01(t * 3.2f));
                base1 += (low - base1) * 0.06f;
                float flutter = 0.72f + 0.28f * Mathf.Sin(6.2831853f * 24f * t);
                a[i] = (low - base1) * Mathf.Clamp01(t * 140f) * Mathf.Exp(-t * 7.5f) * flutter * Mathf.Clamp01((n - i) / 400f);
            }
            return Normalize(a, 0.8f);
        }

        /// <summary>Estouro no escapamento ao tirar o pé em giro alto: estalo seco, sopro grave e o eco dentro do tubo.</summary>
        public static float[] Pop(int seed)
        {
            int n = Rate * 20 / 100, pipe = (int)(Rate * (0.0092f + 0.003f * Noise.Hash(seed, 74)));
            float[] a = new float[n];
            EngineSynth.Dice dice = new EngineSynth.Dice(80 + seed);
            float low = 0f, hertz = 95f + Noise.Hash(seed, 73) * 60f, second = 0.022f + 0.02f * Noise.Hash(seed, 75);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, w = dice.Both(), late = t - second;
                low += (w - low) * 0.55f;
                float crack = w * Mathf.Exp(-t * 420f) * 1.1f + low * Mathf.Exp(-t * 75f) * 1.7f + (late > 0f ? low * Mathf.Exp(-late * 110f) * 0.8f : 0f);
                float x = Mathf.Sin(6.2831853f * hertz * t * (1f - t * 1.5f)) * Mathf.Exp(-t * 30f) * 1.0f + crack;
                a[i] = x + (i >= pipe ? a[i - pipe] * -0.42f : 0f);
            }
            for (int i = 0; i < n; i++) a[i] = Shape(a[i] * 1.5f) * Mathf.Clamp01((n - i) / 400f);
            return Normalize(a, 0.9f);
        }

        /// <summary>Pneu estourando: estalo seco e o ar que escapa.</summary>
        public static float[] Tyre()
        {
            int n = Rate * 55 / 100;
            float[] a = new float[n];
            float low = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, w = Noise.Hash(i, 61) * 2f - 1f;
                low += (w - low) * 0.5f;
                float bang = (Mathf.Sin(6.2832f * 130f * t * (1f - t)) * 1.3f + w * 0.9f) * Mathf.Exp(-t * 42f);
                a[i] = (bang + (w - low) * Mathf.Exp(-t * 7f) * 0.32f) * Mathf.Clamp01((n - i) / 500f);
            }
            return Normalize(a, 0.95f);
        }

        /// <summary>Explosão: golpe muito grave, estrondo e destroços caindo.</summary>
        public static float[] Boom()
        {
            int n = Rate * 26 / 10;
            float[] a = new float[n];
            float low = 0f, deep = 0f, chip = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, w = Noise.Hash(i, 62) * 2f - 1f;
                low += (w - low) * 0.16f;
                deep += (w - deep) * 0.018f;
                if (Noise.Hash(i, 63) > 0.9994f && t > 0.25f) chip = 1f;
                chip *= 0.9965f;
                float hit = Mathf.Sin(6.2832f * (38f * t + 2.6f * (1f - Mathf.Exp(-t * 16f)))) * Mathf.Exp(-t * 3.6f) * 1.5f;
                float roar = low * Mathf.Exp(-t * 4.5f) * 2.4f + deep * Mathf.Exp(-t * 1.9f) * 5.5f;
                a[i] = Shape((hit + roar + w * Mathf.Exp(-t * 55f) * 1.2f + (w - low) * chip * 0.10f * Mathf.Exp(-t * 1.1f)) * 1.5f) * Mathf.Clamp01((n - i) / 4000f);
            }
            return Normalize(a, 0.98f);
        }

        /// <summary>Chuva: chiado constante com gotas mais perto.</summary>
        public static float[] Rain()
        {
            int n = Rate * 3, fade = Rate / 2;
            float[] a = new float[n + fade];
            float low = 0f, deep = 0f, drop = 0f, pitch = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float w = Noise.Hash(i, 91) * 2f - 1f;
                low += (w - low) * 0.55f;
                deep += (w - deep) * 0.06f;
                if (Noise.Hash(i, 92) > 0.9975f) { drop = 0.35f + 0.65f * Noise.Hash(i, 93); pitch = 900f + 2600f * Noise.Hash(i, 94); }
                drop *= 0.985f;
                a[i] = (low - deep) * 0.55f + deep * 0.9f + Mathf.Sin(6.2832f * pitch * i / Rate) * drop * 0.30f;
            }
            return Normalize(Loop(a, n, fade), 0.7f);
        }

        /// <summary>Trovão: estalo e um ronco grave que rola por alguns segundos.</summary>
        public static float[] Thunder()
        {
            int n = Rate * 5;
            float[] a = new float[n];
            float low = 0f, deep = 0f, swell = 0.5f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, w = Noise.Hash(i, 95) * 2f - 1f;
                low += (w - low) * 0.10f;
                deep += (low - deep) * 0.030f;
                swell += (Noise.Hash(i / 3600, 96) - swell) * 0.0005f;
                a[i] = Shape(deep * 16f * (0.25f + 1.3f * swell) * Mathf.Exp(-t * 0.75f) * Mathf.Clamp01(t * 9f) + low * Mathf.Exp(-t * 7f) * 1.3f) * Mathf.Clamp01((n - i) / 9000f);
            }
            return Normalize(a, 0.9f);
        }

        /// <summary>Zunido das engrenagens de competição: acompanha a velocidade, não o giro.</summary>
        public static float[] Gears()
        {
            int n = Rate / 2;
            float[] a = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n * 6.2831853f;
                a[i] = Mathf.Sin(t * 210f + 0.4f * Mathf.Sin(t * 15f)) + 0.5f * Mathf.Sin(t * 420f + 1f) + 0.22f * Mathf.Sin(t * 630f + 2f);
            }
            return Normalize(a, 0.6f);
        }

        /// <summary>Ar correndo na lataria: sopro largo, com rajadas curtas e um assobio fraco nas frestas.</summary>
        public static float[] Wind()
        {
            int n = Rate * 4, fade = Rate;
            float[] a = new float[n + fade];
            EngineSynth.Dice dice = new EngineSynth.Dice(31);
            float l1 = 0f, l2 = 0f, mid = 0f, gust = 0f, x1 = 0f, x2 = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float w = dice.Both();
                gust += (dice.Both() - gust) * 0.0005f;
                l1 += (w - l1) * 0.035f;
                l2 += (l1 - l2) * 0.08f;
                mid += (w - mid) * 0.22f;
                float y = w * 0.05f + 1.9202f * x1 - 0.9604f * x2; // fresta: por volta de 720 Hz
                x2 = x1;
                x1 = y;
                a[i] = (l2 * 2.6f + (mid - l1) * 0.34f + y * 0.035f) * Mathf.Clamp(1f + gust * 16f, 0.35f, 1.9f);
            }
            return EngineSynth.Even(Loop(a, n, fade), 0.17f);
        }

        /// <summary>Troca de marcha: clique metálico seguido do sopro da turbina.</summary>
        public static float[] Shift()
        {
            int n = Rate * 3 / 10;
            float[] a = new float[n];
            float low = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, w = Noise.Hash(i, 41) * 2f - 1f;
                float click = (Mathf.Sin(t * 6.2832f * 310f) + 0.6f * Mathf.Sin(t * 6.2832f * 1130f)) * Mathf.Exp(-t * 70f);
                low += (w - low) * 0.35f;
                float blow = (w - low) * Mathf.Exp(-t * 15f) * Mathf.Clamp01(t * 50f) * 0.5f;
                a[i] = (click + blow) * Mathf.Clamp01((n - i) / 300f);
            }
            return Normalize(a, 0.8f);
        }

        /// <summary>Bipe da largada e dos checkpoints.</summary>
        public static float[] Beep(float hertz, float seconds)
        {
            int n = (int)(Rate * seconds);
            float[] a = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, e = Mathf.Clamp01(t * 200f) * Mathf.Clamp01((seconds - t) * 25f);
                a[i] = (Mathf.Sin(t * 6.2832f * hertz) + 0.3f * Mathf.Sin(t * 6.2832f * hertz * 2f)) * e * 0.45f;
            }
            return a;
        }

        /// <summary>Emenda o fim no começo com transição suave.</summary>
        public static float[] Loop(float[] a, int n, int fade)
        {
            float[] o = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (i >= fade) { o[i] = a[i]; continue; }
                float t = (float)i / fade;
                o[i] = a[i] * Mathf.Sqrt(t) + a[n + i] * Mathf.Sqrt(1f - t);
            }
            return o;
        }

        public static float Shape(float x) { return x / (1f + Mathf.Abs(x)); }

        public static float[] Normalize(float[] a, float peak)
        {
            float mean = 0f, max = 1e-6f;
            for (int i = 0; i < a.Length; i++) mean += a[i];
            mean /= a.Length;
            for (int i = 0; i < a.Length; i++) max = Mathf.Max(max, Mathf.Abs(a[i] - mean));
            for (int i = 0; i < a.Length; i++) a[i] = (a[i] - mean) * peak / max;
            return a;
        }
    }
}
