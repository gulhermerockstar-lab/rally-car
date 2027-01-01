using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// O que nasce em cada palmo de chão entre a pista e o horizonte: capim baixo, moitas pequenas e, nos barrancos, pedras soltas.
    /// A resposta depende só do lugar, então todo mundo vê o mesmo mato. Quem desenha é Meadow, em volta da câmera.
    /// </summary>
    public static class Undergrowth
    {
        /// <summary>Lado do quadrado que recebe no máximo uma planta ou pedra.</summary>
        public const float Step = 2.9f;
        /// <summary>Modelos: dois capins, uma moita e duas pedras.</summary>
        public const int Kinds = 5, Bush = 2, Stone = 3;

        public struct Plant
        {
            public Vector3 Position, Normal;
            public float Yaw, Size;
            public int Kind, Region;
        }

        public static MeshBuilder Model(MapInfo sheet, int kind)
        {
            if (kind < Bush) return Vegetation.Meadow(kind + 1, sheet.GrassLeaf);
            if (kind == Bush) return Vegetation.Shrub(5, 2, sheet.ShrubLeaf);
            MeshBuilder m = Vegetation.Rock(kind, true);
            for (int i = 0; i < m.Colors.Count; i++) { Color c = m.Colors[i]; m.Colors[i] = new Color(Mathf.Min(1f, c.r * sheet.Stone.r), Mathf.Min(1f, c.g * sheet.Stone.g), Mathf.Min(1f, c.b * sheet.Stone.b), c.a); }
            return m;
        }

        /// <summary>Falso quando o quadrado (i, j) fica vazio.</summary>
        public static bool At(WorldTiles world, int i, int j, out Plant plant)
        {
            plant = new Plant();
            TrackLayout track = world.Track;
            float x = (i + Noise.Hash(i, j + 7001)) * Step, z = (j + Noise.Hash(i + 7001, j)) * Step;
            if (!world.Inside(x, z, 14f) || track.HasCity && track.CityDistance(x, z) < 3f) return false;
            float coast = track.Coast(x, z);
            if (coast < 8f || world.Map.Lake && track.LakeDistance(x, z) < 1.1f) return false;
            float distance, lateral, road;
            track.Project(x, z, out distance, out lateral, out road);
            float side = Mathf.Min(Mathf.Abs(lateral), world.ExtraDistance(x, z));
            if (side < 7.9f) return false;
            // Em cima da beirada da estrada vale a altura dela; longe, só a do terreno, que é bem mais barata.
            bool verge = side < 12.5f;
            float d = verge ? 0.5f : 1.5f;
            float y = Level(world, x, z, verge), gx = (Level(world, x + d, z, verge) - Level(world, x - d, z, verge)) / (2f * d), gz = (Level(world, x, z + d, verge) - Level(world, x, z - d, verge)) / (2f * d);
            Vector3 n = new Vector3(-gx, 1f, -gz).normalized;
            float steep = 1f - n.y, luck = Noise.Hash(i + 31, j + 9001), size = Noise.Hash(i + 57, j + 9007);
            if (steep > 0.5f) return false;
            plant.Region = world.RegionAt(x, z);
            MapInfo sheet = world.Flora[plant.Region];
            plant.Position = new Vector3(x, y, z);
            plant.Normal = n;
            plant.Yaw = Noise.Hash(i, j + 9011) * 6.28f;

            // Barranco: a terra escorre e as pedras aparecem. No plano, uma ou outra.
            float stones = steep > 0.15f ? 0.34f : steep > 0.06f ? 0.10f : 0.022f;
            if (luck < stones * (0.5f + 1.6f * sheet.RockChance) && (!verge || side > 9f))
            {
                plant.Kind = Stone + (size > 0.5f ? 1 : 0);
                plant.Size = 0.10f + (steep > 0.15f ? 0.42f : 0.20f) * size * size;
                if (side < 13f) plant.Size *= 0.5f; // perto da pista só pedrisco: nada que pareça que vai bater
                plant.Position.y -= plant.Size * 0.25f;
                return true;
            }
            if (steep > 0.20f || coast < 44f || !world.Free(x, z, 0.6f) || world.NearHouse(x, z)) return false;
            float bare = track.GroundBlend(x, z, steep);
            if (bare > 0.6f && sheet.Blend != Blend.Patches) return false;
            luck = Noise.Hash(i + 91, j + 9029);
            // Ilhas de mato: fechado aqui, ralo ali, e mais alto na beira da estrada, onde ninguém corta.
            float clump = 0.5f + 0.5f * Noise.Smooth(x / 13f + 3f, z / 13f), thick = (0.30f + 0.75f * clump) * (1f - 0.65f * bare) * (1f - 2.6f * steep);
            if (luck < 0.035f * sheet.Shrubs && side > 11f)
            {
                plant.Kind = Bush;
                plant.Size = 0.45f + 0.5f * size;
                plant.Position.y -= 0.05f;
                return true;
            }
            if (luck > thick * sheet.Grass) return false;
            plant.Kind = size > 0.5f ? 1 : 0;
            plant.Size = (verge ? 0.55f : 0.85f) + 0.45f * clump * Noise.Hash(i + 13, j + 9041);
            return true;
        }

        static float Level(WorldTiles world, float x, float z, bool verge) { return verge ? world.GroundHeight(x, z) : world.MeshHeight(x, z); }

        /// <summary>Gira o "para cima" até a normal do chão, para o canteiro acompanhar a ladeira.</summary>
        public static Quaternion Lay(Vector3 n, float yaw)
        {
            // Mesma conta de Quaternion.FromToRotation(up, n), que não existe fora da Unity.
            Quaternion tilt = new Quaternion(n.z, 0f, -n.x, 1f + n.y);
            float k = 1f / Mathf.Sqrt(tilt.x * tilt.x + tilt.z * tilt.z + tilt.w * tilt.w), s = Mathf.Sin(yaw * 0.5f), c = Mathf.Cos(yaw * 0.5f);
            return new Quaternion(tilt.x * k, 0f, tilt.z * k, tilt.w * k) * new Quaternion(0f, s, 0f, c);
        }
    }
}
