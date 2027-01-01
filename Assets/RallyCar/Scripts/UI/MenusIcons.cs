using UnityEngine;
using UnityEngine.UI;

namespace RallyCar
{
    public enum Mark { None, Flag, Globe, People, Car, Pin, Gear, Expand, Back, Check, Wrench, Drop, Blocks, Dice, Coin, Lock, Again, Home, Hand, Next, Less, More, Left, Right, Sound, Boom, Play }

    /// <summary>Ícones simples dos menus, feitos de traços em um quadro de 100 por 100: nítidos em qualquer tamanho e sem imagem.</summary>
    public class MenuIcon : Sketch
    {
        Mark mark;
        float k;

        public Mark Mark { get { return mark; } set { if (mark == value) return; mark = value; SetVerticesDirty(); } }

        void Pen(float ax, float ay, float bx, float by, float half)
        {
            Line(new Vector2(ax, ay) * k, new Vector2(bx, by) * k, half * k, half * k, color);
            // Ponta redonda.
            Dot(ax, ay, half);
            Dot(bx, by, half);
        }

        void Dot(float x, float y, float radius) { Disc(new Vector2(x, y) * k, radius * k, color); }
        void Block(float x, float y, float w, float h) { Line(new Vector2(x - w * 0.5f, y) * k, new Vector2(x + w * 0.5f, y) * k, h * 0.5f * k, h * 0.5f * k, color); }
        void Tip(float ax, float ay, float bx, float by, float cx, float cy) { Triangle(new Vector2(ax, ay) * k, new Vector2(bx, by) * k, new Vector2(cx, cy) * k, color); }

        void Bow(float x, float y, float inner, float outer, float from, float to)
        {
            From(x * k, y * k);
            Arc(inner * k, outer * k, from, to, color);
            From(0f, 0f);
        }

