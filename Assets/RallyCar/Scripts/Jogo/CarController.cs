using System;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Carro de rally 4x4 com Rigidbody e WheelCollider: suspensão, transferência de peso, câmbio, ABS,
    /// controle de tração leve, barras estabilizadoras e aderência que muda com a superfície.
    /// Jogador e adversários usam exatamente este mesmo componente.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class CarController : MonoBehaviour
    {
        /// <summary>Estado de cada roda, lido pelos efeitos, sons e rastros.</summary>
        public struct WheelState
        {
            public bool Grounded;
            public Vector3 Point, Normal;
            public float Slide;        // velocidade de escorregamento no chão (m/s)
            public Surface Surface;
        }

        [Header("Rodas: frente-esq, frente-dir, trás-esq, trás-dir")]
        public WheelCollider[] Wheels = new WheelCollider[4];
        public Transform[] WheelVisuals = new Transform[4];
        public Transform SteeringWheel;

        /// <summary>Caixas da carroceria e da cabine; as medidas vêm da ficha.</summary>
        public BoxCollider LowerBox, CabinBox;

        [Header("Motor e freios")]
        [Range(0.5f, 2f)] public float Power = 1f;
        [Range(0f, 1f)] public float TractionControl = 0.65f;

        [Header("Direção")]
        [Range(0f, 1f)] public float CounterSteer = 0.5f;

        /// <summary>Ficha do carro: massa, motor, tração, suspensão e medidas.</summary>
        public CarSpec Spec { get; private set; }
        /// <summary>Altura da carroceria escolhida na personalização.</summary>
        public float Raise { get; private set; }

        public DriveInput Input;
        /// <summary>Falso na largada e depois da chegada: o carro fica freado e o motor só acelera em falso.</summary>
        public bool Engaged;

        public readonly Drivetrain Drivetrain = new Drivetrain();
        public readonly WheelState[] States = new WheelState[4];

        public Rigidbody Body { get; private set; }
        public float ForwardSpeed { get; private set; }
        public float SpeedKmh { get { return Mathf.Abs(ForwardSpeed) * 3.6f; } }
        /// <summary>Ângulo entre para onde o carro aponta e para onde ele anda, em graus.</summary>
        public float SlipAngle { get; private set; }
        public int GroundedWheels { get; private set; }
        public float RoadDistance { get; private set; }
        public float RoadLateral { get; private set; }
        /// <summary>Acelerador e freio reais, já considerando a ré automática.</summary>
        public float EffectiveThrottle { get; private set; }
        public float EffectiveBrake { get; private set; }
        /// <summary>Batida: velocidade do impacto em m/s e ponto.</summary>
        public event Action<float, Vector3> Impact;
        /// <summary>Batida que amassa: ponto, para onde empurrou a lataria e a mudança de velocidade em m/s.</summary>
        public event Action<Vector3, Vector3, float> Crash;
        /// <summary>Estado do carro, de 1 (inteiro) a 0: o motor de um carro batido perde até 15% da força.</summary>
        public float Health { get; private set; } = 1f;
        /// <summary>Quanto a frente e a traseira encurtaram, em metros: a caixa de colisão acompanha a lataria.</summary>
        float crushFront, crushRear, crooked;
        readonly float[] bend = new float[4];

        TrackLayout track;
        float steer;
        readonly float[] spin = new float[4];
        readonly float[] travel = new float[4];
        readonly int[] grip = { -1, -1, -1, -1 };

        float frontBrake, rearBrake, handbrake;

        // ------------------------------------------------------------ moto
        /// <summary>Peça que carrega o desenho: na moto ela inclina na curva e empina; no carro fica parada.</summary>
        public Transform Pose;
        /// <summary>Quanto a frente da moto está no alto, em graus.</summary>
        public float Lift { get; private set; }
        /// <summary>Inclinação da moto na curva, em graus, positiva para a direita.</summary>
        public float Lean { get; private set; }
        float liftRate, dive, acceleration, lastForward, wobble;
        Vector3 steerHead, steerAxis;

        /// <summary>
        /// Empinar: direcional puxado para baixo e acelerador. A frente sobe até o ponto de equilíbrio e fica balançando ali;
        /// soltar qualquer um dos dois deixa cair.
        /// </summary>
        void Wheelie(float dt)
        {
            acceleration = Mathf.Lerp(acceleration, (ForwardSpeed - lastForward) / dt, 0.15f);
            lastForward = ForwardSpeed;
            float target = 0f;
            bool mine = Input.Pull > 0.2f && EffectiveThrottle > 0.2f && Engaged && Drivetrain.Gear > 0 && ForwardSpeed > 1.5f;
            if (Input.Lift > 0f) target = Input.Lift;
            else if (GroundedWheels < 2) target = Lift;
            else if (mine)
            {
                // Muito rápido, o vento segura a frente.
                float top = Spec.Shape.Lift * Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(45f, 85f, ForwardSpeed));
                wobble += dt;
                target = top * Mathf.Lerp(0.6f, 1f, Input.Pull) * Mathf.Lerp(0.6f, 1f, EffectiveThrottle) + 2.2f * Mathf.Sin(wobble * 2.3f) + 1.2f * Mathf.Sin(wobble * 5.1f);
            }
            // Arrancada forte alivia a frente sozinha.
            else if (EffectiveThrottle > 0.9f && Drivetrain.Gear > 0 && Drivetrain.Gear < 3 && ForwardSpeed > 2f) target = Mathf.Clamp((acceleration - 5f) * 1.6f, 0f, 8f);
            bool rising = target > Lift;
            liftRate = Mathf.MoveTowards(liftRate, Mathf.Clamp((target - Lift) * (rising ? 3.4f : 5f), -150f, 100f), dt * (rising ? 300f : 480f));
            Lift += liftRate * dt;
            if (Lift <= 0f) { Lift = 0f; liftRate = Mathf.Max(0f, liftRate); }
            Drivetrain.Hold = Lift > 8f;
            // Freada forte: a traseira alivia.
            dive = Mathf.Lerp(dive, GroundedWheels > 1 && Lift < 1f ? Mathf.Clamp((-acceleration - 6f) * 0.9f, 0f, 9f) : 0f, 1f - Mathf.Exp(-dt * 7f));
        }

        /// <summary>A moto deixa um rastro só, no meio; com a frente no alto, só a roda de trás marca o chão.</summary>
        void OneTrack()
        {
            Vector3 right = Body.rotation * Vector3.right;
            for (int i = 0; i < 4; i++)
            {
                WheelState s = States[i];
                s.Point += right * (i % 2 == 0 ? Spec.HalfTrack : -Spec.HalfTrack);
                if (i < 2 && Lift > 5f) s.Grounded = false;
                States[i] = s;
            }
        }

        /// <summary>Posição das peças da moto: corpo inclinado, garfo virado e rodas girando.</summary>
        void Posture(float dt)
        {
            BikeShape b = Spec.Shape;
            float yaw = Vector3.Dot(Body.angularVelocity, Body.rotation * Vector3.up), most = b.Style == BikeShape.Kind.Sport || b.Style == BikeShape.Kind.Grand ? 58f : 47f;
            float want = GroundedWheels < 2 ? Lean * 0.9f : Mathf.Clamp(Mathf.Atan2(ForwardSpeed * yaw, 9.81f) * Mathf.Rad2Deg, -most, most) * (1f - 0.5f * Mathf.Clamp01(Lift / 50f));
            Lean = Mathf.Lerp(Lean, want, 1f - Mathf.Exp(-dt * 8f));
            Quaternion roll = Quaternion.Euler(0f, 0f, -Lean), pitch = Quaternion.Euler(dive - Lift, 0f, 0f);
            // Empina em volta do eixo de trás; na freada, em volta do da frente.
            Vector3 about = Lift > dive ? new Vector3(0f, b.RearRadius, Spec.RearAxle) : new Vector3(0f, b.FrontRadius, Spec.FrontAxle);
            // Deitada, a moto apoia no ombro do pneu, que é mais baixo que o meio.
            float shoulder = b.RearTyre * 0.45f * (1f - Mathf.Cos(Lean * Mathf.Deg2Rad));
            Pose.localPosition = roll * (about - pitch * about) + Vector3.up * shoulder;
            Pose.localRotation = roll * pitch;

            float turn = steer * Mathf.Lerp(0.38f, 0.22f, Mathf.Clamp01(Mathf.Abs(ForwardSpeed) / 12f)), ease = 1f - Mathf.Exp(-30f * dt);
            Quaternion bars = Quaternion.AngleAxis(turn, steerAxis);
            for (int i = 0; i < 4; i += 2)
            {
                WheelCollider w = Wheels[i];
                float radius = i == 0 ? b.FrontRadius : b.RearRadius, drop = (travel[i] + travel[i + 1]) * 0.5f * w.suspensionDistance;
                // No ar e empinando, o garfo estica só um pouco.
                float y = Mathf.Clamp(w.transform.localPosition.y - drop - w.radius, -0.05f, 0.05f) + radius;
                spin[i] = Mathf.Repeat(spin[i] + w.rpm * w.radius / radius * 6f * dt, 360f);
                Vector3 p = new Vector3(0f, y, i == 0 ? Spec.FrontAxle : Spec.RearAxle);
                spin[i + 1] = Mathf.Lerp(spin[i + 1], p.y, ease);
                p.y = spin[i + 1];
                if (i == 0) p = steerHead + bars * (p - steerHead);
                WheelVisuals[i].localPosition = p;
                WheelVisuals[i].localRotation = (i == 0 ? bars : Quaternion.identity) * Quaternion.Euler(spin[i], 0f, 0f);
            }
            WheelVisuals[1].localPosition = steerHead - bars * steerHead;
            WheelVisuals[1].localRotation = bars;
            // O piloto cai um pouco mais para dentro da curva do que a moto.
            Quaternion sway = Riding ? Quaternion.Euler(0f, turn * 0.5f, -Lean * 0.14f) : Quaternion.identity;
            Vector3 seat = new Vector3(0f, b.Peg.y + 0.2f, b.Hip.z);
            WheelVisuals[3].localPosition = seat - sway * seat;
            WheelVisuals[3].localRotation = sway;
        }

        /// <summary>Falso na garagem: a moto fica no cavalete, sem piloto.</summary>
        public bool Riding = true;

        /// <summary>Aplica a ficha do carro ao Rigidbody, às rodas e ao motor.</summary>
        public void Configure(CarSpec spec, float raise)
        {
            Spec = spec;
            Raise = raise;
            Body = GetComponent<Rigidbody>();
            Body.mass = spec.Mass;
            Body.centerOfMass = new Vector3(0f, spec.MassHeight, (spec.FrontAxle + spec.RearAxle) * 0.5f + 0.06f);
            // A moto tem colisores finos: a inércia calculada deles seria nervosa demais.
            Body.ResetInertiaTensor();
            if (spec.Bike)
            {
                Body.inertiaTensor = new Vector3(0.62f, 0.70f, 0.24f) * spec.Mass;
                Body.inertiaTensorRotation = Quaternion.identity;
            }
            Drivetrain.Configure(spec);
            float heavy = spec.Mass / 1250f * spec.Brakes;
            frontBrake = 2300f * heavy;
            rearBrake = 1500f * heavy;
            handbrake = 4200f * spec.Mass / 1250f;
            Shape(spec);
            Lift = Lean = liftRate = dive = acceleration = lastForward = 0f;
            if (Pose != null) { Pose.localPosition = Vector3.zero; Pose.localRotation = Quaternion.identity; }
            if (spec.Bike)
            {
                BikeMeshes drawing = new BikeMeshes(spec, null, false);
                steerHead = drawing.Head;
                steerAxis = drawing.SteerAxis;
                spin[1] = spec.Shape.FrontRadius;
                spin[3] = spec.Shape.RearRadius;
            }
            for (int i = 0; i < 4; i++)
            {
                WheelCollider w = Wheels[i];
                w.radius = spec.WheelRadius;
                w.mass = spec.Bike ? 7f : 20f;
                w.suspensionDistance = spec.Travel;
                JointSpring s = w.suspensionSpring;
                s.spring = spec.Spring;
                s.damper = spec.Damper;
                s.targetPosition = 0.5f;
                w.suspensionSpring = s;
                w.forceAppPointDistance = 0.12f;
                // O ponto fica no alto do curso; em repouso a roda desce metade e apoia no chão. "raise" sobe só a carroceria.
                w.transform.localPosition = new Vector3((i % 2 == 0 ? -1f : 1f) * spec.HalfTrack, spec.WheelRadius + spec.Travel * 0.5f - raise, i < 2 ? spec.FrontAxle : spec.RearAxle);
                grip[i] = -1;
                // Mais subpassos em baixa velocidade evitam que a roda trema parada.
                w.ConfigureVehicleSubsteps(6f, 10, 6);
            }
        }

        /// <summary>Conserta tudo: a cada largada e ao voltar para a pista.</summary>
        public void Mend()
        {
            Health = 1f;
            crushFront = crushRear = crooked = 0f;
            for (int i = 0; i < 4; i++) bend[i] = 0f;
            if (Spec != null) Shape(Spec);
        }

        /// <summary>A peça que quebrou tirou "change" da velocidade do carro.</summary>
        public void Struck(Vector3 point, Vector3 change)
        {
            float size = change.magnitude;
            if (Impact != null) Impact(Mathf.Max(1.5f, size * 1.7f), point);
            if (size > 0.01f) Hurt(point, change / size, size);
        }

        /// <param name="into">Direção em que a lataria foi empurrada.</param>
        void Hurt(Vector3 point, Vector3 into, float change)
        {
            if (change < 1.5f) return;
            Health = Mathf.Max(0f, Health - (change - 1.5f) * 0.022f);
            if (!Spec.Bike)
            {
                Vector3 at = transform.InverseTransformPoint(point), way = transform.InverseTransformDirection(into);
                float depth = Crumple.DepthOf(change) * 0.6f;
                if (Mathf.Abs(way.z) > 0.6f)
                {
                    if (way.z < 0f) crushFront = Mathf.Min(0.28f, crushFront + depth); else crushRear = Mathf.Min(0.28f, crushRear + depth);
                    Shape(Spec);
                }
                // Batida forte perto de uma roda entorta a suspensão dela e puxa a direção.
                int wheel = (at.z > (Spec.FrontAxle + Spec.RearAxle) * 0.5f ? 0 : 2) + (at.x > 0f ? 1 : 0);
                float hard = Mathf.Max(0f, change - 5f);
                bend[wheel] = Mathf.Clamp(bend[wheel] + hard * 0.9f, 0f, 11f);
                if (wheel < 2) crooked = Mathf.Clamp(crooked + hard * 0.07f * (wheel == 0 ? -1f : 1f), -0.9f, 0.9f);
            }
            if (Crash != null) Crash(point, into, change);
        }

        void Shape(CarSpec spec)
        {
            if (LowerBox == null || CabinBox == null) return;
            // Acima do chão, para as rodas cuidarem do contato com a pista.
            if (spec.Bike)
            {
                float middle = (spec.FrontAxle + spec.RearAxle) * 0.5f;
                LowerBox.center = new Vector3(0f, 0.64f, middle);
                LowerBox.size = new Vector3(0.46f, 0.48f, spec.FrontAxle - spec.RearAxle + 0.45f);
                CabinBox.center = new Vector3(0f, 1.12f, middle - 0.1f);
                CabinBox.size = new Vector3(0.42f, 0.55f, 0.7f);
                return;
            }
            float[] tail = spec.Keys[0], nose = spec.Keys[spec.Keys.Length - 1];
            float length = nose[0] - tail[0], low = 0.36f + spec.Lift, belt = spec.Cabin[6] + spec.Lift, roof = spec.Cabin[7] + spec.Lift;
            LowerBox.center = new Vector3(0f, (low + belt - 0.08f) * 0.5f, (nose[0] + tail[0] + crushRear - crushFront) * 0.5f);
            LowerBox.size = new Vector3(spec.Open ? 1.3f : spec.HalfTrack * 2.05f, belt - 0.08f - low, length * 0.95f - crushFront - crushRear);
            CabinBox.center = new Vector3(0f, (belt - 0.15f + roof) * 0.5f, (spec.Cabin[3] + spec.Cabin[4]) * 0.5f);
            CabinBox.size = new Vector3(spec.Cabin[5] * 2.1f, roof - belt + 0.15f, Mathf.Max(0.8f, spec.Cabin[3] - spec.Cabin[4] + 0.5f));
        }

        public void Setup(TrackLayout layout) { track = layout; }

        /// <summary>Coloca o carro parado na estrada, apontado para a frente.</summary>
        public void Place(float distance, float lateral)
        {
            RoadPath.Sample a = track.At(distance - 1.3f), b = track.At(distance + 1.3f), s = track.At(distance);
            Quaternion rotation = Quaternion.LookRotation(b.Position - a.Position, Vector3.up);
            Vector3 position = s.Position + s.Right * track.Out(lateral) + Vector3.up * (0.18f + Raise);
            Body.position = position;
            Body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            Stop();
            RoadDistance = Mathf.Repeat(distance, track.Length);
            RoadLateral = lateral;
        }

        /// <summary>Coloca o carro em qualquer ponto do mapa (passeio livre).</summary>
        public void PlaceFree(Vector3 position, Quaternion rotation)
        {
            position += Vector3.up * (0.18f + Raise);
            Body.position = position;
            Body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            Stop();
            float height, distance, lateral;
            track.Project(position.x, position.z, out distance, out lateral, out height);
            RoadDistance = distance;
            RoadLateral = lateral;
        }

        /// <summary>Sai andando depois de voltar à pista, em vez de arrancar do zero.</summary>
        public void Roll(float speed) { Body.linearVelocity = Body.rotation * Vector3.forward * speed; }

        void Stop()
        {
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            foreach (WheelCollider w in Wheels) { w.motorTorque = 0f; w.brakeTorque = 3000f; }
            Drivetrain.Reset();
            steer = 0f;
            Lift = Lean = liftRate = dive = acceleration = lastForward = 0f;
        }

        void FixedUpdate() { if (track != null) Simulate(Time.fixedDeltaTime); }

        public void Simulate(float dt)
        {
            Vector3 position = Body.position, velocity = Body.linearVelocity;
            Quaternion rotation = Body.rotation;
            Vector3 forward = rotation * Vector3.forward, right = rotation * Vector3.right, up = rotation * Vector3.up;
            ForwardSpeed = Vector3.Dot(velocity, forward);
            float sideSpeed = Vector3.Dot(velocity, right);
            float speed = velocity.magnitude;
            SlipAngle = speed > 2.5f ? Mathf.Atan2(sideSpeed, Mathf.Abs(ForwardSpeed)) * Mathf.Rad2Deg : 0f;

            float roadHeight, distance, lateral;
            track.Project(position.x, position.z, out distance, out lateral, out roadHeight);
            RoadDistance = distance;
            RoadLateral = lateral;

            ReadWheels(velocity, forward, right);
            Pedals();
            if (Spec.Bike) Wheelie(dt);
            Steer(dt);
            Drive(dt, forward);
            Stabilize(dt, up, velocity);
            if (Spec.Bike) OneTrack();
        }

        /// <summary>Contato, escorregamento e superfície de cada roda.</summary>
        void ReadWheels(Vector3 velocity, Vector3 forward, Vector3 right)
        {
            GroundedWheels = 0;
            for (int i = 0; i < 4; i++)
            {
                WheelCollider w = Wheels[i];
                WheelHit hit;
                WheelState s = States[i];
                s.Grounded = w.GetGroundHit(out hit);
                if (s.Grounded)
                {
                    GroundedWheels++;
                    s.Point = hit.point;
                    s.Normal = hit.normal;
                    float d, l, h;
                    track.Project(hit.point.x, hit.point.z, out d, out l, out h);
                    s.Surface = track.SurfaceAt(d, l, hit.point.x, hit.point.z);
                    // Velocidade da borracha contra o chão.
                    Quaternion turn = Quaternion.AngleAxis(w.steerAngle, Vector3.up);
                    Vector3 wheelForward = Body.rotation * (turn * Vector3.forward), wheelRight = Body.rotation * (turn * Vector3.right);
                    Vector3 v = Body.GetPointVelocity(hit.point);
                    float slipLong = w.rpm * RpmToRad * w.radius - Vector3.Dot(v, wheelForward), slipSide = Vector3.Dot(v, wheelRight);
                    s.Slide = Mathf.Sqrt(slipLong * slipLong + slipSide * slipSide);
                    travel[i] = Mathf.Clamp01((-transform.InverseTransformPoint(hit.point).y + w.transform.localPosition.y - w.radius) / w.suspensionDistance);
                    SetGrip(i, s.Surface);
                }
                else
                {
                    s.Slide = 0f;
                    travel[i] = 1f;
                }
                States[i] = s;
            }
        }

        void SetGrip(int i, Surface surface)
        {
            bool rear = i >= 2;
            // O freio de mão solta a lateral das rodas de trás: é o que inicia o drift.
            int hand = rear ? Mathf.RoundToInt(Input.Handbrake * 4f) : 0;
            int key = (int)surface * 8 + hand;
            if (grip[i] == key) return;
            grip[i] = key;
            float g = TrackLayout.Grip(surface);
            // Pneus de terra perdem menos no piso ruim.
            if (TrackLayout.Soft(surface) || surface == Surface.Grass) g = Mathf.Lerp(g, 0.95f, Spec.OffRoad * 0.6f);
            g *= Spec.Grip;
            WheelFrictionCurve f = Wheels[i].forwardFriction, s = Wheels[i].sidewaysFriction;
            f.stiffness = g * 1.05f;
            s.stiffness = g * (rear ? 1.0f - 0.10f * hand : 0.98f);
            Wheels[i].forwardFriction = f;
            Wheels[i].sidewaysFriction = s;
        }

        /// <summary>No automático, frear parado engata a ré e os pedais trocam de função.</summary>
        void Pedals()
        {
            float throttle = Input.Throttle, brake = Input.Brake;
            // Na moto, para baixo com o acelerador aberto é grau, e não freio.
            if (Spec.Bike && Input.Pull > 0.2f && throttle > 0.2f) brake = 0f;
            if (Drivetrain.Mode == GearboxMode.Automatic && Engaged)
            {
                if (Drivetrain.Gear > 0 && brake > 0.1f && throttle < 0.05f && ForwardSpeed < 0.6f) Drivetrain.SetGear(-1);
                else if (Drivetrain.Gear <= 0 && throttle > 0.05f && ForwardSpeed > -0.6f) Drivetrain.SetGear(1);
                if (Drivetrain.Gear < 0) { float t = throttle; throttle = brake; brake = t; }
            }
            EffectiveThrottle = throttle;
            EffectiveBrake = brake;
        }

        void Steer(float dt)
        {
            float t = Mathf.Clamp01(Mathf.Abs(ForwardSpeed) / 42f);
            float limit = Mathf.Lerp(Spec.SteerSlow, Spec.SteerFast, Mathf.Sqrt(t)) * (1f - 0.5f * Mathf.Clamp01(Lift / 60f));
            float target = Input.Steer * limit;
            // Contraesterço automático: as rodas da frente seguem parte do deslizamento.
            if (ForwardSpeed > 4f) target += Mathf.Clamp(SlipAngle, -38f, 38f) * CounterSteer * (1f - 0.55f * Mathf.Abs(Input.Steer) * (Input.Steer * SlipAngle < 0f ? 1f : 0f));
            target = Mathf.Clamp(target, -40f, 40f);
            steer = Mathf.MoveTowards(steer, target, dt * 210f);
            Wheels[0].steerAngle = steer + crooked;
            Wheels[1].steerAngle = steer + crooked;
        }

        void Drive(float dt, Vector3 forward)
        {
            float average = 0f;
            for (int i = 0; i < 4; i++) average += Wheels[i].rpm * 0.25f;
            float throttle = Engaged ? EffectiveThrottle : 0f;
            float omega = average * RpmToRad;
            float total = Drivetrain.Step(dt, throttle, omega, ForwardSpeed, Wheels[0].radius) * Power;
            // A moto é leve: a eletrônica entrega só o que os pneus seguram.
            if (Spec.Bike) total = Mathf.Min(total, Spec.Mass * 9.81f * Spec.WheelRadius * Spec.Grip * 1.15f);
            if (!Engaged) { total = 0f; RevInNeutral(dt); }

            float hand = Mathf.Clamp01(Input.Handbrake);
            for (int i = 0; i < 4; i++)
            {
                WheelCollider w = Wheels[i];
                bool rear = i >= 2;
                float rolling = w.rpm * RpmToRad * w.radius;
                float slip = (rolling - ForwardSpeed) / Mathf.Max(Mathf.Abs(ForwardSpeed), 4f);

                // Diferenciais autoblocantes: mais torque para a roda que está girando menos.
                float share = (rear ? 1f - Spec.Front : Spec.Front) * 0.5f;
                if (share > 0f) share += Mathf.Clamp((average - w.rpm) * 0.0012f, -0.12f, 0.12f);
                if (rear) share *= 1f - Mathf.Clamp01(hand * 3f); // o freio de mão desacopla o eixo traseiro
                float torque = total * share;
                float excess = Mathf.Abs(slip) - 0.28f;
                if (excess > 0f && slip * torque > 0f) torque *= 1f - TractionControl * Mathf.Clamp01(excess * 2.2f);
                w.motorTorque = torque * (0.85f + 0.15f * Health);

                // Freio com ABS simples.
                float brake = EffectiveBrake * (rear ? rearBrake : frontBrake);
                if (slip * Mathf.Sign(ForwardSpeed) < -0.30f && Mathf.Abs(ForwardSpeed) > 3f) brake *= 0.25f;
                if (rear) brake += hand * handbrake;
                if (!Engaged) brake = 4500f;
                // Parado e sem comando: segura o carro em ladeira.
                else if (throttle < 0.02f && EffectiveBrake < 0.02f && Mathf.Abs(ForwardSpeed) < 0.5f) brake += 400f;
                w.brakeTorque = brake;
            }
        }

        /// <summary>Na largada o motor responde ao acelerador, mas o carro não sai do lugar.</summary>
        void RevInNeutral(float dt) { IdleRevs = Mathf.MoveTowards(IdleRevs, Input.Throttle, dt * 2.5f); }

        /// <summary>Giro em falso antes da largada, de 0 a 1.</summary>
        public float IdleRevs { get; private set; }
        /// <summary>RPM mostrado no painel e usado no som.</summary>
        public float DisplayRpm { get { return Engaged ? Drivetrain.Rpm : Drivetrain.IdleRpm + IdleRevs * (Drivetrain.RedlineRpm - Drivetrain.IdleRpm) * 0.84f; } }

        void Stabilize(float dt, Vector3 up, Vector3 velocity)
        {
            // Barras estabilizadoras: transferem carga entre as rodas do mesmo eixo.
            for (int axle = 0; axle < 4; axle += 2)
            {
                float force = (travel[axle] - travel[axle + 1]) * Spec.AntiRoll;
                if (States[axle].Grounded) Body.AddForceAtPosition(up * -force, Wheels[axle].transform.position);
                if (States[axle + 1].Grounded) Body.AddForceAtPosition(up * force, Wheels[axle + 1].transform.position);
            }

            // Arrasto do ar, neve funda segurando as rodas e um pouco de pressão aerodinâmica.
            float speed = velocity.magnitude;
            float soft = 0f;
            for (int i = 0; i < 4; i++) if (States[i].Grounded) soft += States[i].Surface == Surface.DeepSnow ? 0.085f : States[i].Surface == Surface.Mud ? 0.060f : States[i].Surface == Surface.Sand ? 0.045f : States[i].Surface == Surface.Grass ? 0.018f : 0f;
            // Quem está voltando para a estrada atola menos.
            if (soft > 0f && Mathf.Abs(RoadLateral) > 6.5f && Vector3.Dot(velocity, track.At(RoadDistance).Right) * -Mathf.Sign(RoadLateral) > speed * 0.2f) soft *= 0.35f;
            Vector3 drag = velocity * (-Spec.Drag * speed) + velocity * (-Body.mass * soft * (1f - 0.6f * Spec.OffRoad));
            Body.AddForce(drag);
            if (GroundedWheels > 0) Body.AddForce(up * (-Spec.Downforce * speed * speed));

            Vector3 spinRate = Body.angularVelocity;
            if (GroundedWheels == 0)
            {
                // No ar: amortece o giro, para o salto cair sobre as rodas.
                Body.AddTorque(spinRate * (-Body.mass * 0.9f));
                Body.AddTorque(Vector3.Cross(up, Vector3.up) * (Body.mass * 1.6f));
            }
            else
            {
                // Segura a rodada em drift muito aberto, sem impedir o drift.
                float yaw = Vector3.Dot(spinRate, up);
                float open = Mathf.InverseLerp(16f, 46f, Mathf.Abs(SlipAngle)) * (1f - 0.25f * Mathf.Clamp01(Input.Handbrake));
                bool opening = yaw * SlipAngle < 0f;
                Body.AddTorque(up * (-yaw * Body.mass * (0.12f + (opening ? 5.5f * open : 0.2f * open))));
                // Barranco alto pega as rodas de lado: acima de 14 graus além do terreno, um torque segura a capotagem.
                Vector3 normal = Vector3.zero;
                for (int i = 0; i < 4; i++) if (States[i].Grounded) normal += States[i].Normal;
                normal = Vector3.Slerp(normal.normalized, Vector3.up, 0.5f);
                Vector3 along = Body.rotation * Vector3.forward;
                float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(up, along), Vector3.ProjectOnPlane(normal, along), along) * Mathf.Deg2Rad;
                float over = Mathf.Max(0f, Mathf.Abs(roll) - 0.24f), rolling = Vector3.Dot(spinRate, along);
                if (over > 0f) Body.AddTorque(along * (Body.mass * (Mathf.Sign(roll) * over * 26f - rolling * 2.2f)));
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            int n = collision.contactCount;
            if (n == 0) return;
            float force = collision.relativeVelocity.magnitude;
            if (force > 1.2f && Impact != null) Impact(force, collision.GetContact(0).point);
            // O que amassa é o impulso que o carro recebeu, e não a velocidade: raspar de leve não estraga nada.
            float change = collision.impulse.magnitude / Body.mass;
            if (change < 1.5f) return;
            Vector3 point = Vector3.zero, normal = Vector3.zero;
            for (int i = 0; i < n; i++) { ContactPoint c = collision.GetContact(i); point += c.point; normal += c.normal; }
            point /= n;
            if (normal.sqrMagnitude < 1e-4f) return;
            normal = normal.normalized;
            if (Vector3.Dot(normal, Body.worldCenterOfMass - point) < 0f) normal = -normal;
            Hurt(point, normal, change);
        }

        void Update()
        {
            if (Spec != null && Spec.Bike && Pose != null) { Posture(Time.deltaTime); return; }
            // As rodas visuais acompanham a carroceria interpolada, sem tremer entre passos da física.
            for (int i = 0; i < WheelVisuals.Length; i++)
            {
                if (WheelVisuals[i] == null) continue;
                WheelCollider w = Wheels[i];
                spin[i] = Mathf.Repeat(spin[i] + w.rpm * 6f * Time.deltaTime, 360f);
                Vector3 p = w.transform.localPosition;
                Vector3 old = WheelVisuals[i].localPosition;
                p.y = Mathf.Lerp(old.y, p.y - travel[i] * w.suspensionDistance, 1f - Mathf.Exp(-30f * Time.deltaTime));
                WheelVisuals[i].localPosition = p;
                WheelVisuals[i].localRotation = Quaternion.Euler(0f, w.steerAngle + bend[i] * (i % 2 == 0 ? -0.4f : 0.4f), bend[i] * (i % 2 == 0 ? 1f : -1f)) * Quaternion.Euler(spin[i], 0f, 0f);
            }
            if (SteeringWheel != null) SteeringWheel.localRotation = Quaternion.Euler(18f, 0f, 0f) * Quaternion.Euler(0f, 0f, -steer * 5f);
        }

        const float RpmToRad = 2f * Mathf.PI / 60f;
    }
}
