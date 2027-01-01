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
        /// <summary>Estado do carro, de 1 (inteiro) a 0: batido, o motor perde força e engasga; em 0, explode.</summary>
        public float Health { get; private set; } = 1f;

        /// <summary>Vácuo do carro da frente, de 0 a 1: menos ar segurando e um empurrão para ultrapassar.</summary>
        public float Draft;

        /// <summary>Até onde o estrago deixa andar, em m/s: com pneu furado ou sem uma roda ele continua, mais devagar; só a explosão ou duas rodas perdidas param o carro.</summary>
        public float Limp
        {
            get
            {
                if (Wrecked) return 0f;
                int flat = 0, lost = 0;
                for (int i = 0; i < 4; i++) { if (Tyres[i] == Tyre.Lost) lost++; else if (Tyres[i] == Tyre.Burst) flat++; }
                if (lost > 1) return 0f;
                if (lost == 1) return flat == 0 ? 9f : 6f;
                return flat == 0 ? float.MaxValue : flat == 1 ? 18f : flat == 2 ? 12f : 7f;
            }
        }
        /// <summary>Pancada forte apaga o motor por um instante.</summary>
        float stalled;

        public enum Tyre { Fine, Burst, Lost }
        /// <summary>Estado de cada roda: inteira, pneu estourado ou arrancada.</summary>
        public readonly Tyre[] Tyres = new Tyre[4];
        readonly float[] worn = new float[4];
        /// <summary>Explodiu: sem motor até ser restaurado.</summary>
        public bool Wrecked { get; private set; }
        /// <summary>Carro de outro aparelho: as batidas daqui só amassam; o estrago vem de quem o dirige.</summary>
        public bool Puppet;
        /// <summary>Quanto as batidas estragam: os adversários aguentam mais.</summary>
        public float Fragile = 1f;
        /// <summary>Uma roda estourou ou caiu.</summary>
        public event Action<int> WheelHurt;
        public event Action Exploded;

        /// <summary>Precisa de conserto: vale a pena mostrar o botão de restaurar.</summary>
        public bool Broken
        {
            get { return Wrecked || Health < 0.3f || Tyres[0] != Tyre.Fine || Tyres[1] != Tyre.Fine || Tyres[2] != Tyre.Fine || Tyres[3] != Tyre.Fine; }
        }

        void SetTyre(int i, Tyre state)
        {
            if (Tyres[i] == state) return;
            Tyres[i] = state;
            grip[i] = -1;
            // Sem ar o pneu achata; sem roda, o carro arrasta o cubo no chão.
            if (Spec != null) Wheels[i].radius = Spec.WheelRadius * (state == Tyre.Fine ? 1f : state == Tyre.Burst ? 0.90f : 0.56f);
            if (state != Tyre.Fine && WheelHurt != null) WheelHurt(i);
        }

        void Wear(int i, float amount)
        {
            if (Tyres[i] == Tyre.Lost || amount <= 0f) return;
            worn[i] += amount;
            if (worn[i] >= 1f) SetTyre(i, Tyre.Lost); else if (worn[i] >= 0.5f) SetTyre(i, Tyre.Burst);
        }

        public void Explode()
        {
            if (Wrecked) return;
            Wrecked = true;
            Health = 0f;
            Body.linearVelocity = Body.linearVelocity * 0.65f + Vector3.up * 5.5f;
            Body.angularVelocity += transform.right * UnityEngine.Random.Range(-2.4f, 2.4f) + transform.forward * UnityEngine.Random.Range(-2.4f, 2.4f) + Vector3.up * UnityEngine.Random.Range(-1.5f, 1.5f);
            int first = UnityEngine.Random.Range(0, 4);
            SetTyre(first, Tyre.Lost);
            SetTyre((first + 1 + UnityEngine.Random.Range(0, 3)) % 4, Tyre.Lost);
            if (Exploded != null) Exploded();
        }

        /// <summary>Empurrão de uma explosão perto.</summary>
        public void Shove(Vector3 change)
        {
            Body.linearVelocity += change;
            Hurt(Body.worldCenterOfMass - change.normalized * 1.2f, change.normalized, change.magnitude);
        }

        /// <summary>O estrago em um número só, para os outros aparelhos: dois bits por roda, explodiu e estado do motor.</summary>
        public int Damage
        {
            get
            {
                int d = (Wrecked ? 256 : 0) + Mathf.RoundToInt(Health * 31f) * 512;
                for (int i = 0; i < 4; i++) d += (int)Tyres[i] << (i * 2);
                return d;
            }
            set
            {
                if (value < 0) return;
                for (int i = 0; i < 4; i++) { Tyre t = (Tyre)Mathf.Min(2, value >> (i * 2) & 3); if (t > Tyres[i]) SetTyre(i, t); }
                Health = Mathf.Min(Health, (value / 512) / 31f);
                if ((value & 256) != 0 && !Wrecked) { Wrecked = true; if (Exploded != null) Exploded(); }
            }
        }
        /// <summary>Quanto a frente e a traseira encurtaram, em metros: a caixa de colisão acompanha a lataria.</summary>
        float crushFront, crushRear, crooked;
        readonly float[] bend = new float[4];

        TrackLayout track;
        float steer;
        readonly float[] spin = new float[4];
        readonly float[] travel = new float[4];
        readonly int[] grip = { -1, -1, -1, -1 };

        float frontBrake, rearBrake, handbrake;

        /// <summary>O jeito de andar deste carro.</summary>
        Kit way;

        /// <summary>Segundos desde o último conserto em que os espinhos dos outros ainda não furam.</summary>
        public float Grace { get; private set; }

        /// <summary>Espinho de outro carro na roda "i": o pneu estoura.</summary>
        public bool Pierce(int i)
        {
            if (Puppet || Wrecked || Grace > 0f || Tyres[i] != Tyre.Fine) return false;
            worn[i] = Mathf.Max(worn[i], 0.5f);
            SetTyre(i, Tyre.Burst);
            return true;
        }

        /// <summary>Resistência do carro a girar: a das duas caixas da carroceria, vezes o temperamento dele. Não muda com os amassados.</summary>
        void Inertia(CarSpec spec)
        {
            float length = (spec.Keys[spec.Keys.Length - 1][0] - spec.Keys[0][0]) * 0.95f, wide = spec.HalfTrack * 2.05f, low = Mathf.Max(0.3f, spec.Cabin[6] - 0.44f), high = spec.Cabin[7] - spec.Cabin[6] + 0.15f, deep = Mathf.Max(0.8f, spec.Cabin[3] - spec.Cabin[4] + 0.5f), cab = spec.Cabin[5] * 2.1f;
            float v1 = length * wide * low, v2 = deep * cab * high, m1 = spec.Mass * v1 / (v1 + v2), m2 = spec.Mass - m1;
            float y1 = 0.36f + low * 0.5f - spec.MassHeight, y2 = spec.Cabin[6] + high * 0.5f - spec.MassHeight;
            Body.inertiaTensorRotation = Quaternion.identity;
            Body.inertiaTensor = new Vector3(
                m1 * ((length * length + low * low) / 12f + y1 * y1) + m2 * ((deep * deep + high * high) / 12f + y2 * y2),
                (m1 * (length * length + wide * wide) + m2 * (deep * deep + cab * cab)) / 12f * way.Inertia,
                m1 * ((wide * wide + low * low) / 12f + y1 * y1) + m2 * ((cab * cab + high * high) / 12f + y2 * y2));
        }

        /// <summary>Aplica a ficha do carro ao Rigidbody, às rodas e ao motor.</summary>
        public void Configure(CarSpec spec, float raise)
        {
            Spec = spec;
            way = Kit.Of(spec);
            Raise = raise;
            Body = GetComponent<Rigidbody>();
            Body.mass = spec.Mass;
            Body.centerOfMass = new Vector3(0f, spec.MassHeight, (spec.FrontAxle + spec.RearAxle) * 0.5f + way.Balance);
            Inertia(spec);
            Drivetrain.Configure(spec);
            float heavy = spec.Mass / 1250f * spec.Brakes;
            frontBrake = 3800f * way.BrakeFront * heavy;
            rearBrake = 3800f * (1f - way.BrakeFront) * heavy;
            handbrake = 4200f * spec.Mass / 1250f;
            Shape(spec);
            for (int i = 0; i < 4; i++)
            {
                WheelCollider w = Wheels[i];
                w.radius = spec.WheelRadius;
                w.mass = 20f;
                w.suspensionDistance = spec.Travel;
                JointSpring s = w.suspensionSpring;
                // Mola mais macia: a carroceria mergulha na freada, senta na arrancada e inclina na curva.
                float stiff = i < 2 ? way.Nose : 2f - way.Nose;
                s.spring = spec.Spring * Soft * stiff;
                s.damper = spec.Damper * 0.86f * Mathf.Sqrt(stiff);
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

        const float Soft = 0.76f;

        /// <summary>Suspensão torta fica arriada: o carro batido anda caído para aquele lado.</summary>
        void Sag(int i)
        {
            JointSpring s = Wheels[i].suspensionSpring;
            s.targetPosition = 0.5f + bend[i] * 0.016f;
            Wheels[i].suspensionSpring = s;
        }

        /// <summary>Conserta tudo: a cada largada e ao voltar para a pista.</summary>
        public void Mend()
        {
            Health = 1f;
            Grace = 3f;
            Wrecked = false;
            stalled = Draft = 0f;
            for (int i = 0; i < 4; i++) { worn[i] = 0f; SetTyre(i, Tyre.Fine); }
            crushFront = crushRear = crooked = 0f;
            for (int i = 0; i < 4; i++) { bend[i] = 0f; if (Spec != null) Sag(i); }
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
            change *= 1f - Mathf.Min(0.7f, Spec.Tough); // a blindagem segura a pancada
            if (change < Scratch) return;
            // A lataria cede fácil e absorve a pancada; a mecânica, protegida atrás dela, só sofre nas batidas fortes.
            if (!Puppet && change > 13f) stalled = Mathf.Max(stalled, Mathf.Min(0.8f, change * 0.03f));
            if (!Puppet) Health = Mathf.Max(0.04f, Health - Mathf.Max(0f, change - 3f) * 0.011f * Fragile);
            Vector3 at = transform.InverseTransformPoint(point), way = transform.InverseTransformDirection(into);
            float depth = Crumple.DepthOf(change) * 0.6f;
            if (Mathf.Abs(way.z) > 0.6f)
            {
                if (way.z < 0f) crushFront = Mathf.Min(0.38f, crushFront + depth); else crushRear = Mathf.Min(0.38f, crushRear + depth);
                Shape(Spec);
            }
            // Batida forte perto de uma roda entorta a suspensão dela e puxa a direção.
            int wheel = (at.z > (Spec.FrontAxle + Spec.RearAxle) * 0.5f ? 0 : 2) + (at.x > 0f ? 1 : 0);
            float hard = Mathf.Max(0f, change - 9f) * (Puppet ? 0f : Fragile), knock = Mathf.Max(0f, change - 3f) * (Puppet ? 0f : Fragile);
            // De frente, a roda do lado da batida leva quase tudo e a outra um pouco; de lado, só ela. Queda no chão estraga menos.
            float share = Mathf.Abs(way.y) > 0.6f ? 0.02f : way.z < -0.6f ? 0.045f : way.z > 0.6f ? 0.032f : 0.052f;
            Wear(wheel, hard * share);
            if (Mathf.Abs(way.z) > 0.6f) Wear(wheel ^ 1, hard * share * 0.5f);
            bend[wheel] = Mathf.Clamp(bend[wheel] + knock * 0.7f, 0f, 11f);
            Sag(wheel);
            if (wheel < 2) crooked = Mathf.Clamp(crooked + knock * 0.035f * (wheel == 0 ? -1f : 1f), -0.8f, 0.8f);
            if (Crash != null) Crash(point, into, change);
            // Só uma pancada de verdade acaba com o carro; raspar em cerca, não.
            if (!Puppet && Health <= 0.04f && change > 12f) Explode();
        }

        void Shape(CarSpec spec)
        {
            if (LowerBox == null || CabinBox == null) return;
            // Acima do chão, para as rodas cuidarem do contato com a pista.
            float[] tail = spec.Keys[0], nose = spec.Keys[spec.Keys.Length - 1];
            float length = nose[0] - tail[0], plough = spec.Armor > 2 ? 0.42f : 0f, low = 0.36f + spec.Lift, belt = spec.Cabin[6] + spec.Lift, roof = spec.Cabin[7] + spec.Lift;
            LowerBox.center = new Vector3(0f, (low + belt - 0.08f) * 0.5f, (nose[0] + tail[0] + crushRear - crushFront + plough) * 0.5f);
            LowerBox.size = new Vector3(spec.Open ? 1.3f : spec.HalfTrack * 2.05f, belt - 0.08f - low, length * 0.95f - crushFront - crushRear + plough);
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
        }

        void FixedUpdate() { if (track != null) Simulate(Time.fixedDeltaTime); }

        public void Simulate(float dt)
        {
            if (Engaged) Grace -= dt;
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
            Steer(dt);
            Drive(dt, forward);
            Stabilize(dt, up, velocity);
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
            int key = (int)surface * 8 + hand + (int)Tyres[i] * 1000 + Mathf.RoundToInt(TrackLayout.Rain * 8f) * 10000;
            if (grip[i] == key) return;
            grip[i] = key;
            float g = TrackLayout.Grip(surface);
            // Pneus de terra perdem menos no piso ruim.
            if (TrackLayout.Soft(surface) || surface == Surface.Grass) g = Mathf.Lerp(g, 0.95f, Spec.OffRoad * 0.6f);
            g *= Spec.Grip * (Tyres[i] == Tyre.Fine ? 1f : Tyres[i] == Tyre.Burst ? 0.62f : 0.42f);
            WheelFrictionCurve f = Wheels[i].forwardFriction, s = Wheels[i].sidewaysFriction;
            // Cada carro avisa do seu jeito: uns agarram cedo e soltam de vez, outros escorregam macio.
            s.extremumSlip = way.Bite;
            s.asymptoteSlip = way.Bite * 2.9f;
            s.asymptoteValue = way.Slide * s.extremumValue;
            f.stiffness = g * 1.05f;
            s.stiffness = g * (rear ? 1.0f - 0.10f * hand : 0.98f);
            Wheels[i].forwardFriction = f;
            Wheels[i].sidewaysFriction = s;
        }

        /// <summary>No automático, frear parado engata a ré e os pedais trocam de função.</summary>
        void Pedals()
        {
            float throttle = Input.Throttle, brake = Input.Brake;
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
            float limit = Mathf.Lerp(Spec.SteerSlow, Spec.SteerFast, Mathf.Sqrt(t));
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
            int whole = 0;
            for (int i = 0; i < 4; i++) if (Tyres[i] != Tyre.Lost) { average += Wheels[i].rpm; whole++; }
            average /= Mathf.Max(1, whole);
            float throttle = Engaged ? EffectiveThrottle : 0f;
            float omega = average * RpmToRad;
            float total = Drivetrain.Step(dt, throttle, omega, ForwardSpeed, Spec.WheelRadius) * Power;
            // Motor batido: primeiro fraco, depois engasgando.
            total *= Health > 0.5f ? 0.85f + 0.15f * Health : Mathf.Lerp(0.6f, 0.925f, Health * 2f);
            if (Wrecked || Health < 0.15f && Noise.Hash((int)(Time.time * 8f), 3) > 0.72f) total = 0f;
            float limp = Limp, going = Mathf.Abs(ForwardSpeed);
            stalled -= dt;
            if (stalled > 0f || limp <= 0f) total = 0f;
            else if (limp < 100f) total *= Mathf.Clamp01((limp - going) / (limp * 0.35f));
            if (!Engaged) { total = 0f; RevInNeutral(dt); }

            float hand = Mathf.Clamp01(Input.Handbrake);
            for (int i = 0; i < 4; i++)
            {
                WheelCollider w = Wheels[i];
                if (Tyres[i] == Tyre.Lost) { w.motorTorque = 0f; w.brakeTorque = limp <= 0f ? Spec.Mass * 0.9f : 0f; Scrape(w, 1f); continue; }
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
                w.motorTorque = torque;

                // Freio com ABS simples.
                float brake = EffectiveBrake * (rear ? rearBrake : frontBrake);
                if (slip * Mathf.Sign(ForwardSpeed) < -0.30f && Mathf.Abs(ForwardSpeed) > 3f) brake *= 0.25f;
                if (rear) brake += hand * handbrake;
                if (!Engaged) brake = 4500f;
                // Parado e sem comando: segura o carro em ladeira.
                else if (throttle < 0.02f && EffectiveBrake < 0.02f && Mathf.Abs(ForwardSpeed) < 0.5f) brake += 400f;
                // Pneu murcho rola pesado e puxa o carro para o lado dele.
                if (Tyres[i] == Tyre.Burst) Scrape(w, 0.7f);
                if (limp <= 0f) brake += Spec.Mass * 1.2f;
                w.brakeTorque = brake;
            }
        }

        /// <summary>
        /// Cubo no chão ou pneu murcho seguram o carro daquele lado, em m/s² do peso dele. Não pode ser freio: com qualquer
        /// roda freada, a física da Unity prende o carro parado no lugar e ele não arranca mais.
        /// </summary>
        void Scrape(WheelCollider w, float drag)
        {
            Vector3 at = w.transform.position, v = Body.GetPointVelocity(at);
            v.y = 0f;
            float speed = v.magnitude;
            if (speed > 0.05f && GroundedWheels > 0) Body.AddForceAtPosition(v * (-Body.mass * drag * Mathf.Clamp01(speed / 2f) / speed), at - transform.up * (Spec.WheelRadius * 0.8f));
        }

        /// <summary>Na largada o motor responde ao acelerador, mas o carro não sai do lugar.</summary>
        void RevInNeutral(float dt) { IdleRevs = Mathf.MoveTowards(IdleRevs, Input.Throttle, dt * 2.5f); }

        /// <summary>Giro em falso antes da largada, de 0 a 1.</summary>
        public float IdleRevs { get; private set; }
        /// <summary>RPM mostrado no painel e usado no som.</summary>
        public float DisplayRpm { get { return Wrecked ? 0f : Engaged ? Drivetrain.Rpm : Drivetrain.IdleRpm + IdleRevs * (Drivetrain.RedlineRpm - Drivetrain.IdleRpm) * 0.84f; } }

        void Stabilize(float dt, Vector3 up, Vector3 velocity)
        {
            // Batente de borracha no fim do curso: o pouso de um salto comprime tudo e volta, em vez de bater seco.
            for (int i = 0; i < 4; i++)
            {
                float deep = 0.28f - travel[i];
                if (deep > 0f && States[i].Grounded) Body.AddForceAtPosition(up * (Spec.Spring * 2.2f * deep * Spec.Travel), Wheels[i].transform.position);
            }
            // Barras estabilizadoras: transferem carga entre as rodas do mesmo eixo.
            for (int axle = 0; axle < 4; axle += 2)
            {
                float force = (travel[axle] - travel[axle + 1]) * Spec.AntiRoll * 0.74f;
                if (States[axle].Grounded) Body.AddForceAtPosition(up * -force, Wheels[axle].transform.position);
                if (States[axle + 1].Grounded) Body.AddForceAtPosition(up * force, Wheels[axle + 1].transform.position);
            }

            // Arrasto do ar, neve funda segurando as rodas e um pouco de pressão aerodinâmica.
            float speed = velocity.magnitude;
            float soft = 0f;
            for (int i = 0; i < 4; i++) if (States[i].Grounded) soft += States[i].Surface == Surface.DeepSnow ? 0.085f : States[i].Surface == Surface.Mud ? 0.060f : States[i].Surface == Surface.Sand ? 0.045f : States[i].Surface == Surface.Grass ? 0.018f : 0f;
            // Quem está voltando para a estrada atola menos.
            if (soft > 0f && Mathf.Abs(RoadLateral) > 6.5f && Vector3.Dot(velocity, track.At(RoadDistance).Right) * -Mathf.Sign(RoadLateral) > speed * 0.2f) soft *= 0.35f;
            // No vácuo o ar segura menos e o carro ganha o embalo da ultrapassagem.
            Draft = Mathf.Clamp01(Draft);
            if (Draft > 0.02f && EffectiveThrottle > 0.3f && GroundedWheels > 1 && Limp > 100f) Body.AddForce(Body.rotation * Vector3.forward * (Body.mass * 1.7f * Draft * Mathf.Clamp01(speed / 30f)));
            Cripple(velocity);
            Vector3 drag = velocity * (-Spec.Drag * (1f - 0.55f * Draft) * speed) + velocity * (-Body.mass * soft * (1f - 0.6f * Spec.OffRoad));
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

        /// <summary>Estragado, o carro se arrasta até parar, mesmo de rodas para o ar.</summary>
        void Cripple(Vector3 velocity)
        {
            float limp = Limp;
            if (Puppet || limp > 100f) return;
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            float speed = flat.magnitude;
            if (speed <= limp + 0.05f) return;
            float stop = Wrecked ? 11f : limp > 0f ? 3.5f : 6.5f;
            if (GroundedWheels == 0) stop *= 0.45f;
            Body.AddForce(flat * (-Body.mass * stop * Mathf.Clamp01((speed - limp) / 1.5f) / speed));
            if (Wrecked) Body.AddTorque(Body.angularVelocity * (-Body.mass * 0.8f));
        }

        void OnCollisionEnter(Collision collision)
        {
            int n = collision.contactCount;
            if (n == 0) return;
            float force = collision.relativeVelocity.magnitude;
            if (force > 1.2f && Impact != null) Impact(force, collision.GetContact(0).point);
            // O que amassa é o impulso que o carro recebeu, e não a velocidade: raspar de leve não estraga nada.
            float change = collision.impulse.magnitude / Body.mass;
            if (change < Scratch) return;
            Dent(collision, change);
        }

        /// <summary>Menor pancada que já marca a lataria, em m/s.</summary>
        const float Scratch = 0.7f;
        float scraped;

        /// <summary>Raspar na mureta ou em outro carro vai achatando a lateral aos poucos, sem estragar a mecânica.</summary>
        void OnCollisionStay(Collision collision)
        {
            if (Time.time < scraped || collision.contactCount == 0 || collision.relativeVelocity.sqrMagnitude < 25f) return;
            scraped = Time.time + (Fragile < 1f || Puppet ? 1.6f : 0.5f); // rivais: menos vezes, pelo custo de refazer a malha
            Dent(collision, 1.1f);
        }

        void Dent(Collision collision, float change)
        {
            int n = collision.contactCount;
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
                bool flat = Tyres[i] == Tyre.Burst;
                float lean = bend[i] + (flat ? 4f * Mathf.Sin(spin[i] * Mathf.Deg2Rad) : 0f);
                WheelVisuals[i].localRotation = Quaternion.Euler(0f, w.steerAngle + lean * (i % 2 == 0 ? -0.4f : 0.4f), lean * (i % 2 == 0 ? 1f : -1f)) * Quaternion.Euler(spin[i], 0f, 0f);
                // Murcho: mais baixo e mais largo, bambeando a cada volta.
                WheelVisuals[i].localScale = flat ? new Vector3(1.14f, 0.92f, 0.92f) : Vector3.one;
            }
            if (SteeringWheel != null) SteeringWheel.localRotation = Quaternion.Euler(18f, 0f, 0f) * Quaternion.Euler(0f, 0f, -steer * 5f);
        }

        const float RpmToRad = 2f * Mathf.PI / 60f;
    }
}
