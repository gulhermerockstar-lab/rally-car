using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace RallyCar
{
    /// <summary>
    /// Passes do modo Photorealistic Extreme: luz volumétrica, nuvens, luz rebatida, a memória do quadro anterior que alimenta os
    /// reflexos em tela e o borrão de movimento por objeto. Só existe nos renderizadores desse modo e só roda na câmera principal.
    /// </summary>
    public class ExtremeRendererFeature : ScriptableRendererFeature
    {
        public Shader Effects;
        public Texture3D Noise;

        // ------------------------------------------------------------ ajustes que o jogo manda a cada quadro
        /// <summary>x = poeira no ar, y = quanto rareia com a altura, z = luz rebatida, w = altura do chão.</summary>
        public static Vector4 Air = new Vector4(0.0012f, 0.05f, 1f, 0f);
        /// <summary>x = cobertura, y = peso, z = quanto andaram, w = ligadas.</summary>
        public static Vector4 Clouds = new Vector4(0.5f, 0f, 0f, 1f);
        /// <summary>Quanto tempo o obturador fica aberto, em segundos; 0 desliga o borrão.</summary>
        public static float Shutter = 1f / 110f;
        /// <summary>Carros com movimento próprio; o primeiro é o do jogador.</summary>
        public static readonly List<Transform> Movers = new List<Transform>();

        static readonly int TelaAntes = Shader.PropertyToID("_TelaAntes"), VPAntes = Shader.PropertyToID("_VPAntes"), TelaCam = Shader.PropertyToID("_TelaCam"),
                            Ruido3D = Shader.PropertyToID("_Ruido3D"), ArAntes = Shader.PropertyToID("_ArAntes"), Veloz = Shader.PropertyToID("_Veloz"),
                            ArId = Shader.PropertyToID("_Ar"), NuvensId = Shader.PropertyToID("_Nuvens"), Quadro = Shader.PropertyToID("_Quadro"),
                            CarroVolta = Shader.PropertyToID("_CarroVolta"), CarroCaixa = Shader.PropertyToID("_CarroCaixa"), Carros = Shader.PropertyToID("_Carros");
        const int MostCars = 6;

        /// <summary>O que passa de um quadro para o outro.</summary>
        sealed class Memory
        {
            public RTHandle Picture, AirA, AirB;
            public Matrix4x4 Before = Matrix4x4.identity;
            public Vector3 Eye;
            public int Frame;
            public bool Ready, AirReady, Flip;
            public readonly Matrix4x4[] Was = new Matrix4x4[MostCars], Back = new Matrix4x4[MostCars], Box = new Matrix4x4[MostCars];
            public readonly Transform[] Who = new Transform[MostCars];

            public void Release()
            {
                if (Picture != null) Picture.Release();
                if (AirA != null) AirA.Release();
                if (AirB != null) AirB.Release();
                Picture = AirA = AirB = null;
                Ready = AirReady = false;
            }
        }

        Material material;
        readonly Memory memory = new Memory();
        AirPass air;
        KeepPass keep;
        BlurPass blur;

        public override void Create()
        {
            if (Effects == null) return;
            if (material == null) material = CoreUtils.CreateEngineMaterial(Effects);
            if (Noise != null) material.SetTexture(Ruido3D, Noise);
            air = new AirPass(material, memory) { renderPassEvent = RenderPassEvent.AfterRenderingSkybox };
            keep = new KeepPass(material, memory) { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
            blur = new BlurPass(material) { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        }

        protected override void Dispose(bool disposing)
        {
            memory.Release();
            CoreUtils.Destroy(material);
            material = null;
            Shader.SetGlobalVector(TelaCam, Vector4.zero);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            Camera camera = renderingData.cameraData.camera;
            if (material == null || air == null || camera.cameraType != CameraType.Game || !camera.CompareTag("MainCamera")) return;
            Prepare(camera);
            air.ConfigureInput(ScriptableRenderPassInput.Depth);
            renderer.EnqueuePass(air);
            renderer.EnqueuePass(keep);
            if (Shutter > 0f && Time.timeScale > 0f && memory.Ready) renderer.EnqueuePass(blur);
        }

        void Prepare(Camera camera)
        {
            Vector3 eye = camera.transform.position;
            // Corte de câmera ou carro recolocado: o quadro anterior não serve para nada.
            if ((eye - memory.Eye).sqrMagnitude > 400f) memory.Ready = memory.AirReady = false;
            Matrix4x4 now = GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) * camera.worldToCameraMatrix;
            Shader.SetGlobalMatrix(VPAntes, memory.Ready ? memory.Before : now);
            Shader.SetGlobalVector(TelaCam, new Vector4(eye.x, eye.y, eye.z, memory.Ready && memory.Picture != null ? 1f : 0f));
            if (memory.Picture != null) Shader.SetGlobalTexture(TelaAntes, memory.Picture);
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            memory.Frame = (memory.Frame + 1) & 63;
            material.SetVector(ArId, Air);
            material.SetVector(NuvensId, Clouds);
            // O borrão vale o mesmo tempo de obturador em qualquer ritmo de quadros.
            material.SetVector(Quadro, new Vector4(memory.Frame, memory.AirReady ? 1f : 0f, Mathf.Min(1f, Shutter / dt), camera.pixelHeight / (float)camera.pixelWidth));

            int n = 0;
            for (int i = 0; i < Movers.Count && n < MostCars; i++)
            {
                Transform t = Movers[i];
                if (t == null || !t.gameObject.activeInHierarchy || (t.position - eye).sqrMagnitude > 90f * 90f) continue;
                Matrix4x4 here = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
                Matrix4x4 was = memory.Who[n] == t ? memory.Was[n] : here;
                memory.Who[n] = t;
                memory.Was[n] = here;
                memory.Back[n] = was * here.inverse;
                memory.Box[n] = Matrix4x4.Scale(new Vector3(1f / 1.25f, 1f / 0.90f, 1f / 2.75f)) * Matrix4x4.Translate(new Vector3(0f, -0.98f, 0f)) * here.inverse;
                n++;
            }
            for (int i = n; i < MostCars; i++) memory.Who[i] = null;
            material.SetInt(Carros, n);
            material.SetMatrixArray(CarroVolta, memory.Back);
            material.SetMatrixArray(CarroCaixa, memory.Box);

            memory.Before = now;
            memory.Eye = eye;
        }

        static TextureDesc Like(RenderGraph graph, TextureHandle color, string name)
        {
            TextureDesc d = graph.GetTextureDesc(color);
            d.name = name;
            d.msaaSamples = MSAASamples.None;
            d.bindTextureMS = false;
            d.depthBufferBits = DepthBits.None;
            d.clearBuffer = false;
            d.filterMode = FilterMode.Bilinear;
            d.wrapMode = TextureWrapMode.Clamp;
            return d;
        }

        static RenderTextureDescriptor Plain(int width, int height, GraphicsFormat format)
        {
            RenderTextureDescriptor d = new RenderTextureDescriptor(width, height, format, 0);
            d.msaaSamples = 1;
            d.useMipMap = false;
            return d;
        }

        sealed class Draw
        {
            public TextureHandle Source, Extra;
            public Material Material;
            public int Pass, ExtraId;
        }

        static void Paint(Draw data, RasterGraphContext context)
        {
            if (data.ExtraId != 0) data.Material.SetTexture(data.ExtraId, data.Extra);
            Blitter.BlitTexture(context.cmd, data.Source, new Vector4(1f, 1f, 0f, 0f), data.Material, data.Pass);
        }

        static void Add(RenderGraph graph, string name, Material material, int pass, TextureHandle source, TextureHandle target, TextureHandle depth, TextureHandle shadows, int extraId, TextureHandle extra)
        {
            using (IRasterRenderGraphBuilder b = graph.AddRasterRenderPass(name, out Draw data))
            {
                data.Source = source;
                data.Extra = extra;
                data.ExtraId = extraId;
                data.Material = material;
                data.Pass = pass;
                b.UseTexture(source);
                if (depth.IsValid()) b.UseTexture(depth);
                if (shadows.IsValid()) b.UseTexture(shadows);
                if (extraId != 0) b.UseTexture(extra);
                b.SetRenderAttachment(target, 0);
                b.SetRenderFunc((Draw d, RasterGraphContext c) => Paint(d, c));
            }
        }

        // ------------------------------------------------------------ ar, nuvens e luz rebatida
        sealed class AirPass : ScriptableRenderPass
        {
            readonly Material material;
            readonly Memory memory;

            public AirPass(Material m, Memory keep) { material = m; memory = keep; requiresIntermediateTexture = true; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                UniversalResourceData r = frame.Get<UniversalResourceData>();
                if (r.isActiveTargetBackBuffer || !r.cameraDepthTexture.IsValid()) return;
                TextureDesc d = Like(graph, r.activeColorTexture, "_ExtremoAr");
                d.width = Mathf.Max(1, d.width / 2);
                d.height = Mathf.Max(1, d.height / 2);
                d.format = GraphicsFormat.R16G16B16A16_SFloat;
                RenderTextureDescriptor p = Plain(d.width, d.height, d.format);
                bool fresh = RenderingUtils.ReAllocateHandleIfNeeded(ref memory.AirA, p, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_ExtremoArA");
                fresh |= RenderingUtils.ReAllocateHandleIfNeeded(ref memory.AirB, p, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_ExtremoArB");
                if (fresh) { memory.AirReady = false; Vector4 q = material.GetVector(Quadro); q.y = 0f; material.SetVector(Quadro, q); }
                TextureHandle raw = graph.CreateTexture(d), old = graph.ImportTexture(memory.Flip ? memory.AirA : memory.AirB), now = graph.ImportTexture(memory.Flip ? memory.AirB : memory.AirA);
                memory.Flip = !memory.Flip;
                memory.AirReady = true;
                Add(graph, "Extremo: ar e nuvens", material, 0, r.activeColorTexture, raw, r.cameraDepthTexture, r.mainShadowsTexture, 0, default);
                Add(graph, "Extremo: acumula", material, 1, raw, now, r.cameraDepthTexture, default, ArAntes, old);
                Add(graph, "Extremo: junta", material, 2, now, r.activeColorTexture, r.cameraDepthTexture, default, 0, default);
            }
        }

        // ------------------------------------------------------------ quadro guardado para os reflexos
        sealed class KeepPass : ScriptableRenderPass
        {
            readonly Material material;
            readonly Memory memory;

            public KeepPass(Material m, Memory keep) { material = m; memory = keep; requiresIntermediateTexture = true; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                UniversalResourceData r = frame.Get<UniversalResourceData>();
                if (r.isActiveTargetBackBuffer) return;
                TextureDesc d = Like(graph, r.activeColorTexture, "_ExtremoQuadro");
                // Com superamostragem o reflexo não precisa de mais pontos que a tela.
                float fit = Mathf.Min(1f, 1440f / d.height);
                RenderTextureDescriptor p = Plain(Mathf.RoundToInt(d.width * fit), Mathf.RoundToInt(d.height * fit), d.format);
                RenderingUtils.ReAllocateHandleIfNeeded(ref memory.Picture, p, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_ExtremoQuadro");
                Add(graph, "Extremo: guarda o quadro", material, 3, r.activeColorTexture, graph.ImportTexture(memory.Picture), default, default, 0, default);
                memory.Ready = true;
            }
        }

        // ------------------------------------------------------------ borrão de movimento
        sealed class BlurPass : ScriptableRenderPass
        {
            readonly Material material;

            public BlurPass(Material m) { material = m; requiresIntermediateTexture = true; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                UniversalResourceData r = frame.Get<UniversalResourceData>();
                if (r.isActiveTargetBackBuffer || !r.cameraDepthTexture.IsValid()) return;
                TextureDesc sharp = Like(graph, r.activeColorTexture, "_ExtremoBorrao"), d = sharp;
                d.name = "_ExtremoVeloz";
                d.width = Mathf.Max(1, d.width / 2);
                d.height = Mathf.Max(1, d.height / 2);
                d.format = GraphicsFormat.R16G16_SFloat;
                TextureHandle speed = graph.CreateTexture(d), result = graph.CreateTexture(sharp);
                Add(graph, "Extremo: velocidade", material, 4, r.activeColorTexture, speed, r.cameraDepthTexture, default, 0, default);
                Add(graph, "Extremo: borrão de movimento", material, 5, r.activeColorTexture, result, default, default, Veloz, speed);
                r.cameraColor = result;
            }
        }
    }
}
