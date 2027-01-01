using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>O que o pneu está pisando.</summary>
    public enum Surface { PackedSnow, Ice, DeepSnow, Gravel, Dirt, Mud, Grass, Asphalt, Sand }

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

        public readonly MapInfo Map;
        public readonly float[] Checkpoints; // distâncias a partir do pórtico; o último é a própria chegada
        public readonly float LakeLevel = float.MinValue, SeaLevel = float.MinValue;
        public readonly SideRoad[] Extra;
        /// <summary>Distância até a estrada mais próxima, qualquer que seja.</summary>
        readonly RoadField field;
        public readonly float CityLevel;
        /// <summary>Regiões do mundo aberto; nulo nos outros mapas.</summary>
        public readonly Biomes Biomes;

        public TrackLayout() : this(MapInfo.All[0]) { }

        public TrackLayout(MapInfo map)
        {
            Map = map;
            Start = map.StartOffset;
            Wide = map.Wide;
            if (map.Zones != null) Biomes = new Biomes(map);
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
                // Lago longe da rodovia: a beira é o ponto mais baixo do terreno em volta.
                if (map.Explore)
                    for (int k = 0; k < 32; k++)
                    {
                        float a = k * Mathf.PI / 16f;
                        LakeLevel = Mathf.Min(LakeLevel, Natural(map.LakeCenter.x + Mathf.Sin(a) * map.LakeRadius.x * 1.4f, map.LakeCenter.y + Mathf.Cos(a) * map.LakeRadius.y * 1.4f) - 0.4f);
                    }
            }
            if (map.Sea)
            {
                SeaLevel = float.MaxValue;
                for (int i = 0; i < count; i++)
                    if (Coast(Samples[i].Position.x, Samples[i].Position.z) < 160f) SeaLevel = Mathf.Min(SeaLevel, Samples[i].Position.y - 2.2f);
            }
            ponds = map.Ponds.Length;
            Extra = new SideRoad[map.Extra.Length];
            for (int i = 0; i < Extra.Length; i++) Extra[i] = new SideRoad(this, map.Extra[i], i);
            field = new RoadField(map, this, Extra);
        }

        /// <summary>Metros até o meio da estrada mais próxima, com erro de poucos metros: barato, para quem só quer saber se está longe.</summary>
        public float RoadDistance(float x, float z) { return field.At(x, z); }
        /// <summary>A partir daqui nenhuma estrada influencia o terreno.</summary>
        public const float Wild = 215f;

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
            if (Biomes != null)
                return Massif(x, z) + Biomes.Get(Biomes.Field.Hills, x, z) * Noise.Smooth(x / Map.HillsScale + 3.7f + o, z / Map.HillsScale + 1.3f) + Biomes.Get(Biomes.Field.Bumps, x, z) * Noise.Smooth(x / 75f + o, z / 75f);
            return Map.Hills * Noise.Smooth(x / Map.HillsScale + 3.7f + o, z / Map.HillsScale + 1.3f) + Map.Bumps * Noise.Smooth(x / 75f + o, z / 75f);
        }

        /// <summary>Maciços que as estradas sobem, com o alto redondo.</summary>
        float Massif(float x, float z)
        {
            float h = 0f;
            for (int i = 0; i < Map.Massifs.Length; i++)
            {
                Vector4 m = Map.Massifs[i];
                float dx = x - m.x, dz = z - m.y, sq = dx * dx + dz * dz;
                if (sq < m.z * m.z) h += m.w * (1f - Noise.SmoothStep(0.06f, 1f, Mathf.Sqrt(sq) / m.z));
            }
            return h;
        }

        /// <summary>
        /// Serras longe das estradas: crescem aos poucos para os lados do vale por onde a estrada passa. Somem perto da cidade,
        /// do mar e dos lagos, e fecham as bordas do mapa.
        /// </summary>
        float Ranges(float x, float z, float away, float city)
        {
            float range = Biomes != null ? Biomes.Get(Biomes.Field.Range, x, z) : Map.Range;
            float rise = Noise.SmoothStep(95f, 430f, away);
            if (HasCity) rise *= Noise.SmoothStep(60f, 420f, city);
            if (rise <= 0f || range < 0.5f) return 0f;
            float rim = 1f - Noise.SmoothStep(20f, 210f, Mathf.Min(Map.HalfX - Mathf.Abs(x - Map.Center.x), Map.HalfZ - Mathf.Abs(z - Map.Center.y)));
            if (Map.Sea) { float shore = Noise.SmoothStep(70f, 420f, Coast(x, z)); rise *= shore; rim *= shore; }
            if (rise <= 0f) return 0f;
            if (Map.Lake) rise *= Noise.SmoothStep(1.5f, 3.4f, LakeDistance(x, z));
            float scale = Map.Explore ? 620f : 480f;
            return range * rise * (Relief.Eroded(x / scale + Map.Offset * 0.37f, z / scale + 5.3f) + 0.45f * rim);
        }

        /// <summary>Distância até a linha da água: positiva em terra, negativa no mar.</summary>
        public float Coast(float x, float z)
        {
            return Map.Sea ? x - Map.CoastLine - 20f * Noise.Smooth(z / 150f + Map.Offset, 3f) - 6f * Noise.Smooth(z / 42f, 9f) : 9999f;
        }

        /// <summary>Nível da água em um ponto; float.MinValue onde não há água funda.</summary>
        public float WaterLevel(float x, float z)
        {
            if (Map.Sea && Coast(x, z) < 0f) return SeaLevel;
            return Map.Lake && Map.Water && LakeDistance(x, z) < 1f ? LakeLevel : float.MinValue;
        }

        /// <summary>Platôs com degraus, como as mesas de um deserto.</summary>
        float Mesa(float x, float z)
        {
            float tall = Biomes != null ? Biomes.Get(Biomes.Field.Mesa, x, z) : Map.Mesa;
            if (tall < 0.05f) return 0f;
            float o = Map.Offset, n = 0.68f * Noise.Smooth(x / 88f + o, z / 88f) + 0.24f * Noise.Smooth(x / 34f, z / 34f + o) + 0.08f * Noise.Smooth(x / 13f, z / 13f);
            return tall * (Noise.SmoothStep(-0.10f, 0.03f, n) + 0.8f * Noise.SmoothStep(0.17f, 0.28f, n) + 0.7f * Noise.SmoothStep(0.40f, 0.50f, n));
        }

        /// <summary>Quanto do segundo chão aparece, de 0 a 1.</summary>
        /// <param name="steep">Inclinação: 1 - normal.y.</param>
        public float GroundBlend(float x, float z, float steep)
        {
            if (Biomes != null)
            {
                // Soma do que cada região faria aqui.
                float slope = Biomes.Get(Biomes.Field.Slope, x, z), patches = Biomes.Get(Biomes.Field.Patches, x, z), town = Biomes.Get(Biomes.Field.Town, x, z), all = 0f;
                if (slope > 0.01f) all += slope * Noise.SmoothStep(0.05f, 0.20f, steep + 0.05f * Noise.Smooth(x / 11f, z / 11f));
                if (patches > 0.01f) all += patches * Noise.SmoothStep(-0.12f, 0.45f, 0.7f * Noise.Smooth(x / 34f + 5f, z / 34f) + 0.4f * Noise.Smooth(x / 9f, z / 9f));
                if (town > 0.01f) all += town * (1f - Noise.SmoothStep(2f, 16f, CityDistance(x, z)));
                float shore = Coast(x, z);
                return shore < 80f ? Mathf.Max(all, 1f - Noise.SmoothStep(34f, 62f, shore + 7f * Noise.Smooth(x / 14f, z / 14f))) : all;
            }
            switch (Map.Blend)
            {
                case Blend.Shore: return 1f - Noise.SmoothStep(34f, 62f, Coast(x, z) + 7f * Noise.Smooth(x / 14f, z / 14f));
                case Blend.Slope: return Noise.SmoothStep(0.05f, 0.20f, steep + 0.05f * Noise.Smooth(x / 11f, z / 11f));
                case Blend.Patches: return Noise.SmoothStep(-0.12f, 0.45f, 0.7f * Noise.Smooth(x / 34f + 5f, z / 34f) + 0.4f * Noise.Smooth(x / 9f, z / 9f));
                case Blend.Town: return 1f - Noise.SmoothStep(2f, 16f, CityDistance(x, z));
                default: return 0f;
            }
        }

        /// <summary>Relevo sem estradas, já com a cidade aplainada.</summary>
        public float Natural(float x, float z)
        {
            float h = Base(x, z), city = CityBlend(x, z);
            if (city > 0f) h += (CityLevel - h) * city;
            // Em volta dos outros lagos o terreno desce até a margem, que fica no nível do primeiro.
            if (ponds > 0) h += (LakeLevel + 2.2f + 0.10f * (h - LakeLevel) - h) * (1f - Noise.SmoothStep(1.5f, 3.6f, PondDistance(x, z)));
            return h;
        }

        // Só valem depois que o nível do lago foi decidido.
        int ponds;

        /// <summary>Metros até a estrada extra mais próxima, contando só até 40.</summary>
        float Aside(float x, float z)
        {
            float best = 40f, d, l, h;
            for (int i = 0; i < Extra.Length; i++)
            {
                if (!Extra[i].Near(x, z, best)) continue;
                Extra[i].Project(x, z, out d, out l, out h);
                best = Mathf.Min(best, Mathf.Abs(l));
            }
            return best;
        }

        /// <summary>Altura do terreno fora da estrada. Perto dela o terreno afunda, porque a malha da estrada cobre o vão.</summary>
        public float TerrainHeight(float x, float z, out float lateral)
        {
            float distance, road = 0f, away = field.At(x, z);
            // Longe de tudo nenhuma estrada entra na conta: é a maior parte do mapa.
            bool wild = away > Wild;
            if (wild) lateral = RoadField.Far; else Project(x, z, out distance, out lateral, out road);
            // Dentro da cidade o chão é a malha das ruas e calçadas; o terreno fica escondido embaixo.
            float city = CityDistance(x, z);
            if (city < 3f) return CityLevel - 0.9f * (1f - Noise.SmoothStep(-6f, 3f, city)) - (city < 0f ? 0f : 0.05f);
            float d = Mathf.Abs(lateral), edge = Biomes != null ? Biomes.Get(Biomes.Field.Edge, x, z) : Map.Edge, verge = Biomes != null ? Biomes.Get(Biomes.Field.Verge, x, z) : Map.Verge;
            float natural = Natural(x, z)
                + Noise.SmoothStep(60f, 190f, Mathf.Min(d, away)) * (edge + edge * 0.8333f * Noise.Smooth(x / 90f + 9f, z / 90f)) * (HasCity ? Noise.SmoothStep(10f, 160f, city) : 1f)
                + 0.35f * Noise.Smooth(x / 17f, z / 17f) + (Map.Mesa > 0f || Biomes != null ? Mesa(x, z) * Noise.SmoothStep(15f, 32f, d) * (wild ? 1f : Noise.SmoothStep(15f, 40f, Aside(x, z))) : 0f)
                + Ranges(x, z, away, city);
            float shoulder = road + 0.35f * Mathf.Min(1f, Map.Berm * 1.6f) + 0.3f * Noise.Smooth(x / 9f, z / 9f) * Mathf.Min(1f, Map.Berm * 1.6f) - (Map.Explore ? 0.10f : Map.Berm < 0.2f ? 0.25f : 0f);
            float h = shoulder + (natural - shoulder) * Noise.SmoothStep(14f, verge, d);

            float sink = 0f, free = 1f;
            for (int i = 0; i < Extra.Length && !wild; i++)
            {
                float d2, l2, r2;
                if (!Extra[i].Near(x, z, 62f)) continue;
                Extra[i].Project(x, z, out d2, out l2, out r2);
                l2 = Mathf.Abs(l2);
                if (l2 > 62f) continue;
                float keep = Noise.SmoothStep(9f, 24f, d) * free;
                h += (r2 - 0.25f - h) * (1f - Noise.SmoothStep(13f, 62f, l2)) * keep;
                // Quem veio antes manda no cruzamento, e o chão afunda embaixo de todas.
                free *= Noise.SmoothStep(9f, 24f, l2);
                sink = Mathf.Max(sink, 1f - Noise.SmoothStep(7f, 11.5f, l2));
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
            if (Map.Sea)
            {
                float coast = Coast(x, z);
                if (coast < 60f)
                {
                    // Praia: sobe devagar em terra e afunda no mar.
                    float beach = SeaLevel + (coast > 0f ? coast * 0.055f : Mathf.Max(-7f, coast * 0.11f)) + 0.12f * Noise.Smooth(x / 8f, z / 8f);
                    h += (beach - h) * (1f - Noise.SmoothStep(16f, 60f, coast)) * Noise.SmoothStep(10f, 30f, d);
                }
            }
            return h - 1.5f * Mathf.Max(sink, 1f - Noise.SmoothStep(7f, 11.5f, d));
        }

        /// <summary>Distância normalizada ao centro do lago, com margem irregular: menor que 1 = dentro dele.</summary>
        public float LakeDistance(float x, float z)
        {
            float dx = (x - Map.LakeCenter.x) / Map.LakeRadius.x, dz = (z - Map.LakeCenter.y) / Map.LakeRadius.y;
            float r = Mathf.Sqrt(dx * dx + dz * dz);
            if (ponds > 0) r = Mathf.Min(r, PondDistance(x, z));
            return r * (1f + 0.13f * Noise.Smooth(x / 24f + 40f, z / 24f));
        }

        /// <summary>O mesmo para os outros lagos, sem o recorte miúdo da margem.</summary>
        float PondDistance(float x, float z)
        {
            float best = 9999f;
            for (int i = 0; i < ponds; i++)
            {
                Vector4 p = Map.Ponds[i];
                float dx = (x - p.x) / p.z, dz = (z - p.y) / p.w;
                best = Mathf.Min(best, dx * dx + dz * dz);
            }
            return Mathf.Sqrt(best);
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
                if (!Extra[i].Near(x, z, RoadHalfWidth + 1f)) continue;
                Extra[i].Project(x, z, out d, out l, out h);
                if (Mathf.Abs(l) < RoadHalfWidth + 0.6f) return Extra[i].Surface;
            }
            if (Map.Sea && Coast(x, z) < 48f) return Surface.Sand;
            return Map.Lake && LakeDistance(x, z) < 0.93f ? Map.Water ? Surface.Mud : Surface.Ice : Biomes != null ? Biomes.Sheets[Biomes.At(x, z)].Ground : Map.Ground;
        }

        /// <summary>Aderência de cada piso (multiplica a carga na roda).</summary>
        public static float Grip(Surface s) { return Dry(s) * (1f - Rain * (s == Surface.Asphalt ? 0.17f : s == Surface.Dirt || s == Surface.Grass ? 0.13f : s == Surface.Sand ? -0.04f : 0.07f)); }

        /// <summary>Quanto a chuva molhou o chão, de 0 a 1.</summary>
        public static float Rain;

        static float Dry(Surface s)
        {
            switch (s)
            {
                case Surface.Ice: return 0.42f;
                case Surface.DeepSnow: return 0.62f;
                case Surface.Mud: return 0.60f;
                case Surface.Sand: return 0.70f;
                case Surface.Grass: return 0.74f;
                case Surface.Dirt: return 0.96f;
                case Surface.Gravel: return 0.98f;
                case Surface.Asphalt: return 1.22f;
                default: return 0.95f;
            }
        }

        /// <summary>Piso fofo: segura as rodas e levanta muito material.</summary>
        public static bool Soft(Surface s) { return s == Surface.DeepSnow || s == Surface.Mud || s == Surface.Sand; }

        /// <summary>Perfil da estrada: pista levemente abaulada e barranco na borda.</summary>
        public float RoadProfile(float lateral)
        {
            float d = Mathf.Abs(lateral);
            float crown = -0.012f * Mathf.Min(d, RoadHalfWidth);
            return crown + Map.Berm * Noise.SmoothStep(6f, 8.3f, d) - (1.98f + Map.Berm) * Noise.SmoothStep(9.1f, RoadMeshHalfWidth, d);
        }

        /// <summary>
        /// Quanto do barranco da beira fica em um ponto de uma estrada: some onde outra estrada chega, senão a entrada teria um muro
        /// de neve ou terra no meio.
        /// </summary>
        public float Bank(RoadPath path, float x, float z)
        {
            float keep = 1f, d, l, h;
            if (path != this && Near(x, z, 20f)) { Project(x, z, out d, out l, out h); keep = Noise.SmoothStep(10f, 18f, Mathf.Abs(l)); }
            for (int i = 0; i < Extra.Length && keep > 0f; i++)
            {
                if (Extra[i] == path || !Extra[i].Near(x, z, 16f)) continue;
                Extra[i].Project(x, z, out d, out l, out h);
                keep = Mathf.Min(keep, Noise.SmoothStep(7.5f, 15f, Mathf.Abs(l)));
            }
            return keep;
        }

        /// <summary>
        /// Altura de uma estrada extra em um ponto qualquer da largura dela. Cada estrada é plana de lado a lado, e a que ela encontra
        /// pode estar em ladeira: sem este ajuste uma beira sairia por cima do asfalto da outra, em degrau. Perto do eixo vale só a
        /// altura da estrada que manda (a principal, e depois as que vieram antes); daí para fora volta aos poucos a da própria extra.
        /// </summary>
        public float Fit(RoadPath path, float x, float z, float y)
        {
            float d, l, h;
            if (path == this) return y;
            for (int i = 0; i < Extra.Length && Extra[i] != path; i++)
            {
                if (!Extra[i].Near(x, z, 24f)) continue;
                Extra[i].Project(x, z, out d, out l, out h);
                l = Mathf.Abs(l);
                if (l < 24f) y += (Fit(Extra[i], x, z, h) - 0.012f * Mathf.Min(l, RoadHalfWidth) - 0.05f - y) * (1f - Noise.SmoothStep(8f, 24f, l));
            }
            if (!Near(x, z, 24f)) return y;
            Project(x, z, out d, out l, out h);
            l = Mathf.Abs(l);
            return l < 24f ? y + (h - 0.012f * Mathf.Min(l, RoadHalfWidth) - 0.09f - y) * (1f - Noise.SmoothStep(9f, 24f, l)) : y;
        }

        /// <summary>Altura da superfície de uma estrada em um ponto dela: a malha e quem pergunta pela altura do chão usam a mesma conta.</summary>
        /// <param name="road">Altura do eixo da estrada ali.</param>
        /// <param name="lump">Irregularidade do barranco, só na malha.</param>
        public float RoadSurface(RoadPath path, float x, float z, float lateral, float road, float lump = 0f)
        {
            float rise = RoadProfile(lateral) + lump, d = Mathf.Abs(lateral);
            if (Extra.Length == 0) return road + rise;
            if (d > 6f)
            {
                float keep = Bank(path, x, z), flat = -0.012f * RoadHalfWidth;
                // A beira desce um pouco até encontrar a outra estrada, que fica alguns centímetros abaixo.
                if (keep < 1f) rise = Mathf.Min(rise, flat - 0.09f * (1f - keep) * Noise.SmoothStep(6f, 9f, d) + Mathf.Max(0f, rise - flat) * keep);
            }
            return Fit(path, x, z, road) + rise;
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
        /// <summary>Ficha que empresta as cores da pista; nula = as do próprio mapa.</summary>
        public readonly MapInfo Look;

        /// <param name="before">Quantas estradas extras já estão prontas: esta se encaixa na altura delas nos cruzamentos.</param>
        public SideRoad(TrackLayout main, RoadPlan plan, int before)
        {
            Surface = plan.Surface;
            Look = plan.Look == null ? null : MapInfo.Of(plan.Look);
            Vector2[] points = plan.Points;
            if (plan.Snap)
            {
                points = (Vector2[])points.Clone();
                points[0] = Meet(main, points[0], before);
                points[points.Length - 1] = Meet(main, points[points.Length - 1], before);
            }
            Resample(Fillet(points, plan.Radii, false), false);
            for (int i = 0; i < Samples.Length; i++) Samples[i].Position.y = main.Natural(Samples[i].Position.x, Samples[i].Position.z);
            SmoothHeights(main.Map.RoadSmooth, 2);
            // Nas estradas novas o encontro de alturas é mais comprido: ladeira suave em vez de degrau.
            float meet = plan.Snap ? 130f : 70f, join = plan.Snap ? 120f : 45f;
            for (int i = 0; i < Samples.Length; i++)
            {
                float d, l, h;
                Vector3 p = Samples[i].Position;
                main.Project(p.x, p.z, out d, out l, out h);
                l = Mathf.Abs(l);
                float own = plan.Snap ? Noise.SmoothStep(8f, 45f, l) : 1f; // colada na principal, só ela manda
                p.y = h - 0.09f * (1f - Noise.SmoothStep(5f, 14f, l)) + (p.y - h) * Noise.SmoothStep(8f, meet, l);
                float city = main.CityDistance(p.x, p.z);
                p.y = main.CityLevel + (p.y - main.CityLevel) * Noise.SmoothStep(2f, 60f, city);
                for (int k = 0; k < before; k++)
                {
                    if (!main.Extra[k].Near(p.x, p.z, join)) continue;
                    main.Extra[k].Project(p.x, p.z, out d, out l, out h);
                    l = Mathf.Abs(l);
                    if (l < join) p.y += (h - 0.05f * (1f - Noise.SmoothStep(5f, 14f, l)) - p.y) * (1f - Noise.SmoothStep(7f, join, l)) * own;
                }
                if (main.Biomes != null && main.Map.Lake && main.LakeDistance(p.x, p.z) < 2.2f) p.y = Mathf.Max(p.y, main.LakeLevel + 1.5f);
                Samples[i].Position.y = p.y;
            }
            if (plan.Snap || main.Map.Explore) Level(plan.Surface == Surface.Asphalt ? 0.11f : 0.15f);
            Orient();
        }

        /// <summary>
        /// Limita a rampa, a partir das pontas, que não saem do lugar; depois arredonda as quebras. O terreno acompanha a estrada,
        /// então o que era um degrau vira um corte ou um aterro comprido.
        /// </summary>
        void Level(float grade)
        {
            int n = Samples.Length, fix = Mathf.Min(8, n / 4);
            float most = grade * Step;
            float[] h = new float[n];
            for (int i = fix; i < n - fix; i++) Samples[i].Position.y = Mathf.Clamp(Samples[i].Position.y, Samples[i - 1].Position.y - most, Samples[i - 1].Position.y + most);
            for (int i = n - 1 - fix; i >= fix; i--) Samples[i].Position.y = Mathf.Clamp(Samples[i].Position.y, Samples[i + 1].Position.y - most, Samples[i + 1].Position.y + most);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < n; i++)
                {
                    int reach = Mathf.Clamp(Mathf.Min(i, n - 1 - i) - 5, 0, 14);
                    float sum = 0f;
                    for (int k = -reach; k <= reach; k++) sum += Samples[i + k].Position.y;
                    h[i] = sum / (reach * 2 + 1);
                }
                for (int i = 0; i < n; i++) Samples[i].Position.y = h[i];
            }
        }

        /// <summary>Ponto de outra estrada que fica perto da ponta desta; longe de todas, ela termina onde foi pedido.</summary>
        static Vector2 Meet(TrackLayout main, Vector2 p, int before)
        {
            float best = 45f, d, l, h;
            Vector2 at = p;
            for (int k = -1; k < before; k++)
            {
                RoadPath path = k < 0 ? (RoadPath)main : main.Extra[k];
                if (!path.Near(p.x, p.y, best)) continue;
                path.Project(p.x, p.y, out d, out l, out h);
                if (Mathf.Abs(l) >= best) continue;
                best = Mathf.Abs(l);
                Vector3 q = path.At(d).Position;
                at = new Vector2(q.x, q.z);
            }
            return at;
        }
    }
}
