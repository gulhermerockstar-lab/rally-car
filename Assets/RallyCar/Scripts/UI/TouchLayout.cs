using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>
    /// Posição, tamanho e transparência dos controles da tela, com editor: arrastar move, - e + mudam o tamanho.
    /// Fica salvo no aparelho e na conta (Profile.Controls), com as opções de controle no fim do mesmo texto (ControlSettings).
    /// </summary>
    public class TouchLayout : MonoBehaviour
    {
        const float MinSize = 0.6f, MaxSize = 1.6f, MinAlpha = 0.25f;

        class Item
        {
            public string Name;
            public RectTransform Rect;
            public Vector2 Home;
            /// <summary>Lugar escolhido. O da tela pode ser outro, se aqui não couber.</summary>
            public Vector2 Want;
            public HudPlate Cover;
            public CanvasGroup Group;
        }

        readonly List<Item> items = new List<Item>();
        Item chosen;
        public float Alpha { get; private set; }
        public bool Editing { get; private set; }
        public string ChosenName { get { return chosen == null ? "" : chosen.Name; } }
        public float ChosenSize { get { return chosen == null ? 1f : chosen.Rect.localScale.x; } }
        public event System.Action Changed;

        void Awake() { Profile.Replaced += Reload; }
        void OnDestroy() { Profile.Replaced -= Reload; }
        void Reload()
        {
            ControlSettings.Adopt();
            // Quem está arrastando os botões neste instante não perde o que fez: vale o que ele salvar.
            if (!Editing) Load();
        }

        Vector2 seen;

        /// <summary>
        /// A página pode abrir com o celular em pé, e a área segura chega depois: a cada mudança de tamanho os controles voltam
        /// para o lugar escolhido e só então são trazidos para dentro da tela.
        /// </summary>
        void LateUpdate()
        {
            Vector2 now = ((RectTransform)transform).rect.size;
            if ((now - seen).sqrMagnitude < 0.25f) return;
            seen = now;
            foreach (Item i in items) Put(i);
        }

        void Put(Item i) { i.Rect.anchoredPosition = i.Want; Fit(i); }

        /// <summary>Registra um controle; o ponto de apoio vai para o centro, para girar e crescer no lugar.</summary>
        public void Add(string label, RectTransform r)
        {
            Vector2 half = new Vector2(0.5f, 0.5f), move = Vector2.Scale(half - r.pivot, r.sizeDelta);
            r.pivot = half;
            r.anchoredPosition += move;
            Item item = new Item { Name = label, Rect = r, Home = r.anchoredPosition, Want = r.anchoredPosition, Group = r.gameObject.AddComponent<CanvasGroup>() };
            RectTransform c = UiKit.Fill("Edicao", r);
            item.Cover = HudPlate.On(c, Color.clear, 24f, true);
            c.gameObject.AddComponent<LayoutHandle>().Setup(this, items.Count);
            c.gameObject.SetActive(false);
            items.Add(item);
        }

        // ------------------------------------------------------------ edição
        public void Edit(bool on)
        {
            // Uma largada pode fechar o editor sem passar pelos botões dele: o que não foi salvo volta ao que estava gravado.
            bool left = Editing && !on;
            Editing = on;
            if (left) Load();
            chosen = null;
            foreach (Item i in items) i.Cover.gameObject.SetActive(on);
            Paint();
        }

        public void Choose(int index) { chosen = items[index]; Paint(); }

        public void Drag(int index, Vector2 move)
        {
            Item i = items[index];
            i.Rect.anchoredPosition += move;
            Fit(i);
            i.Want = i.Rect.anchoredPosition;
        }

        public void Resize(float step)
        {
            if (chosen == null) return;
            chosen.Rect.localScale = Vector3.one * Mathf.Clamp(chosen.Rect.localScale.x + step, MinSize, MaxSize);
            Put(chosen);
            Paint();
        }

        public void SetAlpha(float value) { Alpha = Mathf.Clamp(value, MinAlpha, 1f); Paint(); }

        /// <summary>Não deixa um controle sair da tela.</summary>
        void Fit(Item i)
        {
            Rect area = ((RectTransform)transform).rect;
            if (area.width < 10f) return;
            Vector2 anchor = new Vector2(area.width * i.Rect.anchorMin.x, area.height * i.Rect.anchorMin.y), half = i.Rect.sizeDelta * (i.Rect.localScale.x * 0.5f), p = anchor + i.Rect.anchoredPosition;
            p.x = Mathf.Clamp(p.x, half.x, Mathf.Max(half.x, area.width - half.x));
            p.y = Mathf.Clamp(p.y, half.y, Mathf.Max(half.y, area.height - half.y));
            i.Rect.anchoredPosition = p - anchor;
        }

        void Paint()
        {
            foreach (Item i in items)
            {
                i.Group.alpha = Alpha;
                i.Cover.color = i == chosen ? new Color(1f, 0.74f, 0.24f, 0.38f) : new Color(1f, 1f, 1f, 0.08f);
                i.Cover.Border(i == chosen ? UiKit.Amber : new Color(1f, 1f, 1f, 0.75f), i == chosen ? 5f : 2.4f);
            }
            if (Changed != null) Changed();
        }

        // ------------------------------------------------------------ salvar
        public void Restore()
        {
            foreach (Item i in items)
            {
                i.Rect.anchoredPosition = i.Want = i.Home;
                i.Rect.localScale = Vector3.one;
            }
            Alpha = 1f;
            chosen = null;
            Paint();
        }

        public void Save()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            System.Text.StringBuilder s = new System.Text.StringBuilder(Alpha.ToString("0.###", c));
            foreach (Item i in items)
                s.Append('|').Append(i.Name).Append(':').Append(i.Want.x.ToString("0.#", c)).Append(':').Append(i.Want.y.ToString("0.#", c)).Append(':').Append(i.Rect.localScale.x.ToString("0.###", c));
            Profile.SaveControls(s.Append('|').Append(ControlSettings.Pack()).ToString());
        }

        /// <summary>Aplica o que foi salvo; o que não der para ler fica no padrão.</summary>
        public void Load()
        {
            Restore();
            string[] parts = Profile.Controls.Split('|');
            float v;
            if (Read(parts[0], out v)) Alpha = Mathf.Clamp(v, MinAlpha, 1f);
            for (int k = 1; k < parts.Length; k++)
            {
                string[] p = parts[k].Split(':');
                float x, y, size;
                if (p.Length != 4 || !Read(p[1], out x) || !Read(p[2], out y) || !Read(p[3], out size)) continue;
                foreach (Item i in items)
                {
                    if (i.Name != p[0]) continue;
                    i.Want = new Vector2(x, y);
                    i.Rect.localScale = Vector3.one * Mathf.Clamp(size, MinSize, MaxSize);
                    Put(i);
                }
            }
            Paint();
        }

        static bool Read(string s, out float v)
        {
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) && !float.IsInfinity(v);
        }
    }

    /// <summary>Capa que recebe o dedo durante a edição, no lugar do controle.</summary>
    public class LayoutHandle : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        TouchLayout layout;
        int index;
        public void Setup(TouchLayout owner, int item) { layout = owner; index = item; }
        public void OnPointerDown(PointerEventData e) { layout.Choose(index); }
        public void OnDrag(PointerEventData e)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            layout.Drag(index, e.delta / (canvas != null ? canvas.scaleFactor : 1f));
        }
    }

    /// <summary>Barra de valor arrastável, de 0 a 1.</summary>
    public class SlideBar : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform Level;
        /// <summary>Valor e se o dedo já soltou (hora de gravar).</summary>
        public System.Action<float, bool> Moved;
        float value;

        public float Value { get { return value; } }
        public void Set(float v) { value = Mathf.Clamp01(v); if (Level != null) Level.anchorMax = new Vector2(value, 1f); }
        public void OnPointerDown(PointerEventData e) { Read(e, false); }
        public void OnDrag(PointerEventData e) { Read(e, false); }
        public void OnPointerUp(PointerEventData e) { Read(e, true); }

        void Read(PointerEventData e, bool done)
        {
            RectTransform r = (RectTransform)transform;
            Vector2 p;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.pressEventCamera, out p)) return;
            Set((p.x - r.rect.xMin - 12f) / Mathf.Max(1f, r.rect.width - 24f));
            if (Moved != null) Moved(value, done);
        }
    }

    /// <summary>Área livre da garagem: deslizar rápido troca de carro, arrastar devagar gira a câmera.</summary>
    public class SwipeArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public System.Action<int> Swiped;
        public System.Action<float> Turned;
        Vector2 start;
        float since;

        public void OnPointerDown(PointerEventData e) { start = e.position; since = Time.unscaledTime; }
        public void OnDrag(PointerEventData e) { if (Turned != null && Time.unscaledTime - since > 0.25f) Turned(e.delta.x / Screen.height * 160f); }
        public void OnPointerUp(PointerEventData e)
        {
            float x = (e.position.x - start.x) / Screen.height, y = (e.position.y - start.y) / Screen.height;
            if (Swiped != null && Time.unscaledTime - since < 0.45f && Mathf.Abs(x) > 0.08f && Mathf.Abs(x) > Mathf.Abs(y) * 1.5f) Swiped(x < 0f ? 1 : -1);
        }
    }
}
