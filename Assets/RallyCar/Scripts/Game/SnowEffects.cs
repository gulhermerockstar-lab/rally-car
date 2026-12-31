using UnityEngine;

namespace RallyCar
{
    /// <summary>Snow thrown by the wheels, tyre tracks and falling snow.</summary>
    public class SnowEffects : MonoBehaviour
    {
        const int MaxSegments = 1400;
        const float TrackWidth = 0.13f;

        CarController car;
        Transform view;
        ParticleSystem spray, snowfall;
        readonly float[] sprayDebt = new float[4];

        Mesh tracks;
        readonly Vector3[] vertices = new Vector3[MaxSegments * 4];
        readonly Color[] colors = new Color[MaxSegments * 4];
        readonly Vector3[] lastLeft = new Vector3[4];
        readonly Vector3[] lastRight = new Vector3[4];
        readonly Vector3[] lastPoint = new Vector3[4];
        readonly float[] lastAlpha = new float[4];
        readonly bool[] drawing = new bool[4];
        int nextSegment;
        bool tracksDirty;

        public void Setup(CarController target, Transform cameraTransform)
        {
            car = target;
            view = cameraTransform;
            spray = CreateSystem("Snow Spray", 900);
            ConfigureSpray();
            snowfall = CreateSystem("Snowfall", 1500);
            ConfigureSnowfall();
            CreateTracks();
        }

        ParticleSystem CreateSystem(string label, int max)
        {
            GameObject go = new GameObject(label);
            go.transform.SetParent(transform, false);
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = WorldBuilder.SoftMaterial(0f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return system;
        }

        void ConfigureSpray()
        {
            ParticleSystem.MainModule main = spray.main;
            main.gravityModifier = 0.55f;
            ParticleSystem.EmissionModule emission = spray.emission;
            emission.enabled = false; // emitted by hand, per wheel
            ParticleSystem.ShapeModule shape = spray.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule size = spray.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.35f, 1f, 1f));
            ParticleSystem.ColorOverLifetimeModule color = spray.colorOverLifetime;
            color.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
        }

