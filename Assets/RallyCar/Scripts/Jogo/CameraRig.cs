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

        static readonly Vector3 BonnetEye = new Vector3(0f, 1.12f, 0.72f);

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
        }

        void LateUpdate()
        {
            if (car == null) return;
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
                orbitAngle += dt * 9f;
                Vector3 center = t.position + Vector3.up * 0.75f;
                Vector3 p = center + Quaternion.Euler(0f, orbitAngle, 0f) * new Vector3(0f, 0.75f, 6.4f);
                p.y = Mathf.Max(p.y, world.Meshes.GroundHeight(p.x, p.z) + 0.5f);
                transform.SetPositionAndRotation(p, Quaternion.LookRotation(center - p));
                fov = 42f;
            }
            else if (View == CameraView.Chase)
            {
                // Segue a direção do movimento: no drift dá para ver o carro de lado.
                Vector3 v = car.Body.linearVelocity;
                v.y = 0f;
                Vector3 forward = new Vector3(t.forward.x, 0f, t.forward.z).normalized;
                Vector3 want = v.magnitude > 4f && car.ForwardSpeed > 0f ? Vector3.Slerp(forward, v.normalized, 0.45f) : forward;
                heading = Vector3.Slerp(heading, want, 1f - Mathf.Exp(-dt * 6.5f)).normalized;
                distance = Mathf.Lerp(distance, 5.2f + speed * 0.0075f, 1f - Mathf.Exp(-dt * 3f));
                Vector3 p = t.position - heading * distance + Vector3.up * 1.95f;
                p.y = Mathf.Max(p.y, world.Meshes.GroundHeight(p.x, p.z) + 0.8f);
                Vector3 look = t.position + Vector3.up * 0.95f + heading * 3f - p;
                transform.SetPositionAndRotation(p + shake, Quaternion.LookRotation(look));
                fov = 58f + Mathf.Clamp01(speed / 170f) * 16f;
            }
            else
            {
                bool bonnet = View == CameraView.Bonnet;
                Vector3 eye = t.TransformPoint(bonnet ? BonnetEye : CarMeshes.DriverEye);
                // Olha um pouco para dentro da curva, como um piloto.
                float turn = Mathf.Clamp(car.Wheels[0].steerAngle * 0.22f, -7f, 7f);
                Quaternion q = t.rotation * Quaternion.Euler(bonnet ? 4f : 3f, turn, 0f);
                transform.SetPositionAndRotation(eye + t.rotation * (shake * 0.5f), q);
                fov = bonnet ? 68f : 66f;
            }
            // Telas mais largas que 16:9 mantêm o campo vertical; mais estreitas abrem um pouco.
            float narrow = Mathf.Clamp(1.7778f / Mathf.Max(cam.aspect, 0.6f), 1f, 1.5f);
            cam.fieldOfView = Mathf.Min(fov * narrow, 95f);
        }
    }
}
