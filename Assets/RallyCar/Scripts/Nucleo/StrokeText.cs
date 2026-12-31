using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Letras e números desenhados por traços com curvas de verdade, para pórticos, placas e carros.
    /// Cada letra ocupa 6 x 10; "M" começa um traço, "L" segue reto e "A" faz um arco (centro, raios, ângulos).
    /// </summary>
    public static class StrokeText
    {
        static readonly Dictionary<char, string> Font = new Dictionary<char, string>
        {
            { 'A', "M0,0 L2.6,10 L3.4,10 L6,0;M1,3.2 L5,3.2" }, { 'C', "A3,7,3,3,15,180 A3,3,3,3,180,345" }, { 'E', "M5.6,10 L0,10 L0,0 L5.6,0;M0,5.1 L4.8,5.1" },
            { 'H', "M0,0 L0,10;M6,0 L6,10;M0,5 L6,5" }, { 'K', "M0,0 L0,10;M5.6,10 L0.4,4.4;M2,5.8 L6,0" }, { 'L', "M0,10 L0,0 L5.4,0" },
            { 'R', "M0,0 L0,10 L3.2,10 A3.2,7.3,2.7,2.7,90,-90 L0,4.6;M3,4.6 L5.9,0" }, { 'Y', "M0,10 L3,4.8 L6,10;M3,4.8 L3,0" }, { 'I', "M3,0 L3,10" },
            { 'N', "M0,0 L0,10 L6,0 L6,10" }, { 'O', "O3,7,3,3,3" }, { 'T', "M0,10 L6,10;M3,10 L3,0" }, { 'P', "M0,0 L0,10 L3.2,10 A3.2,7.3,2.7,2.7,90,-90 L0,4.6" },
            { 'B', "M0,0 L0,10 L3,10 A3,7.6,2.4,2.4,90,-90 L0,5.2;M3,5.2 A3,2.6,2.9,2.6,90,-90 L0,0" }, { 'D', "M0,0 L0,10 L2.6,10 A2.6,5,3.4,5,90,-90 L0,0" }, { 'F', "M5.6,10 L0,10 L0,0;M0,5.1 L4.6,5.1" },
            { 'G', "A3,7,3,3,15,180 A3,3,3,3,180,360 L6,4.6 L3.4,4.6" }, { 'J', "M5,10 L5,3 A2.6,3,2.4,3,0,-170" }, { 'M', "M0,0 L0,10 L3,3.5 L6,10 L6,0" }, { 'Q', "O3,7,3,3,3;M3.8,2.4 L6.2,-0.4" },
            { 'S', "A3,7.4,2.8,2.6,20,270 A3,2.4,3,2.4,90,-160" }, { 'U', "M0,10 L0,3 A3,3,3,3,180,360 L6,10" }, { 'V', "M0,10 L3,0 L6,10" }, { 'W', "M0,10 L1.4,0 L3,6.5 L4.6,0 L6,10" },
            { 'X', "M0,10 L6,0;M6,10 L0,0" }, { 'Z', "M0.2,10 L5.8,10 L0.2,0 L6,0" },
            { '0', "O3,7,3,3,3" }, { '1', "M1,7.8 L3.5,10 L3.5,0" }, { '2', "A3,7.1,2.9,2.9,165,-35 L0.2,0 L6,0" }, { '3', "A2.9,7.4,2.7,2.6,150,-80;A2.9,2.7,3,2.7,85,-150" },
            { '4', "M4.6,0 L4.6,10 L0,2.8 L6.2,2.8" }, { '5', "M5.5,10 L0.9,10 L0.6,5.5 A2.9,3,3.1,3,128,-145" }, { '6', "A3,3,3,3,0,360;M0,3 L0,6.6 A3,7,3,3,180,35" },
            { '7', "M0,10 L6,10 L2.2,0" }, { '8', "A3,7.5,2.6,2.5,0,360;A3,2.7,3,2.7,0,360" }, { '9', "A3,7,3,3,0,360;M6,7 L6,3.4 A3,3,3,3,0,-145" }
        };

        /// <summary>Escreve centralizado em "center"; "right" é a direita de quem lê. "size" é um décimo da altura da letra.</summary>
        public static void Write(MeshBuilder m, string text, Vector3 center, Vector3 right, Vector3 up, float size, Color color)
        {
            Write(m, text, (x, y) => center + right * x + up * y, size, color, 1.9f, 6);
        }

        /// <param name="place">Leva um ponto do texto (x para a direita, y para cima, em metros) para o mundo: serve para colar em superfície curva.</param>
        /// <param name="weight">Grossura do traço, em décimos da altura.</param>
        public static void Write(MeshBuilder m, string text, System.Func<float, float, Vector3> place, float size, Color color, float weight, int smooth)
        {
            const float advance = 8.6f;
            float left = -(text.Length * advance - (advance - 6f)) * 0.5f;
            List<Vector2> line = new List<Vector2>();
            for (int c = 0; c < text.Length; c++)
            {
                string glyph;
                if (!Font.TryGetValue(text[c], out glyph)) continue;
                Vector2 origin = new Vector2(left + c * advance, -5f);
                foreach (string stroke in glyph.Split(';'))
                {
                    line.Clear();
                    bool closed = false;
                    foreach (string step in stroke.Split(' '))
                    {
                        string[] n = step.Substring(1).Split(',');
                        float[] v = new float[n.Length];
                        for (int i = 0; i < v.Length; i++) v[i] = float.Parse(n[i], System.Globalization.CultureInfo.InvariantCulture);
                        if (step[0] == 'A') { Arc(line, v[0], v[1], v[2], v[3], v[4], v[5], smooth); closed = Mathf.Abs(v[5] - v[4]) >= 360f; }
                        else if (step[0] == 'O') { Arc(line, v[0], v[1], v[2], v[3], 180f, 0f, smooth); Arc(line, v[0], v[4], v[2], v[3], 0f, -180f, smooth); closed = true; }
                        else line.Add(new Vector2(v[0], v[1]));
                    }
                    Ribbon(m, line, closed, origin, place, size, color, weight * 0.5f);
                }
            }
        }

        static void Arc(List<Vector2> line, float x, float y, float rx, float ry, float from, float to, int smooth)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(to - from) / 90f * smooth));
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad;
                Vector2 p = new Vector2(x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry);
                if (line.Count == 0 || (line[line.Count - 1] - p).sqrMagnitude > 0.01f) line.Add(p);
            }
        }

        static void Ribbon(MeshBuilder m, List<Vector2> p, bool closed, Vector2 origin, System.Func<float, float, Vector3> place, float size, Color color, float half)
        {
            if (closed && (p[0] - p[p.Count - 1]).sqrMagnitude < 0.01f) p.RemoveAt(p.Count - 1);
            // Traço comprido em pedaços: assim ele acompanha a superfície curva em vez de afundar nela.
            for (int i = p.Count - 1; i > 0; i--)
            {
                int cuts = (int)((p[i] - p[i - 1]).magnitude / 2.5f);
                Vector2 from = p[i - 1], to = p[i];
                for (int k = cuts; k > 0; k--) p.Insert(i, from + (to - from) * (k / (cuts + 1f)));
            }
            int n = p.Count;
            Vector2[] a = new Vector2[n], b = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 before = i > 0 ? p[i] - p[i - 1] : closed ? p[i] - p[n - 1] : p[1] - p[0], after = i < n - 1 ? p[i + 1] - p[i] : closed ? p[0] - p[i] : p[i] - p[i - 1];
                before = before.normalized; after = after.normalized;
                Vector2 mid = (before + after).normalized, side = new Vector2(-mid.y, mid.x);
                // Canto em meia-esquadria, sem deixar a ponta passar muito.
                float reach = half / Mathf.Max(0.5f, side.x * -before.y + side.y * before.x);
                a[i] = p[i] + side * reach; b[i] = p[i] - side * reach;
            }
            for (int i = 0; i < (closed ? n : n - 1); i++)
            {
                int k = (i + 1) % n;
                Vector3 q0 = At(a[i], origin, place, size), q1 = At(a[k], origin, place, size), q2 = At(b[k], origin, place, size), q3 = At(b[i], origin, place, size);
                m.Quad(q0, q1, q2, q3, color);
            }
        }

        static Vector3 At(Vector2 p, Vector2 origin, System.Func<float, float, Vector3> place, float size) { return place((p.x + origin.x) * size, (p.y + origin.y) * size); }
    }
}
