using UnityEngine;

namespace RallyCar
{
    public enum GearboxMode { Automatic, Manual }

    /// <summary>Engine, clutch and six-speed sequential gearbox. Gear -1 is reverse, 0 is neutral.</summary>
    public class Drivetrain
    {
        public const float IdleRpm = 1000f;
        public const float RedlineRpm = 7200f;
        public const int TopGear = 6;

        const float ReverseRatio = -3.4f;
        const float FinalDrive = 4.7f;
        const float ShiftTime = 0.16f;
        const float UpshiftRpm = 6500f;
        const float DownshiftRpm = 3300f;
        const float EngineInertia = 0.14f;

        static readonly float[] Ratios = { 0f, 3.2f, 2.25f, 1.7f, 1.33f, 1.08f, 0.9f };
        static readonly float[] CurveRpm = { 0f, 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 7000f, 7600f };
        static readonly float[] CurveNm = { 120f, 210f, 310f, 400f, 430f, 420f, 380f, 320f, 230f };

        public GearboxMode Mode = GearboxMode.Automatic;
        public int Gear { get; private set; }
        public float Rpm { get; private set; }
        public bool IsShifting { get { return shiftTimer > 0f; } }
        /// <summary>Increments on every gear change so audio and HUD can react.</summary>
        public int ShiftCount { get; private set; }

        float shiftTimer;
        float shiftCooldown;

        public Drivetrain() { Reset(); }

        public void Reset()
        {
            Gear = 1;
            Rpm = IdleRpm;
            shiftTimer = 0f;
            shiftCooldown = 0f;
        }

        public float Ratio { get { return RatioOf(Gear) * FinalDrive; } }

        /// <summary>Drive ratio actually connected to the wheels (zero while the clutch is open).</summary>
        public float ConnectedRatio { get { return IsShifting ? 0f : Ratio; } }

        /// <summary>Engine inertia as seen from one of the four driven wheels.</summary>
        public float InertiaPerWheel { get { float r = ConnectedRatio; return EngineInertia * r * r * 0.25f; } }

        public void ShiftUp() { if (Gear < TopGear) SetGear(Gear + 1); }
        public void ShiftDown() { if (Gear > -1) SetGear(Gear - 1); }

        public void SetGear(int gear)
        {
            gear = Mathf.Clamp(gear, -1, TopGear);
            if (gear == Gear) return;
            Gear = gear;
            shiftTimer = ShiftTime;
            shiftCooldown = 0.55f;
            ShiftCount++;
        }

        /// <summary>
        /// Advances the engine and returns total torque at the wheels.
        /// Automatic gear choice follows road speed, so wheelspin on snow does not cause gear hunting.
        /// </summary>
        public float Step(float dt, float throttle, float wheelOmega, float speed, float wheelRadius)
        {
            shiftTimer = Mathf.Max(0f, shiftTimer - dt);
            shiftCooldown = Mathf.Max(0f, shiftCooldown - dt);

            if (Mode == GearboxMode.Automatic && Gear >= 1 && shiftCooldown <= 0f) AutoShift(speed, wheelRadius);

            float ratio = ConnectedRatio;
            float target;
            if (Mathf.Abs(ratio) < 0.01f)
            {
                // Clutch open: the engine revs freely, or drops during a shift.
                target = IsShifting ? Mathf.Abs(wheelOmega * Ratio) * RadToRpm : IdleRpm + throttle * (RedlineRpm - IdleRpm);
            }
            else
            {
                // Clutch slips at launch so the engine never stalls.
                target = Mathf.Max(wheelOmega * ratio * RadToRpm, IdleRpm + throttle * 2400f);
            }
            target = Mathf.Clamp(target, IdleRpm, RedlineRpm + 250f);
            Rpm += (target - Rpm) * (1f - Mathf.Exp(-dt * 18f));

            if (Mathf.Abs(ratio) < 0.01f) return 0f;

            float drivenRpm = wheelOmega * ratio * RadToRpm;
            if (drivenRpm > RedlineRpm) return -EngineBrake(drivenRpm) * ratio; // rev limiter
            float torque = TorqueAt(Rpm) * throttle;
            if (drivenRpm > IdleRpm) torque -= EngineBrake(drivenRpm) * (1f - throttle);
            return torque * ratio;
        }

        void AutoShift(float speed, float wheelRadius)
        {
            float roadRpm = Mathf.Abs(speed) / wheelRadius * RadToRpm * FinalDrive;
            if (Gear < TopGear && roadRpm * Ratios[Gear] > UpshiftRpm) ShiftUp();
            else if (Gear > 1 && roadRpm * Ratios[Gear] < DownshiftRpm
                     && roadRpm * Ratios[Gear - 1] < UpshiftRpm - 700f) ShiftDown();
        }

        static float EngineBrake(float rpm) { return 25f + 45f * Mathf.Clamp01(rpm / RedlineRpm); }

        static float RatioOf(int gear) { return gear < 0 ? ReverseRatio : Ratios[gear]; }

        public static float TorqueAt(float rpm)
        {
            for (int i = 1; i < CurveRpm.Length; i++)
            {
                if (rpm > CurveRpm[i]) continue;
                float t = (rpm - CurveRpm[i - 1]) / (CurveRpm[i] - CurveRpm[i - 1]);
                return CurveNm[i - 1] + (CurveNm[i] - CurveNm[i - 1]) * Mathf.Max(0f, t);
            }
            return CurveNm[CurveNm.Length - 1];
        }

        const float RadToRpm = 60f / (2f * Mathf.PI);
    }
}
