using UnityEngine;

namespace RallyCar
{
    public enum GearboxMode { Automatic, Manual }

    /// <summary>Motor, embreagem e câmbio sequencial de 6 marchas. Marcha -1 é ré e 0 é ponto morto.</summary>
    public class Drivetrain
    {
        public const float IdleRpm = 1000f;
        public const int TopGear = 6;

        const float ReverseRatio = -3.4f;
        const float RadToRpm = 60f / (2f * Mathf.PI);

        // Curva de torque de um 2.0 turbo de rally (Nm), para o giro de corte de 7200; cada carro estica e multiplica.
        static readonly float[] CurveRpm = { 0f, 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 7000f, 7600f };
        static readonly float[] CurveNm = { 120f, 210f, 310f, 400f, 430f, 420f, 380f, 320f, 230f };

        public GearboxMode Mode = GearboxMode.Automatic;
        public int Gear { get; private set; }
        public float Rpm { get; private set; }
        public bool IsShifting { get { return shiftTimer > 0f; } }
        /// <summary>True enquanto o corte de giro está atuando.</summary>
        public bool OnLimiter { get; private set; }
        /// <summary>Segura a marcha: empinando, o automático não sobe e o motor fica cortando giro.</summary>
        public bool Hold;
        float cutTime;
        /// <summary>Aumenta a cada troca, para o som e o painel reagirem.</summary>
        public int ShiftCount { get; private set; }

        float shiftTimer, shiftCooldown;

        float[] ratios = { 0f, 3.2f, 2.25f, 1.7f, 1.33f, 1.08f, 0.9f };
        float finalDrive = 4.7f, strength = 1f, shiftTime = 0.16f, spool = 1.6f;

        /// <summary>Giro de corte do motor.</summary>
        public float RedlineRpm { get; private set; }
        /// <summary>Pressão da turbina, de 0 a 1: enche com o acelerador e o giro. Usada no som.</summary>
        public float Boost { get; private set; }

        public Drivetrain() { RedlineRpm = 7200f; Reset(); }

        public void Configure(CarSpec spec)
        {
            ratios = spec.Ratios;
            finalDrive = spec.FinalDrive;
            strength = spec.Torque;
            shiftTime = spec.ShiftTime;
            spool = spec.Spool;
            RedlineRpm = spec.Redline;
            Reset();
        }

        public void Reset()
        {
            Gear = 1;
            Rpm = IdleRpm;
            shiftTimer = shiftCooldown = 0f;
            OnLimiter = Hold = false;
            Boost = 0f;
        }

        public float Ratio { get { return (Gear < 0 ? ReverseRatio : ratios[Gear]) * finalDrive; } }

        public void ShiftUp() { SetGear(Gear + 1); }
        public void ShiftDown() { SetGear(Gear - 1); }

        public void SetGear(int gear)
        {
            gear = Mathf.Clamp(gear, -1, TopGear);
            if (gear == Gear) return;
            Gear = gear;
            shiftTimer = shiftTime;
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

            Boost = Mathf.MoveTowards(Boost, IsShifting ? 0f : throttle * Mathf.Clamp01((Rpm - 1800f) / (RedlineRpm * 0.42f)), dt * (throttle > 0.1f ? spool : 5f));
            float ratio = Ratio, driven = wheelOmega * ratio * RadToRpm;
            bool open = IsShifting || Gear == 0;
            float target;
            if (open) target = Gear == 0 ? IdleRpm + throttle * (RedlineRpm - IdleRpm) : Mathf.Abs(driven);
            else target = Mathf.Max(driven, IdleRpm + throttle * 2400f); // embreagem patina na saída: o motor nunca morre
            Rpm += (Mathf.Clamp(target, IdleRpm, RedlineRpm + 250f) - Rpm) * (1f - Mathf.Exp(-dt * 18f));

            OnLimiter = !open && driven > RedlineRpm;
            cutTime = open ? 0f : OnLimiter ? cutTime + dt : Mathf.Max(0f, cutTime - dt * 0.3f);
            if (open) return 0f;
            if (OnLimiter) return -EngineBrake(driven) * ratio;
            float torque = TorqueAt(Rpm) * strength * throttle;
            if (driven > IdleRpm) torque -= EngineBrake(driven) * (1f - throttle);
            return torque * ratio;
        }

        void AutoShift(float speed, float wheelRadius)
        {
            float roadRpm = Mathf.Abs(speed) / wheelRadius * RadToRpm * finalDrive;
            float upshift = RedlineRpm * 0.903f, downshift = RedlineRpm * 0.458f;
            // Preso no corte de giro com a roda patinando: troca assim mesmo.
            if (Gear < TopGear && (roadRpm * ratios[Gear] > upshift || cutTime > 0.25f && roadRpm * ratios[Gear] > RedlineRpm * 0.7f)) { if (!Hold) ShiftUp(); }
            else if (Gear > 1 && roadRpm * ratios[Gear] < downshift && roadRpm * ratios[Gear - 1] < upshift - 700f) ShiftDown();
        }

        /// <summary>Motor pequeno segura menos: o de uma moto não trava a roda.</summary>
        float EngineBrake(float rpm) { return (25f + 45f * Mathf.Clamp01(rpm / RedlineRpm)) * Mathf.Min(1f, strength * 1.2f); }

        public float TorqueAt(float rpm)
        {
            rpm *= 7200f / RedlineRpm;
            for (int i = 1; i < CurveRpm.Length; i++)
                if (rpm <= CurveRpm[i]) return Mathf.Lerp(CurveNm[i - 1], CurveNm[i], (rpm - CurveRpm[i - 1]) / (CurveRpm[i] - CurveRpm[i - 1]));
            return CurveNm[CurveNm.Length - 1];
        }
    }
}
