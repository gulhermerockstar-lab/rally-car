using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>Linha de ajuste nos menus: esquerda e direita mudam o valor, sem precisar mirar nas setas.</summary>
    public class StepRow : Selectable, IPointerClickHandler
    {
        public System.Action<int> Step;
        /// <summary>Tocar na linha, fora das setas, também passa para o próximo valor.</summary>
        public bool Tap;

        public void OnPointerClick(PointerEventData e) { if (Tap && IsInteractable()) Step(1); }
    }

    /// <summary>
    /// Menus pelo teclado e pelo controle. Setas ou direcional andam entre os botões, Enter ou A confirma, Esc ou B volta,
    /// Tab passa por todos e os botões de ombro trocam de carro, de mapa ou de aba. Com o mouse ou o dedo, a moldura some.
    /// </summary>
    public partial class Menus
    {
        Selectable focus;
        RectTransform frame;
        readonly Dictionary<Page, Selectable> last = new Dictionary<Page, Selectable>();
        readonly List<Selectable> found = new List<Selectable>();
        Vector2Int held;
        float again, aimWait;
        Vector2 aim;

        void Navigate()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            if (frame != null && Pointer.current != null && Pointer.current.press.wasPressedThisFrame) Focus(null);
            bool cycle = k != null && k.tabKey.wasPressedThisFrame;
            if (cycle) Cycle(k.shiftKey.isPressed ? -1 : 1);
            Vector2Int way = Vector2Int.zero;
            if (k != null)
            {
                way.y = (k.upArrowKey.isPressed ? 1 : 0) - (k.downArrowKey.isPressed ? 1 : 0);
                // Na garagem e nos mapas, esquerda e direita do teclado trocam de carro e de mapa; nas linhas de ajuste, o valor.
                if (page != Page.Garage && page != Page.Maps || focus is StepRow) way.x = (k.rightArrowKey.isPressed ? 1 : 0) - (k.leftArrowKey.isPressed ? 1 : 0);
            }
            if (g != null)
            {
                Vector2 s = g.leftStick.ReadValue();
                if (page == Page.World) { Aim(s); s = Vector2.zero; }
                if (g.dpad.up.isPressed || s.y > 0.55f) way.y = 1; else if (g.dpad.down.isPressed || s.y < -0.55f) way.y = -1;
                if (g.dpad.right.isPressed || s.x > 0.55f) way.x = 1; else if (g.dpad.left.isPressed || s.x < -0.55f) way.x = -1;
                int shoulder = (g.rightShoulder.wasPressedThisFrame ? 1 : 0) - (g.leftShoulder.wasPressedThisFrame ? 1 : 0);
                if (shoulder != 0) Shoulder(shoulder);
                if (page == Page.Garage || page == Page.Workshop || page == Page.Parts || page == Page.Creator)
                {
                    float turn = g.rightStick.x.ReadValue();
                    if (Mathf.Abs(turn) > 0.15f) race.CameraRig.Spin += turn * 130f * Time.unscaledDeltaTime;
                }
                if (g.buttonEast.wasPressedThisFrame) { if (page == Page.Pause) race.SetPaused(false); else Back(); return; }
            }
            if (way.y != 0) way.x = 0;
            if (way != held) { held = way; again = Time.unscaledTime + 0.42f; if (way != Vector2Int.zero) Step(way); }
            else if (way != Vector2Int.zero && Time.unscaledTime >= again) { again = Time.unscaledTime + 0.10f; Step(way); }
            if (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) || g != null && g.buttonSouth.wasPressedThisFrame) Press();
        }

        bool Alive { get { return focus != null && focus.IsActive() && focus.IsInteractable(); } }

        void Step(Vector2Int way)
        {
            if (!Alive) { Focus(First()); return; }
            StepRow row = focus as StepRow;
            if (way.x != 0 && row != null) { row.Step(way.x); return; }
            Selectable next = Beside(way);
            if (next != null) Focus(next);
        }

        /// <summary>
        /// O vizinho nesta direção: conta a distância entre as bordas, e sair da linha pesa o dobro. A busca da Unity usa o
        /// centro de cada peça e pulava as linhas largas das opções.
        /// </summary>
        Selectable Beside(Vector2Int way)
        {
            List();
            Vector2 low, high, a, b;
            Edges(focus, out low, out high);
            Selectable best = null;
            float least = float.MaxValue;
            for (int i = 0; i < found.Count; i++)
            {
                if (found[i] == focus) continue;
                Edges(found[i], out a, out b);
                Vector2 to = (a + b - low - high) * 0.5f;
                bool side = way.x != 0;
                float ahead = side ? to.x * way.x : to.y * way.y, gap = side ? way.x > 0 ? a.x - high.x : low.x - b.x : way.y > 0 ? a.y - high.y : low.y - b.y;
                float off = side ? Mathf.Max(0f, a.y - high.y, low.y - b.y) : Mathf.Max(0f, a.x - high.x, low.x - b.x);
                if (ahead <= 0f || gap < -0.25f * (side ? high.x - low.x : high.y - low.y)) continue;
                float cost = Mathf.Max(0f, gap) + off * 2f + Mathf.Abs(side ? to.y : to.x) * 0.05f;
                if (cost >= least) continue;
                least = cost;
                best = found[i];
            }
            return best;
        }

        static void Edges(Selectable s, out Vector2 low, out Vector2 high)
        {
            RectTransform r = (RectTransform)s.transform;
            Rect area = r.rect;
            low = r.TransformPoint(new Vector3(area.xMin, area.yMin, 0f));
            high = r.TransformPoint(new Vector3(area.xMax, area.yMax, 0f));
        }

        void Press()
        {
            if (!Alive) { Focus(First()); return; }
            StepRow row = focus as StepRow;
            if (row != null) row.Step(1);
            else ExecuteEvents.Execute(focus.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
        }

        /// <summary>O que estava marcado na última vez nesta página ou, na primeira, o botão do alto.</summary>
        Selectable First()
        {
            Selectable s;
            if (last.TryGetValue(page, out s) && s != null && s.IsActive() && s.IsInteractable()) return s;
            List();
            return found.Count > 0 ? found[0] : null;
        }

        void List()
        {
            found.Clear();
            RectTransform r;
            if (!pages.TryGetValue(page, out r)) return;
            r.GetComponentsInChildren(false, found);
            for (int i = found.Count - 1; i >= 0; i--) if (found[i].navigation.mode == Navigation.Mode.None || !found[i].IsInteractable()) found.RemoveAt(i);
        }

        void Cycle(int way)
        {
            if (!Alive) { Focus(First()); return; }
            List();
            if (found.Count > 0) Focus(found[(found.IndexOf(focus) + way + found.Count) % found.Count]);
        }

        void Focus(Selectable s)
        {
            focus = s;
            if (s != null) last[page] = s;
            if (frame == null)
            {
                if (s == null) return;
                frame = UiKit.Fill("Foco", s.transform);
                ui.Box(frame, ui.Frame, UiKit.Amber, false);
            }
            frame.gameObject.SetActive(s != null);
            if (s == null) return;
            frame.SetParent(s.transform, false);
            frame.SetAsLastSibling();
            frame.offsetMin = Vector2.one * -(6f + UiKit.HaloSpace);
            frame.offsetMax = Vector2.one * (6f + UiKit.HaloSpace);
        }

        void Shoulder(int way)
        {
            if (page == Page.Garage) TurnCar(way);
            else if (page == Page.Maps) PickMap((shownMap + way + MapInfo.All.Length) % MapInfo.All.Length);
            else if (page == Page.Options) OpenTab((tab + way + tabs.Length) % tabs.Length);
        }

        /// <summary>No mapa grande, o analógico escolhe o lugar; A em "IR PARA LÁ" confirma.</summary>
        void Aim(Vector2 stick)
        {
            if (stick.sqrMagnitude < 0.06f) { aimWait = 0f; return; }
            if (!picked && aimWait <= 0f) { Vector3 p = race.Player.transform.position; aim = OnMap(p.x, p.z); }
            else if (aimWait <= 0f) aim = OnMap(chosen.x, chosen.y);
            aim += stick * (0.30f * Time.unscaledDeltaTime);
            aim = new Vector2(Mathf.Clamp01(aim.x), Mathf.Clamp01(aim.y));
            aimWait += Time.unscaledDeltaTime;
            if (aimWait < 0.12f) return;
            aimWait = 0.01f;
            PickPlace(aim);
            if (focus == null) Focus(goLabel.transform.parent.GetComponent<Selectable>());
        }

        /// <summary>Liga uma linha de ajuste ao teclado e ao controle; as setas dela continuam valendo para mouse e dedo.</summary>
        StepRow Row(RectTransform r, System.Action<int> step)
        {
            StepRow s = r.gameObject.AddComponent<StepRow>();
            s.transition = Selectable.Transition.None;
            s.Step = step;
            Button[] inside = r.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < inside.Length; i++) inside[i].navigation = new Navigation { mode = Navigation.Mode.None };
            return s;
        }
    }
}
