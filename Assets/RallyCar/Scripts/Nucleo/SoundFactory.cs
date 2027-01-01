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
        public class EngineLoop { public float[] Data; public float Rpm; }

        /// <summary>
        /// Motor montado como no carro de verdade: cada queima solta um pulso de pressão que passa pelo escapamento,
        /// e o escapamento ressoa sempre nas mesmas frequências, em qualquer giro. É isso que dá corpo ao som.
        /// </summary>
        /// <param name="load">0 = sem acelerador (abafado); 1 = carga total (aberto e rouco).</param>
        public static EngineLoop Engine(CarSpec spec, float rpm, float load)
        {
            // Número inteiro de ciclos de duas voltas, para o laço fechar sem estalo.
            int cycles = Mathf.Max(6, Mathf.RoundToInt(rpm / 120f * 0.75f));
            int n = Mathf.RoundToInt(cycles * 120f / rpm * Rate);
            float exact = cycles * 120f * Rate / n;
            int fires = cycles * spec.Cylinders;
            float[] dry = new float[n];
            float decay = Mathf.Lerp(260f, 150f, load) * (0.7f + rpm / 9000f), hiss = Mathf.Lerp(0.10f, 0.55f, load) * (1f + spec.Loud * 0.9f);
            for (int f = 0; f < fires; f++)
            {
                int cylinder = f % spec.Cylinders;
                // Cilindros diferentes entre si: força e instante. "Rough" separa o borbulhar de um V8 do canto de um seis em linha.
                float force = 1f + (Noise.Hash(cylinder, 61) - 0.5f) * 1.1f * spec.Rough + (Noise.Hash(f, 62) - 0.5f) * 0.16f;
                float shift = (Noise.Hash(cylinder, 63) - 0.5f) * 0.42f * spec.Rough;
                float start = (f + 0.5f + shift) * n / fires;
                int from = Mathf.CeilToInt(start), length = Mathf.Min(n, (int)(Rate * 7f / decay));
                for (int k = 0; k < length; k++)
                {
                    float t = (from + k - start) / Rate, e = Mathf.Exp(-t * decay) * Mathf.Clamp01(t * Mathf.Lerp(2500f, 6000f, load));
                    float noise = Noise.Hash(f * 997 + k, 64) - 0.5f;
                    // Pressão e, logo depois, a onda de retorno.
                    dry[(from + k) % n] += force * e * (Mathf.Cos(t * decay * 1.9f) + noise * hiss);
                }
            }
            // Escapamento e carroceria: ressonâncias fixas em hertz, mais graves em motor grande.
            float size = 1f / spec.Depth;
            float[] hertz = { 88f * size, 178f * size, 395f * size, 820f * size, 1750f }, gain = { 1.35f, 1.0f, 0.62f, Mathf.Lerp(0.16f, 0.42f, load) * (1f + 1.1f * spec.Loud), Mathf.Lerp(0.03f, 0.22f, load) * (1f + 1.8f * spec.Loud) };
            // Escapamento aberto ronca mais grave no peito e mais áspero em cima.
            gain[0] *= 1f + 0.35f * spec.Loud;
            float[] wet = new float[n];
            for (int i = 0; i < n; i++) wet[i] = dry[i] * Mathf.Lerp(0.22f, 0.55f, load);
            for (int r = 0; r < hertz.Length; r++) Resonate(dry, wet, hertz[r], r < 2 ? 2.2f : 3.2f, gain[r]);
            // Saturação leve: soma harmônicos e segura os picos, como um escapamento no limite.
            float scale = Drive(wet, Mathf.Lerp(0.9f, 1.7f, load) * (1f + 0.55f * spec.Loud));
            float low = 0f, cut = Mathf.Lerp(0.30f, 0.85f, load) + 0.12f * spec.Loud;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    float x = wet[i] * scale;
                    x = x / Mathf.Sqrt(1f + x * x);
                    low += (x - low) * cut;
                    if (pass == 1) dry[i] = low;
                }
            return new EngineLoop { Data = Level(dry, 0.30f, 0.92f), Rpm = exact };
        }

        /// <summary>Filtro ressonante aplicado em círculo: duas passagens, para o começo já ouvir o fim do laço.</summary>
        static void Resonate(float[] from, float[] into, float hertz, float q, float gain)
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
        static float Drive(float[] a, float level)
        {
            float sum = 0f;
            for (int i = 0; i < a.Length; i++) sum += a[i] * a[i];
            return level / Mathf.Sqrt(Mathf.Max(sum / a.Length, 1e-9f));
        }

        /// <summary>Iguala o volume médio (o que se ouve) e garante um teto de pico, sem cortar a onda.</summary>
        static float[] Level(float[] a, float rms, float peak)
        {
            float mean = 0f, max = 1e-6f;
            for (int i = 0; i < a.Length; i++) mean += a[i];
            mean /= a.Length;
            for (int i = 0; i < a.Length; i++) { a[i] -= mean; max = Mathf.Max(max, Mathf.Abs(a[i])); }
            float k = Mathf.Min(Drive(a, rms), peak / max);
            for (int i = 0; i < a.Length; i++) a[i] *= k;
            return a;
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

        /// <summary>Estouro no escapamento ao tirar o pé em giro alto.</summary>
        public static float[] Pop(int seed)
        {
            int n = Rate * 16 / 100;
            float[] a = new float[n];
            float low = 0f, hertz = 95f + Noise.Hash(seed, 73) * 60f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, w = Noise.Hash(i, 80 + seed) * 2f - 1f;
                low += (w - low) * 0.45f;
                a[i] = (Mathf.Sin(6.2831853f * hertz * t * (1f - t * 1.5f)) * Mathf.Exp(-t * 34f) * 1.2f + low * Mathf.Exp(-t * 60f) * 1.4f) * Mathf.Clamp01(t * 2500f) * Mathf.Clamp01((n - i) / 300f);
            }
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

        /// <summary>Neve sendo pisada pelos pneus: chiado grave com grãos.</summary>
        public static float[] Rolling()
        {
            int n = Rate * 2, fade = Rate / 4;
            float[] a = new float[n + fade];
            float low = 0f, lower = 0f, grain = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float w = Noise.Hash(i, 11) * 2f - 1f;
                low += (w - low) * 0.22f;
                lower += (low - lower) * 0.05f;
                if (Noise.Hash(i, 12) > 0.996f) grain = 0.5f + Noise.Hash(i, 13);
                grain *= 0.985f;
                a[i] = (low - lower) * (0.55f + grain) + lower * 1.4f;
            }
            return Normalize(Loop(a, n, fade), 0.7f);
        }

        /// <summary>Derrapagem na neve: raspagem mais aguda e contínua.</summary>
        public static float[] Skid()
        {
            int n = Rate * 2, fade = Rate / 4;
            float[] a = new float[n + fade];
            float x1 = 0f, x2 = 0f, slow = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float w = Noise.Hash(i, 21) * 2f - 1f;
                slow += (Noise.Hash(i, 22) * 2f - 1f - slow) * 0.002f;
                // Ressonador perto de 1,1 kHz com leve variação.
                float f = 0.31f + slow * 2.2f, r = 0.93f;
                float y = w * 0.25f + 2f * r * Mathf.Cos(f) * x1 - r * r * x2;
                x2 = x1;
                x1 = y;
                a[i] = y * 0.6f + w * 0.12f;
            }
            return Normalize(Loop(a, n, fade), 0.7f);
        }

        public static float[] Wind()
        {
            int n = Rate * 4, fade = Rate;
            float[] a = new float[n + fade];
            float l1 = 0f, l2 = 0f, gust = 0.5f;
            for (int i = 0; i < a.Length; i++)
            {
                float w = Noise.Hash(i, 31) * 2f - 1f;
                gust += (Noise.Hash(i / 2400, 32) - gust) * 0.0004f;
                float k = 0.02f + gust * 0.05f;
                l1 += (w - l1) * k;
                l2 += (l1 - l2) * k;
                a[i] = l2 * (0.5f + gust);
            }
            return Normalize(Loop(a, n, fade), 0.7f);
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

        /// <summary>Batida: pancada grave, lata e neve.</summary>
        public static float[] Crash()
        {
            int n = Rate * 6 / 10;
            float[] a = new float[n];
            float low = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, w = Noise.Hash(i, 51) * 2f - 1f;
                low += (w - low) * 0.12f;
                float thump = Mathf.Sin(6.2832f * (62f * t + 30f * (1f - Mathf.Exp(-t * 18f)) / 18f)) * Mathf.Exp(-t * 14f) * 1.3f;
                float metal = (Mathf.Sin(t * 6.2832f * 417f) + Mathf.Sin(t * 6.2832f * 683f) + 0.7f * Mathf.Sin(t * 6.2832f * 1190f)) * Mathf.Exp(-t * 24f) * 0.28f;
                a[i] = (thump + metal + low * Mathf.Exp(-t * 9f) * 2.2f) * Mathf.Clamp01((n - i) / 400f);
            }
            return Normalize(a, 0.95f);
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
        static float[] Loop(float[] a, int n, int fade)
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

        static float Shape(float x) { return x / (1f + Mathf.Abs(x)); }

        static float[] Normalize(float[] a, float peak)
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
