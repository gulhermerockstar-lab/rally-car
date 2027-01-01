using UnityEngine;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>
    /// Desenho feito de triângulos, com a borda suavizada por uma faixa transparente: fica nítido em qualquer tamanho de tela e
    /// não usa textura. Ângulos em graus, a partir do alto, no sentido do relógio.
    /// </summary>
    public abstract class Sketch : MaskableGraphic
    {
        const float Soft = 1.1f;
        VertexHelper mesh;
        Vector2 middle; // os pontos da interface contam a partir do pivô, que nem sempre é o centro

        protected override void OnPopulateMesh(VertexHelper h)
        {
            h.Clear();
            mesh = h;
            middle = rectTransform.rect.center;
            Draw();
            mesh = null;
        }

        protected abstract void Draw();

        /// <summary>Leva o centro do desenho para outro ponto, para discos e arcos fora do meio.</summary>
        protected void From(float x, float y) { middle = rectTransform.rect.center + new Vector2(x, y); }

        protected static Vector2 Around(float degrees, float radius)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a) * radius, Mathf.Cos(a) * radius);
        }

        static Color Clear(Color c) { c.a = 0f; return c; }

        int Put(Vector2 p, Color c)
        {
            mesh.AddVert(new Vector3(p.x + middle.x, p.y + middle.y, 0f), c, Vector4.zero);
            return mesh.currentVertCount - 1;
        }

        void Quad(int a, int b, int c, int d)
        {
            mesh.AddTriangle(a, b, c);
            mesh.AddTriangle(c, d, a);
        }

        /// <summary>Faixa curva entre dois raios. Com o raio de dentro em 0, é um disco.</summary>
        protected void Arc(float inner, float outer, float from, float to, Color c)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(to - from) * Mathf.Max(outer, 20f) / 420f)), before = -1;
            bool hole = inner > Soft;
            for (int i = 0; i <= n; i++)
            {
                float a = from + (to - from) * i / n;
                int first = Put(Around(a, hole ? inner - Soft * 0.5f : 0f), hole ? Clear(c) : c);
                Put(Around(a, hole ? inner + Soft * 0.5f : 0f), c);
                Put(Around(a, outer - Soft * 0.5f), c);
                Put(Around(a, outer + Soft * 0.5f), Clear(c));
                if (before >= 0) for (int k = hole ? 0 : 1; k < 3; k++) Quad(before + k, before + k + 1, first + k + 1, first + k);
                before = first;
            }
        }

        protected void Disc(Vector2 at, float radius, Color c)
        {
            const int n = 12;
            int hub = Put(at, c);
            for (int i = 0; i <= n; i++)
            {
                float a = 360f * i / n;
                int k = Put(at + Around(a, radius - Soft * 0.5f), c);
                Put(at + Around(a, radius + Soft * 0.5f), Clear(c));
                if (i == 0) continue;
                mesh.AddTriangle(hub, k - 2, k);
                Quad(k - 2, k - 1, k + 1, k);
            }
        }

        /// <summary>Traço reto; a largura pode mudar de uma ponta à outra.</summary>
        protected void Line(Vector2 a, Vector2 b, float halfA, float halfB, Color c)
        {
            Vector2 d = b - a;
            float length = d.magnitude;
            if (length < 0.01f) return;
            Vector2 side = new Vector2(d.y, -d.x) / length;
            Color none = Clear(c);
            int k = Put(a - side * (halfA + Soft * 0.5f), none);
            Put(a - side * Mathf.Max(halfA - Soft * 0.5f, 0f), c);
            Put(a + side * Mathf.Max(halfA - Soft * 0.5f, 0f), c);
            Put(a + side * (halfA + Soft * 0.5f), none);
            Put(b - side * (halfB + Soft * 0.5f), none);
            Put(b - side * Mathf.Max(halfB - Soft * 0.5f, 0f), c);
            Put(b + side * Mathf.Max(halfB - Soft * 0.5f, 0f), c);
            Put(b + side * (halfB + Soft * 0.5f), none);
            for (int i = 0; i < 3; i++) Quad(k + i, k + 4 + i, k + 5 + i, k + 1 + i);
        }

        protected void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            int k = Put(a, color);
            Put(b, color);
            Put(c, color);
            mesh.AddTriangle(k, k + 1, k + 2);
        }

        /// <summary>Põe um desenho em um retângulo da interface.</summary>
        public static T On<T>(RectTransform r) where T : Sketch
        {
            T t = r.gameObject.AddComponent<T>();
            t.raycastTarget = false;
            return t;
        }
    }

    /// <summary>Mostrador redondo: fundo, aro, marcas e faixa vermelha. Só é refeito quando a escala muda.</summary>
    public class DialFace : Sketch
    {
        public const float Sweep = 120f;
        public int Parts = 6, Between = 2;
        /// <summary>Começo e fim da faixa vermelha, de 0 a 1.</summary>
        public float Red = 2f, RedEnd = 1f;

        public void Set(int parts, int between, float red, float end)
        {
            Parts = parts;
            Between = between;
            Red = red;
            RedEnd = end;
            SetVerticesDirty();
        }

        protected override void Draw()
        {
            float r = rectTransform.rect.width * 0.5f;
            Arc(0f, r - 1f, 0f, 360f, new Color(0.025f, 0.04f, 0.065f, 0.78f));
            Arc(r - 4f, r - 1f, 0f, 360f, new Color(0.75f, 0.82f, 0.92f, 0.38f));
            Arc(r * 0.91f, r * 0.945f, -Sweep, Sweep, new Color(1f, 1f, 1f, 0.16f));
            if (Red < RedEnd) Arc(r * 0.885f, r * 0.945f, Mathf.Lerp(-Sweep, Sweep, Red), Mathf.Lerp(-Sweep, Sweep, RedEnd), UiKit.Red);
            int n = Parts * Between;
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n, a = Mathf.Lerp(-Sweep, Sweep, t);
                bool big = i % Between == 0;
                Line(Around(a, r * (big ? 0.80f : 0.865f)), Around(a, r * 0.945f), big ? r * 0.014f + 0.5f : r * 0.007f + 0.4f, big ? r * 0.014f + 0.5f : r * 0.007f + 0.4f, t >= Red ? new Color(1f, 0.62f, 0.56f, 1f) : big ? UiKit.Paper : UiKit.Soft);
            }
        }
    }

    /// <summary>Ponteiro: só gira, sem refazer o desenho.</summary>
    public class DialNeedle : Sketch
    {
        protected override void Draw()
        {
            float r = rectTransform.rect.width * 0.5f;
            Line(new Vector2(0f, r * 0.53f), new Vector2(0f, r * 0.93f), r * 0.042f, r * 0.016f, new Color(1f, 0.30f, 0.16f, 1f));
        }
    }

    /// <summary>Arco de nível na parte de baixo do mostrador, da esquerda para a direita.</summary>
    public class DialLevel : Sketch
    {
        const float Half = 36f;
        int step = -1;
        Color tint;

        public void Set(float level, Color c)
        {
            int s = Mathf.RoundToInt(Mathf.Clamp01(level) * 40f);
            if (s == step && c == tint) return;
            step = s;
            tint = c;
            SetVerticesDirty();
        }

        protected override void Draw()
        {
            float r = rectTransform.rect.width * 0.5f;
            Arc(r * 0.885f, r * 0.945f, 180f - Half, 180f + Half, new Color(1f, 1f, 1f, 0.16f));
            if (step > 0) Arc(r * 0.885f, r * 0.945f, 180f + Half - 2f * Half * step / 40f, 180f + Half, tint);
        }
    }

    /// <summary>Luzes de troca de marcha: acendem uma a uma até o giro certo e então piscam todas.</summary>
    public class ShiftLights : Sketch
    {
        const int Count = 8;
        int lit;
        bool flash;

        public void Set(int lights, bool all)
        {
            lights = Mathf.Clamp(lights, 0, Count);
            if (lights == lit && all == flash) return;
            lit = lights;
            flash = all;
            SetVerticesDirty();
        }

        /// <param name="revs">Giro de 0 a 1, em relação ao limite.</param>
        public void Follow(float revs, float time)
        {
            if (revs > 0.965f) Set(Count, Mathf.Repeat(time * 9f, 1f) < 0.6f);
            else Set(Mathf.CeilToInt((revs - 0.70f) / 0.25f * Count), false);
        }

        protected override void Draw()
        {
            float r = rectTransform.rect.width * 0.5f;
            for (int i = 0; i < Count; i++)
            {
                float a = -56f + i * 14.6f;
                Color on = i < 3 ? new Color(0.30f, 0.90f, 0.48f, 1f) : i < 6 ? UiKit.Amber : UiKit.Red;
                Color c = lit >= Count ? flash ? new Color(1f, 0.25f, 0.16f, 1f) : new Color(1f, 1f, 1f, 0.14f) : i < lit ? on : new Color(1f, 1f, 1f, 0.14f);
                Arc(r * 0.475f, r * 0.545f, a, a + 10.5f, c);
            }
        }
    }
}
