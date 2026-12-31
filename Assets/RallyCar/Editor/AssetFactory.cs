using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RallyCar.EditorTools
{
    /// <summary>Gera os arquivos do projeto a partir do código: texturas, céu, materiais, malhas do carro e perfis de cor.</summary>
    public static class AssetFactory
    {
        public const string Root = "Assets/RallyCar", Folder = Root + "/Gerados";

        // ------------------------------------------------------------ utilidades
        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Cria ou atualiza no lugar, para manter as referências da cena.</summary>
        public static T Save<T>(T asset, string path) where T : UnityEngine.Object
        {
            T old = AssetDatabase.LoadAssetAtPath<T>(path);
            if (old == null)
            {
                AssetDatabase.CreateAsset(asset, path);
                return asset;
            }
            asset.name = Path.GetFileNameWithoutExtension(path);
            EditorUtility.CopySerialized(asset, old);
            EditorUtility.SetDirty(old);
            UnityEngine.Object.DestroyImmediate(asset);
            return old;
        }

        public static Shader FindShader(string name)
        {
            Shader s = Shader.Find("RallyCar/" + name);
            if (s == null) throw new Exception("Shader RallyCar/" + name + " não encontrado. Veja se há erros no Console.");
            return s;
        }

        // ------------------------------------------------------------ texturas (itens 1, 2 e 3)
        /// <param name="color">true para cor (sRGB); false para dados: normais, altura e rugosidade.</param>
        public static Texture2D Texture(string name, int width, int height, Color[] pixels, bool color, bool alphaShape)
        {
            string path = Folder + "/" + name + ".png";
            Texture2D t = new Texture2D(width, height, TextureFormat.RGBA32, false, !color);
            t.SetPixels(pixels);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter i = (TextureImporter)AssetImporter.GetAtPath(path);
            i.textureType = TextureImporterType.Default;
            i.sRGBTexture = color;
            i.alphaSource = TextureImporterAlphaSource.FromInput;
            i.alphaIsTransparency = alphaShape;
            i.mipmapEnabled = true;
            i.mipMapsPreserveCoverage = name == "Galho" || name == "Folhas" || name == "Capim" || name == "ArvoresAoLonge";
            i.alphaTestReferenceValue = 0.4f;
            i.wrapMode = alphaShape ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            i.filterMode = FilterMode.Trilinear;
            i.anisoLevel = 4;
            i.maxTextureSize = 1024;
            i.textureCompression = TextureImporterCompression.CompressedHQ;
            // Web: ASTC é lido direto pelos celulares; computadores sem ASTC descompactam ao carregar.
            TextureImporterPlatformSettings web = i.GetPlatformTextureSettings("WebGL");
            web.overridden = true;
            web.maxTextureSize = 1024;
            web.format = color ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_5x5;
            i.SetPlatformTextureSettings(web);
            i.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// Panorama do fim de tarde. O brilho HDR é guardado como raiz(c / (1 + c)) em uma textura comum comprimida,
        /// oito vezes menor que a HDR; o shader desfaz a conta e desenha o disco do sol por cima.
        /// </summary>
        public static Texture2D Sky()
        {
            const int w = 1024, h = 512;
            string path = Folder + "/Ceu.png";
            AssetDatabase.DeleteAsset(Folder + "/Ceu.exr"); // versão anterior
            Color[] sky = SkyModel.Panorama(w, h);
            for (int i = 0; i < sky.Length; i++) sky[i] = new Color(Encode(sky[i].r), Encode(sky[i].g), Encode(sky[i].b), 1f);
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            t.SetPixels(sky);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.mipmapEnabled = false;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            TextureImporterPlatformSettings web = importer.GetPlatformTextureSettings("WebGL");
            web.overridden = true;
            web.maxTextureSize = 1024;
            web.format = TextureImporterFormat.ASTC_4x4; // o degradê do céu mostra faixas com mais compressão
            importer.SetPlatformTextureSettings(web);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Encode(float c) { c = Mathf.Max(0f, c); return Mathf.Sqrt(c / (1f + c)); }

        /// <summary>Cubo de reflexo do céu, cada mip mais desfocado: o gelo reflete nítido e a borracha não.</summary>
        public static Cubemap Reflection()
        {
            const int size = 128;
            Cubemap c = new Cubemap(size, TextureFormat.RGBAHalf, true);
            c.filterMode = FilterMode.Trilinear;
            for (int mip = 0; mip < 8; mip++)
            {
                // Mesma relação entre rugosidade e mip usada pelo URP.
                float lod = Mathf.Min(1f, mip / 6f), rough = Mathf.Clamp01((1.7f - Mathf.Sqrt(Mathf.Max(0f, 2.89f - 2.8f * lod))) / 1.4f);
                for (int face = 0; face < 6; face++) c.SetPixels(SkyModel.CubeFace(face, Mathf.Max(1, size >> mip), rough), (CubemapFace)face, mip);
            }
            c.Apply(false, false);
            return Save(c, Folder + "/ReflexoDoCeu.asset");
        }

        // ------------------------------------------------------------ materiais
        public static Material Material(string name, string shader, Action<Material> setup)
        {
            Material m = new Material(FindShader(shader));
            m.name = name;
            setup(m);
            return Save(m, Folder + "/" + name + ".mat");
        }

        public static Mesh Mesh(string name, MeshBuilder data)
        {
            Mesh m = data.ToMesh(name);
            MeshUtility.Optimize(m);
            return Save(m, Folder + "/" + name + ".asset");
        }

        /// <summary>Cone do facho do farol: aponta para +Z, UV.y = 0 na lâmpada e 1 na ponta.</summary>
        public static MeshBuilder Cone(float near, float far, float length, int sides, int rings)
        {
            MeshBuilder b = new MeshBuilder();
            float slope = (far - near) / length;
            for (int r = 0; r <= rings; r++)
            {
                float t = (float)r / rings, radius = Mathf.Lerp(near, far, t);
                for (int s = 0; s <= sides; s++)
                {
                    float a = 2f * Mathf.PI * s / sides, x = Mathf.Cos(a), y = Mathf.Sin(a);
                    b.Vertex(new Vector3(x * radius, y * radius * 0.6f, t * length), new Vector3(x, y, -slope).normalized, new Vector2((float)s / sides, t), Color.white);
                }
            }
            int n = sides + 1;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int v = r * n + s;
                    b.Triangles.AddRange(new[] { v, v + n, v + 1, v + 1, v + n, v + n + 1 });
                }
            return b;
        }

        /// <summary>Quadrado de 1 x 1 deitado no chão, para a sombra de contato.</summary>
        public static MeshBuilder GroundQuad()
        {
            MeshBuilder b = new MeshBuilder();
            b.Vertex(new Vector3(-0.5f, 0f, -0.5f), Vector3.up, new Vector2(0f, 0f), Color.white);
            b.Vertex(new Vector3(-0.5f, 0f, 0.5f), Vector3.up, new Vector2(0f, 1f), Color.white);
            b.Vertex(new Vector3(0.5f, 0f, 0.5f), Vector3.up, new Vector2(1f, 1f), Color.white);
            b.Vertex(new Vector3(0.5f, 0f, -0.5f), Vector3.up, new Vector2(1f, 0f), Color.white);
            b.Triangles.AddRange(new[] { 0, 1, 2, 0, 2, 3 });
            return b;
        }

        // ------------------------------------------------------------ itens 11 e 12: motion blur e acabamento de cinema
        /// <param name="tier">0 = Baixa, 1 = Média, 2 = Alta.</param>
        public static VolumeProfile Grade(int tier)
        {
            string path = Folder + "/Cinema" + tier + ".asset";
            VolumeProfile p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(p, path);
            }
            foreach (VolumeComponent old in p.components.ToArray())
            {
                p.components.Remove(old);
                UnityEngine.Object.DestroyImmediate(old, true);
            }

            Tonemapping tone = Add<Tonemapping>(p);
            // ACES completo é caro demais para celular; o Neutro é quase de graça.
            tone.mode.Override(tier == 0 ? TonemappingMode.Neutral : TonemappingMode.ACES);
            ColorAdjustments color = Add<ColorAdjustments>(p);
            color.postExposure.Override(tier == 0 ? -0.12f : 0.18f);
            color.contrast.Override(tier == 0 ? 14f : 6f);
            color.saturation.Override(tier == 0 ? 10f : 8f);
            WhiteBalance white = Add<WhiteBalance>(p);
            white.temperature.Override(5f);
            // Sombras azuladas e luzes quentes: a cara de fim de tarde no cinema.
            SplitToning split = Add<SplitToning>(p);
            split.shadows.Override(new Color(0.42f, 0.49f, 0.60f));
            split.highlights.Override(new Color(0.60f, 0.52f, 0.43f));
            split.balance.Override(8f);
            Vignette vignette = Add<Vignette>(p);
            vignette.intensity.Override(tier == 0 ? 0.20f : 0.27f);
            vignette.smoothness.Override(0.45f);
            if (tier >= 1)
            {
                Bloom bloom = Add<Bloom>(p);
                bloom.threshold.Override(1.15f);
                bloom.intensity.Override(tier == 2 ? 0.55f : 0.42f);
                bloom.scatter.Override(0.66f);
                bloom.highQualityFiltering.Override(false);
                bloom.downscale.Override(tier == 2 ? BloomDownscaleMode.Half : BloomDownscaleMode.Quarter);
            }
            if (tier == 2)
            {
                MotionBlur blur = Add<MotionBlur>(p);
                blur.mode.Override(MotionBlurMode.CameraOnly);
                blur.quality.Override(MotionBlurQuality.Medium);
                blur.intensity.Override(0.32f);
                blur.clamp.Override(0.045f);
            }
            EditorUtility.SetDirty(p);
            return p;
        }

        static T Add<T>(VolumeProfile p) where T : VolumeComponent
        {
            T c = p.Add<T>(false);
            c.name = typeof(T).Name;
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }
    }
}
