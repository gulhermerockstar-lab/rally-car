using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RallyCar
{
    /// <summary>
    /// Player controls. Gamepad triggers and the on-screen pedal give a fully analogue throttle;
    /// the keyboard ramps up to an adjustable limit.
    /// </summary>
    public class RallyInput : MonoBehaviour
    {
        public float Steer { get; private set; }
        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public float Handbrake { get; private set; }
        /// <summary>Maximum throttle for the keyboard, 0.2 to 1.</summary>
        public float ThrottleLimit { get; private set; } = 1f;

        public event Action ShiftUp;
        public event Action ShiftDown;
        public event Action ToggleGearbox;
        public event Action Respawn;
        public event Action ChangeCamera;
        public event Action Pause;

        InputActionMap map;
        InputAction steerKeys, steerStick, throttleKey, throttleAnalog, brakeKey, brakeAnalog, handbrake;
        float keySteer, keyThrottle, keyBrake;
        float touchSteer, touchThrottle, touchBrake, touchHandbrake;

        void Awake()
        {
            map = new InputActionMap("Rally");

            steerKeys = map.AddAction("SteerKeys", InputActionType.Value);
            steerKeys.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
            steerKeys.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow");
            steerStick = map.AddAction("SteerStick", InputActionType.Value, "<Gamepad>/leftStick/x");

            throttleKey = Button("ThrottleKey", null, "<Keyboard>/w", "<Keyboard>/upArrow");
            brakeKey = Button("BrakeKey", null, "<Keyboard>/s", "<Keyboard>/downArrow");
            throttleAnalog = map.AddAction("Throttle", InputActionType.Value, "<Gamepad>/rightTrigger");
            brakeAnalog = map.AddAction("Brake", InputActionType.Value, "<Gamepad>/leftTrigger");
            handbrake = Button("Handbrake", null, "<Keyboard>/space", "<Gamepad>/buttonSouth");

            Button("ShiftUp", () => ShiftUp?.Invoke(), "<Keyboard>/e", "<Gamepad>/rightShoulder");
            Button("ShiftDown", () => ShiftDown?.Invoke(), "<Keyboard>/q", "<Gamepad>/leftShoulder");
            Button("Gearbox", () => ToggleGearbox?.Invoke(), "<Keyboard>/t", "<Gamepad>/dpad/up");
            Button("Respawn", () => Respawn?.Invoke(), "<Keyboard>/r", "<Gamepad>/select");
            Button("Camera", () => ChangeCamera?.Invoke(), "<Keyboard>/c", "<Gamepad>/buttonNorth");
            Button("Pause", () => Pause?.Invoke(), "<Keyboard>/escape", "<Keyboard>/p", "<Gamepad>/start");
            Button("LimitUp", () => ChangeThrottleLimit(0.1f), "<Keyboard>/x", "<Keyboard>/equals", "<Keyboard>/numpadPlus");
            Button("LimitDown", () => ChangeThrottleLimit(-0.1f), "<Keyboard>/z", "<Keyboard>/minus", "<Keyboard>/numpadMinus");

            InputAction wheel = map.AddAction("LimitWheel", InputActionType.PassThrough, "<Mouse>/scroll/y");
            wheel.performed += context =>
            {
                float scroll = context.ReadValue<float>();
                if (Mathf.Abs(scroll) > 0.01f) ChangeThrottleLimit(0.1f * Mathf.Sign(scroll));
            };
        }

        InputAction Button(string actionName, Action pressed, params string[] paths)
        {
            InputAction action = map.AddAction(actionName, InputActionType.Button);
            foreach (string path in paths) action.AddBinding(path);
            if (pressed != null) action.performed += _ => pressed();
            return action;
        }

        void OnEnable() { map.Enable(); }
        void OnDisable() { map.Disable(); }
        void OnDestroy() { map.Dispose(); }

        void Update()
        {
            float dt = Time.deltaTime;

            float wanted = Mathf.Clamp(steerKeys.ReadValue<float>(), -1f, 1f);
            bool returning = Mathf.Abs(wanted) < 0.01f || wanted * keySteer < 0f;
            keySteer = Mathf.MoveTowards(keySteer, wanted, dt * (returning ? 6f : 3.2f));

            float throttleTarget = throttleKey.IsPressed() ? ThrottleLimit : 0f;
            keyThrottle = Mathf.MoveTowards(keyThrottle, throttleTarget, dt * (throttleTarget > keyThrottle ? 2.8f : 6f));
            keyBrake = Mathf.MoveTowards(keyBrake, brakeKey.IsPressed() ? 1f : 0f, dt * 5f);

            float stick = steerStick.ReadValue<float>();
            stick = Mathf.Sign(stick) * Mathf.Pow(Mathf.Abs(stick), 1.4f); // finer control near the centre

            Steer = Strongest(Strongest(keySteer, stick), touchSteer);
            Throttle = Mathf.Max(keyThrottle, Mathf.Max(throttleAnalog.ReadValue<float>(), touchThrottle));
            Brake = Mathf.Max(keyBrake, Mathf.Max(brakeAnalog.ReadValue<float>(), touchBrake));
            Handbrake = Mathf.Max(handbrake.IsPressed() ? 1f : 0f, touchHandbrake);
        }

        static float Strongest(float a, float b) { return Mathf.Abs(a) >= Mathf.Abs(b) ? a : b; }

        public void ChangeThrottleLimit(float delta)
        {
            ThrottleLimit = Mathf.Clamp(Mathf.Round((ThrottleLimit + delta) * 10f) / 10f, 0.2f, 1f);
        }

        // On-screen controls feed the same values.
        public void SetTouchSteer(float v) { touchSteer = Mathf.Clamp(v, -1f, 1f); }
        public void SetTouchThrottle(float v) { touchThrottle = Mathf.Clamp01(v); }
        public void SetTouchBrake(float v) { touchBrake = Mathf.Clamp01(v); }
        public void SetTouchHandbrake(float v) { touchHandbrake = Mathf.Clamp01(v); }
        public void PressShiftUp() { ShiftUp?.Invoke(); }
        public void PressShiftDown() { ShiftDown?.Invoke(); }
        public void PressCamera() { ChangeCamera?.Invoke(); }
        public void PressRespawn() { Respawn?.Invoke(); }

        public void ReleaseTouch()
        {
            touchSteer = touchThrottle = touchBrake = touchHandbrake = 0f;
        }
    }
}
