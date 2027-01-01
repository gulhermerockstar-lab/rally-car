using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    /// <summary>
    /// Interior do carro do jogador: aparece na câmera de dentro e, de perto, através dos vidros, que viram transparentes de verdade.
    /// Move os mostradores do painel e amassa o interior junto com a lataria. Os outros carros seguem com o vidro desenhado pelo shader,
    /// que é mais barato; na qualidade Baixa, correndo, este também. Quem chama é CameraRig.
    /// </summary>
    public class CarInterior : MonoBehaviour
    {
        static readonly int Modo = Shader.PropertyToID("_Modo"), Painel = Shader.PropertyToID("_Painel"), Cor = Shader.PropertyToID("_Cor"), Cabine0 = Shader.PropertyToID("_Cabine0"), Sujeira = Shader.PropertyToID("_Sujeira"),
                            Origem = Shader.PropertyToID("_Origem"), Destino = Shader.PropertyToID("_Destino"), Grava = Shader.PropertyToID("_Grava");
        /// <summary>Distância da câmera em que o vidro vira transparente, e em que volta a ser opaco.</summary>
        const float Near = 15f, Away = 17f;

        CarController car;
        CarEffects effects;
        Renderer body;
        Material paint, glass, trim;
        Material[] closed, open;
        MaterialPropertyBlock windows;
        GameObject driver;
        MeshFilter pilot;
        Mesh original;
        Color color;
        Vector4 cabin;
        bool clear;

        Crumple shape;
        Mesh dented;
        readonly List<Vector4> rest = new List<Vector4>();
        bool struck;

        float revs, speed, shown, next;

        public void Setup(CarController target)
        {
            if (car == target) return;
            car = target;
            effects = GetComponent<CarEffects>();
            body = effects.Body.GetComponent<Renderer>();
            paint = body.sharedMaterial;
            glass = new Material(paint) { name = "Vidro" };
            trim = new Material(paint) { name = "Interior" };
            closed = new[] { paint };
            open = new[] { paint, glass };
            windows = new MaterialPropertyBlock();
            windows.SetFloat(Modo, 1f);
            effects.Cabin.GetComponent<Renderer>().sharedMaterial = trim;
            effects.Steering.GetComponent<Renderer>().sharedMaterial = trim;
            driver = new GameObject("Piloto") { layer = effects.Cabin.gameObject.layer };
            driver.transform.SetParent(effects.Interior.transform, false);
            pilot = driver.AddComponent<MeshFilter>();
            MeshRenderer r = driver.AddComponent<MeshRenderer>();
            r.sharedMaterial = trim;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            car.Crash += OnCrash;
        }

        void OnDestroy()
        {
            if (car != null) car.Crash -= OnCrash;
            if (glass != null) Destroy(glass);
            if (trim != null) Destroy(trim);
            if (dented != null) Destroy(dented);
        }

        /// <param name="inside">Câmera de dentro: sempre com o interior, sem o piloto.</param>
        /// <param name="menu">Garagem e chegada: carro vazio, e com vidro transparente em qualquer qualidade.</param>
        public void Show(bool inside, bool menu, Vector3 eye)
        {
            if (car == null || car.Spec == null || effects.Body.sharedMesh == null) return;
            if (effects.Cabin.sharedMesh != dented || dented == null) { if (effects.Cabin.sharedMesh != original) Dressed(); }
            if (paint.GetColor(Cor) != color || paint.GetVector(Cabine0) != cabin) Match();
            float far = (eye - transform.position).magnitude;
            bool see = inside || (menu || QualitySettings.GetQualityLevel() > 0) && far < (clear ? Away : Near);
            effects.ShowInterior(see);
            if (see != clear)
            {
                clear = see;
                bool panes = see && effects.Body.sharedMesh.subMeshCount > 1;
                body.sharedMaterials = panes ? open : closed;
                body.SetPropertyBlock(panes ? windows : null, 0);
            }
            if (!see) return;
            bool seated = !inside && !menu && !car.Wrecked;
            if (driver.activeSelf != seated) driver.SetActive(seated);
            Vector3 pivot = CarMeshes.WheelPivot(car.Spec);
            if (effects.Steering.transform.localPosition != pivot) effects.Steering.transform.localPosition = pivot;
            Mended();
            Needles();
        }

        /// <summary>Carro trocado ou remontado na garagem.</summary>
        void Dressed()
        {
            original = effects.Cabin.sharedMesh;
            shape = null;
            struck = false;
            if (dented != null) { Destroy(dented); dented = null; }
            CarModels.Set set = CarModels.Of(original);
            pilot.sharedMesh = set != null ? set.Driver : null;
            driver.transform.localPosition = CarMeshes.Eye(car.Spec);
            Match();
            // A carroceria nova pode ter ou não vidros (o bugue não tem).
            if (clear) { clear = false; body.SetPropertyBlock(null, 0); body.sharedMaterials = closed; }
        }

        /// <summary>Vidro e interior copiam cores e medidas da pintura.</summary>
        void Match()
        {
            color = paint.GetColor(Cor);
            cabin = paint.GetVector(Cabine0);
            glass.CopyPropertiesFromMaterial(paint);
            glass.SetFloat(Modo, 2f);
            glass.SetFloat(Origem, (float)BlendMode.One);
            glass.SetFloat(Destino, (float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat(Grava, 0f);
            glass.SetFloat(Sujeira, 0f);
            glass.SetShaderPassEnabled("ShadowCaster", false);
            glass.SetShaderPassEnabled("DepthOnly", false);
            glass.renderQueue = (int)RenderQueue.Transparent - 20; // antes da poeira e da fumaça
            trim.CopyPropertiesFromMaterial(paint);
            trim.SetFloat(Modo, car.Spec.Open ? 4f : 3f);
            trim.SetFloat(Sujeira, 0f);
        }

        void Needles()
        {
            float soft = 1f - Mathf.Exp(-Time.deltaTime * 18f);
            revs = Mathf.Lerp(revs, Mathf.Clamp01(car.DisplayRpm / (car.Drivetrain.RedlineRpm * 1.15f)), soft);
            // Fundo de escala redondo, um pouco acima da máxima do carro.
            speed = Mathf.Lerp(speed, Mathf.Clamp01(car.SpeedKmh / (Mathf.Ceil(car.Spec.TopSpeedKmh / 40f + 0.3f) * 40f)), soft);
            // O número troca oito vezes por segundo: mais que isso não dá para ler.
            if (Time.unscaledTime >= next) { next = Time.unscaledTime + 0.125f; shown = Mathf.Round(car.SpeedKmh); }
            trim.SetVector(Painel, new Vector4(revs, speed, car.Drivetrain.Gear, shown));
        }

        // ------------------------------------------------------------ batidas
        void OnCrash(Vector3 point, Vector3 into, float change)
        {
            float depth = Crumple.DepthOf(change);
            if (depth < 0.006f || original == null || effects.Cabin.sharedMesh == null) return;
            if (shape == null)
            {
                shape = new Crumple(original.vertices, original.normals, car.Spec);
                if (dented == null) { dented = Instantiate(original); dented.MarkDynamic(); }
                rest.Clear();
                foreach (Vector3 p in shape.Rest) rest.Add(new Vector4(p.x, p.y, p.z, 2f));
            }
            if (!shape.Hit(transform.InverseTransformPoint(point), transform.InverseTransformDirection(into), depth)) return;
            // Nada chega perto demais do rosto do piloto.
            Vector3 eye = CarMeshes.Eye(car.Spec);
            for (int i = 0; i < rest.Count; i++)
            {
                Vector3 away = shape.Now[i] - eye;
                float d = away.magnitude, least = Mathf.Min(0.24f, (shape.Rest[i] - eye).magnitude);
                if (d < least && d > 0.001f) shape.Now[i] = eye + away * (least / d);
                Vector4 v = rest[i]; v.w = 2f + shape.Wear[i]; rest[i] = v;
            }
            dented.SetVertices(shape.Now);
            dented.SetNormals(shape.Normals);
            dented.SetUVs(1, rest);
            effects.Cabin.sharedMesh = dented;
            struck = false;
        }

        /// <summary>A lataria voltou ao normal (volta à pista, conserto): o interior volta junto.</summary>
        void Mended()
        {
            if (shape == null) return;
            CarModels.Set set = CarModels.Of(original);
            if (set == null) return;
            // CarEffects amassa a lataria um ou dois quadros depois da batida: só vale como conserto depois disso.
            if (effects.Body.sharedMesh != set.Body) { struck = true; return; }
            if (!struck) return;
            shape = null;
            struck = false;
            effects.Cabin.sharedMesh = original;
        }
    }
}
