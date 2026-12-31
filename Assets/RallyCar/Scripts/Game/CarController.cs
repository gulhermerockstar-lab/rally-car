using System;
using UnityEngine;

namespace RallyCar
{
    /// <summary>Joins the VehicleModel to a Rigidbody: ray-cast suspension, tyre forces and wheel visuals.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class CarController : MonoBehaviour
    {
        const float Mass = 1250f;
        const float RayStart = 0.45f;       // above the hub at rest
        const float Droop = 0.102f;         // travel below rest; the springs carry the car at exactly this
        const float SpringRate = 30000f;    // N/m
        const float DamperRate = 3300f;     // N per m/s
        const float BumpStopTravel = 0.21f;
        const float BumpStopRate = 110000f;
        const float ForceHeight = 0.26f;    // forces act above the ground to limit body roll
        const float RoadGripLimit = 5.9f;   // metres from the centre line

        public VehicleModel Model { get; } = new VehicleModel();
        public Rigidbody Body { get; private set; }
        /// <summary>Speed along the car's nose, m/s.</summary>
        public float ForwardSpeed { get; private set; }
        public float SpeedKmh { get { return Body == null ? 0f : Velocity.magnitude * 3.6f; } }
        public float ThrottleApplied { get; private set; }
        public float BrakeApplied { get; private set; }
        public float HandbrakeApplied { get; private set; }
        public float RoadDistance { get; private set; }
        public float RoadLateral { get; private set; }
        public int GroundedWheels { get; private set; }
        public bool ControlsEnabled;
        public readonly Vector3[] ContactPoints = new Vector3[4];
        public readonly Vector3[] ContactNormals = new Vector3[4];
        public event Action<float> Impact;

        RallyInput input;
        TrackLayout track;
        readonly Transform[] hubs = new Transform[4];
        readonly float[] wheelTurn = new float[4];
        readonly Vector3[] wheelForward = new Vector3[4];
        readonly Vector3[] wheelRight = new Vector3[4];
        readonly float[] roadOffset = new float[4];
        Material brakeLights;
        static readonly int EmissionId = Shader.PropertyToID("_Emission");

        static readonly Vector3[] Hubs =
        {
            new Vector3(-0.80f, VehicleModel.WheelRadius, CarMesh.FrontAxle), new Vector3(0.80f, VehicleModel.WheelRadius, CarMesh.FrontAxle),
            new Vector3(-0.80f, VehicleModel.WheelRadius, CarMesh.RearAxle), new Vector3(0.80f, VehicleModel.WheelRadius, CarMesh.RearAxle)
        };

        public Vector3 Velocity
        {
#if UNITY_6000_0_OR_NEWER
            get { return Body.linearVelocity; }
            private set { Body.linearVelocity = value; }
#else
            get { return Body.velocity; }
            private set { Body.velocity = value; }
#endif
        }

        public static CarController Create(TrackLayout track, RallyInput input, Material paint, Material brakeLights)
        {
            GameObject go = new GameObject("Rally Car");
            go.layer = 2; // Ignore Raycast, so the suspension rays never hit the car itself
            go.AddComponent<Rigidbody>();
            CarController car = go.AddComponent<CarController>();
            car.Setup(track, input, paint, brakeLights);
            return car;
        }

        void Setup(TrackLayout trackLayout, RallyInput rallyInput, Material paint, Material lights)
        {
            track = trackLayout;
            input = rallyInput;
            brakeLights = lights;

            Body = GetComponent<Rigidbody>();
            BoxCollider hull = gameObject.AddComponent<BoxCollider>();
            hull.center = new Vector3(0f, 0.62f, 0f);
            hull.size = new Vector3(1.70f, 0.60f, 4.0f);
            BoxCollider cabin = gameObject.AddComponent<BoxCollider>();
            cabin.center = new Vector3(0f, 1.18f, -0.5f);
            cabin.size = new Vector3(1.25f, 0.55f, 1.8f);
            hull.sharedMaterial = cabin.sharedMaterial = WorldBuilder.SlipperySurface();

            Body.mass = Mass;
            Body.centerOfMass = new Vector3(0f, 0.42f, 0.02f);
            Body.inertiaTensor = new Vector3(1800f, 1900f, 620f);
            Body.inertiaTensorRotation = Quaternion.identity;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
#if UNITY_6000_0_OR_NEWER
            Body.linearDamping = 0f;
            Body.angularDamping = 0.35f;
#else
            Body.drag = 0f;
            Body.angularDrag = 0.35f;
#endif

            WorldBuilder.MeshObject("Body", CarMesh.Body(), paint, transform);
            WorldBuilder.MeshObject("Brake Lights", CarMesh.BrakeLights(), brakeLights, transform);
            Mesh wheel = WorldBuilder.ToMesh("Wheel", CarMesh.Wheel());
            for (int i = 0; i < 4; i++)
            {
                hubs[i] = WorldBuilder.MeshObject("Wheel " + i, wheel, paint, transform).transform;
                hubs[i].localPosition = Hubs[i];
            }
        }

        /// <summary>Puts the car on the road, at rest, facing forward.</summary>
        public void Place(float distanceFromGate)
        {
            TrackLayout.Sample s = track.At(distanceFromGate);
            Vector3 position = s.Position + Vector3.up * 0.12f;
            Quaternion rotation = Quaternion.LookRotation(s.Forward, Vector3.up);
            transform.SetPositionAndRotation(position, rotation);
            Body.position = position;
            Body.rotation = rotation;
            Velocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Model.Reset();
            RoadDistance = Mathf.Repeat(distanceFromGate, track.Length);
            RoadLateral = 0f;
            ForwardSpeed = 0f;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector3 velocity = Velocity;
            ForwardSpeed = Vector3.Dot(velocity, transform.forward);
            float sideSpeed = Vector3.Dot(velocity, transform.right);

            float distance, lateral, roadHeight;
            track.Project(Body.position.x, Body.position.z, out distance, out lateral, out roadHeight);
            RoadDistance = distance;
            RoadLateral = lateral;

            ReadPedals();
            Model.UpdateSteering(dt, ControlsEnabled ? input.Steer : 0f, ForwardSpeed, sideSpeed);

            Suspension();
            Model.Step(dt, ThrottleApplied, BrakeApplied, HandbrakeApplied, ForwardSpeed);
            TyreForces(velocity);
        }

        void ReadPedals()
        {
            if (!ControlsEnabled)
            {
                ThrottleApplied = 0f;
                BrakeApplied = 1f;
                HandbrakeApplied = 0f;
                return;
            }

            float throttle = input.Throttle, brake = input.Brake;
            Drivetrain box = Model.Drivetrain;
            if (box.Mode == GearboxMode.Automatic)
            {
                // The automatic selects reverse when the driver brakes at a standstill.
                if (box.Gear >= 1 && ForwardSpeed < 0.8f && brake > 0.1f && throttle < 0.05f) box.SetGear(-1);
                else if (box.Gear <= 0 && ForwardSpeed > -0.8f && throttle > 0.05f) box.SetGear(1);

                if (box.Gear == -1)
                {
                    float swap = throttle;
                    throttle = brake * 0.6f;
                    brake = swap;
                }
            }
            ThrottleApplied = throttle;
            BrakeApplied = brake;
            HandbrakeApplied = input.Handbrake;
        }

        void Suspension()
        {
            GroundedWheels = 0;
            Vector3 up = transform.up;
            Quaternion steer = Quaternion.AngleAxis(Model.SteerAngle, up);
            for (int i = 0; i < 4; i++)
            {
                WheelState w = Model.Wheels[i];
                Vector3 origin = transform.TransformPoint(Hubs[i] + Vector3.up * RayStart);
                float maxLength = RayStart + Droop + VehicleModel.WheelRadius;
                RaycastHit hit;
                w.Grounded = Physics.Raycast(origin, -up, out hit, maxLength, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (!w.Grounded)
                {
                    w.Load = w.VLong = w.VLat = 0f;
                    SetHub(i, -Droop);
                    continue;
                }

                GroundedWheels++;
                float compression = maxLength - hit.distance;
                Vector3 pointVelocity = Body.GetPointVelocity(hit.point);
                float load = compression * SpringRate - Vector3.Dot(pointVelocity, up) * DamperRate;
                if (compression > BumpStopTravel) load += (compression - BumpStopTravel) * BumpStopRate;
                w.Load = Mathf.Clamp(load, 0f, Mass * 9.81f * 1.6f);

                Vector3 forward = i < 2 ? steer * transform.forward : transform.forward;
                wheelForward[i] = Vector3.ProjectOnPlane(forward, hit.normal).normalized;
                wheelRight[i] = Vector3.Cross(hit.normal, wheelForward[i]);
                w.VLong = Vector3.Dot(pointVelocity, wheelForward[i]);
                w.VLat = Vector3.Dot(pointVelocity, wheelRight[i]);

                float along, roadY;
                track.Project(hit.point.x, hit.point.z, out along, out roadOffset[i], out roadY);
                w.Grip = Mathf.Abs(roadOffset[i]) < RoadGripLimit ? 1f : 0.8f;
                ContactPoints[i] = hit.point;
                ContactNormals[i] = hit.normal;
                Body.AddForceAtPosition(hit.normal * w.Load, hit.point);
                SetHub(i, Mathf.Min(compression - Droop, 0.17f));
            }
        }

        void SetHub(int i, float offset)
        {
            Vector3 p = Hubs[i];
            p.y += offset;
            hubs[i].localPosition = Vector3.Lerp(hubs[i].localPosition, p, 0.5f);
        }

        void TyreForces(Vector3 velocity)
        {
            Vector3 up = transform.up;
            for (int i = 0; i < 4; i++)
            {
                WheelState w = Model.Wheels[i];
                if (!w.Grounded) continue;
                Vector3 force = wheelForward[i] * w.ForceLong + wheelRight[i] * w.ForceLat;
                if (IsDeepSnow(i)) force -= Vector3.ProjectOnPlane(velocity, ContactNormals[i]) * 60f; // ploughing through powder
                Body.AddForceAtPosition(force, ContactPoints[i] + up * ForceHeight);
            }

            Body.AddForce(-velocity * (0.55f * velocity.magnitude + (GroundedWheels > 0 ? 8f : 0f)));
            float yawRate = Vector3.Dot(Body.angularVelocity, up);
            if (GroundedWheels > 1) Body.AddTorque(-up * (yawRate * 700f));
        }

        public bool IsDeepSnow(int wheel) { return Mathf.Abs(roadOffset[wheel]) >= RoadGripLimit; }

        void Update()
        {
            for (int i = 0; i < 4; i++)
            {
                wheelTurn[i] = Mathf.Repeat(wheelTurn[i] + Model.Wheels[i].Omega * Mathf.Rad2Deg * Time.deltaTime, 360f);
                float steer = i < 2 ? Model.SteerAngle : 0f;
                hubs[i].localRotation = Quaternion.Euler(0f, steer, 0f) * Quaternion.Euler(wheelTurn[i], 0f, 0f);
            }
            bool lit = BrakeApplied > 0.05f || Model.Drivetrain.Gear < 0;
            brakeLights.SetColor(EmissionId, lit ? Palette.CarRed * 2.2f : Palette.CarRed * 0.35f);
        }

        void OnCollisionEnter(Collision collision)
        {
            float hit = collision.relativeVelocity.magnitude;
            Vector3 normal = collision.GetContact(0).normal;
            float direct = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal));
            if (hit > 2f && direct > 1.5f) Impact?.Invoke(direct);
        }
    }
}
