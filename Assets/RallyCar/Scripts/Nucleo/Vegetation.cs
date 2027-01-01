using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Árvores e pedras. Cada árvore tem três níveis de detalhe: completa, simples e um cartão cruzado
    /// com a foto dela (feita por TreeCards), que é o que aparece ao longe.
    /// </summary>
    public static class Vegetation
    {
        public const int Variants = 4, Shrubs = 2, Tufts = 2;
        static readonly Color Bark = new Color(0.30f, 0.22f, 0.17f, 0.7f), PalmBark = new Color(0.52f, 0.45f, 0.36f, 0.75f);

        // Quadros das texturas de folhagem (Ferramentas/folhagem.py): canto de baixo à esquerda e tamanho.
        // "Folhas" tem três punhados de folhas e uma casca; "Galho", ramo verde, ramo com neve, folha de coqueiro e duas cascas; "Capim", dois tufos.
        static readonly Vector4 Fir = new Vector4(0f, 0f, 0.5f, 0.5f), SnowFir = new Vector4(0.5f, 0f, 0.5f, 0.5f), Frond = new Vector4(0f, 0.5f, 0.5f, 0.5f),
                                OldBark = new Vector4(0.51f, 0.51f, 0.48f, 0.48f), PineBark = new Vector4(0.51f, 0.51f, 0.23f, 0.48f), RingBark = new Vector4(0.76f, 0.51f, 0.23f, 0.48f);
        static Vector4 Clump(int i) { i = (i % 3 + 3) % 3; return new Vector4(i == 1 ? 0.5f : 0f, i == 2 ? 0.5f : 0f, 0.5f, 0.5f); }
        /// <summary>Peso do vento de cada vértice, no canal do número da peça (RallyObjeto.shader): 0 no tronco, até 0,45 na ponta das folhas.</summary>
        static void Sway(MeshBuilder m, int firstLeaf)
        {
            m.Ids.Clear();
            for (int i = 0; i < m.Vertices.Count; i++) m.Ids.Add(new Vector2(i < firstLeaf ? 0f : 0.45f * Mathf.Clamp01((m.Colors[i].a - 0.3f) * 1.4f), 0f));
        }

        static Vector2 In(Vector4 area, float u, float v) { return new Vector2(area.x + area.z * (0.01f + 0.98f * u), area.y + area.w * (0.01f + 0.98f * v)); }

        /// <summary>Altura do modelo antes da escala.</summary>
        public static float HeightOf(TreeKind kind) { return kind == TreeKind.Round || kind == TreeKind.Maple ? 8.6f : kind == TreeKind.Dry ? 5.6f : kind == TreeKind.Cactus ? 4.4f : 9.5f; }
        public static float RadiusOf(TreeKind kind) { return kind == TreeKind.Round || kind == TreeKind.Maple ? 3.5f : kind == TreeKind.Dry ? 3.4f : kind == TreeKind.Palm ? 3.9f : kind == TreeKind.Cactus ? 1.7f : 2.9f; }

        /// <summary>Raio da copa a uma altura t de 0 a 1; usado para calcular a sombra.</summary>
        public static float Shape(TreeKind kind, float t)
        {
            if (t < 0f || t > 1f) return 0f;
            if (kind == TreeKind.Palm) { float k = (t - 0.84f) / 0.16f; return k * k >= 1f ? 0.2f : Mathf.Max(0.2f, 2.8f * Mathf.Sqrt(1f - k * k)); }
            if (kind == TreeKind.Cactus) return t > 0.35f && t < 0.75f ? 0.75f : 0.3f;
            if (kind == TreeKind.Round || kind == TreeKind.Maple) { float k = (t - 0.62f) / 0.38f; return k * k >= 1f ? 0.22f : Mathf.Max(0.22f, 2.9f * Mathf.Sqrt(1f - k * k)); }
            if (kind == TreeKind.Dry) { float k = (t - 0.80f) / 0.20f; return k * k >= 1f ? 0.16f : Mathf.Max(0.16f, 2.9f * Mathf.Sqrt(1f - k * k)); }
            return t < 0.1f ? 0.2f : 2.1f * Mathf.Pow(1f - t, 0.82f) + 0.15f;
        }

        /// <param name="detail">2 = perto na qualidade Média e Alta, 1 = perto na Baixa, 0 = meia distância.</param>
        public static MeshBuilder Tree(TreeKind kind, int seed, int detail, Color leaf)
        {
            // Alfa zero na ficha do mapa = cores da própria textura (pinheiro com neve).
            Color tint = leaf.a > 0f ? new Color(leaf.r, leaf.g, leaf.b, 1f) : Color.white;
            if (kind == TreeKind.Maple) tint = Times(MapleTone(seed), tint);
            if (kind == TreeKind.Palm) return Palm(seed, detail, tint);
            if (kind == TreeKind.Cactus) return Cactus(seed, detail, tint);
            if (kind == TreeKind.Round || kind == TreeKind.Maple) return Crown(seed, detail, tint, false);
            if (kind == TreeKind.Dry) return Crown(seed, detail, tint, true);
            return Pine(seed, detail == 2 ? 19 : detail == 1 ? 10 : 8, detail == 2 ? 5 : detail == 1 ? 5 : 4, detail == 2, tint, leaf.a > 0f ? Fir : SnowFir);
        }

        /// <summary>Cores de outono, uma por variante.</summary>
        public static Color MapleTone(int variant)
        {
            switch (variant % 4)
            {
                case 0: return new Color(0.53f, 0.22f, 0.13f, 1f);
                case 1: return new Color(0.74f, 0.42f, 0.16f, 1f);
                case 2: return new Color(0.76f, 0.60f, 0.24f, 1f);
                default: return new Color(0.52f, 0.34f, 0.17f, 1f);
            }
        }
        static Color Times(Color a, Color b) { return new Color(a.r * b.r, a.g * b.g, a.b * b.b, 1f); }

        static Vector3 Side(float a) { return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); }

        /// <summary>Coqueiro: tronco curvo e folhas compridas dobradas ao meio, que caem em arco.</summary>
        static MeshBuilder Palm(int seed, int detail, Color tint)
        {
            MeshBuilder m = new MeshBuilder();
            const float height = 8.0f;
            float lean = 0.5f + 0.9f * Noise.Hash(seed, 71), way = Noise.Hash(seed, 72) * 6.28f;
            int parts = detail == 2 ? 6 : detail == 1 ? 4 : 2, sides = detail > 0 ? 6 : 4;
            Vector3 last = Vector3.zero;
            for (int i = 1; i <= parts; i++)
            {
                float t = i / (float)parts;
                Vector3 p = Side(way) * (lean * t * t) + Vector3.up * (height * t);
                Trunk(m, last, p, 0.24f - 0.10f * (i - 1f) / parts, 0.21f - 0.10f * t, sides, PalmBark, RingBark, (i - 1f) / parts, t);
                last = p;
            }
            int firstLeaf = m.Vertices.Count;
            int fronds = detail == 2 ? 17 : detail == 1 ? 11 : 8, cuts = detail == 2 ? 4 : detail == 1 ? 3 : 2;
            for (int f = 0; f < fronds; f++)
            {
                float h = Noise.Hash(seed * 31 + f, 73), a = (f + 0.4f * h) * 2.39996f, rise = 0.95f - 1.25f * f / fronds, length = 3.0f + 0.7f * h;
                Vector3 dir = Side(a), side = new Vector3(dir.z, 0f, -dir.x), p = last, step = (dir + Vector3.up * rise).normalized * (length / cuts);
                Color tone = new Color(tint.r * (0.85f + 0.3f * h), tint.g * (0.85f + 0.3f * h), tint.b, 0.55f);
                if (f >= fronds - 2) tone = new Color(0.44f, 0.35f, 0.16f, 0.55f); // folha seca embaixo
                int start = m.Vertices.Count;
                for (int c = 0; c <= cuts; c++)
                {
                    float t = c / (float)cuts, w = 0.78f * (0.45f + 1.3f * t * (1.15f - t));
                    Vector3 n = Vector3.Cross(step, side).normalized;
                    if (n.y < 0f) n = n * -1f;
                    Color k = tone;
                    k.a = 0.55f + 0.45f * t;
                    Vector3 sag = Vector3.up * (w * 0.55f);
                    m.Vertex(p - side * w - sag, (n - side * 0.6f).normalized, In(Frond, 0.02f, 0.02f + 0.96f * t), k);
                    m.Vertex(p, (n + Vector3.up * 0.4f).normalized, In(Frond, 0.5f, 0.02f + 0.96f * t), k);
                    m.Vertex(p + side * w - sag, (n + side * 0.6f).normalized, In(Frond, 0.98f, 0.02f + 0.96f * t), k);
                    p += step;
                    step += Vector3.down * (length / cuts * (0.95f / cuts) * 1.35f);
                    if (c == cuts) continue;
                    for (int q = 0; q < 2; q++)
                    {
                        int v = start + c * 3 + q;
                        m.Triangles.Add(v); m.Triangles.Add(v + 3); m.Triangles.Add(v + 1);
                        m.Triangles.Add(v + 1); m.Triangles.Add(v + 3); m.Triangles.Add(v + 4);
                    }
                }
            }
            Sway(m, firstLeaf);
            return m;
        }

        /// <summary>Cacto de braços, com gomos.</summary>
        static MeshBuilder Cactus(int seed, int detail, Color tint)
        {
            MeshBuilder m = new MeshBuilder();
            int sides = detail == 2 ? 14 : detail == 1 ? 10 : 6;
            float tall = 3.3f + 0.9f * Noise.Hash(seed, 81);
            Rib(m, new[] { Vector3.zero, Vector3.up * tall * 0.5f, Vector3.up * tall }, 0.30f, sides, detail, tint);
            int arms = seed % 4 == 3 ? 1 : 2 + seed % 2;
            for (int i = 0; i < arms; i++)
            {
                float a = seed * 1.3f + i * 2.6f, y = tall * (0.30f + 0.17f * i), reach = 0.62f + 0.25f * Noise.Hash(seed, 82 + i), up = 0.9f + 0.9f * Noise.Hash(seed, 85 + i);
                Vector3 d = Side(a);
                Rib(m, new[] { Vector3.up * y, Vector3.up * (y + 0.06f) + d * reach * 0.75f, Vector3.up * (y + 0.38f) + d * reach, Vector3.up * (y + up) + d * reach }, 0.19f, sides, detail, tint);
            }
            return m;
        }

        static void Rib(MeshBuilder m, Vector3[] path, float radius, int sides, int detail, Color tint)
        {
            int start = m.Vertices.Count, rings = path.Length + 2;
            Vector3 u = Vector3.zero;
            for (int r = 0; r < rings; r++)
            {
                // Os dois últimos anéis fecham a ponta arredondada.
                int i = Mathf.Min(r, path.Length - 1);
                Vector3 axis = (path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                u = r == 0 ? Vector3.Cross(axis, Mathf.Abs(axis.x) < 0.9f ? Vector3.right : Vector3.forward).normalized : (u - axis * Vector3.Dot(u, axis)).normalized;
                Vector3 w = Vector3.Cross(axis, u), c = path[i] + axis * (r < path.Length ? 0f : r == path.Length ? radius * 0.6f : radius * 0.92f);
                float k = r < path.Length ? 1f : r == path.Length ? 0.75f : 0.05f;
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * 2f * Mathf.PI / sides, rib = detail == 0 ? 1f : s % 2 == 0 ? 1.08f : 0.88f;
                    Vector3 d = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                    float shade = s % 2 == 0 ? 1.12f : 0.78f;
                    m.Vertex(c + d * (radius * k * rib), (d + axis * (r >= path.Length ? 1f : 0f)).normalized, In(PineBark, 0.5f + 0.3f * Mathf.Cos(a), 0.1f + 0.8f * Mathf.Min(1f, r / (float)rings)), new Color(tint.r * shade, tint.g * shade, tint.b * shade, s % 2 == 0 ? 1f : 0.7f));
                    if (s == sides || r == rings - 1) continue;
                    int v = start + r * (sides + 1) + s, n = v + sides + 1;
                    m.Triangles.Add(v); m.Triangles.Add(n); m.Triangles.Add(v + 1);
                    m.Triangles.Add(v + 1); m.Triangles.Add(n); m.Triangles.Add(n + 1);
                }
            }
        }

        /// <summary>Moita: cartões de folhas em volta de um ponto, sem tronco. Mede cerca de um metro.</summary>
        public static MeshBuilder Shrub(int seed, int detail, Color tint)
        {
            MeshBuilder m = new MeshBuilder();
            int cards = detail == 2 ? 15 : detail == 1 ? 7 : 4;
            for (int i = 0; i < cards; i++)
            {
                float a = i * 2.39996f + seed, r = 0.42f * Mathf.Sqrt(i / (float)cards), h = Noise.Hash(seed * 17 + i, 91), s = (detail == 0 ? 0.66f : detail == 1 ? 0.52f : 0.44f) * (0.8f + 0.4f * h);
                // De perto, a moita é um monte de punhados em duas alturas, mais alta de um lado: nada de bola perfeita.
                if (detail == 2) r *= 1.25f;
                Vector3 d = Side(a), p = d * r + Vector3.up * (s * 0.72f + (detail == 2 ? (i % 3) * 0.17f * (1f - r) * (1f + 0.6f * d.x) : 0f)), x = Side(a + 1.2f + h), up = (Vector3.up + d * (0.25f + r)).normalized;
                Vector3 n = (Vector3.up + d * 0.7f).normalized;
                Color low = new Color(tint.r * (0.75f + 0.3f * h), tint.g * (0.75f + 0.3f * h), tint.b * 0.9f, 0.4f), top = new Color(tint.r * (0.9f + 0.3f * h), tint.g * (0.9f + 0.3f * h), tint.b, 1f);
                int v = m.Vertices.Count;
                Vector4 area = Clump(i + seed);
                m.Vertex(p - x * s - up * s, n, In(area, 0f, 0f), low);
                m.Vertex(p - x * s + up * s, n, In(area, 0f, 1f), top);
                m.Vertex(p + x * s - up * s, n, In(area, 1f, 0f), low);
                m.Vertex(p + x * s + up * s, n, In(area, 1f, 1f), top);
                m.Triangles.Add(v); m.Triangles.Add(v + 1); m.Triangles.Add(v + 2);
                m.Triangles.Add(v + 2); m.Triangles.Add(v + 1); m.Triangles.Add(v + 3);
            }
            Sway(m, 0);
            return m;
        }

        /// <summary>Modelo de um mapa: as primeiras variantes são árvores e as últimas, moitas.</summary>
        public static MeshBuilder Model(MapInfo map, int variant, int detail)
        {
            return variant < Variants ? Tree(map.Trees, variant, detail, map.Leaf) : variant < Variants + Shrubs ? Shrub(variant, detail, map.ShrubLeaf) : Tuft(variant, detail, map.GrassLeaf);
        }

        /// <summary>Um canteiro de capim de uns 4 m: tufos em pé, espalhados.</summary>
        static MeshBuilder Tuft(int seed, int detail, Color tint)
        {
            MeshBuilder m = new MeshBuilder();
            int count = detail == 2 ? 16 : detail == 1 ? 8 : 4;
            for (int i = 0; i < count; i++)
            {
                float h = Noise.Hash(seed * 23 + i, 95), a = i * 2.39996f + seed, r = 2.1f * Mathf.Sqrt((i + 0.3f) / count), w = 0.55f + 0.35f * h, tall = 0.42f + 0.40f * Noise.Hash(seed * 23 + i, 96);
                Vector3 p = Side(a) * r, x = Side(a * 1.7f + h * 3f) * w, lean = Side(a + h * 5f) * 0.12f, n = (Vector3.up + Side(a) * 0.25f).normalized;
                float tone = 0.80f + 0.35f * h, half = i % 2 * 0.5f;
                Color low = new Color(tint.r * tone * 0.8f, tint.g * tone * 0.85f, tint.b * tone * 0.8f, 0.55f), top = new Color(tint.r * tone * 1.1f, tint.g * tone * 1.08f, tint.b * tone, 1f);
                int v = m.Vertices.Count;
                m.Vertex(p - x + Vector3.down * 0.1f, n, new Vector2(half + 0.005f, 0.01f), low);
                m.Vertex(p - x + lean + Vector3.up * tall, n, new Vector2(half + 0.005f, 0.99f), top);
                m.Vertex(p + x + Vector3.down * 0.1f, n, new Vector2(half + 0.495f, 0.01f), low);
                m.Vertex(p + x + lean + Vector3.up * tall, n, new Vector2(half + 0.495f, 0.99f), top);
                m.Triangles.Add(v); m.Triangles.Add(v + 1); m.Triangles.Add(v + 2);
                m.Triangles.Add(v + 2); m.Triangles.Add(v + 1); m.Triangles.Add(v + 3);
            }
            Grassy(m);
            return m;
        }

        /// <summary>Dois planos cruzados com a foto da árvore, tirada do quadro da espécie no atlas.</summary>
        public static void Card(MeshBuilder m, TreeKind kind, int variant, Vector3 position, float yaw, Vector3 scale)
        {
            Color tone = kind == TreeKind.Maple ? MapleTone(variant) : Color.white;
            float v0 = (int)kind / 4 * 0.5f + 0.003f, v1 = v0 + 0.494f;
            float h = HeightOf(kind) * scale.y, r = RadiusOf(kind) * scale.x, u0 = (int)kind % 4 * 0.25f + 0.003f, u1 = u0 + 0.244f;
            for (int k = 0; k < 2; k++)
            {
                float a = yaw + k * Mathf.PI * 0.5f;
                Vector3 side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 n0 = (Vector3.up - side * 0.7f).normalized, n1 = (Vector3.up + side * 0.7f).normalized;
                int v = m.Vertices.Count;
                Color low = new Color(tone.r, tone.g, tone.b, 0.55f);
                m.Vertex(position - side * r, n0, new Vector2(u0, v0), low);
                m.Vertex(position - side * r + Vector3.up * h, n0, new Vector2(u0, v1), tone);
                m.Vertex(position + side * r, n1, new Vector2(u1, v0), low);
                m.Vertex(position + side * r + Vector3.up * h, n1, new Vector2(u1, v1), tone);
                m.Triangles.Add(v); m.Triangles.Add(v + 1); m.Triangles.Add(v + 2);
                m.Triangles.Add(v + 2); m.Triangles.Add(v + 1); m.Triangles.Add(v + 3);
            }
        }

        static void Trunk(MeshBuilder m, Vector3 from, Vector3 to, float r0, float r1, int sides) { Trunk(m, from, to, r0, r1, sides, Bark, OldBark, 0f, 1f); }

        static void Trunk(MeshBuilder m, Vector3 from, Vector3 to, float r0, float r1, int sides, Color bark, Vector4 area, float v0, float v1)
        {
            Vector3 axis = (to - from).normalized, u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized, w = Vector3.Cross(axis, u);
            int start = m.Vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                Vector3 d = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                m.Vertex(from + d * r0, d, In(area, i / (float)sides, v0), bark);
                m.Vertex(to + d * r1, d, In(area, i / (float)sides, v1), bark);
                if (i == sides) continue;
                int v = start + i * 2;
                m.Triangles.Add(v); m.Triangles.Add(v + 1); m.Triangles.Add(v + 2);
                m.Triangles.Add(v + 2); m.Triangles.Add(v + 1); m.Triangles.Add(v + 3);
            }
        }

        /// <summary>
        /// Copa de folhas: cartões espalhados em volta de vários galhos, cada um com o seu volume; entre eles sobra céu e a silhueta
        /// fica irregular. "flat" = árvore baixa do sertão, copa em guarda-chuva.
        /// </summary>
        static MeshBuilder Crown(int seed, int detail, Color tint, bool flat)
        {
            MeshBuilder m = new MeshBuilder();
            float height = flat ? 5.6f : 8.6f;
            Vector3 fork = new Vector3((Noise.Hash(seed, 3) - 0.5f) * 0.8f, height * (flat ? 0.42f : 0.36f), (Noise.Hash(seed, 4) - 0.5f) * 0.8f);
            Vector3 center = new Vector3(fork.x * 1.2f, height * (flat ? 0.80f : 0.62f), fork.z * 1.2f), size = flat ? new Vector3(2.4f, 0.75f, 2.4f) : new Vector3(2.35f, 2.5f, 2.35f);
            int sides = detail > 0 ? 6 : 3, lobes = flat ? 5 : 7, cards = flat ? (detail == 2 ? 40 : detail == 1 ? 18 : 10) : (detail == 2 ? 63 : detail == 1 ? 28 : 14);
            if (detail < 2) Trunk(m, Vector3.zero, fork, 0.25f, 0.16f, sides);
            else
            {
                // Tronco torto que engrossa no pé, com raízes entrando no chão.
                Vector3 foot = new Vector3(0f, 0.45f, 0f), waist = fork * 0.55f + Side(seed * 2.1f) * 0.14f;
                Trunk(m, Vector3.down * 0.2f, foot, 0.40f, 0.255f, 8, Bark, OldBark, 0f, 0.15f);
                Trunk(m, foot, waist, 0.255f, 0.205f, 8, Bark, OldBark, 0.15f, 0.6f);
                Trunk(m, waist, fork, 0.205f, 0.17f, 8, Bark, OldBark, 0.6f, 1f);
                for (int i = 0; i < 4; i++)
                {
                    float a = seed + i * 1.57f + 0.5f * Noise.Hash(seed, 140 + i);
                    Trunk(m, Vector3.up * 0.42f + Side(a) * 0.12f, Side(a) * (0.52f + 0.2f * Noise.Hash(seed, 150 + i)) + Vector3.down * 0.05f, 0.13f, 0.03f, 4);
                }
            }
            Vector3[] lobe = new Vector3[lobes];
            float[] wide = new float[lobes];
            for (int i = 0; i < lobes; i++)
            {
                // O último é a ponta da copa; os outros rodeiam o tronco em duas alturas.
                float a = (i + Noise.Hash(seed + 9, i) * 0.6f) * 2f * Mathf.PI / (lobes - 1), h = Noise.Hash(seed + 19, i);
                bool top = i == lobes - 1;
                float y = top ? 0.60f : flat ? 0.25f * (h - 0.4f) : (i % 2 == 0 ? -0.42f : 0.12f) + 0.25f * (h - 0.5f), r = top ? 0.1f : 0.50f + 0.16f * Noise.Hash(seed + 29, i);
                lobe[i] = center + Vector3.Scale(new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r), size);
                wide[i] = (flat ? 0.42f : 0.46f) + 0.12f * h;
                if (detail == 2)
                {
                    // Galho em dois pedaços: sai deitado e depois sobe.
                    Vector3 elbow = Vector3.Lerp(fork, lobe[i], 0.5f) + Vector3.down * (top ? 0f : 0.28f) + Side(i * 2.4f + seed) * 0.12f;
                    Trunk(m, fork, elbow, top ? 0.14f : 0.105f, 0.07f, 5);
                    Trunk(m, elbow, lobe[i], 0.07f, 0.02f, 4);
                }
                else if (detail > 0 || i < 2 && !top) Trunk(m, fork, lobe[i], top ? 0.13f : 0.10f, 0.025f, Mathf.Max(3, sides - 2));
            }
            int firstLeaf = m.Vertices.Count;
            float big = (flat ? 0.98f : 1.06f) * (detail == 0 ? 1.62f : detail == 1 ? 1.24f : 0.90f);
            for (int i = 0; i < cards; i++)
            {
                int l = i % lobes;
                // Espiral de Fibonacci: cobre cada volume por igual com poucos cartões.
                float t = (i / lobes + 0.5f) / Mathf.Ceil(cards / (float)lobes), y = 1f - 1.7f * t, r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), a = i * 2.39996f + seed;
                Vector3 d = new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
                Vector3 p = lobe[l] + Vector3.Scale(d, size) * (wide[l] * (0.72f + 0.35f * Noise.Hash(seed * 31 + i, 8)));
                Vector3 q = p - center;
                q = new Vector3(q.x / size.x, q.y / size.y, q.z / size.z);
                Vector3 n = (q * 0.8f + d * 0.55f + Vector3.up * 0.35f).normalized;
                Vector3 facing = (d + new Vector3(Noise.Hash(i, seed + 1) - 0.5f, Noise.Hash(i, seed + 2) - 0.2f, Noise.Hash(i, seed + 3) - 0.5f) * 1.3f).normalized;
                Vector3 x = Vector3.Cross(Mathf.Abs(facing.y) < 0.9f ? Vector3.up : Vector3.right, facing).normalized, z = Vector3.Cross(facing, x);
                float s = big * (0.8f + 0.4f * Noise.Hash(seed + 5, i));
                // Escuro dentro e embaixo da copa, claro na casca de fora.
                float ao = Mathf.Clamp01(0.30f + 0.42f * Mathf.Clamp01(q.magnitude) + 0.28f * Mathf.Clamp01(0.5f + q.y * 0.7f) + 0.1f * y);
                float shade = (0.74f + 0.30f * Noise.Hash(seed + 12, i)) * (0.72f + 0.34f * ao), warm = 0.94f + 0.14f * Noise.Hash(seed + 13, i);
                Color c = new Color(tint.r * shade * warm, tint.g * shade, tint.b * shade / warm, ao);
                Vector4 area = Clump(i + i / 3);
                int v = m.Vertices.Count;
                m.Vertex(p - x * s - z * s, (n - x * 0.25f - z * 0.25f).normalized, In(area, 0f, 0f), c);
                m.Vertex(p - x * s + z * s, (n - x * 0.25f + z * 0.25f).normalized, In(area, 0f, 1f), c);
                m.Vertex(p + x * s - z * s, (n + x * 0.25f - z * 0.25f).normalized, In(area, 1f, 0f), c);
                m.Vertex(p + x * s + z * s, (n + x * 0.25f + z * 0.25f).normalized, In(area, 1f, 1f), c);
                m.Triangles.Add(v); m.Triangles.Add(v + 1); m.Triangles.Add(v + 2);
                m.Triangles.Add(v + 2); m.Triangles.Add(v + 1); m.Triangles.Add(v + 3);
            }
            Sway(m, firstLeaf);
            return m;
        }

        /// <summary>Canteiro baixo que forra o chão perto da câmera (Meadow): mato curto e fechado, de uns 3 m.</summary>
        public static MeshBuilder Meadow(int seed, Color tint)
        {
            MeshBuilder m = new MeshBuilder();
            const int count = 18;
            for (int i = 0; i < count; i++)
            {
                float h = Noise.Hash(seed * 29 + i, 195), g = Noise.Hash(seed * 29 + i, 196), a = i * 2.39996f + seed, r = 1.7f * Mathf.Sqrt((i + 0.3f) / count), w = 0.26f + 0.20f * h, tall = 0.26f + 0.36f * g * g + 0.12f * h;
                Vector3 p = Side(a) * r, x = Side(a * 1.9f + h * 3f) * w, lean = Side(a + h * 5f) * 0.09f, n = (Vector3.up + Side(a) * 0.12f).normalized;
                // Cada tufo usa um pedaço da foto do capim, às vezes espelhado: um lote não parece cópia do outro.
                float tone = 0.78f + 0.40f * h, u0 = i % 2 * 0.5f + 0.02f + 0.16f * g, u1 = u0 + 0.24f;
                if (i % 3 == 0) { float k = u0; u0 = u1; u1 = k; }
                Color low = new Color(tint.r * tone * 0.70f, tint.g * tone * 0.78f, tint.b * tone * 0.70f, 0.45f), top = new Color(tint.r * tone, tint.g * tone, tint.b * tone * 0.92f, 1f);
                int v = m.Vertices.Count;
                m.Vertex(p - x + Vector3.down * 0.07f, n, new Vector2(u0, 0.01f), low);
                m.Vertex(p - x + lean + Vector3.up * tall, n, new Vector2(u0, 0.90f), top);
                m.Vertex(p + x + Vector3.down * 0.07f, n, new Vector2(u1, 0.01f), low);
                m.Vertex(p + x + lean + Vector3.up * tall, n, new Vector2(u1, 0.90f), top);
                m.Triangles.Add(v); m.Triangles.Add(v + 1); m.Triangles.Add(v + 2);
                m.Triangles.Add(v + 2); m.Triangles.Add(v + 1); m.Triangles.Add(v + 3);
            }
            Grassy(m);
            return m;
        }

        /// <summary>Capim: o pé fica preso no chão e só a ponta balança.</summary>
        static void Grassy(MeshBuilder m)
        {
            m.Ids.Clear();
            for (int i = 0; i < m.Vertices.Count; i++) m.Ids.Add(new Vector2(m.Colors[i].a > 0.9f ? 0.45f : 0f, 0f));
        }

        /// <summary>Pinheiro de ramos recortados: cada ramo é um plano dobrado que cai para os lados.</summary>
        static MeshBuilder Pine(int seed, int whorls, int branches, bool folded, Color tint, Vector4 area)
        {
            MeshBuilder m = new MeshBuilder();
            const float height = 9.5f, radius = 2.35f;
            const int sides = 5;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                m.Vertex(d * 0.19f, d, In(PineBark, i / (float)sides, 0f), Bark);
                m.Vertex(d * 0.03f + Vector3.up * height * 0.93f, d, In(PineBark, i / (float)sides, 1f), Bark);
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
                    float len = r * (0.86f + 0.3f * h1), droop;
                    // Os ramos nascem em alturas desencontradas, caem embaixo e sobem perto da ponta: nada de guarda-chuvas empilhados.
                    droop = 0.60f - (folded ? 0.74f : 0.42f) * t + 0.34f * (h0 - 0.5f);
                    len *= 0.80f + 0.42f * Noise.Hash(seed * 59 + w, b + 90);
                    Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), side = new Vector3(dir.z, 0f, -dir.x);
                    Vector3 root = Vector3.up * (y + (0.95f * height / whorls) * (h1 - 0.5f)), tip = root + dir * len - Vector3.up * (len * droop);
                    float width = len * (folded ? 0.50f : 0.62f) + 0.12f;
                    Vector3 sag = Vector3.up * (folded ? -width * 0.55f : -width * 0.25f);
                    // Normais apontando para fora e para cima deixam a luz macia, como em folhagem de verdade.
                    Vector3 n0 = (dir * 0.45f + Vector3.up).normalized, n1 = (dir + Vector3.up * 0.75f).normalized;
                    float shade = 0.82f + 0.3f * h1;
                    Color inner = new Color(tint.r * shade * 0.72f, tint.g * shade * 0.72f, tint.b * shade * 0.72f, 0.36f), outer = new Color(tint.r * shade, tint.g * shade, tint.b * shade, 1f);
                    int v = m.Vertices.Count;
                    m.Vertex(root - side * width + sag, (n0 - side * 0.5f).normalized, In(area, 0f, 0.02f), inner);
                    m.Vertex(tip - side * width + sag, (n1 - side * 0.5f).normalized, In(area, 0f, 1f), outer);
                    m.Vertex(root, n0, In(area, 0.5f, 0.02f), inner);
                    m.Vertex(tip, n1, In(area, 0.5f, 1f), outer);
                    m.Vertex(root + side * width + sag, (n0 + side * 0.5f).normalized, In(area, 1f, 0.02f), inner);
                    m.Vertex(tip + side * width + sag, (n1 + side * 0.5f).normalized, In(area, 1f, 1f), outer);
                    for (int k = 0; k < 4; k += 2)
                    {
                        m.Triangles.Add(v + k); m.Triangles.Add(v + k + 1); m.Triangles.Add(v + k + 2);
                        m.Triangles.Add(v + k + 2); m.Triangles.Add(v + k + 1); m.Triangles.Add(v + k + 3);
                    }
                }
            }
            Sway(m, 2 * (sides + 1));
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
