using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Dados e malhas do cenário, em ladrilhos de 156 m que podem ser criados e descartados um a um.
    /// Não depende da cena: a classe World decide o que existe em cada momento.
    /// Cor do vértice no chão: R = gelo ou lama, G = oclusão ambiente, B = pista batida.
    /// Cor do vértice no resto: RGB = cor, A = oclusão ambiente.
    /// </summary>
    public class WorldTiles
    {
        public const float TileSize = 156f, Cell = 6f;
        public const int CellsPerTile = 26;
        /// <summary>Tamanho de um ponto do mapa de sombras calculado no carregamento; mais grosso nos mapas muito grandes.</summary>
        public readonly float ShadeTexel;

        public struct Tree { public Vector3 Position; public Vector3 Scale; public float Yaw; public int Variant, Flora; public bool NearRoad; }
        public struct Rock { public Vector3 Position; public Vector3 Scale; public float Yaw, Shade; public int Shape; public bool Fine; }
        public struct Building { public Vector3 Center, Size; public bool House, Step; public Color Color; public int Seed; }

        public class Tile
        {
            public int X, Z;
            public readonly List<Tree> Trees = new List<Tree>();
            public readonly List<Rock> Rocks = new List<Rock>();
            public readonly List<Building> Buildings = new List<Building>();
            public readonly List<Props.Item> Items = new List<Props.Item>();
            public float Low, High;
            /// <summary>Região que manda no ladrilho (posição em Flora).</summary>
            public int Region;
        }

        /// <summary>Fichas que emprestam vegetação e pedras: uma por região no mundo aberto, ou só a do próprio mapa.</summary>
        public readonly MapInfo[] Flora;
        public int RegionAt(float x, float z) { return Track.Biomes == null ? 0 : Track.Biomes.At(x, z); }
        public MapInfo SheetAt(float x, float z) { return Flora[RegionAt(x, z)]; }

        public readonly TrackLayout Track;
        /// <summary>Faixas e cruzamentos do trânsito; nulo nos mapas sem cidade nem asfalto.</summary>
        public TrafficNet Roads { get; private set; }
        public readonly MapInfo Map;
        public readonly Tile[] Tiles;
        public readonly int Columns, Rows;
        public readonly int ShadeWidth, ShadeHeight;
        /// <summary>Luz do sol que chega ao chão: 255 = pleno sol, 0 = sombra. Calculada uma vez no carregamento.</summary>
        public byte[] Shade { get; private set; }

        readonly int cols, rows;
        readonly float originX, originZ;
        readonly float[] heights;
        float[] roofs; // topo dos prédios em cada célula, para esconder o que está atrás

        public WorldTiles(TrackLayout track) : this(track, true) { }

        /// <param name="now">Falso: quem chama termina o trabalho com Prepare, em pedaços, e a tela de carregamento não trava.</param>
        public WorldTiles(TrackLayout track, bool now)
        {
            Track = track;
            Map = track.Map;
            Flora = track.Biomes != null ? track.Biomes.Sheets : new[] { Map };
            Columns = Map.TilesX;
            Rows = Map.TilesZ;
            cols = Columns * CellsPerTile + 1;
            rows = Rows * CellsPerTile + 1;
            originX = Map.Center.x - Map.HalfX;
            originZ = Map.Center.y - Map.HalfZ;
            heights = new float[cols * rows];
            for (int i = 0; i < heights.Length; i++) heights[i] = float.MaxValue; // ainda não calculada
            Tiles = new Tile[Columns * Rows];
            for (int i = 0; i < Tiles.Length; i++) Tiles[i] = new Tile { X = i % Columns, Z = i / Columns };
            foreach (Tile t in Tiles) { Vector2 c = TileCenter(t); t.Region = RegionAt(c.x, c.y); }
            int dots = Columns * Rows > 400 ? 96 : 128;
            ShadeTexel = TileSize / dots;
            ShadeWidth = Columns * dots;
            ShadeHeight = Rows * dots;
            if (!now) return;
            IEnumerator<bool> all = Prepare();
            while (all.MoveNext()) { }
        }

        /// <summary>Espalha tudo pelo mapa e calcula alturas e sombras. Cada passo dura poucos milésimos de segundo.</summary>
        public IEnumerator<bool> Prepare()
        {
            // As alturas que as contas seguintes vão pedir, fila por fila.
            for (int j = 0; j < rows; j += 2)
            {
                for (int i = 0; i < cols; i += 2) Height(i, j);
                if (j % 8 == 0) { Done = 0.3f * j / rows; yield return true; }
            }
            if (TrafficNet.Fits(Map)) Roads = new TrafficNet(Track);
            yield return true;
            Done = 0.35f;
            PlanCity();
            yield return true;
            Props.Plan(this);
            yield return true;
            Done = 0.5f;
            IEnumerator<bool> trees = PlanTrees();
            while (trees.MoveNext()) yield return true;
            Done = 0.65f;
            PlanRocks();
            yield return true;
            for (int i = 0; i < Tiles.Length; i++) Limits(Tiles[i]);
            Done = 0.75f;
            Shade = new byte[ShadeWidth * ShadeHeight];
            IEnumerator<bool> sun = BakeSun(SkyModel.SunDirection, Shade);
            while (sun.MoveNext()) yield return true;
        }

        /// <summary>Quanto de Prepare já foi feito, de 0 a 1.</summary>
        public float Done { get; private set; }

        /// <summary>
        /// Empresta a memória da sombra para a próxima conta; Return devolve. Ela já está na placa de vídeo, e no mundo aberto são
        /// vários megabytes: um par de listas serve para o jogo inteiro, em vez de um novo a cada vez que o sol anda.
        /// </summary>
        public byte[] TakeShade() { byte[] s = Shade ?? new byte[ShadeWidth * ShadeHeight]; Shade = null; return s; }
        public void Return(byte[] shade) { Shade = shade; }

        // ------------------------------------------------------------ relevo
        float X(int i) { return originX + i * Cell; }
        float Z(int j) { return originZ + j * Cell; }

        /// <summary>Altura em um ponto da grade, calculada só quando alguém pergunta.</summary>
        float Height(int i, int j)
        {
            i = Mathf.Clamp(i, 0, cols - 1);
            j = Mathf.Clamp(j, 0, rows - 1);
            float h = heights[j * cols + i];
            if (h < float.MaxValue) return h;
            float lateral;
            return heights[j * cols + i] = Track.TerrainHeight(X(i), Z(j), out lateral);
        }

        public Vector2 TileCenter(Tile t) { return new Vector2(originX + (t.X + 0.5f) * TileSize, originZ + (t.Z + 0.5f) * TileSize); }
        public int TileIndex(float x, float z)
        {
            return Mathf.Clamp((int)((x - originX) / TileSize), 0, Columns - 1) + Columns * Mathf.Clamp((int)((z - originZ) / TileSize), 0, Rows - 1);
        }
        public bool Inside(float x, float z, float margin)
        {
            return x > originX + margin && z > originZ + margin && x < originX + Columns * TileSize - margin && z < originZ + Rows * TileSize - margin;
        }

        void Limits(Tile t)
        {
            t.Low = float.MaxValue;
            t.High = float.MinValue;
            for (int j = 0; j <= CellsPerTile; j += 2)
                for (int i = 0; i <= CellsPerTile; i += 2)
                {
                    float h = Height(t.X * CellsPerTile + i, t.Z * CellsPerTile + j);
                    t.Low = Mathf.Min(t.Low, h);
                    t.High = Mathf.Max(t.High, h);
                }
        }

        /// <param name="stride">1 = perto; 2 = longe, com um quarto dos triângulos.</param>
        /// <param name="into">Montador que já existe, para não gerar lixo de memória com o jogo andando.</param>
        public MeshBuilder Terrain(Tile t, int stride, MeshBuilder into = null)
        {
            MeshBuilder m = into ?? new MeshBuilder();
            m.Clear();
            m.Floor = true;
            int n = CellsPerTile / stride + 1;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++) Ground(m, t.X * CellsPerTile + i * stride, t.Z * CellsPerTile + j * stride, stride, 0f);
            Grid(m, n, n);
            // Saia em volta: tampa a fresta entre ladrilhos com detalhes diferentes.
            for (int side = 0; side < 4; side++)
            {
                int start = m.Vertices.Count;
                for (int k = 0; k < n; k++)
                {
                    int i = side == 0 ? k : side == 1 ? n - 1 : side == 2 ? n - 1 - k : 0, j = side == 0 ? 0 : side == 1 ? k : side == 2 ? n - 1 : n - 1 - k;
                    Ground(m, t.X * CellsPerTile + i * stride, t.Z * CellsPerTile + j * stride, stride, 0f);
                    Ground(m, t.X * CellsPerTile + i * stride, t.Z * CellsPerTile + j * stride, stride, 6f);
                    if (k == n - 1) continue;
                    int v = start + k * 2;
                    m.Triangles.Add(v); m.Triangles.Add(v + 2); m.Triangles.Add(v + 1);
                    m.Triangles.Add(v + 1); m.Triangles.Add(v + 2); m.Triangles.Add(v + 3);
                }
            }
            return m;
        }

        void Ground(MeshBuilder m, int gi, int gj, int stride, float drop)
        {
            float h = Height(gi, gj);
            Vector3 n = new Vector3(Height(gi - stride, gj) - Height(gi + stride, gj), 2f * Cell * stride, Height(gi, gj - stride) - Height(gi, gj + stride));
            // Vales ficam um pouco mais escuros: oclusão ambiente do relevo.
            float around = (Height(gi - 2, gj) + Height(gi + 2, gj) + Height(gi, gj - 2) + Height(gi, gj + 2)) * 0.25f;
            float x = X(gi), z = Z(gj);
            n = n / n.magnitude;
            // Alfa = primeiro chão; o que falta para 1 é o segundo (areia, rocha ou folhas caídas).
            m.Vertex(new Vector3(x, h - drop, z), n, new Vector2(x, z), new Color(0f, Mathf.Clamp(1f - (around - h) * 0.09f, 0.62f, 1f), 0f, 1f - Track.GroundBlend(x, z, 1f - n.y)));
        }

        /// <summary>Altura da malha do terreno, igual à dos triângulos que aparecem de perto.</summary>
        public float MeshHeight(float x, float z)
        {
            float fx = Mathf.Clamp((x - originX) / Cell, 0f, cols - 1.001f), fz = Mathf.Clamp((z - originZ) / Cell, 0f, rows - 1.001f);
            int i = (int)fx, j = (int)fz;
            fx -= i; fz -= j;
            float b = Height(i + 1, j), c = Height(i, j + 1);
            if (fx + fz <= 1f) { float a = Height(i, j); return a + (b - a) * fx + (c - a) * fz; }
            float d = Height(i + 1, j + 1);
            return d + (c - d) * (1f - fx) + (b - d) * (1f - fz);
        }

        /// <summary>Chão visível em qualquer ponto: estrada, rua, calçada, lago ou terreno.</summary>
        public float GroundHeight(float x, float z)
        {
            float distance, lateral, road, h = MeshHeight(x, z);
            if (Track.HasCity && Track.CityDistance(x, z) < 0f) h = Track.CityLevel + (Track.OnBlock(x, z) ? TrackLayout.Curb : StreetDrop);
            for (int i = 0; i < Track.Extra.Length; i++)
            {
                if (!Track.Extra[i].Near(x, z, TrackLayout.RoadMeshHalfWidth)) continue;
                Track.Extra[i].Project(x, z, out distance, out lateral, out road);
                if (Mathf.Abs(lateral) < TrackLayout.RoadMeshHalfWidth) h = Mathf.Max(h, Track.RoadSurface(Track.Extra[i], x, z, lateral, road));
            }
            Track.Project(x, z, out distance, out lateral, out road);
            if (Mathf.Abs(lateral) < TrackLayout.RoadMeshHalfWidth) h = Mathf.Max(h, Track.RoadSurface(Track, x, z, lateral, road));
            if (Map.Lake && Track.LakeDistance(x, z) < 1.1f) h = Mathf.Max(h, Track.LakeLevel);
            return h;
        }

        /// <summary>As ruas da cidade ficam um pouco abaixo da pista de corrida, que passa por cima delas.</summary>
        public const float StreetDrop = -0.10f;

        static void Grid(MeshBuilder m, int columns, int lines)
        {
            for (int j = 0; j < lines - 1; j++)
                for (int i = 0; i < columns - 1; i++)
                {
                    int a = j * columns + i, b = a + 1, c = a + columns, d = c + 1;
                    m.Triangles.Add(a); m.Triangles.Add(c); m.Triangles.Add(b);
                    m.Triangles.Add(b); m.Triangles.Add(c); m.Triangles.Add(d);
                }
        }

        // ------------------------------------------------------------ estradas
        static readonly float[] Across = { -10.5f, -9.6f, -8.8f, -8.1f, -7.3f, -6.4f, -5.4f, -4f, -2.6f, -1.3f, 0f, 1.3f, 2.6f, 4f, 5.4f, 6.4f, 7.3f, 8.1f, 8.8f, 9.6f, 10.5f };
        static readonly float[] AcrossFar = { -10.5f, -8.8f, -7.3f, -5.4f, 0f, 5.4f, 7.3f, 8.8f, 10.5f };

        public static int ChunksOf(RoadPath path) { int n = path.Closed ? path.Samples.Length : path.Samples.Length - 1; return (n + TrackLayout.ChunkSamples - 1) / TrackLayout.ChunkSamples; }

        /// <summary>Um pedaço de cerca de 96 m de estrada, com a versão simples para longe.</summary>
        public MeshBuilder Road(RoadPath path, int chunk, bool far, MeshBuilder into = null)
        {
            MeshBuilder m = into ?? new MeshBuilder();
            m.Clear();
            m.Floor = true;
            float[] across = far ? AcrossFar : Across;
            int start = chunk * TrackLayout.ChunkSamples, count = path.Closed ? path.Samples.Length : path.Samples.Length - 1;
            int length = Mathf.Min(TrackLayout.ChunkSamples, count - start), stride = far ? 4 : 1, lines = 0;
            for (int r = 0; r <= length; r = r < length && r + stride > length ? length : r + stride)
            {
                int i = start + r;
                float distance = i * path.Step - path.Start;
                for (int c = 0; c < across.Length; c++)
                {
                    float lateral = across[c], d = Mathf.Abs(lateral);
                    // A aba que mergulha no terreno recebe a luz do acostamento: com a inclinação dela mesma virava um risco escuro na beira.
                    float lit = Mathf.Clamp(lateral, -8.7f, 8.7f);
                    Vector3 along = RoadPoint(path, i + 1, lit) - RoadPoint(path, i - 1, lit), side = RoadPoint(path, i, lit + 0.4f) - RoadPoint(path, i, lit - 0.4f);
                    Vector3 n = Vector3.Cross(along, side);
                    float packed = 1f - Noise.SmoothStep(5.2f, 7f, d + 0.6f * Noise.Smooth(distance / 5f, lateral));
                    float ao = 1f - 0.22f * Noise.SmoothStep(5f, 6.4f, d) * (1f - Noise.SmoothStep(6.4f, 8f, d)) * Mathf.Min(1f, Map.Berm * 1.6f);
                    float patch = path == Track ? Track.RoadPatch(Mathf.Repeat(distance, path.Length), lateral) : 0f;
                    Vector3 p = RoadPoint(path, i, lateral);
                    m.Vertex(p, n / n.magnitude, new Vector2(lateral, distance), new Color(patch, ao, packed, 1f - Track.GroundBlend(p.x, p.z, 0f) * (1f - packed)));
                }
                lines++;
            }
            Grid(m, across.Length, lines);
            return m;
        }

        /// <summary>Ladrilhos que um pedaço de estrada atravessa.</summary>
        public void TilesOf(RoadPath path, int chunk, List<int> into)
        {
            into.Clear();
            int start = chunk * TrackLayout.ChunkSamples;
            float wide = 12f + path.Wide;
            for (int k = 0; k <= TrackLayout.ChunkSamples; k += 4)
            {
                int i = path.Closed ? (start + k) % path.Samples.Length : Mathf.Min(start + k, path.Samples.Length - 1);
                Vector3 p = path.Samples[i].Position;
                for (int c = 0; c < 4; c++)
                {
                    int t = TileIndex(p.x + (c % 2 * 2 - 1) * wide, p.z + (c / 2 * 2 - 1) * wide);
                    if (!into.Contains(t)) into.Add(t);
                }
            }
        }

        Vector3 RoadPoint(RoadPath path, int i, float lateral)
        {
            int n = path.Samples.Length;
            i = path.Closed ? (i % n + n) % n : Mathf.Clamp(i, 0, n - 1);
            RoadPath.Sample s = path.Samples[i];
            // Barranco irregular, como neve ou terra empurrada pela máquina.
            float d = Mathf.Abs(lateral), lump = Noise.SmoothStep(6.2f, 7.4f, d) * (1f - Noise.SmoothStep(8.9f, 9.6f, d)) * Mathf.Min(1f, Map.Berm * 1.4f);
            Vector3 p = s.Position + s.Right * path.Out(lateral);
            p.y = Track.RoadSurface(path, p.x, p.z, lateral, p.y, lump * 0.22f * Noise.Smooth(i * 0.42f, lateral * 0.8f + 30f));
            return p;
        }

        // ------------------------------------------------------------ lago e montanhas
        public MeshBuilder Lake() { return Lake(0); }

        /// <param name="index">0 = o lago do mapa; depois vêm os outros (MapInfo.Ponds).</param>
        public MeshBuilder Lake(int index)
        {
            Vector4 at = index == 0 ? new Vector4(Map.LakeCenter.x, Map.LakeCenter.y, Map.LakeRadius.x, Map.LakeRadius.y) : Map.Ponds[index - 1];
            MeshBuilder m = new MeshBuilder();
            const int rings = 10, sectors = 48;
            Vector3 center = new Vector3(at.x, Track.LakeLevel, at.y);
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= sectors; s++)
                {
                    float a = s * 2f * Mathf.PI / sectors, k = 1.3f * r / rings;
                    Vector3 p = center + new Vector3(Mathf.Sin(a) * at.z * k, 0f, Mathf.Cos(a) * at.w * k);
                    // R = neve soprada sobre o gelo perto da margem.
                    // Na água, R = quanto é raso.
                    m.Vertex(p, Vector3.up, new Vector2(p.x, p.z), new Color(Noise.SmoothStep(Map.Water ? 0.62f : 0.74f, 0.98f, Track.LakeDistance(p.x, p.z)), 1f, 0f, 1f));
                }
            Grid(m, sectors + 1, rings + 1);
            return m;
        }

        /// <summary>Mar até o horizonte, com a malha mais fina perto da praia. R = quanto é raso.</summary>
        public MeshBuilder Sea()
        {
            MeshBuilder m = new MeshBuilder();
            const int across = 26;
            int down = Mathf.Max(100, Mathf.CeilToInt(Map.HalfZ * 2f / 28f / 0.8f));
            for (int j = 0; j <= down; j++)
            {
                // Dentro do mapa, linhas a cada 16 m; fora dele, cada vez mais longe.
                float k = (j / (float)down - 0.5f) * 2f, z = Map.Center.y + (Mathf.Abs(k) < 0.8f ? k / 0.8f * Map.HalfZ : Mathf.Sign(k) * (Map.HalfZ + 2100f * (Mathf.Abs(k) - 0.8f) / 0.2f));
                float shore = Map.CoastLine - (Track.Coast(Map.CoastLine, z));
                for (int i = 0; i <= across; i++)
                {
                    float t = i / (float)across, off = 14f - 60f * t - 2700f * t * t * t * t;
                    m.Vertex(new Vector3(shore + off, Track.SeaLevel, z), Vector3.up, new Vector2(shore + off, z), new Color(Noise.SmoothStep(-46f, -1f, off), 1f, 0f, 1f));
                }
            }
            for (int j = 0; j < down; j++)
                for (int i = 0; i < across; i++)
                {
                    int a = j * (across + 1) + i, b = a + 1, c = a + across + 1, d = c + 1;
                    m.Triangles.Add(a); m.Triangles.Add(b); m.Triangles.Add(c);
                    m.Triangles.Add(b); m.Triangles.Add(d); m.Triangles.Add(c);
                }
            return m;
        }

        /// <summary>
        /// Montanhas do horizonte. Nascem por baixo da borda do terreno, na altura dele, e continuam o relevo para fora: não há vão nem
        /// degrau entre o mapa e o fundo.
        /// </summary>
        public MeshBuilder Mountains()
        {
            MeshBuilder m = new MeshBuilder();
            const int rings = 22;
            int sectors = Mathf.Clamp((int)((Map.HalfX + Map.HalfZ) * 4f / 42f), 180, 400);
            Vector3[] p = new Vector3[(sectors + 1) * (rings + 1)];
            Color[] ground = new Color[sectors + 1];
            float[] mix = Track.Biomes != null ? new float[Track.Biomes.Sheets.Length] : null;
            for (int s = 0; s <= sectors; s++)
            {
                Vector2 edge = Rim(s % sectors, sectors), way = (edge - Map.Center).normalized;
                ground[s] = Color.Lerp(Map.LooseA, Map.LooseB, 0.5f);
                if (mix != null)
                {
                    Track.Biomes.Weigh(edge.x, edge.y, mix);
                    Color sum = new Color(0f, 0f, 0f, 0f);
                    for (int k = 0; k < mix.Length; k++) sum += Color.Lerp(Track.Biomes.Sheets[k].LooseA, Track.Biomes.Sheets[k].LooseB, 0.5f) * mix[k];
                    ground[s] = sum;
                }
                ground[s].a = 1f;
                // O ponto mais baixo da borda até os vizinhos: a montanha nunca fura o terreno.
                float low = float.MaxValue;
                for (int k = -6; k <= 6; k++)
                {
                    Vector2 q = Rim((s % sectors) + k / 6f, sectors) - way * 2f;
                    low = Mathf.Min(low, MeshHeight(q.x, q.y));
                }
                for (int r = 0; r <= rings; r++)
                {
                    float t = r / (float)rings, away = r == 0 ? -26f : 2150f * Mathf.Pow((r - 1f) / (rings - 1f), 1.5f), x = edge.x + way.x * away, z = edge.y + way.y * away;
                    float lift = Noise.SmoothStep(0f, 900f, away), coast = Track.Coast(x, z);
                    float range = 0.6f + 0.4f * Noise.Smooth(way.x * 1.7f + 4f + Map.Offset, way.y * 1.7f + 8f);
                    float y = low - (r == 0 ? 9f : 0.6f) + Noise.SmoothStep(0f, 260f, away) * (Map.Range * 0.5f * Relief.Eroded(x / 520f + 2.7f, z / 520f) + 8f * Noise.Smooth(x / 120f, z / 120f))
                        + lift * range * Map.Peaks * (60f + 470f * Mathf.Pow(Noise.Ridged(x / 620f + 3f, z / 620f, 5), 1.8f));
                    // Horizonte aberto sobre o mar.
                    if (Map.Sea) y = Track.SeaLevel - 12f + (y - Track.SeaLevel + 12f) * Noise.SmoothStep(-20f, 60f, coast) * (1f - 0.9f * lift * (1f - Noise.SmoothStep(60f, 1100f, coast)));
                    p[r * (sectors + 1) + s] = new Vector3(x, y - (t > 0.9f ? 160f * (t - 0.9f) / 0.1f : 0f), z);
                }
            }
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= sectors; s++)
                {
                    int i = r * (sectors + 1) + s;
                    Vector3 across = p[r * (sectors + 1) + (s + 1) % sectors] - p[r * (sectors + 1) + (s + sectors - 1) % sectors];
                    Vector3 outward = p[Mathf.Min(r + 1, rings) * (sectors + 1) + s] - p[Mathf.Max(r - 1, 0) * (sectors + 1) + s];
                    Vector3 n = Vector3.Cross(outward, across);
                    // No pé, a cor do chão vizinho; a pedra e a neve (UV) entram aos poucos, senão a borda do mapa vira um risco.
                    float away = r < 2 ? 0f : 2150f * Mathf.Pow((r - 1f) / (rings - 1f), 1.5f), bare = Noise.SmoothStep(20f, 380f, away);
                    Color stone = new Color(Mathf.Min(1f, 0.27f * Map.Stone.r), Mathf.Min(1f, 0.28f * Map.Stone.g), Mathf.Min(1f, 0.32f * Map.Stone.b), 1f);
                    m.Vertex(p[i], n / n.magnitude, new Vector2(Noise.SmoothStep(60f, 620f, away), 0f), Color.Lerp(ground[s], stone, bare));
                }
            Grid(m, sectors + 1, rings + 1);
            return m;
        }

        /// <summary>Ponto da borda do mapa, dando a volta em sentido horário a partir do norte.</summary>
        Vector2 Rim(float s, int sectors)
        {
            float a = s * 2f * Mathf.PI / sectors, dx = Mathf.Sin(a), dz = Mathf.Cos(a);
            float k = Mathf.Min(Map.HalfX / Mathf.Max(Mathf.Abs(dx), 1e-5f), Map.HalfZ / Mathf.Max(Mathf.Abs(dz), 1e-5f));
            return new Vector2(Map.Center.x + dx * k, Map.Center.y + dz * k);
        }

        // ------------------------------------------------------------ plantio
        public float ExtraDistance(float x, float z)
        {
            float best = 9999f, d, l, h;
            for (int i = 0; i < Track.Extra.Length; i++) { if (!Track.Extra[i].Near(x, z, 60f)) { best = Mathf.Min(best, 60f); continue; } Track.Extra[i].Project(x, z, out d, out l, out h); best = Mathf.Min(best, Mathf.Abs(l)); }
            return best;
        }

        /// <summary>Árvores nas calçadas das ruas por onde a corrida não passa.</summary>
        void PlanAvenueTrees()
        {
            const float half = MapInfo.Street * 0.5f - MapInfo.StreetHalf;
            for (int i = 0; i < Map.CityBlocks * Map.CityBlocks * 8; i++)
            {
                int bx = i / 8 % Map.CityBlocks, bz = i / 8 / Map.CityBlocks, seed = i * 7 + 3;
                if (Noise.Hash(seed, 560) > 0.62f) continue;
                float a = i % 8 / 2 * Mathf.PI * 0.5f;
                Vector3 outward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), p = new Vector3(Map.CityMin.x + (bx + 0.5f) * MapInfo.Street, Track.CityLevel + TrackLayout.Curb, Map.CityMin.y + (bz + 0.5f) * MapInfo.Street)
                    + outward * (half - 1.1f) + new Vector3(outward.z, 0f, -outward.x) * (i % 2 == 0 ? -10.5f : 3.6f);
                float d, l, h, size = 0.50f + 0.16f * Noise.Hash(seed, 561);
                Track.Project(p.x, p.z, out d, out l, out h);
                if (Mathf.Abs(l) < 17f) continue;
                Tiles[TileIndex(p.x, p.z)].Trees.Add(new Tree { Position = p, Scale = new Vector3(size * 0.92f, size, size * 0.92f), Yaw = Noise.Hash(seed, 562) * 6.28f, Variant = i % Vegetation.Variants, Flora = RegionAt(p.x, p.z), NearRoad = true });
            }
        }

        IEnumerator<bool> PlanTrees()
        {
            if (Track.HasCity) PlanAvenueTrees();
            const float step = 8.5f;
            float spanX = Columns * TileSize - 28f, spanZ = Rows * TileSize - 28f;
            int across = (int)(spanX / step), down = (int)(spanZ / step);
            for (int j = 0; j < down; j++)
            {
                if (j % 6 == 5) yield return true;
                for (int i = 0; i < across; i++)
                {
                    float x = originX + 14f + (i + Noise.Hash(i, j)) * step, z = originZ + 14f + (j + Noise.Hash(i + 977, j)) * step;
                    // O sorteio mais barato vem primeiro: a maioria dos pontos nem consulta a estrada.
                    float density = Noise.Smooth(x / 85f + 11f, z / 85f) * 0.62f + Noise.Smooth(x / 30f, z / 30f + 6f) * 0.3f;
                    float chance = Mathf.Clamp01(0.10f + density * 0.95f), luck = Noise.Hash(i, j + 4211);
                    if (luck > chance * 0.8f) continue;
                    int region = Track.Biomes == null ? 0 : Track.Biomes.Pick(x, z, Noise.Hash(i + 61, j + 1733));
                    MapInfo sheet = Flora[region];
                    chance *= sheet.TreeDensity;
                    if (luck > chance * 0.62f) continue;
                    float distance, lateral = RoadField.Far, road, away = Track.RoadDistance(x, z);
                    bool wild = away > TrackLayout.Wild;
                    // Longe das estradas o bosque é mais ralo, e para onde a serra fica íngreme.
                    if (wild && luck > chance * 0.27f) continue;
                    if (!wild) Track.Project(x, z, out distance, out lateral, out road);
                    float d = Mathf.Abs(lateral), extra = wild ? 9999f : ExtraDistance(x, z);
                    if (d < 13f || extra < 12.5f || Map.Lake && Track.LakeDistance(x, z) < 1.25f || Track.Coast(x, z) < 12f || Track.CityDistance(x, z) < 8f) continue;
                    // Bosques separados por campo aberto; mais árvores perto da pista, menos no fundo.
                    if (Track.Extra.Length > 0) d = Mathf.Min(d, extra);
                    if (luck > chance * (d < 60f ? 0.62f : d < 150f ? 0.42f : 0.27f)) continue;
                    if (NearHouse(x, z) || !Free(x, z, 1.5f)) continue;
                    // Nada de árvore pendurada em paredão, e coqueiro gosta de praia.
                    float h = MeshHeight(x, z);
                    if ((sheet.Mesa > 0f || away > 90f) && Mathf.Abs(MeshHeight(x + 4f, z) - MeshHeight(x - 4f, z)) + Mathf.Abs(MeshHeight(x, z + 4f) - MeshHeight(x, z - 4f)) > (sheet.Mesa > 0f ? 5f : 13f)) continue;
                    float scale = 0.72f + 0.75f * Noise.Hash(i + 5, j + 99);
                    Tiles[TileIndex(x, z)].Trees.Add(new Tree
                    {
                        Position = new Vector3(x, h - 0.25f, z), Flora = region, Variant = (int)(Noise.Hash(i + 31, j + 7) * 3.99f), Yaw = Noise.Hash(i, j + 17) * 6.28f,
                        Scale = new Vector3(scale, scale * (0.9f + 0.3f * Noise.Hash(i + 3, j)), scale), NearRoad = d < 48f
                    });
                }
            }
            // Moitas na beira de cada estrada: enchem o que aparece de perto. São só enfeite, o carro passa por cima.
            yield return true;
            PlanShrubs(Track, 0);
            for (int i = 0; i < Track.Extra.Length; i++)
            {
                yield return true;
                PlanShrubs(Track.Extra[i], (i + 1) * 100003);
            }
            yield return true;
        }

        void PlanShrubs(RoadPath path, int salt)
        {
            // Capim: canteiros encostados na pista e uma segunda fila mais solta.
            for (float d = 0f; Map.Grass > 0f && d < path.Length; d += Map.Explore ? 5.2f : 3.6f)
                for (int row = 0; row < 4; row++)
                {
                    int k = (int)(d * 10f) + row * 50000 + salt, side = row % 2 * 2 - 1;
                    if (Noise.Hash(k, 311) > (row < 2 ? 0.85f : 0.55f) * (0.65f + 0.6f * Noise.Smooth(d / 19f + row * 9f, 3f))) continue;
                    RoadPath.Sample s = path.At(d + 2f * Noise.Hash(k, 312));
                    float reach = row < 2 ? 10.1f + 1.6f * Noise.Hash(k, 313) : 14f + 8f * Noise.Hash(k, 313), x = s.Position.x + s.Right.x * path.Out(side * reach), z = s.Position.z + s.Right.z * path.Out(side * reach), distance, lateral, road;
                    Track.Project(x, z, out distance, out lateral, out road);
                    if (Mathf.Abs(lateral) < 9.9f || ExtraDistance(x, z) < 11f || Track.CityDistance(x, z) < 4f || Track.Coast(x, z) < 40f || Map.Lake && Track.LakeDistance(x, z) < 1.12f || !Inside(x, z, 14f) || Track.GroundBlend(x, z, 0f) > 0.7f && Map.Blend != Blend.Patches) continue;
                    int region = RegionAt(x, z);
                    if (Noise.Hash(k, 317) > Flora[region].Grass) continue;
                    float size = 0.75f + 0.5f * Noise.Hash(k, 314);
                    // Os tufos seguem o chão: um canteiro em ladeira forte ficaria flutuando.
                    float low = 99999f, high = -99999f;
                    for (int c = 0; c < 4; c++) { float g = GroundHeight(x + (c % 2 * 2 - 1) * 1.4f * size, z + (c / 2 * 2 - 1) * 1.4f * size); low = Mathf.Min(low, g); high = Mathf.Max(high, g); }
                    if (high - low > 0.55f) continue;
                    Tiles[TileIndex(x, z)].Trees.Add(new Tree { Position = new Vector3(x, low * 0.6f + high * 0.4f - 0.03f, z), Flora = region, Variant = Vegetation.Variants + Vegetation.Shrubs + k % Vegetation.Tufts, Yaw = Noise.Hash(k, 315) * 6.28f, Scale = new Vector3(size, size, size) });
                }
            if (Map.Shrubs <= 0f) return;
            for (float d = 0f; d < path.Length; d += Map.Explore ? 5f : 3.4f)
                for (int side = -1; side <= 1; side += 2)
                {
                    int k = (int)(d * 10f) + (side + 1) * 40000 + salt;
                    float clump = 0.5f + 0.5f * Noise.Smooth(d / 26f + side * 40f, 7f);
                    if (Noise.Hash(k, 301) > clump) continue;
                    RoadPath.Sample s = path.At(d);
                    float reach = 10.6f + 17f * Mathf.Pow(Noise.Hash(k, 302), 1.6f), size = 0.7f + 0.9f * Noise.Hash(k, 303);
                    float x = s.Position.x + s.Right.x * path.Out(side * reach), z = s.Position.z + s.Right.z * path.Out(side * reach), distance, lateral, road;
                    Track.Project(x, z, out distance, out lateral, out road);
                    if (Mathf.Abs(lateral) < 10.2f || ExtraDistance(x, z) < 11f || Track.CityDistance(x, z) < 6f || Track.Coast(x, z) < 14f || Map.Lake && Track.LakeDistance(x, z) < 1.1f || !Free(x, z, 0.8f) || !Inside(x, z, 14f)) continue;
                    int region = RegionAt(x, z);
                    if (Noise.Hash(k, 301) > clump * Flora[region].Shrubs) continue;
                    Tiles[TileIndex(x, z)].Trees.Add(new Tree { Position = new Vector3(x, GroundHeight(x, z) - 0.08f, z), Flora = region, Variant = Vegetation.Variants + k % Vegetation.Shrubs, Yaw = Noise.Hash(k, 304) * 6.28f, Scale = new Vector3(size, size * (0.75f + 0.4f * Noise.Hash(k, 305)), size) });
                }
        }

        readonly List<Vector3> taken = new List<Vector3>();

        /// <summary>Reserva um círculo (x, z, raio) onde nada mais é plantado.</summary>
        public void Take(float x, float z, float radius) { taken.Add(new Vector3(x, z, radius)); }

        public bool Free(float x, float z, float radius)
        {
            for (int i = 0; i < taken.Count; i++)
            {
                float dx = taken[i].x - x, dz = taken[i].y - z, r = taken[i].z + radius;
                if (dx * dx + dz * dz < r * r) return false;
            }
            return true;
        }

        void PlanRocks()
        {
            const float step = 25f;
            int across = (int)(Columns * TileSize / step), down = (int)(Rows * TileSize / step);
            for (int j = 0; j < down; j++)
                for (int i = 0; i < across; i++)
                {
                    float x = originX + (i + Noise.Hash(i + 400, j)) * step, z = originZ + (j + Noise.Hash(i, j + 400)) * step;
                    float distance, lateral = RoadField.Far, road;
                    bool wild = Track.RoadDistance(x, z) > TrackLayout.Wild;
                    if (!wild) Track.Project(x, z, out distance, out lateral, out road);
                    float d = Mathf.Abs(lateral), lake = Map.Lake ? Track.LakeDistance(x, z) : 9f;
                    bool shore = lake > 1.02f && lake < 1.3f;
                    if (d < 14.5f || lake < 1.02f || Noise.Hash(i + 9, j + 900) > (shore ? 0.75f : Map.Explore ? 0.34f : Map.RockChance)) continue;
                    if (Map.Explore && !shore && Noise.Hash(i + 9, j + 900) > SheetAt(x, z).RockChance) continue;
                    if (!wild && ExtraDistance(x, z) < 14f || Track.CityDistance(x, z) < 10f || NearHouse(x, z) || !Free(x, z, 2f) || Track.Coast(x, z) < -6f) continue;
                    float size = 0.6f + 1.9f * Mathf.Pow(Noise.Hash(i + 70, j), 2f);
                    Tiles[TileIndex(x, z)].Rocks.Add(new Rock
                    {
                        Position = new Vector3(x, MeshHeight(x, z) - size * 0.15f, z), Yaw = Noise.Hash(i, j) * 6.28f, Shape = (i * 7 + j) % 6, Shade = 0.85f + 0.3f * Noise.Hash(i + 1, j + 1),
                        Scale = new Vector3(size, size * (0.6f + 0.5f * Noise.Hash(i + 2, j)), size * (0.8f + 0.5f * Noise.Hash(i, j + 3))), Fine = d < 45f || shore
                    });
                }
        }

        MeshBuilder[] fineRocks, plainRocks;

        /// <summary>Pedras do ladrilho em uma malha só; nulo quando não há nenhuma.</summary>
        public MeshBuilder Rocks(Tile t)
        {
            if (t.Rocks.Count == 0) return null;
            if (fineRocks == null)
            {
                fineRocks = new MeshBuilder[6];
                plainRocks = new MeshBuilder[6];
                for (int i = 0; i < 6; i++) { fineRocks[i] = Vegetation.Rock(i, true); plainRocks[i] = Vegetation.Rock(i, false); }
            }
            MeshBuilder m = new MeshBuilder();
            foreach (Rock r in t.Rocks) m.Append((r.Fine ? fineRocks : plainRocks)[r.Shape], r.Position, r.Yaw, r.Scale, r.Shade);
            MapInfo sheet = Flora[t.Region];
            if (sheet.Stone != Color.white)
                for (int i = 0; i < m.Colors.Count; i++) { Color c = m.Colors[i]; m.Colors[i] = new Color(Mathf.Min(1f, c.r * sheet.Stone.r), Mathf.Min(1f, c.g * sheet.Stone.g), Mathf.Min(1f, c.b * sheet.Stone.b), c.a); }
            return m;
        }

        /// <summary>Todas as árvores do ladrilho como cartões; nulo quando não há nenhuma.</summary>
        public MeshBuilder Cards(Tile t)
        {
            MeshBuilder m = new MeshBuilder();
            foreach (Tree k in t.Trees) if (k.Variant < Vegetation.Variants) Vegetation.Card(m, Flora[k.Flora].Trees, k.Variant, k.Position, k.Yaw, k.Scale); // moita não aparece de longe
            return m.Vertices.Count == 0 ? null : m;
        }

        // ------------------------------------------------------------ cidade e casas
        static readonly Color[] Walls =
        {
            new Color(0.62f, 0.55f, 0.48f, 1f), new Color(0.50f, 0.30f, 0.24f, 1f), new Color(0.70f, 0.68f, 0.63f, 1f), new Color(0.42f, 0.46f, 0.50f, 1f), new Color(0.66f, 0.52f, 0.36f, 1f), new Color(0.36f, 0.42f, 0.40f, 1f)
        };
        readonly List<Vector3> houses = new List<Vector3>();

        public bool NearHouse(float x, float z)
        {
            for (int i = 0; i < houses.Count; i++) if ((houses[i].x - x) * (houses[i].x - x) + (houses[i].z - z) * (houses[i].z - z) < 14f * 14f) return true;
            return false;
        }

        /// <summary>O quarteirão do parque não tem prédios.</summary>
        public static bool IsPark(int bx, int bz) { return bx == 3 && (bz == 1 || bz == 6); }

        void PlanCity()
        {
            roofs = new float[0];
            if (Track.HasCity) PlanTowers();
            PlanHouses();
        }

        void PlanTowers()
        {
            roofs = new float[(cols - 1) * (rows - 1)];
            float middle = Map.CityBlocks * 0.5f;
            for (int bz = 0; bz < Map.CityBlocks; bz++)
                for (int bx = 0; bx < Map.CityBlocks; bx++)
                {
                    if (IsPark(bx, bz)) continue;
                    float x0 = Map.CityMin.x + bx * MapInfo.Street + 12f, z0 = Map.CityMin.y + bz * MapInfo.Street + 12f;
                    float far = Mathf.Max(Mathf.Abs(bx + 0.5f - middle), Mathf.Abs(bz + 0.5f - middle)) / middle; // 0 no centro, 1 na borda
                    for (int k = 0; k < 16; k++)
                    {
                        int u = k % 4, v = k / 4, seed = bx * 64 + bz * 1024 + k;
                        if (u > 0 && u < 3 && v > 0 && v < 3 || Noise.Hash(seed, 5) > 0.93f) continue;
                        float w = 14.5f + 3.2f * Noise.Hash(seed, 1), l = 14.5f + 3.2f * Noise.Hash(seed, 2);
                        int floors = 2 + (int)((1f - 0.72f * far) * 11f * Map.CityTall * Mathf.Pow(Noise.Hash(seed, 3), 1.4f));
                        float h = floors * 3.2f + 0.9f;
                        // Encosta na calçada, sem recuo.
                        float cx = x0 + (u == 0 ? w * 0.5f : u == 3 ? 72f - w * 0.5f : u * 18f + 9f), cz = z0 + (v == 0 ? l * 0.5f : v == 3 ? 72f - l * 0.5f : v * 18f + 9f);
                        Add(new Building { Center = new Vector3(cx, Track.CityLevel + h * 0.5f, cz), Size = new Vector3(w, h, l), Color = Walls[(int)(Noise.Hash(seed, 4) * 5.99f)], Seed = seed, Step = Steps(h, seed) });
                    }
                }
        }

        void PlanHouses()
        {
            // Casas de sítio espalhadas pelo campo, com a porta para a estrada.
            int tries = Map.Explore ? 420 : 60, villages = PlanVillages();
            for (int k = 0; k < tries && houses.Count < Map.Houses + villages; k++)
            {
                RoadPath path = (Map.Explore ? k % 4 != 0 : k % 3 == 2) && Track.Extra.Length > 0 ? (RoadPath)Track.Extra[(Map.Explore ? k * 7 : k / 3) % Track.Extra.Length] : Track;
                RoadPath.Sample s = path.At((Map.Explore ? Noise.Hash(k, 61) : (k + 0.5f * Noise.Hash(k, 61)) / 60f) * path.Length);
                float side = Noise.Hash(k, 62) < 0.5f ? -1f : 1f, away = 25f + 16f * Noise.Hash(k, 63);
                Vector3 p = s.Position + s.Right * path.Out(side * away);
                float d, l, h;
                Track.Project(p.x, p.z, out d, out l, out h);
                if (Mathf.Abs(l) < 22f || ExtraDistance(p.x, p.z) < 22f || Track.CityDistance(p.x, p.z) < 40f || Track.Coast(p.x, p.z) < 45f || Map.Lake && Track.LakeDistance(p.x, p.z) < 1.3f || !Inside(p.x, p.z, 40f)) continue;
                float low = 9999f, high = -9999f;
                for (int c = 0; c < 4; c++) { float g = MeshHeight(p.x + (c % 2 * 2 - 1) * 6f, p.z + (c / 2 * 2 - 1) * 5f); low = Mathf.Min(low, g); high = Mathf.Max(high, g); }
                if (high - low > 1.6f || NearHouse(p.x, p.z)) continue;
                Settle(p, high, Mathf.Abs(s.Right.x) > 0.7f, k);
            }
        }

        void Settle(Vector3 p, float high, bool turned, int k)
        {
            houses.Add(p);
            Theme theme = SheetAt(p.x, p.z).Theme;
            Add(new Building { Center = new Vector3(p.x, high + 1.3f, p.z), Size = new Vector3(turned ? 8f : 11f, 3.8f, turned ? 11f : 8f), House = true, Color = theme == Theme.Coast ? new Color(0.78f, 0.77f, 0.73f, 1f) : theme == Theme.Autumn || theme == Theme.Snow ? new Color(0.34f, 0.21f, 0.12f, 1f) : Walls[k % 5], Seed = k });
        }

        /// <summary>Vilas: casas em fila dos dois lados da estrada mais próxima do ponto pedido.</summary>
        int PlanVillages()
        {
            for (int v = 0; v < Map.Villages.Length; v++)
            {
                Vector3 at = Map.Villages[v];
                RoadPath path = null;
                float best = 160f, along = 0f, d, l, h;
                for (int i = -1; i < Track.Extra.Length; i++)
                {
                    RoadPath r = i < 0 ? (RoadPath)Track : Track.Extra[i];
                    if (!r.Near(at.x, at.y, best)) continue;
                    r.Project(at.x, at.y, out d, out l, out h);
                    if (Mathf.Abs(l) < best) { best = Mathf.Abs(l); along = d; path = r; }
                }
                if (path == null) continue;
                // Do meio para as pontas, até juntar todas ou a vila ficar comprida demais.
                for (int k = 0, built = 0; k < 44 && built < (int)at.z; k++)
                {
                    float off = (k / 4 + 0.5f) * 24f * (k / 2 % 2 == 0 ? 1f : -1f) + 6f * (Noise.Hash(k, v + 71) - 0.5f), side = k % 2 == 0 ? 1f : -1f;
                    if (along + off < 30f || along + off > path.Length - 30f) continue;
                    RoadPath.Sample s = path.At(along + off);
                    Vector3 p = s.Position + s.Right * path.Out(side * (23f + 5f * Noise.Hash(k, v + 72)));
                    if (!Lot(p, 3.2f, out h)) continue;
                    Settle(p, h, Mathf.Abs(s.Right.x) > 0.7f, 1000 + v * 64 + k);
                    built++;
                }
            }
            return houses.Count;
        }

        /// <summary>Terreno livre para uma casa; "high" é o canto mais alto dela.</summary>
        bool Lot(Vector3 p, float slope, out float high)
        {
            float d, l, h, low = 9999f;
            high = -9999f;
            Track.Project(p.x, p.z, out d, out l, out h);
            if (Mathf.Abs(l) < 20f || ExtraDistance(p.x, p.z) < 20f || Track.CityDistance(p.x, p.z) < 40f || Track.Coast(p.x, p.z) < 45f || Map.Lake && Track.LakeDistance(p.x, p.z) < 1.3f || !Inside(p.x, p.z, 40f) || NearHouse(p.x, p.z)) return false;
            for (int c = 0; c < 4; c++) { float g = MeshHeight(p.x + (c % 2 * 2 - 1) * 6f, p.z + (c / 2 * 2 - 1) * 5f); low = Mathf.Min(low, g); high = Mathf.Max(high, g); }
            return high - low <= slope;
        }

        void Add(Building b)
        {
            Tiles[TileIndex(b.Center.x, b.Center.z)].Buildings.Add(b);
            if (b.House) return;
            if (!b.Step) { Cover(b.Center, b.Size); return; }
            Building under, over;
            Volumes(b, out under, out over);
            Cover(under.Center, under.Size);
            Cover(over.Center, over.Size);
        }

        /// <summary>Prédio alto em dois volumes: a torre recua em cima de uma base mais larga.</summary>
        static bool Steps(float height, int seed) { return height > 18f && Noise.Hash(seed, 24) < 0.42f; }

        /// <summary>Altura da base, em andares inteiros.</summary>
        static float Shelf(Building b) { return Mathf.Floor(b.Size.y * (0.35f + 0.25f * Noise.Hash(b.Seed, 25)) / 3.2f) * 3.2f + 0.9f; }

        /// <summary>A base e a torre de um prédio em dois volumes.</summary>
        public static void Volumes(Building b, out Building under, out Building over)
        {
            float low = Shelf(b);
            under = over = b;
            under.Center = b.Center + Vector3.down * ((b.Size.y - low) * 0.5f);
            under.Size = new Vector3(b.Size.x, low, b.Size.z);
            over.Size = new Vector3(b.Size.x * (0.60f + 0.14f * Noise.Hash(b.Seed, 26)), b.Size.y - low + 0.7f, b.Size.z * (0.60f + 0.14f * Noise.Hash(b.Seed, 27)));
            over.Center = new Vector3(b.Center.x + (Noise.Hash(b.Seed, 28) - 0.5f) * (b.Size.x - over.Size.x) * 0.6f, b.Center.y + (b.Size.y - over.Size.y) * 0.5f, b.Center.z + (Noise.Hash(b.Seed, 29) - 0.5f) * (b.Size.z - over.Size.z) * 0.6f);
        }

        void Cover(Vector3 center, Vector3 size)
        {
            // Só células totalmente dentro do prédio contam para esconder o que está atrás.
            int i0 = Mathf.CeilToInt((center.x - size.x * 0.5f - originX) / Cell), i1 = Mathf.FloorToInt((center.x + size.x * 0.5f - originX) / Cell);
            int j0 = Mathf.CeilToInt((center.z - size.z * 0.5f - originZ) / Cell), j1 = Mathf.FloorToInt((center.z + size.z * 0.5f - originZ) / Cell);
            for (int j = j0; j < j1; j++) for (int i = i0; i < i1; i++) roofs[j * (cols - 1) + i] = center.y + size.y * 0.5f;
        }

        /// <summary>Prédios, calçadas e postes que pertencem ao ladrilho; UV em janelas (x) e andares (y), negativo = parede lisa.</summary>
        public MeshBuilder City(Tile t)
        {
            MeshBuilder m = new MeshBuilder();
            foreach (Building b in t.Buildings) if (b.House) Props.House(this, m, b); else Tower(m, b);
            if (Track.HasCity)
                for (int bz = 0; bz < Map.CityBlocks; bz++)
                    for (int bx = 0; bx < Map.CityBlocks; bx++)
                    {
                        float x = Map.CityMin.x + (bx + 0.5f) * MapInfo.Street, z = Map.CityMin.y + (bz + 0.5f) * MapInfo.Street;
                        if (Tiles[TileIndex(x, z)] == t) Block(m, x, z, IsPark(bx, bz));
                    }
            return m.Vertices.Count == 0 ? null : m;
        }

        /// <summary>Pontos do contorno de um quarteirão, com cantos redondos, em sentido horário visto de cima.</summary>
        static List<Vector3> Outline(float x, float z, float half, float radius, float y)
        {
            List<Vector3> o = new List<Vector3>();
            for (int c = 0; c < 4; c++)
            {
                float sx = c == 0 || c == 1 ? 1f : -1f, sz = c == 0 || c == 3 ? 1f : -1f;
                for (int k = 0; k <= 5; k++)
                {
                    float a = (c * 90f + k * 18f) * Mathf.Deg2Rad;
                    o.Add(new Vector3(x + sx * (half - radius) + Mathf.Sin(a) * radius, y, z + sz * (half - radius) + Mathf.Cos(a) * radius));
                }
            }
            return o;
        }

        static readonly Color Pavement = new Color(0.55f, 0.54f, 0.52f, 1f), Lawn = new Color(0.36f, 0.44f, 0.20f, 1f);
        static readonly Vector2 Plain = new Vector2(-1f, -1f);

        void Block(MeshBuilder m, float x, float z, bool park)
        {
            const float half = MapInfo.Street * 0.5f - MapInfo.StreetHalf;
            float top = Track.CityLevel + TrackLayout.Curb;
            m.Uv = Plain;
            List<Vector3> edge = Outline(x, z, half, TrackLayout.BlockCorner, top);
            Vector3 center = new Vector3(x, top, z), down = Vector3.down * 0.6f;
            for (int i = 0; i < edge.Count; i++)
            {
                Vector3 a = edge[i], b = edge[(i + 1) % edge.Count];
                m.Triangle(center, a, b, Pavement);
                m.Quad(b + down, b, a, a + down, new Color(0.66f, 0.65f, 0.62f, 0.8f)); // meio-fio, virado para a rua
            }
            if (park)
            {
                List<Vector3> lawn = Outline(x, z, half - 4f, 9f, top + 0.05f);
                for (int i = 0; i < lawn.Count; i++) m.Triangle(center + Vector3.up * 0.05f, lawn[i], lawn[(i + 1) % lawn.Count], Lawn);
                m.Cylinder(center, center + Vector3.up * 0.7f, 5f, 5f, 16, Pavement, new Color(0.25f, 0.42f, 0.50f, 1f));
                m.Cylinder(center, center + Vector3.up * 2.4f, 0.7f, 0.4f, 8, Pavement, Pavement);
            }
        }

        // ------------------------------------------------------------ luzes da noite
        /// <summary>Pontos de luz por ladrilho: metade no mundo aberto, onde a textura ficaria grande demais para o celular.</summary>
        int GlowDots { get { return Columns * Rows > 400 ? 32 : 64; } }
        public int GlowWidth { get { return Columns * GlowDots; } }
        public int GlowHeight { get { return Rows * GlowDots; } }

        /// <summary>Luz de postes e letreiros no chão, calculada no carregamento: 4 bytes por ponto de 2,4 m. Só nos mapas noturnos.</summary>
        public byte[] BakeLamps()
        {
            int w = GlowWidth, h = GlowHeight;
            float texel = TileSize / GlowDots;
            float[] sum = new float[w * h * 3];
            List<Props.Lamp> lamps = new List<Props.Lamp>(Props.Lamps(this));
            Props.StreetLamps(this, lamps);
            foreach (Props.Lamp l in lamps)
            {
                int i0 = Mathf.Max(0, (int)((l.Position.x - l.Radius - originX) / texel)), i1 = Mathf.Min(w - 1, (int)((l.Position.x + l.Radius - originX) / texel));
                int j0 = Mathf.Max(0, (int)((l.Position.z - l.Radius - originZ) / texel)), j1 = Mathf.Min(h - 1, (int)((l.Position.z + l.Radius - originZ) / texel));
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        float dx = (originX + (i + 0.5f) * texel - l.Position.x) / l.Radius, dz = (originZ + (j + 0.5f) * texel - l.Position.z) / l.Radius, q = 1f - dx * dx - dz * dz;
                        if (q <= 0f) continue;
                        q = q * q * q * l.Power;
                        int o = (j * w + i) * 3;
                        sum[o] += l.Color.r * q; sum[o + 1] += l.Color.g * q; sum[o + 2] += l.Color.b * q;
                    }
            }
            byte[] map = new byte[w * h * 4];
            for (int i = 0; i < w * h; i++)
            {
                for (int k = 0; k < 3; k++) map[i * 4 + k] = (byte)(255f * Mathf.Clamp01(1f - Mathf.Exp(-sum[i * 3 + k])));
                map[i * 4 + 3] = 255;
            }
            return map;
        }

        void Tower(MeshBuilder m, Building b)
        {
            if (b.Step)
            {
                Building under, over;
                Volumes(b, out under, out over);
                Volume(m, under, false);
                Volume(m, over, true);
                return;
            }
            Volume(m, b, true);
        }

        void Volume(MeshBuilder m, Building b, bool engine)
        {
            Vector3 lo = b.Center - b.Size * 0.5f, hi = b.Center + b.Size * 0.5f;
            Vector3 a = new Vector3(lo.x, lo.y, lo.z), c = new Vector3(hi.x, lo.y, lo.z), d = new Vector3(hi.x, lo.y, hi.z), e = new Vector3(lo.x, lo.y, hi.z);
            Wall(m, c, a, b); Wall(m, d, c, b); Wall(m, e, d, b); Wall(m, a, e, b);
            m.Uv = Plain;
            float roof = hi.y - 0.7f;
            Color top = new Color(0.36f, 0.35f, 0.34f, 0.85f);
            m.Quad(new Vector3(lo.x, roof, lo.z), new Vector3(lo.x, roof, hi.z), new Vector3(hi.x, roof, hi.z), new Vector3(hi.x, roof, lo.z), top);
            // Mureta por dentro e casa de máquinas: quebram a silhueta de caixa.
            float x0 = lo.x + 0.3f, x1 = hi.x - 0.3f, z0 = lo.z + 0.3f, z1 = hi.z - 0.3f, y = hi.y;
            Vector3[] outer = { new Vector3(lo.x, y, lo.z), new Vector3(lo.x, y, hi.z), new Vector3(hi.x, y, hi.z), new Vector3(hi.x, y, lo.z) };
            Vector3[] inner = { new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0) };
            Vector3 drop = Vector3.down * 0.7f;
            for (int i = 0; i < 4; i++)
            {
                int n = (i + 1) % 4;
                m.Quad(outer[i], outer[n], inner[n], inner[i], b.Color);
                m.Quad(inner[i], inner[n], inner[n] + drop, inner[i] + drop, b.Color);
            }
            if (!engine) return;
            float w = 3f + 2f * Noise.Hash(b.Seed, 21), px = (Noise.Hash(b.Seed, 22) - 0.5f) * (b.Size.x - w - 2f), pz = (Noise.Hash(b.Seed, 23) - 0.5f) * (b.Size.z - w - 2f);
            m.Box(new Vector3(b.Center.x + px, roof + 1.3f, b.Center.z + pz), new Vector3(w, 2.6f, w), new Color(b.Color.r * 0.8f, b.Color.g * 0.8f, b.Color.b * 0.8f, 1f));
        }

        /// <summary>Parede com janelas: "from" e "to" são os pés da parede vistos de fora, da direita para a esquerda.</summary>
        static void Wall(MeshBuilder m, Vector3 from, Vector3 to, Building b)
        {
            Vector3 along = to - from, up = Vector3.up * b.Size.y, n = Vector3.Cross(Vector3.up, along).normalized * -1f;
            float windows = Mathf.Max(1, Mathf.RoundToInt(along.magnitude / 2.6f)), floors = (b.Size.y - 0.9f) / 3.2f + 0.28f, shift = (b.Seed * 17 % 64) * 16f;
            Color low = new Color(b.Color.r, b.Color.g, b.Color.b, 0.72f);
            int v = m.Vertex(to, n, new Vector2(shift, 0f), low);
            m.Vertex(to + up, n, new Vector2(shift, floors), b.Color);
            m.Vertex(from + up, n, new Vector2(shift + windows, floors), b.Color);
            m.Vertex(from, n, new Vector2(shift + windows, 0f), low);
            m.Triangles.Add(v); m.Triangles.Add(v + 1); m.Triangles.Add(v + 2); m.Triangles.Add(v); m.Triangles.Add(v + 2); m.Triangles.Add(v + 3);
        }

        void House(MeshBuilder m, Building b)
        {
            Vector3 lo = b.Center - b.Size * 0.5f, hi = b.Center + b.Size * 0.5f;
            m.Uv = Plain;
            Color wall = new Color(Mathf.Min(1f, b.Color.r * 1.25f), Mathf.Min(1f, b.Color.g * 1.25f), Mathf.Min(1f, b.Color.b * 1.25f), 1f), tile = SheetAt(b.Center.x, b.Center.z).Theme == Theme.Snow && Map.Explore ? new Color(0.90f, 0.92f, 0.95f, 1f) : SheetAt(b.Center.x, b.Center.z).Theme == Theme.Autumn ? new Color(0.20f, 0.13f, 0.10f, 1f) : SheetAt(b.Center.x, b.Center.z).Theme == Theme.Coast ? new Color(0.16f, 0.36f, 0.52f, 1f) : new Color(0.48f, 0.22f, 0.13f, 1f), wood = new Color(0.25f, 0.16f, 0.10f, 1f), glass = new Color(0.10f, 0.13f, 0.16f, 1f);
            m.Box(b.Center, b.Size, wall);
            // Telhado de duas águas com beiral.
            float over = 0.6f, ridge = hi.y + 2.1f;
            bool alongX = b.Size.x > b.Size.z;
            Vector3 u = alongX ? Vector3.right : Vector3.forward, s = alongX ? Vector3.forward : Vector3.right * -1f;
            float hu = (alongX ? b.Size.x : b.Size.z) * 0.5f + over, hs = (alongX ? b.Size.z : b.Size.x) * 0.5f + over;
            Vector3 o = new Vector3(b.Center.x, hi.y - 0.25f, b.Center.z), t = new Vector3(b.Center.x, ridge, b.Center.z);
            m.Quad(o - u * hu - s * hs, t - u * hu, t + u * hu, o + u * hu - s * hs, tile);
            m.Quad(o + u * hu + s * hs, t + u * hu, t - u * hu, o - u * hu + s * hs, tile);
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 e = u * (k * (hu - over)), c = new Vector3(b.Center.x, hi.y - 0.2f, b.Center.z) + e, w = s * (hs - over);
                Vector3 peak = t + e - Vector3.up * 0.25f;
                if (k > 0) m.Triangle(c - w, peak, c + w, wall); else m.Triangle(c + w, peak, c - w, wall);
                // Porta e janelas nas duas frentes.
                Vector3 f = s * (k * (hs - over + 0.03f)), q = new Vector3(b.Center.x, lo.y, b.Center.z) + f;
                m.Box(q + Vector3.up * 1.7f, new Vector3(1.1f, 2.4f, 0.08f), u, Vector3.up, s, wood);
                // Janelas acesas quando anoitece, menos em algumas casas.
                if (Map.Cycle && Noise.Hash((int)b.Center.x, (int)b.Center.z) < 0.8f) m.Uv = Props.NightGlow(9f);
                m.Box(q + u * 2.8f + Vector3.up * 2.1f, new Vector3(1.4f, 1.1f, 0.08f), u, Vector3.up, s, glass);
                m.Box(q - u * 2.8f + Vector3.up * 2.1f, new Vector3(1.4f, 1.1f, 0.08f), u, Vector3.up, s, glass);
                m.Uv = Plain;
            }
            m.Box(t + u * (hu * 0.5f) + Vector3.up * 0.1f, new Vector3(0.7f, 1.6f, 0.7f), new Color(0.40f, 0.28f, 0.22f, 1f));
        }

        /// <summary>Boca da chaminé de uma casa.</summary>
        public static Vector3 Chimney(Building b)
        {
            bool alongX = b.Size.x > b.Size.z;
            return new Vector3(b.Center.x, b.Center.y + b.Size.y * 0.5f + 3.1f, b.Center.z) + (alongX ? Vector3.right : Vector3.forward) * (((alongX ? b.Size.x : b.Size.z) * 0.5f + 0.6f) * 0.5f);
        }

        /// <summary>Asfalto das ruas da cidade; UV.x = distância até o centro da rua, para as faixas.</summary>
        public MeshBuilder Streets()
        {
            if (!Track.HasCity) return null;
            MeshBuilder m = new MeshBuilder();
            float y = Track.CityLevel + StreetDrop, w = MapInfo.StreetHalf, size = MapInfo.Street;
            // Vai até a curva das esquinas por baixo das calçadas.
            const float deep = 4.5f;
            for (int j = 0; j <= Map.CityBlocks; j++)
                for (int i = 0; i <= Map.CityBlocks; i++)
                {
                    float x = Map.CityMin.x + i * size, z = Map.CityMin.y + j * size, cut = w + deep;
                    Flat(m, x - cut, z - cut, x + cut, z + cut, y, 0);
                    // O vão entre a rua e a calçada redonda da esquina.
                    const float round = TrackLayout.BlockCorner + 0.5f, wide = 2.8f;
                    for (int k = 0; k < 4; k++)
                    {
                        int sx = k % 2 * 2 - 1, sz = k / 2 * 2 - 1;
                        if (i == (sx < 0 ? 0 : Map.CityBlocks) || j == (sz < 0 ? 0 : Map.CityBlocks)) continue;
                        float ax = x + sx * cut, bx = x + sx * (w + round), az = z + sz * (w + 0.2f), bz = z + sz * (w + wide);
                        Flat(m, Mathf.Min(ax, bx), Mathf.Min(az, bz), Mathf.Max(ax, bx), Mathf.Max(az, bz), y, 0);
                        ax = x + sx * (w + 0.2f); bx = x + sx * (w + wide); az = z + sz * cut; bz = z + sz * (w + round);
                        Flat(m, Mathf.Min(ax, bx), Mathf.Min(az, bz), Mathf.Max(ax, bx), Mathf.Max(az, bz), y, 0);
                    }
                    if (i < Map.CityBlocks) Flat(m, x + cut, z - w - 0.2f, x + size - cut, z + w + 0.2f, y, 1);
                    if (j < Map.CityBlocks) Flat(m, x - w - 0.2f, z + cut, x + w + 0.2f, z + size - cut, y, 2);
                }
            return m;
        }

        static void Flat(MeshBuilder m, float x0, float z0, float x1, float z1, float y, int way)
        {
            Color c = new Color(0f, 1f, 1f, 1f);
            float half = MapInfo.StreetHalf + 0.2f;
            // Esquina sem faixas: UV longe do centro.
            Vector2 a = way == 0 ? new Vector2(4f, z0) : way == 1 ? new Vector2(-half, x0) : new Vector2(-half, z0), b = way == 0 ? new Vector2(4f, z1) : way == 1 ? new Vector2(half, x0) : new Vector2(-half, z1);
            Vector2 d = way == 0 ? new Vector2(4f, z1) : way == 1 ? new Vector2(half, x1) : new Vector2(half, z1), e = way == 0 ? new Vector2(4f, z0) : way == 1 ? new Vector2(-half, x1) : new Vector2(half, z0);
            int v = m.Vertex(new Vector3(x0, y, z0), Vector3.up, a, c);
            m.Vertex(new Vector3(x0, y, z1), Vector3.up, b, c);
            m.Vertex(new Vector3(x1, y, z1), Vector3.up, d, c);
            m.Vertex(new Vector3(x1, y, z0), Vector3.up, e, c);
            m.Triangles.Add(v); m.Triangles.Add(v + 1); m.Triangles.Add(v + 2); m.Triangles.Add(v); m.Triangles.Add(v + 2); m.Triangles.Add(v + 3);
        }

        // ------------------------------------------------------------ oclusão
        /// <summary>
        /// Verdadeiro quando o relevo ou os prédios tapam a caixa inteira vista de "eye".
        /// Testa nove pontos do topo da caixa; se um aparece, a caixa aparece.
        /// </summary>
        public bool Hidden(Vector3 eye, Vector3 min, Vector3 max)
        {
            if (eye.x > min.x - 20f && eye.x < max.x + 20f && eye.z > min.z - 20f && eye.z < max.z + 20f) return false;
            for (int k = 0; k < 9; k++)
            {
                Vector3 p = new Vector3(min.x + (max.x - min.x) * (k % 3) * 0.5f, max.y, min.z + (max.z - min.z) * (k / 3) * 0.5f);
                if (!Blocked(eye, p)) return false;
            }
            return true;
        }

        bool Blocked(Vector3 a, Vector3 b)
        {
            float dx = b.x - a.x, dz = b.z - a.z, length = Mathf.Sqrt(dx * dx + dz * dz);
            int steps = Mathf.Min(90, (int)(length / 9f));
            for (int s = 2; s < steps - 1; s++)
            {
                float t = s / (float)steps, x = a.x + dx * t, z = a.z + dz * t, y = a.y + (b.y - a.y) * t;
                int i = (int)((x - originX) / Cell), j = (int)((z - originZ) / Cell);
                if (i < 0 || j < 0 || i >= cols - 1 || j >= rows - 1) continue;
                if (heights[j * cols + i] < float.MaxValue && heights[j * cols + i] - 1.5f > y) return true;
                if (roofs.Length > 0 && roofs[j * (cols - 1) + i] - 0.5f > y) return true;
            }
            return false;
        }

        // ------------------------------------------------------------ sombras pré-calculadas
        /// <summary>Calcula a sombra em pedaços pequenos; quem chama decide quantos faz por quadro.</summary>
        byte[] work;
        public IEnumerator<bool> BakeSun(Vector3 sun, byte[] done)
        {
            float flat = Mathf.Sqrt(sun.x * sun.x + sun.z * sun.z), slope = sun.y / flat, sx = sun.x / flat, sz = sun.z / flat;
            // Relevo: um raio até o sol em pontos a cada 12 m.
            int w = (cols - 1) / 2 + 1, h = (rows - 1) / 2 + 1;
            float[] coarse = new float[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float from = Height(i * 2, j * 2) + 0.4f, lit = 1f;
                    for (int s = 1; s <= 16 && lit > 0f; s++)
                    {
                        float t = s * 12f;
                        int a = Mathf.RoundToInt(i + sx * s), b = Mathf.RoundToInt(j + sz * s);
                        if (a < 0 || b < 0 || a >= w || b >= h) break;
                        lit = Mathf.Min(lit, 1f - Mathf.Clamp01((Height(a * 2, b * 2) - from - t * slope) / 2.5f));
                    }
                    coarse[j * w + i] = lit;
                    if (i == w - 1 && j % 4 == 3) yield return true;
                }
            byte[] map = work ?? (work = new byte[ShadeWidth * ShadeHeight]);
            for (int y = 0; y < ShadeHeight; y++)
            {
                float fy = Mathf.Min((y + 0.5f) * ShadeTexel / (2f * Cell), h - 1.001f);
                int j = (int)fy;
                fy -= j;
                if (y % 32 == 31) yield return true;
                for (int x = 0; x < ShadeWidth; x++)
                {
                    float fx = Mathf.Min((x + 0.5f) * ShadeTexel / (2f * Cell), w - 1.001f);
                    int i = (int)fx;
                    fx -= i;
                    float a = coarse[j * w + i], b = coarse[j * w + i + 1], c = coarse[(j + 1) * w + i], d = coarse[(j + 1) * w + i + 1];
                    map[y * ShadeWidth + x] = (byte)(255f * ((a + (b - a) * fx) * (1f - fy) + (c + (d - c) * fx) * fy));
                }
            }

            foreach (Tile tile in Tiles)
            {
                foreach (Tree t in tile.Trees)
                {
                    if (t.Variant >= Vegetation.Variants) continue;
                    TreeKind kind = Flora[t.Flora].Trees;
                    float top = Vegetation.HeightOf(kind) * t.Scale.y;
                    for (float s = 0.6f; s < top / slope * 1.15f; s += ShadeTexel)
                    {
                        float x = t.Position.x - sx * s, z = t.Position.z - sz * s;
                        int gi = Mathf.Clamp((int)((x - originX) / (2f * Cell) + 0.5f), 0, w - 1), gj = Mathf.Clamp((int)((z - originZ) / (2f * Cell) + 0.5f), 0, h - 1);
                        // Altura da árvore que a luz atravessa para chegar neste ponto do chão.
                        float cut = (Height(gi * 2, gj * 2) + s * slope - t.Position.y) / top;
                        if (cut > 1f) break;
                        float r = Vegetation.Shape(kind, cut) * t.Scale.x;
                        if (r <= 0f) continue;
                        int reach = Mathf.CeilToInt(r / ShadeTexel);
                        for (int k = -reach; k <= reach; k++)
                        {
                            float cover = Mathf.Clamp01((r - Mathf.Abs(k * ShadeTexel)) / ShadeTexel + 0.5f) * 0.88f;
                            Darken(map, x - sz * k * ShadeTexel, z + sx * k * ShadeTexel, 1f - cover);
                        }
                    }
                }
                yield return true;
                foreach (Building b in tile.Buildings)
                {
                    float top = b.Center.y + b.Size.y * 0.5f, ground = b.Center.y - b.Size.y * 0.5f, reach = (top - ground) / slope;
                    float x0 = b.Center.x - b.Size.x * 0.5f, x1 = x0 + b.Size.x, z0 = b.Center.z - b.Size.z * 0.5f, z1 = z0 + b.Size.z;
                    for (float z = Mathf.Min(z0, z0 - sz * reach); z < Mathf.Max(z1, z1 - sz * reach); z += ShadeTexel)
                        for (float x = Mathf.Min(x0, x0 - sx * reach); x < Mathf.Max(x1, x1 - sx * reach); x += ShadeTexel)
                        {
                            // Distância até entrar no prédio andando na direção do sol.
                            float tx0 = (x0 - x) / sx, tx1 = (x1 - x) / sx, tz0 = (z0 - z) / sz, tz1 = (z1 - z) / sz;
                            float enter = Mathf.Max(0f, Mathf.Max(Mathf.Min(tx0, tx1), Mathf.Min(tz0, tz1))), leave = Mathf.Min(Mathf.Max(tx0, tx1), Mathf.Max(tz0, tz1));
                            if (leave < enter) continue;
                            Darken(map, x, z, Mathf.Clamp01((enter * slope - (top - ground)) * 0.6f + 1f - Mathf.Clamp01((leave - enter) / 1.5f)));
                        }
                }
            }
            for (int y = 0; y < ShadeHeight; y++) { Blur(map, done, y); if (y % 32 == 31) yield return true; }
        }

        void Darken(byte[] map, float x, float z, float keep)
        {
            int i = (int)((x - originX) / ShadeTexel), j = (int)((z - originZ) / ShadeTexel);
            if (i < 0 || j < 0 || i >= ShadeWidth || j >= ShadeHeight) return;
            int k = j * ShadeWidth + i;
            map[k] = (byte)Mathf.Min((int)map[k], (int)(255f * keep));
        }

        void Blur(byte[] a, byte[] o, int y)
        {
            int up = Mathf.Min(y + 1, ShadeHeight - 1) * ShadeWidth, mid = y * ShadeWidth, down = Mathf.Max(y - 1, 0) * ShadeWidth;
            for (int x = 0; x < ShadeWidth; x++)
            {
                int l = Mathf.Max(x - 1, 0), r = Mathf.Min(x + 1, ShadeWidth - 1);
                o[mid + x] = (byte)((a[mid + x] * 4 + (a[mid + l] + a[mid + r] + a[up + x] + a[down + x]) * 2 + a[up + l] + a[up + r] + a[down + l] + a[down + r]) / 16);
            }
        }
    }
}
