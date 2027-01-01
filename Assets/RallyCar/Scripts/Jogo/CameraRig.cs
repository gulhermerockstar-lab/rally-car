using UnityEngine;

namespace RallyCar
{
    public enum CameraView { Chase, Bonnet, Interior }

    /// <summary>Câmeras de perseguição, capô e interior, mais a volta lenta em torno do carro no menu.</summary>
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

        float tail;
        Camera cam;
        CarController car;
        CarEffects effects;
        World world;
        Vector3 heading, shake;
        float distance = 5.6f, bump, orbitAngle = 205f, lastVertical;

        public void Setup(CarController target, World scenery)
        {
            cam = GetComponent<Camera>();
            car = target;
            effects = target.GetComponent<CarEffects>();
            world = scenery;
            car.Impact += OnImpact;
            Snap();
        }

        /// <summary>Troca de mapa: o cenário é o mesmo objeto, mas o carro muda de lugar.</summary>
        public void SetView(int view) { SetView((CameraView)Mathf.Clamp(view, 0, 2)); }

        void OnDestroy() { if (car != null) car.Impact -= OnImpact; }
        void OnImpact(float speed, Vector3 point) { bump = Mathf.Max(bump, Mathf.Clamp01(speed / 14f)); }

        public void Next() { SetView((CameraView)(((int)View + 1) % 3)); }

        public void SetView(CameraView view)
        {
            View = view;
            effects.ShowInterior(view == CameraView.Interior && !Orbit);
            Snap();
        }

        /// <summary>Vai direto para trás do carro, sem transição.</summary>
        public void Snap()
        {
            if (car == null) return;
            Vector3 f = car.transform.forward;
            heading = new Vector3(f.x, 0f, f.z).normalized;
            distance = 5.6f;
            bump = 0f;
            world.ReviewAll();
        }

        void LateUpdate()
        {
            if (car == null || car.Spec == null || world.Tiles == null || !car.gameObject.activeInHierarchy) return;
            float dt = Time.deltaTime;
            Transform t = car.transform;
            float speed = car.SpeedKmh, fov;
            effects.ShowInterior(View == CameraView.Interior && !Orbit);

            // Tremor: velocidade, neve funda e pancadas.
            bump = Mathf.MoveTowards(bump, 0f, dt * 2.2f);
            float vertical = car.Body.linearVelocity.y;
            if (car.GroundedWheels > 0 && vertical - lastVertical > 3f) bump = Mathf.Max(bump, 0.35f);
            lastVertical = vertical;
            float strength = car.GroundedWheels > 0 ? Mathf.Clamp01(speed / 190f) * 0.012f + bump * 0.09f : bump * 0.05f;
            float time = Time.time * 23f;
            shake = new Vector3(Mathf.PerlinNoise(time, 0f) - 0.5f, Mathf.PerlinNoise(0f, time) - 0.5f, 0f) * (strength * 2f);

            if (Orbit)
            {
                if (Spin != 0f) tail = 0f;
                tail = Mathf.Max(0f, tail - Time.unscaledDeltaTime);
                if (tail > 0f) orbitAngle = Mathf.LerpAngle(orbitAngle, t.eulerAngles.y + 212f, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 5f));
                else orbitAngle += Spin == 0f ? Time.unscaledDeltaTime * 9f : Spin;
                Spin = 0f;
                Vector3 center = t.position + Vector3.up * 0.75f;
                Vector3 p = center + Quaternion.Euler(0f, orbitAngle, 0f) * new Vector3(0f, 0.75f, (car.Spec.Bike ? 3.2f : 5.6f) + (car.Spec.Keys[car.Spec.Keys.Length - 1][0] - car.Spec.Keys[0][0]) * 0.2f);
                p.y = Mathf.Max(p.y, world.Tiles.GroundHeight(p.x, p.z) + 0.5f);
                fov = 42f;
                Quaternion q = Quaternion.LookRotation(center - p);
                // Metade do ângulo de visão horizontal vezes o deslocamento pedido.
                float half = Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * cam.aspect) * Mathf.Rad2Deg;
                transform.SetPositionAndRotation(p, Quaternion.AngleAxis(-half * Shift, Vector3.up) * q);
            }
            else if (View == CameraView.Chase)
            {
                // Segue a direção do movimento: no drift dá para ver o carro de lado.
                Vector3 v = car.Body.linearVelocity;
                v.y = 0f;
                Vector3 forward = new Vector3(t.forward.x, 0f, t.forward.z).normalized;
                Vector3 want = v.magnitude > 4f && car.ForwardSpeed > 0f ? Vector3.Slerp(forward, v.normalized, 0.45f) : forward;
                heading = Vector3.Slerp(heading, want, 1f - Mathf.Exp(-dt * 6.5f)).normalized;
                distance = Mathf.Lerp(distance, car.Spec.Bike ? 4.1f + speed * 0.0055f : 5.2f + Mathf.Max(0f, -2.08f - car.Spec.Keys[0][0]) + speed * 0.0075f, 1f - Mathf.Exp(-dt * 3f));
                Vector3 p = t.position - heading * distance + Vector3.up * (car.Spec.Bike ? 2.05f : 2.5f + (car.Spec.Cabin[7] + car.Spec.Lift - 1.425f) * 0.8f);
                p.y = Mathf.Max(p.y, world.Tiles.GroundHeight(p.x, p.z) + 0.8f);
                Vector3 look = t.position + Vector3.up * 1.0f + heading * 5f - p;
                transform.SetPositionAndRotation(p + shake, Quaternion.LookRotation(look));
                fov = 58f + Mathf.Clamp01(speed / 170f) * 16f;
            }
            else
            {
                bool bonnet = View == CameraView.Bonnet;
                bool bike = car.Spec.Bike;
                Vector3 eye = (bike ? car.Pose : t).TransformPoint(bonnet ? car.Spec.BonnetEye : car.Spec.DriverEye);
                // Olha um pouco para dentro da curva, como um piloto.
                float turn = Mathf.Clamp(car.Wheels[0].steerAngle * 0.22f, -7f, 7f);
                // Na moto o horizonte acompanha parte da inclinação e da empinada.
                Quaternion q = (bike ? Quaternion.Slerp(t.rotation, car.Pose.rotation, 0.6f) : t.rotation) * Quaternion.Euler(bonnet ? 4f : bike ? 14f : 3f, turn, 0f);
                transform.SetPositionAndRotation(eye + t.rotation * (shake * 0.5f), q);
                fov = bonnet ? 68f : 66f;
            }
            // Telas mais largas que 16:9 mantêm o campo vertical; mais estreitas abrem um pouco.
            float narrow = Mathf.Clamp(1.7778f / Mathf.Max(cam.aspect, 0.6f), 1f, 1.5f);
            cam.fieldOfView = Mathf.Min(fov * narrow, 95f);
        }
    }
}
