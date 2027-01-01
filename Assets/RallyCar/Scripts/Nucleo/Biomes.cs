using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Regiões do mundo aberto. Cada uma pega emprestada a ficha de outro mapa (cores, relevo, vegetação e clima), e as
    /// fronteiras se misturam em cerca de 200 m. Os números ficam em uma grade; o shader do chão lê as cores em uma textura.
    /// </summary>
    public class Biomes
    {
        public class Zone
        {
            public string Key;
            public Vector2 At;
            /// <summary>Metros descontados da distância: puxa a fronteira para longe do centro.</summary>
            public float Pull;
        }

        public enum Field { Hills, Bumps, Edge, Mesa, Verge, Slope, Patches, Snow, Strata, Town, Range }
        const int Fields = 11;
        const float Cell = 26f, Soft = 56f;
        /// <summary>Quadros da textura de cores: chão A, chão B, segundo chão A e segundo chão B.</summary>
        public const int Frames = 4;

        /// <summary>Fichas usadas, sem repetição: a ordem é o número da região.</summary>
        public readonly MapInfo[] Sheets;
        public readonly int Width, Height;
        readonly Zone[] zones;
        readonly int[] sheetOf;
        readonly float originX, originZ;
        readonly float[] data, weights, mix;

        public Biomes(MapInfo map)
        {
            zones = map.Zones;
            List<MapInfo> sheets = new List<MapInfo>();
            sheetOf = new int[zones.Length];
            for (int i = 0; i < zones.Length; i++)
            {
                MapInfo s = MapInfo.Of(zones[i].Key);
                if (!sheets.Contains(s)) sheets.Add(s);
                sheetOf[i] = sheets.IndexOf(s);
            }
            Sheets = sheets.ToArray();
            weights = new float[Sheets.Length];
            originX = map.Center.x - map.HalfX;
            originZ = map.Center.y - map.HalfZ;
            Width = Mathf.CeilToInt(map.HalfX * 2f / Cell) + 1;
            Height = Mathf.CeilToInt(map.HalfZ * 2f / Cell) + 1;
            data = new float[Width * Height * Fields];
            mix = new float[Width * Height * Sheets.Length];
            for (int j = 0; j < Height; j++)
                for (int i = 0; i < Width; i++)
                {
                    Weigh(originX + i * Cell, originZ + j * Cell, weights);
                    int o = (j * Width + i) * Fields;
                    for (int k = 0; k < Sheets.Length; k++)
                    {
                        MapInfo s = Sheets[k];
                        float w = mix[(j * Width + i) * Sheets.Length + k] = weights[k];
                        data[o] += w * s.Hills; data[o + 1] += w * s.Bumps; data[o + 2] += w * s.Edge; data[o + 3] += w * s.Mesa; data[o + 4] += w * s.Verge;
                        data[o + 5] += s.Blend == Blend.Slope ? w : 0f; data[o + 6] += s.Blend == Blend.Patches ? w : 0f;
                        data[o + 7] += w * s.Snow; data[o + 8] += w * s.Strata; data[o + 9] += s.Blend == Blend.Town ? w : 0f; data[o + 10] += w * s.Range;
                    }
                }
        }

        /// <summary>Quanto de cada ficha existe em um ponto; a soma é 1.</summary>
        public void Weigh(float x, float z, float[] into)
        {
            // Fronteira ondulada, para não parecer riscada com régua.
            float wx = x + 70f * Noise.Smooth(x / 230f + 3f, z / 230f) + 18f * Noise.Smooth(x / 60f, z / 60f + 9f), wz = z + 70f * Noise.Smooth(x / 230f, z / 230f + 40f) + 18f * Noise.Smooth(x / 60f + 20f, z / 60f);
            float best = float.MaxValue, sum = 0f;
            for (int i = 0; i < zones.Length; i++) best = Mathf.Min(best, Reach(i, wx, wz));
            for (int k = 0; k < into.Length; k++) into[k] = 0f;
            for (int i = 0; i < zones.Length; i++)
            {
                float over = (Reach(i, wx, wz) - best) / Soft;
                if (over > 7f) continue;
                float w = Mathf.Exp(-over);
                into[sheetOf[i]] += w;
                sum += w;
            }
            for (int k = 0; k < into.Length; k++) into[k] /= sum;
        }

        float Reach(int i, float x, float z)
        {
            float dx = x - zones[i].At.x, dz = z - zones[i].At.y;
            return Mathf.Sqrt(dx * dx + dz * dz) - zones[i].Pull;
        }

        /// <summary>Região que manda em um ponto.</summary>
        public int At(float x, float z)
        {
            int o = Near(x, z), best = 0;
            for (int k = 1; k < Sheets.Length; k++) if (mix[o + k] > mix[o + best]) best = k;
            return best;
        }

        /// <summary>Região sorteada pelo peso de cada uma: na fronteira as árvores dos dois lados se misturam.</summary>
        public int Pick(float x, float z, float luck)
        {
            int o = Near(x, z);
            for (int k = 0; k < Sheets.Length; k++) { luck -= mix[o + k]; if (luck < 0f) return k; }
            return At(x, z);
        }

        /// <summary>Ponto da grade mais perto; um ruído miúdo desfaz os degraus dela.</summary>
        int Near(float x, float z)
        {
            x += 15f * Noise.Smooth(x / 19f, z / 19f); z += 15f * Noise.Smooth(x / 21f + 7f, z / 21f);
            int i = Mathf.Clamp((int)((x - originX) / Cell + 0.5f), 0, Width - 1), j = Mathf.Clamp((int)((z - originZ) / Cell + 0.5f), 0, Height - 1);
            return (j * Width + i) * Sheets.Length;
        }

        public float Get(Field f, float x, float z)
        {
            float fx = Mathf.Clamp((x - originX) / Cell, 0f, Width - 1.001f), fz = Mathf.Clamp((z - originZ) / Cell, 0f, Height - 1.001f);
            int i = (int)fx, j = (int)fz, o = (j * Width + i) * Fields + (int)f, up = o + Width * Fields;
            fx -= i; fz -= j;
            float a = data[o] + (data[o + Fields] - data[o]) * fx, b = data[up] + (data[up + Fields] - data[up]) * fx;
            return a + (b - a) * fz;
        }

        /// <summary>Quatro quadros lado a lado, em sRGB. O alfa leva a neve (quadro 0) e as camadas de rocha (quadro 1).</summary>
        public byte[] Paint()
        {
            byte[] map = new byte[Width * Frames * Height * 4];
            for (int j = 0; j < Height; j++)
                for (int i = 0; i < Width; i++)
                {
                    for (int f = 0; f < Frames; f++)
                    {
                        Color c = new Color(0f, 0f, 0f, 0f);
                        for (int k = 0; k < Sheets.Length; k++)
                        {
                            MapInfo s = Sheets[k];
                            Color a = f == 0 ? s.LooseA : f == 1 ? s.LooseB : f == 2 ? s.BlendA : s.BlendB;
                            float w = mix[(j * Width + i) * Sheets.Length + k];
                            c.r += a.r * w; c.g += a.g * w; c.b += a.b * w;
                            c.a += w * (f == 0 ? s.Snow : f == 1 ? s.Strata : 1f);
                        }
                        int o = (j * Width * Frames + f * Width + i) * 4;
                        map[o] = (byte)(255f * Mathf.Clamp01(c.r)); map[o + 1] = (byte)(255f * Mathf.Clamp01(c.g)); map[o + 2] = (byte)(255f * Mathf.Clamp01(c.b)); map[o + 3] = (byte)(255f * Mathf.Clamp01(c.a));
                    }
                }
            return map;
        }

        /// <summary>Medidas para o shader: canto e 1 / tamanho da grade, contando do centro do primeiro ponto.</summary>
        public Vector4 Area { get { return new Vector4(originX - Cell * 0.5f, originZ - Cell * 0.5f, 1f / (Width * Cell), 1f / (Height * Cell)); } }
    }
}
