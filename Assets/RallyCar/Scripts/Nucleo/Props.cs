using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Objetos que dão vida aos mapas: público, tendas, arquibancadas, cartazes, guard-rails, cercas, postes, barcos, arcos de pedra, letreiros...
    /// O sorteio é fixo por mapa, então todos os aparelhos veem o mesmo cenário. As cores vão nos vértices e tudo usa o material da cidade.
    /// UV.x = -2 marca o que tem luz própria, e UV.y a força dela.
    /// </summary>
    public static partial class Props
    {
        public enum Kind
        {
            Crowd, Stand, Tent, Van, Board, Flag, Bales, Tyres, Rolls, Logs, Barn, Pumpkins, Parasol, Kiosk, Lighthouse, Boat, Jetty,
            Windmill, WaterTower, RockArch, Hoodoo, Bridge, NeonArch, Lamp, Containers, ParkedCar, Bench, Hologram, SnowFence, Cone, Gantry, Station, Turbine, Balloon,
            StreetLamp, Semaphore, BusStop, Bin, Hydrant, Planter, StreetSign, Crossing,
            Phone, Newsstand
        }

        public struct Item { public Kind Kind; public Vector3 Position; public float Yaw, Size; public int Variant; }
        public struct Solid { public Vector3 Center, Size; public float Yaw; }
        public struct Lamp { public Vector3 Position; public Color Color; public float Radius, Power; }

        static readonly MeshBuilder bench = new MeshBuilder();
        static readonly Vector2 Plain = new Vector2(-1f, -1f);
        public static Vector2 Glow(float power) { return new Vector2(-2f, power); }
        /// <summary>Luz que só acende à noite (UV.x = -3).</summary>
        public static Vector2 NightGlow(float power) { return new Vector2(-3f, power); }

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static float H(int a, int b) { return Noise.Hash(a, b); }

        static readonly Color White = C(0.86f, 0.86f, 0.84f), Black = C(0.05f, 0.05f, 0.055f), Steel = C(0.52f, 0.54f, 0.57f), Dark = C(0.17f, 0.18f, 0.20f), Wood = C(0.36f, 0.24f, 0.15f), Plank = C(0.50f, 0.36f, 0.23f),
                              Red = C(0.70f, 0.07f, 0.05f), Blue = C(0.07f, 0.22f, 0.55f), Yellow = C(0.88f, 0.62f, 0.06f), Green = C(0.12f, 0.36f, 0.17f), Straw = C(0.76f, 0.60f, 0.28f), Concrete = C(0.60f, 0.59f, 0.57f);
        static readonly Color[] Paints = { Red, Blue, Yellow, White, Green, C(0.85f, 0.35f, 0.05f), C(0.10f, 0.42f, 0.46f), C(0.42f, 0.14f, 0.40f) };
        public static readonly Color[] Neon = { C(1f, 0.10f, 0.55f), C(0.08f, 0.80f, 1f), C(1f, 0.62f, 0.10f), C(0.25f, 1f, 0.45f), C(0.60f, 0.25f, 1f), C(1f, 0.16f, 0.12f) };
        static readonly string[] Brands = { "RALLY CAR", "NITRO MAX", "TURBO X", "DRIFT KING", "PISTA LIVRE", "VELOZ", "MOTOR 77", "GRIP" };
        static readonly string[] Signs = { "HOTEL", "BAR", "TURBO", "CAFE", "NITRO", "SUSHI", "DISCO", "CINE", "RAMEN", "ARCADE", "JAZZ", "24H" };

        // ------------------------------------------------------------ onde fica cada coisa
        /// <summary>Espalha os objetos nos ladrilhos. Chamado antes de plantar árvores, para reservar o lugar.</summary>
        public static void Plan(WorldTiles w)
        {
            TrackLayout t = w.Track;
            MapInfo map = w.Map;
            bool town = map.CityBlocks > 0;
            only = -1;
            if (map.Explore) { PlanWorld(w); return; }
            // Largada: arquibancada, tendas, carros de apoio e bandeiras.
            if (!town)
            {
                Beside(w, Kind.Stand, 16f, 1f, 17.5f, 0, 9f);
                Beside(w, Kind.Stand, -8f, 1f, 17.5f, 1, 9f);
                for (int k = 0; k < 5; k++) Beside(w, k % 2 == 0 ? Kind.Tent : Kind.Van, -14f + k * 9f, -1f, 17f, k, 4f);
                for (int k = 0; k < 9; k++) if (k != 4) Beside(w, Kind.Flag, -36f + k * 9f, k % 2 == 0 ? 1f : -1f, 11.2f, k, 0.6f);
            }
            // Público nos saltos e do lado de fora das curvas fechadas.
            foreach (float jump in map.JumpAt)
                for (int side = -1; side <= 1; side += 2)
                    for (int k = 0; k < 2; k++) Beside(w, Kind.Crowd, jump + 6f + k * 9f, side, 14f, (int)jump + k * 3 + side, 3.6f);
            float next = 60f;
            for (float d = 40f; d < t.Length - 40f; d += 4f)
            {
                float bend = Mathf.Abs(t.At(d).Curvature);
                if (d < next || bend < 1f / 48f || bend < Mathf.Abs(t.At(d - 4f).Curvature) || bend < Mathf.Abs(t.At(d + 4f).Curvature)) continue;
                next = d + 90f;
                int seed = (int)d;
                float outside = -Mathf.Sign(t.At(d).Curvature);
                Beside(w, Kind.Crowd, d + 6f, outside, 14.5f, seed, 3.6f);
                if (H(seed, 401) > 0.45f) Beside(w, Kind.Crowd, d - 4f, outside, 14.5f, seed + 1, 3.6f);
                // Proteção na parte de dentro, bem fora do traçado.
                if (map.Rail != Rail.None || map.Theme == Theme.Canyon)
                    Beside(w, map.Theme == Theme.Neon || map.Theme == Theme.Coast ? Kind.Tyres : Kind.Bales, d, -outside, 9.2f, seed, 1.2f);
            }
            int n = 0;
            for (float d = 130f; d < t.Length - 60f; d += 170f + 60f * H(n, 402), n++) Beside(w, Kind.Board, d, H(n, 403) < 0.5f ? -1f : 1f, 13.6f, n, 3.4f);

            switch (map.Theme)
            {
                case Theme.Snow:
                    Scatter(w, Kind.SnowFence, 26, 13f, 17f, 3f);
                    Scatter(w, Kind.Logs, 14, 15f, 30f, 3.2f);
                    break;
                case Theme.Mountain:
                    Scatter(w, Kind.Logs, 22, 14f, 34f, 3.2f);
                    Scatter(w, Kind.WaterTower, 2, 40f, 70f, 5f);
                    break;
                case Theme.Dry:
                    Scatter(w, Kind.Windmill, 6, 24f, 60f, 4f);
                    Scatter(w, Kind.WaterTower, 3, 28f, 60f, 5f);
                    Scatter(w, Kind.Bales, 16, 14f, 40f, 2.4f);
                    break;
                case Theme.Town:
                    Scatter(w, Kind.Rolls, 34, 18f, 70f, 2.4f);
                    Scatter(w, Kind.Barn, 5, 32f, 70f, 9f);
                    Scatter(w, Kind.Windmill, 4, 30f, 70f, 4f);
                    Scatter(w, Kind.Lamp, 0, 11f, 11f, 1f);
                    break;
                case Theme.Coast: Coast(w); break;
                case Theme.Autumn:
                    Scatter(w, Kind.Rolls, 26, 18f, 60f, 2.4f);
                    Scatter(w, Kind.Pumpkins, 22, 13f, 26f, 3f);
                    Scatter(w, Kind.Logs, 24, 13.5f, 30f, 3.2f);
                    Scatter(w, Kind.Barn, 5, 30f, 60f, 9f);
                    Scatter(w, Kind.Windmill, 3, 30f, 60f, 4f);
                    Straight(w, Kind.Bridge, 2, 46f, 7);
                    break;
                case Theme.Canyon:
                    Straight(w, Kind.RockArch, 3, 24f, 3);
                    Scatter(w, Kind.Hoodoo, 34, 17f, 62f, 3.6f);
                    Scatter(w, Kind.Windmill, 5, 20f, 44f, 4f);
                    Scatter(w, Kind.WaterTower, 4, 20f, 44f, 5f);
                    Scatter(w, Kind.Van, 8, 15f, 26f, 4f);
                    break;
                case Theme.Neon:
                    Straight(w, Kind.NeonArch, 9, 20f, 1);
                    Scatter(w, Kind.Containers, 26, 20f, 60f, 8f);
                    break;
            }
            // Postes de luz fora da cidade.
            if (map.Theme == Theme.Neon || map.Theme == Theme.Coast)
                for (float d = 0f; d < t.Length; d += 38f)
                {
                    RoadPath.Sample s = t.At(d);
                    if (map.Theme == Theme.Coast && t.Coast(s.Position.x, s.Position.z) > 150f) continue;
                    Beside(w, Kind.Lamp, d, (int)(d / 38f) % 2 == 0 ? 1f : -1f, 10.6f, 0, 0.3f);
                }
            if (town) Streets(w);
        }

        /// <summary>Região em que Put aceita colocar coisas; -1 = qualquer uma.</summary>
        static int only = -1;

        /// <summary>Mundo aberto: cada região recebe os objetos da sua paisagem, e a rodovia ganha placas, postes e postos de gasolina.</summary>
        static void PlanWorld(WorldTiles w)
        {
            TrackLayout t = w.Track;
            MapInfo map = w.Map;
            // Postos primeiro: precisam de lugar plano e livre.
            for (int k = 0; k < 7; k++)
                for (int j = 0; j < 14; j++)
                    if (Beside(w, Kind.Station, (k + 0.2f + j * 0.05f) / 7f * t.Length, (k + j) % 2 == 0 ? 1f : -1f, 27f, k, 12f)) break;
            for (int r = 0; r < w.Flora.Length; r++)
            {
                only = r;
                switch (w.Flora[r].Theme)
                {
                    case Theme.Snow:
                        Scatter(w, Kind.SnowFence, 30, 13f, 17f, 3f); Scatter(w, Kind.Logs, 22, 15f, 30f, 3.2f); Scatter(w, Kind.Van, 5, 16f, 24f, 4f); Scatter(w, Kind.Tent, 6, 16f, 26f, 4f); Scatter(w, Kind.Flag, 14, 11.5f, 13f, 0.6f);
                        break;
                    case Theme.Mountain:
                        Scatter(w, Kind.Logs, 26, 14f, 34f, 3.2f); Scatter(w, Kind.WaterTower, 2, 30f, 60f, 5f); Scatter(w, Kind.Van, 6, 15f, 24f, 4f); Scatter(w, Kind.Tent, 6, 16f, 30f, 4f); Scatter(w, Kind.Bales, 10, 13f, 20f, 2.4f);
                        break;
                    case Theme.Dry:
                        Scatter(w, Kind.Turbine, 14, 60f, 190f, 5f); Scatter(w, Kind.Windmill, 7, 22f, 60f, 4f); Scatter(w, Kind.WaterTower, 3, 26f, 60f, 5f); Scatter(w, Kind.Bales, 22, 14f, 40f, 2.4f); Scatter(w, Kind.Barn, 3, 30f, 60f, 9f);
                        break;
                    case Theme.Town:
                        Scatter(w, Kind.Rolls, 60, 18f, 90f, 2.4f); Scatter(w, Kind.Barn, 6, 30f, 70f, 9f); Scatter(w, Kind.Windmill, 5, 26f, 70f, 4f); Scatter(w, Kind.Containers, 10, 20f, 60f, 8f);
                        break;
                    case Theme.Autumn:
                        Scatter(w, Kind.Rolls, 26, 18f, 60f, 2.4f); Scatter(w, Kind.Pumpkins, 30, 13f, 26f, 3f); Scatter(w, Kind.Logs, 26, 13.5f, 30f, 3.2f); Scatter(w, Kind.Barn, 5, 30f, 60f, 9f); Scatter(w, Kind.Tent, 6, 16f, 26f, 4f);
                        break;
                    case Theme.Canyon:
                        Scatter(w, Kind.Hoodoo, 60, 17f, 90f, 3.6f); Scatter(w, Kind.Windmill, 5, 20f, 44f, 4f); Scatter(w, Kind.WaterTower, 4, 20f, 44f, 5f); Scatter(w, Kind.Van, 8, 15f, 26f, 4f);
                        break;
                }
            }
            only = -1;
            foreach (SideRoad road in t.Extra)
            {
                Theme theme = road.Look == null ? map.Theme : road.Look.Theme;
                if (theme == Theme.Canyon) Straight(w, Kind.RockArch, 3, 24f, 3, road);
                else if (theme == Theme.Autumn) Straight(w, Kind.Bridge, 2, 46f, 7, road);
                else if (road.Surface == Surface.Asphalt) Straight(w, Kind.NeonArch, 2, 20f, 1, road);
            }
            // Pórticos verdes: o nome da região que vem pela frente, nos dois sentidos.
            for (float d = 260f; d < t.Length - 100f; d += 640f)
            {
                RoadPath.Sample s = t.At(d), a = t.At(d + 520f), b = t.At(d - 520f);
                // As pernas não caem na boca de uma estrada: o pórtico anda até passar dela.
                for (float u = 20f; u < 200f && (w.ExtraDistance(s.Position.x + s.Right.x * 13.2f, s.Position.z + s.Right.z * 13.2f) < 12f || w.ExtraDistance(s.Position.x - s.Right.x * 13.2f, s.Position.z - s.Right.z * 13.2f) < 12f); u += 20f) s = t.At(d + u);
                Keep(w, new Item { Kind = Kind.Gantry, Position = s.Position, Yaw = Mathf.Atan2(s.Forward.x, s.Forward.z), Size = 1f, Variant = MapInfo.IndexOf(w.SheetAt(a.Position.x, a.Position.z).Key) * 16 + MapInfo.IndexOf(w.SheetAt(b.Position.x, b.Position.z).Key) });
                for (int side = -1; side <= 1; side += 2) { Vector3 p = s.Position + s.Right * t.Out(side * 9.4f); w.Take(p.x, p.z, 2f); }
            }
            int n = 0;
            for (float d = 130f; d < t.Length - 60f; d += 260f + 60f * H(n, 402), n++) Beside(w, Kind.Board, d, H(n, 403) < 0.5f ? -1f : 1f, 13.8f, n, 3.4f);
            for (float d = 0f; d < t.Length; d += 52f) for (int side = -1; side <= 1; side += 2) Beside(w, Kind.Lamp, d + (side > 0 ? 0f : 26f), side, 10.4f, 0, 0.3f);
            // Balões parados no céu, um de cada cor.
            for (int k = 0; k < 16; k++)
            {
                RoadPath.Sample s = t.At((k + 0.5f * H(k, 451)) / 16f * t.Length);
                Vector3 p = s.Position + s.Right * ((H(k, 452) < 0.5f ? -1f : 1f) * (70f + 170f * H(k, 453))) + Vector3.up * (55f + 60f * H(k, 454));
                if (w.Inside(p.x, p.z, 20f)) Keep(w, new Item { Kind = Kind.Balloon, Position = p, Yaw = H(k, 455) * 6f, Size = 1f, Variant = k });
            }
            Coast(w);
            Streets(w);
        }

        static void Coast(WorldTiles w)
        {
            TrackLayout t = w.Track;
            MapInfo map = w.Map;
            float low = map.Center.y - map.HalfZ + 60f, high = map.Center.y + map.HalfZ - 60f;
            int n = 0;
            for (float z = low; z < high; z += 11f + 7f * H(n, 410), n++)
            {
                float line = map.CoastLine - t.Coast(map.CoastLine, z);
                if (H(n, 411) < 0.72f) Put(w, Kind.Parasol, V(line + 13f + 16f * H(n, 412), 0f, z), H(n, 413) * 6.28f, n, 1f, 2.6f, 11f);
                if (n % 5 == 2 && !Put(w, Kind.Kiosk, V(line + 34f, 0f, z), -Mathf.PI * 0.5f, n, 1f, 4f, 13.5f)) Put(w, Kind.Kiosk, V(line + 22f, 0f, z), -Mathf.PI * 0.5f, n, 1f, 4f, 13.5f);
                if (n % 3 == 0)
                {
                    Item boat = new Item { Kind = Kind.Boat, Position = V(line - 35f - 230f * H(n, 414), t.SeaLevel - 0.35f, z), Yaw = H(n, 415) * 6.28f, Size = 0.9f + 0.7f * H(n, 416), Variant = n };
                    Keep(w, boat);
                }
                if (n % 16 == 8) Keep(w, new Item { Kind = Kind.Jetty, Position = V(line - 12f, t.SeaLevel + 1.1f, z), Yaw = -Mathf.PI * 0.5f, Size = 1f, Variant = n });
            }
            // Farol numa pedra dentro da água, visto de quase toda a orla.
            float at = map.Center.y + 60f, edge = map.CoastLine - t.Coast(map.CoastLine, at);
            Keep(w, new Item { Kind = Kind.Lighthouse, Position = V(edge - 62f, t.SeaLevel - 1f, at), Yaw = 0.6f, Size = 1f });
        }

        /// <summary>Carros estacionados e bancos nas ruas por onde a corrida não passa.</summary>
        static void Streets(WorldTiles w)
        {
            MapInfo map = w.Map;
            TrackLayout t = w.Track;
            const float half = MapInfo.Street * 0.5f - MapInfo.StreetHalf;
            for (int bz = 0; bz < map.CityBlocks; bz++)
                for (int bx = 0; bx < map.CityBlocks; bx++)
                    for (int side = 0; side < 4; side++)
                    {
                        float a = side * Mathf.PI * 0.5f;
                        Vector3 center = V(map.CityMin.x + (bx + 0.5f) * MapInfo.Street, t.CityLevel, map.CityMin.y + (bz + 0.5f) * MapInfo.Street), outward = V(Mathf.Sin(a), 0f, Mathf.Cos(a)), along = V(outward.z, 0f, -outward.x);
                        for (int k = 0; k < 9; k++)
                        {
                            int seed = bx * 97 + bz * 1543 + side * 31 + k * 7;
                            float u = -26f + k * 6.5f;
                            Vector3 p = center + outward * (half + 1.35f) + along * u;
                            float d, l, y;
                            t.Project(p.x, p.z, out d, out l, out y);
                            if (Mathf.Abs(l) > 11.5f && w.ExtraDistance(p.x, p.z) > 11.5f)
                            {
                                if (H(seed, 420) < 0.27f) Keep(w, new Item { Kind = Kind.ParkedCar, Position = p + V(0f, WorldTiles.StreetDrop, 0f), Yaw = a + Mathf.PI * 0.5f, Size = 1f, Variant = seed });
                            }
                            else if (k % 4 == 2 && H(seed, 421) < 0.6f) Keep(w, new Item { Kind = Kind.Crowd, Position = p - outward * 4.6f + V(0f, TrackLayout.Curb, 0f), Yaw = a, Size = 1f, Variant = seed });
                            if (k == 4) Keep(w, new Item { Kind = Kind.Bench, Position = p - outward * 3.4f + V(0f, TrackLayout.Curb, 0f), Yaw = a, Size = 1f, Variant = seed });
                        }
                    }
            Furnish(w);
            if (!map.Neon) return;
            // Holograma na praça do parque.
            for (int bz = 0; bz < map.CityBlocks; bz++)
                if (WorldTiles.IsPark(3, bz)) Keep(w, new Item { Kind = Kind.Hologram, Position = V(map.CityMin.x + 3.5f * MapInfo.Street, t.CityLevel + 2.4f, map.CityMin.y + (bz + 0.5f) * MapInfo.Street), Size = 1f });
        }

        static void Keep(WorldTiles w, Item o) { w.Tiles[w.TileIndex(o.Position.x, o.Position.z)].Items.Add(o); }

        /// <summary>Ao lado da pista, de frente para ela.</summary>
        static bool Beside(WorldTiles w, Kind kind, float distance, float side, float away, int variant, float radius)
        {
            RoadPath.Sample s = w.Track.At(distance);
            Vector3 p = s.Position + s.Right * w.Track.Out(side * away), look = s.Right * -side;
            float yaw = Mathf.Atan2(look.x, look.z);
            if (kind == Kind.Board) { look = (look * 0.55f - s.Forward).normalized; yaw = Mathf.Atan2(look.x, look.z); }
            return Put(w, kind, p, yaw, variant, 1f, radius, Mathf.Min(away - radius * 0.5f, away - 0.6f));
        }

        /// <param name="road">Distância mínima até o meio da pista.</param>
        static bool Put(WorldTiles w, Kind kind, Vector3 p, float yaw, int variant, float size, float radius, float road)
        {
            TrackLayout t = w.Track;
            float d, l, h;
            if (only >= 0 && w.RegionAt(p.x, p.z) != only) return false;
            if (!w.Inside(p.x, p.z, 20f + radius) || t.CityDistance(p.x, p.z) < radius + 5f || t.Coast(p.x, p.z) < radius * 0.5f || t.Map.Lake && t.LakeDistance(p.x, p.z) < 1.15f) return false;
            t.Project(p.x, p.z, out d, out l, out h);
            if (Mathf.Abs(l) < road || w.ExtraDistance(p.x, p.z) < radius + 9f || w.NearHouse(p.x, p.z) || !w.Free(p.x, p.z, radius)) return false;
            float low = w.GroundHeight(p.x, p.z), high = low;
            for (int k = 0; k < 4; k++)
            {
                float g = w.GroundHeight(p.x + (k % 2 * 2 - 1) * radius * 0.6f, p.z + (k / 2 * 2 - 1) * radius * 0.6f);
                low = Mathf.Min(low, g); high = Mathf.Max(high, g);
            }
            if (high - low > 0.6f + radius * 0.35f) return false;
            p.y = kind == Kind.Hoodoo ? low : (low + high) * 0.5f;
            w.Take(p.x, p.z, radius);
            Keep(w, new Item { Kind = kind, Position = p, Yaw = yaw, Size = size, Variant = variant });
            return true;
        }

        static void Scatter(WorldTiles w, Kind kind, int count, float near, float far, float radius)
        {
            int tries = only >= 0 ? count * 40 : count * 4;
            for (int k = 0, done = 0; k < tries && done < count; k++)
            {
                int seed = k + (int)kind * 1009;
                // No mundo aberto as trilhas também recebem objetos.
                RoadPath path = only >= 0 && k % 2 == 1 ? (RoadPath)w.Track.Extra[k / 2 % w.Track.Extra.Length] : w.Track;
                RoadPath.Sample s = path.At((k * 0.6180340f % 1f) * path.Length);
                float side = H(seed, 430) < 0.5f ? -1f : 1f;
                Vector3 p = s.Position + s.Right * path.Out(side * Mathf.Lerp(near, far, H(seed, 431)));
                if (Put(w, kind, p, Mathf.Atan2(-s.Right.x * side, -s.Right.z * side) + (H(seed, 432) - 0.5f) * 0.9f, seed, 0.85f + 0.4f * H(seed, 433), radius, near - 1f)) done++;
            }
        }

        /// <summary>Peças que passam por cima da pista: só em retas, longe da largada, dos saltos e uma da outra.</summary>
        static void Straight(WorldTiles w, Kind kind, int count, float length, int salt, RoadPath t = null)
        {
            TrackLayout main = w.Track;
            bool side0 = t != null;
            if (!side0) t = main;
            float gap = t.Length / count;
            for (int k = 0; k < count; k++)
            {
                float best = -1f, calm = 1f / 160f;
                for (float d = gap * (k + 0.15f); d < gap * (k + 0.85f); d += 6f)
                {
                    float bend = 0f;
                    for (float u = -length * 0.5f - 8f; u <= length * 0.5f + 8f; u += 5f) bend = Mathf.Max(bend, Mathf.Abs(t.At(d + u).Curvature));
                    bool busy = d < 70f || d > t.Length - 70f || main.Map.Lake && main.LakeDistance(t.At(d).Position.x, t.At(d).Position.z) < 1.3f;
                    foreach (float j in main.Map.JumpAt) busy |= !side0 && Mathf.Abs(d - j) < length * 0.5f + 45f;
                    foreach (float c in main.Checkpoints) busy |= !side0 && Mathf.Abs(d - c) < length * 0.5f + 12f;
                    if (busy || bend > calm) continue;
                    calm = bend; best = d;
                }
                if (best < 0f) continue;
                RoadPath.Sample s = t.At(best);
                Keep(w, new Item { Kind = kind, Position = s.Position, Yaw = Mathf.Atan2(s.Forward.x, s.Forward.z), Size = 1f, Variant = k + salt });
                for (float u = -length * 0.5f; u <= length * 0.5f; u += 6f)
                    for (int side = -1; side <= 1; side += 2) { Vector3 p = t.At(best + u).Position + t.At(best + u).Right * t.Out(side * 12f); w.Take(p.x, p.z, 4f); }
            }
        }

        // ------------------------------------------------------------ malhas
        static readonly Dictionary<int, MeshBuilder> models = new Dictionary<int, MeshBuilder>();

        /// <summary>Tudo que enfeita um ladrilho, em uma malha; nulo quando não há nada.</summary>
        /// <param name="weak">Recebe os objetos que podem quebrar; cada um ganha o seu número na malha.</param>
        /// <param name="part">0 = tudo, 1 = só o que se vê de longe, 2 = só as peças miúdas das ruas.</param>
        public static MeshBuilder Build(WorldTiles w, WorldTiles.Tile tile, List<Breakable> weak = null, int part = 0)
        {
            // Uma mesa de trabalho só: quem chama copia para a malha antes do próximo ladrilho.
            MeshBuilder m = bench;
            m.Clear();
            m.Uv = Vector2.zero;
            foreach (Item o in tile.Items)
            {
                if (part > 0 && Small(o.Kind) != (part == 2)) continue;
                Breakable b = weak == null ? null : Breakable.For(o);
                m.Id = b == null ? 0 : Enroll(weak, b);
                MeshBuilder model = ModelOf(w, o);
                m.Append(model, o.Position, o.Yaw, Vector3.one * o.Size, 1f);
            }
            m.Id = 0;
            if (w.Map.Neon && part < 2)
                foreach (WorldTiles.Building b in tile.Buildings)
                {
                    if (b.House) continue;
                    WorldTiles.Building under = b, over;
                    if (b.Step) WorldTiles.Volumes(b, out under, out over);
                    TowerLights(m, under);
                }
            return m.Vertices.Count == 0 ? null : m;
        }

        /// <summary>Número da peça, a partir de 1: zero é o que não quebra.</summary>
        public static int Enroll(List<Breakable> weak, Breakable b) { weak.Add(b); b.Id = weak.Count; return b.Id; }

        /// <summary>Malha de um objeto sem giro nem tamanho, com a origem na base.</summary>
        public static MeshBuilder ModelOf(WorldTiles w, Item o)
        {
            int key = (int)o.Kind * 1000 + Looks(o.Kind, o.Variant) + (w.Map.Neon ? 500 : 0);
            MeshBuilder model;
            if (!models.TryGetValue(key, out model)) models[key] = model = Rounded(Model(o.Kind, Looks(o.Kind, o.Variant), w.Map.Neon).Smoothed(32f), o.Kind, Looks(o.Kind, o.Variant));
            return model;
        }

        /// <summary>Quantas aparências diferentes cada objeto tem.</summary>
        public static int Looks(Kind kind, int variant)
        {
            int n = kind == Kind.Phone || kind == Kind.Newsstand ? 2 : kind == Kind.BusStop ? 3 : kind == Kind.Planter ? 2 : kind == Kind.StreetSign ? 8 : kind == Kind.Bin ? 2 : kind == Kind.Gantry ? 256 : kind == Kind.Turbine ? 3 : kind == Kind.Balloon ? 6 : kind == Kind.Station ? 3 : kind == Kind.Crowd ? 6 : kind == Kind.Board ? Brands.Length : kind == Kind.Tent || kind == Kind.Flag || kind == Kind.Parasol || kind == Kind.Boat || kind == Kind.ParkedCar || kind == Kind.Containers ? 6 : kind == Kind.Hoodoo ? 4 : kind == Kind.Van || kind == Kind.Stand || kind == Kind.NeonArch ? 3 : kind == Kind.Kiosk ? 2 : 1;
            return (variant % n + n) % n;
        }

        /// <summary>Partes em que o carro bate.</summary>
        public static void Solids(Item o, List<Solid> list)
        {
            switch (o.Kind)
            {
                case Kind.Crowd: Add(list, o, V(0f, 0.55f, 1.5f), V(8f, 1.1f, 0.3f)); break;
                case Kind.Stand: Add(list, o, V(0f, 1.6f, 0f), V(13f, 3.2f, 6f)); break;
                case Kind.Tent: Add(list, o, V(0f, 0.5f, -0.4f), V(2.4f, 1f, 1f)); break;
                case Kind.Van: Add(list, o, V(0f, 1.2f, 0f), V(5f, 2.4f, 2f)); break;
                case Kind.Board: Add(list, o, V(0f, 1f, 0f), V(6f, 2f, 0.3f)); break;
                case Kind.Bales: Add(list, o, V(0f, 0.5f, 0f), V(3.2f, 1f, 0.8f)); break;
                case Kind.Tyres: Add(list, o, V(0f, 0.5f, 0f), V(3.3f, 1f, 0.7f)); break;
                case Kind.Rolls: Add(list, o, V(0f, 0.7f, 0f), V(1.5f, 1.4f, 1.4f)); break;
                case Kind.Logs: Add(list, o, V(0f, 0.5f, 0f), V(4.4f, 1f, 1.4f)); break;
                case Kind.Barn: Add(list, o, V(0f, 3f, 0f), V(9f, 6f, 13f)); break;
                case Kind.Kiosk: Add(list, o, V(0f, 1.3f, 0f), V(4.2f, 2.6f, 3.2f)); break;
                case Kind.Lighthouse: Add(list, o, V(0f, 4f, 0f), V(6f, 10f, 6f)); break;
                case Kind.Windmill: Add(list, o, V(0f, 3f, 0f), V(1.2f, 6f, 1.2f)); break;
                case Kind.WaterTower: Add(list, o, V(0f, 3f, 0f), V(3.4f, 6f, 3.4f)); break;
                case Kind.Hoodoo: Add(list, o, V(0f, 3f, 0f), V(2.6f, 6f, 2.6f)); break;
                case Kind.RockArch: Add(list, o, V(-13f, 4f, 0f), V(6.6f, 10f, 9f)); Add(list, o, V(13f, 4f, 0f), V(6.6f, 10f, 9f)); break;
                case Kind.Bridge: Add(list, o, V(-8.7f, 2f, 0f), V(0.5f, 5f, 30f)); Add(list, o, V(8.7f, 2f, 0f), V(0.5f, 5f, 30f)); break;
                case Kind.NeonArch: for (int k = -2; k <= 2; k++) for (int s = -1; s <= 1; s += 2) Add(list, o, V(s * 9.4f, 1f, k * 5f), V(0.5f, 3f, 0.5f)); break;
                case Kind.Gantry: for (int s = -1; s <= 1; s += 2) Add(list, o, V(s * 13.2f, 2f, 0f), V(0.6f, 5f, 0.6f)); break;
                case Kind.Station:
                    Add(list, o, V(0f, 1.8f, -7f), V(13f, 3.6f, 6f));
                    for (int s = -1; s <= 1; s += 2) Add(list, o, V(s * 4f, 0.9f, 3f), V(1.2f, 1.8f, 3.4f));
                    break;
                case Kind.Turbine: Add(list, o, V(0f, 3f, 0f), V(3f, 6f, 3f)); break;
                case Kind.Lamp: case Kind.StreetLamp: Add(list, o, V(0f, 1.5f, 0f), V(0.25f, 3f, 0.25f)); break;
                case Kind.Semaphore: Add(list, o, V(0f, 1.5f, 0f), V(0.3f, 3f, 0.3f)); break;
                case Kind.BusStop: Add(list, o, V(0f, 1.2f, -0.4f), V(3.9f, 2.4f, 0.7f)); break;
                case Kind.Bin: Add(list, o, V(0f, 0.5f, 0f), V(0.5f, 1f, 0.5f)); break;
                case Kind.Hydrant: Add(list, o, V(0f, 0.4f, 0f), V(0.35f, 0.8f, 0.35f)); break;
                case Kind.Planter: Add(list, o, V(0f, 0.35f, 0f), V(1.5f, 0.7f, 1.5f)); break;
                case Kind.StreetSign: Add(list, o, V(0f, 1.3f, 0f), V(0.2f, 2.6f, 0.2f)); break;
                case Kind.Phone: Add(list, o, V(0f, 1.1f, -0.1f), V(0.7f, 2.2f, 0.7f)); break;
                case Kind.Newsstand: Add(list, o, V(0f, 1.2f, 0f), V(3f, 2.4f, 1.9f)); break;
                case Kind.Containers: Add(list, o, V(0f, 2.6f, 0f), V(12.2f, 5.2f, 5f)); break;
                case Kind.ParkedCar: Add(list, o, V(0f, 0.7f, 0f), V(1.8f, 1.4f, 4.3f)); break;
            }
        }

        public static void Add(List<Solid> list, Item o, Vector3 center, Vector3 size)
        {
            float s = Mathf.Sin(o.Yaw), c = Mathf.Cos(o.Yaw);
            center = center * o.Size;
            list.Add(new Solid { Center = o.Position + V(center.x * c + center.z * s, center.y, -center.x * s + center.z * c), Size = size * o.Size, Yaw = o.Yaw });
        }

        static MeshBuilder Model(Kind kind, int look, bool neon)
        {
            MeshBuilder m = new MeshBuilder();
            m.Uv = Plain;
            Color paint = Paints[look % Paints.Length];
            if (kind >= Kind.StreetLamp) { Street(m, kind, look); return m; }
            switch (kind)
            {
                case Kind.Crowd: Crowd(m, look); break;
                case Kind.Stand: Stand(m, look); break;
                case Kind.Tent: Tent(m, paint, look); break;
                case Kind.Van: Van(m, look == 0 ? White : paint, paint); break;
                case Kind.Board: Board(m, look, neon); break;
                case Kind.Flag: Flag(m, paint); break;
                case Kind.Bales:
                    for (int k = 0; k < 5; k++) m.Box(V((k < 3 ? k - 1f : k - 3.5f) * 1.08f, k < 3 ? 0.25f : 0.74f, 0.03f * k), V(1.02f, 0.48f, 0.55f), k % 2 == 0 ? Straw : C(0.70f, 0.53f, 0.24f));
                    for (int k = 0; k < 5; k++) for (int j = -1; j <= 1; j += 2) m.Box(V((k < 3 ? k - 1f : k - 3.5f) * 1.08f + j * 0.28f, k < 3 ? 0.25f : 0.74f, 0.03f * k), V(0.03f, 0.50f, 0.57f), C(0.35f, 0.24f, 0.12f));
                    break;
                case Kind.Tyres:
                    // Os pneus entram em Rounded; aqui, a correia que amarra as pilhas.
                    for (int y = 0; y < 2; y++)
                        for (int s = -1; s <= 1; s += 2) m.Box(V(0f, 0.34f + y * 0.33f, s * 0.335f), V(3.1f, 0.09f, 0.02f), y == 0 ? White : Red);
                    break;
                case Kind.Rolls:
                    m.Cylinder(V(-0.65f, 0.7f, 0f), V(0.65f, 0.7f, 0f), 0.72f, 0.72f, 16, Straw, C(0.62f, 0.47f, 0.22f));
                    for (int k = -1; k <= 1; k++) m.Cylinder(V(k * 0.4f - 0.02f, 0.7f, 0f), V(k * 0.4f + 0.02f, 0.7f, 0f), 0.73f, 0.73f, 16, C(0.52f, 0.38f, 0.18f), Straw);
                    break;
                case Kind.Logs:
                    for (int row = 0; row < 3; row++)
                        for (int k = 0; k < 4 - row; k++) { float r = 0.19f + 0.03f * H(row, k); m.Cylinder(V(-2.1f + 0.2f * H(k, row), 0.2f + row * 0.35f, (k - (3 - row) * 0.5f) * 0.42f), V(2.1f - 0.2f * H(k, row + 9), 0.2f + row * 0.35f, (k - (3 - row) * 0.5f) * 0.42f), r, r, 8, Wood, C(0.72f, 0.56f, 0.36f)); }
                    break;
                case Kind.Barn: Barn(m); break;
                case Kind.Pumpkins:
                    for (int k = 0; k < 11; k++)
                    {
                        float r = 0.2f + 0.2f * H(k, 1);
                        Vector3 p = V((H(k, 2) - 0.5f) * 4.6f, r * 0.72f, (H(k, 3) - 0.5f) * 3f);
                        m.Ellipsoid(p, V(r, r * 0.78f, r), 9, 5, 1.1f, C(0.88f, 0.38f + 0.12f * H(k, 4), 0.05f));
                        m.Cylinder(p + V(0f, r * 0.7f, 0f), p + V(0.03f, r * 1.1f, 0f), 0.03f, 0.02f, 4, Green, Green);
                    }
                    m.Box(V(0f, 0.35f, 1.9f), V(3.4f, 0.7f, 0.9f), Plank);
                    break;
                case Kind.Parasol: Parasol(m, paint); break;
                case Kind.Kiosk: Kiosk(m, look == 0 ? C(0.10f, 0.46f, 0.52f) : C(0.86f, 0.40f, 0.12f)); break;
                case Kind.Lighthouse: Lighthouse(m); break;
                case Kind.Boat: Boat(m, paint, look); break;
                case Kind.Jetty:
                    for (int k = 0; k < 30; k++) m.Box(V(0f, 0f, -8f + k * 1.0f), V(2.2f, 0.12f, 0.88f), k % 3 == 0 ? Plank : C(0.56f, 0.44f, 0.31f));
                    for (int k = 0; k < 8; k++) for (int s = -1; s <= 1; s += 2) m.Cylinder(V(s * 1.05f, -5f, -7f + k * 4f), V(s * 1.05f, 0.7f, -7f + k * 4f), 0.11f, 0.11f, 6, Wood, Wood);
                    break;
                case Kind.Windmill: Windmill(m); break;
                case Kind.Gantry: Gantry(m, look); break;
                case Kind.Station: Station(m, paint); break;
                case Kind.Turbine: Turbine(m, look); break;
                case Kind.Balloon: Balloon(m, look); break;
                case Kind.WaterTower: WaterTower(m); break;
                case Kind.RockArch: RockArch(m); break;
                case Kind.Hoodoo: Hoodoo(m, look); break;
                case Kind.Bridge: Bridge(m); break;
                case Kind.NeonArch: NeonArch(m, look); break;
                case Kind.Lamp:
                    // De frente para a pista: o braço avança sobre ela.
                    m.Cylinder(V(0f, -0.4f, 0f), V(0f, 7f, 0f), 0.10f, 0.06f, 6, Dark, Dark);
                    m.Cylinder(V(0f, 7f, 0f), V(0f, 7.35f, 2.2f), 0.05f, 0.04f, 5, Dark, Dark);
                    m.Uv = NightGlow(2.6f);
                    m.Box(V(0f, 7.3f, 2.4f), V(0.3f, 0.09f, 0.8f), C(1f, 0.92f, 0.78f));
                    m.Uv = Plain;
                    break;
                case Kind.Containers:
                    for (int k = 0; k < 4; k++)
                    {
                        Color c = Paints[(look + k * 3) % Paints.Length];
                        Vector3 p = V(k == 3 ? 0.7f : 0f, k < 2 ? 1.3f : 3.9f, k % 2 == 0 ? -1.27f : 1.27f);
                        c = C(c.r * 0.62f, c.g * 0.62f, c.b * 0.62f);
                        m.Box(p, V(12f, 2.56f, 2.42f), c);
                        for (int r = 0; r < 20; r++) for (int s = -1; s <= 1; s += 2) m.Box(p + V(-5.7f + r * 0.6f, 0f, s * 1.22f), V(0.28f, 2.3f, 0.07f), C(c.r * 0.8f, c.g * 0.8f, c.b * 0.8f));
                    }
                    break;
                case Kind.ParkedCar: ParkedCar(m, look); break;
                case Kind.Bench:
                    // Ripas de madeira em pés de ferro curvo, e a lixeira do lado.
                    for (int k = 0; k < 3; k++) m.Box(V(0f, 0.45f, -0.16f + k * 0.16f), V(1.7f, 0.04f, 0.13f), Plank);
                    for (int k = 0; k < 2; k++) m.Box(V(0f, 0.64f + k * 0.17f, -0.255f - k * 0.02f), V(1.7f, 0.13f, 0.035f), Plank);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        m.Box(V(s * 0.66f, 0.20f, 0.19f), V(0.05f, 0.42f, 0.05f), Dark);
                        m.Box(V(s * 0.66f, 0.45f, -0.25f), V(0.05f, 0.90f, 0.05f), V(1f, 0f, 0f), V(0f, 0.99f, -0.10f), V(0f, 0.10f, 0.99f), Dark);
                    }
                    m.Box(V(1.9f, 0.42f, 0f), V(0.44f, 0.72f, 0.44f), C(0.13f, 0.28f, 0.20f)); m.Box(V(1.9f, 0.82f, 0f), V(0.52f, 0.07f, 0.52f), Dark);
                    m.Box(V(1.9f, 0.68f, 0.225f), V(0.28f, 0.10f, 0.01f), Black);
                    break;
                case Kind.Hologram:
                    for (int k = 0; k < 7; k++)
                    {
                        float r = 6f * Mathf.Sin((k + 0.7f) / 7.6f * Mathf.PI), y = 2f + k * 1.9f;
                        m.Uv = Glow(1.5f);
                        for (int s = 0; s < 32; s++) { float a = s * Mathf.PI / 16f, b = a + Mathf.PI / 16f; m.Box((V(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r) + V(Mathf.Sin(b) * r, y, Mathf.Cos(b) * r)) * 0.5f, V(r * 0.2f, 0.12f, 0.12f), V(Mathf.Cos(a + 0.098f), 0f, -Mathf.Sin(a + 0.098f)), Vector3.up, V(Mathf.Sin(a + 0.098f), 0f, Mathf.Cos(a + 0.098f)), Neon[k % 2 == 0 ? 1 : 4]); }
                        m.Uv = Plain;
                    }
                    break;
                case Kind.SnowFence:
                    for (int k = 0; k < 4; k++) m.Cylinder(V(-3f + k * 2f, -0.3f, 0f), V(-3f + k * 2f, 1.35f, 0f), 0.04f, 0.04f, 5, Wood, Wood);
                    for (int k = 0; k < 5; k++) m.Box(V(0f, 0.28f + k * 0.23f, 0.05f), V(6.2f, 0.10f, 0.025f), C(0.92f, 0.36f, 0.05f));
                    for (int k = 0; k < 13; k++) m.Box(V(-3f + k * 0.5f, 0.74f, 0.055f), V(0.05f, 1.02f, 0.02f), C(0.84f, 0.31f, 0.05f));
                    break;
                case Kind.Cone: m.Box(V(0f, 0.02f, 0f), V(0.40f, 0.04f, 0.40f), Black); break;
            }
            return m;
        }

        // ------------------------------------------------------------ gente
        /// <summary>Grade e faixa; o público entra em Rounded.</summary>
        static void Crowd(MeshBuilder m, int look)
        {
            // Quatro grades de ferro encaixadas, com pés e barras, e a faixa do patrocinador no meio.
            for (int k = 0; k < 4; k++)
            {
                float x = -3f + k * 2f;
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Box(V(x + s * 0.96f, 0.52f, 1.5f), V(0.035f, 1.12f, 0.035f), Steel);
                    m.Box(V(x + s * 0.72f, -0.01f, 1.5f), V(0.04f, 0.04f, 0.62f), Steel);
                }
                m.Box(V(x, 1.07f, 1.5f), V(1.92f, 0.04f, 0.04f), Steel); m.Box(V(x, 0.16f, 1.5f), V(1.92f, 0.03f, 0.03f), Steel);
                if (k == 0 || k == 3) for (int j = 0; j < 7; j++) m.Cylinder(V(x - 0.75f + j * 0.25f, 0.16f, 1.5f), V(x - 0.75f + j * 0.25f, 1.05f, 1.5f), 0.011f, 0.011f, 3, Steel, Steel);
            }
            Color cloth = Paints[look % Paints.Length];
            cloth = C(cloth.r * 0.8f, cloth.g * 0.8f, cloth.b * 0.8f);
            for (int s = -1; s <= 1; s += 2) m.Facing(V(-1.95f, 0.24f, 1.5f + s * 0.025f), V(-1.95f, 1.0f, 1.5f + s * 0.025f), V(1.95f, 1.0f, 1.5f + s * 0.025f), V(1.95f, 0.24f, 1.5f + s * 0.025f), V(0f, 0f, s), cloth);
            StrokeText.Write(m, Brands[look % Brands.Length], V(0f, 0.62f, 1.53f), Vector3.left, Vector3.up, Mathf.Min(0.045f, 3.6f / (Brands[look % Brands.Length].Length * 8.6f)), cloth.r > 0.6f ? Dark : White);
        }

        const float StandWidth = 13f;
        static float Aisle(int k) { return -6f + k * 0.8f; }

        /// <summary>Arquibancada de andaime: degraus de metal, cadeiras, corredor com escada, guarda-corpo e cobertura de lona.</summary>
        static void Stand(MeshBuilder m, int look)
        {
            const float width = StandWidth;
            Color deck = C(0.40f, 0.42f, 0.44f), seat = look == 0 ? C(0.07f, 0.20f, 0.44f) : look == 1 ? C(0.52f, 0.09f, 0.07f) : C(0.62f, 0.44f, 0.08f);
            for (int row = 0; row < 5; row++)
            {
                float y = 0.5f + row * 0.55f, z = 2.2f - row * 1.0f;
                m.Box(V(0f, y, z), V(width, 0.07f, 0.98f), deck);
                m.Box(V(0f, y - 0.29f, z + 0.47f), V(width, 0.48f, 0.03f), C(0.25f, 0.26f, 0.28f));
                for (int k = 0; k < 16; k++)
                {
                    if (k == 7 || k == 8) continue;
                    m.Box(V(Aisle(k), y + 0.38f, z - 0.15f), V(0.50f, 0.05f, 0.42f), seat); m.Box(V(Aisle(k), y + 0.58f, z - 0.38f), V(0.50f, 0.36f, 0.05f), seat);
                }
                // Escada do corredor, com a borda pintada.
                if (row > 0) { m.Box(V(0f, y - 0.22f, z + 0.62f), V(1.4f, 0.28f, 0.34f), deck); m.Box(V(0f, y - 0.075f, z + 0.78f), V(1.4f, 0.02f, 0.05f), Yellow); }
            }
            // Guarda-corpo da frente e dos lados.
            for (int k = 0; k <= 8; k++) if (k != 4) m.Box(V(-width * 0.5f + 0.05f + k * (width - 0.1f) / 8f, 0.95f, 2.72f), V(0.05f, 0.95f, 0.05f), Steel);
            for (int s = -1; s <= 1; s += 2) for (int r = 0; r < 3; r++) m.Box(V(s * (width * 0.25f + 0.38f), 0.80f + r * 0.30f, 2.72f), V(width * 0.5f - 0.85f, 0.04f, 0.04f), Steel);
            // Andaime: pés, travessas e diagonais, à vista dos lados e por trás.
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (width * 0.5f - 0.04f);
                for (int k = 0; k < 4; k++)
                {
                    float z = 2.4f - k * 1.6f, top = 0.5f + Mathf.Max(0, k * 1.6f - 0.3f) * 0.55f;
                    m.Box(V(x, (top + 0.95f) * 0.5f - 0.15f, z), V(0.06f, top + 1.25f, 0.06f), Steel);
                    if (k == 3) continue;
                    float top1 = 0.5f + ((k + 1) * 1.6f - 0.3f) * 0.55f;
                    m.Cylinder(V(x, 0f, z), V(x, top1, z - 1.6f), 0.022f, 0.022f, 4, Steel, Steel);
                    m.Cylinder(V(x, top + 0.95f, z), V(x, top1 + 0.95f, z - 1.6f), 0.025f, 0.025f, 4, Steel, Steel);
                    m.Cylinder(V(x, top + 0.5f, z), V(x, top1 + 0.5f, z - 1.6f), 0.02f, 0.02f, 4, Steel, Steel);
                }
            }
            for (int k = 0; k < 7; k++)
            {
                float x = -width * 0.5f + 0.1f + k * (width - 0.2f) / 6f;
                m.Box(V(x, 1.5f, -2.4f), V(0.06f, 3.6f, 0.06f), Steel);
                if (k < 6) m.Cylinder(V(x, 0.05f, -2.4f), V(x + (width - 0.2f) / 6f, 2.6f, -2.4f), 0.022f, 0.022f, 4, Steel, Steel);
            }
            // Lona de patrocínio no fundo, acima do andaime.
            m.Box(V(0f, 3.55f, -2.5f), V(width, 1.1f, 0.04f), C(seat.r * 0.8f, seat.g * 0.8f, seat.b * 0.8f));
            StrokeText.Write(m, Brands[look + 1], V(0f, 3.55f, -2.53f), Vector3.right, Vector3.up, 0.07f, White);
            // Cobertura: treliça e lona em arcos, com a saia recortada na frente.
            for (int k = 0; k < 5; k++)
            {
                float x = -width * 0.5f + 0.15f + k * (width - 0.3f) / 4f;
                m.Cylinder(V(x, -0.5f, -2.9f), V(x, 5.3f, -2.9f), 0.07f, 0.06f, 8, Steel, Steel);
                m.Cylinder(V(x, 5.30f, -2.9f), V(x, 5.95f, 2.5f), 0.035f, 0.035f, 5, Steel, Steel); m.Cylinder(V(x, 4.70f, -2.9f), V(x, 5.85f, 2.0f), 0.03f, 0.03f, 5, Steel, Steel);
                for (int j = 0; j < 5; j++) m.Cylinder(V(x, 4.75f + j * 0.225f, -2.7f + j * 0.96f), V(x, 5.38f + j * 0.112f, -2.2f + j * 0.93f), 0.016f, 0.016f, 4, Steel, Steel);
            }
            Color cover = C(0.80f, 0.80f, 0.77f), stripe = C(seat.r, seat.g, seat.b);
            for (int k = 0; k < 24; k++)
            {
                float x0 = -width * 0.5f - 0.1f + k * (width + 0.2f) / 24f, x1 = x0 + (width + 0.2f) / 24f, a0 = 0.20f * Mathf.Abs(Mathf.Sin(k * Mathf.PI / 6f)), a1 = 0.20f * Mathf.Abs(Mathf.Sin((k + 1) * Mathf.PI / 6f));
                Color c = k / 6 % 2 == 0 ? cover : stripe;
                Vector3 b0 = V(x0, 5.40f + a0, -3.1f), b1 = V(x1, 5.40f + a1, -3.1f), f0 = V(x0, 6.05f + a0, 2.8f), f1 = V(x1, 6.05f + a1, 2.8f), d = V(0f, -0.02f, 0f);
                m.Facing(b0, f0, f1, b1, Vector3.up, c); m.Facing(b0 + d, f0 + d, f1 + d, b1 + d, Vector3.down, C(c.r * 0.8f, c.g * 0.8f, c.b * 0.8f));
                Vector3 h = V(0f, k % 2 == 0 ? -0.34f : -0.24f, 0.03f), i = V(0f, k % 2 == 0 ? -0.24f : -0.34f, 0.03f);
                m.Facing(f0, f1, f1 + i, f0 + h, Vector3.forward, c); m.Facing(f0 - V(0f, 0f, 0.01f), f1 - V(0f, 0f, 0.01f), f1 + i - V(0f, 0f, 0.01f), f0 + h - V(0f, 0f, 0.01f), Vector3.back, c);
            }
        }

        static void StandPeople(MeshBuilder m, int look)
        {
            for (int row = 0; row < 5; row++)
                for (int k = 0; k < 16; k++)
                    if (k != 7 && k != 8 && H(k + row * 31, look + 60) < 0.76f) Person(m, V(Aisle(k), 0.52f + row * 0.55f, 2.08f - row), (H(k, row) - 0.5f) * 0.5f, k + row * 17 + look * 200, true);
        }

        // ------------------------------------------------------------ apoio e propaganda
        static void Tent(MeshBuilder m, Color paint, int look)
        {
            paint = C(paint.r * 0.85f, paint.g * 0.85f, paint.b * 0.85f);
            const float edge = 1.75f, eave = 2.30f;
            for (int k = 0; k < 4; k++)
            {
                float x = (k % 2 * 2 - 1) * edge, z = (k / 2 * 2 - 1) * edge;
                m.Box(V(x, 1.0f, z), V(0.05f, 2.6f, 0.05f), Steel);
                m.Box(V(x, 0.03f, z), V(0.30f, 0.14f, 0.30f), Dark);
                // Mãos francesas da armação sanfonada.
                m.Cylinder(V(x, 1.75f, z), V(x * 0.45f, eave - 0.04f, z), 0.014f, 0.014f, 4, Steel, Steel); m.Cylinder(V(x, 1.75f, z), V(x, eave - 0.04f, z * 0.45f), 0.014f, 0.014f, 4, Steel, Steel);
            }
            // Lona: cada água tem três faixas que afundam entre a beirada e o bico, e uma saia recortada.
            Vector3 top = V(0f, 3.5f, 0f), thin = V(0f, -0.015f, 0f);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f;
                Vector3 o = V(Mathf.Sin(a), 0f, Mathf.Cos(a)), u = V(o.z, 0f, -o.x);
                Color c = k % 2 == 0 ? paint : White;
                float[] r = { 1f, 0.62f, 0.28f, 0f }, y = { eave, eave + 0.33f, eave + 0.74f, top.y };
                for (int j = 0; j < 3; j++)
                {
                    Vector3 p = o * (edge * 1.04f * r[j]) + V(0f, y[j], 0f), q = o * (edge * 1.04f * r[j + 1]) + V(0f, y[j + 1], 0f), e = u * (edge * 1.04f * r[j]), f = u * (edge * 1.04f * r[j + 1]);
                    m.Facing(p - e, q - f, q + f, p + e, o + Vector3.up, c); m.Facing(p - e + thin, q - f + thin, q + f + thin, p + e + thin, o * -1f - Vector3.up, C(c.r * 0.72f, c.g * 0.72f, c.b * 0.72f));
                }
                for (int j = 0; j < 7; j++)
                {
                    float x0 = edge * 1.04f * (j * 2f / 7f - 1f), x1 = edge * 1.04f * ((j + 1) * 2f / 7f - 1f), mid = (x0 + x1) * 0.5f;
                    Vector3 p = o * (edge * 1.04f) + V(0f, eave, 0f), d = V(0f, -0.20f, 0f), e = V(0f, -0.30f, 0f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 g = p + o * (s * 0.006f);
                        m.Facing(g + u * x0, g + u * mid, g + u * mid + e, g + u * x0 + d, o * s, c); m.Facing(g + u * mid, g + u * x1, g + u * x1 + d, g + u * mid + e, o * s, c);
                    }
                }
            }
            // Parede do fundo com o nome, bancada com toalha, ferramentas, gaveteiro, galões e compressor.
            m.Box(V(0f, 1.25f, -edge), V(edge * 2f - 0.1f, 1.95f, 0.03f), paint);
            StrokeText.Write(m, Brands[look], V(0f, 1.65f, -edge + 0.02f), Vector3.left, Vector3.up, Mathf.Min(0.042f, 3f / (Brands[look].Length * 8.6f)), paint.r > 0.6f ? Dark : White);
            m.Box(V(0f, 0.78f, -0.4f), V(2.4f, 0.05f, 0.8f), White);
            m.Box(V(0f, 0.55f, 0.01f), V(2.38f, 0.42f, 0.02f), paint); for (int s = -1; s <= 1; s += 2) { m.Box(V(s * 1.19f, 0.55f, -0.4f), V(0.02f, 0.42f, 0.80f), paint); for (int z = -1; z <= 1; z += 2) m.Box(V(s * 1.12f, 0.38f, -0.4f + z * 0.34f), V(0.04f, 0.76f, 0.04f), Steel); }
            m.Box(V(-0.75f, 0.90f, -0.45f), V(0.46f, 0.20f, 0.26f), Red); m.Box(V(-0.75f, 1.02f, -0.45f), V(0.20f, 0.04f, 0.04f), Dark);
            m.Box(V(0.15f, 0.82f, -0.35f), V(0.50f, 0.025f, 0.06f), Steel); m.Box(V(0.70f, 0.92f, -0.5f), V(0.34f, 0.24f, 0.03f), Black);
            m.Box(V(1.2f, 0.52f, 0.9f), V(0.62f, 0.82f, 0.44f), Red); for (int k = 0; k < 4; k++) m.Box(V(1.2f, 0.24f + k * 0.19f, 1.125f), V(0.52f, 0.03f, 0.02f), Steel);
            m.Box(V(0.45f, 0.20f, 1.2f), V(0.22f, 0.38f, 0.16f), Blue); m.Box(V(0.45f, 0.42f, 1.2f), V(0.07f, 0.06f, 0.07f), Black);
            // Sem gente aqui: a barraca quebra, e pessoa nenhuma pode estar dentro do que quebra.
        }

        /// <summary>Furgão de apoio, comprido em X.</summary>
        static void Van(MeshBuilder m, Color body, Color stripe)
        {
            Prism(m, new[] { V(-2.5f, 0.45f, 0f), V(-2.5f, 2.35f, 0f), V(1.0f, 2.35f, 0f), V(1.75f, 1.55f, 0f), V(2.45f, 1.25f, 0f), V(2.5f, 0.45f, 0f) }, 0.98f, body);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Facing(V(0.35f, 1.35f, s * 0.995f), V(0.35f, 2.1f, s * 0.995f), V(0.98f, 2.1f, s * 0.995f), V(1.55f, 1.42f, s * 0.995f), V(0f, 0f, s), C(0.05f, 0.07f, 0.09f));
                m.Box(V(-0.6f, 0.95f, s * 0.99f), V(3.7f, 0.28f, 0.03f), stripe);
                m.Box(V(0.28f, 1.3f, s * 0.985f), V(0.02f, 1.5f, 0.02f), Dark);
                for (int k = -1; k <= 1; k += 2) { m.Cylinder(V(k * 1.6f, 0.36f, s * 0.78f), V(k * 1.6f, 0.36f, s * 1.0f), 0.36f, 0.36f, 14, Black, Black); m.Cylinder(V(k * 1.6f, 0.36f, s * 0.99f), V(k * 1.6f, 0.36f, s * 1.015f), 0.2f, 0.18f, 10, Steel, Steel); }
                m.Box(V(2.47f, 0.95f, s * 0.7f), V(0.08f, 0.2f, 0.34f), C(0.85f, 0.85f, 0.80f));
                m.Box(V(-2.5f, 1.2f, s * 0.86f), V(0.06f, 0.5f, 0.14f), C(0.60f, 0.04f, 0.03f));
            }
            m.Facing(V(1.03f, 2.27f, -0.85f), V(1.03f, 2.27f, 0.85f), V(1.72f, 1.6f, 0.9f), V(1.72f, 1.6f, -0.9f), V(1f, 1f, 0f), C(0.05f, 0.07f, 0.09f));
            m.Box(V(2.5f, 0.5f, 0f), V(0.12f, 0.24f, 1.9f), Dark);
            m.Box(V(-0.8f, 2.43f, 0f), V(2.6f, 0.05f, 1.3f), Steel);
            for (int k = 0; k < 3; k++) m.Cylinder(V(-1.7f + k * 0.72f, 2.46f, 0f), V(-1.7f + k * 0.72f, 2.68f, 0f), 0.32f, 0.32f, 10, Black, Dark);
        }

        /// <summary>Perfil em XY (sentido horário visto de -Z) extrudado em Z.</summary>
        static void Prism(MeshBuilder m, Vector3[] p, float half, Color c)
        {
            Vector3 o = V(0f, 0f, half), mid = Vector3.zero;
            foreach (Vector3 q in p) mid += q / p.Length;
            for (int i = 0; i < p.Length; i++)
            {
                Vector3 a = p[i], b = p[(i + 1) % p.Length];
                m.Facing(a - o, b - o, b + o, a + o, (a + b) * 0.5f - mid, c);
                m.Facing(mid - o, a - o, b - o, b - o, Vector3.back, c);
                m.Facing(mid + o, a + o, b + o, b + o, Vector3.forward, c);
            }
        }

        static void Board(MeshBuilder m, int look, bool neon)
        {
            Color back = neon ? C(0.04f, 0.04f, 0.07f) : Paints[look % Paints.Length], ink = neon ? Neon[look % Neon.Length] : back.r > 0.7f ? Dark : White;
            for (int s = -1; s <= 1; s += 2) m.Cylinder(V(s * 2.2f, -0.6f, -0.1f), V(s * 2.2f, 3.9f, -0.1f), 0.08f, 0.08f, 6, Steel, Steel);
            m.Box(V(0f, 2.8f, 0f), V(6.2f, 2.1f, 0.14f), back);
            for (int k = -1; k <= 1; k += 2) { m.Box(V(0f, 2.8f + k * 1.08f, 0f), V(6.4f, 0.09f, 0.2f), Steel); m.Box(V(k * 3.15f, 2.8f, 0f), V(0.09f, 2.2f, 0.2f), Steel); }
            m.Uv = NightGlow(1.8f);
            string text = Brands[look];
            float size = Mathf.Min(0.105f, 5.4f / (text.Length * 8.6f));
            StrokeText.Write(m, text, V(0f, 2.95f, 0.08f), Vector3.left, Vector3.up, size, ink);
            for (int k = 0; k < 3; k++) m.Box(V(-1.6f + k * 1.6f, 2.0f, 0.075f), V(1.3f, 0.07f, 0.01f), ink);
            m.Uv = Plain;
        }

        static void Flag(MeshBuilder m, Color c)
        {
            m.Cylinder(V(0f, -0.3f, 0f), V(0f, 4.1f, 0f), 0.03f, 0.02f, 5, Steel, Steel);
            Vector3 last = V(0f, 4.1f, 0f), low = V(0f, 1.1f, 0f);
            for (int k = 1; k <= 6; k++)
            {
                float t = k / 6f, bend = Mathf.Sin(t * 3f) * 0.12f;
                Vector3 a = V(0.85f * t, 4.1f - 0.7f * t * t, bend), b = V(0.85f * t, 1.1f + 0.25f * t, bend);
                m.Quad(last, a, b, low, k % 3 == 2 ? White : c); m.Quad(low, b, a, last, k % 3 == 2 ? White : c);
                last = a; low = b;
            }
        }

        // ------------------------------------------------------------ campo
        static void Barn(MeshBuilder m)
        {
            Color wall = C(0.47f, 0.12f, 0.08f), trim = White, roof = C(0.26f, 0.25f, 0.27f);
            Vector3[] p = { V(-4.5f, -0.6f, 0f), V(-4.5f, 4.2f, 0f), V(-3.2f, 6.3f, 0f), V(0f, 7.6f, 0f), V(3.2f, 6.3f, 0f), V(4.5f, 4.2f, 0f), V(4.5f, -0.6f, 0f) };
            Prism(m, p, 6.5f, wall);
            for (int k = 1; k < 5; k++)
            {
                Vector3 a = p[k], b = p[k + 1], n = Vector3.Cross(b - a, Vector3.forward).normalized * -0.12f, o = V(0f, 0f, 6.9f), e = (b - a).normalized * 0.12f;
                if (n.y < 0f) n = n * -1f;
                a += n - e; b += n + e;
                m.Facing(a - o, b - o, b + o, a + o, n, roof); m.Facing(a - o - n, b - o - n, b + o - n, a + o - n, n * -1f, roof);
                for (int s = -1; s <= 1; s += 2) m.Facing(a + o * s, b + o * s, b + o * s - n * 1.6f, a + o * s - n * 1.6f, V(0f, 0f, s), trim);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                float z = s * 6.53f;
                m.Box(V(0f, 1.7f, z), V(3.6f, 3.4f, 0.08f), C(0.38f, 0.09f, 0.06f));
                for (int k = -1; k <= 1; k++) m.Box(V(k * 1.8f, 1.7f, z), V(0.16f, 3.5f, 0.12f), trim);
                m.Box(V(0f, 3.45f, z), V(3.8f, 0.16f, 0.12f), trim);
                for (int k = -1; k <= 1; k += 2) m.Box(V(k * 0.9f, 1.7f, z), V(0.14f, 3.7f, 0.1f), V(0.9f, 0.43f * k, 0f).normalized, V(-0.43f * k, 0.9f, 0f).normalized, Vector3.forward, trim);
                m.Box(V(0f, 5.4f, z), V(1.1f, 1.2f, 0.1f), Dark);
                for (int k = 0; k < 4; k++) m.Box(V(s * 4.52f, 2.4f, -4.5f + k * 3f), V(0.08f, 1f, 0.9f), Dark);
            }
            m.Cylinder(V(6.6f, -0.6f, 2f), V(6.6f, 9f, 2f), 1.7f, 1.7f, 16, C(0.66f, 0.67f, 0.68f), Steel);
            m.Ellipsoid(V(6.6f, 9f, 2f), V(1.72f, 1.2f, 1.72f), 16, 6, 1f, C(0.70f, 0.72f, 0.74f));
        }

        static void Windmill(MeshBuilder m)
        {
            for (int k = 0; k < 4; k++)
            {
                float x = k % 2 * 2 - 1, z = k / 2 * 2 - 1;
                m.Cylinder(V(x * 0.95f, -0.5f, z * 0.95f), V(x * 0.12f, 8f, z * 0.12f), 0.05f, 0.04f, 4, Steel, Steel);
            }
            for (int r = 1; r < 5; r++)
            {
                float y = r * 1.6f, w = 0.95f - 0.83f * (y + 0.5f) / 8.5f;
                Vector3[] q = { V(-w, y, -w), V(w, y, -w), V(w, y, w), V(-w, y, w) };
                for (int k = 0; k < 4; k++) m.Cylinder(q[k], q[(k + 1) % 4], 0.025f, 0.025f, 3, Steel, Steel);
            }
            Vector3 hub = V(0f, 8.15f, 0.35f);
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI / 8f;
                Vector3 d = V(Mathf.Sin(a), Mathf.Cos(a), 0f), s = V(d.y, -d.x, 0.35f) * 0.17f;
                m.Quad(hub + d * 0.35f - s * 0.5f, hub + d * 1.5f - s, hub + d * 1.5f + s, hub + d * 0.35f + s * 0.5f, k % 4 == 0 ? Red : White);
                m.Quad(hub + d * 0.35f + s * 0.5f, hub + d * 1.5f + s, hub + d * 1.5f - s, hub + d * 0.35f - s * 0.5f, C(0.6f, 0.6f, 0.6f));
            }
            m.Cylinder(hub - V(0f, 0f, 0.4f), hub + V(0f, 0f, 0.1f), 0.12f, 0.1f, 6, Dark, Dark);
            m.Box(V(0f, 8.15f, -1.3f), V(0.04f, 0.8f, 1.2f), Red);
            m.Cylinder(V(0f, 8.15f, 0f), V(0f, 8.15f, -1f), 0.03f, 0.03f, 4, Steel, Steel);
            m.Cylinder(V(2.4f, -0.4f, 0f), V(2.4f, 0.6f, 0f), 1.1f, 1.1f, 14, C(0.45f, 0.44f, 0.42f), C(0.14f, 0.24f, 0.28f));
        }

        static void WaterTower(MeshBuilder m)
        {
            for (int k = 0; k < 4; k++) m.Cylinder(V((k % 2 * 2 - 1) * 1.6f, -0.6f, (k / 2 * 2 - 1) * 1.6f), V((k % 2 * 2 - 1) * 1.25f, 5.6f, (k / 2 * 2 - 1) * 1.25f), 0.12f, 0.10f, 5, Wood, Wood);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f;
                Vector3 n = V(Mathf.Sin(a), 0f, Mathf.Cos(a)), x = V(n.z, 0f, -n.x);
                m.Cylinder(n * 1.5f - x * 1.5f + Vector3.up * 0.8f, n * 1.35f + x * 1.35f + Vector3.up * 4.8f, 0.05f, 0.05f, 4, Wood, Wood);
                m.Cylinder(n * 1.5f + x * 1.5f + Vector3.up * 0.8f, n * 1.35f - x * 1.35f + Vector3.up * 4.8f, 0.05f, 0.05f, 4, Wood, Wood);
            }
            m.Box(V(0f, 5.65f, 0f), V(3.6f, 0.14f, 3.6f), Plank);
            for (int k = 0; k < 18; k++)
            {
                float a = k * Mathf.PI / 9f;
                m.Box(V(Mathf.Sin(a) * 1.62f, 7.2f, Mathf.Cos(a) * 1.62f), V(0.57f, 3f, 0.1f), V(Mathf.Cos(a), 0f, -Mathf.Sin(a)), Vector3.up, V(Mathf.Sin(a), 0f, Mathf.Cos(a)), k % 3 == 0 ? Wood : k % 3 == 1 ? Plank : C(0.43f, 0.30f, 0.19f));
            }
            for (int k = 0; k < 3; k++) m.Cylinder(V(0f, 6.1f + k * 1.1f, 0f), V(0f, 6.18f + k * 1.1f, 0f), 1.71f, 1.71f, 18, Dark, Dark);
            m.Cylinder(V(0f, 8.7f, 0f), V(0f, 9.9f, 0f), 1.95f, 0.05f, 18, C(0.33f, 0.20f, 0.14f), Wood);
            m.Cylinder(V(0f, 5.6f, 0f), V(0f, 0.2f, 0f), 0.09f, 0.09f, 6, Steel, Steel);
        }

        // ------------------------------------------------------------ litoral
        static void Parasol(MeshBuilder m, Color c)
        {
            m.Cylinder(V(0f, -0.4f, 0f), V(0.12f, 2.35f, 0f), 0.03f, 0.03f, 5, White, White);
            Vector3 top = V(0.13f, 2.5f, 0f);
            for (int k = 0; k < 10; k++)
            {
                float a = k * Mathf.PI / 5f, b = a + Mathf.PI / 5f;
                Vector3 p = V(Mathf.Sin(a) * 1.45f + 0.1f, 2.0f, Mathf.Cos(a) * 1.45f), q = V(Mathf.Sin(b) * 1.45f + 0.1f, 2.0f, Mathf.Cos(b) * 1.45f), d = Vector3.down * 0.16f;
                Color k0 = k % 2 == 0 ? c : White;
                m.Triangle(top, p, q, k0); m.Triangle(top, q, p, C(k0.r * 0.7f, k0.g * 0.7f, k0.b * 0.7f));
                m.Quad(p + d, p, q, q + d, k0); m.Quad(q + d, q, p, p + d, k0);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(V(s * 1.0f, 0.32f, 0.2f), V(0.62f, 0.06f, 1.35f), White);
                m.Box(V(s * 1.0f, 0.55f, -0.70f), V(0.62f, 0.06f, 0.75f), Vector3.right, V(0f, 0.8f, 0.6f), V(0f, -0.6f, 0.8f), White);
                m.Box(V(s * 1.0f, 0.36f, 0.2f), V(0.56f, 0.03f, 1.3f), c);
                for (int k = 0; k < 4; k++) m.Box(V(s * 1.0f + (k % 2 - 0.5f) * 0.5f, 0.15f, k / 2 * 1.1f - 0.35f), V(0.05f, 0.34f, 0.05f), White);
            }
            m.Ellipsoid(V(0.5f, 0.2f, 1.5f), V(0.2f, 0.2f, 0.2f), 8, 5, 1f, c);
        }

        static void Kiosk(MeshBuilder m, Color c)
        {
            m.Box(V(0f, 0.1f, 0f), V(5.6f, 0.3f, 4.6f), Plank);
            m.Box(V(0f, 0.75f, 0f), V(4.2f, 1.1f, 3.2f), c);
            for (int k = 0; k < 9; k++) m.Box(V(-1.9f + k * 0.475f, 0.75f, 1.62f), V(0.05f, 1.1f, 0.03f), White);
            m.Box(V(0f, 1.36f, 0.1f), V(4.6f, 0.09f, 3.8f), Plank);
            m.Box(V(0f, 2.0f, -1.5f), V(4.2f, 1.6f, 0.14f), c);
            for (int k = 0; k < 4; k++) m.Cylinder(V((k % 2 * 2 - 1) * 2f, 0.2f, (k / 2 * 2 - 1) * 1.5f), V((k % 2 * 2 - 1) * 2f, 2.9f, (k / 2 * 2 - 1) * 1.5f), 0.07f, 0.07f, 6, Wood, Wood);
            // Telhado de palha em camadas.
            for (int k = 0; k < 4; k++) m.Cylinder(V(0f, 2.7f + k * 0.42f, 0f), V(0f, 3.3f + k * 0.42f, 0f), 3.5f - k * 0.85f, 2.35f - k * 0.75f, 14, k % 2 == 0 ? Straw : C(0.66f, 0.50f, 0.25f), Straw);
            for (int k = 0; k < 7; k++) m.Cylinder(V(-1.7f + k * 0.55f, 1.4f, -1.3f), V(-1.7f + k * 0.55f, 1.75f, -1.3f), 0.06f, 0.03f, 5, Paints[k % 8], White);
            m.Uv = NightGlow(1.2f);
            m.Box(V(0f, 2.55f, 1.9f), V(2.4f, 0.55f, 0.06f), White);
            StrokeText.Write(m, "BAR", V(0f, 2.55f, 1.94f), Vector3.left, Vector3.up, 0.04f, c);
            m.Uv = Plain;
            for (int k = 0; k < 4; k++) { float x = -1.5f + k; m.Cylinder(V(x, 0.2f, 2.35f), V(x, 0.95f, 2.35f), 0.03f, 0.03f, 4, Steel, Steel); m.Cylinder(V(x, 0.95f, 2.35f), V(x, 1.02f, 2.35f), 0.2f, 0.2f, 8, Red, Red); }
        }

        static void Lighthouse(MeshBuilder m)
        {
            for (int k = 0; k < 14; k++)
            {
                float a = k * 2.4f, r = k < 5 ? 2f : 5.2f;
                m.Append(Vegetation.Rock(k % 6, true), V(Mathf.Sin(a) * r, 0.2f, Mathf.Cos(a) * r), a, V(2.6f, 1.9f + H(k, 5), 2.4f), 1f);
            }
            for (int i = 0; i < m.Uvs.Count; i++) m.Uvs[i] = Plain;
            m.Cylinder(V(0f, 1f, 0f), V(0f, 3.2f, 0f), 4f, 3.8f, 20, Concrete, Concrete);
            for (int k = 0; k < 6; k++) { float y = 3.2f + k * 2.6f, r = 2.3f - k * 0.15f; m.Cylinder(V(0f, y, 0f), V(0f, y + 2.6f, 0f), r, r - 0.15f, 20, k % 2 == 0 ? White : Red, White); }
            m.Cylinder(V(0f, 18.8f, 0f), V(0f, 19.1f, 0f), 2.3f, 2.3f, 20, Dark, Dark);
            for (int k = 0; k < 14; k++) { float a = k * Mathf.PI / 7f; m.Cylinder(V(Mathf.Sin(a) * 2.2f, 19.1f, Mathf.Cos(a) * 2.2f), V(Mathf.Sin(a) * 2.2f, 20f, Mathf.Cos(a) * 2.2f), 0.03f, 0.03f, 3, Dark, Dark); }
            m.Uv = Glow(1.6f);
            m.Cylinder(V(0f, 19.1f, 0f), V(0f, 21.1f, 0f), 1.15f, 1.15f, 14, C(1f, 0.88f, 0.55f), White);
            m.Uv = Plain;
            m.Cylinder(V(0f, 21.1f, 0f), V(0f, 22.6f, 0f), 1.7f, 0.1f, 14, Red, Red);
            m.Box(V(0f, 4.2f, 2.2f), V(1f, 2f, 0.3f), Wood);
        }

        static void Boat(MeshBuilder m, Color c, int look)
        {
            // Casco por seções da popa à proa.
            float[] z = { -3f, -1.5f, 0.5f, 2.3f, 3.6f }, w = { 0.95f, 1.2f, 1.2f, 0.75f, 0.04f }, y = { 1.0f, 1.0f, 1.05f, 1.2f, 1.4f };
            for (int i = 0; i < 4; i++)
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Facing(V(s * w[i], y[i], z[i]), V(s * w[i + 1], y[i + 1], z[i + 1]), V(s * w[i + 1] * 0.55f, 0f, z[i + 1] * 0.93f), V(s * w[i] * 0.55f, 0f, z[i] * 0.93f), V(s, -0.2f, 0.2f), White);
                    m.Facing(V(s * w[i] * 1.02f, y[i], z[i]), V(s * w[i + 1] * 1.02f, y[i + 1], z[i + 1]), V(s * w[i + 1] * 0.98f, y[i + 1] - 0.22f, z[i + 1]), V(s * w[i] * 0.98f, y[i] - 0.22f, z[i]), V(s, 0f, 0.2f), c);
                    m.Facing(V(0f, y[i] - 0.06f, z[i]), V(0f, y[i + 1] - 0.06f, z[i + 1]), V(s * w[i + 1], y[i + 1] - 0.03f, z[i + 1]), V(s * w[i], y[i] - 0.03f, z[i]), Vector3.up, Plank);
                }
            m.Facing(V(-w[0], y[0], z[0]), V(w[0], y[0], z[0]), V(w[0] * 0.55f, 0f, z[0] * 0.93f), V(-w[0] * 0.55f, 0f, z[0] * 0.93f), Vector3.back, White);
            if (look % 2 == 0)
            {
                m.Cylinder(V(0f, 1f, 0.6f), V(0f, 8.6f, 0.6f), 0.06f, 0.04f, 5, White, White);
                m.Cylinder(V(0f, 1.8f, 0.6f), V(0f, 1.8f, -2.8f), 0.05f, 0.04f, 5, White, White);
                for (int k = 0; k < 5; k++)
                {
                    float a = k / 5f, b = (k + 1) / 5f, b0 = Mathf.Sin(a * 3f) * 0.35f, b1 = Mathf.Sin(b * 3f) * 0.35f;
                    Vector3 p = V(b0, 1.9f + 6.4f * a, 0.5f - 3.2f * (1f - a)), q = V(b1, 1.9f + 6.4f * b, 0.5f - 3.2f * (1f - b)), e = V(0f, 1.9f + 6.4f * a, 0.55f), f = V(0f, 1.9f + 6.4f * b, 0.55f);
                    m.Quad(p, q, f, e, k == 3 ? c : White); m.Quad(e, f, q, p, k == 3 ? c : White);
                }
                m.Triangle(V(0f, 7.4f, 0.65f), V(0.2f, 1.7f, 1f), V(0f, 1.7f, 3.4f), White); m.Triangle(V(0f, 1.7f, 3.4f), V(0.2f, 1.7f, 1f), V(0f, 7.4f, 0.65f), White);
            }
            else
            {
                m.Box(V(0f, 1.55f, -0.3f), V(1.5f, 1.1f, 1.7f), White);
                m.Box(V(0f, 1.75f, -0.3f), V(1.54f, 0.45f, 1.74f), C(0.06f, 0.09f, 0.12f));
                m.Box(V(0f, 2.16f, -0.35f), V(1.8f, 0.1f, 2.2f), c);
                m.Cylinder(V(0f, 2.2f, -0.6f), V(0f, 3.4f, -0.6f), 0.03f, 0.02f, 4, Steel, Steel);
            }
        }

        // ------------------------------------------------------------ cânion
        static readonly Color[] Layers = { C(0.66f, 0.34f, 0.20f), C(0.73f, 0.41f, 0.25f), C(0.60f, 0.29f, 0.17f), C(0.70f, 0.37f, 0.22f), C(0.77f, 0.47f, 0.30f) };

        /// <summary>Coluna de pedra em camadas, com um bloco mais largo no topo.</summary>
        static void Hoodoo(MeshBuilder m, int look)
        {
            int rings = 16, sides = 12;
            float tall = 6.5f + 3.5f * H(look, 1);
            Vector3 last = Vector3.zero;
            for (int r = 0; r < rings; r++)
            {
                float t = r / (float)rings, t1 = (r + 1f) / rings;
                Color c = Layers[(r / 2 + look) % 5];
                for (int s = 0; s < sides; s++)
                {
                    float a = s * 2f * Mathf.PI / sides, b = (s + 1) * 2f * Mathf.PI / sides;
                    m.Facing(Column(a, t, tall, look, s), Column(b, t, tall, look, (s + 1) % sides), Column(b, t1, tall, look, (s + 1) % sides), Column(a, t1, tall, look, s), V(Mathf.Sin(a), 0f, Mathf.Cos(a)), c);
                    if (r == rings - 1) m.Facing(V(0f, tall + 0.4f, 0f), Column(a, 1f, tall, look, s), Column(b, 1f, tall, look, (s + 1) % sides), Column(b, 1f, tall, look, (s + 1) % sides), Vector3.up, c);
                }
            }
        }

        static Vector3 Column(float a, float t, float tall, int look, int s)
        {
            float r = 2.3f - 1.0f * Noise.SmoothStep(0f, 0.75f, t) + 0.55f * Noise.SmoothStep(0.74f, 0.84f, t) - 0.75f * Noise.SmoothStep(0.88f, 1f, t);
            r *= 0.72f + 0.42f * H(s / 2 + look * 13, 7) + 0.20f * H(s + look * 13, (int)(t * 16f + 0.5f)) + 0.10f * Mathf.Sin(t * 19f + look);
            return V(Mathf.Sin(a) * r, t * tall - 0.8f, Mathf.Cos(a) * r);
        }

        /// <summary>Arco natural por cima da pista: vão de 20 m por 9 m de altura.</summary>
        static void RockArch(MeshBuilder m)
        {
            const int parts = 40, sides = 16;
            for (int i = 0; i < parts; i++)
                for (int s = 0; s < sides; s++)
                    m.Facing(Arch(i, s, parts, sides), Arch(i + 1, s, parts, sides), Arch(i + 1, s + 1, parts, sides), Arch(i, s + 1, parts, sides),
                             Arch(i, s, parts, sides) + Arch(i + 1, s + 1, parts, sides) - (ArchCenter(i, parts) + ArchCenter(i + 1, parts)), Layers[((int)((Arch(i, s, parts, sides).y + 40f) / 1.5f)) % 5]);
        }

        static Vector3 ArchCenter(int i, int parts)
        {
            float a = (i / (float)parts * 1.16f - 0.08f) * Mathf.PI;
            return V(-Mathf.Cos(a) * 13.4f, Mathf.Sin(a) * 11.6f - 0.4f, 1.2f * Mathf.Sin(a * 2f));
        }

        static Vector3 Arch(int i, int s, int parts, int sides)
        {
            Vector3 c = ArchCenter(i, parts), along = (ArchCenter(i + 1, parts) - ArchCenter(i - 1, parts)).normalized, side = Vector3.forward, up = Vector3.Cross(along, side);
            s %= sides;
            float a = s * 2f * Mathf.PI / sides, t = Mathf.Abs(i / (float)parts - 0.5f) * 2f, r = 2.1f + 1.5f * t * t;
            r *= 1f + 0.20f * Noise.Smooth(i * 0.42f, s * 0.9f) + 0.13f * Noise.Smooth(i * 1.1f + 9f, s * 1.7f);
            // Por dentro a pedra não entra no vão da pista.
            Vector3 p = c + side * (Mathf.Sin(a) * r * 1.5f) + up * (Mathf.Cos(a) * r);
            if (Mathf.Abs(p.x) < 9.7f && p.y < 7.2f) p.x = Mathf.Sign(c.x) * 9.7f;
            return p;
        }

        // ------------------------------------------------------------ bosque
        /// <summary>Ponte coberta de madeira: a pista passa por dentro.</summary>
        static void Bridge(MeshBuilder m)
        {
            const float half = 15f, wall = 8.8f;
            Color red = C(0.45f, 0.13f, 0.09f), roof = C(0.23f, 0.16f, 0.13f);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(V(s * wall, 0.4f, 0f), V(0.3f, 2.4f, half * 2f), red);
                m.Box(V(s * wall, 5.2f, 0f), V(0.3f, 1.2f, half * 2f), red);
                m.Box(V(s * wall, 1.65f, 0f), V(0.42f, 0.16f, half * 2f), White);
                for (int k = 0; k <= 10; k++) m.Box(V(s * wall, 2.6f, -half + k * 3f), V(0.36f, 6.2f, 0.32f), k % 10 == 0 ? White : Wood);
                for (int k = 0; k < 10; k++)
                {
                    Vector3 d = V(0f, 3.0f, k % 2 == 0 ? 3f : -3f).normalized;
                    m.Box(V(s * (wall - 0.05f), 3.15f, -half + 1.5f + k * 3f), V(0.16f, 4.2f, 0.2f), Vector3.right, d, Vector3.Cross(Vector3.right, d), Wood);
                }
                // Telhado de duas águas, com tábuas de tons diferentes.
                for (int k = 0; k < 16; k++)
                {
                    float z = -half - 0.8f + k * 1.975f;
                    float tone = 0.85f + 0.35f * H(k, s + 5);
                    Color c = C(roof.r * tone, roof.g * tone, roof.b * tone);
                    m.Facing(V(s * 9.7f, 5.4f, z), V(0f, 8.9f, z), V(0f, 8.9f, z + 1.95f), V(s * 9.7f, 5.4f, z + 1.95f), V(s, 2f, 0f), c);
                    m.Facing(V(s * 9.7f, 5.3f, z), V(0f, 8.8f, z), V(0f, 8.8f, z + 1.95f), V(s * 9.7f, 5.3f, z + 1.95f), V(-s, -2f, 0f), Wood);
                }
                // Frontão branco nas duas bocas, com o nome.
                float e = s * half;
                m.Facing(V(-8.9f, 5.7f, e), V(8.9f, 5.7f, e), V(0f, 8.75f, e), V(0f, 8.75f, e), V(0f, 0f, s), red);
                m.Facing(V(-8.9f, 5.7f, e - s * 0.2f), V(8.9f, 5.7f, e - s * 0.2f), V(0f, 8.75f, e - s * 0.2f), V(0f, 8.75f, e - s * 0.2f), V(0f, 0f, -s), Wood);
                m.Box(V(0f, 5.65f, e), V(17.9f, 0.4f, 0.34f), White);
                StrokeText.Write(m, "PONTE VELHA", V(0f, 6.75f, e + s * 0.04f), Vector3.left * s, Vector3.up, 0.075f, White);
                // Lanternas.
                for (int k = 0; k < 2; k++) { m.Uv = Glow(1.6f); m.Box(V((k * 2 - 1) * 7.8f, 4.6f, e), V(0.26f, 0.36f, 0.26f), C(1f, 0.72f, 0.32f)); m.Uv = Plain; }
            }
            for (int k = 0; k <= 5; k++) { m.Box(V(0f, 5.75f, -half + k * 6f), V(17.6f, 0.3f, 0.3f), Wood); m.Box(V(0f, 7.2f, -half + k * 6f), V(0.24f, 2.9f, 0.24f), Wood); }
        }

        // ------------------------------------------------------------ noite
        /// <summary>Túnel de cinco arcos de luz por cima da pista.</summary>
        static void NeonArch(MeshBuilder m, int look)
        {
            for (int k = -2; k <= 2; k++)
            {
                Color c = Neon[(look * 2 + (k + 2) % 2) % Neon.Length];
                float z = k * 5f;
                Vector3 last = V(-9.4f, -0.5f, z);
                for (int i = 1; i <= 14; i++)
                {
                    float a = i / 14f * Mathf.PI;
                    Vector3 p = V(-Mathf.Cos(a) * 9.4f, Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.62f) * 8.2f - (i == 14 ? 0.5f : 0f), z);
                    m.Cylinder(last, p, 0.2f, 0.2f, 6, Dark, Dark);
                    m.Uv = Glow(2.4f);
                    Vector3 inward = (V(0f, 3f, z) - (last + p) * 0.5f).normalized;
                    m.Box((last + p) * 0.5f + inward * 0.2f, V((p - last).magnitude * 1.02f, 0.10f, 0.16f), (p - last).normalized, inward, Vector3.forward, c);
                    m.Uv = Plain;
                    last = p;
                }
            }
        }

        /// <summary>Letreiro de um prédio: qual parede dá para a rua, cor e texto. Falso quando ele não tem.</summary>
        static bool Sign(WorldTiles.Building b, out Vector3 outward, out Vector3 foot, out Color color, out string text)
        {
            color = Neon[(int)(H(b.Seed, 502) * 5.99f)];
            text = Signs[(int)(H(b.Seed, 503) * 11.99f)];
            // O quarteirão tem quatro lotes por lado: a posição diz para que rua ele olha.
            int k = b.Seed % 64, u = k % 4, v = k / 4;
            outward = u == 0 ? Vector3.left : u == 3 ? Vector3.right : v == 0 ? Vector3.back : Vector3.forward;
            foot = V(b.Center.x, b.Center.y - b.Size.y * 0.5f, b.Center.z) + Vector3.Scale(outward, b.Size) * 0.5f;
            return H(b.Seed, 501) < 0.72f && b.Size.y > 9f;
        }

        static void TowerLights(MeshBuilder m, WorldTiles.Building b)
        {
            Vector3 outward, foot, lo = b.Center - b.Size * 0.5f, hi = b.Center + b.Size * 0.5f;
            Color color;
            string text;
            Color second = Neon[(int)(H(b.Seed, 505) * 5.99f)];
            if (Sign(b, out outward, out foot, out color, out text))
            {
                Vector3 along = V(outward.z, 0f, -outward.x);
                float shift = (H(b.Seed, 504) - 0.5f) * 8f, size = 0.16f, pitch = 1.95f, tall = text.Length * pitch + 0.6f, base0 = 4.4f + 2f * H(b.Seed, 506);
                if (base0 + tall > b.Size.y - 0.5f) tall = 0f;
                if (tall > 0f)
                {
                    // Placa vertical, de lado para a rua: lê-se dos dois sentidos.
                    Vector3 c = foot + along * shift + outward * 1.35f + Vector3.up * (base0 + tall * 0.5f);
                    m.Uv = Plain;
                    m.Box(c, V(0.24f, tall, 2.0f), along, Vector3.up, outward, C(0.05f, 0.05f, 0.08f));
                    for (int e = -1; e <= 1; e += 2) m.Box(c + Vector3.up * (e * tall * 0.38f) - outward * 1.15f, V(0.1f, 0.1f, 0.5f), along, Vector3.up, outward, Dark);
                    m.Uv = Glow(2.3f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        for (int k = 0; k < text.Length; k++) StrokeText.Write(m, text.Substring(k, 1), c + along * (s * 0.135f) + Vector3.up * (tall * 0.5f - 1.25f - k * pitch), outward * s, Vector3.up, size, color);
                        for (int e = -1; e <= 1; e += 2) m.Box(c + along * (s * 0.12f) + outward * (e * 0.95f), V(0.05f, tall, 0.05f), along, Vector3.up, outward, second);
                    }
                }
                // Marquise acesa sobre a calçada.
                m.Uv = Glow(1.7f);
                m.Box(foot + outward * 0.35f + Vector3.up * 3.35f, V(Mathf.Abs(Vector3.Dot(along, b.Size)) * 0.86f, 0.16f, 0.12f), along, Vector3.up, outward, second);
            }
            if (b.Size.y > 34f)
            {
                // Torres altas: coroa e arestas de luz.
                m.Uv = Glow(1.5f);
                float y = hi.y + 0.1f;
                m.Box(V(b.Center.x, y, lo.z), V(b.Size.x, 0.25f, 0.25f), second); m.Box(V(b.Center.x, y, hi.z), V(b.Size.x, 0.25f, 0.25f), second);
                m.Box(V(lo.x, y, b.Center.z), V(0.25f, 0.25f, b.Size.z), second); m.Box(V(hi.x, y, b.Center.z), V(0.25f, 0.25f, b.Size.z), second);
                if (H(b.Seed, 507) < 0.5f)
                    for (int k = 0; k < 4; k++) m.Box(V(k % 2 == 0 ? lo.x : hi.x, b.Center.y + 2f, k / 2 == 0 ? lo.z : hi.z), V(0.2f, b.Size.y - 4f, 0.2f), color);
                m.Uv = Plain;
                m.Cylinder(V(b.Center.x, hi.y, b.Center.z), V(b.Center.x, hi.y + 9f, b.Center.z), 0.12f, 0.04f, 4, Steel, Steel);
                m.Uv = Glow(2.5f);
                m.Box(V(b.Center.x, hi.y + 9f, b.Center.z), Vector3.one * 0.4f, C(1f, 0.08f, 0.05f));
            }
            m.Uv = Plain;
        }

        /// <summary>Luzes que iluminam o chão à noite, além dos postes da cidade.</summary>
        public static IEnumerable<Lamp> Lamps(WorldTiles w)
        {
            foreach (WorldTiles.Tile t in w.Tiles)
            {
                foreach (Item o in t.Items)
                {
                    Vector3 front = V(Mathf.Sin(o.Yaw), 0f, Mathf.Cos(o.Yaw));
                    if (o.Kind == Kind.Lamp) yield return new Lamp { Position = o.Position + front * 3f, Color = C(1f, 0.86f, 0.66f), Radius = w.Map.Explore ? 24f : 21f, Power = w.Map.Explore ? 0.75f : 1.1f };
                    else if (o.Kind == Kind.Station) yield return new Lamp { Position = o.Position + front * 3f, Color = C(0.95f, 0.97f, 1f), Radius = 24f, Power = 1.6f };
                    else if (o.Kind == Kind.Board) yield return new Lamp { Position = o.Position + front * 3f, Color = Neon[Looks(o.Kind, o.Variant) % Neon.Length], Radius = 11f, Power = 0.9f };
                    else if (o.Kind == Kind.Hologram) yield return new Lamp { Position = o.Position, Color = Neon[4], Radius = 32f, Power = 1f };
                    else if (o.Kind == Kind.NeonArch)
                        for (int k = -2; k <= 2; k++) yield return new Lamp { Position = o.Position + front * (k * 5f), Color = Neon[(Looks(o.Kind, o.Variant) * 2 + (k + 2) % 2) % Neon.Length], Radius = 12f, Power = 0.8f };
                }
                foreach (WorldTiles.Building b in t.Buildings)
                {
                    Vector3 outward, foot;
                    Color color;
                    string text;
                    if (!b.House && Sign(b, out outward, out foot, out color, out text)) yield return new Lamp { Position = foot + outward * 3.5f, Color = color, Radius = 17f, Power = 1.15f };
                }
            }
        }

        // ------------------------------------------------------------ mundo aberto
        /// <summary>Nome da região que usa a ficha "map".</summary>
        public static string PlaceOf(MapInfo map) { return map.Theme == Theme.Dry ? "SERTÃO" : map.Key == "aberto" ? "CAMPO" : map.Name; }
        static readonly string[] Places = { "VALE BRANCO", "SERRA ALTA", "SERTAO", "CENTRO", "COSTA AZUL", "BOSQUE DOURADO", "CANION RUBRO", "CIDADE NEON" };

        /// <summary>Pórtico de rodovia com duas placas verdes, uma para cada sentido.</summary>
        static void Gantry(MeshBuilder m, int look)
        {
            Color board = C(0.02f, 0.23f, 0.13f), pole = C(0.46f, 0.48f, 0.50f);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Cylinder(V(s * 13.2f, -0.6f, 0f), V(s * 13.2f, 6.9f, 0f), 0.22f, 0.17f, 10, pole, pole);
                m.Box(V(s * 13.2f, 0.25f, 0f), V(0.9f, 0.6f, 0.9f), Concrete);
            }
            for (int k = 0; k < 4; k++) m.Box(V(0f, k < 2 ? 5.9f : 6.7f, k % 2 == 0 ? -0.35f : 0.35f), V(26.4f, 0.11f, 0.11f), pole);
            for (int k = 0; k < 22; k++) { float x = -13.2f + k * 1.2f, f = k % 2 == 0 ? 5.9f : 6.7f; for (int z = -1; z <= 1; z += 2) m.Cylinder(V(x, f, z * 0.35f), V(x + 1.2f, 12.6f - f, z * 0.35f), 0.035f, 0.035f, 4, pole, pole); }
            for (int way = -1; way <= 1; way += 2)
            {
                // Quem vem de trás (way = -1) lê o que está à frente; as placas ficam sobre a mão de cada um.
                int place = way < 0 ? look / 16 : look % 16;
                float x = way < 0 ? 5.4f : -5.4f, z = way * 0.52f;
                Vector3 right = V(-way, 0f, 0f), at = V(x, 6.3f, z);
                m.Box(at, V(9.4f, 2.7f, 0.10f), board);
                m.Uv = NightGlow(0.45f);
                foreach (float y in new[] { -1.28f, 1.28f }) m.Box(at + V(0f, y, way * 0.055f), V(9.3f, 0.06f, 0.02f), White);
                foreach (float u in new[] { -4.62f, 4.62f }) m.Box(at + V(u, 0f, way * 0.055f), V(0.06f, 2.6f, 0.02f), White);
                StrokeText.Write(m, Places[place % Places.Length], at + V(0f, 0.42f, way * 0.06f), right, Vector3.up, 0.082f, White);
                StrokeText.Write(m, "RODOVIA 77", at + V(0f, -0.72f, way * 0.06f), right, Vector3.up, 0.045f, White);
                // Setas para as duas faixas.
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 a = at + right * (k * 3.4f) + V(0f, -0.72f, way * 0.06f);
                    m.Facing(a + V(-0.28f, 0.02f, 0f), a + V(0f, -0.36f, 0f), a + V(0f, -0.36f, 0f), a + V(0.28f, 0.02f, 0f), V(0f, 0f, way), White);
                    m.Box(a + V(0f, 0.15f, 0f), V(0.13f, 0.34f, 0.01f), White);
                }
                m.Uv = Plain;
            }
        }

        /// <summary>Posto: cobertura iluminada, bombas, loja e totem de preços.</summary>
        static void Station(MeshBuilder m, Color paint)
        {
            m.Box(V(0f, -0.35f, 0f), V(22f, 0.8f, 20f), C(0.43f, 0.43f, 0.44f));
            // Loja.
            m.Box(V(0f, 1.85f, -7f), V(13f, 3.7f, 6f), C(0.80f, 0.80f, 0.78f));
            m.Box(V(0f, 3.75f, -7f), V(13.4f, 0.5f, 6.4f), paint);
            m.Uv = NightGlow(0.9f);
            for (int k = 0; k < 5; k++) if (k != 2) m.Box(V(-4.8f + k * 2.4f, 1.75f, -3.98f), V(2.1f, 2.2f, 0.05f), C(0.55f, 0.66f, 0.72f));
            m.Uv = Plain;
            m.Box(V(0f, 1.45f, -3.97f), V(2.0f, 2.5f, 0.06f), C(0.08f, 0.10f, 0.12f));
            // Cobertura.
            m.Box(V(0f, 5.2f, 3f), V(16f, 0.8f, 9f), White);
            m.Box(V(0f, 5.2f, 3f), V(16.1f, 0.36f, 9.1f), paint);
            m.Uv = NightGlow(2.4f);
            for (int k = 0; k < 6; k++) m.Box(V(-5f + k % 3 * 5f, 4.78f, k < 3 ? 1f : 5f), V(1.6f, 0.05f, 0.9f), C(0.96f, 0.98f, 1f));
            m.Uv = Plain;
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(V(s * 4f, 0.13f, 3f), V(1.3f, 0.26f, 5f), Concrete);
                foreach (float z in new[] { 1.1f, 4.9f }) m.Box(V(s * 4f, 2.5f, z), V(0.34f, 4.8f, 0.34f), White);
                m.Box(V(s * 4f, 1.1f, 3f), V(0.75f, 1.7f, 1.1f), paint);
                m.Uv = NightGlow(1.3f);
                for (int k = -1; k <= 1; k += 2) m.Box(V(s * 4f + k * 0.385f, 1.55f, 3f), V(0.02f, 0.38f, 0.75f), C(0.60f, 0.85f, 0.95f));
                m.Uv = Plain;
                for (int k = -1; k <= 1; k += 2) m.Tube(new[] { V(s * 4f + k * 0.42f, 1.5f, 3.4f), V(s * 4f + k * 0.62f, 0.7f, 3.5f), V(s * 4f + k * 0.44f, 1.1f, 3.62f) }, 0.025f, 5, Black, false);
            }
            // Totem, lido de quem passa na rodovia.
            m.Box(V(9.6f, 3.4f, 8.6f), V(0.5f, 7.4f, 2.4f), Dark);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Uv = NightGlow(1.1f);
                m.Box(V(9.6f + s * 0.26f, 5.9f, 8.6f), V(0.03f, 1.9f, 2.2f), paint);
                StrokeText.Write(m, "POSTO", V(9.6f + s * 0.29f, 5.9f, 8.6f), V(0f, 0f, s), Vector3.up, 0.052f, White);
                StrokeText.Write(m, "5.99", V(9.6f + s * 0.27f, 4.1f, 8.6f), V(0f, 0f, s), Vector3.up, 0.055f, Yellow);
                StrokeText.Write(m, "4.79", V(9.6f + s * 0.27f, 3.0f, 8.6f), V(0f, 0f, s), Vector3.up, 0.055f, Yellow);
                m.Uv = Plain;
            }
        }

        /// <summary>Torre eólica de 46 m.</summary>
        static void Turbine(MeshBuilder m, int look)
        {
            m.Cylinder(V(0f, -2f, 0f), V(0f, 46f, 0f), 1.35f, 0.62f, 16, White, White);
            m.Box(V(0f, 46.6f, -0.7f), V(1.6f, 1.6f, 4.4f), White);
            m.Cylinder(V(0f, 46.6f, 1.4f), V(0f, 46.6f, 2.6f), 0.95f, 0.35f, 12, White, White);
            for (int k = 0; k < 3; k++)
            {
                float a = (k * 120f + look * 37f) * Mathf.Deg2Rad;
                Vector3 up = V(Mathf.Sin(a), Mathf.Cos(a), 0f), side = V(up.y, -up.x, 0f), hub = V(0f, 46.6f, 2f), last0 = Vector3.zero, last1 = Vector3.zero;
                for (int j = 0; j <= 6; j++)
                {
                    float u = j / 6f, wide = j == 0 ? 0.5f : 1.45f * (1f - 0.86f * u);
                    Vector3 c = hub + up * (0.6f + 21f * u), e0 = c - side * wide * 0.35f + V(0f, 0f, 0.35f * (1f - u)), e1 = c + side * wide * 0.65f - V(0f, 0f, 0.35f * (1f - u));
                    if (j > 0) { Color t = j == 6 ? Red : White; m.Facing(last0, e0, e1, last1, Vector3.forward, t); m.Facing(last0 - V(0f, 0f, 0.12f), e0 - V(0f, 0f, 0.05f), e1 - V(0f, 0f, 0.05f), last1 - V(0f, 0f, 0.12f), Vector3.back, t); }
                    last0 = e0; last1 = e1;
                }
            }
            m.Uv = NightGlow(3f);
            m.Box(V(0f, 47.6f, -1.6f), Vector3.one * 0.45f, C(1f, 0.06f, 0.04f));
            m.Uv = Plain;
        }

        /// <summary>Balão de ar quente listrado.</summary>
        static void Balloon(MeshBuilder m, int look)
        {
            Color a = Paints[look % Paints.Length], b = Paints[(look + 3) % Paints.Length];
            const int around = 20, rows = 14;
            float[] r = new float[rows + 1], y = new float[rows + 1];
            for (int j = 0; j <= rows; j++)
            {
                float t = j / (float)rows, s = t * Mathf.PI;
                y[j] = 4.5f + 17f * (1f - Mathf.Cos(s)) * 0.5f;
                r[j] = Mathf.Max(0.9f * (1f - t), 8f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(s)), t < 0.5f ? 1.15f : 0.8f));
            }
            m.Uv = NightGlow(0.55f);
            for (int j = 0; j < rows; j++)
                for (int k = 0; k < around; k++)
                {
                    float u0 = k * 2f * Mathf.PI / around, u1 = (k + 1) * 2f * Mathf.PI / around;
                    Vector3 d0 = V(Mathf.Sin(u0), 0f, Mathf.Cos(u0)), d1 = V(Mathf.Sin(u1), 0f, Mathf.Cos(u1));
                    m.Facing(d0 * r[j] + V(0f, y[j], 0f), d0 * r[j + 1] + V(0f, y[j + 1], 0f), d1 * r[j + 1] + V(0f, y[j + 1], 0f), d1 * r[j] + V(0f, y[j], 0f), d0 + d1, j == 6 || j == 7 ? White : k / 2 % 2 == 0 ? a : b);
                }
            m.Uv = Plain;
            m.Box(V(0f, 0.7f, 0f), V(1.7f, 1.3f, 1.7f), C(0.42f, 0.27f, 0.14f));
            for (int k = 0; k < 4; k++) m.Cylinder(V(k % 2 * 1.5f - 0.75f, 1.3f, k / 2 * 1.5f - 0.75f), V((k % 2 * 2 - 1) * 0.6f, 4.6f, (k / 2 * 2 - 1) * 0.6f), 0.025f, 0.025f, 4, Dark, Dark);
            m.Uv = NightGlow(4f);
            m.Cylinder(V(0f, 2.4f, 0f), V(0f, 3.9f, 0f), 0.28f, 0.05f, 6, C(1f, 0.62f, 0.15f), C(1f, 0.35f, 0.05f));
            m.Uv = Plain;
        }

        // ------------------------------------------------------------ ao longo da estrada
        /// <summary>Guard-rail, cerca ou mureta, e a linha de postes com fios, entre duas distâncias da pista.</summary>
        /// <param name="weak">Recebe cada trecho de cerca e cada poste como peça que quebra; sem ela, tudo vai para "solids".</param>
        public static void Roadside(WorldTiles w, float from, float to, MeshBuilder m, List<Solid> solids, List<Breakable> weak = null)
        {
            TrackLayout t = w.Track;
            MapInfo map = w.Map;
            m.Uv = Plain;
            Solid box;
            if (map.Rail != Rail.None)
                for (float d = Mathf.Ceil(from / RailStep) * RailStep; d < to; d += RailStep)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (!Railed(t, d, side)) continue;
                        Breakable b = null;
                        if (weak != null)
                        {
                            b = new Breakable { From = Breakable.Source.Rail, How = map.Rail == Rail.Steel ? Breakable.Way.Fling : Breakable.Way.Shatter, Thin = true, Along = d, Side = side,
                                                Strength = map.Rail == Rail.Steel ? 8f : map.Rail == Rail.Wood ? 4f : 13f, Mass = map.Rail == Rail.Steel ? 110f : map.Rail == Rail.Wood ? 60f : 420f, Pieces = map.Rail == Rail.Wood ? 4 : 7 };
                            m.Id = Enroll(weak, b);
                        }
                        RailAt(t, d, side, m, out box);
                        if (b == null) { solids.Add(box); continue; }
                        b.Boxes.Add(box);
                        b.Position = box.Center;
                        b.Yaw = box.Yaw;
                    }
            m.Id = 0;
            if (map.Explore || map.Theme == Theme.Neon || map.Theme == Theme.Snow || map.Theme == Theme.Town) return;
            for (float d = Mathf.Ceil(from / PoleGap) * PoleGap; d < to && d + PoleGap < t.Length; d += PoleGap)
            {
                if (weak != null) m.Id = weak.Count + 1;
                if (!PoleAt(w, d, m, true, out box)) continue;
                if (weak == null) { solids.Add(box); continue; }
                Breakable b = new Breakable { From = Breakable.Source.Pole, How = Breakable.Way.Topple, Along = d, Strength = 7f, Mass = 170f, Position = box.Center + Vector3.down * 1.5f, Yaw = box.Yaw };
                b.Boxes.Add(box);
                Enroll(weak, b);
            }
            m.Id = 0;
        }

        const float RailStep = 4f, PoleGap = 46f;

        /// <summary>Um trecho de quatro metros de proteção.</summary>
        public static void RailAt(TrackLayout t, float d, int side, MeshBuilder m, out Solid box)
        {
            MapInfo map = t.Map;
            const float step = RailStep;
            float edge = TrackLayout.RoadHalfWidth + 3.15f, floor = t.RoadProfile(edge);
            RoadPath.Sample a = t.At(d), b = t.At(d + step);
            Vector3 p = a.Position + a.Right * t.Out(side * edge) + Vector3.up * floor, q = b.Position + b.Right * t.Out(side * edge) + Vector3.up * floor, along = (q - p).normalized, inward = a.Right * -side, mid = (p + q) * 0.5f;
            float length = (q - p).magnitude;
            if (map.Rail == Rail.Steel)
            {
                m.Box(p + Vector3.up * 0.2f - inward * 0.1f, V(0.12f, 1.1f, 0.12f), a.Right, Vector3.up, a.Forward, Dark);
                // Lâmina em W.
                float[] y = { 0.42f, 0.50f, 0.57f, 0.64f, 0.72f }, x = { 0f, 0.07f, 0.01f, 0.07f, 0f };
                for (int k = 0; k < 4; k++) m.Facing(p + Vector3.up * y[k] + inward * x[k], q + Vector3.up * y[k] + inward * x[k], q + Vector3.up * y[k + 1] + inward * x[k + 1], p + Vector3.up * y[k + 1] + inward * x[k + 1], inward + Vector3.up * (k % 2 == 0 ? -0.6f : 0.6f), Steel);
                m.Facing(p + Vector3.up * 0.42f, q + Vector3.up * 0.42f, q + Vector3.up * 0.72f, p + Vector3.up * 0.72f, inward * -1f, C(0.40f, 0.42f, 0.45f));
                if ((int)(d / step) % 3 == 0) m.Box(p + Vector3.up * 0.57f + inward * 0.09f, V(0.12f, 0.08f, 0.02f), a.Forward, Vector3.up, inward, side > 0 ? Red : Yellow);
            }
            else if (map.Rail == Rail.Wood)
            {
                m.Box(p + Vector3.up * 0.4f, V(0.16f, 1.5f, 0.16f), a.Right, Vector3.up, a.Forward, Wood);
                for (int k = 0; k < 3; k++) m.Box(mid + Vector3.up * (0.30f + k * 0.33f) + inward * 0.09f, V(length * 1.02f, 0.15f, 0.05f), along, Vector3.up, inward, H((int)d, k + side) < 0.5f ? Plank : C(0.43f, 0.31f, 0.20f));
            }
            else
            {
                // Mureta com fita de luz.
                Vector3 o = inward * 0.24f, i = inward * 0.10f, h = Vector3.up * 0.85f, f = Vector3.down * 0.4f;
                Color c = (int)(d / 12f) % 2 == 0 ? Concrete : C(0.50f, 0.50f, 0.50f);
                m.Facing(p + o + f, q + o + f, q + i + h, p + i + h, inward, c); m.Facing(p - o + f, q - o + f, q - i + h, p - i + h, inward * -1f, c); m.Facing(p + i + h, q + i + h, q - i + h, p - i + h, Vector3.up, c);
                m.Uv = Glow(1.9f);
                m.Box(mid + Vector3.up * 0.62f + inward * 0.17f, V(length, 0.07f, 0.04f), along, Vector3.up, inward, side > 0 ? Neon[1] : Neon[0]);
                m.Uv = Plain;
            }
            box = new Solid { Center = mid + Vector3.up * 0.4f, Size = V(0.3f, 1.3f, length + 0.1f), Yaw = Mathf.Atan2(along.x, along.z) };
        }

        /// <summary>Poste de madeira com três fios até o próximo, sempre do mesmo lado da pista.</summary>
        public static bool PoleAt(WorldTiles w, float d, MeshBuilder m, bool wires, out Solid box)
        {
            Vector3 a, b, xa, xb;
            box = new Solid();
            if (!Pole(w, d, out a, out xa)) return false;
            m.Cylinder(a + Vector3.down * 0.6f, a + Vector3.up * 7.6f, 0.13f, 0.09f, 6, Wood, Wood);
            m.Box(a + Vector3.up * 7.1f, V(2.1f, 0.12f, 0.12f), xa, Vector3.up, Vector3.Cross(xa, Vector3.up), Wood);
            for (int k = -1; k <= 1; k++) m.Cylinder(a + xa * (k * 0.9f) + Vector3.up * 7.15f, a + xa * (k * 0.9f) + Vector3.up * 7.36f, 0.045f, 0.03f, 5, White, White);
            box = new Solid { Center = a + Vector3.up * 1.5f, Size = V(0.3f, 4f, 0.3f), Yaw = Mathf.Atan2(-xa.z, xa.x) };
            if (!wires || !Pole(w, d + PoleGap, out b, out xb)) return true;
            for (int k = -1; k <= 1; k++)
            {
                Vector3 p = a + xa * (k * 0.9f) + Vector3.up * 7.36f, q = b + xb * (k * 0.9f) + Vector3.up * 7.36f, last = p;
                for (int j = 1; j <= 5; j++) { float u = j / 5f; Vector3 c = Vector3.Lerp(p, q, u) + Vector3.down * (3.2f * u * (1f - u)); m.Cylinder(last, c, 0.018f, 0.018f, 3, Black, Black); last = c; }
            }
            return true;
        }

        static bool Pole(WorldTiles w, float d, out Vector3 p, out Vector3 across)
        {
            TrackLayout t = w.Track;
            RoadPath.Sample s = t.At(d);
            float side = w.Map.Theme == Theme.Coast ? 1f : -1f, l, x, h;
            p = s.Position + s.Right * t.Out(side * 15.5f);
            across = s.Right;
            t.Project(p.x, p.z, out l, out x, out h);
            p.y = w.GroundHeight(p.x, p.z);
            return Mathf.Abs(x) > 13f && w.ExtraDistance(p.x, p.z) > 13f && t.CityDistance(p.x, p.z) > 12f && t.Coast(p.x, p.z) > 20f && w.Free(p.x, p.z, 0.4f) && Mathf.Abs(p.y - s.Position.y) < 7f && !(t.Map.Lake && t.LakeDistance(p.x, p.z) < 1.2f);
        }

        /// <summary>Tem proteção do lado de fora das curvas, na beira do mar e do lago e na via expressa da cidade.</summary>
        static bool Railed(TrackLayout t, float d, int side)
        {
            RoadPath.Sample s = t.At(d + 2f);
            float x = s.Position.x + s.Right.x * t.Out(side * 14f), z = s.Position.z + s.Right.z * t.Out(side * 14f);
            if (t.CityDistance(s.Position.x, s.Position.z) < 14f) return false;
            // As torres dos pórticos e o vão livre em volta deles.
            for (int i = 0; !t.Map.Explore && i < t.Checkpoints.Length; i++) { float g = Mathf.Abs(Mathf.Repeat(d + 2f - t.Checkpoints[i] + t.Length * 0.5f, t.Length) - t.Length * 0.5f); if (g < (i == t.Checkpoints.Length - 1 ? 44f : 7f)) return false; }
            // Entradas das trilhas e avenidas, e os postos, ficam abertos.
            for (int i = 0; i < t.Extra.Length; i++) if (t.Extra[i].Near(x, z, 40f)) return false;
            if (t.Map.Rail == Rail.Concrete) return true;
            bool sea = t.Coast(x, z) < 72f && t.Coast(s.Position.x, s.Position.z) > t.Coast(x, z) + 4f && Mathf.Repeat(d, 180f) < 130f;
            if (sea) return true;
            if (t.Map.Lake && t.LakeDistance(x, z) < 1.55f && t.LakeDistance(x, z) < t.LakeDistance(s.Position.x, s.Position.z)) return true;
            // Curva por perto, para a cerca começar antes e acabar depois dela.
            for (float u = -12f; u <= 12f; u += 6f) { float bend = t.At(d + u).Curvature; if (Mathf.Abs(bend) > (t.Map.Explore ? 1f / 300f : 1f / 75f) && Mathf.Sign(bend) == -side) return true; }
            return false;
        }
    }
}
