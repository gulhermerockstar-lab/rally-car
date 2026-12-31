using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>Small factory for the game's uGUI look: rounded ink panels, amber accents.</summary>
    public static class UiKit
    {
        static Font font;
        static Sprite rounded, disc, ring;

        static Font Font
        {
            get
            {
                if (font != null) return font;
#if UNITY_2022_2_OR_NEWER
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
                return font;
            }
        }

        public static Sprite Rounded { get { return rounded != null ? rounded : rounded = Shape(64, 0f, 20f); } }
        public static Sprite Disc { get { return disc != null ? disc : disc = Shape(256, 0f, 0f); } }
        public static Sprite Ring { get { return ring != null ? ring : ring = Shape(256, 0.80f, 0f); } }

        // Antialiased disc, ring (inner radius as a fraction) or nine-sliced rounded square (corner radius in pixels).
        static Sprite Shape(int size, float inner, float corner)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            float radius = corner > 0f ? corner : half - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - half), dy = Mathf.Abs(y + 0.5f - half);
                    if (corner > 0f)
                    {
                        dx = Mathf.Max(0f, dx - (half - corner));
                        dy = Mathf.Max(0f, dy - (half - corner));
                    }
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    if (inner > 0f) a *= Mathf.Clamp01(d - radius * inner + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Vector4 border = corner > 0f ? new Vector4(corner, corner, corner, corner) : Vector4.zero;
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        public static RectTransform Rect(string label, Transform parent)
        {
            GameObject go = new GameObject(label, typeof(RectTransform));
            go.layer = 5;
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        public static RectTransform Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>Anchors to a point of the parent (0..1) with the pivot at the same point.</summary>
        public static RectTransform Pin(RectTransform rect, float ax, float ay, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(ax, ay);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        public static Image Panel(string label, Transform parent, Color color, Sprite sprite)
        {
            Image image = Rect(label, parent).gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.type = sprite == rounded && sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        public static Text Label(string label, Transform parent, string content, int size, Color color, TextAnchor anchor, bool bold)
        {
            Text text = Rect(label, parent).gameObject.AddComponent<Text>();
            text.font = Font;
            text.text = content;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static Button Button(Transform parent, string content, bool primary, Action pressed, out Text caption)
        {
            Image image = Panel("Button " + content, parent, Color.white, Rounded);
            image.raycastTarget = true;
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            Color normal = primary ? Palette.Accent : Palette.WithAlpha(Palette.Ink, 0.82f);
            colors.normalColor = normal;
            colors.highlightedColor = colors.selectedColor = Palette.Mix(normal, Palette.CarWhite, primary ? 0.35f : 0.28f);
            colors.pressedColor = Palette.Mix(normal, Palette.CarRed, 0.5f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(() => pressed());
            caption = Label("Caption", image.transform, content, 30, primary ? Palette.Ink : Palette.CarWhite, TextAnchor.MiddleCenter, true);
            Stretch(caption.rectTransform);
            return button;
        }

        public static string Clock(float seconds)
        {
            int hundredths = Mathf.Max(0, Mathf.FloorToInt(seconds * 100f));
            return string.Format("{0}:{1:00}.{2:00}", hundredths / 6000, hundredths / 100 % 60, hundredths % 100);
        }
    }

    /// <summary>Keeps its rectangle inside the screen's safe area (notches, rounded corners).</summary>
    public class SafeArea : MonoBehaviour
    {
        Rect applied;

        void Update()
        {
            if (Screen.safeArea != applied) Apply(Screen.safeArea);
        }

        public void Apply(Rect area)
        {
            applied = area;
            RectTransform rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            rect.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }

    /// <summary>
    /// On-screen analogue control. As a pedal the value is how high the finger is (0..1);
    /// as a steering pad it is the sideways distance from the centre (-1..1); as a button it is simply 1.
    /// </summary>
    public class TouchControl : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public enum Kind { Pedal, Steering, Button }

        public Kind Type;
        public Action<float> Changed;
        public RectTransform Fill; // pedal level or steering knob
        public Image Face;

        Color rest;
        int pointer = int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (pointer != int.MinValue) return;
            pointer = e.pointerId;
            if (Face != null) { rest = Face.color; Face.color = Palette.WithAlpha(Palette.Accent, 0.75f); }
            Read(e);
        }

        public void OnDrag(PointerEventData e) { if (e.pointerId == pointer) Read(e); }

        public void OnPointerUp(PointerEventData e) { if (e.pointerId == pointer) Release(); }

        void OnDisable() { if (pointer != int.MinValue) Release(); }

        void Release()
        {
            pointer = int.MinValue;
            if (Face != null) Face.color = rest;
            Show(0f);
            Changed?.Invoke(0f);
        }

        void Read(PointerEventData e)
        {
            float value = 1f;
            RectTransform rect = (RectTransform)transform;
            Vector2 local;
            if (Type != Kind.Button && RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out local))
            {
                Rect r = rect.rect;
                if (Type == Kind.Pedal) value = Mathf.Clamp01(Mathf.InverseLerp(r.yMin + r.height * 0.08f, r.yMin + r.height * 0.88f, local.y));
                else value = Mathf.Clamp((local.x - r.center.x) / (r.width * 0.38f), -1f, 1f);
            }
            Show(value);
            Changed?.Invoke(value);
        }

        void Show(float value)
        {
            if (Fill == null) return;
            if (Type == Kind.Pedal) Fill.anchorMax = new Vector2(1f, value);
            else Fill.anchoredPosition = new Vector2(value * ((RectTransform)transform).rect.width * 0.38f, 0f);
        }
    }

    /// <summary>Draws the stage outline.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class Minimap : MaskableGraphic
    {
        TrackLayout track;
        Vector2 middle;
        float extent = 1f;

        public void Setup(TrackLayout layout)
        {
            track = layout;
            Vector2 low = Vector2.one * float.MaxValue, high = Vector2.one * float.MinValue;
            foreach (TrackLayout.Sample s in track.Samples)
            {
                Vector2 p = new Vector2(s.Position.x, s.Position.z);
                low = Vector2.Min(low, p);
                high = Vector2.Max(high, p);
            }
            middle = (low + high) * 0.5f;
            extent = Mathf.Max(high.x - low.x, high.y - low.y);
            raycastTarget = false;
            SetVerticesDirty();
        }

        public Vector2 ToMap(Vector3 world)
        {
            Rect r = rectTransform.rect;
            return r.center + (new Vector2(world.x, world.z) - middle) * (Mathf.Min(r.width, r.height) / extent);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (track == null) return;
            const int stride = 3;
            const float half = 2.6f;
            int count = track.Samples.Length / stride;
            for (int i = 0; i < count; i++)
            {
                TrackLayout.Sample s = track.Samples[i * stride];
                Vector2 p = ToMap(s.Position), side = new Vector2(s.Right.x, s.Right.z) * half;
                vh.AddVert(p - side, color, Vector2.zero);
                vh.AddVert(p + side, color, Vector2.zero);
            }
            for (int i = 0; i < count; i++)
            {
                int a = i * 2, b = (i + 1) % count * 2;
                vh.AddTriangle(a, b, b + 1);
                vh.AddTriangle(a, b + 1, a + 1);
            }
        }
    }
}
