using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>O que o pneu está pisando.</summary>
    public enum Surface { PackedSnow, Ice, DeepSnow, Gravel, Dirt, Mud, Grass, Asphalt }

    /// <summary>
    /// A especial de rally de um mapa: circuito fechado com saltos, estradas extras, cidade e lago.
    /// Também responde qual é a altura do terreno e o piso em qualquer ponto.
    /// </summary>
    public class TrackLayout : RoadPath
    {
        public const float RoadHalfWidth = 6f;
        public const float RoadMeshHalfWidth = 10.5f;
        /// <summary>Amostras por pedaço de estrada: cada pedaço é uma malha e tem um piso só.</summary>
        public const int ChunkSamples = 48;

        // Lago congelado no meio do circuito da neve.
        public static readonly Vector2 LakeCenter = new Vector2(352f, 214f);
        public static readonly Vector2 LakeRadius = new Vector2(62f, 66f);

        public readonly MapInfo Map;
        public readonly float[] Checkpoints; // distâncias a partir do pórtico; o último é a própria chegada
        public readonly float LakeLevel = float.MinValue;
        public readonly SideRoad[] Extra;
        public readonly float CityLevel;

        public TrackLayout() : this(MapInfo.All[0]) { }

        public TrackLayout(MapInfo map)
        {
            Map = map;
            Start = map.StartOffset;
            if (HasCity) CityLevel = Mathf.Round(Base(map.CityMin.x + CitySize * 0.5f, map.CityMin.y + CitySize * 0.5f));

            List<Vector2> dense;
            Vector2[] c = map.Controls;
            if (map.Radii != null) dense = Fillet(c, map.Radii, true);
            else
            {
                dense = new List<Vector2>();
                int n = c.Length;
                for (int i = 0; i < n; i++)
                    for (int k = 0; k < 64; k++)
                        dense.Add(CatmullRom(c[(i + n - 1) % n], c[i], c[(i + 1) % n], c[(i + 2) % n], k / 64f));
            }
            Resample(dense, true);
            int count = Samples.Length;
            for (int i = 0; i < count; i++) Samples[i].Position.y = Natural(Samples[i].Position.x, Samples[i].Position.z);
            SmoothHeights(map.RoadSmooth, 3);
            for (int i = 0; i < count; i++)
            {
                Samples[i].Position.y += Jump(i * Step - Start);
                // Na cidade a rua é plana.
                float city = CityBlend(Samples[i].Position.x, Samples[i].Position.z);
                Samples[i].Position.y += (CityLevel - Samples[i].Position.y) * Mathf.Clamp01(city * 1.6f - 0.6f);
            }
            Orient();

            Checkpoints = new float[map.Checkpoints];
            for (int i = 0; i < Checkpoints.Length; i++) Checkpoints[i] = Length * (i + 1) / Checkpoints.Length;

            if (map.Lake)
            {
                // O lago fica um pouco abaixo do trecho mais baixo da estrada em volta dele.
                LakeLevel = float.MaxValue;
                for (int i = 0; i < count; i++)
                    if (LakeDistance(Samples[i].Position.x, Samples[i].Position.z) < 2.2f)
                        LakeLevel = Mathf.Min(LakeLevel, Samples[i].Position.y - 1.6f);
            }
            Extra = new SideRoad[map.Extra.Length];
            for (int i = 0; i < Extra.Length; i++) Extra[i] = new SideRoad(this, map.Extra[i]);
        }

        // ------------------------------------------------------------ cidade
        public bool HasCity { get { return Map.CityBlocks > 0; } }
        public float CitySize { get { return Map.CityBlocks * MapInfo.Street; } }

        /// <summary>Distância até a área urbana; negativa dentro dela.</summary>
        public float CityDistance(float x, float z)
        {
            if (!HasCity) return 9999f;
            float h = CitySize * 0.5f + MapInfo.StreetHalf;
            float dx = Mathf.Abs(x - Map.CityMin.x - CitySize * 0.5f) - h, dz = Mathf.Abs(z - Map.CityMin.y - CitySize * 0.5f) - h;
            if (dx <= 0f && dz <= 0f) return Mathf.Max(dx, dz);
            dx = Mathf.Max(dx, 0f); dz = Mathf.Max(dz, 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        float CityBlend(float x, float z) { return HasCity ? 1f - Noise.SmoothStep(4f, 110f, CityDistance(x, z)) : 0f; }

        /// <summary>Raio dos cantos dos quarteirões; combina com as esquinas arredondadas da pista.</summary>
        public const float BlockCorner = 12f;

        /// <summary>Verdadeiro em cima da calçada ou do quarteirão, não na rua.</summary>
        public bool OnBlock(float x, float z)
        {
            const float half = MapInfo.Street * 0.5f - MapInfo.StreetHalf;
            float u = Mathf.Abs(Mathf.Repeat(x - Map.CityMin.x, MapInfo.Street) - MapInfo.Street * 0.5f), v = Mathf.Abs(Mathf.Repeat(z - Map.CityMin.y, MapInfo.Street) - MapInfo.Street * 0.5f);
            if (u > half || v > half) return false;
            u = Mathf.Max(0f, u - half + BlockCorner); v = Mathf.Max(0f, v - half + BlockCorner);
            return u * u + v * v < BlockCorner * BlockCorner;
        }

        public const float Curb = 0.13f;

        // ------------------------------------------------------------ relevo
        /// <summary>Rampa de 26 m subindo devagar e 12 m descendo rápido: o carro decola no pico.</summary>
        float Jump(float distance)
        {
            float h = 0f;
            for (int i = 0; i < Map.JumpAt.Length; i++)
            {
                float d = distance - Map.JumpAt[i];
                if (d > -26f && d <= 0f) { float t = 1f + d / 26f; h += Map.JumpHeight[i] * t * t * (1.6f - 0.6f * t); }
                else if (d > 0f && d < 12f) h += Map.JumpHeight[i] * (1f - Noise.SmoothStep(0f, 12f, d));
            }
            return h;
        }

        float Base(float x, float z)
        {
            float o = Map.Offset;
            return Map.Hills * Noise.Smooth(x / Map.HillsScale + 3.7f + o, z / Map.HillsScale + 1.3f) + Map.Bumps * Noise.Smooth(x / 75f + o, z / 75f);
        }

        /// <summary>Relevo sem estradas, já com a cidade aplainada.</summary>
        public float Natural(float x, float z)
        {
            float h = Base(x, z), city = CityBlend(x, z);
            return city > 0f ? h + (CityLevel - h) * city : h;
        }

        /// <summary>Altura do terreno fora da estrada. Perto dela o terreno afunda, porque a malha da estrada cobre o vão.</summary>
        public float TerrainHeight(float x, float z, out float lateral)
        {
            float distance, road;
            Project(x, z, out distance, out lateral, out road);
            // Dentro da cidade o chão é a malha das ruas e calçadas; o terreno fica escondido embaixo.
            float city = CityDistance(x, z);
            if (city < 3f) return CityLevel - 0.9f * (1f - Noise.SmoothStep(-6f, 3f, city)) - (city < 0f ? 0f : 0.05f);
            float d = Mathf.Abs(lateral);
            float natural = Natural(x, z)
                + Noise.SmoothStep(60f, 190f, d) * (Map.Edge + Map.Edge * 0.8333f * Noise.Smooth(x / 90f + 9f, z / 90f)) * (HasCity ? Noise.SmoothStep(10f, 160f, city) : 1f)
                + 0.35f * Noise.Smooth(x / 17f, z / 17f);
            float shoulder = road + 0.35f * Mathf.Min(1f, Map.Berm * 1.6f) + 0.3f * Noise.Smooth(x / 9f, z / 9f) * Mathf.Min(1f, Map.Berm * 1.6f) - (Map.Berm < 0.2f ? 0.25f : 0f);
            float h = shoulder + (natural - shoulder) * Noise.SmoothStep(14f, 62f, d);

            for (int i = 0; i < Extra.Length; i++)
            {
                float d2, l2, r2;
                Extra[i].Project(x, z, out d2, out l2, out r2);
                l2 = Mathf.Abs(l2);
                if (l2 > 62f) continue;
                float keep = Noise.SmoothStep(9f, 34f, d);
                h += (r2 - 0.25f - h) * (1f - Noise.SmoothStep(13f, 62f, l2)) * keep;
                h -= 1.5f * (1f - Noise.SmoothStep(7f, 11.5f, l2)) * keep;
            }
            if (Map.Lake)
            {
                float lake = LakeDistance(x, z);
                if (lake < 2f)
                {
                    h = Mathf.Max(h, LakeLevel + 0.9f * Mathf.Clamp(lake - 0.9f, 0f, 0.4f) / 0.4f);
                    h = LakeLevel - 1.6f + (h - LakeLevel + 1.6f) * Noise.SmoothStep(0.72f, 1.16f, lake);
                }
            }
            return h - 1.5f * (1f - Noise.SmoothStep(7f, 11.5f, d));
        }

        /// <summary>Distância normalizada ao centro do lago, com margem irregular: menor que 1 = dentro dele.</summary>
        public static float LakeDistance(float x, float z)
        {
            float dx = (x - LakeCenter.x) / LakeRadius.x, dz = (z - LakeCenter.y) / LakeRadius.y;
            float r = Mathf.Sqrt(dx * dx + dz * dz);
            return r * (1f + 0.13f * Noise.Smooth(x / 24f + 40f, z / 24f));
        }

        // ------------------------------------------------------------ pisos
        /// <summary>Quanto de gelo (ou lama) aparece na estrada, de 0 a 1. O shader e a física usam a mesma função.</summary>
        public float RoadPatch(float distance, float lateral)
        {
            float n = Noise.Smooth(distance / 21f + 5f, lateral / 5f + 2f) * 0.7f + Noise.Smooth(distance / 6f, lateral / 2.5f) * 0.3f;
            return Noise.SmoothStep(Map.PatchFrom, Map.PatchTo, n) * (1f - Noise.SmoothStep(4.5f, 6f, Mathf.Abs(lateral)));
        }

        /// <summary>Piso de um pedaço da estrada principal.</summary>
        public Surface ChunkSurface(int chunk)
        {
            if (!Map.Alternate) return Map.Road;
            RoadPath.Sample s = Samples[Index(chunk * ChunkSamples + ChunkSamples / 2)];
            if (CityDistance(s.Position.x, s.Position.z) < 150f) return Map.Road;
            return chunk / 6 % 2 == 1 ? Map.RoadAlt : Map.Road;
        }

        public Surface RoadSurface(float distance)
        {
            return Map.Alternate ? ChunkSurface((int)(Mathf.Repeat(distance + Start, Length) / Step) / ChunkSamples) : Map.Road;
        }

        public Surface SurfaceAt(float distance, float lateral, float x, float z)
        {
            if (Mathf.Abs(lateral) <= RoadHalfWidth + 0.6f)
            {
                Surface road = RoadSurface(distance);
                return road != Surface.Asphalt && RoadPatch(distance, lateral) > 0.5f ? Map.Patch : road;
            }
            if (HasCity && CityDistance(x, z) < 0f) return Surface.Asphalt;
            for (int i = 0; i < Extra.Length; i++)
            {
                float d, l, h;
                Extra[i].Project(x, z, out d, out l, out h);
                if (Mathf.Abs(l) < RoadHalfWidth + 0.6f) return Extra[i].Surface;
            }
            return Map.Lake && LakeDistance(x, z) < 0.93f ? Surface.Ice : Map.Ground;
        }

        /// <summary>Aderência de cada piso (multiplica a carga na roda).</summary>
        public static float Grip(Surface s)
        {
            switch (s)
            {
                case Surface.Ice: return 0.42f;
                case Surface.DeepSnow: return 0.62f;
                case Surface.Mud: return 0.60f;
                case Surface.Grass: return 0.74f;
                case Surface.Dirt: return 0.96f;
                case Surface.Gravel: return 0.98f;
                case Surface.Asphalt: return 1.22f;
                default: return 0.95f;
            }
        }

        /// <summary>Piso fofo: segura as rodas e levanta muito material.</summary>
        public static bool Soft(Surface s) { return s == Surface.DeepSnow || s == Surface.Mud; }

        /// <summary>Perfil da estrada: pista levemente abaulada e barranco na borda.</summary>
        public float RoadProfile(float lateral)
        {
            float d = Mathf.Abs(lateral);
            float crown = -0.012f * Mathf.Min(d, RoadHalfWidth);
            return crown + Map.Berm * Noise.SmoothStep(6f, 8.3f, d) - (1.98f + Map.Berm) * Noise.SmoothStep(9.1f, RoadMeshHalfWidth, d);
        }

        static Vector2 CatmullRom(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
        }
    }

    /// <summary>Estrada fora do circuito. Perto do circuito ela desce ou sobe até encontrar a pista.</summary>
    public class SideRoad : RoadPath
    {
        public readonly Surface Surface;

        public SideRoad(TrackLayout main, RoadPlan plan)
        {
            Surface = plan.Surface;
            Resample(Fillet(plan.Points, plan.Radii, false), false);
            for (int i = 0; i < Samples.Length; i++) Samples[i].Position.y = main.Natural(Samples[i].Position.x, Samples[i].Position.z);
            SmoothHeights(main.Map.RoadSmooth, 2);
            for (int i = 0; i < Samples.Length; i++)
            {
                float d, l, h;
                Vector3 p = Samples[i].Position;
                main.Project(p.x, p.z, out d, out l, out h);
                l = Mathf.Abs(l);
                p.y = h - 0.09f * (1f - Noise.SmoothStep(5f, 14f, l)) + (p.y - h) * Noise.SmoothStep(8f, 70f, l);
                float city = main.CityDistance(p.x, p.z);
                p.y = main.CityLevel + (p.y - main.CityLevel) * Noise.SmoothStep(2f, 60f, city);
                Samples[i].Position.y = p.y;
            }
            Orient();
        }
    }
}
