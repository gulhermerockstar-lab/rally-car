using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Árvores e pedras. Cada árvore tem três níveis de detalhe: completa, simples e um cartão cruzado
    /// com a foto dela (feita por TreeCards), que é o que aparece ao longe.
    /// </summary>
    public static class Vegetation
    {
        public const int Variants = 4;
        static readonly Color Bark = new Color(0.30f, 0.22f, 0.17f, 0.7f);

        /// <summary>Altura do modelo antes da escala.</summary>
        public static float HeightOf(TreeKind kind) { return kind == TreeKind.Round ? 8.6f : kind == TreeKind.Dry ? 5.6f : 9.5f; }
        public static float RadiusOf(TreeKind kind) { return kind == TreeKind.Round ? 3.5f : kind == TreeKind.Dry ? 3.4f : 2.9f; }

        /// <summary>Raio da copa a uma altura t de 0 a 1; usado para calcular a sombra.</summary>
        public static float Shape(TreeKind kind, float t)
        {
            if (t < 0f || t > 1f) return 0f;
            if (kind == TreeKind.Round) { float k = (t - 0.62f) / 0.38f; return k * k >= 1f ? 0.22f : Mathf.Max(0.22f, 2.9f * Mathf.Sqrt(1f - k * k)); }
            if (kind == TreeKind.Dry) { float k = (t - 0.80f) / 0.20f; return k * k >= 1f ? 0.16f : Mathf.Max(0.16f, 2.9f * Mathf.Sqrt(1f - k * k)); }
            return t < 0.1f ? 0.2f : 2.1f * Mathf.Pow(1f - t, 0.82f) + 0.15f;
        }

        /// <param name="detail">2 = perto na qualidade Média e Alta, 1 = perto na Baixa, 0 = meia distância.</param>
        public static MeshBuilder Tree(TreeKind kind, int seed, int detail, Color leaf)
        {
            // Alfa zero na ficha do mapa = cores da própria textura (pinheiro com neve).
            Color tint = leaf.a > 0f ? new Color(leaf.r, leaf.g, leaf.b, 1f) : Color.white;
            if (kind == TreeKind.Round) return Crown(seed, detail, tint, false);
            if (kind == TreeKind.Dry) return Crown(seed, detail, tint, true);
            return Pine(seed, detail == 2 ? 10 : detail == 1 ? 7 : 5, detail == 2 ? 7 : detail == 1 ? 5 : 4, detail == 2, tint);
        }

        /// <summary>Dois planos cruzados com a foto da árvore. "cell" é a coluna do atlas.</summary>
        public static void Card(MeshBuilder m, TreeKind kind, Vector3 position, float yaw, Vector3 scale)
        {
            float h = HeightOf(kind) * scale.y, r = RadiusOf(kind) * scale.x, u0 = (int)kind * 0.25f + 0.003f, u1 = u0 + 0.244f;
            for (int k = 0; k < 2; k++)
            {
                float a = yaw + k * Mathf.PI * 0.5f;
                Vector3 side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 n0 = (Vector3.up - side * 0.7f).normalized, n1 = (Vector3.up + side * 0.7f).normalized;
                int v = m.Vertices.Count;
                Color low = new Color(1f, 1f, 1f, 0.55f);
                m.Vertex(position - side * r, n0, new Vector2(u0, 0.004f), low);
                m.Vertex(position - side * r + Vector3.up * h, n0, new Vector2(u0, 0.996f), Color.white);
                m.Vertex(position + side * r, n1, new Vector2(u1, 0.004f), low);
                m.Vertex(position + side * r + Vector3.up * h, n1, new Vector2(u1, 0.996f), Color.white);
                m.Triangles.Add(v); m.Triangles.Add(v + 1); m.Triangles.Add(v + 2);
                m.Triangles.Add(v + 2); m.Triangles.Add(v + 1); m.Triangles.Add(v + 3);
            }
        }

        static void Trunk(MeshBuilder m, Vector3 from, Vector3 to, float r0, float r1, int sides)
        {
            Vector3 axis = (to - from).normalized, u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized, w = Vector3.Cross(axis, u);
            int start = m.Vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                Vector3 d = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                // O UV aponta para o canto opaco da textura.
                m.Vertex(from + d * r0, d, new Vector2(0.5f, 0.012f), Bark);
                m.Vertex(to + d * r1, d, new Vector2(0.5f, 0.02f), Bark);
                if (i == sides) continue;
                int v = start + i * 2;
                m.Triangles.Add(v); m.Triangles.Add(v + 1); m.Triangles.Add(v + 2);
                m.Triangles.Add(v + 2); m.Triangles.Add(v + 1); m.Triangles.Add(v + 3);
            }
        }

        /// <summary>Copa de folhas: cartões espalhados em um elipsoide. "flat" = árvore baixa do sertão, copa em guarda-chuva.</summary>
        static MeshBuilder Crown(int seed, int detail, Color tint, bool flat)
        {
            MeshBuilder m = new MeshBuilder();
            float height = flat ? 5.6f : 8.6f;
            Vector3 fork = new Vector3((Noise.Hash(seed, 3) - 0.5f) * 0.8f, height * (flat ? 0.42f : 0.36f), (Noise.Hash(seed, 4) - 0.5f) * 0.8f);
            Vector3 center = new Vector3(fork.x * 1.2f, height * (flat ? 0.80f : 0.62f), fork.z * 1.2f), size = flat ? new Vector3(2.4f, 0.75f, 2.4f) : new Vector3(2.35f, 2.5f, 2.35f);
            int sides = detail > 0 ? 5 : 3, cards = flat ? (detail == 2 ? 20 : detail == 1 ? 14 : 9) : (detail == 2 ? 30 : detail == 1 ? 20 : 12);
            Trunk(m, Vector3.zero, fork, 0.24f, 0.16f, sides);
            int limbs = detail > 0 ? 4 : flat ? 3 : 1;
            for (int i = 0; i < limbs; i++)
            {
                float a = (i + Noise.Hash(seed + 9, i) * 0.5f) * 2f * Mathf.PI / limbs;
                Trunk(m, fork, center + new Vector3(Mathf.Sin(a) * size.x * 0.6f, flat ? 0f : 0.4f, Mathf.Cos(a) * size.z * 0.6f), 0.12f, 0.03f, sides - 1);
            }
            float big = flat ? 1.30f : 1.55f;
            if (detail == 0) big *= 1.3f; else if (detail == 1) big *= 1.12f;
            for (int i = 0; i < cards; i++)
            {
                // Espiral de Fibonacci: cobre a copa por igual com poucos cartões.
                float t = (i + 0.5f) / cards, y = 1f - 1.75f * t, r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), a = i * 2.39996f + seed;
                Vector3 d = new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
                Vector3 p = center + Vector3.Scale(d, size) * (0.74f + 0.2f * Noise.Hash(seed * 31 + i, 8));
                Vector3 n = (d + Vector3.up * 0.45f).normalized;
                Vector3 facing = (d + new Vector3(Noise.Hash(i, seed + 1) - 0.5f, Noise.Hash(i, seed + 2) - 0.2f, Noise.Hash(i, seed + 3) - 0.5f) * 1.1f).normalized;
                Vector3 x = Vector3.Cross(Mathf.Abs(facing.y) < 0.9f ? Vector3.up : Vector3.right, facing).normalized, z = Vector3.Cross(facing, x);
                float s = big * (0.8f + 0.4f * Noise.Hash(seed + 5, i));
                float ao = 0.45f + 0.55f * Mathf.Clamp01(0.5f + 0.6f * y);
                float shade = 0.82f + 0.36f * Noise.Hash(seed + 12, i);
                Color c = new Color(tint.r * shade, tint.g * shade, tint.b * shade, ao);
                int v = m.Vertices.Count;
                m.Vertex(p - x * s - z * s, n, new Vector2(0.02f, 0.06f), c);
                m.Vertex(p - x * s + z * s, n, new Vector2(0.02f, 0.98f), c);
                m.Vertex(p + x * s - z * s, n, new Vector2(0.98f, 0.06f), c);
                m.Vertex(p + x * s + z * s, n, new Vector2(0.98f, 0.98f), c);
                m.Triangles.Add(v); m.Triangles.Add(v + 1); m.Triangles.Add(v + 2);
                m.Triangles.Add(v + 2); m.Triangles.Add(v + 1); m.Triangles.Add(v + 3);
            }
            return m;
        }

        /// <summary>Pinheiro de ramos recortados: cada ramo é um plano dobrado que cai para os lados.</summary>
        static MeshBuilder Pine(int seed, int whorls, int branches, bool folded, Color tint)
        {
            MeshBuilder m = new MeshBuilder();
            const float height = 9.5f, radius = 2.35f;
            // Tronco: o UV aponta para o canto opaco da textura de ramo.
            const int sides = 5;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                m.Vertex(d * 0.19f, d, new Vector2(0.5f, 0.012f), Bark);
                m.Vertex(d * 0.03f + Vector3.up * height * 0.93f, d, new Vector2(0.5f, 0.02f), Bark);
                if (i == sides) continue;
                int v = i * 2;
                m.Triangles.Add(v); m.Triangles.Add(v + 1); m.Triangles.Add(v + 2);
                m.Triangles.Add(v + 2); m.Triangles.Add(v + 1); m.Triangles.Add(v + 3);
            }
            for (int w = 0; w < whorls; w++)
            {
                float t = (w + 0.15f) / whorls;
                float y = height * (0.13f + 0.87f * t);
                float r = radius * Mathf.Pow(1f - t, 0.82f) + 0.28f;
                for (int b = 0; b < branches; b++)
                {
                    float h0 = Noise.Hash(seed * 101 + w * 13 + b, 5), h1 = Noise.Hash(seed * 77 + b, w + 40);
                    float a = (b + 0.55f * (w % 2) + 0.35f * (h0 - 0.5f)) * 2f * Mathf.PI / branches + seed;
                    float len = r * (0.86f + 0.3f * h1), droop = 0.52f - 0.30f * t + 0.12f * (h0 - 0.5f);
                    Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), side = new Vector3(dir.z, 0f, -dir.x);
                    Vector3 root = Vector3.up * (y + 0.15f * (h1 - 0.5f)), tip = root + dir * len - Vector3.up * (len * droop);
                    float width = len * (folded ? 0.50f : 0.62f) + 0.12f;
                    Vector3 sag = Vector3.up * (folded ? -width * 0.55f : -width * 0.25f);
                    // Normais apontando para fora e para cima deixam a luz macia, como em folhagem de verdade.
                    Vector3 n0 = (dir * 0.45f + Vector3.up).normalized, n1 = (dir + Vector3.up * 0.75f).normalized;
                    Color inner = new Color(tint.r, tint.g, tint.b, 0.42f), outer = tint;
                    int v = m.Vertices.Count;
                    m.Vertex(root - side * width + sag, (n0 - side * 0.5f).normalized, new Vector2(0f, 0.05f), inner);
                    m.Vertex(tip - side * width + sag, (n1 - side * 0.5f).normalized, new Vector2(0f, 1f), outer);
                    m.Vertex(root, n0, new Vector2(0.5f, 0.05f), inner);
                    m.Vertex(tip, n1, new Vector2(0.5f, 1f), outer);
                    m.Vertex(root + side * width + sag, (n0 + side * 0.5f).normalized, new Vector2(1f, 0.05f), inner);
                    m.Vertex(tip + side * width + sag, (n1 + side * 0.5f).normalized, new Vector2(1f, 1f), outer);
                    for (int k = 0; k < 4; k += 2)
                    {
                        m.Triangles.Add(v + k); m.Triangles.Add(v + k + 1); m.Triangles.Add(v + k + 2);
                        m.Triangles.Add(v + k + 2); m.Triangles.Add(v + k + 1); m.Triangles.Add(v + k + 3);
                    }
                }
            }
            return m;
        }

        /// <param name="fine">Pedra completa; a simples serve para o que está longe da estrada.</param>
        public static MeshBuilder Rock(int seed, bool fine)
        {
            int cols = fine ? 11 : 7, rows = fine ? 7 : 5;
            MeshBuilder raw = new MeshBuilder();
            Vector3[] p = new Vector3[(cols + 1) * (rows + 1)];
            for (int r = 0; r <= rows; r++)
            {
                for (int c = 0; c <= cols; c++)
                {
                    float a = (c % cols) * 2f * Mathf.PI / cols, b = Mathf.PI * r / rows;
                    Vector3 d = new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b));
                    // Corta a esfera com planos aleatórios (faces de pedra) e soma ruído.
                    float k = 1f + 0.16f * Noise.Fbm(d.x * 2f + seed * 9f + d.y, d.z * 2f + d.y * 1.3f, 3);
                    for (int f = 0; f < 9; f++)
                    {
                        Vector3 n = new Vector3(Noise.Hash(f, seed) - 0.5f, Noise.Hash(f + 20, seed) - 0.35f, Noise.Hash(f + 40, seed) - 0.5f).normalized;
                        float reach = Vector3.Dot(d, n);
                        if (reach > 0.1f) k = Mathf.Min(k, (0.68f + 0.2f * Noise.Hash(f + 60, seed)) / reach);
                    }
                    p[r * (cols + 1) + c] = d * k;
                }
            }
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int i = r * (cols + 1) + c;
                    Color low = new Color(0.36f, 0.35f, 0.35f, r > rows / 2 ? 0.6f : 1f);
                    raw.Quad(p[i], p[i + 1], p[i + cols + 2], p[i + cols + 1], low);
                }
            }
            return raw.Smoothed(38f);
        }
    }
}
