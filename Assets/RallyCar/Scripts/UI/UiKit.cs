using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>Peças da interface feitas por código: formas geradas (sem imagens para baixar), textos e botões.</summary>
    public class UiKit
    {
        public static readonly Color Ink = new Color(0.035f, 0.055f, 0.085f, 0.66f);
        public static readonly Color Solid = new Color(0.035f, 0.055f, 0.085f, 0.90f);
        public static readonly Color Paper = new Color(0.95f, 0.97f, 1f, 1f);
        public static readonly Color Soft = new Color(0.95f, 0.97f, 1f, 0.62f);
        public static readonly Color Red = new Color(0.93f, 0.20f, 0.13f, 1f);
        public static readonly Color Amber = new Color(1f, 0.74f, 0.24f, 1f);

        public static readonly Color Green = new Color(0.09f, 0.44f, 0.30f, 0.97f);

        public readonly Font Bold, Black;
        public readonly Sprite Panel, Disc, Ring, Frame;

        public UiKit(Font bold, Font black)
        {
            Bold = bold;
            Black = black;
            Panel = Bevel.Sheet();
            Frame = Halo();
            Disc = Circle(128, 0f);
            Ring = Circle(256, 0.86f);
        }

        /// <summary>Distância até a borda de um quadrado de cantos redondos, positiva por dentro. Tudo em pontos da textura.</summary>
        public static float Inside(float x, float y, float size, float margin, float radius)
        {
            float h = size * 0.5f, half = h - margin, dx = Mathf.Abs(x - h) - (half - radius), dy = Mathf.Abs(y - h) - (half - radius);
            float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
            return radius - Mathf.Sqrt(ox * ox + oy * oy) - Mathf.Min(Mathf.Max(dx, dy), 0f);
        }

        /// <summary>Espaço que o brilho do foco ocupa para fora da moldura.</summary>
        public const float HaloSpace = 14f;

        /// <summary>Moldura do que está marcado: um aro firme com um brilho leve em volta. Dois pontos da textura por unidade.</summary>
        static Sprite Halo()
        {
            const int size = 176;
            const float margin = HaloSpace * 2f, radius = 56f, line = 9f;
            Texture2D t = Paint(size, delegate (float x, float y)
            {
                float d = Inside(x, y, size, margin, radius);
                float ring = Mathf.Clamp01(Mathf.Min(d, line - d) + 0.5f);
                float glow = Mathf.Clamp01(1f + (d < 0f ? d : line - d > 0f ? 0f : line - d) / margin);
                return Mathf.Max(ring, glow * glow * 0.42f);
            });
            return Sprite.Create(t, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 200f, 0, SpriteMeshType.FullRect, Vector4.one * (margin + radius));
        }

        /// <summary>Textura branca em que só a transparência desenha; os níveis menores evitam serrilhado em tela pequena.</summary>
        public static Texture2D Paint(int size, Func<float, float, float> alpha)
        {
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            Color32[] p = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) p[y * size + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f))));
            t.SetPixels32(p);
            t.Apply(true, true);
            return t;
        }

        static Sprite Circle(int size, float hole)
        {
            Texture2D t = Paint(size, delegate (float x, float y)
            {
                float h = size * 0.5f, d = Mathf.Sqrt((x - h) * (x - h) + (y - h) * (y - h));
                float outer = h - 1f - d;
                return (hole > 0f ? Mathf.Min(outer, d - (h - 1f) * hole) : outer) + 0.5f;
            });
            return Sprite.Create(t, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.zero);
        }

        /// <summary>Retângulo preso a um ponto do pai (âncora e pivô iguais): x, y é o afastamento desse ponto.</summary>
        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, float x, float y, float width, float height)
        {
            GameObject o = new GameObject(name, typeof(RectTransform));
            RectTransform r = (RectTransform)o.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(width, height);
            return r;
        }

        /// <summary>Retângulo que ocupa o pai inteiro.</summary>
        public static RectTransform Fill(string name, Transform parent)
        {
            RectTransform r = Rect(name, parent, new Vector2(0.5f, 0.5f), 0f, 0f, 0f, 0f);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        /// <summary>Caixa. Com o desenho Panel ela ganha cantos redondos, borda clara fina e, se for escura, uma sombra suave.</summary>
        public Image Box(RectTransform r, Sprite sprite, Color color, bool touchable)
        {
            Image i = r.gameObject.AddComponent<Image>();
            i.sprite = sprite;
            i.color = color;
            if (sprite == Panel || sprite == Frame) i.type = Image.Type.Sliced;
            i.raycastTarget = touchable;
            if (sprite == Panel) r.gameObject.AddComponent<Bevel>();
            return i;
        }

        public Text Label(RectTransform r, string text, int size, Color color, TextAnchor align, bool heavy)
        {
            Text t = r.gameObject.AddComponent<Text>();
            t.font = heavy ? Black : Bold;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>Sombra para textos sobre o cenário.</summary>
        public static void Shade(Text t)
        {
            Shadow s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0.02f, 0.04f, 0.08f, 0.55f);
            s.effectDistance = new Vector2(0f, -5f);
        }

        /// <summary>Barra arrastável: trilho fino, preenchimento e botão redondo; a área de toque é o retângulo inteiro.</summary>
        public SlideBar Slider(RectTransform r, Action<float, bool> moved)
        {
            Box(r, null, new Color(1f, 1f, 1f, 0f), true);
            RectTransform rail = Fill("Trilho", r);
            // SlideBar conta o valor a partir de 12 unidades de cada ponta.
            rail.anchorMin = new Vector2(0f, 0.5f);
            rail.anchorMax = new Vector2(1f, 0.5f);
            rail.offsetMin = new Vector2(12f, -9f);
            rail.offsetMax = new Vector2(-12f, 9f);
            Box(rail, Panel, new Color(1f, 1f, 1f, 0.20f), false);
            RectTransform level = Fill("Nivel", rail);
            Box(level, Panel, Amber, false);
            RectTransform knob = Rect("Botao", level, new Vector2(1f, 0.5f), 20f, 0f, 40f, 40f);
            Box(knob, Disc, Paper, false);
            SlideBar b = r.gameObject.AddComponent<SlideBar>();
            b.Level = level;
            b.Moved = moved;
            return b;
        }

        /// <summary>Botão com texto; devolve o texto para poder trocar o rótulo.</summary>
        public Text Button(RectTransform r, string text, int size, Color back, Color front, Action click)
        {
            Image i = Box(r, Panel, back, true);
            TouchButton b = r.gameObject.AddComponent<TouchButton>();
            b.targetGraphic = i;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(delegate { click(); });
            Text t = Label(Fill("Texto", r), text, size, front, TextAnchor.MiddleCenter, true);
            b.Wake(r.GetComponent<Bevel>(), t);
            return t;
        }
    }

    /// <summary>
    /// Desenha a caixa da interface em uma malha só: sombra, fundo com leve degradê e borda clara. As três formas ficam na
    /// mesma textura, então a caixa continua custando um desenho. O canto acompanha o tamanho da caixa.
    /// </summary>
    public class Bevel : BaseMeshEffect
    {
        const int Size = 256, Cell = 112, Blur = 128;
        const float Corner = 48f, Reach = 24f, Round = 26f;
        static readonly Rect FillCell = new Rect(4f, 4f, 104f, 104f), LineCell = new Rect(Cell + 4f, 4f, 104f, 104f), BlurCell = new Rect(0f, Cell, Blur, Blur);

        Color edge = Color.white;
        float lift, strength = 1f, fade = 1f;

        /// <summary>Cor da borda; "power" maior que 1 deixa a borda bem visível (item escolhido).</summary>
        public void Edge(Color c, float power)
        {
            if (edge == c && strength == power) return;
            edge = c;
            strength = power;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        /// <summary>Clareia (ou escurece, se negativo) o fundo e apaga a caixa desligada.</summary>
        public void Mood(float light, float visible)
        {
            if (lift == light && fade == visible) return;
            lift = light;
            fade = visible;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        /// <summary>As três formas: cheia, contorno e sombra. Dois pontos por unidade; a sombra, um.</summary>
        public static Sprite Sheet()
        {
            Texture2D t = UiKit.Paint(Size, delegate (float x, float y)
            {
                if (y < Cell)
                {
                    if (x >= 2 * Cell) return 0f;
                    bool line = x >= Cell;
                    float d = UiKit.Inside(x - (line ? Cell : 0) - 4f, y - 4f, 104f, 1f, Corner);
                    return line ? Mathf.Min(d, 5f - d) + 0.5f : d + 0.5f;
                }
                if (x >= Blur || y >= Cell + Blur) return 0f;
                // A sombra cai um pouco para baixo e só existe fora da caixa: por dentro apareceria atrás do fundo translúcido.
                float s = Mathf.Clamp01(1f + UiKit.Inside(x, y - Cell + 5f, Blur, Reach, Round) / (Reach - 5f));
                return s * s * (3f - 2f * s) * Mathf.Clamp01(0.5f - UiKit.Inside(x, y - Cell, Blur, Reach, Round));
            });
            return Sprite.Create(t, FillCell, new Vector2(0.5f, 0.5f), 200f, 0, SpriteMeshType.FullRect, Vector4.one * Corner);
        }

        public override void ModifyMesh(VertexHelper h)
        {
            if (!IsActive() || graphic == null) return;
            Rect r = graphic.rectTransform.rect;
            Color c = graphic.color;
            float least = Mathf.Min(r.width, r.height), corner = Mathf.Min(Mathf.Clamp(least * 0.30f, 7f, 28f), least * 0.5f);
            c.a *= fade;
            h.Clear();
            bool dark = c.r + c.g + c.b < 2.1f;
            if (dark && c.a > 0.5f && least > 60f)
            {
                float reach = Reach * corner / Round;
                Slice(h, new Rect(r.x - reach, r.y - reach, r.width + reach * 2f, r.height + reach * 2f), reach + corner, BlurCell, Reach + Round, new Color(0f, 0.01f, 0.03f, 0.42f * fade), new Color(0f, 0.01f, 0.03f, 0.42f * fade), true);
            }
            Color top = Color.Lerp(c, lift < 0f ? Color.black : Color.white, Mathf.Abs(lift)), low = top;
            if (c.a > 0.02f)
            {
                top = Color.Lerp(top, Color.white, dark ? 0.07f : 0f);
                top.a = low.a = Mathf.Clamp01(c.a + lift * 0.6f * fade);
            }
            Slice(h, r, corner, FillCell, Corner, top, low, false);
            if (least < 30f || !dark && c.a > 0.5f && strength <= 1f) return;
            float a = Mathf.Min(1f, c.a * 5f) * strength;
            Color light = edge, shade = edge;
            light.a = Mathf.Clamp01(0.36f * a);
            shade.a = Mathf.Clamp01((strength > 1f ? 0.36f : 0.15f) * a);
            if (light.a > 0.01f) Slice(h, r, corner, LineCell, Corner, light, shade, true);
        }

        /// <summary>Nove pedaços: os cantos não esticam. "cut" é o canto na textura.</summary>
        static void Slice(VertexHelper h, Rect r, float corner, Rect cell, float cut, Color top, Color low, bool hollow)
        {
            int first = h.currentVertCount;
            corner = Mathf.Min(corner, Mathf.Min(r.width, r.height) * 0.5f);
            for (int j = 0; j < 4; j++)
            {
                float y = j == 0 ? r.yMin : j == 1 ? r.yMin + corner : j == 2 ? r.yMax - corner : r.yMax;
                float v = (j == 0 ? cell.yMin : j == 1 ? cell.yMin + cut : j == 2 ? cell.yMax - cut : cell.yMax) / Size;
                Color32 c = Color.Lerp(low, top, r.height > 0f ? (y - r.yMin) / r.height : 0f);
                for (int i = 0; i < 4; i++)
                {
                    float x = i == 0 ? r.xMin : i == 1 ? r.xMin + corner : i == 2 ? r.xMax - corner : r.xMax;
                    float u = (i == 0 ? cell.xMin : i == 1 ? cell.xMin + cut : i == 2 ? cell.xMax - cut : cell.xMax) / Size;
                    h.AddVert(new Vector3(x, y, 0f), c, new Vector4(u, v, 0f, 0f));
                }
            }
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                {
                    if (hollow && i == 1 && j == 1) continue;
                    int k = first + j * 4 + i;
                    h.AddTriangle(k, k + 4, k + 5);
                    h.AddTriangle(k + 5, k + 1, k);
                }
        }
    }

    /// <summary>Botão que responde na hora: clareia com o mouse em cima, afunda ao apertar e apaga quando desligado.</summary>
    public class TouchButton : Button
    {
        Bevel box;
        Text label;
        Graphic mark;
        float glow, want;

        public void Wake(Bevel b, Text t) { box = b; label = t; DoStateTransition(currentSelectionState, true); }

        /// <summary>Desenho ao lado do texto, que apaga junto com ele.</summary>
        public void Carry(Graphic g) { mark = g; DoStateTransition(currentSelectionState, true); }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (box == null) return;
            want = state == SelectionState.Pressed ? -0.22f : state == SelectionState.Highlighted ? 0.12f : 0f;
            float visible = state == SelectionState.Disabled ? 0.40f : 1f;
            if (instant) glow = want;
            box.Mood(glow, visible);
            if (label != null) { label.canvasRenderer.SetAlpha(visible); label.transform.localScale = Vector3.one * (1f + Mathf.Min(glow, 0f) * 0.25f); }
            if (mark != null) mark.canvasRenderer.SetAlpha(visible);
        }

        void Update()
        {
            if (glow == want || box == null) return;
            glow = Mathf.MoveTowards(glow, want, Time.unscaledDeltaTime * 3.2f);
            box.Mood(glow, IsInteractable() ? 1f : 0.40f);
            if (label != null) label.transform.localScale = Vector3.one * (1f + Mathf.Min(glow, 0f) * 0.25f);
        }
    }

    /// <summary>Mantém a interface longe do furo da câmera e dos cantos arredondados do celular.</summary>
    public class SafeArea : MonoBehaviour
    {
        float next;

        void OnEnable() { next = 0f; }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            Vector4 m = WebBridge.SafeInsets;
            RectTransform r = (RectTransform)transform;
            r.anchorMin = new Vector2(Mathf.Clamp(m.x, 0f, 0.2f), Mathf.Clamp(m.z, 0f, 0.2f));
            r.anchorMax = new Vector2(1f - Mathf.Clamp(m.y, 0f, 0.2f), 1f - Mathf.Clamp(m.w, 0f, 0.2f));
            r.offsetMin = r.offsetMax = Vector2.zero;
        }
    }
}
