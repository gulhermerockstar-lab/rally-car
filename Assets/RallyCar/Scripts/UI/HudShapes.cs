using UnityEngine;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>Base dos desenhos do painel da corrida: caixas arredondadas com degradê e borda fina, nítidas em qualquer tela.</summary>
    public abstract class HudShape : Sketch
    {
        /// <summary>Metade da faixa transparente que suaviza as bordas.</summary>
        const float Blur = 0.55f;
        protected static readonly Color Dark = new Color(0.03f, 0.05f, 0.085f, 1f);
        VertexHelper pen;

        protected override void OnPopulateMesh(VertexHelper h)
        {
            pen = h;
            base.OnPopulateMesh(h);
            pen = null;
        }

        protected static Color Fade(Color c, float alpha) { c.a = alpha; return c; }

        int Dot(Vector2 p, Color c)
        {
            Vector2 middle = rectTransform.rect.center;
            pen.AddVert(new Vector3(p.x + middle.x, p.y + middle.y, 0f), c, Vector4.zero);
            return pen.currentVertCount - 1;
        }

        /// <summary>Ponto número i do contorno arredondado, afastado "off" para fora.</summary>
        static Vector2 Edge(int i, int each, Vector2 half, float radius, float off)
        {
            int corner = i / (each + 1) % 4;
            float a = (corner * 90f + 90f * (i % (each + 1)) / each) * Mathf.Deg2Rad, x = corner == 0 || corner == 3 ? half.x - radius : radius - half.x, y = corner < 2 ? half.y - radius : radius - half.y;
            return new Vector2(x + Mathf.Cos(a) * (radius + off), y + Mathf.Sin(a) * (radius + off));
        }

        static int Steps(float radius) { return Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(radius) * 1.3f), 2, 18); }

        /// <summary>Caixa cheia; a cor vai de "low" embaixo até "high" em cima.</summary>
        protected void Box(Vector2 at, Vector2 half, float radius, Color high, Color low)
        {
            if (half.x < 0.5f || half.y < 0.5f) return;
            radius = Mathf.Clamp(radius, 0.6f, Mathf.Min(half.x, half.y));
            int each = Steps(radius), n = 4 * (each + 1), hub = Dot(at, Color.Lerp(low, high, 0.5f));
            for (int i = 0; i <= n; i++)
            {
                Vector2 p = Edge(i % n, each, half, radius, -Blur), q = Edge(i % n, each, half, radius, Blur);
                Color c = Color.Lerp(low, high, (p.y + half.y) / (2f * half.y));
                int k = Dot(at + p, c);
                Dot(at + q, Fade(c, 0f));
                if (i == 0) continue;
                pen.AddTriangle(hub, k - 2, k);
                pen.AddTriangle(k - 2, k - 1, k + 1);
                pen.AddTriangle(k + 1, k, k - 2);
            }
        }

        /// <summary>Contorno arredondado, para dentro da caixa.</summary>
        protected void Outline(Vector2 at, Vector2 half, float radius, float width, Color c)
        {
            if (half.x < 1f || half.y < 1f) return;
            radius = Mathf.Clamp(radius, 0.6f, Mathf.Min(half.x, half.y));
            int each = Steps(radius), n = 4 * (each + 1);
            Color none = Fade(c, 0f);
            for (int i = 0; i <= n; i++)
            {
                int k = Dot(at + Edge(i % n, each, half, radius, Blur), none);
                Dot(at + Edge(i % n, each, half, radius, -Blur), c);
                Dot(at + Edge(i % n, each, half, radius, Blur - width), c);
                Dot(at + Edge(i % n, each, half, radius, -Blur - width), none);
                if (i == 0) continue;
                for (int j = 0; j < 3; j++)
                {
                    pen.AddTriangle(k - 4 + j, k - 3 + j, k + 1 + j);
                    pen.AddTriangle(k + 1 + j, k + j, k - 4 + j);
                }
            }
        }

        /// <summary>Disco ou anel com uma cor em cada borda.</summary>
        protected void Shaded(float inner, float outer, Color inside, Color outside)
        {
            const int n = 64;
            for (int i = 0; i <= n; i++)
            {
                float a = 360f * i / n;
                int k = Dot(Around(a, inner), inside);
                Dot(Around(a, outer), outside);
                if (i == 0) continue;
                pen.AddTriangle(k - 2, k - 1, k + 1);
                pen.AddTriangle(k + 1, k, k - 2);
            }
        }

        /// <summary>Traço de pontas redondas.</summary>
        protected void Rod(Vector2 a, Vector2 b, float half, Color c)
        {
            Line(a, b, half, half, c);
            Disc(a, half, c);
            Disc(b, half, c);
        }
    }

    /// <summary>Painel ou botão do HUD: fundo azul quase preto translúcido, cantos redondos e borda clara fina. "color" é o fundo.</summary>
    public class HudPlate : HudShape
    {
        public static readonly Color Ink = new Color(0.03f, 0.05f, 0.085f, 0.64f), Rim = new Color(0.80f, 0.88f, 0.98f, 0.34f);
        public float Radius = 24f, Width = 2.4f;
        /// <summary>O que encolhe um pouco quando o botão é apertado.</summary>
        public RectTransform Content;
        Color edge = Rim, rest = Rim;

        public static HudPlate On(RectTransform r, Color fill, float radius, bool touchable)
        {
            HudPlate p = r.gameObject.AddComponent<HudPlate>();
            p.color = fill;
            p.Radius = radius;
            p.raycastTarget = touchable;
            return p;
        }

        public HudPlate Border(Color c, float width)
        {
            edge = rest = c;
            Width = width;
            SetVerticesDirty();
            return this;
        }

        /// <summary>Resposta ao toque, de 0 a 1: a borda acende e o desenho encolhe.</summary>
        public void Press(float v)
        {
            edge = Color.Lerp(rest, new Color(1f, 1f, 1f, 0.95f), v);
            if (Content != null) Content.localScale = Vector3.one * (1f - 0.09f * v);
            SetVerticesDirty();
        }

        protected override void Draw()
        {
            Vector2 half = rectTransform.rect.size * 0.5f;
            Color c = color, high = Color.Lerp(c, new Color(0.55f, 0.68f, 0.85f, c.a), 0.13f);
            high.a = c.a;
            if (c.a > 0f) Box(Vector2.zero, half, Radius, high, c);
            if (Width > 0f && edge.a > 0f) Outline(Vector2.zero, half, Radius, Width, edge);
        }
    }

    public enum HudSign { Pause, Camera, Back, Brake, Hand, Gas, Plus, Minus, Left, Right, Level }

    /// <summary>Ícones dos botões de toque, desenhados com traços.</summary>
    public class HudIcon : HudShape
    {
        public HudSign Sign;

        protected override void Draw()
        {
            float s = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.5f, w = s * 0.11f;
            Color c = color, low = Fade(c, c.a * 0.28f);
            switch (Sign)
            {
                case HudSign.Pause:
                    Box(new Vector2(-s * 0.38f, 0f), new Vector2(s * 0.20f, s * 0.78f), s * 0.10f, c, c);
                    Box(new Vector2(s * 0.38f, 0f), new Vector2(s * 0.20f, s * 0.78f), s * 0.10f, c, c);
                    break;
                case HudSign.Camera:
                    Box(new Vector2(-s * 0.28f, s * 0.58f), new Vector2(s * 0.30f, s * 0.20f), s * 0.10f, c, c);
                    Outline(new Vector2(0f, -s * 0.06f), new Vector2(s * 0.98f, s * 0.66f), s * 0.24f, w * 1.7f, c);
                    Arc(s * 0.24f, s * 0.42f, 0f, 360f, c);
                    break;
                case HudSign.Back:
                    // Seta que dá a volta e cai na pista.
                    Arc(s * 0.50f, s * 0.72f, -95f, 120f, c);
                    Triangle(Around(-95f, s * 0.24f) + new Vector2(0f, s * 0.04f), Around(-95f, s * 0.98f) + new Vector2(0f, s * 0.04f), new Vector2(-s * 0.60f, -s * 0.52f), c);
                    Rod(new Vector2(-s * 0.5f, -s * 0.86f), new Vector2(s * 0.5f, -s * 0.86f), w, c);
                    break;
                case HudSign.Brake:
                    // Pedal largo, com as ranhuras de borracha.
                    Outline(Vector2.zero, new Vector2(s * 0.92f, s * 0.66f), s * 0.24f, w * 1.7f, c);
                    for (int i = -1; i <= 1; i++) Rod(new Vector2(s * 0.42f * i, -s * 0.28f), new Vector2(s * 0.42f * i, s * 0.28f), w * 0.95f, c);
                    break;
                case HudSign.Hand:
                    // A luz do painel: círculo entre dois arcos.
                    Arc(s * 0.48f, s * 0.64f, 0f, 360f, c);
                    Arc(s * 0.82f, s * 0.98f, 48f, 132f, c);
                    Arc(s * 0.82f, s * 0.98f, 228f, 312f, c);
                    Rod(new Vector2(0f, s * 0.24f), new Vector2(0f, -s * 0.02f), w, c);
                    Disc(new Vector2(0f, -s * 0.26f), w * 1.15f, c);
                    break;
                case HudSign.Gas:
                    // Pedal estreito e alto.
                    Outline(Vector2.zero, new Vector2(s * 0.50f, s * 0.94f), s * 0.20f, w * 1.7f, c);
                    for (int i = -1; i <= 1; i++) Rod(new Vector2(-s * 0.18f, s * 0.44f * i), new Vector2(s * 0.18f, s * 0.44f * i), w * 0.95f, c);
                    break;
                case HudSign.Plus:
                    Rod(new Vector2(0f, -s * 0.66f), new Vector2(0f, s * 0.66f), w * 1.5f, c);
                    Rod(new Vector2(-s * 0.66f, 0f), new Vector2(s * 0.66f, 0f), w * 1.5f, c);
                    break;
                case HudSign.Minus:
                    Rod(new Vector2(-s * 0.66f, 0f), new Vector2(s * 0.66f, 0f), w * 1.5f, c);
                    break;
                case HudSign.Left:
                case HudSign.Right:
                    float side = Sign == HudSign.Left ? -1f : 1f;
                    Rod(new Vector2(-s * 0.30f * side, s * 0.66f), new Vector2(s * 0.36f * side, 0f), w * 1.5f, c);
                    Rod(new Vector2(-s * 0.30f * side, -s * 0.66f), new Vector2(s * 0.36f * side, 0f), w * 1.5f, c);
                    break;
                case HudSign.Level:
                    // Nível de bolha.
                    Outline(Vector2.zero, new Vector2(s * 0.98f, s * 0.42f), s * 0.42f, w * 1.6f, c);
                    Rod(new Vector2(-s * 0.34f, -s * 0.30f), new Vector2(-s * 0.34f, s * 0.30f), w * 0.5f, low);
                    Rod(new Vector2(s * 0.34f, -s * 0.30f), new Vector2(s * 0.34f, s * 0.30f), w * 0.5f, low);
                    Disc(Vector2.zero, s * 0.19f, c);
                    break;
            }
        }
    }

    /// <summary>Volante da tela: aro escuro com contorno claro, pegadas, três raios e a marca vermelha do alto. Só gira, sem redesenhar.</summary>
    public class HudWheel : HudShape
    {
        protected override void Draw()
        {
            float r = rectTransform.rect.width * 0.5f - 2f;
            Color rim = new Color(0.07f, 0.10f, 0.15f, 0.92f), light = new Color(0.90f, 0.95f, 1f, 0.90f), grip = new Color(0.27f, 0.33f, 0.42f, 0.95f);
            float inner = r * 0.79f;
            Line(new Vector2(-inner, 0f), new Vector2(0f, 0f), r * 0.095f, r * 0.13f, rim);
            Line(new Vector2(inner, 0f), new Vector2(0f, 0f), r * 0.095f, r * 0.13f, rim);
            Line(new Vector2(0f, -inner), new Vector2(0f, 0f), r * 0.085f, r * 0.13f, rim);
            Line(new Vector2(-inner, r * 0.095f), new Vector2(-r * 0.2f, r * 0.125f), 1.4f, 1.4f, light);
            Line(new Vector2(inner, r * 0.095f), new Vector2(r * 0.2f, r * 0.125f), 1.4f, 1.4f, light);
            Line(new Vector2(-inner, -r * 0.095f), new Vector2(-r * 0.2f, -r * 0.125f), 1.4f, 1.4f, light);
            Line(new Vector2(inner, -r * 0.095f), new Vector2(r * 0.2f, -r * 0.125f), 1.4f, 1.4f, light);
            Line(new Vector2(-r * 0.085f, -inner), new Vector2(-r * 0.12f, -r * 0.2f), 1.4f, 1.4f, light);
            Line(new Vector2(r * 0.085f, -inner), new Vector2(r * 0.12f, -r * 0.2f), 1.4f, 1.4f, light);
            Arc(inner, r, 0f, 360f, rim);
            Arc(inner + 3f, r - 3f, 58f, 118f, grip);
            Arc(inner + 3f, r - 3f, 242f, 302f, grip);
            Arc(r - 4.5f, r, 0f, 360f, light);
            Arc(inner, inner + 3.5f, 0f, 360f, light);
            Arc(inner + 3f, r - 4f, -8f, 8f, UiKit.Red);
            Shaded(0f, r * 0.27f, new Color(0.13f, 0.18f, 0.25f, 1f), new Color(0.05f, 0.08f, 0.12f, 1f));
            Arc(r * 0.255f, r * 0.28f, 0f, 360f, light);
            Arc(r * 0.13f, r * 0.155f, 0f, 360f, UiKit.Amber);
        }
    }

    /// <summary>Mostrador: fundo em degradê, aro de metal, marcas, faixa vermelha e um miolo para os números. Só é refeito quando a escala muda.</summary>
    public class ClockFace : HudShape
    {
        int parts = 6, between = 2;
        float red = 2f;

        public void Set(int count, int small, float redFrom)
        {
            parts = count;
            between = small;
            red = redFrom;
            SetVerticesDirty();
        }

        protected override void Draw()
        {
            const float sweep = DialFace.Sweep;
            float r = rectTransform.rect.width * 0.5f;
            Shaded(0f, r - 6f, new Color(0.085f, 0.125f, 0.18f, 0.90f), new Color(0.018f, 0.03f, 0.055f, 0.88f));
            Shaded(r - 8f, r - 2f, new Color(0.10f, 0.14f, 0.20f, 0.95f), new Color(0.46f, 0.55f, 0.66f, 0.95f));
            Arc(r - 3f, r - 1f, 0f, 360f, new Color(0.88f, 0.94f, 1f, 0.75f));
            Arc(r * 0.855f, r * 0.915f, -sweep, sweep, new Color(1f, 1f, 1f, 0.11f));
            if (red < 1f) Arc(r * 0.855f, r * 0.915f, Mathf.Lerp(-sweep, sweep, red), sweep, new Color(0.93f, 0.20f, 0.13f, 0.60f));
            int n = parts * between;
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n, a = Mathf.Lerp(-sweep, sweep, t), half = i % between == 0 ? r * 0.012f + 0.6f : r * 0.006f + 0.5f;
                Line(Around(a, r * (i % between == 0 ? 0.765f : 0.805f)), Around(a, r * 0.84f), half, half, t >= red ? new Color(1f, 0.50f, 0.44f, 1f) : i % between == 0 ? UiKit.Paper : UiKit.Soft);
            }
            Arc(r * 0.428f, r * 0.44f, -130f, 130f, new Color(0.80f, 0.88f, 0.98f, 0.30f));
        }
    }

    /// <summary>Faixa colorada que enche até o valor do ponteiro. Anda de degrau em degrau, para redesenhar pouco.</summary>
    public class ClockFill : HudShape
    {
        const int Steps = 80;
        public Color Cool = UiKit.Paper;
        int step = -1;
        float red = 2f;

        public void Limit(float from) { red = from; step = -1; }

        public void Set(float level)
        {
            int s = Mathf.RoundToInt(Mathf.Clamp01(level) * Steps);
            if (s == step) return;
            step = s;
            SetVerticesDirty();
        }

        protected override void Draw()
        {
            if (step <= 0) return;
            const float sweep = DialFace.Sweep;
            float r = rectTransform.rect.width * 0.5f, t = (float)step / Steps, cool = Mathf.Min(t, red);
            Arc(r * 0.855f, r * 0.915f, -sweep, Mathf.Lerp(-sweep, sweep, cool), Cool);
            if (t > red) Arc(r * 0.855f, r * 0.915f, Mathf.Lerp(-sweep, sweep, red), Mathf.Lerp(-sweep, sweep, t), new Color(1f, 0.25f, 0.16f, 1f));
        }
    }

    /// <summary>Ponteiro fino com uma sombra embaixo: só gira, sem refazer o desenho.</summary>
    public class ClockNeedle : HudShape
    {
        protected override void Draw()
        {
            float r = rectTransform.rect.width * 0.5f;
            Line(new Vector2(0f, r * 0.45f), new Vector2(0f, r * 0.93f), r * 0.062f, r * 0.034f, new Color(0f, 0f, 0f, 0.40f));
            Line(new Vector2(0f, r * 0.45f), new Vector2(0f, r * 0.92f), r * 0.038f, r * 0.014f, new Color(1f, 0.34f, 0.18f, 1f));
        }
    }

    /// <summary>Partes paradas do mapa redondo: o fundo, atrás das estradas, e a moldura, na frente. Feitas uma vez só.</summary>
    public class MapRing : HudShape
    {
        /// <summary>Largura da moldura.</summary>
        public const float Rim = 14f;
        public bool Front;

        protected override void Draw()
        {
            float r = rectTransform.rect.width * 0.5f;
            if (!Front) { Shaded(0f, r - Rim + 1f, new Color(0.07f, 0.105f, 0.155f, 0.74f), new Color(0.025f, 0.04f, 0.07f, 0.80f)); return; }
            Arc(r - Rim, r - 1.5f, 0f, 360f, new Color(0.07f, 0.10f, 0.15f, 0.96f));
            Arc(r - 3.4f, r - 1f, 0f, 360f, new Color(0.84f, 0.91f, 1f, 0.70f));
            Arc(r - Rim - 0.6f, r - Rim + 1.2f, 0f, 360f, new Color(0.84f, 0.91f, 1f, 0.38f));
        }
    }
}
