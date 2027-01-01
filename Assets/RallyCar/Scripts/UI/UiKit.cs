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

        public readonly Font Bold, Black;
        public readonly Sprite Panel, Disc, Ring, Frame;

        public UiKit(Font bold, Font black)
        {
            Bold = bold;
            Black = black;
            Panel = RoundedBox(48, 14f, 0f);
            Frame = RoundedBox(64, 18f, 5f);
            Disc = Circle(128, 0f);
            Ring = Circle(256, 0.86f);
        }

        /// <param name="line">Espessura da moldura; 0 = caixa cheia.</param>
        static Sprite RoundedBox(int size, float radius, float line)
        {
            return Make(size, new Vector4(radius + 2f, radius + 2f, radius + 2f, radius + 2f), delegate (float x, float y)
            {
                float h = size * 0.5f, dx = Mathf.Max(Mathf.Abs(x - h) - (h - radius), 0f), dy = Mathf.Max(Mathf.Abs(y - h) - (h - radius), 0f);
                // Da borda para dentro: na parte reta, a distância até o lado mais perto.
                float deep = radius - Mathf.Sqrt(dx * dx + dy * dy);
                if (line <= 0f) return deep;
                if (dx <= 0f || dy <= 0f) deep = Mathf.Min(Mathf.Min(x, size - x), Mathf.Min(y, size - y));
                return Mathf.Min(deep, line - deep);
            });
        }

        static Sprite Circle(int size, float hole)
        {
            return Make(size, Vector4.zero, delegate (float x, float y)
            {
                float h = size * 0.5f, d = Mathf.Sqrt((x - h) * (x - h) + (y - h) * (y - h));
                float outer = h - 1f - d;
                return hole > 0f ? Mathf.Min(outer, d - (h - 1f) * hole) : outer;
            });
        }

        /// <summary>Desenha uma forma a partir da distância até a borda, com serrilhado suavizado.</summary>
        static Sprite Make(int size, Vector4 border, Func<float, float, float> distance)
        {
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            Color32[] p = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) p[y * size + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(distance(x + 0.5f, y + 0.5f) + 0.5f)));
            t.SetPixels32(p);
            t.Apply(false, true);
            return Sprite.Create(t, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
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

        public Image Box(RectTransform r, Sprite sprite, Color color, bool touchable)
        {
            Image i = r.gameObject.AddComponent<Image>();
            i.sprite = sprite;
            i.color = color;
            if (sprite == Panel || sprite == Frame) i.type = Image.Type.Sliced;
            i.raycastTarget = touchable;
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

        /// <summary>Barra arrastável com o preenchimento.</summary>
        public SlideBar Slider(RectTransform r, Action<float, bool> moved)
        {
            Box(r, Panel, new Color(1f, 1f, 1f, 0.16f), true);
            RectTransform level = Fill("Nivel", r);
            Box(level, Panel, Paper, false);
            SlideBar b = r.gameObject.AddComponent<SlideBar>();
            b.Level = level;
            b.Moved = moved;
            return b;
        }

        /// <summary>Botão com texto; devolve o texto para poder trocar o rótulo.</summary>
        public Text Button(RectTransform r, string text, int size, Color back, Color front, Action click)
        {
            Image i = Box(r, Panel, back, true);
            Button b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = i;
            ColorBlock c = b.colors;
            c.highlightedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            c.selectedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            c.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
            c.fadeDuration = 0.06f;
            b.colors = c;
            b.onClick.AddListener(delegate { click(); });
            return Label(Fill("Texto", r), text, size, front, TextAnchor.MiddleCenter, true);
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
