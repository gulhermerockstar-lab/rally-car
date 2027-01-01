using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>Mobília das ruas: postes, semáforos, pontos de ônibus, lixeiras, hidrantes, floreiras, placas, faixas de pedestre e os detalhes dos prédios.</summary>
    public static partial class Props
    {
        /// <summary>Peças miúdas, que de longe não se veem: ficam em uma malha à parte, com alcance curto.</summary>
        static bool Small(Kind k) { return k == Kind.Bin || k == Kind.Hydrant || k == Kind.Planter || k == Kind.StreetSign || k == Kind.BusStop || k == Kind.Crossing || k == Kind.Semaphore || k == Kind.Bench; }

        // ------------------------------------------------------------ onde fica
        static void Furnish(WorldTiles w)
        {
            MapInfo map = w.Map;
            TrackLayout t = w.Track;
            const float half = MapInfo.Street * 0.5f - MapInfo.StreetHalf;
            for (int bz = 0; bz < map.CityBlocks; bz++)
                for (int bx = 0; bx < map.CityBlocks; bx++)
                    for (int side = 0; side < 4; side++)
                    {
                        float a = side * Mathf.PI * 0.5f;
                        Vector3 center = V(map.CityMin.x + (bx + 0.5f) * MapInfo.Street, t.CityLevel + TrackLayout.Curb, map.CityMin.y + (bz + 0.5f) * MapInfo.Street), outward = V(Mathf.Sin(a), 0f, Mathf.Cos(a)), along = V(outward.z, 0f, -outward.x);
                        int seed = bx * 131 + bz * 2027 + side * 17;
                        for (int k = -1; k <= 1; k += 2) Keep(w, new Item { Kind = Kind.StreetLamp, Position = center + outward * (half - 0.7f) + along * (16f * k), Yaw = a, Size = 1f });
                        float d, l, y;
                        Vector3 middle = center + outward * (half + 2f);
                        t.Project(middle.x, middle.z, out d, out l, out y);
                        bool race = Mathf.Abs(l) < 11.5f;
                        // Nas ruas da corrida só o que o carro derruba sem sentir: nada que mude a disputa.
                        if (H(seed, 500) < 0.75f) Set(w, Kind.Hydrant, center + outward * (half - 0.8f) + along * (H(seed, 501) < 0.5f ? -22f : 22f), a, 0);
                        for (int k = 0; k < 2; k++) if (H(seed + k, 502) < 0.6f) Set(w, Kind.Bin, center + outward * (half - 0.9f) + along * (k == 0 ? -5.2f : 18.3f), a, seed + k);
                        Set(w, Kind.StreetSign, center + outward * (half - 0.6f) + along * -25.5f, a - Mathf.PI * 0.5f, (int)(H(seed, 503) * 5f));
                        if (race) continue;
                        if (H(seed, 504) < 0.34f) Set(w, Kind.BusStop, center + outward * (half - 1.3f) + along * 8.6f, a, seed);
                        else if (H(seed, 505) < 0.6f) for (int k = 0; k < 2; k++) Set(w, Kind.Planter, center + outward * (half - 1.2f) + along * (7f + k * 4.4f), a, seed + k);
                    }
            if (w.Roads == null) return;
            foreach (TrafficNet.Node n in w.Roads.Nodes)
            {
                if (!n.Light) continue;
                foreach (TrafficNet.Lane l in n.In) { Vector3 p; float yaw; Mast(l, out p, out yaw); p.y = w.GroundHeight(p.x, p.z); Keep(w, new Item { Kind = Kind.Semaphore, Position = p, Yaw = yaw, Size = 1f }); }
            }
            // Faixas de pedestre em todas as esquinas da cidade.
            foreach (TrafficNet.Node n in w.Roads.Nodes)
            {
                if (n.I < 0) continue;
                foreach (TrafficNet.Lane l in n.In)
                {
                    if (l.Cruise > 14f) continue;
                    Vector3 p, f;
                    l.At(l.Length, out p, out f);
                    p = p + V(f.z, 0f, -f.x) * -TrafficNet.LaneCenter + f * 1.9f;
                    p.y = Mathf.Max(w.GroundHeight(p.x, p.z), w.GroundHeight(p.x + f.z * 3f, p.z - f.x * 3f));
                    Keep(w, new Item { Kind = Kind.Crossing, Position = p, Yaw = Mathf.Atan2(-f.x, -f.z), Size = 1f });
                }
            }
            // Avenidas da cidade até a rodovia: postes dos dois lados, alternados, e placas de velocidade.
            foreach (SideRoad road in t.Extra)
            {
                if (road.Surface != Surface.Asphalt) continue;
                int k = 0;
                for (float d = 24f; d < road.Length - 40f; d += 27f, k++)
                {
                    RoadPath.Sample s = road.At(d);
                    float side = k % 2 == 0 ? 1f : -1f, da, la, ha;
                    Vector3 p = s.Position + s.Right * (side * 8.6f);
                    t.Project(p.x, p.z, out da, out la, out ha);
                    if (t.CityDistance(p.x, p.z) < 4f || Mathf.Abs(la) < 12f || !w.Inside(p.x, p.z, 10f)) continue;
                    float other = 99f;
                    foreach (SideRoad r in t.Extra) if (r != road && r.Near(p.x, p.z, 14f)) { float d2, l2, h2; r.Project(p.x, p.z, out d2, out l2, out h2); other = Mathf.Min(other, Mathf.Abs(l2)); }
                    if (other < 9f) continue;
                    p.y = w.GroundHeight(p.x, p.z);
                    Keep(w, new Item { Kind = Kind.StreetLamp, Position = p, Yaw = Mathf.Atan2(-s.Right.x * side, -s.Right.z * side), Size = 1.12f, Variant = 1 });
                    w.Take(p.x, p.z, 2.5f);
                    if (k % 5 != 2) continue;
                    Vector3 q = p + s.Forward * 9f, face = s.Forward * -side;
                    q.y = w.GroundHeight(q.x, q.z);
                    Keep(w, new Item { Kind = Kind.StreetSign, Position = q, Yaw = Mathf.Atan2(face.x, face.z), Size = 1.15f, Variant = 1 });
                    w.Take(q.x, q.z, 1.5f);
                }
            }
        }

        static void Set(WorldTiles w, Kind kind, Vector3 p, float yaw, int variant) { Keep(w, new Item { Kind = kind, Position = p, Yaw = yaw, Size = 1f, Variant = variant }); }

        /// <summary>Pé do semáforo de quem chega por uma faixa: na calçada da direita, de frente para o motorista.</summary>
        public static void Mast(TrafficNet.Lane l, out Vector3 foot, out float yaw)
        {
            Vector3 p, f;
            l.At(l.Length, out p, out f);
            f.y = 0f;
            f = f.normalized;
            foot = p + V(f.z, 0f, -f.x) * (9f - TrafficNet.LaneCenter) - f * 3.8f;
            yaw = Mathf.Atan2(-f.x, -f.z);
        }

        /// <summary>Luzes acesas das ruas, para o clarão no chão.</summary>
        public static void StreetLamps(WorldTiles w, List<Lamp> lamps)
        {
            foreach (WorldTiles.Tile t in w.Tiles)
                foreach (Item o in t.Items)
                {
                    if (o.Kind == Kind.StreetLamp) lamps.Add(new Lamp { Position = o.Position + V(Mathf.Sin(o.Yaw), 0f, Mathf.Cos(o.Yaw)) * 2.4f, Color = C(1f, 0.90f, 0.72f), Radius = 17f, Power = 1f });
                    else if (o.Kind == Kind.BusStop) lamps.Add(new Lamp { Position = o.Position, Color = C(0.85f, 0.95f, 1f), Radius = 6f, Power = 0.7f });
                }
        }

        // ------------------------------------------------------------ malhas
        static readonly Color Cement = C(0.58f, 0.57f, 0.55f), Zinc = C(0.44f, 0.46f, 0.48f), Glass = C(0.16f, 0.20f, 0.23f), Paint0 = C(0.80f, 0.80f, 0.77f);

        static void Street(MeshBuilder m, Kind kind, int look)
        {
            switch (kind)
            {
                case Kind.StreetLamp:
                    // O braço aponta para a rua (+Z).
                    m.Cylinder(V(0f, -0.3f, 0f), V(0f, 0.9f, 0f), 0.13f, 0.11f, 7, Dark, Dark);
                    m.Cylinder(V(0f, 0.9f, 0f), V(0f, 6.2f, 0f), 0.08f, 0.05f, 6, Dark, Dark);
                    m.Cylinder(V(0f, 6.2f, 0f), V(0f, 6.5f, 1.5f), 0.045f, 0.04f, 5, Dark, Dark);
                    m.Box(V(0f, 6.54f, 1.75f), V(0.32f, 0.09f, 0.78f), Dark);
                    m.Uv = NightGlow(2.6f);
                    m.Box(V(0f, 6.48f, 1.78f), V(0.24f, 0.05f, 0.62f), C(1f, 0.90f, 0.72f));
                    m.Uv = Plain;
                    break;
                case Kind.Semaphore:
                    m.Cylinder(V(0f, -0.4f, 0f), V(0f, 0.7f, 0f), 0.15f, 0.13f, 8, Dark, Dark);
                    m.Cylinder(V(0f, 0.7f, 0f), V(0f, 5.5f, 0f), 0.10f, 0.08f, 8, Zinc, Zinc);
                    m.Cylinder(V(0f, 5.35f, 0f), V(4.9f, 5.65f, 0f), 0.065f, 0.045f, 6, Zinc, Zinc);
                    Head(m, V(4.7f, 5.1f, 0.06f));
                    Head(m, V(0.24f, 2.75f, 0.06f));
                    // Botão do pedestre.
                    m.Box(V(0f, 1.15f, 0.13f), V(0.12f, 0.2f, 0.07f), C(0.72f, 0.56f, 0.06f));
                    break;
                case Kind.BusStop:
                {
                    Color paint = look == 0 ? C(0.12f, 0.24f, 0.34f) : look == 1 ? C(0.32f, 0.13f, 0.10f) : C(0.16f, 0.30f, 0.22f);
                    for (int s = -1; s <= 1; s += 2) for (int k = -1; k <= 1; k += 2) m.Box(V(s * 1.9f, 1.2f, k < 0 ? -0.68f : 0.5f), V(0.08f, 2.4f, 0.08f), Zinc);
                    m.Box(V(0f, 2.46f, -0.05f), V(4.3f, 0.10f, 1.7f), paint);
                    m.Box(V(0f, 2.62f, 0.72f), V(4.3f, 0.26f, 0.06f), paint);
                    m.Box(V(0f, 1.3f, -0.68f), V(3.72f, 1.7f, 0.03f), Glass);
                    m.Box(V(-1.9f, 1.3f, -0.2f), V(0.03f, 1.7f, 0.86f), Glass);
                    // Banco de ripas e o painel de propaganda, aceso à noite.
                    for (int k = 0; k < 3; k++) m.Box(V(-0.3f, 0.48f, -0.46f + k * 0.13f), V(2.6f, 0.05f, 0.10f), Plank);
                    for (int s = -1; s <= 1; s += 2) m.Box(V(-0.3f + s * 1.1f, 0.24f, -0.33f), V(0.06f, 0.46f, 0.34f), Dark);
                    m.Box(V(1.9f, 1.25f, -0.1f), V(0.13f, 1.9f, 1.06f), Dark);
                    m.Uv = NightGlow(1.1f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        m.Box(V(1.9f + s * 0.07f, 1.3f, -0.1f), V(0.02f, 1.6f, 0.9f), look == 0 ? C(0.86f, 0.52f, 0.14f) : look == 1 ? C(0.16f, 0.52f, 0.62f) : C(0.80f, 0.78f, 0.70f));
                        m.Box(V(1.9f + s * 0.085f, 1.55f, -0.1f), V(0.01f, 0.34f, 0.66f), look == 0 ? C(0.10f, 0.14f, 0.30f) : look == 1 ? C(0.90f, 0.88f, 0.80f) : C(0.62f, 0.10f, 0.08f));
                    }
                    m.Uv = NightGlow(1.6f);
                    m.Box(V(0f, 2.39f, -0.1f), V(3f, 0.03f, 0.12f), C(0.85f, 0.95f, 1f));
                    m.Uv = Plain;
                    // Placa da parada.
                    m.Cylinder(V(2.7f, -0.2f, 0.6f), V(2.7f, 2.7f, 0.6f), 0.035f, 0.035f, 5, Zinc, Zinc);
                    m.Box(V(2.7f, 2.5f, 0.6f), V(0.05f, 0.5f, 0.42f), C(0.06f, 0.20f, 0.48f));
                    m.Box(V(2.7f, 2.52f, 0.6f), V(0.06f, 0.20f, 0.28f), Paint0);
                    break;
                }
                case Kind.Bin:
                    if (look == 0)
                    {
                        // Lixeira de poste: cesto verde com tampa.
                        m.Cylinder(V(0f, -0.1f, -0.16f), V(0f, 1.2f, -0.16f), 0.035f, 0.035f, 5, Zinc, Zinc);
                        m.Cylinder(V(0f, 0.42f, 0.03f), V(0f, 0.98f, 0.03f), 0.15f, 0.20f, 10, C(0.10f, 0.27f, 0.15f), Black);
                        m.Cylinder(V(0f, 1.04f, 0.03f), V(0f, 1.10f, 0.03f), 0.22f, 0.15f, 10, C(0.08f, 0.21f, 0.12f), C(0.08f, 0.21f, 0.12f));
                        for (int s = -1; s <= 1; s += 2) m.Box(V(s * 0.19f, 1.0f, 0.03f), V(0.02f, 0.12f, 0.05f), Zinc);
                    }
                    else
                    {
                        m.Cylinder(V(0f, 0f, 0f), V(0f, 0.86f, 0f), 0.24f, 0.28f, 12, Zinc, Black);
                        for (int k = 0; k < 3; k++) m.Cylinder(V(0f, 0.16f + k * 0.28f, 0f), V(0f, 0.19f + k * 0.28f, 0f), 0.285f, 0.285f, 12, Dark, Dark);
                        m.Ellipsoid(V(0f, 0.88f, 0f), V(0.28f, 0.12f, 0.28f), 12, 4, 1f, Dark);
                    }
                    break;
                case Kind.Hydrant:
                {
                    Color red = C(0.52f, 0.05f, 0.035f);
                    m.Cylinder(V(0f, -0.05f, 0f), V(0f, 0.06f, 0f), 0.19f, 0.19f, 10, red, red);
                    m.Cylinder(V(0f, 0.06f, 0f), V(0f, 0.56f, 0f), 0.12f, 0.11f, 10, red, red);
                    m.Cylinder(V(0f, 0.54f, 0f), V(0f, 0.59f, 0f), 0.155f, 0.155f, 10, red, red);
                    m.Ellipsoid(V(0f, 0.59f, 0f), V(0.125f, 0.13f, 0.125f), 10, 6, 1f, red);
                    m.Cylinder(V(0f, 0.70f, 0f), V(0f, 0.77f, 0f), 0.035f, 0.035f, 5, Zinc, Zinc);
                    for (int s = -1; s <= 1; s += 2) m.Cylinder(V(s * 0.09f, 0.40f, 0f), V(s * 0.20f, 0.40f, 0f), 0.06f, 0.06f, 8, red, Zinc);
                    m.Cylinder(V(0f, 0.34f, 0.09f), V(0f, 0.34f, 0.22f), 0.075f, 0.075f, 8, red, Zinc);
                    break;
                }
                case Kind.Planter:
                {
                    Color pot = look == 0 ? Cement : C(0.42f, 0.28f, 0.20f);
                    if (look == 0) m.Box(V(0f, 0.28f, 0f), V(1.5f, 0.56f, 1.1f), pot); else m.Cylinder(V(0f, 0f, 0f), V(0f, 0.62f, 0f), 0.48f, 0.64f, 12, pot, pot);
                    m.Box(V(0f, look == 0 ? 0.57f : 0.60f, 0f), look == 0 ? V(1.34f, 0.04f, 0.94f) : V(0.8f, 0.06f, 0.8f), C(0.13f, 0.09f, 0.06f));
                    // Folhagem em tufos e algumas flores.
                    for (int k = 0; k < 5; k++)
                    {
                        float x = (H(k, 510 + look) - 0.5f) * (look == 0 ? 1.1f : 0.7f), z = (H(k, 512 + look) - 0.5f) * 0.66f, r = 0.17f + 0.12f * H(k, 514);
                        m.Ellipsoid(V(x, 0.62f + r * 0.8f, z), V(r, r * 1.05f, r), 6, 4, 1f, Color.Lerp(C(0.10f, 0.19f, 0.05f), C(0.21f, 0.31f, 0.09f), H(k, 515)));
                        if (k % 2 == 0) for (int q = 0; q < 3; q++) m.Box(V(x + (H(k * 3 + q, 516) - 0.5f) * 0.3f, 0.64f + r * 1.75f, z + (H(k * 3 + q, 517) - 0.5f) * 0.3f), V(0.06f, 0.05f, 0.06f), look == 0 ? C(0.72f, 0.16f, 0.22f) : C(0.82f, 0.62f, 0.10f));
                    }
                    break;
                }
                case Kind.StreetSign:
                    // De frente para quem vem (+Z): velocidade, pare não, travessia, estacionamento, direção.
                    m.Cylinder(V(0f, -0.3f, 0f), V(0f, 2.75f, 0f), 0.035f, 0.035f, 6, Zinc, Zinc);
                    Plate(m, look);
                    break;
                case Kind.Crossing:
                    // Listras ao longo da rua e a linha de retenção na mão de quem chega. +Z olha para o motorista.
                    for (int k = 0; k < 11; k++)
                    {
                        float x = (k - 5) * 1.18f, wear = 0.9f + 0.1f * H(k, 520);
                        Decal(m, x - 0.27f, -1.55f, x + 0.27f, 1.25f, C(0.70f * wear, 0.70f * wear, 0.67f * wear));
                    }
                    Decal(m, -5.3f, 1.95f, -0.12f, 2.35f, C(0.68f, 0.68f, 0.65f));
                    break;
            }
        }

        /// <summary>Tinta no chão: um retângulo um dedo acima do asfalto, com o abaulado da pista.</summary>
        static void Decal(MeshBuilder m, float x0, float z0, float x1, float z1, Color c)
        {
            const float up = 0.03f;
            m.Quad(V(x0, up, z0), V(x0, up, z1), V(x1, up, z1), V(x1, up, z0), c);
        }

        /// <summary>Onde ficam as lâmpadas de um semáforo: a cabeça do braço e a do poste.</summary>
        static readonly Vector3[] Heads = { V(4.7f, 5.1f, 0.06f), V(0.24f, 2.75f, 0.06f) };

        static void Head(MeshBuilder m, Vector3 p)
        {
            m.Box(p, V(0.36f, 1.04f, 0.20f), Black);
            m.Box(p + V(0f, 0f, -0.11f), V(0.56f, 1.24f, 0.02f), Black);
            for (int k = 0; k < 3; k++)
            {
                Vector3 c = p + V(0f, 0.32f - k * 0.32f, 0.10f);
                m.Cylinder(c, c + V(0f, 0f, 0.015f), 0.115f, 0.115f, 10, Black, k == 0 ? C(0.10f, 0.012f, 0.01f) : k == 1 ? C(0.10f, 0.07f, 0.01f) : C(0.012f, 0.075f, 0.03f));
                // Pestana em cima de cada lâmpada.
                m.Box(c + V(0f, 0.13f, 0.10f), V(0.27f, 0.015f, 0.20f), Black);
            }
        }

        /// <summary>As lâmpadas acesas de um semáforo, no mesmo lugar das apagadas: 0 vermelho, 1 amarelo, 2 verde.</summary>
        public static MeshBuilder Bulbs(int signal)
        {
            MeshBuilder m = new MeshBuilder();
            m.Uv = Glow(4.2f);
            Color c = signal == 0 ? C(1f, 0.10f, 0.05f) : signal == 1 ? C(1f, 0.58f, 0.06f) : C(0.10f, 1f, 0.42f);
            foreach (Vector3 h in Heads)
            {
                Vector3 p = h + V(0f, 0.32f - signal * 0.32f, 0.117f);
                m.Cylinder(p, p + V(0f, 0f, 0.012f), 0.105f, 0.095f, 10, c, c);
            }
            return m;
        }

        static void Disc(MeshBuilder m, Vector3 p, float r, Color c, int sides = 18)
        {
            Vector3 mid = p;
            for (int k = 0; k < sides; k++)
            {
                float a = (k + 0.5f) * Mathf.PI * 2f / sides, b = (k + 1.5f) * Mathf.PI * 2f / sides;
                m.Facing(mid, p + V(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0f), p + V(Mathf.Sin(b) * r, Mathf.Cos(b) * r, 0f), p + V(Mathf.Sin(b) * r, Mathf.Cos(b) * r, 0f), V(0f, 0f, 1f), c);
            }
        }

        static void Plate(MeshBuilder m, int look)
        {
            Color red = C(0.62f, 0.04f, 0.03f), ink = C(0.04f, 0.04f, 0.045f), yellow = C(0.84f, 0.56f, 0.04f), blue = C(0.04f, 0.16f, 0.46f);
            Vector3 p = V(0f, 2.45f, 0.045f);
            switch (look)
            {
                case 0: case 1: // velocidade máxima
                    m.Cylinder(p + V(0f, 0f, -0.012f), p + V(0f, 0f, -0.002f), 0.33f, 0.33f, 18, Zinc, Zinc);
                    Disc(m, p, 0.33f, red);
                    Disc(m, p + V(0f, 0f, 0.004f), 0.255f, Paint0);
                    Digit(m, p + V(0.085f, 0f, 0.008f), look == 0 ? 5 : 8, ink);
                    Digit(m, p + V(-0.085f, 0f, 0.008f), 0, ink);
                    break;
                case 2: // travessia de pedestre
                {
                    Vector3 up = V(0f, 0.44f, 0f), side = V(0.44f, 0f, 0f);
                    m.Facing(p - up, p - side, p + up, p + side, V(0f, 0f, 1f), yellow);
                    m.Facing(p - up + V(0f, 0f, -0.01f), p - side + V(0f, 0f, -0.01f), p + up + V(0f, 0f, -0.01f), p + side + V(0f, 0f, -0.01f), V(0f, 0f, -1f), Zinc);
                    Disc(m, p + V(0f, 0.16f, 0.005f), 0.045f, ink, 10);
                    Bar(m, p + V(0f, 0.02f, 0.005f), 0.055f, 0.20f, 0f, ink);
                    Bar(m, p + V(0.05f, -0.15f, 0.005f), 0.045f, 0.20f, 24f, ink);
                    Bar(m, p + V(-0.05f, -0.15f, 0.005f), 0.045f, 0.20f, -24f, ink);
                    Bar(m, p + V(0.065f, 0.05f, 0.005f), 0.035f, 0.16f, 42f, ink);
                    Bar(m, p + V(-0.065f, 0.05f, 0.005f), 0.035f, 0.16f, -42f, ink);
                    break;
                }
                case 3: // estacionamento
                    m.Box(p + V(0f, 0f, -0.01f), V(0.5f, 0.62f, 0.016f), Zinc);
                    m.Facing(p + V(-0.24f, -0.30f, 0f), p + V(-0.24f, 0.30f, 0f), p + V(0.24f, 0.30f, 0f), p + V(0.24f, -0.30f, 0f), V(0f, 0f, 1f), blue);
                    // A letra é vista de frente: o lado esquerdo de quem lê é +X.
                    Bar(m, p + V(0.085f, 0f, 0.005f), 0.06f, 0.38f, 0f, Paint0);
                    Bar(m, p + V(-0.01f, 0.16f, 0.005f), 0.20f, 0.06f, 0f, Paint0);
                    Bar(m, p + V(-0.01f, 0.0f, 0.005f), 0.20f, 0.06f, 0f, Paint0);
                    Bar(m, p + V(-0.085f, 0.08f, 0.005f), 0.06f, 0.20f, 0f, Paint0);
                    break;
                default: // siga em frente
                    m.Cylinder(p + V(0f, 0f, -0.012f), p + V(0f, 0f, -0.002f), 0.32f, 0.32f, 18, Zinc, Zinc);
                    Disc(m, p, 0.32f, blue);
                    Bar(m, p + V(0f, -0.06f, 0.005f), 0.075f, 0.30f, 0f, Paint0);
                    m.Facing(p + V(-0.14f, 0.06f, 0.005f), p + V(0f, 0.22f, 0.005f), p + V(0.14f, 0.06f, 0.005f), p + V(0.14f, 0.06f, 0.005f), V(0f, 0f, 1f), Paint0);
                    break;
            }
        }

        static void Bar(MeshBuilder m, Vector3 p, float w, float h, float degrees, Color c)
        {
            float a = degrees * Mathf.Deg2Rad;
            Vector3 x = V(Mathf.Cos(a), Mathf.Sin(a), 0f) * (w * 0.5f), y = V(-Mathf.Sin(a), Mathf.Cos(a), 0f) * (h * 0.5f);
            m.Facing(p - x - y, p - x + y, p + x + y, p + x - y, V(0f, 0f, 1f), c);
        }

        /// <summary>Um algarismo de sete traços.</summary>
        static void Digit(MeshBuilder m, Vector3 p, int n, Color c)
        {
            int on = n == 0 ? 0x77 : n == 5 ? 0x6B : 0x7F; // em cima, cima-esquerda, cima-direita, meio, baixo-esquerda, baixo-direita, embaixo
            const float w = 0.055f, h = 0.10f, t = 0.034f;
            if ((on & 0x40) != 0) Bar(m, p + V(0f, h, 0f), w * 2f + t, t, 0f, c);
            if ((on & 0x20) != 0) Bar(m, p + V(w, h * 0.5f, 0f), t, h, 0f, c);
            if ((on & 0x10) != 0) Bar(m, p + V(-w, h * 0.5f, 0f), t, h, 0f, c);
            if ((on & 0x08) != 0) Bar(m, p, w * 2f, t, 0f, c);
            if ((on & 0x04) != 0) Bar(m, p + V(w, -h * 0.5f, 0f), t, h, 0f, c);
            if ((on & 0x02) != 0) Bar(m, p + V(-w, -h * 0.5f, 0f), t, h, 0f, c);
            if ((on & 0x01) != 0) Bar(m, p + V(0f, -h, 0f), w * 2f + t, t, 0f, c);
        }

        // ------------------------------------------------------------ detalhes dos prédios
        static readonly Color[] Awnings = { C(0.42f, 0.07f, 0.05f), C(0.08f, 0.20f, 0.30f), C(0.10f, 0.24f, 0.14f), C(0.50f, 0.36f, 0.12f), C(0.16f, 0.16f, 0.18f) };

        /// <summary>Marquises, frisos, caixas d'água, ar-condicionado e antenas dos prédios de um ladrilho; só aparecem de perto.</summary>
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
            Color stone = C(b.Color.r * 0.86f, b.Color.g * 0.86f, b.Color.b * 0.86f);
            float street = lo.y + 3.55f;
            // Friso em cima do térreo e cornija no alto.
            Band(m, b.Center, b.Size, street, 0.20f, 0.16f, stone);
            Band(m, b.Center, b.Size, hi.y - 0.12f, 0.24f, 0.22f, stone);
            Vector3 inner = b.Center;
            for (int side = 0; side < 4; side++)
            {
                float a = side * Mathf.PI * 0.5f;
                Vector3 o = V(Mathf.Sin(a), 0f, Mathf.Cos(a)), u = V(o.z, 0f, -o.x);
                float deep = side % 2 == 0 ? b.Size.z * 0.5f : b.Size.x * 0.5f, wide = side % 2 == 0 ? b.Size.x : b.Size.z;
                Vector3 face = V(inner.x, lo.y, inner.z) + o * deep;
                Vector3 test = face + o * 6f;
                bool front = w.Track.CityDistance(test.x, test.z) < 0f && !w.Track.OnBlock(test.x, test.z);
                if (front && H(s + side, 530) < 0.62f)
                {
                    // Loja: toldo inclinado por cima da calçada e letreiro aceso à noite.
                    Color c = Awnings[(int)(H(s + side, 531) * 4.99f)];
                    float half = wide * (0.28f + 0.16f * H(s + side, 532));
                    Vector3 top = face + V(0f, 3.25f, 0f) + o * 0.03f, low = face + V(0f, 2.72f, 0f) + o * 1.35f;
                    m.Facing(top - u * half, top + u * half, low + u * half, low - u * half, V(0f, 1f, 0f) + o, c);
                    m.Facing(top - u * half - V(0f, 0.03f, 0f), top + u * half - V(0f, 0.03f, 0f), low + u * half - V(0f, 0.03f, 0f), low - u * half - V(0f, 0.03f, 0f), V(0f, -1f, 0f) - o, C(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f));
                    m.Facing(low - u * half, low + u * half, low + u * half - V(0f, 0.22f, 0f), low - u * half - V(0f, 0.22f, 0f), o, c);
                    m.Uv = NightGlow(1.5f);
                    m.Box(face + V(0f, 3.0f, 0f) * 1f + o * 0.06f + V(0f, 0.62f, 0f), V(half * 1.1f, 0.42f, 0.10f), u, Vector3.up, o, Color.Lerp(c, C(0.95f, 0.90f, 0.78f), 0.72f));
                    m.Uv = Plain;
                }
                // Ar-condicionado pendurado nas paredes de trás e de lado.
                if (!front || H(s + side, 533) < 0.45f)
                    for (int k = 0; k < 2; k++)
                    {
                        float y = lo.y + 1.3f + 3.2f * (1 + (int)(H(s * 5 + side * 7 + k, 534) * Mathf.Max(1f, b.Size.y / 3.2f - 2.5f)));
                        if (y > hi.y - 2f) continue;
                        m.Box(V(face.x, y, face.z) + o * 0.20f + u * ((int)((H(s * 5 + side * 7 + k, 535) - 0.5f) * wide / 2.6f) * 2.6f + 1.3f), V(0.78f, 0.52f, 0.36f), u, Vector3.up, o, C(0.66f, 0.66f, 0.64f));
                    }
            }
            // Telhado: caixas de ar, dutos, caixa d'água e antena.
            if (b.Step) Band(m, crown.Center, crown.Size, crown.Center.y + crown.Size.y * 0.5f - 0.12f, 0.24f, 0.22f, stone);
            b = crown;
            float roof = b.Center.y + b.Size.y * 0.5f - 0.7f;
            for (int k = 0; k < 3; k++)
            {
                float x = (H(s + k, 540) - 0.5f) * (b.Size.x - 4f), z = (H(s + k, 541) - 0.5f) * (b.Size.z - 4f);
                Vector3 p = V(b.Center.x + x, roof, b.Center.z + z);
                m.Box(p + V(0f, 0.55f, 0f), V(1.5f, 0.9f, 1.0f), C(0.58f, 0.59f, 0.60f));
                m.Cylinder(p + V(0f, 1.0f, 0f), p + V(0f, 1.06f, 0f), 0.36f, 0.36f, 8, Dark, Black);
            }
            if (H(s, 542) < 0.34f)
            {
                // Caixa d'água redonda sobre pés.
                Vector3 p = V(b.Center.x + (H(s, 543) - 0.5f) * (b.Size.x - 5f), roof, b.Center.z + (H(s, 544) - 0.5f) * (b.Size.z - 5f));
                for (int k = 0; k < 4; k++) m.Box(p + V(k % 2 == 0 ? -0.85f : 0.85f, 0.9f, k < 2 ? -0.85f : 0.85f), V(0.14f, 1.8f, 0.14f), Dark);
                m.Cylinder(p + V(0f, 1.8f, 0f), p + V(0f, 4.2f, 0f), 1.3f, 1.3f, 12, H(s, 545) < 0.5f ? C(0.36f, 0.25f, 0.17f) : C(0.50f, 0.54f, 0.58f), Dark);
                m.Cylinder(p + V(0f, 4.2f, 0f), p + V(0f, 5.0f, 0f), 1.42f, 0.06f, 12, Dark, Dark);
            }
            else if (H(s, 546) < 0.4f)
            {
                Vector3 p = V(b.Center.x + (H(s, 547) - 0.5f) * (b.Size.x - 4f), roof, b.Center.z + (H(s, 548) - 0.5f) * (b.Size.z - 4f));
                m.Cylinder(p, p + V(0f, 5.5f, 0f), 0.05f, 0.03f, 5, Zinc, Zinc);
                for (int k = 0; k < 4; k++) m.Box(p + V(0f, 3.4f + k * 0.55f, 0f), V(1.3f - 0.22f * k, 0.03f, 0.03f), Zinc);
                if (b.Size.y > 26f) { m.Uv = NightGlow(4f); m.Box(p + V(0f, 5.55f, 0f), V(0.16f, 0.16f, 0.16f), C(1f, 0.08f, 0.05f)); m.Uv = Plain; }
            }
        }

        /// <summary>Um friso em volta do prédio inteiro.</summary>
        static void Band(MeshBuilder m, Vector3 center, Vector3 size, float y, float tall, float out1, Color c)
        {
            for (int side = 0; side < 4; side++)
            {
                float a = side * Mathf.PI * 0.5f, deep = (side % 2 == 0 ? size.z : size.x) * 0.5f, wide = (side % 2 == 0 ? size.x : size.z) * 0.5f;
                Vector3 o = V(Mathf.Sin(a), 0f, Mathf.Cos(a)), u = V(o.z, 0f, -o.x), p = V(center.x, y, center.z) + o * deep, e = u * (wide + out1), up = V(0f, tall * 0.5f, 0f), far = o * out1;
                m.Facing(p + far - e - up, p + far - e + up, p + far + e + up, p + far + e - up, o, c);
                m.Facing(p - u * wide + up, p + far - e + up, p + far + e + up, p + u * wide + up, V(0f, 1f, 0f), c);
                m.Facing(p - u * wide - up, p + far - e - up, p + far + e - up, p + u * wide - up, V(0f, -1f, 0f), c);
            }
        }
    }
}
