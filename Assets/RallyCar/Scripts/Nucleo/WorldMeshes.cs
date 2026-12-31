using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Gera toda a geometria do cenário: relevo, estrada, lago, floresta, rochas, montanhas e sinalização.
    /// Cor do vértice na neve: R = gelo, G = oclusão ambiente, B = neve compactada da estrada.
    /// Cor do vértice no resto: RGB = cor, A = oclusão ambiente.
    /// </summary>
    public class WorldMeshes
    {
        public struct Tree { public Vector3 Position; public float Scale; public bool NearRoad; }

        const float Cell = 6f;
        const int Chunks = 8, CellsPerChunk = 26;
        public static readonly Vector2 Center = new Vector2(340f, 125f);
        public const float GateHalfWidth = 8.6f; // torres dos pórticos, para fora da pista

        public readonly TrackLayout Track;
        public readonly List<MeshBuilder> Terrain = new List<MeshBuilder>();
        public readonly List<MeshBuilder> Road = new List<MeshBuilder>();
        public readonly List<MeshBuilder> Forest = new List<MeshBuilder>();
        public readonly List<Tree> Trees = new List<Tree>();
        public MeshBuilder Rocks, Mountains, Props, Lake;

        float[] heights;
        const int Side = Chunks * CellsPerChunk + 1;

        /// <param name="detail">0 = celular (árvores simples), 1 = completo.</param>
        public WorldMeshes(TrackLayout track, int detail)
        {
            Track = track;
            BuildTerrain();
            BuildRoad();
            BuildLake();
            BuildForest(detail);
            BuildRocks();
            BuildMountains();
            BuildProps();
        }

        // ------------------------------------------------------------ relevo
        static float X(int i) { return Center.x + (i - (Side - 1) / 2) * Cell; }
        static float Z(int j) { return Center.y + (j - (Side - 1) / 2) * Cell; }

        void BuildTerrain()
        {
            heights = new float[Side * Side];
            float lateral;
            for (int j = 0; j < Side; j++)
                for (int i = 0; i < Side; i++) heights[j * Side + i] = Track.TerrainHeight(X(i), Z(j), out lateral);

            for (int cj = 0; cj < Chunks; cj++)
            {
                for (int ci = 0; ci < Chunks; ci++)
                {
                    MeshBuilder m = new MeshBuilder();
                    for (int j = 0; j <= CellsPerChunk; j++)
                    {
                        for (int i = 0; i <= CellsPerChunk; i++)
                        {
                            int gi = ci * CellsPerChunk + i, gj = cj * CellsPerChunk + j;
                            float h = Height(gi, gj);
                            Vector3 n = new Vector3(Height(gi - 1, gj) - Height(gi + 1, gj), 2f * Cell, Height(gi, gj - 1) - Height(gi, gj + 1));
                            // Vales ficam um pouco mais escuros: oclusão ambiente do relevo.
                            float around = (Height(gi - 2, gj) + Height(gi + 2, gj) + Height(gi, gj - 2) + Height(gi, gj + 2)) * 0.25f;
                            float ao = Mathf.Clamp(1f - (around - h) * 0.09f, 0.62f, 1f);
                            float x = X(gi), z = Z(gj);
                            m.Vertex(new Vector3(x, h, z), n / n.magnitude, new Vector2(x, z), new Color(0f, ao, 0f, 1f));
                        }
                    }
                    Grid(m, CellsPerChunk + 1, CellsPerChunk + 1);
                    Terrain.Add(m);
                }
            }
        }

        float Height(int i, int j) { return heights[Mathf.Clamp(j, 0, Side - 1) * Side + Mathf.Clamp(i, 0, Side - 1)]; }

        /// <summary>Altura da malha do terreno, igual à dos triângulos que aparecem na tela.</summary>
        public float MeshHeight(float x, float z)
        {
            float fx = Mathf.Clamp((x - X(0)) / Cell, 0f, Side - 1.001f), fz = Mathf.Clamp((z - Z(0)) / Cell, 0f, Side - 1.001f);
            int i = (int)fx, j = (int)fz;
            fx -= i; fz -= j;
            float a = Height(i, j), b = Height(i + 1, j), c = Height(i, j + 1), d = Height(i + 1, j + 1);
            return fx + fz <= 1f ? a + (b - a) * fx + (c - a) * fz : d + (c - d) * (1f - fx) + (b - d) * (1f - fz);
        }

        /// <summary>Chão visível em qualquer ponto: estrada, lago ou terreno.</summary>
        public float GroundHeight(float x, float z)
        {
            float distance, lateral, road;
            Track.Project(x, z, out distance, out lateral, out road);
            float h = MeshHeight(x, z);
            if (Mathf.Abs(lateral) < TrackLayout.RoadMeshHalfWidth) h = Mathf.Max(h, road + TrackLayout.RoadProfile(lateral));
            if (TrackLayout.LakeDistance(x, z) < 1.1f) h = Mathf.Max(h, Track.LakeLevel);
            return h;
        }

        static void Grid(MeshBuilder m, int cols, int rows)
        {
            for (int j = 0; j < rows - 1; j++)
            {
                for (int i = 0; i < cols - 1; i++)
                {
                    int a = j * cols + i, b = a + 1, c = a + cols, d = c + 1;
                    m.Triangles.Add(a); m.Triangles.Add(c); m.Triangles.Add(b);
                    m.Triangles.Add(b); m.Triangles.Add(c); m.Triangles.Add(d);
                }
            }
        }

        // ------------------------------------------------------------ estrada
        static readonly float[] Across = { -10.5f, -9.6f, -8.8f, -8.1f, -7.3f, -6.4f, -5.4f, -4f, -2.6f, -1.3f, 0f, 1.3f, 2.6f, 4f, 5.4f, 6.4f, 7.3f, 8.1f, 8.8f, 9.6f, 10.5f };

        void BuildRoad()
        {
            const int perChunk = 48;
            int count = Track.Samples.Length;
            for (int start = 0; start < count; start += perChunk)
            {
                MeshBuilder m = new MeshBuilder();
                int rows = Mathf.Min(perChunk, count - start) + 1;
                for (int r = 0; r < rows; r++)
                {
                    int i = start + r;
                    float distance = i * Track.Step - TrackLayout.StartOffset;
                    for (int c = 0; c < Across.Length; c++)
                    {
                        float lateral = Across[c];
                        Vector3 p = RoadPoint(i, lateral);
                        Vector3 along = RoadPoint(i + 1, lateral) - RoadPoint(i - 1, lateral);
                        Vector3 side = RoadPoint(i, lateral + 0.4f) - RoadPoint(i, lateral - 0.4f);
                        Vector3 n = Vector3.Cross(along, side);
                        float d = Mathf.Abs(lateral);
                        float packed = 1f - Noise.SmoothStep(5.2f, 7f, d + 0.6f * Noise.Smooth(distance / 5f, lateral));
                        float ao = 1f - 0.22f * Noise.SmoothStep(5f, 6.4f, d) * (1f - Noise.SmoothStep(6.4f, 8f, d));
                        m.Vertex(p, n / n.magnitude, new Vector2(lateral, distance), new Color(TrackLayout.RoadIce(Mathf.Repeat(distance, Track.Length), lateral), ao, packed, 1f));
                    }
                }
                Grid(m, Across.Length, rows);
                Road.Add(m);
            }
        }

        Vector3 RoadPoint(int i, float lateral)
        {
            int n = Track.Samples.Length;
            TrackLayout.Sample s = Track.Samples[(i % n + n) % n];
            // Barranco irregular, como neve empurrada pelo limpa-neve.
            float lump = Noise.SmoothStep(6.2f, 7.4f, Mathf.Abs(lateral)) * (1f - Noise.SmoothStep(8.9f, 9.6f, Mathf.Abs(lateral)));
            float bump = lump * 0.22f * Noise.Smooth(((i % n + n) % n) * 0.42f, lateral * 0.8f + 30f);
            Vector3 p = s.Position + s.Right * lateral;
            p.y += TrackLayout.RoadProfile(lateral) + bump;
            return p;
        }

        // ------------------------------------------------------------ lago
        void BuildLake()
        {
            Lake = new MeshBuilder();
            const int rings = 10, sectors = 48;
            Vector3 center = new Vector3(TrackLayout.LakeCenter.x, Track.LakeLevel, TrackLayout.LakeCenter.y);
            for (int r = 0; r <= rings; r++)
            {
                for (int s = 0; s <= sectors; s++)
                {
                    float a = s * 2f * Mathf.PI / sectors, k = 1.3f * r / rings;
                    Vector3 p = center + new Vector3(Mathf.Sin(a) * TrackLayout.LakeRadius.x * k, 0f, Mathf.Cos(a) * TrackLayout.LakeRadius.y * k);
                    // R = neve soprada sobre o gelo perto da margem.
                    float shore = Noise.SmoothStep(0.74f, 0.98f, TrackLayout.LakeDistance(p.x, p.z));
                    Lake.Vertex(p, Vector3.up, new Vector2(p.x, p.z), new Color(shore, 1f, 0f, 1f));
                }
            }
            Grid(Lake, sectors + 1, rings + 1);
        }

        // ------------------------------------------------------------ floresta
        static readonly Color Bark = new Color(0.30f, 0.22f, 0.17f, 0.7f);

        void BuildForest(int detail)
        {
            MeshBuilder[] near = new MeshBuilder[4], far = new MeshBuilder[4];
            for (int i = 0; i < 4; i++) { near[i] = Pine(i, detail > 0 ? 10 : 7, detail > 0 ? 7 : 5, detail > 0); far[i] = Pine(i, 6, 5, false); }

            const int zones = 5;
            MeshBuilder[] chunks = new MeshBuilder[zones * zones];
            const float step = 8.5f;
            float extent = (Side - 1) / 2 * Cell - 14f;
            int cells = (int)(2f * extent / step);
            for (int j = 0; j < cells; j++)
            {
                for (int i = 0; i < cells; i++)
                {
                    float x = Center.x - extent + (i + Noise.Hash(i, j)) * step, z = Center.y - extent + (j + Noise.Hash(i + 977, j)) * step;
                    float distance, lateral, road;
                    Track.Project(x, z, out distance, out lateral, out road);
                    float d = Mathf.Abs(lateral);
                    if (d < 13f || TrackLayout.LakeDistance(x, z) < 1.25f) continue;
                    // Bosques separados por campo aberto; mais árvores perto da pista, menos no fundo.
                    float density = Noise.Smooth(x / 85f + 11f, z / 85f) * 0.62f + Noise.Smooth(x / 30f, z / 30f + 6f) * 0.3f;
                    float chance = Mathf.Clamp01(0.10f + density * 0.95f) * (d < 60f ? 0.62f : d < 150f ? 0.42f : 0.27f);
                    if (Noise.Hash(i, j + 4211) > chance) continue;

                    int v = (int)(Noise.Hash(i + 31, j + 7) * 3.99f);
                    float scale = 0.72f + 0.75f * Noise.Hash(i + 5, j + 99);
                    Vector3 p = new Vector3(x, MeshHeight(x, z) - 0.25f, z);
                    Trees.Add(new Tree { Position = p, Scale = scale, NearRoad = d < 48f });
                    int zone = Mathf.Clamp((int)((x - Center.x + extent) / (2f * extent) * zones), 0, zones - 1) + zones * Mathf.Clamp((int)((z - Center.y + extent) / (2f * extent) * zones), 0, zones - 1);
                    if (chunks[zone] == null) chunks[zone] = new MeshBuilder();
                    chunks[zone].Append(d < 34f ? near[v] : far[v], p, Noise.Hash(i, j + 17) * 6.28f, new Vector3(scale, scale * (0.9f + 0.3f * Noise.Hash(i + 3, j)), scale), 0.8f + 0.3f * Noise.Hash(i + 8, j + 8));
                }
            }
            foreach (MeshBuilder m in chunks) if (m != null) Forest.Add(m);
        }

        /// <summary>Pinheiro de ramos recortados: cada ramo é um plano dobrado que cai para os lados.</summary>
        public static MeshBuilder Pine(int seed, int whorls, int branches, bool folded)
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
                    Color inner = new Color(1f, 1f, 1f, 0.42f), outer = new Color(1f, 1f, 1f, 1f);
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

        // ------------------------------------------------------------ rochas
        void BuildRocks()
        {
            MeshBuilder[] shapes = new MeshBuilder[6];
            for (int i = 0; i < shapes.Length; i++) shapes[i] = Rock(i);
            Rocks = new MeshBuilder();
            for (int j = 0; j < 40; j++)
            {
                for (int i = 0; i < 40; i++)
                {
                    float x = Center.x + (i - 20 + Noise.Hash(i + 400, j)) * 25f, z = Center.y + (j - 20 + Noise.Hash(i, j + 400)) * 25f;
                    float distance, lateral, road;
                    Track.Project(x, z, out distance, out lateral, out road);
                    float d = Mathf.Abs(lateral);
                    float lake = TrackLayout.LakeDistance(x, z);
                    bool shore = lake > 1.02f && lake < 1.3f;
                    if (d < 14.5f || lake < 1.02f || Noise.Hash(i + 9, j + 900) > (shore ? 0.75f : 0.17f)) continue;
                    float size = 0.6f + 1.9f * Mathf.Pow(Noise.Hash(i + 70, j), 2f);
                    Rocks.Append(shapes[(i * 7 + j) % shapes.Length], new Vector3(x, MeshHeight(x, z) - size * 0.15f, z), Noise.Hash(i, j) * 6.28f,
                                 new Vector3(size, size * (0.6f + 0.5f * Noise.Hash(i + 2, j)), size * (0.8f + 0.5f * Noise.Hash(i, j + 3))), 0.85f + 0.3f * Noise.Hash(i + 1, j + 1));
                }
            }
        }

        static MeshBuilder Rock(int seed)
        {
            const int cols = 11, rows = 7;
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

        // ------------------------------------------------------------ montanhas
        void BuildMountains()
        {
            Mountains = new MeshBuilder();
            const int sectors = 220, rings = 20;
            Vector3[] p = new Vector3[(sectors + 1) * (rings + 1)];
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float radius = 560f + 1250f * Mathf.Pow(t, 1.25f);
                for (int s = 0; s <= sectors; s++)
                {
                    float a = (s % sectors) * 2f * Mathf.PI / sectors;
                    float x = Center.x + Mathf.Sin(a) * radius, z = Center.y + Mathf.Cos(a) * radius;
                    float lift = Noise.SmoothStep(0f, 0.62f, t);
                    float range = 0.55f + 0.45f * Noise.Smooth(Mathf.Sin(a) * 1.7f + 4f, Mathf.Cos(a) * 1.7f + 8f);
                    float y = -8f + 26f * Noise.Smooth(x / 160f, z / 160f) * (1f - lift) + lift * range * (90f + 420f * Mathf.Pow(Noise.Ridged(x / 520f + 3f, z / 520f, 5), 1.7f));
                    p[r * (sectors + 1) + s] = new Vector3(x, y - (t > 0.9f ? 160f * (t - 0.9f) / 0.1f : 0f), z);
                }
            }
            for (int r = 0; r <= rings; r++)
            {
                for (int s = 0; s <= sectors; s++)
                {
                    int i = r * (sectors + 1) + s;
                    Vector3 across = p[r * (sectors + 1) + (s + 1) % sectors] - p[r * (sectors + 1) + (s + sectors - 1) % sectors];
                    Vector3 outward = p[Mathf.Min(r + 1, rings) * (sectors + 1) + s] - p[Mathf.Max(r - 1, 0) * (sectors + 1) + s];
                    Vector3 n = Vector3.Cross(outward, across);
                    Mountains.Vertex(p[i], n / n.magnitude, new Vector2(p[i].x, p[i].z), new Color(0.27f, 0.28f, 0.32f, 1f));
                }
            }
            Grid(Mountains, sectors + 1, rings + 1);
        }

        // ------------------------------------------------------------ sinalização
        static readonly Color Red = new Color(0.72f, 0.05f, 0.04f, 1f), White = new Color(0.88f, 0.88f, 0.86f, 1f), Black = new Color(0.03f, 0.03f, 0.035f, 1f),
                              Orange = new Color(0.95f, 0.30f, 0.03f, 1f), Steel = new Color(0.42f, 0.44f, 0.47f, 1f), Blue = new Color(0.05f, 0.18f, 0.55f, 1f);

        void BuildProps()
        {
            MeshBuilder m = new MeshBuilder();
            Gate(m, 0f, "RALLY CAR", Red);
            for (int i = 0; i < TrackLayout.CheckpointCount - 1; i++) Gate(m, Track.Checkpoints[i], "CHECK " + (i + 1), Blue);

            // Balizas de neve a cada 24 m.
            for (float d = 12f; d < Track.Length; d += 24f)
            {
                TrackLayout.Sample s = Track.At(d);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 b = s.Position + s.Right * (side * 8.3f) + Vector3.up * 0.4f;
                    m.Cylinder(b, b + Vector3.up * 1.25f, 0.035f, 0.03f, 5, Orange, Orange);
                    m.Cylinder(b + Vector3.up * 1.25f, b + Vector3.up * 1.5f, 0.037f, 0.037f, 5, White, White);
                }
            }
            // Placas de seta do lado de fora das curvas fechadas.
            float next = 0f;
            for (float d = 0f; d < Track.Length; d += 6f)
            {
                TrackLayout.Sample s = Track.At(d);
                if (d < next || Mathf.Abs(s.Curvature) < 1f / 62f) continue;
                next = d + 14f;
                float outside = -Mathf.Sign(s.Curvature);
                Vector3 b = s.Position + s.Right * (outside * 9.6f) + Vector3.up * 0.5f;
                Vector3 facing = (s.Forward * -0.8f - s.Right * (outside * 0.6f)).normalized; // olha para quem chega
                Chevron(m, b, facing, Mathf.Sign(s.Curvature));
            }
            Props = m.Smoothed(30f);
        }

        /// <param name="turn">+1 = seta para a direita de quem chega, -1 = para a esquerda.</param>
        static void Chevron(MeshBuilder m, Vector3 b, Vector3 facing, float turn)
        {
            // "right" é a direita de quem olha a placa de frente.
            Vector3 right = Vector3.Cross(Vector3.up, -facing);
            m.Cylinder(b - right * 0.55f, b - right * 0.55f + Vector3.up * 1.5f, 0.03f, 0.03f, 5, Steel, Steel);
            m.Cylinder(b + right * 0.55f, b + right * 0.55f + Vector3.up * 1.5f, 0.03f, 0.03f, 5, Steel, Steel);
            Vector3 c = b + Vector3.up * 1.15f;
            m.Box(c - facing * 0.03f, new Vector3(1.5f, 0.75f, 0.04f), right, Vector3.up, -facing, Red);
            for (int k = -1; k <= 1; k++)
            {
                Vector3 o = c + right * (k * 0.45f);
                Vector3 tip = right * (0.16f * turn), up = Vector3.up * 0.3f, w = right * 0.16f, f = facing * 0.004f;
                Quad2(m, o - tip + up + f, o + tip + f, w);
                Quad2(m, o + tip + f, o - tip - up + f, w);
            }
        }

        static void Quad2(MeshBuilder m, Vector3 top, Vector3 bottom, Vector3 width)
        {
            m.Quad(top - width * 0.5f, top + width * 0.5f, bottom + width * 0.5f, bottom - width * 0.5f, White);
        }

        void Gate(MeshBuilder m, float distance, string text, Color color)
        {
            TrackLayout.Sample s = Track.At(distance);
            Vector3 right = s.Right, up = Vector3.up, fwd = s.Forward;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 b = s.Position + right * (side * GateHalfWidth);
                // Torre treliçada.
                for (int k = 0; k < 4; k++)
                {
                    Vector3 o = right * (k % 2 == 0 ? -0.28f : 0.28f) + fwd * (k < 2 ? -0.28f : 0.28f);
                    m.Cylinder(b + o, b + o + up * 6.4f, 0.045f, 0.045f, 5, Steel, Steel);
                }
                for (int k = 0; k < 8; k++)
                {
                    float y = 0.4f + k * 0.75f, flip = k % 2 == 0 ? 1f : -1f;
                    m.Cylinder(b + right * (0.28f * flip) - fwd * 0.28f + up * y, b - right * (0.28f * flip) - fwd * 0.28f + up * (y + 0.75f), 0.025f, 0.025f, 4, Steel, Steel);
                    m.Cylinder(b + right * (0.28f * flip) + fwd * 0.28f + up * y, b - right * (0.28f * flip) + fwd * 0.28f + up * (y + 0.75f), 0.025f, 0.025f, 4, Steel, Steel);
                }
                m.Box(b + up * 0.7f, new Vector3(1.1f, 1.4f, 1.1f), right, up, fwd, color);
            }
            Vector3 c = s.Position + up * 5.6f;
            m.Box(c, new Vector3(17.9f, 1.55f, 0.5f), right, up, fwd, color);
            m.Box(c + up * 0.83f, new Vector3(17.9f, 0.1f, 0.54f), right, up, fwd, White);
            m.Box(c - up * 0.83f, new Vector3(17.9f, 0.1f, 0.54f), right, up, fwd, White);
            PixelText.Write(m, text, c - fwd * 0.262f, right, up, 0.15f, White);
            PixelText.Write(m, text, c + fwd * 0.262f, right * -1f, up, 0.15f, White);
            // Linha quadriculada no chão da largada.
            if (distance != 0f) return;
            for (int i = 0; i < 24; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    float x = -6f + i * 0.5f;
                    Vector3 o = s.Position + right * (x + 0.25f) + fwd * (j * 0.5f) + up * (TrackLayout.RoadProfile(x + 0.25f) + 0.012f);
                    m.Quad(o - right * 0.25f - fwd * 0.25f, o - right * 0.25f + fwd * 0.25f, o + right * 0.25f + fwd * 0.25f, o + right * 0.25f - fwd * 0.25f, (i + j) % 2 == 0 ? Black : White);
                }
            }
        }
    }

    /// <summary>Letras de blocos 5x7 para pórticos e números dos carros.</summary>
    public static class PixelText
    {
        static readonly Dictionary<char, string> Font = new Dictionary<char, string>
        {
            { 'A', "01110100011000111111100011000110001" }, { 'C', "01110100011000010000100001000101110" }, { 'E', "11111100001000011110100001000011111" },
            { 'H', "10001100011000111111100011000110001" }, { 'K', "10001100101010011000101001001010001" }, { 'L', "10000100001000010000100001000011111" },
            { 'R', "11110100011000111110101001001010001" }, { 'Y', "10001100010101000100001000010000100" }, { ' ', "00000000000000000000000000000000000" },
            { '1', "00100011000010000100001000010001110" }, { '2', "01110100010000100010001000100011111" }, { '3', "11111000100010000010000011000101110" },
            { '4', "00010001100101010010111110001000010" }, { '5', "11111100001111000001000011000101110" }, { '6', "00110010001000011110100011000101110" },
            { '7', "11111000010001000100010000100001000" }, { '8', "01110100011000101110100011000101110" }, { '9', "01110100011000101111000010001001100" }
        };

        /// <summary>Escreve centralizado em "center"; "right" é a direita de quem lê.</summary>
        public static void Write(MeshBuilder m, string text, Vector3 center, Vector3 right, Vector3 up, float size, Color color)
        {
            float left = -(text.Length * 6 - 1) * 0.5f;
            for (int c = 0; c < text.Length; c++)
            {
                string glyph = Font[text[c]];
                for (int row = 0; row < 7; row++)
                {
                    for (int col = 0; col < 5; col++)
                    {
                        if (glyph[row * 5 + col] != '1') continue;
                        int end = col;
                        while (end < 4 && glyph[row * 5 + end + 1] == '1') end++;
                        float x0 = (left + c * 6 + col) * size, x1 = (left + c * 6 + end + 1) * size, y0 = (3.5f - row) * size, y1 = y0 - size;
                        m.Quad(center + right * x0 + up * y1, center + right * x0 + up * y0, center + right * x1 + up * y0, center + right * x1 + up * y1, color);
                        col = end;
                    }
                }
            }
        }
    }
}
