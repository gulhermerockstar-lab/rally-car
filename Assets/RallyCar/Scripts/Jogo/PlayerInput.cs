using UnityEngine;
using UnityEngine.InputSystem;

namespace RallyCar
{
    /// <summary>Comandos da tela. Os botões de toque escrevem aqui e o PlayerInput soma tudo.</summary>
    public static class TouchPad
    {
        public static float Steer, Throttle, Brake, Handbrake;
        public static bool ShiftUp, ShiftDown, NextCamera, Respawn, Pause, Map;
        /// <summary>Dedo ou mouse arrastando a câmera: graus andados desde o último quadro, e se continua encostado.</summary>
        public static Vector2 Look;
        public static bool Looking;
        /// <summary>A câmera foi deixada virada pelo dedo ou mouse: fica ali até dois toques ou a troca de câmera. Center pede a volta.</summary>
        public static bool Parked, Center;

        public static void Clear()
        {
            Steer = Throttle = Brake = Handbrake = 0f;
            ShiftUp = ShiftDown = NextCamera = Respawn = Pause = Map = Looking = false;
            Look = Vector2.zero;
        }

        public static bool Take(ref bool flag)
        {
            bool v = flag;
            flag = false;
            return v;
        }
    }

    /// <summary>Junta teclado, controle e toque em um só comando, com direção e pedais progressivos no teclado.</summary>
    public class PlayerInput : MonoBehaviour
    {
        /// <summary>Limite do acelerador no teclado (Z diminui, X aumenta): acelerador regulável.</summary>
        public float ThrottleLimit { get; private set; }
        public DriveInput Drive { get; private set; }
        public bool ShiftUp { get; private set; }
        public bool ShiftDown { get; private set; }
        public bool ToggleGearbox { get; private set; }
        public bool NextCamera { get; private set; }
        /// <summary>Troca o traçado ideal (tecla L).</summary>
        public bool ToggleLine { get; private set; }
        /// <summary>Abre o mapa para escolher um lugar (tecla M).</summary>
        public bool Map { get; private set; }
        public bool Respawn { get; private set; }
        /// <summary>Segurado, mostra a frente do carro (tecla V ou apertar o analógico direito).</summary>
        public bool Front { get; private set; }
        /// <summary>Analógico direito: gira a câmera.</summary>
        public Vector2 Look { get; private set; }
        public bool Pause { get; private set; }

        /// <summary>Com um menu aberto, o controle navega nele (UI/MenusFocus.cs) e não dirige; só o botão de pausa continua valendo.</summary>
        public static bool InMenu;

        float steer, throttle, brake;

        void Awake() { ThrottleLimit = 1f; }

        /// <summary>Lê os aparelhos uma vez por quadro; quem chama é o RaceManager.</summary>
        public void Read(float dt, float speedKmh)
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            float keySteer = 0f, keyThrottle = 0f, keyBrake = 0f, hand = 0f;
            ShiftUp = ShiftDown = ToggleGearbox = NextCamera = Respawn = Pause = ToggleLine = Map = Front = false;
            Look = Vector2.zero;

            if (k != null)
            {
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) keySteer -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) keySteer += 1f;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) keyThrottle = 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) keyBrake = 1f;
                if (k.spaceKey.isPressed) hand = 1f;
                if (k.zKey.isPressed) ThrottleLimit = Mathf.Max(0.2f, ThrottleLimit - dt * 0.6f);
                if (k.xKey.isPressed) ThrottleLimit = Mathf.Min(1f, ThrottleLimit + dt * 0.6f);
                ShiftUp |= k.eKey.wasPressedThisFrame;
                ShiftDown |= k.qKey.wasPressedThisFrame;
                ToggleGearbox |= k.tKey.wasPressedThisFrame;
                NextCamera |= k.cKey.wasPressedThisFrame;
                ToggleLine |= k.lKey.wasPressedThisFrame;
                Map |= k.mKey.wasPressedThisFrame;
                Front |= k.vKey.isPressed;
                Respawn |= k.rKey.wasPressedThisFrame;
                Pause |= k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame;
            }

            // Tecla é tudo ou nada: aqui ela vira um movimento suave, mais lento em alta velocidade. Um toque curto corrige
            // pouco; segurando, a direção ganha embalo. Trocar de lado ou soltar volta depressa.
            float rate = Mathf.Lerp(4.4f, 2.3f, Mathf.Clamp01(speedKmh / 130f)) * ControlSettings.Sensitivity;
            bool back = keySteer == 0f || keySteer * steer < 0f;
            steer = Mathf.MoveTowards(steer, keySteer, dt * rate * (back ? 1.9f : 0.72f + 0.55f * Mathf.Abs(steer)));
            throttle = Mathf.MoveTowards(throttle, keyThrottle * ThrottleLimit, dt * (keyThrottle > 0f ? 3.2f : 7f));
            brake = Mathf.MoveTowards(brake, keyBrake, dt * (keyBrake > 0f ? 3.5f : 8f));

            DriveInput d = new DriveInput { Steer = steer, Throttle = throttle, Brake = brake, Handbrake = hand };
            if (g != null && InMenu) Pause |= g.startButton.wasPressedThisFrame;
            else if (g != null)
            {
                float x = ControlSettings.Stick(g.leftStick.x.ReadUnprocessedValue());
                if (Mathf.Abs(x) > Mathf.Abs(d.Steer)) d.Steer = x;
                d.Throttle = Mathf.Max(d.Throttle, ControlSettings.Trigger(g.rightTrigger.ReadValue()));
                d.Brake = Mathf.Max(d.Brake, ControlSettings.Trigger(g.leftTrigger.ReadValue()));
                if (g.buttonSouth.isPressed) d.Handbrake = 1f;
                ShiftUp |= g.rightShoulder.wasPressedThisFrame;
                ShiftDown |= g.leftShoulder.wasPressedThisFrame;
                Map |= g.dpad.down.wasPressedThisFrame;
                Front |= g.rightStickButton.isPressed;
                Look = g.rightStick.ReadValue();
                if (Look.sqrMagnitude < 0.0225f) Look = Vector2.zero;
                ToggleLine |= g.dpad.left.wasPressedThisFrame;
                ToggleGearbox |= g.dpad.up.wasPressedThisFrame;
                NextCamera |= g.buttonNorth.wasPressedThisFrame;
                Respawn |= g.selectButton.wasPressedThisFrame;
                Pause |= g.startButton.wasPressedThisFrame;
            }

            if (Mathf.Abs(TouchPad.Steer) > Mathf.Abs(d.Steer)) d.Steer = TouchPad.Steer;
            d.Throttle = Mathf.Max(d.Throttle, TouchPad.Throttle);
            d.Brake = Mathf.Max(d.Brake, TouchPad.Brake);
            d.Handbrake = Mathf.Max(d.Handbrake, TouchPad.Handbrake);
            ShiftUp |= TouchPad.Take(ref TouchPad.ShiftUp);
            ShiftDown |= TouchPad.Take(ref TouchPad.ShiftDown);
            NextCamera |= TouchPad.Take(ref TouchPad.NextCamera);
            Respawn |= TouchPad.Take(ref TouchPad.Respawn);
            Pause |= TouchPad.Take(ref TouchPad.Pause);
            Map |= TouchPad.Take(ref TouchPad.Map);
            Drive = d;
        }
    }
}
