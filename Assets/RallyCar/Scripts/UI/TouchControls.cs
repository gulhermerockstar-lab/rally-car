using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RallyCar
{
    /// <summary>
    /// Volante da tela: gira junto com o dedo e volta ao centro ao soltar.
    /// Guarda o número do dedo, então os pedais podem ser usados ao mesmo tempo.
    /// </summary>
    public class TouchWheel : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        /// <summary>Sensibilidade maior pede menos giro do dedo.</summary>
        static float MaxAngle { get { return 110f / ControlSettings.Sensitivity; } }
        public RectTransform Rim;

        int finger = int.MinValue;
        float angle, lastFinger;

        void OnDisable() { finger = int.MinValue; angle = 0f; TouchPad.Steer = 0f; Turn(); }

        public void OnPointerDown(PointerEventData e)
        {
            if (finger != int.MinValue) return;
            finger = e.pointerId;
            lastFinger = FingerAngle(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != finger) return;
            float a = FingerAngle(e);
            // Diferença entre dois ângulos: funciona mesmo passando por cima ou por baixo do centro.
            angle = Mathf.Clamp(angle + Mathf.DeltaAngle(lastFinger, a), -MaxAngle, MaxAngle);
            lastFinger = a;
        }

        public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) finger = int.MinValue; }

        /// <summary>Ângulo do dedo em volta do centro, positivo no sentido horário.</summary>
        float FingerAngle(PointerEventData e)
        {
            Vector2 center = RectTransformUtility.WorldToScreenPoint(null, transform.TransformPoint(((RectTransform)transform).rect.center));
            Vector2 d = e.position - center;
            return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        }

        void Update()
        {
            if (finger == int.MinValue) angle = Mathf.MoveTowards(angle, 0f, Time.unscaledDeltaTime * 520f);
            float s = angle / MaxAngle;
            TouchPad.Steer = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 1.15f);
            Turn();
        }

        void Turn() { if (Rim != null) Rim.localRotation = Quaternion.Euler(0f, 0f, -angle); }
    }

    /// <summary>Duas setas para virar. A direção anda aos poucos, como no teclado, e volta depressa ao soltar.</summary>
    public class TouchArrows : MonoBehaviour
    {
        [System.NonSerialized] public float Left, Right;
        float steer;

        void OnDisable() { Left = Right = steer = 0f; TouchPad.Steer = 0f; }

        void Update()
        {
            if (ControlSettings.Steering != TouchSteer.Buttons) return;
            float want = Mathf.Clamp(Right - Left, -1f, 1f);
            bool back = want == 0f || want * steer < 0f;
            steer = Mathf.MoveTowards(steer, want, Time.unscaledDeltaTime * 3.2f * ControlSettings.Sensitivity * (back ? 2f : 0.75f + 0.6f * Mathf.Abs(steer)));
            TouchPad.Steer = steer;
        }
    }

    /// <summary>O celular é o volante: lê a inclinação da tela e desconta a posição em que o jogador segura o aparelho.</summary>
    public class TiltSteer : MonoBehaviour
    {
        /// <summary>Graus de folga no centro e graus até virar tudo.</summary>
        const float Free = 1.5f, Full = 34f;
        float steer;

        void OnDisable() { steer = 0f; TouchPad.Steer = 0f; }
        public void Level() { ControlSettings.SetTiltLevel(Immersion.TiltAngle); }

        void Update()
        {
            float a = Mathf.DeltaAngle(ControlSettings.TiltLevel, Immersion.TiltAngle), far = Mathf.Abs(a);
            float want = far <= Free ? 0f : Mathf.Sign(a) * Mathf.Pow(Mathf.Clamp01((far - Free) / (Full / ControlSettings.Sensitivity - Free)), 1.2f);
            // Tira o tremor da mão sem atrasar a curva.
            steer += (want - steer) * (1f - Mathf.Exp(-Time.unscaledDeltaTime * 20f));
            TouchPad.Steer = steer;
        }
    }

    /// <summary>Acelerador regulável: a altura do dedo define quanto acelera. Soltar corta o acelerador.</summary>
    public class TouchThrottle : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform Level, Knob;

        int finger = int.MinValue;
        float value;

        void OnDisable() { finger = int.MinValue; value = 0f; TouchPad.Throttle = 0f; Show(); }
        public void OnPointerDown(PointerEventData e) { if (finger == int.MinValue) { finger = e.pointerId; Read(e); } }
        public void OnDrag(PointerEventData e) { if (e.pointerId == finger) Read(e); }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) { finger = int.MinValue; value = 0f; } }

        void Read(PointerEventData e)
        {
            RectTransform r = (RectTransform)transform;
            Vector2 p;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.pressEventCamera, out p)) return;
            // 6% de folga embaixo e em cima, para alcançar 0 e 100% com facilidade.
            value = Mathf.Clamp01((Mathf.InverseLerp(r.rect.yMin, r.rect.yMax, p.y) - 0.06f) / 0.84f);
        }

        void Update()
        {
            TouchPad.Throttle = Mathf.MoveTowards(TouchPad.Throttle, value, Time.unscaledDeltaTime * 6f);
            Show();
        }

        void Show()
        {
            float y = 0.06f + TouchPad.Throttle * 0.88f;
            if (Level != null) Level.anchorMax = new Vector2(1f, y);
            if (Knob != null) Knob.anchorMin = Knob.anchorMax = new Vector2(0.5f, y);
        }
    }

    /// <summary>Botão de segurar (freio, freio de mão). O valor sobe rápido, mas de forma progressiva.</summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public Action<float> Changed;
        public float Rise = 5f;
        public UnityEngine.UI.Graphic Graphic;
        public Color Idle, Active;

        int finger = int.MinValue;
        float value;

        void OnDisable() { finger = int.MinValue; value = 0f; Push(); }
        public void OnPointerDown(PointerEventData e) { if (finger == int.MinValue) finger = e.pointerId; }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) finger = int.MinValue; }

        void Update()
        {
            float target = finger == int.MinValue ? 0f : 1f;
            if (value == target) return;
            value = Mathf.MoveTowards(value, target, Time.unscaledDeltaTime * (target > 0f ? Rise : 9f));
            Push();
        }

        void Push()
        {
            if (Changed != null) Changed(value);
            if (Graphic == null) return;
            Graphic.color = Color.Lerp(Idle, Active, value);
            HudPlate plate = Graphic as HudPlate;
            if (plate != null) plate.Press(value);
        }
    }

    /// <summary>Botão de toque imediato: age quando o dedo encosta, sem esperar soltar.</summary>
    public class TapButton : MonoBehaviour, IPointerDownHandler
    {
        public Action Pressed;
        public UnityEngine.UI.Graphic Graphic;
        public Color Idle, Active;
        float flash;

        void OnDisable() { flash = 0f; Show(); }

        void Show()
        {
            if (Graphic == null) return;
            Graphic.color = Color.Lerp(Idle, Active, flash);
            HudPlate plate = Graphic as HudPlate;
            if (plate != null) plate.Press(flash);
        }

        public void OnPointerDown(PointerEventData e)
        {
            flash = 1f;
            if (Pressed != null) Pressed();
        }

        void Update()
        {
            if (flash <= 0f) return;
            flash = Mathf.Max(0f, flash - Time.unscaledDeltaTime * 5f);
            Show();
        }
    }

    /// <summary>A tela livre, atrás dos botões: arrastar gira a câmera em volta do carro.</summary>
    public class LookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        int finger = int.MinValue;
        float tapped = -9f;
        bool dragged;

        void OnDisable() { finger = int.MinValue; TouchPad.Looking = false; }
        public void OnPointerDown(PointerEventData e) { if (finger == int.MinValue) { finger = e.pointerId; dragged = false; } }
        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != finger) return;
            finger = int.MinValue;
            TouchPad.Looking = false;
            if (dragged) { tapped = -9f; return; }
            // Dois toques rápidos: a câmera volta para trás do carro.
            if (Time.unscaledTime - tapped < 0.6f) { TouchPad.Center = true; tapped = -9f; } else tapped = Time.unscaledTime;
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != finger) return;
            // Metade da altura da tela dá meia volta.
            TouchPad.Looking = TouchPad.Parked = dragged = true;
            TouchPad.Look += e.delta * (360f / Mathf.Max(1, Screen.height));
        }
    }

    /// <summary>Toque no mapa grande: devolve o ponto de 0 a 1 nos dois eixos.</summary>
    public class MapTap : MonoBehaviour, IPointerClickHandler
    {
        public Action<Vector2> Tapped;

        public void OnPointerClick(PointerEventData e)
        {
            RectTransform r = (RectTransform)transform;
            Vector2 p;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.pressEventCamera, out p)) return;
            Tapped(new Vector2(Mathf.InverseLerp(r.rect.xMin, r.rect.xMax, p.x), Mathf.InverseLerp(r.rect.yMin, r.rect.yMax, p.y)));
        }
    }
}
