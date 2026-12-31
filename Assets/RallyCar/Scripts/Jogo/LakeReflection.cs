using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace RallyCar
{
    /// <summary>
    /// Item 7: reflexo planar do lago. Uma segunda câmera, espelhada na água, desenha em uma textura.
    /// Só liga quando o lago está visível e perto; na qualidade Baixa o lago usa o reflexo do céu.
    /// </summary>
    [RequireComponent(typeof(Camera)), DefaultExecutionOrder(100)] // depois da câmera principal
    public class LakeReflection : MonoBehaviour
    {
        public Camera Source;
        public World Scenery;

        static readonly int ReflexoLago = Shader.PropertyToID("_ReflexoLago");
        const string Keyword = "RALLY_REFLEXO";

        Camera mirror;
        RenderTexture target;
        int height, interval = 1, frame;
        readonly Plane[] planes = new Plane[6];

        void Awake()
        {
            mirror = GetComponent<Camera>();
            mirror.enabled = false;
            // O lago não pode aparecer no próprio reflexo: leria a textura enquanto ela é desenhada.
            mirror.cullingMask = ~(1 << World.WaterLayer);
        }

        /// <param name="lines">Altura da textura em pixels; 0 desliga.</param>
        /// <param name="everyNFrames">1 = todo quadro, 2 = quadro sim, quadro não.</param>
        public void Configure(int lines, int everyNFrames)
        {
            height = lines;
            interval = Mathf.Max(1, everyNFrames);
            Release();
            if (height <= 0) Off();
        }

        void Off()
        {
            if (mirror != null) mirror.enabled = false;
            Shader.DisableKeyword(Keyword);
        }

        void OnDisable() { Off(); Release(); }

        void Release()
        {
            if (target == null) return;
            mirror.targetTexture = null;
            target.Release();
            Destroy(target);
            target = null;
        }

        void LateUpdate()
        {
            if (height <= 0 || Scenery == null || Source == null) return;
            if (Scenery.LakeRenderer == null) { Off(); return; } // o mar usa só o reflexo do céu
            GeometryUtility.CalculateFrustumPlanes(Source, planes);
            Bounds b = Scenery.LakeRenderer.bounds;
            Vector3 eye = Source.transform.position;
            float level = Scenery.Track.LakeLevel;
            bool visible = b.SqrDistance(eye) < 260f * 260f && eye.y > level + 0.1f && GeometryUtility.TestPlanesAABB(planes, b);
            if (!visible) { Off(); return; }

            int width = Mathf.RoundToInt(height * Source.aspect);
            if (target == null || Mathf.Abs(target.width - width) > 8)
            {
                Release();
                target = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR);
                target.name = "Reflexo do lago";
                target.wrapMode = TextureWrapMode.Clamp;
                target.Create();
                mirror.targetTexture = target;
                Shader.SetGlobalTexture(ReflexoLago, target);
                frame = 0;
            }
            Shader.EnableKeyword(Keyword);
            mirror.enabled = frame++ % interval == 0;
            if (!mirror.enabled) return;

            // Espelho no plano y = nível da água. O X invertido na projeção mantém o sentido das faces.
            Matrix4x4 flip = Matrix4x4.identity;
            flip.m11 = -1f;
            flip.m13 = 2f * level;
            mirror.transform.position = new Vector3(eye.x, 2f * level - eye.y, eye.z);
            mirror.farClipPlane = Source.farClipPlane;
            mirror.nearClipPlane = Source.nearClipPlane;
            mirror.fieldOfView = Source.fieldOfView;
            Matrix4x4 view = Source.worldToCameraMatrix * flip;
            mirror.worldToCameraMatrix = view;
            Matrix4x4 projection = Source.projectionMatrix;
            projection.m00 = -projection.m00;
            projection.m02 = -projection.m02;
            mirror.projectionMatrix = projection;
            // Corta o que está debaixo da água, para o fundo do lago não tampar o reflexo.
            Vector3 normal = view.MultiplyVector(Vector3.up).normalized;
            Vector3 point = view.MultiplyPoint(new Vector3(eye.x, level - 0.05f, eye.z));
            mirror.projectionMatrix = mirror.CalculateObliqueMatrix(new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal)));
        }
    }
}
