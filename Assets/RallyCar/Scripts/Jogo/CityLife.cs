using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    /// <summary>
    /// O que se mexe no cenário: semáforos que abrem e fecham, água que jorra do hidrante quebrado, revoada de pássaros, folhas no vento
    /// e fumaça das chaminés. Só existe em volta da câmera e não aloca memória depois de montado.
    /// </summary>
    [DefaultExecutionOrder(40)] // antes do cenário
    public class CityLife : MonoBehaviour
    {
        static readonly int Noite = Shader.PropertyToID("_Noite");

        World world;
        Material dust;
        float check, clock;
        bool simple;

        /// <param name="flake">Material das partículas: o mesmo dos flocos e da chuva.</param>
        public void Setup(World scenery, List<Breakable> weak, Material flake)
        {
            world = scenery;
            dust = flake;
            PlanSignals(weak);
            if (dust != null) { PlanWater(weak); PlanSmoke(); }
            PlanFlock();
            PlanLeaves();
        }

        /// <summary>No nível baixo: menos semáforos acesos de uma vez, sem folhas nem fumaça.</summary>
        public void SetQuality(QualityTier tier) { simple = tier == QualityTier.Low; check = 0f; }

        void OnDestroy() { foreach (Object o in made) if (o != null) Destroy(o); }

        readonly List<Object> made = new List<Object>();
        Mesh Keep(Mesh m) { made.Add(m); return m; }

        void LateUpdate()
        {
            if (world == null || world.Eye == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return; // pausado
            Vector3 eye = world.Eye.transform.position;
            // Com trânsito, o relógio é o dele: os carros obedecem à luz que se vê.
            Traffic traffic = world.Traffic;
            if (traffic != null && traffic.Cars.Count > 0) clock = traffic.Clock; else clock += dt;
            if ((check -= dt) <= 0f) { check = 0.4f; PickSignals(eye); PickWater(eye); PickChimneys(eye); }
            Signals();
            Water(dt);
            Smoke(dt);
            bool day = Shader.GetGlobalVector(Noite).x < 0.35f, dry = Weather.Rain < 0.05f;
            Fly(eye, day && dry, dt);
            Blow(eye, dry, dt);
        }

        Renderer Holder(string label, Mesh mesh, out Transform place)
        {
            GameObject o = new GameObject(label);
            o.transform.SetParent(transform, false);
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = world.City;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            place = o.transform;
            return r;
        }

        // ------------------------------------------------------------ semáforos
        const int Shown = 24;
        struct Mast { public Vector3 Foot; public Quaternion Turn; public float Delay; public int Axis; public Breakable Pole; }
        Mast[] masts = new Mast[0];
        readonly Mesh[] bulbs = new Mesh[3];
        readonly Renderer[] lit = new Renderer[Shown];
        readonly MeshFilter[] filters = new MeshFilter[Shown];
        readonly Transform[] spots = new Transform[Shown];
        readonly int[] chosen = new int[Shown], colors = new int[Shown];
        readonly float[] ranks = new float[Shown];
        int showing;

        void PlanSignals(List<Breakable> weak)
        {
            if (world.Tiles.Roads == null) return;
            List<Mast> all = new List<Mast>();
            foreach (TrafficNet.Node n in world.Tiles.Roads.Nodes)
            {
                if (!n.Light) continue;
                foreach (TrafficNet.Lane l in n.In)
                {
                    Vector3 foot;
                    float yaw;
                    Props.Mast(l, out foot, out yaw);
                    Mast m = new Mast { Turn = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f), Delay = n.Delay, Axis = l.Axis };
                    foreach (Breakable b in weak)
                        if (b.From == Breakable.Source.Item && b.Item.Kind == Props.Kind.Semaphore && Mathf.Abs(b.Position.x - foot.x) + Mathf.Abs(b.Position.z - foot.z) < 0.05f) { m.Pole = b; break; }
                    if (m.Pole == null) continue; // o lugar estava ocupado e o poste não foi posto
                    m.Foot = m.Pole.Position;
                    all.Add(m);
                }
            }
            masts = all.ToArray();
            if (masts.Length == 0) return;
            for (int k = 0; k < 3; k++) bulbs[k] = Keep(Props.Bulbs(k).ToMesh("Luz do semáforo"));
            for (int i = 0; i < Shown; i++)
            {
                lit[i] = Holder("Luz do semáforo", bulbs[0], out spots[i]);
                filters[i] = lit[i].GetComponent<MeshFilter>();
                lit[i].enabled = false;
            }
        }

        /// <summary>Os semáforos mais próximos da câmera, por inserção em uma lista pequena.</summary>
        void PickSignals(Vector3 eye)
        {
            if (masts.Length == 0) return;
            int most = simple ? 12 : Shown;
            showing = 0;
            for (int i = 0; i < masts.Length; i++)
            {
                float dx = masts[i].Foot.x - eye.x, dz = masts[i].Foot.z - eye.z, d = dx * dx + dz * dz;
                if (d > 250f * 250f || showing == most && d >= ranks[most - 1]) continue;
                int at = showing < most ? showing++ : most - 1;
                while (at > 0 && ranks[at - 1] > d) { ranks[at] = ranks[at - 1]; chosen[at] = chosen[at - 1]; at--; }
                ranks[at] = d;
                chosen[at] = i;
            }
            for (int i = 0; i < Shown; i++)
            {
                if (i < showing) spots[i].SetPositionAndRotation(masts[chosen[i]].Foot, masts[chosen[i]].Turn);
                colors[i] = -1;
            }
        }

        void Signals()
        {
            if (masts.Length == 0) return;
            for (int i = 0; i < Shown; i++)
            {
                bool on = i < showing && !masts[chosen[i]].Pole.Broken;
                if (lit[i].enabled != on) lit[i].enabled = on;
                if (!on) continue;
                int c = (int)TrafficNet.SignalAt(masts[chosen[i]].Delay, masts[chosen[i]].Axis, clock);
                if (c == colors[i]) continue;
                colors[i] = c;
                filters[i].sharedMesh = bulbs[c];
            }
        }

        // ------------------------------------------------------------ hidrante quebrado
        const float Gush = 40f;
        readonly List<Breakable> hydrants = new List<Breakable>();
        readonly Breakable[] burst = new Breakable[2];
        ParticleSystem spray;
        float drops;

        void PlanWater(List<Breakable> weak)
        {
            foreach (Breakable b in weak) if (b.From == Breakable.Source.Item && b.Item.Kind == Props.Kind.Hydrant) hydrants.Add(b);
            if (hydrants.Count > 0) spray = Particles("Jato do hidrante", 360, 1.15f);
        }

        void PickWater(Vector3 eye)
        {
            burst[0] = burst[1] = null;
            int n = 0;
            for (int i = 0; i < hydrants.Count && n < burst.Length; i++)
                if (hydrants[i].Broken && Time.time - hydrants[i].Time < Gush && (hydrants[i].Position - eye).sqrMagnitude < 150f * 150f) burst[n++] = hydrants[i];
        }

        void Water(float dt)
        {
            if (burst[0] == null) return;
            drops = Mathf.Min(drops + dt * (simple ? 50f : 110f), 8f);
            for (; drops >= 1f; drops--)
                for (int i = 0; i < burst.Length; i++)
                {
                    if (burst[i] == null) continue;
                    // A pressão cai no fim.
                    float force = Mathf.Clamp01((Gush - (Time.time - burst[i].Time)) / 8f);
                    puff.position = burst[i].Position + Vector3.up * 0.15f;
                    puff.velocity = new Vector3(Random.Range(-0.9f, 0.9f), Random.Range(7.5f, 10.5f) * (0.25f + 0.75f * force), Random.Range(-0.9f, 0.9f));
                    puff.startSize = Random.Range(0.16f, 0.42f);
                    puff.startLifetime = 0.35f + 1.35f * force;
                    puff.startColor = new Color(0.86f, 0.91f, 0.96f, 0.42f);
                    spray.Emit(puff, 1);
                }
        }

        // ------------------------------------------------------------ chaminés
        readonly List<Vector3> chimneys = new List<Vector3>();
        readonly Vector3[] smoking = new Vector3[3];
        ParticleSystem smoke;
        int fires;
        float wisp;

        void PlanSmoke()
        {
            foreach (WorldTiles.Tile t in world.Tiles.Tiles)
                foreach (WorldTiles.Building b in t.Buildings)
                    if (b.House && Noise.Hash((int)b.Center.x, (int)b.Center.z + 41) < 0.6f) chimneys.Add(WorldTiles.Chimney(b));
            if (chimneys.Count == 0) return;
            smoke = Particles("Fumaça das chaminés", 120, -0.018f);
            ParticleSystem.SizeOverLifetimeModule size = smoke.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.3f, 1f, 1f));
            ParticleSystem.ColorOverLifetimeModule color = smoke.colorOverLifetime;
            color.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            color.color = g;
        }

        void PickChimneys(Vector3 eye)
        {
            fires = 0;
            if (simple || smoke == null) return;
            for (int i = 0; i < chimneys.Count; i++)
            {
                float d = (chimneys[i] - eye).sqrMagnitude;
                if (d > 220f * 220f) continue;
                if (fires < smoking.Length) { smoking[fires++] = chimneys[i]; continue; }
                // Troca a mais distante das escolhidas.
                int far = 0;
                for (int k = 1; k < fires; k++) if ((smoking[k] - eye).sqrMagnitude > (smoking[far] - eye).sqrMagnitude) far = k;
                if (d < (smoking[far] - eye).sqrMagnitude) smoking[far] = chimneys[i];
            }
        }

        void Smoke(float dt)
        {
            if (fires == 0 || (wisp += dt) < 0.22f) return;
            wisp = 0f;
            for (int i = 0; i < fires; i++)
            {
                puff.position = smoking[i];
                puff.velocity = new Vector3(0.9f + Random.Range(-0.15f, 0.15f), Random.Range(0.9f, 1.3f), 0.35f + Random.Range(-0.15f, 0.15f));
                puff.startSize = Random.Range(1.5f, 2.3f);
                puff.startLifetime = Random.Range(5f, 7f);
                puff.startColor = new Color(0.62f, 0.62f, 0.64f, 0.20f);
                smoke.Emit(puff, 1);
            }
        }

        ParticleSystem.EmitParams puff;

        ParticleSystem Particles(string label, int max, float gravity)
        {
            GameObject o = new GameObject(label);
            o.transform.SetParent(transform, false);
            ParticleSystem p = o.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = p.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            ParticleSystem.EmissionModule emission = p.emission;
            emission.enabled = false; // emitidas à mão
            ParticleSystem.ShapeModule shape = p.shape;
            shape.enabled = false;
            ParticleSystemRenderer r = o.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = dust;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            p.Play();
            return p;
        }

        // ------------------------------------------------------------ pássaros
        const int Birds = 16;
        readonly Vector3[] wings = new Vector3[Birds * 12];
        Mesh flock;
        Renderer flying;
        Vector3 nest;
        float around, height;
        bool settled;

        void PlanFlock()
        {
            // Cada pássaro: corpo e duas asas, de dois lados.
            Color[] paint = new Color[wings.Length];
            for (int i = 0; i < paint.Length; i++) paint[i] = i % 12 < 4 ? new Color(0.13f, 0.13f, 0.14f, 1f) : new Color(0.20f, 0.20f, 0.22f, 1f);
            flock = Sheets("Pássaros", wings, paint);
            Transform t;
            flying = Holder("Pássaros", flock, out t);
            flying.enabled = false;
        }

        /// <summary>Malha que muda a cada quadro, feita de retângulos vistos dos dois lados.</summary>
        Mesh Sheets(string label, Vector3[] points, Color[] paint)
        {
            int[] triangles = new int[points.Length * 3];
            Vector3[] normals = new Vector3[points.Length];
            Vector2[] uv = new Vector2[points.Length];
            for (int v = 0, n = 0; v < points.Length; v += 4)
            {
                for (int k = 0; k < 4; k++) { normals[v + k] = Vector3.up; uv[v + k] = new Vector2(-1f, -1f); }
                triangles[n++] = v; triangles[n++] = v + 1; triangles[n++] = v + 2; triangles[n++] = v; triangles[n++] = v + 2; triangles[n++] = v + 3;
                triangles[n++] = v + 2; triangles[n++] = v + 1; triangles[n++] = v; triangles[n++] = v + 3; triangles[n++] = v + 2; triangles[n++] = v;
            }
            Mesh m = Keep(new Mesh { name = label });
            m.MarkDynamic();
            m.vertices = points;
            m.normals = normals;
            m.uv = uv;
            m.colors = paint;
            m.triangles = triangles;
            return m;
        }

        void Fly(Vector3 eye, bool on, float dt)
        {
            Vector3 gap = nest - eye;
            gap.y = 0f;
            if (!settled || gap.sqrMagnitude > 420f * 420f)
            {
                // Bando novo, à frente da câmera e longe o bastante para não aparecer do nada.
                Vector3 f = world.Eye.transform.forward;
                f.y = 0f;
                f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
                nest = eye + f * (settled ? 330f : 130f) + new Vector3(f.z, 0f, -f.x) * Random.Range(-90f, 90f);
                height = world.Track.CityDistance(nest.x, nest.z) < 40f ? 62f : 30f;
                nest.y = world.Tiles.GroundHeight(nest.x, nest.z);
                settled = true;
            }
            if (flying.enabled != on) flying.enabled = on;
            if (!on) return;
            around += dt * 0.19f;
            Vector3 low = Vector3.one * 1e6f, high = low * -1f;
            for (int i = 0; i < Birds; i++)
            {
                // Voltas largas e tortas; cada um com o seu atraso, distância e batida de asa.
                float a = around - Noise.Hash(i, 601) * 0.30f, r = 52f + 16f * Mathf.Sin(a * 0.63f) + (Noise.Hash(i, 602) - 0.5f) * 13f;
                Vector3 p = new Vector3(nest.x + Mathf.Sin(a) * r, nest.y + height + 5f * Mathf.Sin(a * 1.7f) + (Noise.Hash(i, 603) - 0.5f) * 7f, nest.z + Mathf.Cos(a) * r * 0.8f);
                Vector3 f = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a) * 0.8f).normalized, s = new Vector3(f.z, -0.28f, -f.x);
                // Bate um pouco e plana um pouco.
                float beat = Mathf.Sin(around * 62f + i * 2.1f) * Mathf.Clamp01(0.35f + 1.2f * Mathf.Sin(around * 5f + i * 1.3f)), span = 0.62f + 0.12f * Noise.Hash(i, 604);
                int v = i * 12;
                wings[v] = p - f * 0.32f; wings[v + 1] = p - s * 0.07f; wings[v + 2] = p + f * 0.30f; wings[v + 3] = p + s * 0.07f;
                for (int k = 0; k < 2; k++)
                {
                    Vector3 o = s * (k == 0 ? -span : span);
                    int w = v + 4 + k * 4;
                    wings[w] = p - f * 0.12f;
                    wings[w + 1] = p + o + Vector3.up * (0.42f * beat) - f * 0.19f;
                    wings[w + 2] = p + o * 0.5f + Vector3.up * (0.16f * beat) + f * 0.10f;
                    wings[w + 3] = p + f * 0.14f;
                }
                low = Vector3.Min(low, p);
                high = Vector3.Max(high, p);
            }
            flock.vertices = wings;
            flock.bounds = new Bounds((low + high) * 0.5f, high - low + Vector3.one * 2f);
        }

        // ------------------------------------------------------------ folhas no vento
        const int Loose = 70;
        readonly Vector3[] blades = new Vector3[Loose * 4];
        readonly Color[] tints = new Color[Loose * 4];
        readonly Vector3[] seats = new Vector3[Loose];
        static readonly Vector3 Room = new Vector3(44f, 9f, 44f);
        Mesh litter;
        Renderer blowing;
        int region = -1;
        float density, wind;

        void PlanLeaves()
        {
            for (int i = 0; i < Loose; i++) seats[i] = new Vector3(Noise.Hash(i, 611) * Room.x, Noise.Hash(i, 612) * Room.y, Noise.Hash(i, 613) * Room.z);
            litter = Sheets("Folhas ao vento", blades, tints);
            Transform t;
            blowing = Holder("Folhas ao vento", litter, out t);
            blowing.enabled = false;
        }

        void Blow(Vector3 eye, bool dry, float dt)
        {
            int here = world.Tiles.RegionAt(eye.x, eye.z);
            if (here != region)
            {
                // Cor e quantidade da região: outono cheio de folhas, deserto e neve sem nenhuma.
                region = here;
                MapInfo m = world.Tiles.Flora[here];
                density = m.Snow > 0.5f || m.Theme == Theme.Canyon || m.Theme == Theme.Neon ? 0f : m.Theme == Theme.Autumn ? 1f : m.Theme == Theme.Coast ? 0.15f : 0.4f;
                for (int i = 0; i < tints.Length; i++)
                {
                    float h = Noise.Hash(i / 4, 614);
                    tints[i] = m.Theme == Theme.Autumn ? Color.Lerp(new Color(0.62f, 0.20f, 0.05f, 1f), new Color(0.78f, 0.50f, 0.10f, 1f), h) : Color.Lerp(new Color(0.30f, 0.36f, 0.12f, 1f), new Color(0.55f, 0.43f, 0.18f, 1f), h);
                }
                litter.colors = tints;
            }
            bool on = dry && !simple && density > 0f;
            if (blowing.enabled != on) blowing.enabled = on;
            if (!on) return;
            wind += dt * (1.3f + 1.1f * Mathf.Sin(Time.time * 0.37f) * Mathf.Sin(Time.time * 0.23f));
            float fall = Time.time * 0.55f;
            // A caixa vai um pouco à frente da câmera; quem sai de um lado volta pelo outro.
            Vector3 f = world.Eye.transform.forward, mid = new Vector3(eye.x + f.x * 14f, eye.y + 1.5f, eye.z + f.z * 14f);
            for (int i = 0; i < Loose; i++)
            {
                int v = i * 4;
                float t = Time.time * (1.4f + Noise.Hash(i, 615)) + i;
                Vector3 p = new Vector3(Wrap(seats[i].x + wind * 1.5f + 0.5f * Mathf.Sin(t), mid.x, Room.x), Wrap(seats[i].y - fall * (0.7f + 0.6f * Noise.Hash(i, 616)) + 0.2f * Mathf.Sin(t * 1.3f), mid.y, Room.y), Wrap(seats[i].z + wind * 0.7f + 0.5f * Mathf.Cos(t * 0.8f), mid.z, Room.z));
                // Perto da borda da caixa e da lente a folha encolhe, para não surgir do nada.
                float edge = Mathf.Min(Room.x * 0.5f - Mathf.Abs(p.x - mid.x), Mathf.Min(Room.z * 0.5f - Mathf.Abs(p.z - mid.z), (Room.y * 0.5f - Mathf.Abs(p.y - mid.y)) * 3f));
                float size = i >= Loose * density ? 0f : 0.055f * Mathf.Clamp01(edge / 4f) * Mathf.Clamp01((p - eye).magnitude - 1.2f);
                Vector3 a = new Vector3(Mathf.Cos(t), 0.6f * Mathf.Sin(t * 1.7f), Mathf.Sin(t)) * size, b = new Vector3(-Mathf.Sin(t) * 0.7f, 0.6f * Mathf.Cos(t * 1.3f), Mathf.Cos(t) * 0.7f) * (size * 0.62f);
                blades[v] = p - a; blades[v + 1] = p + b; blades[v + 2] = p + a; blades[v + 3] = p - b;
            }
            litter.vertices = blades;
            litter.bounds = new Bounds(mid, Room);
        }

        /// <summary>Repete uma posição de tamanho em tamanho, na cópia mais próxima do centro.</summary>
        static float Wrap(float x, float center, float size) { return center + Mathf.Repeat(x - center + size * 0.5f, size) - size * 0.5f; }
    }
}
