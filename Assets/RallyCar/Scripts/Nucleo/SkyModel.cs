using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Céus do jogo: cores e luz medidas em fotos HDR de céus de verdade e, de reserva enquanto a foto não chega, um céu
    /// de fim de tarde calculado por fórmula.
    /// </summary>
    public static class SkyModel
    {
        // ------------------------------------------------------------ céus fotografados
        /// <summary>Um céu: cores medidas na foto (lineares) e a luz que combina com ela.</summary>
        public struct Look
        {
            public Vector3 Direction;
            public Color Sun, Up, Side, Fog, Near, Sky;
            public float Night, Stars;
            /// <summary>Altura do sol na foto dividida pela altura de onde vem a luz: perto do horizonte a luz vem de mais alto, para a pista não escurecer.</summary>
            public float Low;
        }

        /// <summary>Fotos em StreamingAssets/Ceus: as quatro horas do dia, nublado e fechado de chuva.</summary>
        public static readonly string[] Files = { "manha", "dia", "tarde", "noite", "nublado", "tempestade" };

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }
        /// <summary>As fotos foram giradas para o sol de todas ficar neste rumo.</summary>
        static Vector3 High(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(-0.80f, 0f, 0.57f).normalized * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
        }

        static readonly Look[] Looks =
        {
            new Look { Low = 0.52f, Direction = High(15f), Sun = C(2.75f, 2.12f, 1.38f), Up = C(0.31f, 0.45f, 0.57f), Side = C(0.45f, 0.53f, 0.55f), Fog = C(0.37f, 0.41f, 0.41f), Near = C(1.42f, 1.08f, 0.54f), Sky = Color.white },
            new Look { Low = 1.05f, Direction = High(48f), Sun = C(2.78f, 2.62f, 2.34f), Up = C(0.48f, 0.60f, 0.88f), Side = C(0.49f, 0.54f, 0.65f), Fog = C(0.41f, 0.455f, 0.585f), Near = C(0.88f, 1.00f, 1.25f), Sky = Color.white },
            new Look { Low = 0.63f, Direction = High(10f), Sun = C(2.95f, 1.72f, 0.82f), Up = C(0.24f, 0.34f, 0.56f), Side = C(0.45f, 0.46f, 0.55f), Fog = C(0.56f, 0.43f, 0.39f), Near = C(1.75f, 1.02f, 0.47f), Sky = Color.white },
            new Look { Low = 1f, Direction = High(38f), Sun = C(0.42f, 0.55f, 0.86f), Up = C(0.125f, 0.160f, 0.265f), Side = C(0.115f, 0.142f, 0.220f), Fog = C(0.050f, 0.060f, 0.090f), Near = C(0.060f, 0.100f, 0.170f), Sky = C(0.85f, 0.85f, 0.95f), Night = 1f, Stars = 1f },
            new Look { Low = 1f, Direction = High(50f), Sun = C(0.52f, 0.52f, 0.53f), Up = C(0.60f, 0.62f, 0.68f), Side = C(0.46f, 0.47f, 0.51f), Fog = C(0.30f, 0.303f, 0.322f), Near = C(0.335f, 0.335f, 0.345f), Sky = Color.white },
            new Look { Low = 1f, Direction = High(50f), Sun = C(0.48f, 0.48f, 0.49f), Up = C(0.62f, 0.64f, 0.69f), Side = C(0.45f, 0.46f, 0.48f), Fog = C(0.235f, 0.240f, 0.245f), Near = C(0.345f, 0.315f, 0.275f), Sky = C(1.65f, 1.65f, 1.65f) }
        };
        /// <summary>Com o céu fechado, a hora do dia aparece como tinta sobre a foto.</summary>
        static readonly Color[] Under = { C(0.80f, 0.80f, 0.84f), C(1f, 1f, 1f), C(0.66f, 0.55f, 0.50f), C(0.10f, 0.125f, 0.19f) };

        /// <param name="sky">Posição em Files.</param>
        /// <param name="hour">1 manhã, 2 dia, 3 entardecer, 4 noite.</param>
        public static Look Of(int sky, int hour)
        {
            Look l = Looks[sky];
            if (sky < 4) return l;
            Color t = Under[Mathf.Clamp(hour, 1, 4) - 1];
            l.Sun *= t; l.Fog *= t; l.Near *= t; l.Sky *= t; l.Up *= t; l.Side *= t;
            if (hour == 4) { l.Night = 1f; l.Up += C(0.080f, 0.095f, 0.135f); l.Side += C(0.070f, 0.082f, 0.115f); l.Sun += C(0.08f, 0.10f, 0.16f); }
            return l;
        }

        public static Look Mix(Look a, Look b, float t)
        {
            return new Look
            {
                Direction = Vector3.Slerp(a.Direction, b.Direction, t).normalized, Sun = Color.Lerp(a.Sun, b.Sun, t), Up = Color.Lerp(a.Up, b.Up, t), Side = Color.Lerp(a.Side, b.Side, t),
                Fog = Color.Lerp(a.Fog, b.Fog, t), Near = Color.Lerp(a.Near, b.Near, t), Sky = Color.Lerp(a.Sky, b.Sky, t), Night = Mathf.Lerp(a.Night, b.Night, t), Stars = Mathf.Lerp(a.Stars, b.Stars, t), Low = Mathf.Lerp(a.Low, b.Low, t)
            };
        }

        /// <summary>Direção para o sol, ou para a lua. Quem muda é Atmosphere.</summary>
        public static Vector3 SunDirection = High(11f);
        static readonly Vector3 Drawn = High(11f);

        // ------------------------------------------------------------ céu de reserva, por fórmula
        /// <summary>Radiância linear na direção d.</summary>
        public static Color Radiance(Vector3 d, bool disc)
        {
            float up = Mathf.Max(d.y, 0f);
            float toSun = Mathf.Max(Vector3.Dot(d, Drawn), 0f);
            Vector3 flat = new Vector3(d.x, 0f, d.z).normalized, sunFlat = new Vector3(Drawn.x, 0f, Drawn.z).normalized;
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
                float lat = (y + 0.5f) / height * 0.5f * Mathf.PI; // só do horizonte para cima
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
        public static Color[] CubeFace(int face, int size, float roughness, System.Func<Vector3, Color> sky)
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
                        Color c = sky((n + t * (r * Mathf.Cos(a)) + b * (r * Mathf.Sin(a))).normalized);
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
    }
}
