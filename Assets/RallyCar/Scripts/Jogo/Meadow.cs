using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    /// <summary>
    /// Forra o chão em volta da câmera com capim, moitas pequenas e pedras soltas (Undergrowth diz o que nasce onde) e põe a
    /// sombra de contato no pé das árvores. Tudo em lote, sem objetos na cena. Só na qualidade Média e Alta.
    /// A grade anda com a câmera: cada casa guarda uma planta e só é refeita quando passa a valer por outro lugar do mapa.
    /// </summary>
    [DefaultExecutionOrder(60)] // depois do cenário
    public class Meadow : MonoBehaviour
    {
        const int Max = 400, MaxThick = 1000, Budget = 48;
        /// <summary>Modo Extremo: cada touceira vira um tufo de quatro, e o mato vai quase duas vezes mais longe.</summary>
        bool thick;
        const float FootRange = 45f;

        /// <summary>Lote de um modelo de uma região; nasce na primeira vez que a região aparece.</summary>
        class Lot
        {
            public Mesh Mesh;
            public Material Material;
            public Matrix4x4[] Items = new Matrix4x4[Max];
            public int Count, Kind;
        }

        struct Cell
        {
            public int I, J, Lot; // Lot < 0: vazia
            public bool Ready;
            public Matrix4x4 Place;
            public Vector3 At;
        }

        World world;
        Material[] grass, shrubs, rocks;
        Lot[] lots;
        Lot foot;
        Cell[] cells = new Cell[0];
        Matrix4x4[][] feet;
        int side, cursor;
        float range;
        readonly Plane[] planes = new Plane[6];

        public void Setup(World scenery, Material[] grassOf, Material[] shrubOf, Material[] rockOf)
        {
            world = scenery;
            grass = grassOf; shrubs = shrubOf; rocks = rockOf;
            lots = new Lot[Undergrowth.Kinds * world.Tiles.Flora.Length];
            feet = new Matrix4x4[world.Tiles.Tiles.Length][];
        }

        public void SetQuality(QualityTier tier)
        {
            range = tier == QualityTier.Low ? 0f : (tier == QualityTier.Extreme ? 105f : tier == QualityTier.High ? 56f : 36f) * Mathf.Min(1.15f, world.Sight);
            thick = tier == QualityTier.Extreme;
            enabled = range > 0f;
            int want = range > 0f ? Mathf.CeilToInt(2f * range / Undergrowth.Step) + 1 : 0;
            if (want == side) return;
            side = want;
            cells = new Cell[side * side];
            cursor = 0;
        }

        void OnDestroy()
        {
            if (lots != null) foreach (Lot l in lots) if (l != null) Destroy(l.Mesh);
            if (foot != null) Destroy(foot.Mesh);
        }

        static int Wrap(int i, int n) { i %= n; return i < 0 ? i + n : i; }

        void LateUpdate()
        {
            if (world == null || world.Eye == null || world.Tiles == null || cells.Length == 0) return;
            Vector3 eye = world.Eye.transform.position;
            Renew(eye);
            GeometryUtility.CalculateFrustumPlanes(world.Eye, planes);
            for (int i = 0; i < lots.Length; i++) if (lots[i] != null) lots[i].Count = 0;
            float far = range * range, fade = 1f / (range * 0.28f);
            for (int k = 0; k < cells.Length; k++)
            {
                if (!cells[k].Ready || cells[k].Lot < 0) continue;
                Vector3 at = cells[k].At;
                float dx = at.x - eye.x, dz = at.z - eye.z, d = dx * dx + dz * dz;
                if (d > far || Outside(at, 2.2f)) continue;
                Lot lot = lots[cells[k].Lot];
                if (lot.Count >= lot.Items.Length) continue;
                // No fim do alcance a planta brota do chão em vez de aparecer de repente.
                float grow = Mathf.Min(1f, (range - Mathf.Sqrt(d)) * fade);
                lot.Items[lot.Count] = cells[k].Place;
                if (grow < 1f)
                {
                    lot.Items[lot.Count].m01 *= grow; lot.Items[lot.Count].m11 *= grow; lot.Items[lot.Count].m21 *= grow;
                }
                lot.Count++;
                if (thick && lot.Kind < Undergrowth.Bush && d < far * 0.45f) Tuft(lot, ref cells[k].Place, cells[k].I, cells[k].J, grow);
            }
            for (int i = 0; i < lots.Length; i++) if (lots[i] != null) Draw(lots[i]);
            Feet(eye);
        }

        /// <summary>Três irmãs em volta da touceira, deitadas na mesma ladeira, cada uma com seu giro e tamanho.</summary>
        static void Tuft(Lot lot, ref Matrix4x4 m, int i, int j, float grow)
        {
            if (lot.Items.Length < MaxThick) System.Array.Resize(ref lot.Items, MaxThick);
            Vector4 x = m.GetColumn(0), y = m.GetColumn(1), z = m.GetColumn(2), at = m.GetColumn(3);
            float size = Mathf.Max(0.01f, x.magnitude);
            for (int n = 0; n < 3 && lot.Count < lot.Items.Length; n++)
            {
                float a = (n + Noise.Hash(i + 7 * n, j + 311)) * 2.094f, r = (0.65f + 0.65f * Noise.Hash(i + 211, j + 5 * n)) / size, s = 0.55f + 0.45f * Noise.Hash(i + n, j + 401);
                float c = Mathf.Cos(a) , e = Mathf.Sin(a);
                Matrix4x4 o = m;
                o.SetColumn(0, (x * c + z * e) * s);
                o.SetColumn(1, y * (s * grow));
                o.SetColumn(2, (z * c - x * e) * s);
                o.SetColumn(3, at + (x * c + z * e) * r);
                lot.Items[lot.Count++] = o;
            }
        }

        /// <summary>Refaz as casas que mudaram de lugar, poucas por quadro: a 200 km/h entram umas 20.</summary>
        void Renew(Vector3 eye)
        {
            int ci = Mathf.FloorToInt(eye.x / Undergrowth.Step) - side / 2, cj = Mathf.FloorToInt(eye.z / Undergrowth.Step) - side / 2, left = Budget;
            for (int n = 0; n < cells.Length && left > 0; n++)
            {
                cursor = cursor + 1 < cells.Length ? cursor + 1 : 0;
                int a = cursor % side, b = cursor / side, i = ci + Wrap(a - ci, side), j = cj + Wrap(b - cj, side);
                if (cells[cursor].Ready && cells[cursor].I == i && cells[cursor].J == j) continue;
                left--;
                Cell c = new Cell { I = i, J = j, Lot = -1, Ready = true };
                Undergrowth.Plant p;
                if (Undergrowth.At(world.Tiles, i, j, out p))
                {
                    c.Lot = p.Region * Undergrowth.Kinds + p.Kind;
                    c.At = p.Position;
                    c.Place = Matrix4x4.TRS(p.Position, Undergrowth.Lay(p.Normal, p.Yaw), new Vector3(p.Size, p.Size, p.Size));
                    if (lots[c.Lot] == null)
                        lots[c.Lot] = new Lot
                        {
                            Kind = p.Kind,
                            Mesh = Undergrowth.Model(world.Tiles.Flora[p.Region], p.Kind).ToMesh("Mato"),
                            Material = (p.Kind < Undergrowth.Bush ? grass : p.Kind == Undergrowth.Bush ? shrubs : rocks)[p.Region]
                        };
                }
                cells[cursor] = c;
            }
        }

        // ------------------------------------------------------------ sombra de contato
        void Feet(Vector3 eye)
        {
            if (foot == null)
            {
                Material m = Resources.Load<Material>("SombraPlanta");
                MeshBuilder b = new MeshBuilder();
                b.Vertex(new Vector3(-1f, 0f, -1f), Vector3.up, new Vector2(0f, 0f), Color.white);
                b.Vertex(new Vector3(-1f, 0f, 1f), Vector3.up, new Vector2(0f, 1f), Color.white);
                b.Vertex(new Vector3(1f, 0f, 1f), Vector3.up, new Vector2(1f, 1f), Color.white);
                b.Vertex(new Vector3(1f, 0f, -1f), Vector3.up, new Vector2(1f, 0f), Color.white);
                b.Triangles.AddRange(new[] { 0, 1, 2, 0, 2, 3 });
                foot = new Lot { Mesh = b.ToMesh("Sombra de planta"), Material = m };
            }
            if (foot.Material == null) return;
            foot.Count = 0;
            int a = -1, c = -1, e = -1;
            for (int k = 0; k < 4; k++)
            {
                int i = world.Tiles.TileIndex(eye.x + (k % 2 * 2 - 1) * FootRange, eye.z + (k / 2 * 2 - 1) * FootRange);
                if (i == a || i == c || i == e) continue;
                e = c; c = a; a = i;
                if (feet[i] == null) feet[i] = Stand(world.Tiles.Tiles[i]);
                Matrix4x4[] all = feet[i];
                for (int t = 0; t < all.Length && foot.Count < Max; t++)
                {
                    float dx = all[t].m03 - eye.x, dz = all[t].m23 - eye.z;
                    if (dx * dx + dz * dz > FootRange * FootRange || Outside(new Vector3(all[t].m03, all[t].m13, all[t].m23), 2f)) continue;
                    foot.Items[foot.Count++] = all[t];
                }
            }
            Draw(foot);
        }

        /// <summary>Um disco por árvore ou moita do ladrilho, deitado na ladeira. Feito uma vez, quando a câmera chega perto.</summary>
        Matrix4x4[] Stand(WorldTiles.Tile tile)
        {
            WorldTiles w = world.Tiles;
            int count = 0, grassy = Vegetation.Variants + Vegetation.Shrubs;
            foreach (WorldTiles.Tree t in tile.Trees) if (t.Variant < grassy) count++;
            Matrix4x4[] o = new Matrix4x4[count];
            count = 0;
            foreach (WorldTiles.Tree t in tile.Trees)
            {
                if (t.Variant >= grassy) continue;
                bool tree = t.Variant < Vegetation.Variants;
                TreeKind kind = w.Flora[t.Flora].Trees;
                // Pinheiro tapa o chão inteiro embaixo dele; coqueiro e cacto, só em volta do tronco.
                float r = t.Scale.x * (!tree ? 0.85f : kind == TreeKind.Palm || kind == TreeKind.Cactus ? 0.95f : kind == TreeKind.Round || kind == TreeKind.Maple || kind == TreeKind.Dry ? 1.7f : 1.9f);
                float x = t.Position.x, z = t.Position.z;
                Vector3 n = new Vector3(w.GroundHeight(x - 1f, z) - w.GroundHeight(x + 1f, z), 2f, w.GroundHeight(x, z - 1f) - w.GroundHeight(x, z + 1f)).normalized;
                o[count++] = Matrix4x4.TRS(new Vector3(x, w.GroundHeight(x, z), z) + n * 0.05f, Undergrowth.Lay(n, 0f), new Vector3(r, 1f, r));
            }
            return o;
        }

        bool Outside(Vector3 p, float r)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 n = planes[i].normal;
                if (n.x * p.x + n.y * p.y + n.z * p.z + planes[i].distance < -r) return true;
            }
            return false;
        }

        void Draw(Lot l)
        {
            if (l.Count == 0) return;
            RenderParams p = new RenderParams(l.Material);
            p.worldBounds = new Bounds(world.Eye.transform.position, Vector3.one * 200f);
            p.camera = world.Eye; // fora do reflexo do lago
            p.shadowCastingMode = ShadowCastingMode.Off;
            p.receiveShadows = true;
            p.lightProbeUsage = LightProbeUsage.Off;
            Graphics.RenderMeshInstanced(p, l.Mesh, 0, l.Items, l.Count);
        }
    }
}
