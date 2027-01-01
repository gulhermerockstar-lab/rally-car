using UnityEngine;
using UnityEngine.InputSystem;

namespace RallyCar
{
    /// <summary>Comandos da tela. Os botões de toque escrevem aqui e o PlayerInput soma tudo.</summary>
    public static class TouchPad
    {
        public static float Steer, Throttle, Brake, Handbrake, Pull;
        /// <summary>De moto, o volante da tela vira direcional: para os lados vira, para baixo empina.</summary>
        public static bool Stick;
        public static bool ShiftUp, ShiftDown, NextCamera, Respawn, Pause, Lights;

        public static void Clear()
        {
            Steer = Throttle = Brake = Handbrake = Pull = 0f;
            ShiftUp = ShiftDown = NextCamera = Respawn = Pause = Lights = false;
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
        /// <summary>Faróis (tecla F).</summary>
        public bool Lights { get; private set; }
        public bool Respawn { get; private set; }
        public bool Pause { get; private set; }

        float steer, throttle, brake;

        void Awake() { ThrottleLimit = 1f; }

        /// <summary>Lê os aparelhos uma vez por quadro; quem chama é o RaceManager.</summary>
        public void Read(float dt, float speedKmh)
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            float keySteer = 0f, keyThrottle = 0f, keyBrake = 0f, hand = 0f;
            ShiftUp = ShiftDown = ToggleGearbox = NextCamera = Respawn = Pause = ToggleLine = Lights = false;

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
                Lights |= k.fKey.wasPressedThisFrame;
                Respawn |= k.rKey.wasPressedThisFrame;
                Pause |= k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame;
            }

            // Tecla é tudo ou nada: aqui ela vira um movimento suave, mais lento em alta velocidade.
            float rate = Mathf.Lerp(4.2f, 2.3f, Mathf.Clamp01(speedKmh / 130f));
            steer = Mathf.MoveTowards(steer, keySteer, dt * (keySteer == 0f || keySteer * steer < 0f ? rate * 1.9f : rate));
            throttle = Mathf.MoveTowards(throttle, keyThrottle * ThrottleLimit, dt * (keyThrottle > 0f ? 3.2f : 7f));
            brake = Mathf.MoveTowards(brake, keyBrake, dt * (keyBrake > 0f ? 3.5f : 8f));

            DriveInput d = new DriveInput { Steer = steer, Throttle = throttle, Brake = brake, Handbrake = hand, Pull = brake };
            if (g != null)
            {
                float x = g.leftStick.x.ReadValue();
                x = Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 1.5f); // mais precisão perto do centro
                if (Mathf.Abs(x) > Mathf.Abs(d.Steer)) d.Steer = x;
                d.Pull = Mathf.Max(d.Pull, Mathf.Clamp01((-g.leftStick.y.ReadValue() - 0.3f) / 0.5f));
                d.Throttle = Mathf.Max(d.Throttle, g.rightTrigger.ReadValue());
                d.Brake = Mathf.Max(d.Brake, g.leftTrigger.ReadValue());
                if (g.buttonSouth.isPressed) d.Handbrake = 1f;
                ShiftUp |= g.rightShoulder.wasPressedThisFrame;
                ShiftDown |= g.leftShoulder.wasPressedThisFrame;
                Lights |= g.dpad.down.wasPressedThisFrame;
                ToggleGearbox |= g.dpad.up.wasPressedThisFrame;
                NextCamera |= g.buttonNorth.wasPressedThisFrame;
                Respawn |= g.selectButton.wasPressedThisFrame;
                Pause |= g.startButton.wasPressedThisFrame;
            }

            if (Mathf.Abs(TouchPad.Steer) > Mathf.Abs(d.Steer)) d.Steer = TouchPad.Steer;
            d.Throttle = Mathf.Max(d.Throttle, TouchPad.Throttle);
            d.Brake = Mathf.Max(d.Brake, TouchPad.Brake);
            d.Handbrake = Mathf.Max(d.Handbrake, TouchPad.Handbrake);
            d.Pull = Mathf.Max(d.Pull, TouchPad.Pull);
            ShiftUp |= TouchPad.Take(ref TouchPad.ShiftUp);
            ShiftDown |= TouchPad.Take(ref TouchPad.ShiftDown);
            NextCamera |= TouchPad.Take(ref TouchPad.NextCamera);
            Respawn |= TouchPad.Take(ref TouchPad.Respawn);
            Pause |= TouchPad.Take(ref TouchPad.Pause);
            Lights |= TouchPad.Take(ref TouchPad.Lights);
            Drive = d;
        }
    }
}
