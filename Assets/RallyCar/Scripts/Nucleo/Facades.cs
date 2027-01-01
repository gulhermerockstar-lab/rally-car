using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// O que dá volume às fachadas da cidade (sacadas, brises, pilastras, lojas com nome, telhados com caixa d'água) e as casas do campo.
    /// As janelas são calculadas no material Predio; aqui as peças se alinham com a mesma grade de 2,6 m por 3,2 m.
    /// </summary>
    public static partial class Props
    {
        const float Floor = 3.2f;
        static readonly string[] Shops = { "PADARIA", "FARMACIA", "MERCADO", "CAFE", "LIVRARIA", "PIZZARIA", "BARBEARIA", "OTICA", "FLORES", "CALCADOS", "LANCHES", "PAPELARIA", "BAZAR", "MOVEIS", "PET SHOP", "SORVETES" };
        static readonly Color[] Awnings = { C(0.42f, 0.07f, 0.05f), C(0.08f, 0.20f, 0.30f), C(0.10f, 0.24f, 0.14f), C(0.50f, 0.36f, 0.12f), C(0.16f, 0.16f, 0.18f) };
        static readonly Dictionary<string, MeshBuilder> words = new Dictionary<string, MeshBuilder>();

        static Color Dim(Color c, float k) { return C(c.r * k, c.g * k, c.b * k); }

        /// <summary>O mesmo sorteio que o material faz com a cor do prédio: abaixo de 0,34 janelas altas, acima de 0,72 janelas em fita.</summary>
        static float Style(Color c)
        {
            float r = Mathf.Round(c.r * 255f), g = Mathf.Round(c.g * 255f), b = Mathf.Round(c.b * 255f), x = (r + b * 3f) * 0.1031f, y = (g + b * 3f) * 0.1030f;
            x -= Mathf.Floor(x); y -= Mathf.Floor(y);
            float d = x * (y + 33.33f) + y * (x + 33.33f);
            x += d; y += d;
            float k = (x + y) * x;
            return k - Mathf.Floor(k);
        }

        /// <summary>Um nome pronto para colar na parede, com 1 unidade de altura e poucos vértices.</summary>
        static MeshBuilder Word(string text, Color ink)
        {
            MeshBuilder m;
            string key = text + ink.r + ink.b;
            if (words.TryGetValue(key, out m)) return m;
            m = new MeshBuilder { Uv = Plain };
            StrokeText.Write(m, text, (x, y) => V(-x, y, 0f), 0.1f, ink, 1.9f, 3);
            return words[key] = m.Smoothed(5f);
        }

        /// <summary>Marquises, frisos, sacadas, caixas d'água, ar-condicionado e antenas dos prédios de um ladrilho; só aparecem de perto.</summary>
        public static MeshBuilder Trim(WorldTiles w, WorldTiles.Tile tile)
        {
            MeshBuilder m = null;
            foreach (WorldTiles.Building b in tile.Buildings)
            {
                if (b.House) continue;
                if (m == null) m = new MeshBuilder();
                m.Uv = Plain;
                Trim(m, w, b);
            }
            return m;
        }

        static void Trim(MeshBuilder m, WorldTiles w, WorldTiles.Building b)
        {
            int s = b.Seed;
            WorldTiles.Building crown = b;
            if (b.Step) { WorldTiles.Building under; WorldTiles.Volumes(b, out under, out crown); b = under; }
            Vector3 lo = b.Center - b.Size * 0.5f, hi = b.Center + b.Size * 0.5f;
            // Pedra e reboco dos detalhes: mais claros que a tinta da parede.
            Color stone = Color.Lerp(b.Color, C(0.74f, 0.72f, 0.68f), 0.55f);
            float style = Style(b.Color);
            Band(m, b.Center, b.Size, lo.y + 3.50f, 0.22f, 0.16f, stone);
            Cornice(m, b, stone, style);
            for (int side = 0; side < 4; side++)
            {
                float a = side * Mathf.PI * 0.5f;
                Vector3 o = V(Mathf.Sin(a), 0f, Mathf.Cos(a)), u = V(o.z, 0f, -o.x);
                float deep = side % 2 == 0 ? b.Size.z * 0.5f : b.Size.x * 0.5f, wide = side % 2 == 0 ? b.Size.x : b.Size.z;
                Vector3 face = V(b.Center.x, lo.y, b.Center.z) + o * deep, test = face + o * 6f;
                bool front = w.Track.CityDistance(test.x, test.z) < 0f && !w.Track.OnBlock(test.x, test.z);
                if (front)
                {
                    Facade(m, face, o, u, wide, b.Size.y, s + side, style, stone);
                    if (H(s + side, 530) < 0.72f) Shop(m, face, o, u, wide, s + side);
                }
                // Ar-condicionado pendurado nas paredes de trás e de lado, com grade e suporte.
                if (!front || H(s + side, 533) < 0.35f)
                    for (int k = 0; k < 2; k++)
                    {
                        float y = lo.y + 0.62f + Floor * ((front ? 2 : 1) + (int)(H(s * 5 + side * 7 + k, 534) * Mathf.Max(1f, b.Size.y / Floor - 2.5f)));
                        if (y > hi.y - 2f) continue;
                        Vector3 p = V(face.x, y, face.z) + u * Mathf.Clamp((int)((H(s * 5 + side * 7 + k, 535) - 0.5f) * wide / 2.6f) * 2.6f + 0.4f, 0.8f - wide * 0.5f, wide * 0.5f - 0.8f), g = p + o * 0.435f;
                        Slab(m, p + o * 0.28f, V(0.80f, 0.54f, 0.30f), u, Vector3.up, o, C(0.66f, 0.66f, 0.63f));
                        Pane(m, g - u * 0.34f - V(0f, 0.22f, 0f), g - u * 0.34f + V(0f, 0.22f, 0f), g + u * 0.12f + V(0f, 0.22f, 0f), g + u * 0.12f - V(0f, 0.22f, 0f), o, C(0.16f, 0.16f, 0.17f));
                        Slab(m, p + o * 0.22f - V(0f, 0.30f, 0f), V(0.70f, 0.05f, 0.44f), u, Vector3.up, o, Dark);
                    }
                // Cano de chuva no canto.
                if (!front) Slab(m, V(face.x, b.Center.y, face.z) + u * (wide * 0.5f - 0.35f) + o * 0.06f, V(0.11f, b.Size.y - 0.5f, 0.11f), u, Vector3.up, o, Dim(stone, 0.8f), false);
            }
            if (b.Step)
            {
                Cornice(m, crown, stone, style);
                float from = b.Center.y + b.Size.y * 0.5f, low = crown.Center.y - crown.Size.y * 0.5f;
                for (int side = 0; side < 4; side++)
                {
                    float a = side * Mathf.PI * 0.5f;
                    Vector3 o = V(Mathf.Sin(a), 0f, Mathf.Cos(a)), u = V(o.z, 0f, -o.x), test = b.Center + Vector3.Scale(o, b.Size) * 0.5f + o * 6f;
                    if (w.Track.CityDistance(test.x, test.z) >= 0f || w.Track.OnBlock(test.x, test.z)) continue;
                    Vector3 face = V(crown.Center.x, low, crown.Center.z) + o * ((side % 2 == 0 ? crown.Size.z : crown.Size.x) * 0.5f);
                    Facade(m, face, o, u, side % 2 == 0 ? crown.Size.x : crown.Size.z, crown.Size.y, s + side, style, stone);
                }
                // Plantas no terraço da base.
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = V(Mathf.Lerp(lo.x + 1.2f, hi.x - 1.2f, H(s + k, 551)), from - 0.7f, k % 2 == 0 ? lo.z + 0.9f : hi.z - 0.9f);
                    Lathe(m, p, 7, C(0.45f, 0.27f, 0.18f), 0f, 0.24f, 0.5f, 0.32f);
                    Lathe(m, p, 7, C(0.13f, 0.22f, 0.07f), 0.42f, 0.22f, 0.85f, 0.46f, 1.25f, 0.34f, 1.5f, 0.10f);
                }
            }
            Roof(m, crown, s);
        }

        /// <summary>O alto do prédio: cornija em dois degraus nos antigos, chapa fina nos modernos.</summary>
        static void Cornice(MeshBuilder m, WorldTiles.Building b, Color stone, float style)
        {
            float y = b.Center.y + b.Size.y * 0.5f;
            if (style > 0.72f) { Band(m, b.Center, b.Size, y - 0.05f, 0.14f, 0.10f, Dark); return; }
            Band(m, b.Center, b.Size, y - 0.10f, 0.20f, 0.34f, stone);
            Band(m, b.Center, b.Size, y - 0.32f, 0.24f, 0.18f, Dim(stone, 0.92f));
        }

        /// <summary>Volume de uma fachada que dá para a rua: brises e montantes, pilastras ou sacadas, conforme o jeito do prédio.</summary>
        static void Facade(MeshBuilder m, Vector3 face, Vector3 o, Vector3 u, float wide, float tall, int seed, float style, Color stone)
        {
            int columns = Mathf.Max(1, Mathf.RoundToInt(wide / 2.6f)), floors = Mathf.RoundToInt((tall - 0.9f) / Floor);
            float cell = wide / columns;
            if (style > 0.72f)
            {
                // Lâmina de sombra em cada andar e montantes finos de alumínio de alto a baixo.
                for (int f = 1; f < floors; f++) Slab(m, face + V(0f, f * Floor + 2.62f, 0f) + o * 0.24f, V(wide - 0.5f, 0.09f, 0.48f), u, Vector3.up, o, stone);
                for (int k = 0; k <= columns; k += 2) Slab(m, face + V(0f, (Floor + tall) * 0.5f, 0f) + u * ((k - columns * 0.5f) * cell * 0.985f) + o * 0.09f, V(0.12f, tall - Floor - 0.3f, 0.18f), u, Vector3.up, o, C(0.16f, 0.17f, 0.18f), false);
                return;
            }
            bool balconies = floors > 2 && H(seed, 560) < (style < 0.34f ? 0.55f : 0.75f);
            if (!balconies || style < 0.34f)
                // Pilastras entre as janelas, com capitel embaixo da cornija.
                for (int k = 0; k <= columns; k += balconies ? columns : 2)
                {
                    float x = (k - columns * 0.5f) * cell;
                    if (k == 0) x += 0.24f; else if (k == columns) x -= 0.24f;
                    Slab(m, face + V(0f, (Floor + 0.4f + tall - 0.5f) * 0.5f, 0f) + u * x + o * 0.07f, V(0.46f, tall - Floor - 0.9f, 0.14f), u, Vector3.up, o, stone, false);
                    Slab(m, face + V(0f, tall - 0.62f, 0f) + u * x + o * 0.10f, V(0.60f, 0.22f, 0.20f), u, Vector3.up, o, stone);
                }
            if (!balconies) return;
            // Sacadas: duas colunas nos prédios baixos e uma, no meio, nos altos; cada uma cobre duas janelas.
            int kind = (int)(H(seed, 561) * 2.99f), stacks = columns >= 6 && floors <= 7 ? 2 : 1, span = columns >= 4 ? 2 : 1;
            float length = span * cell - 0.35f;
            for (int n = 0; n < stacks; n++)
            {
                int first = stacks == 2 ? (n == 0 ? 1 : columns - 1 - span) : (columns - span) / 2;
                float x = (first + span * 0.5f - columns * 0.5f) * cell;
                for (int f = 1; f < floors; f++) Balcony(m, face + V(0f, f * Floor, 0f) + u * x, o, u, length, kind, stone, f > 4, seed + n * 31 + f);
            }
        }

        /// <param name="plain">Andar alto, que ninguém vê de perto: sem o lado de dentro nem plantas.</param>
        static void Balcony(MeshBuilder m, Vector3 p, Vector3 o, Vector3 u, float length, int kind, Color stone, bool plain, int seed)
        {
            const float depth = 1.05f, rail = 1.0f;
            Slab(m, p + V(0f, 0.06f, 0f) + o * (depth * 0.5f), V(length, 0.16f, depth), u, Vector3.up, o, stone);
            Vector3 front = p + o * (depth - 0.05f), e = u * (length * 0.5f - 0.05f), low = V(0f, 0.14f, 0f), high = V(0f, rail, 0f);
            if (kind == 0)
            {
                // Mureta de alvenaria com pingadeira.
                Vector3 f = front + o * 0.05f, i = front - o * 0.06f;
                Pane(m, f - e + low, f - e + high, f + e + high, f + e + low, o, stone);
                if (!plain) Pane(m, i - e + low, i - e + high, i + e + high, i + e + low, o * -1f, Dim(stone, 0.8f));
                for (int s = -1; s <= 1; s += 2) Pane(m, p + e * (s * 1.02f) + low, p + e * (s * 1.02f) + high, f + e * (s * 1.02f) + high, f + e * (s * 1.02f) + low, u * s, stone);
                Slab(m, front + high, V(length + 0.06f, 0.06f, 0.18f), u, Vector3.up, o, C(0.62f, 0.61f, 0.58f));
            }
            else
            {
                // Vidro fumê (1) ou grade de ferro (2), com corrimão.
                Color c = kind == 1 ? C(0.09f, 0.14f, 0.14f) : Black;
                m.Uv = kind == 1 ? Gloss(1f) : Plain;
                for (int k = 0; k < (kind == 1 ? 1 : plain ? 3 : 4); k++)
                {
                    Vector3 y0 = kind == 1 ? low : V(0f, 0.20f + k * 0.20f, 0f), y1 = kind == 1 ? high : V(0f, 0.235f + k * 0.20f, 0f);
                    Pane(m, front - e + y0, front - e + y1, front + e + y1, front + e + y0, o, c);
                    for (int s = -1; s <= 1 && (!plain || kind == 1 || k == 0); s += 2) Pane(m, p + e * s + y0, p + e * s + y1, front + e * s + y1, front + e * s + y0, u * s, c);
                }
                m.Uv = Plain;
                Slab(m, front + high, V(length, 0.05f, 0.07f), u, Vector3.up, o, kind == 1 ? Steel : Black, !plain);
                if (kind == 2 && !plain)
                    for (int k = 0; k <= 6; k++) { Vector3 q = front + e * (k / 3f - 1f), t = u * 0.015f; Pane(m, q - t + low, q - t + high, q + t + high, q + t + low, o, c); }
            }
            if (plain || H(seed, 562) > 0.45f) return;
            // Planta à vista por cima do corrimão.
            Lathe(m, p + o * 0.72f + u * ((H(seed, 563) - 0.5f) * (length - 0.9f)), 6, Color.Lerp(C(0.12f, 0.20f, 0.06f), C(0.24f, 0.33f, 0.11f), H(seed, 564)), 0.45f, 0.10f, 0.85f, 0.30f, 1.25f, 0.24f, 1.5f, 0.05f);
        }

        /// <summary>Loja: toldo listrado ou marquise reta, letreiro com nome e placa de lado para a rua.</summary>
        static void Shop(MeshBuilder m, Vector3 face, Vector3 o, Vector3 u, float wide, int seed)
        {
            Color c = Awnings[(int)(H(seed, 531) * 4.99f)], dark = Dim(c, 0.5f), cream = C(0.80f, 0.77f, 0.70f);
            float half = wide * (0.26f + 0.14f * H(seed, 532));
            string name = Shops[(int)(H(seed, 536) * (Shops.Length - 0.01f))];
            if (H(seed, 537) < 0.62f)
            {
                // Toldo: gomos de duas cores com a barra em ondas.
                int parts = Mathf.Max(4, Mathf.RoundToInt(half * 2f / 0.9f));
                Vector3 top = face + V(0f, 3.25f, 0f) + o * 0.03f, low = face + V(0f, 2.66f, 0f) + o * 1.35f, thin = V(0f, -0.03f, 0f), hem = V(0f, -0.14f, 0f), dip = V(0f, -0.27f, 0f);
                for (int k = 0; k < parts; k++)
                {
                    Vector3 a = u * (half * (k * 2f / parts - 1f)), b = u * (half * ((k + 1) * 2f / parts - 1f)), mid = (a + b) * 0.5f;
                    Color tone = k % 2 == 0 ? c : cream;
                    Pane(m, top + a, top + b, low + b, low + a, Vector3.up * 1.3f + o, tone);
                    Pane(m, low + a, low + b, low + b + hem, low + mid + dip, o, tone);
                    Pane(m, low + a, low + a, low + mid + dip, low + a + hem, o, tone);
                }
                Pane(m, top - u * half + thin, top + u * half + thin, low + u * half + thin, low - u * half + thin, Vector3.down - o, dark);
                for (int s = -1; s <= 1; s += 2) { Vector3 e = u * (half * s); Pane(m, top + e, low + e, low + e + hem, low + e + hem, u * s, c); }
            }
            else
            {
                // Marquise de concreto com luzes embutidas embaixo.
                Slab(m, face + V(0f, 3.18f, 0f) + o * 0.75f, V(half * 2.1f, 0.20f, 1.5f), u, Vector3.up, o, C(0.56f, 0.55f, 0.53f));
                Slab(m, face + V(0f, 3.18f, 0f) + o * 1.52f, V(half * 2.1f, 0.26f, 0.05f), u, Vector3.up, o, c);
                m.Uv = NightGlow(2.2f);
                for (int k = -1; k <= 1; k++) { Vector3 q = face + V(0f, 3.07f, 0f) + o * 0.8f + u * (k * half * 0.62f), x = u * 0.3f, z = o * 0.1f; Pane(m, q - x - z, q - x + z, q + x + z, q + x - z, Vector3.down, C(1f, 0.90f, 0.72f)); }
                m.Uv = Plain;
            }
            // Letreiro: caixa acesa à noite com o nome em letras escuras, ou letras claras sobre fundo colorido.
            bool bright = H(seed, 538) < 0.5f;
            float size = Mathf.Min(0.46f, half * 1.9f / (name.Length * 0.86f)), y = 3.86f, length = name.Length * 0.86f * size + 0.5f;
            m.Uv = NightGlow(bright ? 0.9f : 0.35f);
            Slab(m, face + V(0f, y, 0f) + o * 0.10f, V(length, size + 0.26f, 0.16f), u, Vector3.up, o, bright ? Color.Lerp(c, cream, 0.82f) : c);
            m.Uv = Plain;
            int from = m.Vertices.Count;
            m.Append(Word(name, bright ? dark : White), face + V(0f, y, 0f) + o * 0.19f, Mathf.Atan2(o.x, o.z), Vector3.one * size, 1f);
            if (!bright) for (int i = from; i < m.Uvs.Count; i++) m.Uvs[i] = NightGlow(1.6f);
            if (H(seed, 539) > 0.45f) return;
            // Placa redonda de lado, para quem vem pela calçada.
            Vector3 p = face + V(0f, 4.55f, 0f) + o * 0.72f + u * (half * 0.95f);
            Slab(m, p + V(0f, 0.37f, 0f) - o * 0.22f, V(0.04f, 0.04f, 1.0f), u, Vector3.up, o, Black);
            m.Uv = NightGlow(0.8f);
            Color plate = bright ? c : cream;
            for (int s = -1; s <= 1; s += 2)
            {
                int mid = m.Vertex(p + u * (s * 0.05f), u * s, m.Uv, plate);
                for (int k = 0; k < 12; k++) { float a = k * Mathf.PI / 6f; m.Vertex(p + u * (s * 0.05f) + o * (Mathf.Cos(a) * 0.34f) + V(0f, Mathf.Sin(a) * 0.34f, 0f), u * s, m.Uv, plate); }
                for (int k = 0; k < 12; k++) Link(m, mid, mid + 1 + k, mid + 1 + (k + 1) % 12);
            }
            m.Uv = Plain;
        }

        /// <summary>Telhado: máquinas de ar com ventilador, caixa d'água, placas solares, parabólica e antena.</summary>
        static void Roof(MeshBuilder m, WorldTiles.Building b, int s)
        {
            float roof = b.Center.y + b.Size.y * 0.5f - 0.7f;
            Vector3 x = Vector3.right, y = Vector3.up, z = Vector3.forward;
            System.Func<int, float, Vector3> spot = (salt, edge) => V(b.Center.x + (H(s, salt) - 0.5f) * (b.Size.x - edge), roof, b.Center.z + (H(s, salt + 1) - 0.5f) * (b.Size.z - edge));
            for (int k = 0; k < 2; k++)
            {
                Vector3 p = V(b.Center.x + (H(s + k, 540) - 0.5f) * (b.Size.x - 4f), roof, b.Center.z + (H(s + k, 541) - 0.5f) * (b.Size.z - 4f));
                Slab(m, p + V(0f, 0.62f, 0f), V(1.5f, 1.0f, 0.9f), x, y, z, C(0.58f, 0.59f, 0.60f), false);
                Pane(m, p + V(-0.75f, 0.12f, -0.45f), p + V(-0.75f, 1.12f, -0.45f), p + V(0.75f, 1.12f, -0.45f), p + V(0.75f, 0.12f, -0.45f), Vector3.back, C(0.30f, 0.31f, 0.32f));
                Lathe(m, p, 10, Dark, 1.10f, 0.38f, 1.20f, 0.38f);
            }
            if (H(s, 542) < 0.55f)
            {
                // Caixa d'água de fibra azul, ou de concreto, sobre uma base.
                Vector3 p = spot(543, 5f);
                Color c = H(s, 545) < 0.6f ? C(0.10f, 0.30f, 0.52f) : C(0.56f, 0.55f, 0.52f);
                Slab(m, p + V(0f, 0.45f, 0f), V(2.3f, 0.9f, 2.3f), x, y, z, C(0.50f, 0.49f, 0.47f), false);
                Pane(m, p + V(-1.15f, 0f, -1.15f), p + V(-1.15f, 0.9f, -1.15f), p + V(1.15f, 0.9f, -1.15f), p + V(1.15f, 0f, -1.15f), Vector3.back, C(0.50f, 0.49f, 0.47f));
                Lathe(m, p + V(0f, 0.9f, 0f), 14, c, 0f, 0.92f, 1.25f, 1.12f);
                Lathe(m, p + V(0f, 0.9f, 0f), 14, Dim(c, 0.85f), 1.22f, 1.18f, 1.32f, 1.18f, 1.52f, 0.70f, 1.58f, 0.24f);
            }
            if (H(s, 546) < 0.4f)
            {
                Vector3 p = spot(547, 4f);
                Rod(m, p, p + V(0f, 5.5f, 0f), 0.05f, 0.03f, 5, Zinc);
                for (int k = 0; k < 4; k++) m.Box(p + V(0f, 3.4f + k * 0.55f, 0f), V(1.3f - 0.22f * k, 0.03f, 0.03f), Zinc);
                if (b.Size.y > 26f) { m.Uv = NightGlow(4f); m.Box(p + V(0f, 5.55f, 0f), V(0.16f, 0.16f, 0.16f), C(1f, 0.08f, 0.05f)); m.Uv = Plain; }
            }
            else if (H(s, 549) < 0.5f)
            {
                // Duas fileiras de placas solares.
                Vector3 p = spot(550, 7f), n = V(0f, 1f, -0.55f);
                for (int k = 0; k < 2; k++)
                {
                    Vector3 q = p + V(0f, 0.25f, (k - 0.5f) * 2.1f), low = V(0f, 0f, -0.75f), high = V(0f, 0.75f, 0.6f), w = V(2.4f, 0f, 0f), d = V(0f, -0.02f, 0f), up = V(0f, 0.012f, 0f);
                    m.Uv = Gloss(0.9f);
                    Pane(m, q + low - w, q + low + w, q + high + w, q + high - w, n, C(0.03f, 0.05f, 0.11f));
                    m.Uv = Plain;
                    Pane(m, q + low - w + d, q + low + w + d, q + high + w + d, q + high - w + d, n * -1f, Steel);
                    for (int j = -1; j <= 1; j++) Slab(m, q + V(j * 2.2f, 0.20f, 0.55f), V(0.06f, 0.95f, 0.06f), x, y, z, Steel, false);
                    for (int j = -2; j <= 2; j++) { Vector3 e = V(j * 0.8f - 0.02f, 0f, 0f), f = V(j * 0.8f + 0.02f, 0f, 0f); Pane(m, q + low + e + up, q + low + f + up, q + high + f + up, q + high + e + up, n, C(0.45f, 0.47f, 0.5f)); }
                }
            }
            else
            {
                // Parabólica: prato, haste e pé.
                Vector3 p = spot(552, 4f) + V(0f, 0.85f, 0f), d = V(0.45f, 0.75f, 0.49f).normalized, e0 = Vector3.Cross(d, Vector3.up).normalized, e1 = Vector3.Cross(d, e0);
                Rod(m, p - V(0f, 0.85f, 0f), p, 0.05f, 0.05f, 5, Zinc);
                for (int k = 0; k < 2; k++)
                {
                    int a = m.Vertices.Count;
                    Color c = C(0.62f, 0.62f, 0.60f);
                    for (int j = 0; j < 12; j++) { float q = j * Mathf.PI / 6f; Vector3 e = e0 * Mathf.Cos(q) + e1 * Mathf.Sin(q); m.Vertex(p + d * 0.28f + e * 0.85f, k == 0 ? (d - e * 0.6f).normalized : (e * 0.6f - d).normalized, m.Uv, c); }
                    int mid = m.Vertex(p, k == 0 ? d : d * -1f, m.Uv, c);
                    for (int j = 0; j < 12; j++) Link(m, mid, a + j, a + (j + 1) % 12);
                }
                Rod(m, p, p + d * 0.75f, 0.02f, 0.05f, 5, Dark, true);
            }
        }

        /// <summary>Um friso em volta do prédio inteiro.</summary>
        static void Band(MeshBuilder m, Vector3 center, Vector3 size, float y, float tall, float out1, Color c)
        {
            for (int side = 0; side < 4; side++)
            {
                float a = side * Mathf.PI * 0.5f, deep = (side % 2 == 0 ? size.z : size.x) * 0.5f, wide = (side % 2 == 0 ? size.x : size.z) * 0.5f;
                Vector3 o = V(Mathf.Sin(a), 0f, Mathf.Cos(a)), u = V(o.z, 0f, -o.x), p = V(center.x, y, center.z) + o * deep, e = u * (wide + out1), up = V(0f, tall * 0.5f, 0f), far = o * out1;
                Pane(m, p + far - e - up, p + far - e + up, p + far + e + up, p + far + e - up, o, c);
                Pane(m, p - u * wide + up, p + far - e + up, p + far + e + up, p + u * wide + up, Vector3.up, c);
                Pane(m, p - u * wide - up, p + far - e - up, p + far + e - up, p + u * wide - up, Vector3.down, c);
            }
        }

        // ------------------------------------------------------------ casas
        /// <summary>
        /// Casa de campo: alicerce de pedra, paredes com as janelas do material dos prédios (com cômodo atrás do vidro e luz à noite),
        /// telhado de telhas com beiral, cobertura sobre a porta, venezianas, calha e chaminé.
        /// </summary>
        public static void House(WorldTiles w, MeshBuilder m, WorldTiles.Building b)
        {
            Theme theme = w.SheetAt(b.Center.x, b.Center.z).Theme;
            bool snowy = theme == Theme.Snow && w.Map.Explore, rustic = theme == Theme.Snow || theme == Theme.Autumn;
            bool alongX = b.Size.x > b.Size.z, hip = !rustic && H(b.Seed, 571) < 0.5f;
            Vector3 u = alongX ? Vector3.right : Vector3.forward, s = alongX ? Vector3.forward : Vector3.left, up = Vector3.up;
            float hu = (alongX ? b.Size.x : b.Size.z) * 0.5f, hs = (alongX ? b.Size.z : b.Size.x) * 0.5f, ground = b.Center.y - 1.3f;
            Vector3 c = V(b.Center.x, ground, b.Center.z);
            Color wall = rustic ? b.Color : Color.Lerp(b.Color, C(0.82f, 0.79f, 0.72f), 0.45f), stone = C(0.40f, 0.38f, 0.35f), trim = rustic ? C(0.20f, 0.13f, 0.08f) : C(0.74f, 0.73f, 0.69f), wood = C(0.25f, 0.15f, 0.09f),
                  tile = snowy ? C(0.90f, 0.92f, 0.95f) : theme == Theme.Autumn ? C(0.24f, 0.16f, 0.13f) : theme == Theme.Coast ? C(0.20f, 0.33f, 0.44f) : C(0.50f, 0.24f, 0.14f);
            // Janela em fita não combina com casa: muda a cor em um fio até o sorteio dar outra.
            for (int k = 0; k < 24 && Style(wall) > 0.72f; k++) wall.b -= 1f / 255f;
            bool slim = Style(wall) < 0.34f;

            // Alicerce até bem abaixo do chão, por causa do terreno inclinado.
            m.Uv = Plain;
            for (int k = -1; k <= 1; k += 2)
            {
                Slab(m, c + s * (k * (hs + 0.04f)) - up * 0.65f, V(hu * 2f + 0.24f, 1.9f, 0.16f), u, up, s * k, stone, false);
                Slab(m, c + u * (k * (hu + 0.04f)) - up * 0.65f, V(hs * 2f + 0.24f, 1.9f, 0.16f), s, up, u * k, stone, false);
            }
            // Paredes em células de uma janela cada; onde fica a porta, parede lisa.
            float shift = 16f * (b.Seed * 7 % 32);
            Color shutter = rustic ? C(0.30f, 0.10f, 0.07f) : theme == Theme.Coast ? C(0.16f, 0.33f, 0.46f) : C(0.15f, 0.27f, 0.20f);
            for (int side = 0; side < 4; side++)
            {
                bool big = side % 2 == 0;
                float sign = side < 2 ? 1f : -1f, half = big ? hu : hs, deep = big ? hs : hu;
                Vector3 o = (big ? s : u) * sign, a = big ? u : s, face = c + o * deep;
                int cells = big ? 4 : 3, door = big ? 1 + (b.Seed + side / 2) % 2 : -1;
                float cell = half * 2f / cells;
                for (int k = 0; k < cells; k++)
                {
                    Vector3 p = face + a * (-half + k * cell), q = p + a * cell, mid = (p + q) * 0.5f;
                    bool blank = k == door || !big && k != 1;
                    Wall(m, p, q, up * Floor, o, shift + side * 4 + k, blank, wall);
                    m.Uv = Plain;
                    if (k == door) { Door(m, mid, o, a, trim, wood, tile, snowy, b.Seed + side); continue; }
                    if (blank) continue;
                    // Venezianas abertas dos dois lados e peitoril.
                    float open = (slim ? 0.20f : 0.27f) * cell, low = slim ? 0.14f : 0.29f, high = slim ? 0.86f : 0.79f;
                    for (int e = -1; e <= 1; e += 2)
                    {
                        Vector3 t = mid + a * (e * (open + 0.27f)) + up * ((low + high) * 0.5f * Floor) + o * 0.035f, f = t + o * 0.027f, x = a * 0.17f;
                        Slab(m, t, V(0.46f, (high - low) * Floor, 0.05f), a, up, o, shutter);
                        for (int j = -1; j <= 1; j++) { Vector3 y0 = up * (j * 0.42f - 0.15f), y1 = up * (j * 0.42f + 0.15f); Pane(m, f - x + y0, f - x + y1, f + x + y1, f + x + y0, o, Dim(shutter, 0.6f)); }
                    }
                    Slab(m, mid + up * (low * Floor - 0.05f) + o * 0.09f, V(open * 2f + 0.2f, 0.08f, 0.18f), a, up, o, trim);
                }
            }
            // Cantos: toras nas casas rústicas, pilar claro nas outras.
            for (int k = 0; k < 4; k++) m.Box(c + u * ((k % 2 * 2 - 1) * (hu - 0.06f)) + s * ((k / 2 * 2 - 1) * (hs - 0.06f)) + up * (Floor * 0.5f), V(0.26f, Floor, 0.26f), u, up, s, trim);
            Gable(m, c + up * Floor, u, s, hu, hs, hip, wall, trim, tile, snowy);
            // Chaminé no lugar de onde sai a fumaça (WorldTiles.Chimney).
            Vector3 mouth = WorldTiles.Chimney(b), back = mouth - s * 0.36f, e1 = u * 0.36f;
            Color brick = C(0.38f, 0.24f, 0.18f);
            Slab(m, mouth - up * 1.15f, V(0.72f, 2.1f, 0.72f), u, up, s, brick, false);
            Pane(m, back - e1 - up * 2.2f, back - e1 - up * 0.1f, back + e1 - up * 0.1f, back + e1 - up * 2.2f, s * -1f, brick);
            m.Box(mouth - up * 0.08f, V(0.92f, 0.14f, 0.92f), u, up, s, stone); m.Box(mouth + up * 0.02f, V(0.44f, 0.10f, 0.44f), u, up, s, Black);
        }

        /// <summary>Um pano de parede com UV de janela; "blank" cai em um canto da célula onde o material não abre vão.</summary>
        static void Wall(MeshBuilder m, Vector3 p, Vector3 q, Vector3 h, Vector3 o, float cell, bool blank, Color c)
        {
            Color low = new Color(c.r, c.g, c.b, 0.72f);
            Vector2 a = blank ? new Vector2(cell + 0.1f, 1.15f) : new Vector2(cell + 0.001f, 1.001f), b = blank ? a : new Vector2(cell + 0.999f, 1.999f);
            int v = m.Vertex(p, o, a, low);
            m.Vertex(p + h, o, new Vector2(a.x, b.y), c); m.Vertex(q + h, o, b, c); m.Vertex(q, o, new Vector2(b.x, a.y), low);
            Link(m, v, v + 1, v + 2); Link(m, v, v + 2, v + 3);
        }

        /// <summary>Porta almofadada com batente, degraus, arandela e uma cobertura de telhas sobre mãos francesas.</summary>
        static void Door(MeshBuilder m, Vector3 p, Vector3 o, Vector3 a, Color trim, Color wood, Color tile, bool snowy, int seed)
        {
            Vector3 up = Vector3.up;
            Slab(m, p + up * 1.22f + o * 0.05f, V(1.34f, 2.34f, 0.10f), a, up, o, trim, false);
            Slab(m, p + up * 1.17f + o * 0.09f, V(1.02f, 2.12f, 0.06f), a, up, o, wood, false);
            for (int k = 0; k < 4; k++)
            {
                Vector3 q = p + o * 0.122f + up * (k < 2 ? 0.66f : 1.62f) + a * (k % 2 == 0 ? -0.24f : 0.24f), x = a * 0.17f, y = up * (k < 2 ? 0.36f : 0.44f);
                m.Uv = k < 2 ? Plain : Gloss(1f);
                Pane(m, q - x - y, q - x + y, q + x + y, q + x - y, o, k < 2 ? Dim(wood, 0.7f) : C(0.05f, 0.06f, 0.07f));
            }
            m.Uv = Plain;
            m.Box(p + o * 0.15f + up * 1.10f + a * 0.42f, V(0.05f, 0.12f, 0.07f), a, up, o, Yellow);
            Slab(m, p + o * 0.55f - up * 0.66f, V(1.9f, 1.48f, 1.1f), a, up, o, C(0.48f, 0.46f, 0.43f), false);
            Slab(m, p + o * 1.28f - up * 0.80f, V(1.9f, 1.36f, 0.36f), a, up, o, C(0.45f, 0.43f, 0.40f), false);
            Vector3 back = p + up * 2.95f, front = p + up * 2.52f + o * 1.25f, w = a * 1.15f, t = up * 0.09f;
            m.Uv = snowy ? Plain : Tiled;
            Pane(m, back - w, back + w, front + w, front - w, up * 2.9f + o, tile);
            m.Uv = Plain;
            Pane(m, back - w - t, back + w - t, front + w - t, front - w - t, up * -2.9f - o, trim);
            Pane(m, front - w, front + w, front + w - t, front - w - t, o, trim);
            for (int k = -1; k <= 1; k += 2)
            {
                Pane(m, back + w * k, front + w * k, front + w * k - t, back + w * k - t, a * k, trim);
                Rod(m, p + up * 1.95f + a * (k * 0.95f) + o * 0.04f, p + up * 2.46f + a * (k * 0.95f) + o * 1.0f, 0.045f, 0.045f, 4, trim);
            }
            m.Uv = NightGlow(5f);
            m.Box(p + up * 2.02f + a * ((seed % 2 * 2 - 1) * 0.86f) + o * 0.14f, V(0.13f, 0.22f, 0.13f), a, up, o, C(1f, 0.86f, 0.62f));
            m.Uv = Plain;
        }

        /// <summary>Telhado de duas ou quatro águas, com espessura, forro, tabeira, cumeeira e calha. "c" é o centro, na altura do alto da parede.</summary>
        static void Gable(MeshBuilder m, Vector3 c, Vector3 u, Vector3 s, float hu, float hs, bool hip, Color wall, Color trim, Color tile, bool snowy)
        {
            const float over = 0.65f, rise = 2.1f, thick = 0.16f;
            Vector3 up = Vector3.up, t = up * thick;
            // A água passa pela quina da parede; o beiral desce um pouco mais.
            float eu = hu + over, es = hs + over, dip = rise / hs * over, peak = hip ? hu - hs * 0.9f : eu;
            Vector3 top = c + up * (rise + thick), low = c - up * (dip - thick);
            Color edge = Dim(tile, 0.75f);
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 n = up * hs + s * (k * rise), a = low + s * (k * es) - u * eu, b = low + s * (k * es) + u * eu;
                m.Uv = snowy ? Plain : Tiled;
                Pane(m, a, top - u * peak, top + u * peak, b, n, tile);
                m.Uv = Plain;
                // Forro do beiral, tabeira e calha com descida.
                Vector3 i = c + s * (k * (hs - 0.05f));
                Pane(m, a - t, b - t, i + u * eu, i - u * eu, n * -1f, trim);
                Pane(m, a, b, b - t, a - t, s * k, edge);
                Slab(m, low + s * (k * (es + 0.06f)) - up * 0.10f, V(eu * 2f, 0.10f, 0.12f), u, up, s * k, trim);
                Slab(m, c + s * (k * (hs + 0.06f)) + u * (hu - 0.3f) - up * (Floor * 0.5f + 0.2f), V(0.09f, Floor - 0.2f, 0.09f), u, up, s * k, trim, false);
                if (hip)
                {
                    Vector3 h = low + u * (k * eu), e = top + u * (k * peak), x = s * es, j = c + u * (k * (hu - 0.05f)) - up * 0.02f, tilt = (up * (eu - peak) + u * (k * (rise + dip))).normalized;
                    m.Uv = snowy ? Plain : Tiled;
                    int v = m.Vertex(h - x, tilt, m.Uv, tile);
                    m.Vertex(e, tilt, m.Uv, tile); m.Vertex(h + x, tilt, m.Uv, tile);
                    Link(m, v, v + 1, v + 2);
                    m.Uv = Plain;
                    Pane(m, h - x, h + x, h + x - t, h - x - t, u * k, edge);
                    Pane(m, h - x - t, h + x - t, j + s * hs, j - s * hs, up * -1f - u * (k * 0.3f), trim);
                    // Espigões: telhas de arremate nas quinas.
                    for (int g = -1; g <= 1; g += 2) Rod(m, h + x * g, e, 0.09f, 0.09f, 5, edge);
                    continue;
                }
                // Oitão: a parede sobe até a cumeeira, com um óculo de ventilação e tábua de arremate.
                Vector3 side = c + u * (k * hu), vent = side + up * (rise * 0.42f) + u * (k * 0.065f), sy = up * 0.28f, sx = s * 0.28f;
                Vector2 blank = new Vector2(0.1f, 1.15f);
                int q = m.Vertex(side - s * hs, u * k, blank, wall);
                m.Vertex(side + up * rise, u * k, blank, wall); m.Vertex(side + s * hs, u * k, blank, wall);
                Link(m, q, q + 1, q + 2);
                Slab(m, side + up * (rise * 0.42f) + u * (k * 0.03f), V(0.74f, 0.74f, 0.06f), s, up, u * k, trim);
                Pane(m, vent - sx - sy, vent - sx + sy, vent + sx + sy, vent + sx - sy, u * k, C(0.06f, 0.06f, 0.07f));
                for (int j = -1; j <= 1; j += 2)
                {
                    Vector3 f = low + s * (j * es) + u * (k * eu), r = top + u * (k * eu), d = up * 0.30f;
                    Pane(m, f, r, r - d, f - d, u * k, trim);
                    Pane(m, c + s * (j * es) - up * dip + u * (k * hu), c + up * rise + u * (k * hu), c + up * rise + u * (k * eu), c + s * (j * es) - up * dip + u * (k * eu), up * -hs - s * (j * rise), Dim(trim, 0.8f));
                }
            }
            Rod(m, top - u * (peak + 0.03f), top + u * (peak + 0.03f), 0.10f, 0.10f, 6, edge, true);
        }
    }
}
