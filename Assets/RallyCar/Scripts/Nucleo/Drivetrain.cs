using UnityEngine;

namespace RallyCar
{
    public enum GearboxMode { Automatic, Manual }

    /// <summary>Motor, embreagem e câmbio sequencial de 6 marchas. Marcha -1 é ré e 0 é ponto morto.</summary>
    public class Drivetrain
    {
        public const float IdleRpm = 1000f;
        public const float RedlineRpm = 7200f;
        public const int TopGear = 6;

        const float ReverseRatio = -3.4f, FinalDrive = 4.7f, ShiftTime = 0.16f;
        const float UpshiftRpm = 6500f, DownshiftRpm = 3300f;
        const float RadToRpm = 60f / (2f * Mathf.PI);

        static readonly float[] Ratios = { 0f, 3.2f, 2.25f, 1.7f, 1.33f, 1.08f, 0.9f };
        // Curva de torque de um 2.0 turbo de rally (Nm).
        static readonly float[] CurveRpm = { 0f, 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 7000f, 7600f };
        static readonly float[] CurveNm = { 120f, 210f, 310f, 400f, 430f, 420f, 380f, 320f, 230f };

        public GearboxMode Mode = GearboxMode.Automatic;
        public int Gear { get; private set; }
        public float Rpm { get; private set; }
        public bool IsShifting { get { return shiftTimer > 0f; } }
        /// <summary>True enquanto o corte de giro está atuando.</summary>
        public bool OnLimiter { get; private set; }
        /// <summary>Aumenta a cada troca, para o som e o painel reagirem.</summary>
        public int ShiftCount { get; private set; }

        float shiftTimer, shiftCooldown;

        public Drivetrain() { Reset(); }

        public void Reset()
        {
            Gear = 1;
            Rpm = IdleRpm;
            shiftTimer = shiftCooldown = 0f;
            OnLimiter = false;
        }

        public float Ratio { get { return (Gear < 0 ? ReverseRatio : Ratios[Gear]) * FinalDrive; } }

        public void ShiftUp() { SetGear(Gear + 1); }
        public void ShiftDown() { SetGear(Gear - 1); }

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
        /// Avança o motor e devolve o torque total nas rodas (Nm).
        /// O automático decide pela velocidade na estrada: patinar na neve não faz o câmbio ficar caçando marcha.
        /// </summary>
        public float Step(float dt, float throttle, float wheelOmega, float speed, float wheelRadius)
        {
            shiftTimer = Mathf.Max(0f, shiftTimer - dt);
            shiftCooldown = Mathf.Max(0f, shiftCooldown - dt);
            if (Mode == GearboxMode.Automatic && Gear >= 1 && shiftCooldown <= 0f) AutoShift(speed, wheelRadius);

            float ratio = Ratio, driven = wheelOmega * ratio * RadToRpm;
            bool open = IsShifting || Gear == 0;
            float target;
            if (open) target = Gear == 0 ? IdleRpm + throttle * (RedlineRpm - IdleRpm) : Mathf.Abs(driven);
            else target = Mathf.Max(driven, IdleRpm + throttle * 2400f); // embreagem patina na saída: o motor nunca morre
            Rpm += (Mathf.Clamp(target, IdleRpm, RedlineRpm + 250f) - Rpm) * (1f - Mathf.Exp(-dt * 18f));

            OnLimiter = !open && driven > RedlineRpm;
            if (open) return 0f;
            if (OnLimiter) return -EngineBrake(driven) * ratio;
            float torque = TorqueAt(Rpm) * throttle;
            if (driven > IdleRpm) torque -= EngineBrake(driven) * (1f - throttle);
            return torque * ratio;
        }

        void AutoShift(float speed, float wheelRadius)
        {
            float roadRpm = Mathf.Abs(speed) / wheelRadius * RadToRpm * FinalDrive;
            if (Gear < TopGear && roadRpm * Ratios[Gear] > UpshiftRpm) ShiftUp();
            else if (Gear > 1 && roadRpm * Ratios[Gear] < DownshiftRpm && roadRpm * Ratios[Gear - 1] < UpshiftRpm - 700f) ShiftDown();
        }

        static float EngineBrake(float rpm) { return 25f + 45f * Mathf.Clamp01(rpm / RedlineRpm); }

        public static float TorqueAt(float rpm)
        {
            for (int i = 1; i < CurveRpm.Length; i++)
                if (rpm <= CurveRpm[i]) return Mathf.Lerp(CurveNm[i - 1], CurveNm[i], (rpm - CurveRpm[i - 1]) / (CurveRpm[i] - CurveRpm[i - 1]));
            return CurveNm[CurveNm.Length - 1];
        }
    }
}
