using System;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Carro com Rigidbody e WheelCollider: suspensão independente, transferência de peso, câmbio, diferenciais, ABS,
    /// controle de tração leve, barras estabilizadoras e pneus que sentem a carga, a temperatura e o piso.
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
            public float Load;         // peso sobre a roda, em relação ao dela parada (1 = parado)
            public float Skid;         // quanto passou do ponto em que o pneu mais agarra: 0 = agarrado, 1 = arrastando de vez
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

        /// <summary>Controle de estabilidade: no toque, sem volante nem pedal de verdade, ele ajuda mais. O freio de mão desliga.</summary>
        public static float Stability { get { return GraphicsQuality.IsMobile ? 1f : 0.65f; } }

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
        /// <summary>Lataria raspando: ponto, para que lado a parede empurra o carro e a velocidade do arrasto em m/s. Até 20 vezes por segundo.</summary>
        public event Action<Vector3, Vector3, float> Scraped;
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
        readonly float[] heat = { Warm, Warm, Warm, Warm }, bald = new float[4];
        /// <summary>Temperatura do pneu: 0 = gelado, 0,4 a 0,8 = no ponto, acima de 1 = passado e escorregando.</summary>
        public float TyreHeat(int i) { return heat[i]; }
        /// <summary>Borracha gasta, de 0 (novo) a 1 (careca).</summary>
        public float TyreWear(int i) { return bald[i]; }
        const float Warm = 0.42f;

        /// <summary>Estrago da frente (radiador e direção) e de trás (escape e porta-malas), de 0 a 1.</summary>
        public float FrontHurt { get; private set; }
        public float RearHurt { get; private set; }
        /// <summary>Radiador furado: o motor esquenta com o pé embaixo e esfria andando solto. Perto de 1, perde força e solta vapor.</summary>
        public float Overheat { get; private set; }
        /// <summary>A asa caiu numa batida: a traseira perde parte da pressão do ar.</summary>
        public bool WingLost;
        /// <summary>Suspensão torta de uma roda, de 0 a 1.</summary>
        public float Bent(int i) { return bend[i] / 11f; }
        /// <summary>ABS ou controle de tração trabalhando agora, para o painel.</summary>
        public bool AbsActive { get; private set; }
        public bool TractionActive { get; private set; }
        /// <summary>Drift de propósito, de 0 a 1: começa no freio de mão com o volante virado e dura enquanto o pé fica no acelerador.</summary>
        public float Drifting { get; private set; }
        bool flicked;
        /// <summary>Com que rapidez a derrapagem está abrindo, em rad/s.</summary>
        float opened, wasAngle, loose;
        /// <summary>Atolado, de 0 a 1: pé embaixo sem sair do lugar. A roda cava até achar chão firme.</summary>
        public float Dug { get; private set; }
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
        /// <summary>Rapidez com que cada suspensão fecha (+) ou abre (-), em m/s.</summary>
        readonly float[] pace = new float[4];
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
                damper[i] = s.damper;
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
        readonly float[] damper = new float[4];

        void Sag(int i)
        {
            JointSpring s = Wheels[i].suspensionSpring;
            s.targetPosition = 0.5f + bend[i] * 0.016f;
            // Amortecedor batido segura menos: a roda torta quica.
            s.damper = damper[i] * (1f - 0.045f * bend[i]);
            Wheels[i].suspensionSpring = s;
        }

        /// <summary>Conserta tudo: a cada largada e ao voltar para a pista.</summary>
        public void Mend()
        {
            Health = 1f;
            FrontHurt = RearHurt = Overheat = 0f;
            WingLost = false;
            for (int i = 0; i < 4; i++) { heat[i] = Warm; bald[i] = 0f; abs[i] = 1f; }
            Grace = 3f;
            Wrecked = false;
            stalled = Draft = Drifting = Dug = belly = 0f;
            flicked = false;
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
            Vector3 at = transform.InverseTransformPoint(point), way = transform.InverseTransformDirection(into);
            // Cada lado guarda uma coisa: o motor sofre mais na ponta em que ele fica, e menos quando a pancada é na outra ou na porta.
            bool nose = way.z < -0.6f, tail = way.z > 0.6f;
            float motor = nose ? (Spec.RearEngine ? 0.70f : 1.10f) : tail ? (Spec.RearEngine ? 1.10f : 0.55f) : 0.80f;
            if (!Puppet) Health = Mathf.Max(0.04f, Health - Mathf.Max(0f, change - 3f) * 0.011f * motor * Fragile);
            if (nose) FrontHurt = Mathf.Min(1f, FrontHurt + Mathf.Max(0f, change - 2f) * 0.035f);
            if (tail) RearHurt = Mathf.Min(1f, RearHurt + Mathf.Max(0f, change - 2f) * 0.035f);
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

            ReadWheels(dt);
            Pedals();
            Slides(dt);
            Steer(dt);
            Drive(dt, forward);
            Stabilize(dt, up, velocity);
        }

        /// <summary>Contato, escorregamento e superfície de cada roda.</summary>
        void ReadWheels(float dt)
        {
            GroundedWheels = 0;
            float rest = 4f / (Body.mass * 9.81f);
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
                    float run = Mathf.Max(3f, Mathf.Abs(Vector3.Dot(v, wheelForward))), a = slipLong / (run * peakAlong[i]), b = slipSide / (run * peakSide[i]);
                    s.Skid = Mathf.Clamp01((Mathf.Sqrt(a * a + b * b) - 1f) * 0.6f) * Mathf.Clamp01(s.Slide * 0.6f);
                    // O peso de verdade: o da mola mais o que a barra estabilizadora e o batente põem ou tiram.
                    float spring = sprung[i] = Mathf.Max(1f, hit.force), whole = Mathf.Max(0f, spring + extra[i]), soft = 1f - Mathf.Exp(-dt * 25f);
                    s.Load = Mathf.Lerp(s.Load, Mathf.Min(3f, whole * rest), soft);
                    pressed[i] = Mathf.Lerp(pressed[i], Mathf.Clamp(whole / spring, 0.4f, 1.6f), soft);
                    float before = travel[i];
                    travel[i] = Mathf.Clamp01((-transform.InverseTransformPoint(hit.point).y + w.transform.localPosition.y - w.radius) / w.suspensionDistance);
                    pace[i] = (before - travel[i]) * w.suspensionDistance / dt;
                    States[i] = s;
                    SetGrip(i, s.Surface);
                }
                else
                {
                    s.Slide = s.Skid = s.Load = 0f;
                    travel[i] = 1f;
                    sprung[i] = pace[i] = 0f;
                }
                States[i] = s;
                Rub(i, dt);
            }
        }

        /// <summary>
        /// Aderência de cada roda. O pneu carregado agarra mais, mas não na mesma proporção: por isso jogar o peso para um lado
        /// ou para uma ponta custa aderência no total. Temperatura, borracha gasta e suspensão torta entram de leve.
        /// </summary>
        void SetGrip(int i, Surface surface)
        {
            bool rear = i >= 2;
            // O freio de mão solta a lateral das rodas de trás: é o que inicia o drift.
            int hand = rear ? Mathf.RoundToInt(Input.Handbrake * 4f) : 0;
            float load = States[i].Load, hard = Hardness(surface);
            // pressed: a mola não conta ao PhysX o que a barra e o batente fazem; sense: pneu carregado rende menos.
            float sense = Mathf.Clamp(1f - 0.06f * (load - 1f), 0.86f, 1.06f) * pressed[i];
            float rubber = 1f - hard * (0.035f * Mathf.Clamp01((Warm - heat[i]) * 3f) + 0.09f * Mathf.Clamp01((heat[i] - 0.85f) * 2f) + 0.05f * bald[i]);
            int fine = Mathf.RoundToInt(sense * rubber * (1f - 0.014f * bend[i]) * (1f + 0.35f * Dug) * (rear ? 1f - 0.14f * Drifting : 1f) * 40f);
            int key = (int)surface * 8 + hand + (int)Tyres[i] * 1000 + Mathf.RoundToInt(TrackLayout.Rain * 8f) * 10000 + fine * 100000;
            if (grip[i] == key) return;
            bool fresh = grip[i] < 0 || grip[i] % 100000 != key % 100000;
            grip[i] = key;
            if (fresh)
            {
                float g = TrackLayout.Grip(surface);
                // Pneus de terra perdem menos no piso ruim.
                if (TrackLayout.Soft(surface) || surface == Surface.Grass) g = Mathf.Lerp(g, 0.95f, Spec.OffRoad * 0.6f);
                hold[i] = g * 1.04f * Spec.Grip * (Tyres[i] == Tyre.Fine ? 1f : Tyres[i] == Tyre.Burst ? 0.62f : 0.42f);
                if (!curved) { along = Wheels[i].forwardFriction; across = Wheels[i].sidewaysFriction; curved = true; }
                float loose = Loose(surface);
                // Cada carro avisa do seu jeito: uns agarram cedo e soltam de vez, outros escorregam macio. Piso solto agarra mais
                // tarde e perde menos quando escapa, porque a roda cava; no asfalto e no gelo a borracha larga mais seco.
                across.extremumSlip = peakSide[i] = way.Bite * (1f + 0.22f * loose);
                across.asymptoteSlip = peakSide[i] * 2.9f;
                across.asymptoteValue = Mathf.Min(0.96f, way.Slide + 0.05f * loose) * across.extremumValue;
                along.extremumSlip = peakAlong[i] = 0.30f + 0.10f * loose;
                along.asymptoteSlip = peakAlong[i] * 2.9f;
                along.asymptoteValue = (0.77f + 0.08f * loose) * along.extremumValue;
                sides[i] = across;
                lines[i] = along;
            }
            float now = hold[i] * fine / 40f;
            lines[i].stiffness = now * 1.05f;
            sides[i].stiffness = now * (rear ? 1.03f - 0.10f * hand : 0.98f);
            Wheels[i].forwardFriction = lines[i];
            Wheels[i].sidewaysFriction = sides[i];
        }

        WheelFrictionCurve along, across;
        bool curved;
        readonly WheelFrictionCurve[] lines = new WheelFrictionCurve[4], sides = new WheelFrictionCurve[4];
        readonly float[] hold = new float[4], pressed = { 1f, 1f, 1f, 1f }, extra = new float[4], sprung = new float[4];
        readonly float[] peakSide = { 0.24f, 0.24f, 0.24f, 0.24f }, peakAlong = { 0.35f, 0.35f, 0.35f, 0.35f };

        /// <summary>Quanto o piso esquenta e gasta a borracha: asfalto muito, neve e gelo nada.</summary>
        static float Hardness(Surface s)
        {
            switch (s)
            {
                case Surface.Asphalt: return 1f - 0.6f * TrackLayout.Rain;
                case Surface.Gravel: return 0.45f;
                case Surface.Dirt: return 0.30f;
                case Surface.Sand: return 0.15f;
                default: return 0f;
            }
        }

        /// <summary>Piso solto, em que a roda cava: 0 = duro, 1 = fofo.</summary>
        static float Loose(Surface s)
        {
            switch (s)
            {
                case Surface.Asphalt: return 0f;
                case Surface.Ice: return -0.3f;
                case Surface.PackedSnow: return 0.45f;
                case Surface.Gravel: return 0.5f;
                case Surface.Dirt: return 0.6f;
                case Surface.Grass: return 0.7f;
                default: return 1f;
            }
        }

        /// <summary>Borracha escorregando esquenta e gasta; rodando solta, volta à temperatura de trabalho.</summary>
        void Rub(int i, float dt)
        {
            WheelState s = States[i];
            float work = s.Grounded ? Hardness(s.Surface) * s.Load * Mathf.Max(0f, s.Slide - 0.6f) : 0f;
            heat[i] = Mathf.Clamp(heat[i] + (work * 0.007f - (heat[i] - Warm + 0.10f) * (0.035f + Mathf.Abs(ForwardSpeed) * 0.0022f)) * dt, 0f, 1.4f);
            bald[i] = Mathf.Min(1f, bald[i] + work * 0.00045f * dt);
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

        /// <summary>Percebe o drift de propósito e o atolamento.</summary>
        void Slides(float dt)
        {
            float angle = Mathf.Abs(SlipAngle), into = -Input.Steer * Mathf.Sign(SlipAngle);
            opened = Mathf.Lerp(opened, Mathf.Clamp((angle - wasAngle) * Mathf.Deg2Rad / dt, -3f, 3f), 0.5f);
            wasAngle = angle;
            loose = into > 0.15f || Input.Handbrake > 0.3f ? 0f : loose + dt; // volante solto: segura meio segundo e endireita
            if (Input.Handbrake > 0.5f && ForwardSpeed > 7f && Mathf.Abs(Input.Steer) > 0.25f) flicked = true;
            // Acaba quando o pé sai do acelerador, quando o carro se endireita ou quando o piloto segura o volante contra.
            bool keep = flicked && ForwardSpeed > 5f && GroundedWheels > 1 && Limp > 100f && (Input.Handbrake > 0.3f || EffectiveThrottle > 0.25f && angle > 7f && (into > -0.8f || angle > 22f));
            if (!keep && Drifting < 0.3f && Input.Handbrake < 0.3f) flicked = false;
            Drifting = Mathf.MoveTowards(Drifting, keep && angle > 9f ? 1f : 0f, dt * (keep ? 5f : 2.2f));
            bool pushing = Engaged && Input.Handbrake < 0.3f && EffectiveThrottle > 0.5f && EffectiveBrake < 0.1f && GroundedWheels > 1 && Limp > 100f && stalled <= 0f;
            Dug = Mathf.MoveTowards(Dug, pushing && Mathf.Abs(ForwardSpeed) < 1.8f ? 1f : 0f, dt * (pushing && Mathf.Abs(ForwardSpeed) < 4f ? 0.9f : 1.5f));
        }

        void Steer(float dt)
        {
            float t = Mathf.Clamp01(Mathf.Abs(ForwardSpeed) / 42f);
            float limit = Mathf.Lerp(Spec.SteerSlow, Spec.SteerFast, Mathf.Sqrt(t));
            float target = Input.Steer * limit;
            // Em drift de propósito, virar contra fecha o ângulo aos poucos, sem cuspir o carro para o outro lado.
            if (Input.Steer * SlipAngle > 0f) target *= 1f - 0.6f * Drifting;
            // Contraesterço automático: as rodas da frente seguem parte do deslizamento.
            if (ForwardSpeed > 4f) target += Mathf.Clamp(SlipAngle, -38f, 38f) * CounterSteer * (1f - 0.55f * Mathf.Abs(Input.Steer) * (Input.Steer * SlipAngle < 0f ? 1f : 0f));
            target = Mathf.Clamp(target, -40f, 40f);
            steer = Mathf.MoveTowards(steer, target, dt * 210f);
            // Geometria de Ackermann, pela metade: a roda de dentro da curva faz um raio menor e vira mais.
            float inner = steer, outer = steer, sharp = Mathf.Abs(steer);
            if (sharp > 2f)
            {
                float turn = 1f / Mathf.Tan(sharp * Mathf.Deg2Rad), part = 0.5f * Spec.HalfTrack / (Spec.FrontAxle - Spec.RearAxle);
                inner = Mathf.Sign(steer) * Mathf.Atan(1f / (turn - part)) * Mathf.Rad2Deg;
                outer = Mathf.Sign(steer) * Mathf.Atan(1f / (turn + part)) * Mathf.Rad2Deg;
            }
            Wheels[0].steerAngle = (steer < 0f ? inner : outer) + crooked;
            Wheels[1].steerAngle = (steer < 0f ? outer : inner) + crooked;
        }

        void Drive(float dt, Vector3 forward)
        {
            float front = Axle(0), rear = Axle(2);
            // O motor gira com as rodas que ele empurra: o diferencial central faz a média entre os eixos.
            float throttle = Engaged ? EffectiveThrottle : 0f, omega = Mathf.Lerp(rear, front, Spec.Front) * RpmToRad;
            float total = Drivetrain.Step(dt, throttle, omega, ForwardSpeed, Spec.WheelRadius, EffectiveBrake) * Power;
            // Motor batido: primeiro fraco, depois engasgando.
            total *= Health > 0.5f ? 0.85f + 0.15f * Health : Mathf.Lerp(0.6f, 0.925f, Health * 2f);
            // Radiador furado: ferve aos poucos com o pé embaixo e tira até um quarto da força. Escape amassado sufoca um pouco.
            Overheat = Mathf.Clamp01(Overheat + (FrontHurt > 0.25f && !Spec.RearEngine ? throttle * FrontHurt * 0.09f : 0f) * dt - (1.15f - throttle) * 0.03f * dt);
            if (total > 0f) total *= (1f - 0.25f * Mathf.Clamp01((Overheat - 0.55f) * 2.5f)) * (1f - 0.05f * RearHurt);
            if (Wrecked || Health < 0.15f && Noise.Hash((int)(Time.time * 8f), 3) > 0.72f) total = 0f;
            float limp = Limp, going = Mathf.Abs(ForwardSpeed);
            stalled -= dt;
            if (stalled > 0f || limp <= 0f) total = 0f;
            else if (limp < 100f) total *= Mathf.Clamp01((limp - going) / (limp * 0.35f));
            if (!Engaged) { total = 0f; RevInNeutral(dt); }
            // Controle de estabilidade: quem solta o volante (ou vira contra) no meio da derrapagem quer sair dela, e o motor alivia.
            if (total > 0f && ForwardSpeed > 6f) total *= 1f - 0.9f * Mathf.InverseLerp(10f, 24f, Mathf.Abs(SlipAngle)) * Leaving;
            if (total > 0f) total *= 1f - 0.35f * Unstable;

            float hand = Mathf.Clamp01(Input.Handbrake);
            // Diferencial central: passa torque do eixo que dispara para o que está agarrado.
            float toFront = Spec.Front;
            if (Spec.Center > 0f) toFront = Mathf.Clamp01(toFront + Mathf.Clamp((rear - front) * 0.0025f, -1f, 1f) * Spec.Center);
            AbsActive = TractionActive = false;
            for (int i = 0; i < 4; i++)
            {
                WheelCollider w = Wheels[i];
                if (Tyres[i] == Tyre.Lost) { w.motorTorque = 0f; w.brakeTorque = limp <= 0f ? Spec.Mass * 0.9f : 0f; Scrape(w, 1f); continue; }
                bool back = i >= 2;
                float rolling = w.rpm * RpmToRad * w.radius;
                float slip = (rolling - ForwardSpeed) / Mathf.Max(Mathf.Abs(ForwardSpeed), 4f);

                // Diferencial do eixo: aberto divide meio a meio; o autoblocante manda mais para a roda que gira menos.
                float share = (back ? 1f - toFront : toFront) * 0.5f;
                share *= 1f + Mathf.Clamp(((back ? rear : front) - w.rpm) * 0.006f, -1f, 1f) * Spec.Lock;
                if (back) share *= 1f - Mathf.Clamp01(hand * 3f); // o freio de mão desacopla o eixo traseiro
                float torque = total * share;
                float excess = Mathf.Abs(slip) - 0.28f;
                if (excess > 0f && slip * torque > 0f) { torque *= 1f - TractionControl * (1f - 0.6f * Drifting) * Mathf.Clamp01(excess * 2.2f); if (excess > 0.1f) TractionActive = true; }
                w.motorTorque = torque;

                // Freio: a força de trás acompanha o peso que sobrou lá, e o ABS alivia cada roda no ponto em que ela ia travar.
                float brake = EffectiveBrake * (back ? rearBrake * Mathf.Clamp(0.5f + 0.6f * States[i].Load, 0.6f, 1.1f) : frontBrake);
                float locking = -slip * Mathf.Sign(ForwardSpeed), limit = peakAlong[i] * 0.95f;
                bool saving = brake > 0f && locking > limit && Mathf.Abs(ForwardSpeed) > 3f;
                abs[i] = saving ? Mathf.Max(0.2f, abs[i] - dt * 16f * Mathf.Min(2f, locking / limit)) : Mathf.Min(1f, abs[i] + dt * 12f);
                if (abs[i] < 0.9f) { brake *= abs[i]; if (EffectiveBrake > 0.2f) AbsActive = true; }
                if (back) brake += hand * handbrake;
                if (!Engaged) brake = 4500f;
                // Parado e sem comando: segura o carro em ladeira.
                else if (throttle < 0.02f && EffectiveBrake < 0.02f && Mathf.Abs(ForwardSpeed) < 0.5f) brake += 400f;
                // Pneu murcho rola pesado e puxa o carro para o lado dele.
                if (Tyres[i] == Tyre.Burst) Scrape(w, 0.7f);
                if (limp <= 0f) brake += Spec.Mass * 1.2f;
                w.brakeTorque = brake;
            }
        }

        readonly float[] abs = { 1f, 1f, 1f, 1f };

        /// <summary>Giro médio das rodas inteiras de um eixo; se ele perdeu as duas, vale o do outro.</summary>
        float Axle(int i)
        {
            bool a = Tyres[i] != Tyre.Lost, b = Tyres[i + 1] != Tyre.Lost;
            if (a && b) return (Wheels[i].rpm + Wheels[i + 1].rpm) * 0.5f;
            if (a || b) return Wheels[a ? i : i + 1].rpm;
            return Tyres[i ^ 2] != Tyre.Lost ? Wheels[i ^ 2].rpm : Wheels[(i ^ 2) + 1].rpm;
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

        /// <summary>De 0 a 1: o piloto soltou o volante ou virou contra, querendo sair da derrapagem. Virando para dentro, é drift de propósito.</summary>
        float Leaving
        {
            get
            {
                float against = Input.Steer * Mathf.Sign(SlipAngle);
                return Mathf.Lerp(Mathf.Clamp01(1f + against * 4f), Mathf.Clamp01(against * 2f - 1f), Drifting);
            }
        }

        /// <summary>De 0 a 1: a traseira está querendo passar da frente sem ninguém ter pedido. Com o freio de mão ou em drift é zero.</summary>
        float Unstable
        {
            get
            {
                if (ForwardSpeed < 6f || GroundedWheels < 2) return 0f;
                bool opening = Vector3.Dot(Body.angularVelocity, Body.rotation * Vector3.up) * SlipAngle < 0f;
                return opening ? Mathf.InverseLerp(6f, 17f, Mathf.Abs(SlipAngle)) * (1f - Drifting) * (1f - Mathf.Clamp01(Input.Handbrake * 2f)) * Stability : 0f;
            }
        }

        void Stabilize(float dt, Vector3 up, Vector3 velocity)
        {
            // Batente de borracha no fim do curso: o pouso de um salto comprime tudo e volta, em vez de bater seco.
            // A borracha engole a pancada: empurra mais enquanto fecha e devolve só uma parte, e o carro não quica de novo.
            for (int i = 0; i < 4; i++)
            {
                float deep = 0.28f - travel[i];
                extra[i] = 0f;
                if (deep > 0f && States[i].Grounded) { extra[i] = Spec.Spring * 2.2f * deep * Spec.Travel * (1f + Mathf.Clamp(pace[i] * 0.6f, -0.8f, 0.8f)); Body.AddForceAtPosition(up * extra[i], Wheels[i].transform.position); }
            }
            // Barras estabilizadoras: transferem carga entre as rodas do mesmo eixo.
            for (int axle = 0; axle < 4; axle += 2)
            {
                float force = (travel[axle] - travel[axle + 1]) * Spec.AntiRoll * (axle == 0 ? 0.90f : 0.56f);
                // A barra só tira de uma roda o que põe na outra, e nunca mais do que ela tem.
                float moved = Mathf.Clamp(force, -0.6f * Mathf.Min(sprung[axle], sprung[axle + 1]), 0.6f * Mathf.Min(sprung[axle], sprung[axle + 1]));
                extra[axle] -= moved;
                extra[axle + 1] += moved;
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
            if (GroundedWheels > 0)
            {
                // Pressão do ar em cada eixo: a asa carrega a traseira, e no vácuo a frente perde um pouco da dela.
                float press = Spec.Downforce * speed * speed, rearPart = Spec.Wing > 0 || Spec.Fin ? 0.58f : 0.52f;
                Body.AddForceAtPosition(up * (-press * (1f - rearPart) * (1f - 0.3f * Draft)), Body.position + Body.rotation * new Vector3(0f, Spec.MassHeight, Spec.FrontAxle));
                Body.AddForceAtPosition(up * (-press * rearPart * (WingLost ? 0.55f : 1f)), Body.position + Body.rotation * new Vector3(0f, Spec.MassHeight, Spec.RearAxle));
            }

            belly -= dt;
            if (belly > 0f && EffectiveThrottle > 0.5f && Limp > 100f && speed < 3f)
                Body.AddForce((up * 3.5f + Body.rotation * Vector3.forward * (Drivetrain.Gear < 0 ? -2.5f : 2.5f)) * Body.mass);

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
                // Controle de estabilidade: segura a traseira antes de ela passar da frente, com o que uma roda freada conseguiria.
                float unstable = Unstable;
                if (unstable > 0f)
                {
                    float most = Body.mass * 9.81f * 0.55f * Spec.HalfTrack;
                    Body.AddTorque(up * Mathf.Clamp((-yaw * 7f + SlipAngle * Mathf.Deg2Rad * 4f) * Body.mass * unstable, -most, most));
                    if (unstable > 0.25f) TractionActive = true;
                }
                // Drift de propósito: o volante escolhe o ângulo (para dentro abre, contra fecha, solto endireita em um segundo) e o carro o segura.
                if (Drifting > 0f && Input.Handbrake < 0.5f)
                {
                    float into = -Input.Steer * Mathf.Sign(SlipAngle), goal = into > 0f ? Mathf.Lerp(26f, 38f, into) : Mathf.Lerp(26f, 5f, Mathf.Max(-into, Mathf.InverseLerp(0.5f, 1.1f, loose)));
                    float off = Mathf.Clamp((goal - Mathf.Abs(SlipAngle)) * Mathf.Deg2Rad * 26f - opened * 5f, -9f, 9f);
                    Body.AddTorque(up * (-Mathf.Sign(SlipAngle) * off * Body.mass * Drifting * Mathf.Clamp01(EffectiveThrottle * 2f)));
                }
                if (ForwardSpeed > 6f) Body.AddTorque(up * (SlipAngle * Mathf.Deg2Rad * Body.mass * 3f * Leaving * Mathf.InverseLerp(8f, 20f, Mathf.Abs(SlipAngle))));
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

        float sparked, belly;

        /// <summary>Raspar na mureta ou em outro carro vai achatando a lateral aos poucos, sem estragar a mecânica.</summary>
        void OnCollisionStay(Collision collision)
        {
            if (collision.contactCount > 0 && !Puppet && !Wrecked)
            {
                ContactPoint c = collision.GetContact(0);
                float rub = collision.relativeVelocity.magnitude;
                if (rub > 4f && Time.time >= sparked && Scraped != null) { sparked = Time.time + 0.05f; Scraped(c.point, c.normal, rub); }
                // Assoalho apoiado num monte de neve ou numa pedra, com as rodas no ar: alivia o peso e deixa o carro escorregar para fora.
                if (c.normal.y > 0.6f && transform.up.y > 0.6f && Engaged && rub < 2f) belly = 0.1f;
            }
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