        void ConfigureSnowfall()
        {
            ParticleSystem.MainModule main = snowfall.main;
            main.startLifetime = 6f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.10f);
            main.startColor = Palette.WithAlpha(Palette.CarWhite, 0.85f);
            ParticleSystem.EmissionModule emission = snowfall.emission;
            emission.rateOverTime = 230f;
            ParticleSystem.ShapeModule shape = snowfall.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(60f, 14f, 60f);
            ParticleSystem.VelocityOverLifetimeModule drift = snowfall.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = new ParticleSystem.MinMaxCurve(-1.4f, 0.4f);
            drift.y = new ParticleSystem.MinMaxCurve(-2.6f, -1.5f);
            drift.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
        }

        void CreateTracks()
        {
            tracks = new Mesh { name = "Tyre Tracks" };
            tracks.MarkDynamic();
            Vector2[] uv = new Vector2[MaxSegments * 4];
            int[] triangles = new int[MaxSegments * 6];
            for (int i = 0; i < MaxSegments; i++)
            {
                int v = i * 4, t = i * 6;
                uv[v] = new Vector2(0f, 0f); uv[v + 1] = new Vector2(1f, 0f);
                uv[v + 2] = new Vector2(1f, 1f); uv[v + 3] = new Vector2(0f, 1f);
                triangles[t] = v; triangles[t + 1] = v + 3; triangles[t + 2] = v + 2;
                triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 1;
            }
            tracks.vertices = vertices;
            tracks.colors = colors;
            tracks.uv = uv;
            tracks.triangles = triangles;
            tracks.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f);
            GameObject go = WorldBuilder.MeshObject("Tyre Tracks", tracks, WorldBuilder.SoftMaterial(1f), transform);
            MeshRenderer r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Clear()
        {
            for (int i = 0; i < vertices.Length; i++) { vertices[i] = Vector3.zero; colors[i] = Color.clear; }
            for (int i = 0; i < 4; i++) drawing[i] = false;
            tracksDirty = true;
            spray.Clear();
        }

        void LateUpdate()
        {
            if (car == null || Time.timeScale == 0f) return;
            // Lead the camera so the driver moves into the falling snow.
            snowfall.transform.position = view.position + car.Velocity * 1.2f + Vector3.up * 6f;
            for (int i = 0; i < 4; i++)
            {
                EmitSpray(i);
                DrawTrack(i);
            }
            if (!tracksDirty) return;
            tracks.vertices = vertices;
            tracks.colors = colors;
            tracksDirty = false;
        }

        void EmitSpray(int i)
        {
            WheelState w = car.Model.Wheels[i];
            if (!w.Grounded) return;
            float speed = car.Velocity.magnitude;
            float amount = Mathf.Clamp01((w.SlideSpeed - 1f) / 9f) + Mathf.Clamp01(speed / 45f) * 0.25f;
            if (car.IsDeepSnow(i)) amount += Mathf.Clamp01(speed / 15f) * 0.7f;
            sprayDebt[i] = Mathf.Min(sprayDebt[i] + amount * 75f * Time.deltaTime, 8f);

            while (sprayDebt[i] >= 1f)
            {
                sprayDebt[i] -= 1f;
                Vector3 back = -car.transform.forward * Mathf.Clamp(w.Omega * VehicleModel.WheelRadius - car.ForwardSpeed, -3f, 9f) * 0.35f;
                ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
                p.position = car.ContactPoints[i] + Random.insideUnitSphere * 0.12f + Vector3.up * 0.08f;
                p.velocity = car.Velocity * 0.45f + back + Vector3.up * Random.Range(0.8f, 2.6f) + Random.insideUnitSphere * 1.1f;
                p.startLifetime = Random.Range(0.45f, 1.1f);
                p.startSize = Random.Range(0.35f, 1.1f) * (0.7f + 0.5f * amount);
                p.startColor = Palette.WithAlpha(Palette.Snow, Mathf.Clamp01(0.25f + amount * 0.45f));
                spray.Emit(p, 1);
            }
        }

        void DrawTrack(int i)
        {
            WheelState w = car.Model.Wheels[i];
            if (!w.Grounded || car.Velocity.sqrMagnitude < 0.5f)
            {
                drawing[i] = false;
                return;
            }

            float alpha = Mathf.Clamp01(0.18f + (w.SlideSpeed - 1.5f) / 9f) * 0.75f;
            Vector3 point = car.ContactPoints[i] + car.ContactNormals[i] * 0.025f;
            Vector3 step = point - lastPoint[i];
            if (drawing[i] && step.sqrMagnitude < 0.35f * 0.35f) return;
            if (step.sqrMagnitude > 25f) drawing[i] = false; // teleported

            Vector3 direction = drawing[i] ? step : car.Velocity;
            Vector3 side = Vector3.Cross(car.ContactNormals[i], direction).normalized * TrackWidth;
            Vector3 left = point - side, right = point + side;
            if (drawing[i])
            {
                int v = nextSegment * 4;
                vertices[v] = lastLeft[i]; vertices[v + 1] = lastRight[i];
                vertices[v + 2] = right; vertices[v + 3] = left;
                colors[v] = colors[v + 1] = Palette.WithAlpha(Palette.RoadRut * 0.8f, lastAlpha[i]);
                colors[v + 2] = colors[v + 3] = Palette.WithAlpha(Palette.RoadRut * 0.8f, alpha);
                nextSegment = (nextSegment + 1) % MaxSegments;
                tracksDirty = true;
            }
            lastLeft[i] = left;
            lastRight[i] = right;
            lastPoint[i] = point;
            lastAlpha[i] = alpha;
            drawing[i] = true;
        }
    }
}
