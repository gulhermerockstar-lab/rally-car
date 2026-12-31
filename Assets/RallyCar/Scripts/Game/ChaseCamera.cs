using UnityEngine;

namespace RallyCar
{
    /// <summary>Chase, far and bonnet views, plus a slow orbit for the title and end screens.</summary>
    public class ChaseCamera : MonoBehaviour
    {
        public enum View { Chase, Far, Bonnet }

        public View Current { get; private set; }
        public bool Orbit;

        CarController car;
        Camera lens;
        Vector3 heading = Vector3.forward;
        Vector3 position;
        float orbitAngle = 35f;
        float shake;

        public static ChaseCamera Create(CarController target)
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            ChaseCamera c = go.AddComponent<ChaseCamera>();
            c.lens = go.AddComponent<Camera>();
            c.lens.nearClipPlane = 0.15f;
            c.lens.farClipPlane = 1700f;
            c.lens.allowHDR = false;
            go.AddComponent<AudioListener>();
            c.car = target;
            target.Impact += force => c.shake = Mathf.Max(c.shake, Mathf.Clamp01(force / 14f));
            c.Snap();
            return c;
        }

        public void NextView() { Current = (View)(((int)Current + 1) % 3); Snap(); }

        /// <summary>Jumps to the resting pose, for restarts and view changes.</summary>
        public void Snap()
        {
            heading = Flat(car.transform.forward);
            position = ChasePosition();
            shake = 0f;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            Transform body = car.transform;

            if (Orbit)
            {
                orbitAngle += 5f * dt;
                Vector3 around = Quaternion.Euler(0f, orbitAngle, 0f) * new Vector3(0f, 0f, 6.2f);
                Place(body.position + around + Vector3.up * 1.7f, body.position + Vector3.up * 0.75f + transform.right * 1.2f, 50f, dt);
                return;
            }
            if (Time.timeScale == 0f) return;

            float speed = car.Velocity.magnitude;
            float fov = Mathf.Lerp(60f, 78f, Mathf.Clamp01(speed / 50f));
            if (Current == View.Bonnet)
            {
                transform.SetPositionAndRotation(body.TransformPoint(0f, 1.28f, 0.45f), body.rotation * Quaternion.Euler(4f, 0f, 0f));
                lens.fieldOfView = Mathf.Lerp(lens.fieldOfView, fov + 4f, 1f - Mathf.Exp(-6f * dt));
                AddShake(dt);
                return;
            }

            // Look between the nose and the direction of travel, so a drift shows the car sideways.
            Vector3 travel = Flat(car.Velocity);
            float blend = car.ForwardSpeed > 4f ? 0.6f : 0f;
            Vector3 wanted = Vector3.Slerp(Flat(body.forward), travel, blend);
            heading = Vector3.Slerp(heading, wanted, 1f - Mathf.Exp(-5.5f * dt)).normalized;

            position = Vector3.Lerp(position, ChasePosition(), 1f - Mathf.Exp(-16f * dt));
            Place(position, body.position + Vector3.up * 1.15f + heading * 2.5f, fov, dt);
            AddShake(dt);
        }

        Vector3 ChasePosition()
        {
            bool far = Current == View.Far;
            return car.transform.position - heading * (far ? 8.6f : 5.6f) + Vector3.up * (far ? 3.4f : 2.15f);
        }

        void Place(Vector3 from, Vector3 lookAt, float fov, float dt)
        {
            // Never sink into a snow bank.
            RaycastHit hit;
            if (Physics.Raycast(from + Vector3.up * 8f, Vector3.down, out hit, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider is MeshCollider)
            {
                from.y = Mathf.Max(from.y, hit.point.y + 0.7f);
            }
            transform.position = from;
            transform.rotation = Quaternion.LookRotation(lookAt - from, Vector3.up);
            lens.fieldOfView = Mathf.Lerp(lens.fieldOfView, fov, 1f - Mathf.Exp(-6f * dt));
        }

        void AddShake(float dt)
        {
            shake = Mathf.MoveTowards(shake, 0f, dt * 2.2f);
            float rough = car.GroundedWheels > 0 ? Mathf.Clamp01(car.Velocity.magnitude / 55f) * 0.05f : 0f;
            float amount = shake * shake * 2.5f + rough;
            float t = Time.time * 23f;
            transform.rotation *= Quaternion.Euler((Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f * amount, (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f * amount, 0f);
        }

        Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.01f ? v.normalized : heading;
        }
    }
}
