using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Pinta todas as texturas do jogo com ruído procedural. O Editor grava o resultado em PNG para a Unity comprimir.
    /// Mapas de dados: RG = normal (0,5 = plano), B = altura ou trinca, A = dado extra.
    /// </summary>
    public static class TextureFactory
    {
        /// <summary>Neve: dunas pequenas, grãos e marcas de vento. Sem emenda.</summary>
        public static Color[] Snow(int size)
        {
            float[] h = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float wind = 0.35f * Noise.Fbm(u * 4f, v * 4f, 3, 4);
                    // Ondas de vento alongadas: a soma de senos com períodos inteiros fecha nos dois eixos.
                    float dunes = Mathf.Sin(2f * Mathf.PI * (v * 9f + u * 2f + wind * 1.4f)) * 0.30f + Mathf.Sin(2f * Mathf.PI * (v * 5f - u * 3f + wind)) * 0.25f;
                    float field = Noise.Fbm(u * 8f + wind, v * 8f, 5, 8);
                    float grain = Noise.Tile(u * 128f, v * 128f, 128) * 0.5f + Noise.Tile(u * 64f, v * 64f, 64) * 0.5f;
                    h[y * size + x] = (field * 0.75f + dunes * 0.35f) * 0.42f + grain * 0.075f;
                }
            }
            return Pack(h, size, 5.5f, (x, y) => Noise.Hash(x, y));
        }

        /// <summary>Gelo: liso, com trincas em duas escalas e áreas riscadas (rugosas).</summary>
        public static Color[] Ice(int size)
        {
            float[] h = new float[size * size];
            float[] crack = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float warp = 0.22f * Noise.Fbm(u * 6f, v * 6f, 3, 6);
                    float big = Cracks(u * 5f + warp, v * 5f - warp, 5, 0.030f), small = Cracks(u * 13f + warp * 2f, v * 13f + warp, 13, 0.035f);
                    float mask = Noise.SmoothStep(-0.1f, 0.45f, Noise.Fbm(u * 4f, v * 4f, 3, 4));
                    float c = Mathf.Clamp01(big + small * 0.55f * mask);
                    crack[y * size + x] = c;
                    h[y * size + x] = Noise.Fbm(u * 6f, v * 6f, 4, 6) * 0.25f - c * 0.10f;
                }
            }
            Color[] map = Pack(h, size, 4f, (x, y) =>
            {
                float u = x / (float)size, v = y / (float)size;
                float worn = Noise.SmoothStep(0.05f, 0.6f, Noise.Fbm(u * 5f, v * 5f, 4, 5));
                return Mathf.Clamp01(0.07f + 0.42f * worn + 0.5f * crack[y * size + x]);
            });
            for (int i = 0; i < map.Length; i++) map[i].b = crack[i];
            return map;
        }

        /// <summary>Bordas de células de Voronoi: linhas finas e quebradas.</summary>
        static float Cracks(float x, float y, int period, float width)
        {
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            float first = 9f, second = 9f;
            for (int j = -1; j <= 1; j++)
            {
                for (int i = -1; i <= 1; i++)
                {
                    int px = ((cx + i) % period + period) % period, py = ((cy + j) % period + period) % period;
                    float dx = cx + i + Noise.Hash(px, py + 50) - x, dy = cy + j + Noise.Hash(px + 50, py) - y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < first) { second = first; first = d; } else if (d < second) second = d;
                }
            }
            return 1f - Noise.SmoothStep(0f, width, second - first);
        }

        /// <summary>Banda de rodagem: blocos em V. U = largura do pneu, V repete.</summary>
        public static Color[] Tread(int width, int height)
        {
            float[] h = new float[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)width * 2f - 1f, v = y / (float)height;
                    float chevron = Mathf.Repeat(v * 4f + Mathf.Abs(u) * 0.9f + (u > 0f ? 0.5f : 0f), 1f);
                    float block = Noise.SmoothStep(0f, 0.14f, chevron) * (1f - Noise.SmoothStep(0.56f, 0.70f, chevron));
                    block *= Noise.SmoothStep(0.03f, 0.10f, Mathf.Abs(u)) * (1f - Noise.SmoothStep(0.84f, 0.96f, Mathf.Abs(u)));
                    float crumbs = 0.12f * Noise.Tile(x * 0.25f, y / (float)height * 64f, 64);
                    h[y * width + x] = 1f - 0.75f * block + crumbs * (1f - block);
                }
            }
            Color[] map = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = h[y * width + Mathf.Min(x + 1, width - 1)] - h[y * width + Mathf.Max(x - 1, 0)];
                    float dy = h[(y + 1) % height * width + x] - h[(y + height - 1) % height * width + x];
                    map[y * width + x] = Encode(-dx * 1.6f, -dy * 1.6f, h[y * width + x], 1f);
                }
            }
            return map;
        }

        /// <summary>Ramo de pinheiro visto de cima, com agulhas e neve por cima. V = 0 no tronco, 1 na ponta.</summary>
        public static Color[] Branch(int size)
        {
            Color[] map = new Color[size * size];
            Color dark = new Color(0.055f, 0.10f, 0.075f, 0f);
            for (int i = 0; i < map.Length; i++) map[i] = dark;
            float[] snow = new float[map.Length];

            int twig = 0;
            for (float v = 0.03f; v < 0.95f; v += 0.036f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    twig++;
                    float reach = 0.47f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.20f + 0.80f * v)), 0.75f) * (0.80f + 0.25f * Noise.Hash(twig, 3));
                    float slope = 0.62f + 0.25f * Noise.Hash(twig, 9);
                    Needles(map, snow, size, new Vector2(0.5f, v), new Vector2(0.5f + side * reach, Mathf.Min(v + reach * slope, 0.985f)), twig);
                }
            }
            Needles(map, snow, size, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.985f), 999);
            // Canto do tronco: opaco e neutro, para a casca usar a cor do vértice.
            for (int y = 0; y < size * 3 / 100 + 1; y++)
                for (int x = size * 45 / 100; x < size * 55 / 100; x++) map[y * size + x] = new Color(0.9f, 0.9f, 0.9f, 1f);
            for (int i = 0; i < map.Length; i++)
            {
                float s = Mathf.Clamp01(snow[i]);
                map[i] = Color.Lerp(map[i], new Color(0.86f, 0.90f, 0.95f, map[i].a), s);
                // Fundo transparente mantém a cor média: evita contorno escuro nos mipmaps.
                if (map[i].a < 0.01f) map[i] = new Color(0.36f, 0.42f, 0.42f, 0f);
            }
            return map;
        }

        static void Needles(Color[] map, float[] snow, int size, Vector2 a, Vector2 b, int seed)
        {
            Vector2 d = b - a;
            float length = d.magnitude;
            Vector2 dir = d * (1f / Mathf.Max(length, 1e-4f)), side = new Vector2(dir.y, -dir.x);
            int count = (int)(length * size * 0.75f);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                Vector2 o = a + d * t;
                float reach = 0.052f * (1f - 0.55f * t) * (0.7f + 0.5f * Noise.Hash(seed, i));
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 e = o + side * (s * reach) + dir * (reach * 0.95f);
                    Color c = Color.Lerp(new Color(0.045f, 0.095f, 0.065f, 1f), new Color(0.13f, 0.21f, 0.13f, 1f), Noise.Hash(seed + 7, i * 3 + s));
                    // A neve se acumula em montinhos sobre o ramo.
                    float load = Noise.SmoothStep(-0.25f, 0.35f, Noise.Smooth(o.x * 13f + 3f, o.y * 13f)) * 0.95f;
                    Line(map, snow, size, o, e, c, load);
                }
            }
        }

        static void Line(Color[] map, float[] snow, int size, Vector2 a, Vector2 b, Color c, float load)
        {
            int steps = Mathf.CeilToInt((b - a).magnitude * size * 1.4f) + 1;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector2 p = a + (b - a) * t;
                int x = (int)(p.x * size), y = (int)(p.y * size);
                if (x < 1 || y < 0 || x >= size - 1 || y >= size - 1) continue;
                int k = y * size + x;
                map[k] = c;
                map[k + 1] = new Color(c.r, c.g, c.b, 1f);
                snow[k] = Mathf.Max(snow[k], load * (1.15f - t));
                snow[k + 1] = Mathf.Max(snow[k + 1], load * (1.05f - t));
            }
        }

        /// <summary>Punhado de folhas em cinza: a cor vem do vértice, então serve para qualquer árvore.</summary>
        public static Color[] Leaves(int size)
        {
            Color[] map = new Color[size * size];
            for (int i = 0; i < map.Length; i++) map[i] = new Color(0.62f, 0.62f, 0.62f, 0f);
            const int count = 230;
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.39996f, r = 0.44f * Mathf.Sqrt((i + 0.5f) / count) * (0.75f + 0.35f * Noise.Hash(i, 71));
                float cx = 0.5f + Mathf.Sin(a) * r, cy = 0.5f + Mathf.Cos(a) * r, turn = a + 1.2f * (Noise.Hash(i, 72) - 0.5f);
                float length = 0.050f + 0.022f * Noise.Hash(i, 73), width = length * 0.46f, tone = 0.42f + 0.52f * Noise.Hash(i, 74);
                float s = Mathf.Sin(turn), c = Mathf.Cos(turn);
                int reach = Mathf.CeilToInt(length * size), px = (int)(cx * size), py = (int)(cy * size);
                for (int y = Mathf.Max(0, py - reach); y <= Mathf.Min(size - 1, py + reach); y++)
                    for (int x = Mathf.Max(0, px - reach); x <= Mathf.Min(size - 1, px + reach); x++)
                    {
                        float dx = (x + 0.5f) / size - cx, dy = (y + 0.5f) / size - cy;
                        float u = (dx * s + dy * c) / length, v = (dx * c - dy * s) / width;
                        if (u * u + Mathf.Abs(v) > 1f) continue;
                        float k = tone * (Mathf.Abs(v) < 0.10f ? 0.80f : v > 0f ? 1.08f : 0.94f);
                        map[y * size + x] = new Color(k, k, k, 1f);
                    }
            }
            // Canto do tronco: opaco e neutro.
            for (int y = 0; y < size * 3 / 100 + 1; y++)
                for (int x = size * 45 / 100; x < size * 55 / 100; x++) map[y * size + x] = new Color(0.9f, 0.9f, 0.9f, 1f);
            return map;
        }

        /// <summary>Lâminas de capim em pé, em cinza; a cor vem do vértice.</summary>
        public static Color[] Grass(int size)
        {
            Color[] map = new Color[size * size];
            for (int i = 0; i < map.Length; i++) map[i] = new Color(0.62f, 0.62f, 0.62f, 0f);
            const int blades = 74;
            for (int i = 0; i < blades; i++)
            {
                float h = Noise.Hash(i, 91), foot = 0.06f + 0.88f * (i + 0.6f * Noise.Hash(i, 92)) / blades, tall = 0.50f + 0.48f * Noise.Hash(i, 93), bend = (Noise.Hash(i, 94) - 0.5f) * 0.42f, half = 0.0075f + 0.0065f * h, tone = 0.45f + 0.45f * Noise.Hash(i, 95);
                for (int y = 0; y < (int)(tall * size); y++)
                {
                    float t = y / (tall * size), cx = foot + bend * t * t, w = Mathf.Max(half * (1f - t * t), 0.6f / size);
                    for (int x = Mathf.Max(0, (int)((cx - w) * size)); x <= Mathf.Min(size - 1, (int)((cx + w) * size)); x++)
                    {
                        float k = tone * (0.72f + 0.34f * t) * ((x + 0.5f) / size < cx ? 0.92f : 1.06f);
                        map[y * size + x] = new Color(k, k, k, 1f);
                    }
                }
            }
            return map;
        }

        /// <summary>Nuvem macia e irregular de neve em pó (forma no alfa).</summary>
        public static Color[] Puff(int size)
        {
            Color[] map = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v) + 0.32f * Noise.Fbm(u * 2.2f + 5f, v * 2.2f, 4);
                    float a = 1f - Noise.SmoothStep(0.10f, 0.86f, r);
                    a *= 0.72f + 0.45f * Noise.Fbm(u * 5f, v * 5f + 9f, 4);
                    a *= 1f - Noise.SmoothStep(0.80f, 0.99f, Mathf.Sqrt(u * u + v * v));
                    map[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }
            return map;
        }

        /// <summary>Floco: ponto macio com núcleo claro.</summary>
        public static Color[] Flake(int size)
        {
            Color[] map = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    map[y * size + x] = new Color(1f, 1f, 1f, 1f - Noise.SmoothStep(0.25f, 0.95f, Mathf.Sqrt(u * u + v * v)));
                }
            }
            return map;
        }

        delegate float Extra(int x, int y);

        static Color[] Pack(float[] h, int size, float strength, Extra extra)
        {
            Color[] map = new Color[size * size];
            float scale = strength * size / 512f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = h[y * size + (x + 1) % size] - h[y * size + (x + size - 1) % size];
                    float dy = h[(y + 1) % size * size + x] - h[(y + size - 1) % size * size + x];
                    map[y * size + x] = Encode(-dx * scale, -dy * scale, h[y * size + x] * 0.9f + 0.5f, extra(x, y));
                }
            }
            return map;
        }

        static Color Encode(float nx, float ny, float height, float extra)
        {
            float l = Mathf.Sqrt(nx * nx + ny * ny + 1f);
            return new Color(nx / l * 0.5f + 0.5f, ny / l * 0.5f + 0.5f, Mathf.Clamp01(height), Mathf.Clamp01(extra));
        }
    }
}
