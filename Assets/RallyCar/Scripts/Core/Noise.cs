using UnityEngine;

namespace RallyCar
{
    /// <summary>Small deterministic value noise, identical on every platform.</summary>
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

        /// <summary>Smooth noise in -1..1.</summary>
        public static float Smooth(float x, float y)
        {
            float fx = Mathf.Floor(x), fy = Mathf.Floor(y);
            int ix = (int)fx, iy = (int)fy;
            float tx = Ease(x - fx), ty = Ease(y - fy);
            float a = Lerp(Hash(ix, iy), Hash(ix + 1, iy), tx);
            float b = Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), tx);
            return Lerp(a, b, ty) * 2f - 1f;
        }

        public static float SmoothStep(float from, float to, float v)
        {
            return Ease(Mathf.Clamp01((v - from) / (to - from)));
        }

        static float Ease(float t) { return t * t * t * (t * (t * 6f - 15f) + 10f); }
        static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
    }
}
