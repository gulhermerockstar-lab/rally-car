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
        const float MaxAngle = 110f;
        public RectTransform Rim, Bars;
        public GameObject Hint;

        int finger = int.MinValue;
        float angle, lastFinger, pull;

        void OnDisable() { finger = int.MinValue; angle = pull = 0f; TouchPad.Steer = TouchPad.Pull = 0f; Turn(); }

        public void OnPointerDown(PointerEventData e)
        {
            if (finger != int.MinValue) return;
            finger = e.pointerId;
            lastFinger = FingerAngle(e);
            if (TouchPad.Stick) Push(e);
        }

        /// <summary>Direcional da moto: distância do dedo ao centro, para os lados e para baixo.</summary>
        void Push(PointerEventData e)
        {
            RectTransform r = (RectTransform)transform;
            Vector2 center = RectTransformUtility.WorldToScreenPoint(null, transform.TransformPoint(r.rect.center)), d = (e.position - center) / Mathf.Max(1f, r.rect.width * 0.5f * transform.lossyScale.x);
            angle = Mathf.Clamp(d.x / 0.8f, -1f, 1f) * MaxAngle;
            pull = Mathf.Clamp01((-d.y - 0.28f) / 0.42f);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != finger) return;
            if (TouchPad.Stick) { Push(e); return; }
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
            if (finger == int.MinValue) { angle = Mathf.MoveTowards(angle, 0f, Time.unscaledDeltaTime * 520f); pull = 0f; }
            TouchPad.Pull = TouchPad.Stick ? Mathf.MoveTowards(TouchPad.Pull, pull, Time.unscaledDeltaTime * 6f) : 0f;
            float s = angle / MaxAngle;
            TouchPad.Steer = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 1.15f);
            Turn();
        }

        void Turn()
        {
            if (Rim == null || Bars == null) return;
            bool stick = TouchPad.Stick;
            if (Bars.gameObject.activeSelf != stick || Rim.gameObject.activeSelf == stick)
            {
                Rim.gameObject.SetActive(!stick);
                Bars.gameObject.SetActive(stick);
                Hint.SetActive(stick);
            }
            if (!stick) { Rim.localRotation = Quaternion.Euler(0f, 0f, -angle); return; }
            // O guidão desce junto com o dedo quando o piloto puxa.
            Bars.localRotation = Quaternion.Euler(0f, 0f, -angle * 0.35f);
            Bars.anchoredPosition = new Vector2(0f, -70f * TouchPad.Pull);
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
            if (Graphic != null) Graphic.color = Color.Lerp(Idle, Active, value);
        }
    }

    /// <summary>Botão de toque imediato: age quando o dedo encosta, sem esperar soltar.</summary>
    public class TapButton : MonoBehaviour, IPointerDownHandler
    {
        public Action Pressed;
        public UnityEngine.UI.Graphic Graphic;
        public Color Idle, Active;
        float flash;

        void OnDisable() { flash = 0f; if (Graphic != null) Graphic.color = Idle; }

        public void OnPointerDown(PointerEventData e)
        {
            flash = 1f;
            if (Pressed != null) Pressed();
        }

        void Update()
        {
            if (flash <= 0f) return;
            flash = Mathf.Max(0f, flash - Time.unscaledDeltaTime * 5f);
            if (Graphic != null) Graphic.color = Color.Lerp(Idle, Active, flash);
        }
    }
}
