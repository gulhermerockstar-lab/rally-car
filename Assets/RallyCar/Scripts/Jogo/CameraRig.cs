using UnityEngine;

namespace RallyCar
{
    /// <summary>O número vai gravado nas preferências: vista nova entra sempre no fim.</summary>
    public enum CameraView { Chase, Bonnet, Interior, Far }

    /// <summary>Câmeras de perseguição (perto e longe), capô e interior, mais a volta lenta em torno do carro no menu.</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour
    {
        public CameraView View { get; private set; }
        /// <summary>Ligado no menu e depois da chegada.</summary>
        public bool Orbit;
        /// <summary>Na garagem o carro fica à direita dos menus: desloca o centro da tela, de -1 a 1.</summary>
        public float Shift;
        /// <summary>Quanto o dedo já girou o carro na garagem, em graus.</summary>
        public float Spin;

        /// <summary>Mostra a traseira por alguns segundos: é onde o fogo do escapamento aparece.</summary>
        public void ShowTail() { tail = 3.5f; }

        /// <summary>Mostra a frente do carro enquanto estiver ligado.</summary>
        public bool Front;

        const float Hold = 2.5f;
        float yaw, pitch, rest;
        bool centering;

        /// <summary>Gira a câmera pelo dedo, mouse ou analógico. Do dedo e do mouse ela fica onde foi deixada; do analógico, andando, volta sozinha.</summary>
        void Turn(float dt)
        {
            Vector2 move = TouchPad.Look;
            TouchPad.Look = Vector2.zero;
            if (TouchPad.Center) { TouchPad.Center = TouchPad.Parked = false; centering = true; }
            if (Front)
            {
                TouchPad.Parked = centering = false;
                yaw = Mathf.LerpAngle(yaw, 180f, 1f - Mathf.Exp(-dt * 12f));
                pitch = Mathf.Lerp(pitch, 0f, 1f - Mathf.Exp(-dt * 12f));
                rest = Hold - 0.2f;
                return;
            }
            bool held = TouchPad.Looking || move != Vector2.zero;
            if (held)
            {
                rest = 0f;
                centering = false;
                yaw = Mathf.Repeat(yaw + move.x + 180f, 360f) - 180f;
                pitch = Mathf.Clamp(pitch - move.y * 0.5f, -22f, 50f);
            }
            else rest += dt;
            if (!Outside) yaw = Mathf.Clamp(yaw, -140f, 140f);
            // Parado ou destruído, a câmera fica onde foi deixada.
            if (!held && (centering || !TouchPad.Parked && rest > Hold && car.SpeedKmh > 8f && !car.Wrecked))
            {
                float k = 1f - Mathf.Exp(-dt * (centering ? 9f : 4f));
                yaw = Mathf.Lerp(yaw, 0f, k);
                pitch = Mathf.Lerp(pitch, 0f, k);
                if (Mathf.Abs(yaw) < 0.1f) yaw = 0f;
                if (Mathf.Abs(pitch) < 0.1f) pitch = 0f;
                if (yaw == 0f && pitch == 0f) centering = false;
            }
        }

        /// <summary>Volta a câmera para trás do carro.</summary>
        void Straight() { yaw = pitch = 0f; rest = Hold; centering = TouchPad.Parked = TouchPad.Center = false; TouchPad.Look = Vector2.zero; }

        /// <summary>Altura do carro sem os pulinhos da suspensão. Acompanha ladeiras sem atraso, porque também aprende a velocidade de subida.</summary>
        float Ride(float y, float dt)
        {
            const float quick = 6f;
            ride += climb * dt;
            float miss = y - ride;
            ride += miss * (1f - Mathf.Exp(-2f * quick * dt));
            climb += miss * quick * quick * dt;
            // Saltos e quedas: nunca se afasta mais de meio metro do carro.
            ride = Mathf.Clamp(ride, y - 0.5f, y + 0.5f);
            return ride;
        }

        float tail;
        Camera cam;
        CarController car;
        CarInterior inside;
        World world;
        Vector3 heading, aim, shake;
        Vector3 level = Vector3.up; // inclinação da cabeça do piloto, sem os solavancos da suspensão
        float nod;
        float ride, climb, pace; // altura, subida e velocidade do carro já filtradas, para a câmera de trás não tremer
        float distance = 5.6f, bump, orbitAngle = 205f, lastVertical;

        public void Setup(CarController target, World scenery)
        {
            cam = GetComponent<Camera>();
            car = target;
            inside = target.GetComponent<CarInterior>();
            if (inside == null) inside = target.gameObject.AddComponent<CarInterior>();
            inside.Setup(target);
            world = scenery;
            car.Impact += OnImpact;
            Snap();
        }

        /// <summary>Troca de mapa: o cenário é o mesmo objeto, mas o carro muda de lugar.</summary>
        public void SetView(int view) { SetView((CameraView)Mathf.Clamp(view, 0, 3)); }

        void OnDestroy() { if (car != null) car.Impact -= OnImpact; }
        void OnImpact(float speed, Vector3 point) { bump = Mathf.Max(bump, Mathf.Clamp01(speed / 14f)); }

        /// <summary>De perto, de longe, capô e interior, nessa ordem.</summary>
        public void Next() { SetView(View == CameraView.Chase ? CameraView.Far : View == CameraView.Far ? CameraView.Bonnet : View == CameraView.Bonnet ? CameraView.Interior : CameraView.Chase); }

        /// <summary>Câmera atrás do carro, e não dentro dele.</summary>
        bool Outside { get { return View == CameraView.Chase || View == CameraView.Far; } }
        float Back { get { return View == CameraView.Far ? 7.9f : 5.2f; } }

        public void SetView(CameraView view)
        {
            View = view;
            Snap();
        }

        /// <summary>Vai direto para trás do carro, sem transição.</summary>
        public void Snap()
        {
            if (car == null) return;
            Vector3 f = car.transform.forward;
            heading = aim = new Vector3(f.x, 0f, f.z).normalized;
            ride = car.transform.position.y;
            climb = 0f;
            pace = car.Body != null ? car.SpeedKmh : 0f;
            distance = Back + 0.4f;
            level = car.transform.up;
            nod = f.y;
            bump = 0f;
            Straight();
            world.ReviewAll();
        }

        void LateUpdate()
        {
            if (car == null || car.Spec == null || world.Tiles == null || !car.gameObject.activeInHierarchy) return;
            float dt = Time.deltaTime;
            Transform t = car.transform;
            float speed = car.SpeedKmh, fov;

            // Tremor: velocidade, neve funda e pancadas.
            bump = Mathf.MoveTowards(bump, 0f, dt * 2.2f);
            float vertical = car.Body.linearVelocity.y;
            if (car.GroundedWheels > 0 && vertical - lastVertical > 3f) bump = Mathf.Max(bump, 0.35f);
            lastVertical = vertical;
            // Só as pancadas balançam a câmera.
            bool outside = Outside;
            float strength = outside ? bump * 0.035f : bump * 0.05f;
            float time = Time.time * (outside ? 11f : 23f);
            shake = new Vector3(Mathf.PerlinNoise(time, 0f) - 0.5f, Mathf.PerlinNoise(0f, time) - 0.5f, 0f) * (strength * 2f);

            if (!Orbit) Turn(Time.unscaledDeltaTime);
            pace = Mathf.Lerp(pace, speed, 1f - Mathf.Exp(-dt * 6f));
            float rush = Mathf.Clamp01(pace / 190f);
            if (Orbit)
            {
                if (Spin != 0f) tail = 0f;
                tail = Mathf.Max(0f, tail - Time.unscaledDeltaTime);
                if (tail > 0f) orbitAngle = Mathf.LerpAngle(orbitAngle, t.eulerAngles.y + 212f, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 5f));
                else orbitAngle += Spin == 0f ? Time.unscaledDeltaTime * 9f : Spin;
                Spin = 0f;
                Vector3 center = t.position + Vector3.up * 0.75f;
                Vector3 p = center + Quaternion.Euler(0f, orbitAngle, 0f) * new Vector3(0f, 0.75f, 5.6f + (car.Spec.Keys[car.Spec.Keys.Length - 1][0] - car.Spec.Keys[0][0]) * 0.2f);
                p.y = Mathf.Max(p.y, world.Tiles.GroundHeight(p.x, p.z) + 0.5f);
                fov = 42f;
                Quaternion q = Quaternion.LookRotation(center - p);
                // Metade do ângulo de visão horizontal vezes o deslocamento pedido.
                float half = Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * cam.aspect) * Mathf.Rad2Deg;
                transform.SetPositionAndRotation(p, Quaternion.AngleAxis(-half * Shift, Vector3.up) * q);
            }
            else if (Outside)
            {
                // Segue a direção do movimento: no drift dá para ver o carro de lado.
                Vector3 v = car.Body.linearVelocity;
                v.y = 0f;
                Vector3 forward = new Vector3(t.forward.x, 0f, t.forward.z).normalized;
                Vector3 want = v.magnitude > 4f && car.ForwardSpeed > 0f ? Vector3.Slerp(forward, v.normalized, 0.45f) : forward;
                // Dois filtros seguidos: a velocidade só muda a cada passo da física, e um filtro só deixaria passar os degraus.
                float soft = 1f - Mathf.Exp(-dt * 13f);
                aim = Vector3.Slerp(aim, want, soft).normalized;
                heading = Vector3.Slerp(heading, aim, soft).normalized;
                Vector3 at = t.position;
                at.y = Ride(at.y, dt);
                distance = Mathf.Lerp(distance, Back + Mathf.Max(0f, -2.08f - car.Spec.Keys[0][0]) + pace * 0.0075f, 1f - Mathf.Exp(-dt * 3f));
                float high = (View == CameraView.Far ? 3.35f : 2.5f) + (car.Spec.Cabin[7] + car.Spec.Lift - 1.425f) * 0.8f, far = distance;
                Vector3 side = heading;
                // Câmera girada: passa a olhar para o carro, e não para a estrada na frente dele.
                float turned = Mathf.Clamp01(Mathf.Abs(yaw) / 45f + Mathf.Abs(pitch) / 25f);
                if (turned > 0f)
                {
                    side = Quaternion.AngleAxis(yaw, Vector3.up) * heading;
                    float radius = Mathf.Sqrt(far * far + high * high), angle = Mathf.Clamp(Mathf.Atan2(high, far) * Mathf.Rad2Deg + pitch, 3f, 74f) * Mathf.Deg2Rad;
                    far = Mathf.Cos(angle) * radius;
                    high = Mathf.Sin(angle) * radius;
                }
                Vector3 p = at - side * far + Vector3.up * high;
                p.y = Mathf.Max(p.y, world.Tiles.GroundHeight(p.x, p.z) + 0.8f);
                Vector3 look = at + Vector3.up * (1f - 0.25f * turned) + side * (5f * (1f - turned)) - p;
                transform.SetPositionAndRotation(p + shake, Quaternion.LookRotation(look));
                fov = (View == CameraView.Far ? 54f : 58f) + Mathf.Clamp01(pace / 170f) * (View == CameraView.Far ? 12f : 16f) + car.Draft * 4f;
            }
            else
            {
                bool bonnet = View == CameraView.Bonnet;
                Vector3 eye = t.TransformPoint(bonnet ? car.Spec.BonnetEye : CarMeshes.Eye(car.Spec));
                // Olha um pouco para dentro da curva, como um piloto.
                float turn = Mathf.Clamp(car.Wheels[0].steerAngle * 0.22f, -7f, 7f);
                // O pescoço amortece: a cabeça acompanha ladeiras e curvas, mas não cada buraco que a suspensão sente.
                float neck = 1f - Mathf.Exp(-dt * (bonnet ? 9f : 14f));
                level = Vector3.Slerp(level, t.up, neck).normalized;
                nod = Mathf.Lerp(nod, t.forward.y, neck);
                Vector3 ahead = new Vector3(t.forward.x, nod, t.forward.z);
                Quaternion head = Vector3.Dot(level, t.up) > 0.5f ? Quaternion.LookRotation(ahead, level) : t.rotation; // capotando, vai junto
                // De dentro o painel está a um palmo do rosto: meio caminho entre o carro e o horizonte, para nenhum dos dois sacudir.
                if (!bonnet) head = Quaternion.Slerp(t.rotation, head, 0.5f);
                Quaternion q = head * Quaternion.Euler((bonnet ? 4f : 3f) + pitch * 0.6f, turn + yaw, 0f);
                transform.SetPositionAndRotation(eye + t.rotation * (shake * 0.5f), q);
                fov = (bonnet ? 66f : 64f) + rush * (bonnet ? 11f : 8f) + car.Draft * 2f;
            }
            // Telas mais largas que 16:9 mantêm o campo vertical; mais estreitas abrem um pouco.
            float narrow = Mathf.Clamp(1.7778f / Mathf.Max(cam.aspect, 0.6f), 1f, 1.5f);
            cam.fieldOfView = Mathf.Min(fov * narrow, 95f);
            inside.Show(View == CameraView.Interior && !Orbit, Orbit, transform.position);
        }
    }
}
