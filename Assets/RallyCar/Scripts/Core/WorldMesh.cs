using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>Builds the snowy stage around a track: road, terrain, forest and roadside furniture.</summary>
    public class WorldMesh
    {
        public struct Obstacle
        {
            public Vector3 Position;
            public float Radius;
            public float Height;
        }

        const float Cell = 6f;
        const int ChunkCells = 30;
        const float Margin = 190f;

        public readonly TrackLayout Track;
        public readonly List<MeshData> Terrain = new List<MeshData>();
        public readonly List<MeshData> Road = new List<MeshData>();
        public readonly List<MeshData> Forest = new List<MeshData>();
        public readonly List<Obstacle> Obstacles = new List<Obstacle>();
        public MeshData Props;
        public MeshData Mountains;
        public Vector3 Center;

        float minX, minZ;
        int cellsX, cellsZ;

        public WorldMesh(TrackLayout track)
        {
            Track = track;
            Measure();
            BuildTerrain();
            BuildRoad();
            BuildForest();
            BuildProps();
            BuildMountains();
        }

        void Measure()
        {
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            foreach (TrackLayout.Sample s in Track.Samples)
            {
                x0 = Mathf.Min(x0, s.Position.x); x1 = Mathf.Max(x1, s.Position.x);
                z0 = Mathf.Min(z0, s.Position.z); z1 = Mathf.Max(z1, s.Position.z);
            }
            minX = x0 - Margin;
            minZ = z0 - Margin;
            cellsX = Mathf.CeilToInt((x1 - x0 + Margin * 2f) / Cell / ChunkCells) * ChunkCells;
            cellsZ = Mathf.CeilToInt((z1 - z0 + Margin * 2f) / Cell / ChunkCells) * ChunkCells;
            Center = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
        }

        void BuildTerrain()
        {
            // One extra ring on each side gives seamless normals across chunks.
            int w = cellsX + 3, d = cellsZ + 3;
            float[] h = new float[w * d];
            for (int j = 0; j < d; j++)
            {
                for (int i = 0; i < w; i++)
                {
                    float lateral;
                    h[j * w + i] = Track.TerrainHeight(minX + (i - 1) * Cell, minZ + (j - 1) * Cell, out lateral);
                }
            }

            for (int cj = 0; cj < cellsZ / ChunkCells; cj++)
            {
                for (int ci = 0; ci < cellsX / ChunkCells; ci++)
                {
                    MeshData m = new MeshData();
                    for (int j = 0; j <= ChunkCells; j++)
                    {
                        for (int i = 0; i <= ChunkCells; i++)
                        {
                            int gx = ci * ChunkCells + i + 1, gz = cj * ChunkCells + j + 1;
                            int at = gz * w + gx;
                            Vector3 n = new Vector3(h[at - 1] - h[at + 1], 2f * Cell, h[at - w] - h[at + w]).normalized;
                            float x = minX + (gx - 1) * Cell, z = minZ + (gz - 1) * Cell;
                            float tint = Mathf.Clamp01((1f - n.y) * 3.5f + 0.18f + 0.18f * Noise.Smooth(x / 31f, z / 31f));
                            m.Vertex(new Vector3(x, h[at], z), n, Palette.WithAlpha(Palette.Mix(Palette.Snow, Palette.SnowShade, tint), 0.15f));
                        }
                    }
                    GridTriangles(m, ChunkCells + 1, ChunkCells);
                    Terrain.Add(m);
                }
            }
        }

        // Lateral offset, height above road.
        static readonly Vector2[] Profile =
        {
            new Vector2(-11.2f, -0.6f), new Vector2(-8.4f, 0.5f), new Vector2(-6.9f, 0.85f), new Vector2(-6.1f, 0.62f), new Vector2(-5.0f, 0.02f),
            new Vector2(-2.2f, 0f), new Vector2(-1.5f, -0.02f), new Vector2(-0.8f, 0f), new Vector2(0f, 0.015f), new Vector2(0.8f, 0f),
            new Vector2(1.5f, -0.02f), new Vector2(2.2f, 0f), new Vector2(5.0f, 0.02f), new Vector2(6.1f, 0.62f), new Vector2(6.9f, 0.85f),
            new Vector2(8.4f, 0.5f), new Vector2(11.2f, -0.6f)
        };

        void BuildRoad()
        {
            const int section = 60;
            int count = Track.Samples.Length;
            int cols = Profile.Length;
            for (int start = 0; start < count; start += section)
            {
                MeshData m = new MeshData();
                int rows = Mathf.Min(section, count - start);
                for (int r = 0; r <= rows; r++)
                {
                    int i = (start + r) % count;
                    for (int c = 0; c < cols; c++)
                    {
                        Vector3 along = RoadPoint((i + 1) % count, c) - RoadPoint((i + count - 1) % count, c);
                        Vector3 across = RoadPoint(i, Mathf.Min(c + 1, cols - 1)) - RoadPoint(i, Mathf.Max(c - 1, 0));
                        Vector3 n = Vector3.Cross(along, across);
                        m.Vertex(RoadPoint(i, c), n / n.magnitude, RoadColor(i, c));
                    }
                }
                GridTriangles(m, cols, rows);
                Road.Add(m);
            }
        }

        Vector3 RoadPoint(int i, int c)
        {
            TrackLayout.Sample s = Track.Samples[i];
            Vector2 p = Profile[c];
            float y = p.y;
            if (Mathf.Abs(p.x) > 5.5f) y += 0.16f * Noise.Smooth(i * 0.45f, p.x);
            return s.Position + s.Right * p.x + new Vector3(0f, y, 0f);
        }

        static Color RoadColor(int i, int c)
        {
            float x = Mathf.Abs(Profile[c].x);
            if (x > 6f) return Palette.WithAlpha(Palette.Snow, 0.15f);
            Color ice = Palette.Mix(Palette.IceRoad, Palette.Snow, 0.22f + 0.22f * Noise.Smooth(i * 0.21f, c * 0.7f));
            if (x > 1.2f && x < 1.8f) ice = Palette.Mix(ice, Palette.RoadRut, 0.75f);
            if (x > 4f) ice = Palette.Mix(ice, Palette.Snow, 0.6f);
            return Palette.WithAlpha(ice, x < 2f ? 0.62f : 0.45f);
        }

        static void GridTriangles(MeshData m, int cols, int rows)
        {
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols - 1; c++)
                {
                    int a = r * cols + c, b = a + cols;
                    m.Triangles.Add(a); m.Triangles.Add(b); m.Triangles.Add(b + 1);
                    m.Triangles.Add(a); m.Triangles.Add(b + 1); m.Triangles.Add(a + 1);
                }
            }
        }

        void BuildForest()
        {
            const float spacing = 10.5f;
            const float chunk = 180f;
            Dictionary<int, MeshData> chunks = new Dictionary<int, MeshData>();
            int nx = (int)(cellsX * Cell / spacing), nz = (int)(cellsZ * Cell / spacing);
            for (int j = 1; j < nz - 1; j++)
            {
                for (int i = 1; i < nx - 1; i++)
                {
                    float x = minX + (i + 0.15f + 0.7f * Noise.Hash(i, j + 5000)) * spacing;
                    float z = minZ + (j + 0.15f + 0.7f * Noise.Hash(i + 5000, j)) * spacing;
                    float lateral;
                    float y = Track.TerrainHeight(x, z, out lateral);
                    float d = Mathf.Abs(lateral);
                    if (d < 13.5f || d > 105f) continue;
                    float density = 0.42f + 0.36f * Noise.Smooth(x / 85f, z / 85f) - d * 0.0012f;
                    float roll = Noise.Hash(i + 900, j + 900);
                    if (roll > density && roll < 0.985f) continue;

                    int key = (int)((x - minX) / chunk) * 1000 + (int)((z - minZ) / chunk);
                    MeshData m;
                    if (!chunks.TryGetValue(key, out m))
                    {
                        m = new MeshData();
                        chunks.Add(key, m);
                        Forest.Add(m);
                    }

                    Vector3 p = new Vector3(x, y - 0.25f, z);
                    float size = 0.75f + 0.65f * Noise.Hash(i + 77, j + 33);
                    if (roll >= 0.985f)
                    {
                        Rock(m, p, size * 1.5f, i, j);
                        if (d < 45f) Obstacles.Add(new Obstacle { Position = p, Radius = size * 1.3f, Height = size * 2f });
                    }
                    else
                    {
                        Pine(m, p, size, Noise.Hash(i, j) * 3f);
                        if (d < 45f) Obstacles.Add(new Obstacle { Position = p, Radius = 0.35f * size, Height = 5f });
                    }
                }
            }
        }

        static void Pine(MeshData m, Vector3 p, float size, float turn)
        {
            const int sides = 6;
            Color green = Palette.WithAlpha(Palette.Mix(Palette.Pine, Palette.PineDark, turn / 3f), 0.1f);
            Color snow = Palette.WithAlpha(Palette.Snow, 0.15f);
            Color bark = Palette.WithAlpha(Palette.Bark, 0.05f);
            Skirt(m, p, p + Vector3.up * (1.5f * size), 0.22f * size, 0.18f * size, 4, turn, bark);
            float y = 1.0f * size;
            for (int tier = 0; tier < 3; tier++)
            {
                float r = (1.95f - tier * 0.5f) * size, h = (2.5f - tier * 0.25f) * size;
                Vector3 low = p + Vector3.up * y, mid = low + Vector3.up * (h * 0.42f), top = low + Vector3.up * h;
                Skirt(m, low, mid, r, r * 0.58f, sides, turn + tier, green);
                Skirt(m, mid, top, r * 0.60f, 0f, sides, turn + tier, snow);
                y += h * 0.62f;
            }
        }

        // Open upright cone section, cheaper than a capped cylinder.
        static void Skirt(MeshData m, Vector3 low, Vector3 high, float r0, float r1, int sides, float turn, Color c)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = turn + i * 2f * Mathf.PI / sides, a1 = turn + (i + 1) * 2f * Mathf.PI / sides;
                Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)), d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));
                if (r1 > 0f) m.Quad(low + d0 * r0, high + d0 * r1, high + d1 * r1, low + d1 * r0, c);
                else m.Triangle(low + d0 * r0, high, low + d1 * r0, c);
            }
        }

        static void Rock(MeshData m, Vector3 p, float size, int i, int j)
        {
            Color rock = Palette.WithAlpha(Palette.Rock, 0.15f);
            Skirt(m, p, p + new Vector3(0.1f, 0.75f, 0f) * size, size, size * 0.75f, 6, Noise.Hash(i, j), rock);
            Skirt(m, p + new Vector3(0.1f, 0.75f, 0f) * size, p + new Vector3(0.15f, 1.1f, 0.05f) * size, size * 0.78f, 0f, 6,
                  Noise.Hash(i, j), Palette.WithAlpha(Palette.Snow, 0.15f));
        }

        void BuildProps()
        {
            Props = new MeshData();
            Color orange = Palette.WithAlpha(Palette.Accent, 0.4f), white = Palette.WithAlpha(Palette.CarWhite, 0.4f);
            Color red = Palette.WithAlpha(Palette.CarRed, 0.4f), dark = Palette.WithAlpha(Palette.Ink, 0.3f);
            int count = Track.Samples.Length;

            for (int i = 0; i < count; i++)
            {
                TrackLayout.Sample s = Track.Samples[i];
                bool tight = Mathf.Abs(s.Curvature) > 1f / 75f;
                if (tight && i % 2 == 0)
                {
                    // Corner boards on the outside of the bend.
                    float side = s.Curvature > 0f ? -1f : 1f;
                    Vector3 p = s.Position + s.Right * (side * 7.4f) + Vector3.up * 1.35f;
                    Vector3 face = s.Right * side;
                    Props.Box(p, new Vector3(2.0f, 0.62f, 0.08f), s.Forward, Vector3.up, face, (i / 2) % 2 == 0 ? red : white);
                    Props.Box(p - Vector3.up * 0.7f + s.Forward * 0.7f, new Vector3(0.09f, 1.3f, 0.09f), dark);
                    Props.Box(p - Vector3.up * 0.7f - s.Forward * 0.7f, new Vector3(0.09f, 1.3f, 0.09f), dark);
                }
                else if (i % 7 == 0)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 p = s.Position + s.Right * (side * 6.9f);
                        Props.Box(p + Vector3.up * 1.1f, new Vector3(0.09f, 1.6f, 0.09f), orange);
                        Props.Box(p + Vector3.up * 1.95f, new Vector3(0.11f, 0.22f, 0.11f), dark);
                    }
                }
            }

            Gate(Track.At(0f), 5.4f, red, white, dark);
            BannerText(Track.At(0f), 5.4f + 0.55f, white);
            for (int i = 0; i < Track.Checkpoints.Length - 1; i++) Gate(Track.At(Track.Checkpoints[i]), 4.6f, orange, dark, dark);

            Color[] jackets = { red, orange, Palette.WithAlpha(Palette.SkyTop, 0.2f), Palette.WithAlpha(Palette.Pine, 0.2f), white };
            for (int g = 0; g < Track.Checkpoints.Length; g++)
            {
                for (int k = 0; k < 14; k++)
                {
                    float side = k % 2 == 0 ? 1f : -1f;
                    TrackLayout.Sample s = Track.At(Track.Checkpoints[g] + 6f + k * 1.9f + Noise.Hash(g, k));
                    Vector3 p = s.Position + s.Right * (side * (9.3f + 1.3f * Noise.Hash(k, g + 50))) + Vector3.up * 0.15f;
                    Person(p, s.Right * -side, jackets[(k + g) % jackets.Length], dark);
                }
            }
        }

        void Gate(TrackLayout.Sample s, float height, Color main, Color second, Color dark)
        {
            const float half = 6.8f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 foot = s.Position + s.Right * (side * half);
                for (int k = 0; k < 4; k++)
                {
                    Props.Box(foot + Vector3.up * (height * (k + 0.5f) / 4f), new Vector3(0.6f, height / 4f, 0.6f), s.Right, Vector3.up, s.Forward,
                              k % 2 == 0 ? main : second);
                }
                Obstacles.Add(new Obstacle { Position = foot, Radius = 0.4f, Height = height });
            }
            Props.Box(s.Position + Vector3.up * (height + 0.55f), new Vector3(half * 2f + 0.9f, 1.3f, 0.5f), s.Right, Vector3.up, s.Forward, main);
            Props.Box(s.Position + Vector3.up * (height + 1.28f), new Vector3(half * 2f + 1.1f, 0.16f, 0.7f), s.Right, Vector3.up, s.Forward,
                      Palette.WithAlpha(Palette.Snow, 0.1f));
        }

        // "RALLY CAR" in a 4x5 pixel font, read by a driver approaching the gate.
        static readonly string[] BannerRows =
        {
            "1111 0110 1000 1000 1001      1111 0110 1111",
            "1001 1001 1000 1000 1001      1000 1001 1001",
            "1111 1111 1000 1000 0110      1000 1111 1111",
            "1010 1001 1000 1000 0110      1000 1001 1010",
            "1001 1001 1111 1111 0110      1111 1001 1001"
        };

        void BannerText(TrackLayout.Sample s, float height, Color color)
        {
            const float pixel = 0.18f;
            for (int row = 0; row < BannerRows.Length; row++)
            {
                string line = BannerRows[row];
                for (int col = 0; col < line.Length; col++)
                {
                    if (line[col] != '1') continue;
                    Vector3 p = s.Position + s.Right * ((col - (line.Length - 1) * 0.5f) * pixel)
                                + Vector3.up * (height + (2 - row) * pixel) - s.Forward * 0.27f;
                    Props.Box(p, new Vector3(pixel, pixel, 0.06f), s.Right, Vector3.up, s.Forward, color);
                }
            }
        }

        void Person(Vector3 p, Vector3 facing, Color jacket, Color dark)
        {
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            Props.Box(p + Vector3.up * 0.4f, new Vector3(0.34f, 0.8f, 0.22f), right, Vector3.up, facing, dark);
            Props.Box(p + Vector3.up * 1.1f, new Vector3(0.50f, 0.65f, 0.30f), right, Vector3.up, facing, jacket);
            Props.Box(p + Vector3.up * 1.57f, new Vector3(0.22f, 0.24f, 0.22f), right, Vector3.up, facing, Palette.WithAlpha(Palette.Bronze, 0.1f));
            Props.Box(p + Vector3.up * 1.74f, new Vector3(0.26f, 0.14f, 0.26f), right, Vector3.up, facing, jacket);
        }

        void BuildMountains()
        {
            Mountains = new MeshData();
            const int peaks = 34;
            for (int layer = 0; layer < 2; layer++)
            {
                float radius = layer == 0 ? 1050f : 820f;
                for (int i = 0; i < peaks; i++)
                {
                    float a = (i + layer * 0.5f + Noise.Hash(i, layer) * 0.5f) * 2f * Mathf.PI / peaks;
                    float h = (layer == 0 ? 210f : 105f) * (0.55f + 0.75f * Noise.Hash(i + 40, layer));
                    Vector3 p = Center + new Vector3(Mathf.Sin(a) * radius, -45f, Mathf.Cos(a) * radius);
                    float wide = h * 1.25f + 70f;
                    Vector3 shoulder = p + Vector3.up * (h * 0.55f);
                    Color rock = Palette.Mix(Palette.Mountain, Palette.SkyHorizon, layer == 0 ? 0.45f : 0.15f);
                    Skirt(Mountains, p, shoulder, wide, wide * 0.5f, 7, i * 1.7f, rock);
                    Skirt(Mountains, shoulder, p + new Vector3(Noise.Hash(i, 3) * 20f, h, 0f), wide * 0.5f, 0f, 7, i * 1.7f,
                          Palette.Mix(Palette.Snow, Palette.SkyHorizon, layer == 0 ? 0.5f : 0.2f));
                }
            }
        }
    }
}
