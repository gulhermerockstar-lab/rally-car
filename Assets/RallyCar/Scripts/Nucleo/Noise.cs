using UnityEngine;

namespace RallyCar
{
    /// <summary>Ruído procedural determinístico: igual em qualquer plataforma. É a base da neve, das rochas e das texturas.</summary>
    public static class Noise
    {
        public static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        /// <summary>Ruído suave de -1 a 1.</summary>
        public static float Smooth(float x, float y) { return Tile(x, y, 0); }

        /// <summary>Ruído suave que se repete a cada "period" unidades (0 = não repete). Usado nas texturas sem emenda.</summary>
        public static float Tile(float x, float y, int period)
        {
            float fx = Mathf.Floor(x), fy = Mathf.Floor(y);
            int ix = (int)fx, iy = (int)fy;
            float tx = Ease(x - fx), ty = Ease(y - fy);
            int jx = ix + 1, jy = iy + 1;
            if (period > 0) { ix = Wrap(ix, period); iy = Wrap(iy, period); jx = Wrap(jx, period); jy = Wrap(jy, period); }
            float a = Lerp(Hash(ix, iy), Hash(jx, iy), tx);
            float b = Lerp(Hash(ix, jy), Hash(jx, jy), tx);
            return Lerp(a, b, ty) * 2f - 1f;
        }

        /// <summary>Soma de oitavas (fBm), de -1 a 1 aproximadamente.</summary>
        public static float Fbm(float x, float y, int octaves, int period = 0)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Tile(x + i * 17f * (period > 0 ? 0f : 1f), y, period) * amp;
                norm += amp;
                amp *= 0.5f; x *= 2f; y *= 2f; period *= 2;
            }
            return sum / norm;
        }

        /// <summary>Ruído com cristas, bom para montanhas e rachaduras: 0 a 1.</summary>
        public static float Ridged(float x, float y, int octaves, int period = 0)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float r = 1f - Mathf.Abs(Tile(x, y, period));
                sum += r * r * amp;
                norm += amp;
                amp *= 0.5f; x *= 2f; y *= 2f; period *= 2;
            }
            return sum / norm;
        }

        public static float SmoothStep(float from, float to, float v) { return Ease(Mathf.Clamp01((v - from) / (to - from))); }

        static int Wrap(int v, int p) { v %= p; return v < 0 ? v + p : v; }
        static float Ease(float t) { return t * t * t * (t * (t * 6f - 15f) + 10f); }
        static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
    }
}
