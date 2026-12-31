using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Céu HDR de fim de tarde calculado por fórmula: degradê, brilho em volta do sol, disco solar e nuvens finas iluminadas por baixo.
    /// A mesma função gera o panorama, o mapa de reflexos e as cores de ambiente, então tudo combina.
    /// </summary>
    public static class SkyModel
    {
        /// <summary>Direção para o sol: baixo (11 graus), para sombras compridas atravessarem a estrada.</summary>
        public static readonly Vector3 SunDirection = new Vector3(-0.80f, 0.195f, 0.57f).normalized;
        public static readonly Color SunColor = new Color(1f, 0.66f, 0.39f, 1f); // linear
        public const float SunIntensity = 3.1f;

        /// <summary>Radiância linear na direção d.</summary>
        public static Color Radiance(Vector3 d, bool disc)
        {
            float up = Mathf.Max(d.y, 0f);
            float toSun = Mathf.Max(Vector3.Dot(d, SunDirection), 0f);
            Vector3 flat = new Vector3(d.x, 0f, d.z).normalized, sunFlat = new Vector3(SunDirection.x, 0f, SunDirection.z).normalized;
            float azimuth = Mathf.Clamp01(Vector3.Dot(flat, sunFlat) * 0.5f + 0.5f); // o arredondamento passava de zero e a potência virava "não é número"

            Color zenith = new Color(0.085f, 0.17f, 0.36f), middle = new Color(0.30f, 0.42f, 0.60f), cold = new Color(0.50f, 0.52f, 0.66f), warm = new Color(1.15f, 0.66f, 0.36f);
            Color horizon = Color.Lerp(cold, warm, azimuth * azimuth * azimuth);
            Color c = Color.Lerp(horizon, middle, Noise.SmoothStep(0f, 0.34f, up));
            c = Color.Lerp(c, zenith, Noise.SmoothStep(0.16f, 0.95f, up));
            // Faixa rosada oposta ao sol (cinturão de Vênus).
            c = c + new Color(0.20f, 0.06f, 0.08f) * ((1f - azimuth) * Noise.SmoothStep(0.02f, 0.10f, up) * (1f - Noise.SmoothStep(0.10f, 0.26f, up)));

            // Nuvens altas projetadas em um plano, esticadas pelo vento.
            if (d.y > 0.015f)
            {
                float k = 1f / (d.y + 0.12f);
                float x = d.x * k, z = d.z * k;
                float body = Noise.Fbm(x * 0.75f + 3f, z * 1.9f + 7f + 0.6f * Noise.Smooth(x * 0.8f, z * 0.8f), 6);
                float cover = Noise.SmoothStep(-0.02f, 0.46f, body) * Noise.SmoothStep(0.015f, 0.13f, d.y) * 0.85f;
                float thick = Noise.SmoothStep(0.18f, 0.62f, body);
                Color lit = Color.Lerp(new Color(0.62f, 0.55f, 0.62f), new Color(1.75f, 0.98f, 0.55f), Mathf.Pow(azimuth, 2.2f));
                Color shade = Color.Lerp(new Color(0.27f, 0.32f, 0.44f), new Color(0.62f, 0.40f, 0.36f), azimuth * azimuth);
                c = Color.Lerp(c, Color.Lerp(lit, shade, thick), cover);
            }
            c = c + new Color(1.0f, 0.58f, 0.28f) * (0.75f * Mathf.Pow(toSun, 14f) + 2.2f * Mathf.Pow(toSun, 160f));
            if (disc) c = c + new Color(46f, 30f, 17f) * Noise.SmoothStep(0.99975f, 0.99990f, toSun);
            // Abaixo do horizonte: neve distante na sombra, para reflexos e ambiente.
            if (d.y < 0f) c = Color.Lerp(horizon, new Color(0.40f, 0.43f, 0.52f), Noise.SmoothStep(0f, 0.10f, -d.y));
            c.a = 1f;
            return c;
        }

        /// <summary>Panorama equirretangular; mesma convenção de UV do shader RallyCar/Ceu.</summary>
        public static Color[] Panorama(int width, int height)
        {
            Color[] map = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float lat = ((y + 0.5f) / height - 0.5f) * Mathf.PI;
                for (int x = 0; x < width; x++)
                {
                    float lon = ((x + 0.5f) / width - 0.5f) * 2f * Mathf.PI;
                    map[y * width + x] = Radiance(new Vector3(Mathf.Sin(lon) * Mathf.Cos(lat), Mathf.Sin(lat), Mathf.Cos(lon) * Mathf.Cos(lat)), true);
                }
            }
            return map;
        }

        /// <summary>
        /// Face de um cubo de reflexos já borrada para uma rugosidade. Faces na ordem da Unity: +X, -X, +Y, -Y, +Z, -Z.
        /// </summary>
        public static Color[] CubeFace(int face, int size, float roughness)
        {
            Color[] map = new Color[size * size];
            int samples = roughness <= 0.01f ? 1 : 48;
            float spread = roughness * roughness * 1.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector3 n = CubeDirection(face, (x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                    Vector3 t = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(n, t);
                    Color sum = new Color(0f, 0f, 0f, 0f);
                    for (int s = 0; s < samples; s++)
                    {
                        float r = spread * Mathf.Sqrt((s + 0.5f) / samples), a = s * 2.39996f;
                        Color c = Radiance((n + t * (r * Mathf.Cos(a)) + b * (r * Mathf.Sin(a))).normalized, false);
                        sum = sum + new Color(Mathf.Min(c.r, 6f), Mathf.Min(c.g, 6f), Mathf.Min(c.b, 6f), 1f);
                    }
                    map[y * size + x] = sum * (1f / samples);
                }
            }
            return map;
        }

        static Vector3 CubeDirection(int face, float u, float v)
        {
            switch (face)
            {
                case 0: return new Vector3(1f, -v, -u).normalized;
                case 1: return new Vector3(-1f, -v, u).normalized;
                case 2: return new Vector3(u, 1f, v).normalized;
                case 3: return new Vector3(u, -1f, -v).normalized;
                case 4: return new Vector3(u, -v, 1f).normalized;
                default: return new Vector3(-u, -v, -1f).normalized;
            }
        }

        /// <summary>Média do céu em volta de uma direção: cores do ambiente (céu, horizonte, chão).</summary>
        public static Color Ambient(Vector3 n)
        {
            Color sum = new Color(0f, 0f, 0f, 0f);
            float total = 0f;
            for (int i = 0; i < 600; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / 600f, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996f;
                Vector3 d = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                float w = Mathf.Max(Vector3.Dot(d, n), 0f);
                if (w <= 0f) continue;
                sum = sum + Radiance(d, false) * w;
                total += w;
            }
            sum = sum * (1f / total);
            sum.a = 1f;
            return sum;
        }
    }
}
