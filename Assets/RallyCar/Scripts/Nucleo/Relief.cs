using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Serras com cara de gastas pela água: cristas finas, encostas com ravinas e fundo de vale liso. Só contas com números,
    /// iguais em qualquer aparelho.
    /// </summary>
    public static class Relief
    {
        /// <summary>
        /// De 0 (fundo de vale) a 1 (pico). Cada camada pesa menos onde o terreno já é inclinado: é o que faz a encosta parecer
        /// cavada, em vez de só enrugada.
        /// </summary>
        public static float Eroded(float x, float z)
        {
            float sum = 0f, amp = 1f, norm = 0f, steep = 0f;
            for (int k = 0; k < 5; k++)
            {
                float fx = Mathf.Floor(x), fz = Mathf.Floor(z), u = x - fx, v = z - fz;
                int i = (int)fx, j = (int)fz;
                float a = Noise.Hash(i, j), b = Noise.Hash(i + 1, j), c = Noise.Hash(i, j + 1), d = Noise.Hash(i + 1, j + 1);
                float eu = u * u * u * (u * (u * 6f - 15f) + 10f), ev = v * v * v * (v * (v * 6f - 15f) + 10f), du = 30f * u * u * (u - 1f) * (u - 1f), dv = 30f * v * v * (v - 1f) * (v - 1f);
                float n = (a + (b - a) * eu + (c - a) * ev + (a - b - c + d) * eu * ev) * 2f - 1f, nx = 2f * du * (b - a + (a - b - c + d) * ev), nz = 2f * dv * (c - a + (a - b - c + d) * eu);
                // As duas camadas maiores têm crista; as menores são só o recorte da encosta.
                float h = k < 2 ? 1f - Mathf.Abs(n) : 0.5f + 0.5f * n;
                steep += (nx * nx + nz * nz) * amp * amp * (k < 2 ? 1f : 0.25f);
                sum += amp * h / (1f + 0.55f * steep);
                norm += amp;
                amp *= 0.46f;
                // Gira e dobra: as camadas não se alinham na grade.
                float t = 1.6f * x - 1.2f * z + 17.3f;
                z = 1.2f * x + 1.6f * z + 9.1f;
                x = t;
            }
            return Mathf.Clamp01((sum / norm - 0.16f) / 0.56f);
        }
    }

    /// <summary>
    /// Distância de qualquer ponto até a estrada mais próxima, em uma grade grossa calculada de uma vez. Diz onde o relevo pode
    /// crescer e poupa as contas exatas (RoadPath.Project) de quem está longe de tudo.
    /// </summary>
    public class RoadField
    {
        const float Cell = 24f;
        public const float Far = 9999f;
        readonly int width, height;
        readonly float originX, originZ;
        readonly float[] data;

        public RoadField(MapInfo map, RoadPath main, RoadPath[] extra)
        {
            originX = map.Center.x - map.HalfX;
            originZ = map.Center.y - map.HalfZ;
            width = Mathf.CeilToInt(map.HalfX * 2f / Cell) + 1;
            height = Mathf.CeilToInt(map.HalfZ * 2f / Cell) + 1;
            int count = width * height;
            float[] px = new float[count], pz = new float[count];
            data = new float[count];
            for (int i = 0; i < count; i++) data[i] = Far * Far;
            for (int r = -1; r < extra.Length; r++)
            {
                RoadPath path = r < 0 ? main : extra[r];
                for (int s = 0; s < path.Samples.Length; s += 3)
                {
                    Vector3 p = path.Samples[s].Position;
                    int i = Mathf.RoundToInt((p.x - originX) / Cell), j = Mathf.RoundToInt((p.z - originZ) / Cell);
                    for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) Offer(i + a, j + b, p.x, p.z, px, pz);
                }
            }
            // Duas passadas levam a estrada mais próxima de vizinho em vizinho.
            for (int j = 0; j < height; j++)
            {
                for (int i = 0; i < width; i++) { Borrow(i, j, -1, 0, px, pz); Borrow(i, j, 0, -1, px, pz); Borrow(i, j, -1, -1, px, pz); Borrow(i, j, 1, -1, px, pz); }
                for (int i = width - 1; i >= 0; i--) Borrow(i, j, 1, 0, px, pz);
            }
            for (int j = height - 1; j >= 0; j--)
            {
                for (int i = width - 1; i >= 0; i--) { Borrow(i, j, 1, 0, px, pz); Borrow(i, j, 0, 1, px, pz); Borrow(i, j, 1, 1, px, pz); Borrow(i, j, -1, 1, px, pz); }
                for (int i = 0; i < width; i++) Borrow(i, j, -1, 0, px, pz);
            }
            for (int i = 0; i < count; i++) data[i] = Mathf.Sqrt(data[i]);
        }

        void Borrow(int i, int j, int a, int b, float[] px, float[] pz)
        {
            a += i; b += j;
            if (a < 0 || b < 0 || a >= width || b >= height || data[b * width + a] >= Far * Far) return;
            Offer(i, j, px[b * width + a], pz[b * width + a], px, pz);
        }

        void Offer(int i, int j, float x, float z, float[] px, float[] pz)
        {
            if (i < 0 || j < 0 || i >= width || j >= height) return;
            float dx = originX + i * Cell - x, dz = originZ + j * Cell - z, sq = dx * dx + dz * dz;
            int k = j * width + i;
            if (sq >= data[k]) return;
            data[k] = sq; px[k] = x; pz[k] = z;
        }

        /// <summary>Metros até o meio da estrada mais próxima, com erro de poucos metros.</summary>
        public float At(float x, float z)
        {
            float fx = Mathf.Clamp((x - originX) / Cell, 0f, width - 1.001f), fz = Mathf.Clamp((z - originZ) / Cell, 0f, height - 1.001f);
            int i = (int)fx, j = (int)fz, o = j * width + i;
            fx -= i; fz -= j;
            float a = data[o] + (data[o + 1] - data[o]) * fx, b = data[o + width] + (data[o + width + 1] - data[o + width]) * fx;
            return a + (b - a) * fz;
        }
    }
}
