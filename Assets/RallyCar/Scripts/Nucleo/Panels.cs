using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Peças da carroceria que se soltam numa batida: retrovisores, lâmina do para-choque da frente, difusor de trás e asa.
    /// Elas já são cascas separadas dentro da malha do carro; aqui só se descobre quais pontos são de cada uma, pelo lugar e pelo tamanho.
    /// </summary>
    public static class Panels
    {
        public const int MirrorLeft = 0, MirrorRight = 1, Splitter = 2, Diffuser = 3, Wing = 4, Count = 5;

        /// <summary>Quanto a batida precisa mudar a velocidade do carro para arrancar a peça (m/s).</summary>
        public static float Strength(int part) { return part < 2 ? 3.5f : part == Wing ? 9f : 7f; }

        static int Root(int[] up, int i) { while (up[i] != i) { up[i] = up[up[i]]; i = up[i]; } return i; }

        /// <summary>Peça de cada ponto da malha, ou -1 para o que nunca sai.</summary>
        public static sbyte[] Map(IList<Vector3> points, IList<int> faces, CarSpec spec)
        {
            int n = points.Count;
            sbyte[] map = new sbyte[n];
            for (int i = 0; i < n; i++) map[i] = -1;
            if (spec.Open) return map;
            if (spec.Model != null)
            {
                // No modelo pronto só os retrovisores saem, e eles são emendados na porta: vale o lugar de cada ponto.
                float belt = spec.Cabin[6] + spec.Lift, edge = spec.Cabin[2] + 0.05f, middle = spec.Cabin[0] - 0.60f;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = points[i];
                    if (Mathf.Abs(p.x) > edge && p.y > belt && p.y < belt + 0.18f && Mathf.Abs(p.z - middle) < 0.22f) map[i] = (sbyte)(p.x < 0f ? MirrorLeft : MirrorRight);
                }
                return map;
            }
            int[] up = new int[n];
            Dictionary<long, int> same = new Dictionary<long, int>(n);
            for (int i = 0; i < n; i++)
            {
                up[i] = i;
                Vector3 p = points[i];
                // Posição arredondada a 2 mm: pontos repetidos nas quinas viram um só.
                long key = ((long)Mathf.RoundToInt(p.x * 500f) + 4096) << 40 | ((long)Mathf.RoundToInt(p.y * 500f) + 4096) << 20 | (long)(Mathf.RoundToInt(p.z * 500f) + 4096);
                int j;
                if (same.TryGetValue(key, out j)) up[i] = j; else same[key] = i;
            }
            for (int f = 0; f + 2 < faces.Count; f += 3)
            {
                int a = Root(up, faces[f]);
                up[Root(up, faces[f + 1])] = a;
                up[Root(up, faces[f + 2])] = a;
            }
            Vector3[] low = new Vector3[n], high = new Vector3[n];
            bool[] seen = new bool[n];
            for (int i = 0; i < n; i++)
            {
                int r = Root(up, i);
                if (!seen[r]) { seen[r] = true; low[r] = high[r] = points[i]; }
                else { low[r] = Vector3.Min(low[r], points[i]); high[r] = Vector3.Max(high[r], points[i]); }
            }
            sbyte[] role = new sbyte[n];
            for (int i = 0; i < n; i++) role[i] = seen[i] ? Role(low[i], high[i], spec) : (sbyte)-1;
            for (int i = 0; i < n; i++) map[i] = role[Root(up, i)];
            return map;
        }

        static sbyte Role(Vector3 low, Vector3 high, CarSpec s)
        {
            Vector3 size = high - low, at = (low + high) * 0.5f;
            float nose = s.Keys[s.Keys.Length - 1][0], tail = s.Keys[0][0], belt = s.Cabin[6] + s.Lift;
            // A carroceria, a cabine e os para-lamas são grandes demais para sair.
            if (size.x > 2.1f || size.y > 0.75f || size.z > 0.75f) return -1;
            if (Mathf.Abs(at.x) > s.Cabin[2] + 0.02f && at.y > belt - 0.03f && at.y < belt + 0.16f && size.x < 0.32f && size.z < 0.32f && Mathf.Abs(at.z - (s.Cabin[3] + s.Cabin[0]) * 0.5f) < 0.75f) return (sbyte)(at.x < 0f ? MirrorLeft : MirrorRight);
            if (size.x > 0.8f && size.y < 0.16f && at.z > nose - 0.45f && at.y < s.Keys[s.Keys.Length - 1][1] + s.Lift + 0.10f) return Splitter;
            if (at.z < tail + 0.35f && high.y < s.Keys[0][1] + s.Lift + 0.03f && size.y < 0.2f) return Diffuser;
            // Luz de freio, limpador e placa ficam no meio e são estreitos: não são asa.
            if ((Mathf.Abs(at.x) > 0.16f || size.x > 0.4f) && at.z < s.RearAxle + 0.25f && at.z < s.Cabin[4] + 0.35f && high.y > belt + 0.10f && at.y > belt + 0.02f && !s.Spare && !s.Rails) return Wing;
            return -1;
        }
    }
}
