using UnityEngine;

namespace RallyCar
{
    public enum GearboxMode { Automatic, Manual }

    /// <summary>Jeito do motor: o aspirado vive lá em cima, o turbo espera a turbina, o diesel empurra embaixo e o V8 empurra sempre.</summary>
    public enum EngineKind { Aspirated, Turbo, Diesel, V8 }

    /// <summary>Motor, embreagem e câmbio sequencial de 6 marchas. Marcha -1 é ré e 0 é ponto morto.</summary>
    public class Drivetrain
    {
        public const float IdleRpm = 1000f;
        public const int TopGear = 6;

        const float ReverseRatio = -3.4f;
        const float RadToRpm = 60f / (2f * Mathf.PI);

        // Curvas de torque (Nm) para o giro de corte de 7200; cada carro estica e multiplica. A de referência é a que define a potência da ficha.
        static readonly float[] CurveRpm = { 0f, 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 7000f, 7600f };
        static readonly float[] Reference = { 120f, 210f, 310f, 400f, 430f, 420f, 380f, 320f, 230f };
        static readonly float[][] Curves =
        {
            new[] { 110f, 185f, 255f, 318f, 372f, 412f, 430f, 402f, 300f }, // aspirado: o torque sobe com o giro
            new[] { 105f, 180f, 310f, 420f, 445f, 430f, 388f, 322f, 225f }, // turbo, já com a pressão cheia
            new[] { 130f, 320f, 455f, 475f, 450f, 402f, 342f, 268f, 150f }, // diesel: tudo embaixo
            new[] { 190f, 290f, 372f, 418f, 430f, 415f, 374f, 318f, 225f }  // V8: gordo do começo ao fim
        };
        /// <summary>Todo motor entrega, na faixa em que se anda de pé embaixo, a mesma força média da curva de referência: muda o jeito, não a potência.</summary>
        static readonly float[] Level = Balance();

        static float[] Balance()
        {
            float[] k = new float[Curves.Length];
            for (int c = 0; c < k.Length; c++)
            {
                float mine = 0f, all = 0f;
                for (float r = 3600f; r < 7000f; r += 100f) { mine += Look(Curves[c], r); all += Look(Reference, r); }
                k[c] = all / mine;
            }
            return k;
        }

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
        /// <summary>Parte da força que só vem com a turbina cheia, e pressão que o anti-lag segura sem acelerador.</summary>
        float lag, held;
        /// <summary>Embreagem: 0 = pisada na troca, 1 = colada. Volta a colar aos poucos, sem tranco.</summary>
        float clutch = 1f;

        public EngineKind Kind { get; private set; }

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
            Kind = spec.Engine;
            lag = Kind == EngineKind.Turbo || Kind == EngineKind.Diesel ? Mathf.Clamp(0.26f * spec.Turbo, 0.10f, 0.36f) : 0f;
            held = spec.AntiLag ? 0.65f : 0f;
            Reset();
        }

        public void Reset()
        {
            Gear = 1;
            Rpm = IdleRpm;
            shiftTimer = shiftCooldown = 0f;
            OnLimiter = Hold = false;
            Boost = 0f;
            clutch = 1f;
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
            clutch = 0.3f;
            shiftCooldown = 0.55f;
            ShiftCount++;
        }

