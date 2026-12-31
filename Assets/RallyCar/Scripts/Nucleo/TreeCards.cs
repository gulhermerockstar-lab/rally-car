using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// "Fotografa" as árvores 3D para usar como cartões ao longe: um atlas com uma coluna por espécie.
    /// É um desenhador de triângulos por software, então roda até sem placa de vídeo.
    /// </summary>
    public static class TreeCards
    {
        public const int Width = 1024, Height = 512;

        public static Color[] Atlas(Color[] branch, int branchSize, Color[] leaves, int leavesSize)
        {
            Color[] atlas = new Color[Width * Height];
            Shoot(atlas, TreeKind.SnowPine, MapInfo.All[0].Leaf, branch, branchSize);
            Shoot(atlas, TreeKind.GreenPine, MapInfo.All[1].Leaf, branch, branchSize);
            Shoot(atlas, TreeKind.Dry, MapInfo.All[2].Leaf, leaves, leavesSize);
            Shoot(atlas, TreeKind.Round, MapInfo.All[3].Leaf, leaves, leavesSize);
            return atlas;
        }

        static void Shoot(Color[] atlas, TreeKind kind, Color leaf, Color[] map, int size)
        {
            const int super = 2;
            int w = Width / 4 * super, h = Height * super, column = (int)kind * Width / 4;
            float height = Vegetation.HeightOf(kind), radius = Vegetation.RadiusOf(kind);
            MeshBuilder tree = Vegetation.Tree(kind, 1, 2, leaf);
            Color[] color = new Color[w * h];
            float[] depth = new float[w * h];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MaxValue;
            Vector3 light = new Vector3(-0.45f, 0.75f, -0.45f).normalized;
            for (int t = 0; t < tree.Triangles.Count; t += 3)
            {
                int ia = tree.Triangles[t], ib = tree.Triangles[t + 1], ic = tree.Triangles[t + 2];
                Vector2 a = Pixel(tree.Vertices[ia], w, h, radius, height), b = Pixel(tree.Vertices[ib], w, h, radius, height), c = Pixel(tree.Vertices[ic], w, h, radius, height);
                float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                if (Mathf.Abs(area) < 1e-3f) continue;
                int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.Min(w - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 1);
                int y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.Min(h - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float u = ((b.x - px) * (c.y - py) - (b.y - py) * (c.x - px)) / area, v = ((c.x - px) * (a.y - py) - (c.y - py) * (a.x - px)) / area, k = 1f - u - v;
                        if (u < 0f || v < 0f || k < 0f) continue;
                        float z = tree.Vertices[ia].z * u + tree.Vertices[ib].z * v + tree.Vertices[ic].z * k;
                        if (z >= depth[y * w + x]) continue;
                        Vector2 uv = tree.Uvs[ia] * u + tree.Uvs[ib] * v + tree.Uvs[ic] * k;
                        Color s = map[Mathf.Clamp((int)(uv.y * size), 0, size - 1) * size + Mathf.Clamp((int)(uv.x * size), 0, size - 1)];
                        if (s.a < 0.4f) continue;
                        depth[y * w + x] = z;
                        Color vc = tree.Colors[ia];
                        float ao = tree.Colors[ia].a * u + tree.Colors[ib].a * v + tree.Colors[ic].a * k;
                        Vector3 n = tree.Normals[ia] * u + tree.Normals[ib] * v + tree.Normals[ic] * k;
                        float shade = (0.55f + 0.45f * ao) * (0.80f + 0.25f * Mathf.Max(0f, Vector3.Dot(n.normalized, light)));
                        if (leaf.a > 0f)
                        {
                            // Mesma conta do shader RallyCar/Objeto com _Folha = 1.
                            float g = 0.45f + 0.9f * (s.r + s.g + s.b) / 3f;
                            s = new Color(g, g, g, 1f);
                        }
                        color[y * w + x] = new Color(Mathf.Clamp01(s.r * vc.r * shade), Mathf.Clamp01(s.g * vc.g * shade), Mathf.Clamp01(s.b * vc.b * shade), 1f);
                    }
            }
            // Cor média no fundo transparente: sem contorno escuro nos mipmaps.
            Color mean = new Color(0f, 0f, 0f, 0f);
            int solid = 0;
            for (int i = 0; i < color.Length; i++) if (color[i].a > 0f) { mean = mean + color[i]; solid++; }
            mean = mean * (1f / Mathf.Max(1, solid));
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < w / super; x++)
                {
                    Color sum = new Color(0f, 0f, 0f, 0f);
                    for (int k = 0; k < super * super; k++)
                    {
                        Color s = color[(y * super + k / super) * w + x * super + k % super];
                        if (s.a > 0f) sum = sum + s;
                    }
                    float a = sum.a / (super * super);
                    Color c = a > 0f ? sum * (1f / sum.a) : mean;
                    c.a = a;
                    atlas[y * Width + column + x] = c;
                }
        }

        static Vector2 Pixel(Vector3 p, int w, int h, float radius, float height) { return new Vector2((p.x / radius * 0.5f + 0.5f) * w, p.y / height * h); }
    }
}
