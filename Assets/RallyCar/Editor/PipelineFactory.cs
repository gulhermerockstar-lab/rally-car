using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RallyCar.EditorTools
{
    /// <summary>Cria os URP Assets (Baixa, Média, Alta e as duas Extremas, com sombras de 4096 e de 8192) e os níveis de qualidade do projeto.</summary>
    public static class PipelineFactory
    {
        static readonly string[] Names = { "Baixa", "Media", "Alta", "Extrema", "Extrema8K" };

        public static UniversalRenderPipelineAsset[] Create()
        {
            UniversalRenderPipelineAsset[] all = new UniversalRenderPipelineAsset[Names.Length];
            for (int i = 0; i < all.Length; i++) all[i] = Asset(i);
            GraphicsSettings.defaultRenderPipeline = all[1];
            Levels(all);
            return all;
        }

        /// <summary>Cópia dos dados de pós-processamento sem as texturas de granulado e de SMAA, que o jogo não usa: 2,8 MB a menos.</summary>
        static PostProcessData Effects()
        {
            string path = AssetFactory.Folder + "/PosProcessamento.asset";
            PostProcessData source = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (source == null) throw new Exception("PostProcessData do URP não encontrado. Confira o pacote Universal RP no Package Manager.");
            PostProcessData copy = AssetFactory.Save(UnityEngine.Object.Instantiate(source), path);
            copy.textures.filmGrainTex = new Texture2D[0];
            copy.textures.smaaAreaTex = null;
            copy.textures.smaaSearchTex = null;
            EditorUtility.SetDirty(copy);
            return copy;
        }

        static UniversalRenderPipelineAsset Asset(int tier)
        {
            string folder = AssetFactory.Folder;
            string rendererPath = folder + "/Renderizador" + Names[tier] + ".asset", path = folder + "/URP" + Names[tier] + ".asset";
            UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }
            renderer.postProcessData = Effects();
            renderer.renderingMode = RenderingMode.Forward;
            // Sem textura intermediária quando não precisa: economiza banda no celular.
            renderer.intermediateTextureMode = IntermediateTextureMode.Auto;
            bool extreme = tier >= 3;
            if (tier >= 2 && renderer.rendererFeatures.Count == 0) Occlusion(renderer, extreme);
            if (extreme)
            {
                // Os reflexos em tela leem a profundidade enquanto o cenário é desenhado: ela precisa existir antes.
                renderer.copyDepthMode = CopyDepthMode.ForcePrepass;
                renderer.intermediateTextureMode = IntermediateTextureMode.Always;
                Passes(renderer);
            }
            EditorUtility.SetDirty(renderer);

            UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, path);
            }
            SerializedObject s = new SerializedObject(asset);
            bool low = tier == 0, high = tier >= 2;
            Set(s, "m_RequireDepthTexture", high);
            Set(s, "m_RequireOpaqueTexture", false);
            Set(s, "m_SupportsHDR", true);
            Set(s, "m_MSAA", high ? 4 : 2);
            Set(s, "m_RenderScale", low ? 0.80f : 1f);
            Set(s, "m_UpscalingFilter", 1); // linear: a automática amplia em blocos em algumas resoluções
            // Sombra em tempo real só perto do carro: a do cenário fixo já vem calculada (World.UploadShade).
            Set(s, "m_MainLightRenderingMode", 1);
            Set(s, "m_MainLightShadowsSupported", true);
            Set(s, "m_MainLightShadowmapResolution", low ? 1024 : tier == 4 ? 8192 : high ? 4096 : 2048);
            Set(s, "m_ShadowDistance", low ? 28f : extreme ? 170f : high ? 95f : 45f);
            Set(s, "m_ShadowCascadeCount", low ? 1 : high ? 4 : 2);
            Set(s, "m_Cascade4Split", extreme ? new Vector3(0.055f, 0.16f, 0.42f) : new Vector3(0.09f, 0.24f, 0.52f)); // nítida embaixo do carro, suave ao longe
            Set(s, "m_Cascade2Split", 0.28f);
            Set(s, "m_CascadeBorder", 0.3f); // a sombra em tempo real some aos poucos na pronta, sem linha
            Set(s, "m_SoftShadowsSupported", true);
            Set(s, "m_SoftShadowQuality", low ? 1 : high ? 3 : 2);
            Set(s, "m_ShadowDepthBias", 1.2f);
            Set(s, "m_ShadowNormalBias", 0.8f);
            // Um farol de verdade no carro do jogador, fora da Baixa.
            Set(s, "m_AdditionalLightsRenderingMode", low ? 0 : 1);
            Set(s, "m_AdditionalLightsPerObjectLimit", extreme ? 4 : 1);
            Set(s, "m_AdditionalLightShadowsSupported", false);
            Set(s, "m_ReflectionProbeBlending", false);
            Set(s, "m_ReflectionProbeBoxProjection", false);
            Set(s, "m_UseSRPBatcher", true);
            Set(s, "m_SupportsLightCookies", false);
            Set(s, "m_MixedLightingSupported", false);
            Set(s, "m_SupportsLightLayers", false);
            Set(s, "m_ColorGradingMode", high ? 1 : 0);
            Set(s, "m_ColorGradingLutSize", low ? 16 : 32);
            Set(s, "m_SupportDataDrivenLensFlare", false);
            Set(s, "m_SupportScreenSpaceLensFlare", false);
            s.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        /// <summary>Item 4, na qualidade Alta: oclusão de ambiente em tela, além da sombra de contato e da oclusão das malhas.</summary>
        static void Occlusion(UniversalRendererData renderer, bool extreme)
        {
            ScreenSpaceAmbientOcclusion f = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
            f.name = "Oclusao de ambiente";
            AssetDatabase.AddObjectToAsset(f, renderer);
            SerializedObject s = new SerializedObject(f);
            Set(s, "m_Settings.AOMethod", 1);        // ruído calculado: dispensa baixar texturas
            Set(s, "m_Settings.Downsample", !extreme);
            Set(s, "m_Settings.Source", 0);          // só profundidade: os shaders do jogo não precisam de passe de normais
            Set(s, "m_Settings.NormalSamples", extreme ? 2 : 1);
            Set(s, "m_Settings.Intensity", 1.6f);
            Set(s, "m_Settings.DirectLightingStrength", 0.2f);
            Set(s, "m_Settings.Radius", extreme ? 0.60f : 0.45f);
            Set(s, "m_Settings.Samples", extreme ? 0 : 2); // 0 = 12 amostras, 2 = 4
            Set(s, "m_Settings.BlurQuality", extreme ? 0 : 1);
            Set(s, "m_Settings.Falloff", 70f);
            s.ApplyModifiedPropertiesWithoutUndo();
            Register(renderer, f);
        }

        /// <summary>Luz volumétrica, nuvens, luz rebatida, reflexos em tela e borrão de movimento (ExtremeRendererFeature.cs).</summary>
        static void Passes(UniversalRendererData renderer)
        {
            ExtremeRendererFeature f = renderer.rendererFeatures.Find(x => x is ExtremeRendererFeature) as ExtremeRendererFeature;
            if (f == null)
            {
                f = ScriptableObject.CreateInstance<ExtremeRendererFeature>();
                f.name = "Extremo";
                AssetDatabase.AddObjectToAsset(f, renderer);
                Register(renderer, f);
            }
            f.Effects = AssetDatabase.LoadAssetAtPath<Shader>(AssetFactory.Root + "/Shaders/RallyExtremo.shader");
            if (f.Effects == null) throw new Exception("Shader RallyExtremo.shader não encontrado.");
            f.Noise = AssetFactory.CloudNoise();
            EditorUtility.SetDirty(f);
        }

        static void Register(UniversalRendererData renderer, ScriptableRendererFeature f)
        {
            renderer.rendererFeatures.Add(f);
            // A lista de identificadores precisa acompanhar a lista de recursos.
            long id;
            string guid;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out guid, out id);
            SerializedObject r = new SerializedObject(renderer);
            SerializedProperty map = r.FindProperty("m_RendererFeatureMap");
            map.arraySize = renderer.rendererFeatures.Count;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
            r.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Grava os níveis em ProjectSettings/QualitySettings.asset, na ordem de QualityTier; o último é o Extremo com sombras de 8192.</summary>
        static void Levels(UniversalRenderPipelineAsset[] assets)
        {
            SerializedObject q = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("QualitySettings"));
            SerializedProperty list = q.FindProperty("m_QualitySettings");
            list.arraySize = assets.Length;
            for (int i = 0; i < assets.Length; i++)
            {
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("name").stringValue = i == 1 ? "Média" : Names[i];
                e.FindPropertyRelative("customRenderPipeline").objectReferenceValue = assets[i];
                e.FindPropertyRelative("vSyncCount").intValue = 0;
                e.FindPropertyRelative("anisotropicTextures").intValue = i == 0 ? 0 : i >= 3 ? 2 : 1; // no Extremo, 16x em tudo
                e.FindPropertyRelative("globalTextureMipmapLimit").intValue = 0;
                e.FindPropertyRelative("lodBias").floatValue = 1f;
                e.FindPropertyRelative("particleRaycastBudget").intValue = 0;
                e.FindPropertyRelative("excludedTargetPlatforms").arraySize = 0;
            }
            q.FindProperty("m_CurrentQuality").intValue = 1;
            q.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Set(SerializedObject s, string path, object value)
        {
            SerializedProperty p = s.FindProperty(path);
            if (p == null) { Debug.LogWarning("Rally Car: ajuste '" + path + "' não existe nesta versão do URP."); return; }
            if (value is bool) p.boolValue = (bool)value;
            else if (value is Vector3) p.vector3Value = (Vector3)value;
            else if (value is float) p.floatValue = (float)value;
            else p.intValue = (int)value;
        }
    }
}