        /// <summary>
        /// Avança o motor e devolve o torque total nas rodas (Nm).
        /// O automático decide pela velocidade na estrada: patinar na neve não faz o câmbio ficar caçando marcha.
        /// </summary>
        /// <param name="brake">Pedal do freio: freando, o automático reduz mais cedo para o motor ajudar a segurar.</param>
        public float Step(float dt, float throttle, float wheelOmega, float speed, float wheelRadius, float brake = 0f)
        {
            shiftTimer = Mathf.Max(0f, shiftTimer - dt);
            shiftCooldown = Mathf.Max(0f, shiftCooldown - dt);
            if (Mode == GearboxMode.Automatic && Gear >= 1 && shiftCooldown <= 0f) AutoShift(speed, wheelRadius, throttle, brake);

            // Na troca a turbina perde um pouco do embalo; sem o pé, esvazia depressa, a não ser com anti-lag.
            float press = Mathf.Max(held, IsShifting ? Boost * 0.5f : throttle) * Mathf.Clamp01((Rpm - 1500f) / (RedlineRpm * 0.36f));
            Boost = Mathf.MoveTowards(Boost, press, dt * (press > Boost ? spool : IsShifting ? 1.5f : 4f));
            float ratio = Ratio, driven = wheelOmega * ratio * RadToRpm;
            bool open = IsShifting || Gear == 0;
            float target;
            if (open) target = Gear == 0 ? IdleRpm + throttle * (RedlineRpm - IdleRpm) : Mathf.Abs(driven);
            else target = Mathf.Max(driven, IdleRpm + throttle * 2400f); // embreagem patina na saída: o motor nunca morre
            Rpm += (Mathf.Clamp(target, IdleRpm, RedlineRpm + 250f) - Rpm) * (1f - Mathf.Exp(-dt * 18f));

            OnLimiter = !open && driven > RedlineRpm;
            cutTime = open ? 0f : OnLimiter ? cutTime + dt : Mathf.Max(0f, cutTime - dt * 0.3f);
            if (open) return 0f;
            clutch = Mathf.Min(1f, clutch + dt / Mathf.Max(0.04f, shiftTime * 1.1f));
            if (OnLimiter) return driven > RedlineRpm * 1.05f ? -EngineBrake(driven) * ratio : 0f;
            float torque = TorqueAt(Rpm) * (1f - lag * (1f - Boost)) * strength * throttle;
            if (driven > IdleRpm) torque -= EngineBrake(driven) * (1f - throttle);
            return torque * ratio * clutch;
        }

        void AutoShift(float speed, float wheelRadius, float throttle, float brake)
        {
            float roadRpm = Mathf.Abs(speed) / wheelRadius * RadToRpm * finalDrive;
            float upshift = RedlineRpm * 0.903f, downshift = RedlineRpm * 0.458f;
            // Pé embaixo ou freando: reduz antes, para o motor já estar na faixa boa (ou ajudar a segurar).
            if (throttle > 0.9f || brake > 0.3f) downshift = RedlineRpm * 0.55f;
            // Preso no corte de giro com a roda patinando: troca assim mesmo.
            if (Gear < TopGear && (roadRpm * ratios[Gear] > upshift || cutTime > 0.05f && roadRpm * ratios[Gear] > RedlineRpm * 0.72f)) { if (!Hold) ShiftUp(); }
            else if (Gear > 1 && roadRpm * ratios[Gear] < downshift && roadRpm * ratios[Gear - 1] < upshift - 700f) ShiftDown();
        }

        /// <summary>Freio-motor: motor pequeno segura menos; diesel e V8, com mais compressão e peso girando, seguram mais.</summary>
        float EngineBrake(float rpm)
        {
            return (25f + 45f * Mathf.Clamp01(rpm / RedlineRpm)) * Mathf.Min(1f, strength * 1.2f) * (Kind == EngineKind.Diesel ? 1.3f : Kind == EngineKind.V8 ? 1.15f : 1f);
        }

        /// <summary>Torque do motor no giro pedido, com a turbina cheia (Nm, para um motor de força 1).</summary>
        public float TorqueAt(float rpm) { return Look(Curves[(int)Kind], rpm * 7200f / RedlineRpm) * Level[(int)Kind]; }

        static float Look(float[] curve, float rpm)
        {
            for (int i = 1; i < CurveRpm.Length; i++)
                if (rpm <= CurveRpm[i]) return Mathf.Lerp(curve[i - 1], curve[i], (rpm - CurveRpm[i - 1]) / (CurveRpm[i] - CurveRpm[i - 1]));
            return curve[curve.Length - 1];
        }
    }
}
