using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Sons sintetizados: nada é baixado. Os laços são montados com períodos inteiros ou com emenda cruzada,
    /// para repetir sem estalo.
    /// </summary>
    public static class SoundFactory
    {
        public const int Rate = 22050;
        /// <summary>Giro em que os laços do motor foram gravados; o tom é ajustado por RPM / EngineRpm.</summary>
        public const float EngineRpm = 3000f;

        /// <summary>Motor de 4 cilindros. "load" = 0 sem acelerador (abafado), 1 com carga (rouco).</summary>
        public static float[] Engine(float load)
        {
            // 3000 rpm = 25 ciclos de 2 voltas por segundo; 1 segundo tem 25 ciclos inteiros.
            int n = Rate;
            float[] a = new float[n];
            const int cycles = 25;
            float[] phase = new float[41], gain = new float[41];
            for (int h = 1; h <= 40; h++)
            {
                phase[h] = Noise.Hash(h, 7) * 6.2832f;
                // A 4ª harmônica do ciclo é a queima dos cilindros; as meias ordens dão o "ronco" irregular.
                float g = h % 4 == 0 ? 1f : h % 2 == 0 ? 0.42f : 0.20f;
                gain[h] = g / Mathf.Pow(h * 0.25f + 0.6f, Mathf.Lerp(1.55f, 0.85f, load));
            }
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n, s = 0f;
                for (int h = 1; h <= 40; h++) s += gain[h] * Mathf.Sin(6.2831853f * h * cycles * t + phase[h]);
                // Explosão de ar a cada queima, com chiado do escapamento.
                float beat = Mathf.Repeat(t * cycles * 4f, 1f);
                s += (Noise.Hash(i, 3) - 0.5f) * Mathf.Exp(-beat * 6f) * Mathf.Lerp(0.25f, 1.5f, load);
                a[i] = Shape(s * Mathf.Lerp(0.30f, 0.52f, load));
            }
            return Normalize(a, 0.8f);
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