        protected override void Draw()
        {
            k = rectTransform.rect.width / 100f;
            switch (mark)
            {
                case Mark.Flag:
                    Pen(-34f, -42f, -34f, 42f, 5f);
                    for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++) if ((i + j) % 2 == 0) Block(-19f + i * 17f, 31f - j * 17f, 17.5f, 17.5f);
                    break;
                case Mark.Globe:
                    Bow(0f, 0f, 36f, 44f, 0f, 360f);
                    Block(0f, 0f, 78f, 7f);
                    Bow(-26f, 0f, 41f, 48f, 32f, 148f);
                    Bow(26f, 0f, 41f, 48f, 212f, 328f);
                    break;
                case Mark.People:
                    Dot(-16f, 20f, 17f);
                    Bow(-16f, -36f, 0f, 30f, -90f, 90f);
                    Dot(26f, 16f, 13f);
                    Bow(28f, -36f, 0f, 22f, -40f, 90f);
                    break;
                case Mark.Car:
                    Block(0f, -6f, 88f, 24f);
                    Pen(-28f, 8f, -16f, 28f, 5f);
                    Pen(-16f, 28f, 14f, 28f, 5f);
                    Pen(14f, 28f, 30f, 8f, 5f);
                    Pen(0f, 8f, 0f, 28f, 4f);
                    Dot(-24f, -22f, 13f);
                    Dot(24f, -22f, 13f);
                    break;
                case Mark.Pin:
                    Bow(0f, 14f, 13f, 30f, -112f, 112f);
                    Tip(-28f, 4f, 28f, 4f, 0f, -44f);
                    break;
                case Mark.Gear:
                    Bow(0f, 0f, 15f, 32f, 0f, 360f);
                    for (int i = 0; i < 8; i++) { Vector2 a = Around(i * 45f, 28f), b = Around(i * 45f, 43f); Line(a * k, b * k, 8f * k, 6f * k, color); }
                    break;
                case Mark.Expand:
                    for (int i = 0; i < 4; i++)
                    {
                        float x = i % 2 == 0 ? -36f : 36f, y = i < 2 ? 32f : -32f;
                        Pen(x, y, x * 0.42f, y, 5f);
                        Pen(x, y, x, y * 0.36f, 5f);
                    }
                    break;
                case Mark.Back:
                    Pen(-36f, 0f, 36f, 0f, 6f);
                    Pen(-36f, 0f, -8f, 28f, 6f);
                    Pen(-36f, 0f, -8f, -28f, 6f);
                    break;
                case Mark.Check:
                    Pen(-36f, 0f, -12f, -26f, 7f);
                    Pen(-12f, -26f, 36f, 28f, 7f);
                    break;
                case Mark.Wrench:
                    Pen(-32f, -32f, 12f, 12f, 9f);
                    Bow(20f, 20f, 12f, 27f, 80f, 370f);
                    break;
                case Mark.Drop:
                    Bow(0f, -12f, 0f, 30f, 0f, 360f);
                    Tip(-27f, 1f, 27f, 1f, 0f, 46f);
                    break;
                case Mark.Blocks:
                    Block(-21f, 21f, 36f, 36f);
                    Block(-21f, -21f, 36f, 36f);
                    Block(21f, -21f, 36f, 36f);
                    Pen(21f, 8f, 21f, 38f, 5f);
                    Pen(6f, 23f, 36f, 23f, 5f);
                    break;
                case Mark.Dice:
                    Pen(-36f, 36f, 36f, 36f, 4f);
                    Pen(36f, 36f, 36f, -36f, 4f);
                    Pen(36f, -36f, -36f, -36f, 4f);
                    Pen(-36f, -36f, -36f, 36f, 4f);
                    Dot(-17f, 17f, 7f);
                    Dot(17f, -17f, 7f);
                    Dot(0f, 0f, 7f);
                    Dot(17f, 17f, 7f);
                    Dot(-17f, -17f, 7f);
                    break;
                case Mark.Coin:
                    Bow(0f, 0f, 34f, 46f, 0f, 360f);
                    Bow(0f, 0f, 0f, 27f, 0f, 360f);
                    break;
                case Mark.Lock:
                    Block(0f, -16f, 62f, 48f);
                    Bow(0f, 10f, 15f, 24f, -90f, 90f);
                    break;
                case Mark.Again:
                    Bow(0f, 0f, 27f, 38f, 40f, 330f);
                    Tip(-30f, 48f, -2f, 32f, -30f, 12f);
                    break;
                case Mark.Home:
                    Tip(-46f, 2f, 0f, 44f, 46f, 2f);
                    Block(-16f, -18f, 24f, 42f);
                    Block(16f, -18f, 24f, 42f);
                    Block(0f, -6f, 20f, 18f);
                    break;
                case Mark.Hand:
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 28f - i * 28f, x = i == 1 ? 16f : -16f;
                        Pen(-38f, y, 38f, y, 4f);
                        Dot(x, y, 11f);
                    }
                    break;
                case Mark.Next:
                    Tip(-36f, 32f, 4f, 0f, -36f, -32f);
                    Tip(0f, 32f, 34f, 0f, 0f, -32f);
                    Pen(38f, -28f, 38f, 28f, 4f);
                    break;
                case Mark.Less: Pen(-28f, 0f, 28f, 0f, 7f); break;
                case Mark.More: Pen(-28f, 0f, 28f, 0f, 7f); Pen(0f, -28f, 0f, 28f, 7f); break;
                case Mark.Left: Pen(14f, 32f, -16f, 0f, 8f); Pen(-16f, 0f, 14f, -32f, 8f); break;
                case Mark.Right: Pen(-14f, 32f, 16f, 0f, 8f); Pen(16f, 0f, -14f, -32f, 8f); break;
                case Mark.Sound:
                    Block(-30f, 0f, 20f, 28f);
                    Tip(-32f, 0f, 4f, 36f, 4f, -36f);
                    Bow(4f, 0f, 16f, 24f, 40f, 140f);
                    Bow(4f, 0f, 32f, 40f, 40f, 140f);
                    break;
                case Mark.Boom:
                    for (int i = 0; i < 8; i++) { Vector2 a = Around(i * 45f, i % 2 == 0 ? 46f : 34f); Line(Vector2.zero, a * k, 13f * k, 0.5f, color); }
                    break;
                case Mark.Play: Tip(-26f, 38f, 38f, 0f, -26f, -38f); break;
            }
        }
    }

    /// <summary>Encaixe das páginas na tela, entrada suave, ícones nos botões e listas de teclas.</summary>
    public partial class Menus
    {
        /// <summary>Espaço que cada página pede: em tela 4:3 ou com margens grandes ela encolhe inteira, em vez de sair da tela.</summary>
        const float NeedWidth = 1800f, NeedHeight = 1064f, Entrance = 0.16f;

        readonly System.Collections.Generic.List<RectTransform> bodies = new System.Collections.Generic.List<RectTransform>();
        Vector2 fitted;
        float entered = 1f;
        CanvasGroup fading;
        RectTransform sliding;

        /// <summary>Área de desenho de uma página, que encolhe junto com as outras.</summary>
        RectTransform Body(Transform parent)
        {
            RectTransform b = UiKit.Fill("Tela", parent);
            bodies.Add(b);
            return b;
        }

        void Fit()
        {
            Rect area = ((RectTransform)root).rect;
            Vector2 size = new Vector2(area.width, area.height);
            if (size.x < 10f || size.y < 10f || (size - fitted).sqrMagnitude < 0.25f) return;
            fitted = size;
            float k = Mathf.Min(1f, size.x / NeedWidth, size.y / NeedHeight);
            for (int i = 0; i < bodies.Count; i++)
            {
                bodies[i].localScale = new Vector3(k, k, 1f);
                bodies[i].sizeDelta = size * (1f / k - 1f);
            }
        }

        void Enter(Page next)
        {
            RectTransform r;
            if (!pages.TryGetValue(next, out r)) return;
            if (sliding != null) { sliding.anchoredPosition = Vector2.zero; fading.alpha = 1f; }
            fading = r.GetComponent<CanvasGroup>();
            sliding = (RectTransform)r.Find("Tela");
            entered = 0f;
            Slide();
        }

        void Slide()
        {
            if (entered >= 1f || fading == null) return;
            // O primeiro quadro de uma página pesada demora: o passo é limitado para a entrada não pular.
            entered = Mathf.Min(1f, entered + Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Entrance);
            float t = 1f - (1f - entered) * (1f - entered);
            fading.alpha = t;
            sliding.anchoredPosition = new Vector2(0f, (t - 1f) * 26f);
        }

        /// <summary>Põe um ícone à esquerda do texto de um botão ou, sem texto, no meio dele.</summary>
        MenuIcon Sign(Text label, Mark mark, float size)
        {
            RectTransform r = (RectTransform)label.transform.parent;
            bool alone = label.text.Length == 0;
            MenuIcon icon = Sketch.On<MenuIcon>(UiKit.Rect("Icone", r, alone ? Center : Left, alone ? 0f : 24f, 0f, size, size));
            icon.color = label.color;
            icon.Mark = mark;
            if (!alone) { label.rectTransform.offsetMin = new Vector2(24f + size, 0f); label.rectTransform.offsetMax = new Vector2(-10f, 0f); }
            r.GetComponent<TouchButton>().Carry(icon);
            return icon;
        }

        Text Press(Transform parent, Vector2 anchor, float x, float y, float width, float height, string text, int size, Color back, Mark mark, System.Action click)
        {
            Text t = Press(parent, anchor, x, y, width, height, text, size, back, click);
            Sign(t, mark, Mathf.Round(Mathf.Min(height * 0.42f, 54f)));
            return t;
        }

        /// <summary>Seta de ajuste: o desenho é menor que a área que aceita o dedo.</summary>
        void Arrow(Transform row, float x, float size, float height, int way, System.Action<int> step)
        {
            Text t = Press(row, Right, x, 0f, size, size, "", 10, Quiet, way < 0 ? Mark.Left : Mark.Right, delegate { step(way); });
            float side = 14f, tall = Mathf.Max(0f, (height - size) * 0.5f);
            t.transform.parent.GetComponent<Image>().raycastPadding = new Vector4(-side, -tall, way > 0 ? -tall : -side, -tall);
        }

        /// <summary>Título de página com o ícone em um quadro vermelho.</summary>
        Text Head(Transform parent, float x, float y, Mark mark, string text, int size)
        {
            RectTransform b = UiKit.Rect("Selo", parent, TopLeft, x, y, 68f, 68f);
            ui.Box(b, ui.Panel, UiKit.Red, false);
            MenuIcon icon = Sketch.On<MenuIcon>(UiKit.Rect("Icone", b, Center, 0f, 0f, 42f, 42f));
            icon.color = UiKit.Paper;
            icon.Mark = mark;
            return ui.Label(UiKit.Rect("Titulo", parent, TopLeft, x + 86f, y, 800f, 68f), text, size, UiKit.Paper, TextAnchor.MiddleLeft, true);
        }

        /// <summary>Lista de teclas: a tecla em âmbar e o que ela faz ao lado.</summary>
        void Keys(Transform parent, float x, float y, float width, float keyWidth, float line, int size, string[] pairs)
        {
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                float top = y - i / 2 * line;
                ui.Label(UiKit.Rect("Tecla", parent, TopLeft, x, top, keyWidth, line), pairs[i], size, UiKit.Amber, TextAnchor.MiddleLeft, true);
                ui.Label(UiKit.Rect("Faz", parent, TopLeft, x + keyWidth, top, width - keyWidth, line), pairs[i + 1], size, UiKit.Soft, TextAnchor.MiddleLeft, false);
            }
        }
    }
}
