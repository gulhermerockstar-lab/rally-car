using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>Mobília das ruas: postes, semáforos, pontos de ônibus, lixeiras, hidrantes, floreiras, placas, faixas de pedestre, orelhões e bancas de jornal.</summary>
    public static partial class Props
    {
        /// <summary>Peças miúdas, que de longe não se veem: ficam em uma malha à parte, com alcance curto.</summary>
        static bool Small(Kind k) { return k == Kind.Bin || k == Kind.Hydrant || k == Kind.Planter || k == Kind.StreetSign || k == Kind.BusStop || k == Kind.Crossing || k == Kind.Semaphore || k == Kind.Bench || k == Kind.Phone || k == Kind.Newsstand; }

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
                        Vector3 corner = center + outward * (half - 0.6f) + along * -25.5f;
                        int plate = (int)(H(seed, 503) * 7.99f);
                        if (plate == 5 && Lit(w, corner)) plate = 7; // onde há semáforo não há PARE
                        Set(w, Kind.StreetSign, corner, a - Mathf.PI * 0.5f, plate);
                        if (race) continue;
                        if (H(seed, 506) < 0.30f) Set(w, Kind.Newsstand, center + outward * (half - 1.45f) + along * -3.1f, a, seed);
                        if (H(seed, 507) < 0.38f) Set(w, Kind.Phone, center + outward * (half - 0.95f) + along * 13.4f, a + Mathf.PI, seed);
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

        /// <summary>Há um cruzamento com semáforo por perto?</summary>
        static bool Lit(WorldTiles w, Vector3 p)
        {
            if (w.Roads == null) return false;
            foreach (TrafficNet.Node n in w.Roads.Nodes)
                if (n.Light) foreach (TrafficNet.Lane l in n.In) { Vector3 q, f; l.At(l.Length, out q, out f); if ((q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z) < 30f * 30f) return true; }
            return false;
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
                {
                    // O braço aponta para a rua (+Z): base, poste cônico, curva suave e luminária achatada.
                    m.Cylinder(V(0f, -0.3f, 0f), V(0f, 1.0f, 0f), 0.12f, 0.105f, 6, Zinc, Zinc);
                    m.Cylinder(V(0f, 1.0f, 0f), V(0f, 5.9f, 0f), 0.08f, 0.055f, 5, Zinc, Zinc);
                    Vector3 last = V(0f, 5.9f, 0f);
                    for (int k = 1; k <= 3; k++) { float a = k * 0.48f; Vector3 p = V(0f, 5.9f + 0.62f * Mathf.Sin(a), 1.5f * (1f - Mathf.Cos(a))); m.Cylinder(last, p, 0.05f - 0.003f * k, 0.047f - 0.003f * k, 4, Zinc, Zinc); last = p; }
                    m.Hexahedron(V(-0.10f, 6.47f, 1.15f), V(0.10f, 6.47f, 1.15f), V(0.15f, 6.50f, 2.05f), V(-0.15f, 6.50f, 2.05f), V(-0.07f, 6.60f, 1.15f), V(0.07f, 6.60f, 1.15f), V(0.11f, 6.56f, 2.05f), V(-0.11f, 6.56f, 2.05f), Dark);
                    m.Uv = NightGlow(2.6f);
                    m.Box(V(0f, 6.478f, 1.72f), V(0.22f, 0.04f, 0.56f), C(1f, 0.90f, 0.72f));
                    m.Uv = Plain;
                    break;
                }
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
                    Color paint = look == 0 ? C(0.10f, 0.20f, 0.30f) : look == 1 ? C(0.34f, 0.12f, 0.09f) : C(0.13f, 0.27f, 0.19f);
                    // Colunas inclinadas, cobertura curva em balanço e vidro com faixa jateada.
                    for (int s = -1; s <= 1; s += 2)
                    {
                        m.Cylinder(V(s * 1.9f, -0.1f, -0.66f), V(s * 1.9f, 2.42f, -0.56f), 0.055f, 0.05f, 8, Zinc, Zinc);
                        m.Cylinder(V(s * 1.9f, 2.20f, -0.57f), V(s * 1.9f, 2.52f, 0.55f), 0.035f, 0.03f, 6, Zinc, Zinc);
                    }
                    float[] cz = { -0.92f, -0.5f, 0f, 0.5f, 0.84f }, cy = { 2.40f, 2.50f, 2.56f, 2.58f, 2.55f };
                    Vector3 far = V(2.15f, 0f, 0f), thick = V(0f, 0.07f, 0f);
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 p = V(0f, cy[k], cz[k]), q = V(0f, cy[k + 1], cz[k + 1]);
                        m.Facing(p - far, q - far, q + far, p + far, Vector3.up, paint);
                        m.Facing(p - far - thick, q - far - thick, q + far - thick, p + far - thick, Vector3.down, Paint0);
                        for (int s = -1; s <= 1; s += 2) m.Facing(p + far * s - thick, p + far * s, q + far * s, q + far * s - thick, V(s, 0f, 0f), paint);
                    }
                    m.Box(V(0f, 2.55f, 0.85f), V(4.32f, 0.20f, 0.05f), paint);
                    m.Uv = Gloss(1f);
                    for (int k = -1; k <= 1; k++) m.Box(V(k * 1.22f, 1.25f, -0.62f), V(1.18f, 1.75f, 0.02f), Glass);
                    m.Box(V(-1.9f, 1.25f, -0.15f), V(0.02f, 1.75f, 0.80f), Glass);
                    m.Uv = Plain;
                    for (int k = -1; k <= 1; k++) m.Box(V(k * 1.22f, 1.30f, -0.62f), V(1.18f, 0.10f, 0.026f), C(0.60f, 0.62f, 0.62f));
                    // Banco de ripas e o painel aceso à noite.
                    for (int k = 0; k < 4; k++) m.Box(V(-0.3f, 0.48f, -0.46f + k * 0.10f), V(2.6f, 0.04f, 0.08f), Plank);
                    for (int s = -1; s <= 1; s += 2) { m.Box(V(-0.3f + s, 0.24f, -0.31f), V(0.05f, 0.46f, 0.10f), Dark); m.Box(V(-0.3f + s, 0.44f, -0.31f), V(0.05f, 0.04f, 0.40f), Dark); }
                    m.Box(V(1.9f, 1.22f, -0.05f), V(0.14f, 1.95f, 1.06f), Dark);
                    m.Uv = NightGlow(1.1f);
                    Color sheet = look == 0 ? C(0.78f, 0.46f, 0.13f) : look == 1 ? C(0.14f, 0.44f, 0.54f) : C(0.74f, 0.72f, 0.64f), ink = look == 0 ? C(0.10f, 0.14f, 0.30f) : look == 1 ? C(0.86f, 0.84f, 0.76f) : C(0.56f, 0.10f, 0.08f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        // Sol, morros e um título em barras: um cartaz sem marca nenhuma.
                        m.Box(V(1.9f + s * 0.072f, 1.30f, -0.05f), V(0.015f, 1.62f, 0.92f), sheet);
                        float x = 1.9f + s * 0.083f;
                        Vector3 sun = V(x, 1.62f, 0.12f), n = V(s, 0f, 0f);
                        for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4f, b = a + Mathf.PI / 4f; Vector3 q = sun + V(0f, 0.17f * Mathf.Sin(b), 0.17f * Mathf.Cos(b)); m.Facing(sun, sun + V(0f, 0.17f * Mathf.Sin(a), 0.17f * Mathf.Cos(a)), q, q, n, ink); }
                        m.Facing(V(x, 0.52f, -0.49f), V(x, 1.22f, -0.49f), V(x, 1.02f, 0.02f), V(x, 0.52f, 0.02f), n, ink);
                        m.Facing(V(x, 0.52f, 0.02f), V(x, 1.02f, 0.02f), V(x, 1.34f, 0.39f), V(x, 0.52f, 0.39f), n, C(ink.r * 0.7f, ink.g * 0.7f, ink.b * 0.7f));
                        for (int k = 0; k < 2; k++) m.Box(V(x, 2.0f - k * 0.10f, -0.10f - k * 0.08f), V(0.01f, 0.05f, 0.66f - k * 0.2f), ink);
                    }
                    m.Uv = NightGlow(1.6f);
                    m.Box(V(0f, 2.44f, -0.1f), V(3f, 0.03f, 0.12f), C(0.85f, 0.95f, 1f));
                    m.Uv = Plain;
                    // Placa da parada, com o desenho de um ônibus.
                    Color sign = C(0.05f, 0.17f, 0.42f);
                    m.Cylinder(V(2.7f, -0.2f, 0.6f), V(2.7f, 2.75f, 0.6f), 0.035f, 0.035f, 6, Zinc, Zinc);
                    m.Box(V(2.7f, 2.46f, 0.6f), V(0.04f, 0.56f, 0.44f), sign);
                    m.Box(V(2.7f, 2.50f, 0.6f), V(0.05f, 0.24f, 0.30f), Paint0); m.Box(V(2.7f, 2.53f, 0.6f), V(0.056f, 0.09f, 0.25f), sign);
                    for (int s = -1; s <= 1; s += 2) m.Box(V(2.7f, 2.37f, 0.6f + s * 0.09f), V(0.05f, 0.05f, 0.06f), Paint0);
                    break;
                }
                case Kind.Bin:
                    if (look == 0)
                    {
                        // Papeleira de poste: caixa de plástico com tampa e boca.
                        m.Cylinder(V(0f, -0.1f, -0.17f), V(0f, 1.25f, -0.17f), 0.035f, 0.035f, 6, Zinc, Zinc);
                        m.Hexahedron(V(-0.15f, 0.42f, -0.11f), V(0.15f, 0.42f, -0.11f), V(0.15f, 0.42f, 0.10f), V(-0.15f, 0.42f, 0.10f), V(-0.20f, 0.98f, -0.13f), V(0.20f, 0.98f, -0.13f), V(0.20f, 0.98f, 0.17f), V(-0.20f, 0.98f, 0.17f), C(0.72f, 0.28f, 0.05f));
                        m.Hexahedron(V(-0.21f, 0.98f, -0.14f), V(0.21f, 0.98f, -0.14f), V(0.21f, 0.98f, 0.19f), V(-0.21f, 0.98f, 0.19f), V(-0.17f, 1.13f, -0.13f), V(0.17f, 1.13f, -0.13f), V(0.17f, 1.07f, 0.12f), V(-0.17f, 1.07f, 0.12f), Dark);
                        m.Box(V(0f, 0.90f, 0.168f), V(0.28f, 0.08f, 0.01f), Black);
                    }
                    else // Lixeira de ferro: ripas em volta do saco, que entra em Rounded.
                        for (int k = 0; k < 12; k++) { float a = k * Mathf.PI / 6f; Vector3 d = V(Mathf.Cos(a), 0f, Mathf.Sin(a)); m.Box(d * 0.25f + V(0f, 0.46f, 0f), V(0.055f, 0.80f, 0.015f), V(-d.z, 0f, d.x), Vector3.up, d, Dark); }
                    break;
                case Kind.Hydrant:
                {
                    // O corpo torneado entra em Rounded.
                    Color red = C(0.46f, 0.06f, 0.04f);
                    for (int s = -1; s <= 1; s += 2) m.Cylinder(V(s * 0.09f, 0.40f, 0f), V(s * 0.20f, 0.40f, 0f), 0.06f, 0.06f, 8, red, Zinc);
                    m.Cylinder(V(0f, 0.34f, 0.09f), V(0f, 0.34f, 0.22f), 0.075f, 0.075f, 8, red, Zinc);
                    break;
                }
                case Kind.Planter:
                {
                    Color pot = look == 0 ? Cement : C(0.42f, 0.28f, 0.20f);
                    if (look == 0) m.Box(V(0f, 0.28f, 0f), V(1.5f, 0.56f, 1.1f), pot); else m.Cylinder(V(0f, 0f, 0f), V(0f, 0.62f, 0f), 0.48f, 0.64f, 12, pot, pot);
                    m.Box(V(0f, look == 0 ? 0.57f : 0.60f, 0f), look == 0 ? V(1.34f, 0.04f, 0.94f) : V(0.8f, 0.06f, 0.8f), C(0.13f, 0.09f, 0.06f));
                    // A folhagem entra em Rounded; aqui, as flores.
                    for (int k = 0; k < 9; k++) m.Box(V((H(k, 516) - 0.5f) * (look == 0 ? 1.1f : 0.7f), 0.84f + 0.16f * H(k, 518), (H(k, 517) - 0.5f) * 0.66f), V(0.06f, 0.05f, 0.06f), look == 0 ? C(0.72f, 0.16f, 0.22f) : C(0.82f, 0.62f, 0.10f));
                    break;
                }
                case Kind.StreetSign:
                    // De frente para quem vem (+Z): velocidade (50 e 80), travessia, estacionamento, direção, PARE, lombada e nome da rua.
                    m.Cylinder(V(0f, -0.3f, 0f), V(0f, 2.75f, 0f), 0.035f, 0.035f, 6, Zinc, Zinc);
                    Plate(m, look);
                    break;
                case Kind.Phone:
                    // Orelhão: a concha entra em Rounded; aqui, o poste e o aparelho.
                    m.Cylinder(V(0f, -0.2f, -0.30f), V(0f, 2.0f, -0.30f), 0.05f, 0.05f, 8, Zinc, Zinc);
                    m.Box(V(0f, 1.34f, -0.20f), V(0.24f, 0.42f, 0.14f), C(0.10f, 0.16f, 0.30f));
                    m.Box(V(0.02f, 1.40f, -0.125f), V(0.12f, 0.16f, 0.01f), Steel);
                    m.Box(V(-0.15f, 1.36f, -0.14f), V(0.05f, 0.24f, 0.06f), Black);
                    break;
                case Kind.Newsstand:
                {
                    // Banca: caixa de metal com teto curvo, frente aberta para a calçada (-Z), revistas em degraus e luz por dentro.
                    Color paint = look == 0 ? C(0.10f, 0.24f, 0.17f) : C(0.16f, 0.22f, 0.34f), rib = C(paint.r * 0.7f, paint.g * 0.7f, paint.b * 0.7f);
                    m.Box(V(0f, 0.10f, 0f), V(3.0f, 0.20f, 1.9f), Dark);
                    m.Box(V(0f, 1.20f, 0.90f), V(2.9f, 2.1f, 0.06f), paint);
                    for (int k = 0; k < 4; k++) m.Box(V(0f, 0.55f + k * 0.42f, 0.94f), V(2.8f, 0.05f, 0.02f), rib);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        m.Box(V(s * 1.42f, 1.20f, 0.10f), V(0.06f, 2.1f, 1.6f), paint);
                        for (int k = 0; k < 4; k++) m.Box(V(s * 1.455f, 0.55f + k * 0.42f, 0.10f), V(0.02f, 0.05f, 1.5f), rib);
                    }
                    Vector3 w = V(1.56f, 0f, 0f);
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k * Mathf.PI / 6f, b = a + Mathf.PI / 6f;
                        Vector3 p = V(0f, 2.25f + 0.28f * Mathf.Sin(a), 1.02f * Mathf.Cos(a) - 0.06f), q = V(0f, 2.25f + 0.28f * Mathf.Sin(b), 1.02f * Mathf.Cos(b) - 0.06f);
                        m.Facing(p - w, q - w, q + w, p + w, V(0f, 1f, Mathf.Cos((a + b) * 0.5f)), C(0.56f, 0.57f, 0.57f));
                        for (int s = -1; s <= 1; s += 2) m.Facing(V(0f, 2.25f, -0.06f) + w * s, p + w * s, q + w * s, q + w * s, V(s, 0f, 0f), paint);
                    }
                    m.Box(V(0f, 2.24f, -0.06f), V(3.12f, 0.06f, 2.04f), Paint0);
                    // Degraus com capas coloridas.
                    for (int r = 0; r < 4; r++)
                    {
                        m.Box(V(0f, 0.50f + r * 0.36f, -0.55f + r * 0.28f), V(2.7f, 0.04f, 0.30f), Steel);
                        m.Uv = NightGlow(0.35f);
                        for (int k = 0; k < 9; k++)
                        {
                            Vector3 p = V(-1.30f + k * 0.29f, 0.53f + r * 0.36f, -0.62f + r * 0.28f), x = V(0.24f, 0f, 0f), y = V(0f, 0.29f, 0.08f);
                            m.Facing(p, p + y, p + x + y, p + x, V(0f, 0.2f, -1f), Color.Lerp(Shirts[(int)(H(k + r * 9, 571 + look) * 11.99f)], White, 0.25f * H(k, r + 572)));
                        }
                        m.Uv = Plain;
                    }
                    for (int s = -1; s <= 1; s += 2) m.Box(V(0f, 2.36f, s * 1.0f - 0.06f), V(2.4f, 0.28f, 0.05f), paint);
                    m.Uv = NightGlow(1.2f);
                    StrokeText.Write(m, "JORNAIS", V(0f, 2.36f, 0.97f), Vector3.left, Vector3.up, 0.018f, Paint0); StrokeText.Write(m, "JORNAIS", V(0f, 2.36f, -1.09f), Vector3.right, Vector3.up, 0.018f, Paint0);
                    m.Box(V(0f, 2.19f, -0.2f), V(2.2f, 0.03f, 0.10f), C(0.95f, 0.95f, 0.88f));
                    m.Uv = Plain;
                    break;
                }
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
                Disc(m, c + V(0f, 0f, 0.015f), 0.115f, k == 0 ? C(0.10f, 0.012f, 0.01f) : k == 1 ? C(0.10f, 0.07f, 0.01f) : C(0.012f, 0.075f, 0.03f), 10);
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
                    Rim(m, p, red);
                    Digit(m, p + V(0.085f, 0.035f, 0.008f), look == 0 ? 5 : 8, ink);
                    Digit(m, p + V(-0.085f, 0.035f, 0.008f), 0, ink);
                    StrokeText.Write(m, "KM", p + V(0f, -0.165f, 0.008f), Vector3.left, Vector3.up, 0.0055f, ink);
                    break;
                case 2: // travessia de pedestre
                {
                    Diamond(m, p, yellow, ink);
                    Disc(m, p + V(0f, 0.16f, 0.009f), 0.045f, ink, 10);
                    Bar(m, p + V(0f, 0.02f, 0.009f), 0.055f, 0.20f, 0f, ink);
                    Bar(m, p + V(0.05f, -0.15f, 0.009f), 0.045f, 0.20f, 24f, ink);
                    Bar(m, p + V(-0.05f, -0.15f, 0.009f), 0.045f, 0.20f, -24f, ink);
                    Bar(m, p + V(0.065f, 0.05f, 0.009f), 0.035f, 0.16f, 42f, ink);
                    Bar(m, p + V(-0.065f, 0.05f, 0.009f), 0.035f, 0.16f, -42f, ink);
                    break;
                }
                case 3: // estacionamento regulamentado: E dentro do aro vermelho
                    Rim(m, p, red);
                    Bar(m, p + V(0.075f, 0f, 0.008f), 0.055f, 0.30f, 0f, ink);
                    for (int k = -1; k <= 1; k++) Bar(m, p + V(-0.005f, k * 0.1225f, 0.008f), k == 0 ? 0.17f : 0.20f, 0.055f, 0f, ink);
                    m.Box(p + V(0f, -0.52f, -0.006f), V(0.5f, 0.24f, 0.012f), Paint0);
                    for (int k = 0; k < 2; k++) Bar(m, p + V(0f, -0.47f - k * 0.10f, 0.003f), 0.36f - 0.1f * k, 0.035f, 0f, ink);
                    break;
                case 5: // parada obrigatória
                    for (int k = 0; k < 8; k++)
                    {
                        float a = (k + 0.5f) * Mathf.PI / 4f, b = a + Mathf.PI / 4f;
                        Vector3 d = V(Mathf.Sin(a), Mathf.Cos(a), 0f), e = V(Mathf.Sin(b), Mathf.Cos(b), 0f), z = V(0f, 0f, 0.004f), q = V(0f, 0f, -0.012f);
                        m.Facing(p, p + d * 0.37f, p + e * 0.37f, p + e * 0.37f, V(0f, 0f, 1f), Paint0);
                        m.Facing(p + z, p + z + d * 0.34f, p + z + e * 0.34f, p + z + e * 0.34f, V(0f, 0f, 1f), red);
                        m.Facing(p + q, p + q + d * 0.37f, p + q + e * 0.37f, p + q + e * 0.37f, V(0f, 0f, -1f), Zinc);
                    }
                    StrokeText.Write(m, "PARE", p + V(0f, 0f, 0.009f), Vector3.left, Vector3.up, 0.0165f, Paint0);
                    break;
                case 6: // lombada
                {
                    Diamond(m, p, yellow, ink);
                    Vector3 o = p + V(0f, -0.06f, 0.009f);
                    Bar(m, p + V(0f, -0.08f, 0.009f), 0.44f, 0.05f, 0f, ink);
                    for (int k = 0; k < 6; k++) { float a = k * Mathf.PI / 6f, b = a + Mathf.PI / 6f; Vector3 q = o + V(0.15f * Mathf.Cos(b), 0.15f * Mathf.Sin(b), 0f); m.Facing(o, o + V(0.15f * Mathf.Cos(a), 0.15f * Mathf.Sin(a), 0f), q, q, V(0f, 0f, 1f), ink); }
                    break;
                }
                case 7: // duas placas de rua em cruz, no alto do poste
                    for (int k = 0; k < 2; k++)
                    {
                        Vector3 r = k == 0 ? Vector3.left : Vector3.back, n = Vector3.Cross(Vector3.up, r), c = V(0f, 2.62f - k * 0.26f, 0f) + r * 0.50f;
                        m.Box(c, V(0.92f, 0.24f, 0.02f), r, Vector3.up, n, blue);
                        // Cada lado se lê da esquerda para a direita de quem olha.
                        for (int s = -1; s <= 1; s += 2) StrokeText.Write(m, k == 0 ? "RUA 7" : "CENTRO", c + n * (s * 0.014f), Vector3.Cross(n * s, Vector3.up), Vector3.up, 0.0125f, Paint0);
                    }
                    break;
                default: // siga em frente
                    Rim(m, p, red);
                    Bar(m, p + V(0f, -0.05f, 0.008f), 0.065f, 0.24f, 0f, ink);
                    m.Facing(p + V(-0.12f, 0.05f, 0.008f), p + V(0f, 0.19f, 0.008f), p + V(0.12f, 0.05f, 0.008f), p + V(0.12f, 0.05f, 0.008f), V(0f, 0f, 1f), ink);
                    break;
            }
        }

        /// <summary>Placa de regulamentação: disco branco com aro vermelho.</summary>
        static void Rim(MeshBuilder m, Vector3 p, Color red)
        {
            m.Cylinder(p + V(0f, 0f, -0.012f), p + V(0f, 0f, -0.002f), 0.33f, 0.33f, 18, Zinc, Zinc);
            Disc(m, p, 0.33f, red);
            Disc(m, p + V(0f, 0f, 0.004f), 0.265f, Paint0);
        }

        /// <summary>Placa de advertência: losango amarelo com filete preto.</summary>
        static void Diamond(MeshBuilder m, Vector3 p, Color yellow, Color ink)
        {
            for (int k = 0; k < 4; k++)
            {
                float r = k == 0 || k == 3 ? 0.44f : k == 1 ? 0.41f : 0.385f;
                Vector3 up = V(0f, r, 0f), side = V(r, 0f, 0f), q = p + V(0f, 0f, k == 3 ? -0.01f : k * 0.003f);
                m.Facing(q - up, q - side, q + up, q + side, V(0f, 0f, k == 3 ? -1f : 1f), k == 1 ? ink : k == 3 ? Zinc : yellow);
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
    }
}
