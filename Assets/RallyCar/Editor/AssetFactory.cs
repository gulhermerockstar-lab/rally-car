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

            return Import(name, path, color, alphaShape);
        }

        /// <summary>Textura feita de fotos (Assets/RallyCar/Fotos): cor dividida pela média, ou relevo com a altura no azul.</summary>
        public static Texture2D Photo(string name, bool color) { return Import(name, Root + "/Fotos/" + name + ".jpg", color, false); }

        /// <summary>Recortes de folhas, ramos e capim (Assets/RallyCar/Fotos, montados por Ferramentas/folhagem.py), para também fotografar as árvores de longe.</summary>
        public static Color[] PhotoPixels(string name)
        {
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!t.LoadImage(File.ReadAllBytes(Root + "/Fotos/" + name + ".png"))) throw new Exception("Textura " + name + ".png não encontrada em " + Root + "/Fotos.");
            Color[] p = t.GetPixels();
            UnityEngine.Object.DestroyImmediate(t);
            return p;
        }

        public static readonly string[] Ultra = { "AsfaltoCor4K", "AsfaltoRelevo4K", "TerraCor4K", "TerraRelevo4K", "GramaCor4K", "GramaRelevo4K", "RochaRelevo4K" };
        /// <summary>Lado das fotos 4K na versão Web: quase nada, para o download não crescer. No navegador o modo Extremo usa as de 1K.</summary>
        const int WebUltra = 2048; // VALIDAR: volta a 32 antes de publicar

        /// <summary>Fotos em 4096 pontos do modo Extremo, em Resources: só entram na memória quando ele é ligado.</summary>
        public static void UltraPhotos()
        {
            foreach (string n in Ultra)
            {
                string path = Root + "/Resources/Extremo/" + n + ".jpg";
                TextureImporter i = (TextureImporter)AssetImporter.GetAtPath(path);
                if (i == null) throw new Exception("Textura " + path + " não encontrada.");
                if (i.userData == "extremo2:" + WebUltra) continue; // já importada com estes ajustes
                bool color = n.Contains("Cor");
                i.textureType = TextureImporterType.Default;
                i.sRGBTexture = color;
                i.mipmapEnabled = true;
                i.streamingMipmaps = false;
                i.wrapMode = TextureWrapMode.Repeat;
                i.filterMode = FilterMode.Trilinear;
                i.anisoLevel = 16;
                i.maxTextureSize = 4096;
                i.textureCompression = TextureImporterCompression.Compressed;
                TextureImporterPlatformSettings s = i.GetPlatformTextureSettings("Android");
                s.overridden = true;
                s.maxTextureSize = 4096;
                s.format = TextureImporterFormat.ASTC_6x6;
                s.compressionQuality = 50;
                i.SetPlatformTextureSettings(s);
                s.name = "WebGL";
                s.maxTextureSize = WebUltra;
                i.SetPlatformTextureSettings(s);
                i.userData = "extremo2:" + WebUltra;
                i.SaveAndReimport();
            }
        }

        /// <summary>Ruído em três dimensões que se repete sem emenda: R = corpo das nuvens, G = detalhe miúdo.</summary>
        public static Texture3D CloudNoise()
        {
            const int n = 64;
            string path = Folder + "/RuidoNuvens.asset";
            Texture3D old = AssetDatabase.LoadAssetAtPath<Texture3D>(path);
            if (old != null) return old;
            byte[] data = TextureFactory.Clouds(n);
            Texture3D t = new Texture3D(n, n, n, TextureFormat.RG16, false);
            t.name = "RuidoNuvens";
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Bilinear;
            t.SetPixelData(data, 0);
            t.Apply(false, true);
            AssetDatabase.CreateAsset(t, path);
            return t;
        }

        static Texture2D Import(string name, string path, bool color, bool alphaShape)
        {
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
            web.name = "Android";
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
            const int w = 512, h = 128;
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
            importer.maxTextureSize = 512;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            TextureImporterPlatformSettings web = importer.GetPlatformTextureSettings("WebGL");
            web.overridden = true;
            web.maxTextureSize = 1024;
            web.format = TextureImporterFormat.ASTC_4x4; // o degradê do céu mostra faixas com mais compressão
            importer.SetPlatformTextureSettings(web);
            web.name = "Android";
            importer.SetPlatformTextureSettings(web);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Encode(float c) { c = Mathf.Max(0f, c); return Mathf.Sqrt(c / (1f + c)); }

        /// <summary>Cubos de reflexo, um por foto de céu, cada mip mais desfocado: o gelo reflete nítido e a borracha não. Devolve o do entardecer.</summary>
        public static Cubemap Reflections()
        {
            EnsureFolder(Folder + "/Resources");
            Cubemap shown = null;
            for (int i = 0; i < SkyModel.Files.Length; i++)
            {
                Texture2D photo = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                photo.LoadImage(File.ReadAllBytes("Assets/StreamingAssets/Ceus/" + SkyModel.Files[i] + ".jpg"));
                Color32[] p = photo.GetPixels32();
                int w = photo.width, h = photo.height;
                UnityEngine.Object.DestroyImmediate(photo);
                float[] back = new float[256];
                for (int k = 0; k < 256; k++) { float e = Mathf.GammaToLinearSpace(k / 255f); e *= e; back[k] = e / Mathf.Max(1f - e, 0.02f); }
                Color floor = SkyModel.Of(i, 2).Side * 0.6f;
                // Média de 4 x 4 pontos da foto, para a face nítida não cintilar.
                Func<Vector3, Color> sky = delegate (Vector3 d)
                {
                    int x = (int)((Mathf.Atan2(d.x, d.z) * 0.15915494f + 0.5f) * w), y = (int)(Mathf.Asin(Mathf.Clamp01(d.y)) * 0.63661977f * (h - 1));
                    Color c = new Color(0f, 0f, 0f, 0f);
                    for (int a = 0; a < 4; a++)
                        for (int b = 0; b < 4; b++)
                        {
                            Color32 q = p[Mathf.Clamp(y + (b - 2) * 4, 0, h - 1) * w + (x + (a - 2) * 4 + w) % w];
                            c += new Color(back[q.r], back[q.g], back[q.b], 1f);
                        }
                    c *= 1f / 16f;
                    return d.y < 0f ? Color.Lerp(c, floor, Mathf.Clamp01(-d.y * 8f)) : c;
                };
                const int size = 128;
                Cubemap cube = new Cubemap(size, TextureFormat.RGBAHalf, true);
                cube.filterMode = FilterMode.Trilinear;
                for (int mip = 0; mip < 8; mip++)
                {
                    // Mesma relação entre rugosidade e mip usada pelo URP.
                    float lod = Mathf.Min(1f, mip / 6f), rough = Mathf.Clamp01((1.7f - Mathf.Sqrt(Mathf.Max(0f, 2.89f - 2.8f * lod))) / 1.4f);
                    for (int face = 0; face < 6; face++) cube.SetPixels(SkyModel.CubeFace(face, Mathf.Max(1, size >> mip), rough, sky), (CubemapFace)face, mip);
                }
                cube.Apply(false, false);
                cube = Save(cube, Folder + "/Resources/Reflexo " + SkyModel.Files[i] + ".asset");
                if (i == 2) shown = cube;
            }
            return shown;
        }

        // ------------------------------------------------------------ materiais
        public static Material Material(string name, string shader, Action<Material> setup)
        {
            Material m = new Material(FindShader(shader));
            m.name = name;
            setup(m);
            return Save(m, Folder + "/" + name + ".mat");
        }

        /// <summary>Sombra de contato das plantas. Fica em Resources: quem usa é Meadow, criado durante o jogo.</summary>
        public static void PlantShadow()
        {
            EnsureFolder(Folder + "/Resources");
            Material m = new Material(FindShader("SombraPlanta"));
            m.name = "SombraPlanta";
            m.enableInstancing = true;
            Save(m, Folder + "/Resources/SombraPlanta.mat");
        }

        public static Mesh Mesh(string name, MeshBuilder data)
        {
            Mesh m = data.ToMesh(name);
            MeshUtility.Optimize(m);
            return Save(m, Folder + "/" + name + ".asset");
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

        // ------------------------------------------------------------ item 12: acabamento de cinema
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
            color.postExposure.Override(tier == 0 ? -0.12f : 0.08f);
            color.contrast.Override(tier == 0 ? 12f : 10f);
            color.saturation.Override(tier == 0 ? 0f : -2f);
            WhiteBalance white = Add<WhiteBalance>(p);
            white.temperature.Override(1f);
            // Um fio de azul na sombra e de calor na luz: mais que isso vira filtro.
            SplitToning split = Add<SplitToning>(p);
            split.shadows.Override(new Color(0.49f, 0.50f, 0.515f));
            split.highlights.Override(new Color(0.512f, 0.502f, 0.49f));
            split.balance.Override(8f);
            Vignette vignette = Add<Vignette>(p);
            vignette.intensity.Override(tier == 0 ? 0.10f : 0.15f);
            vignette.smoothness.Override(0.45f);
            if (tier >= 1)
            {
                Bloom bloom = Add<Bloom>(p);
                bloom.threshold.Override(1.35f);
                bloom.intensity.Override(tier >= 2 ? 0.28f : 0.22f);
                bloom.scatter.Override(0.66f);
                bloom.highQualityFiltering.Override(tier == 3);
                bloom.downscale.Override(tier >= 2 ? BloomDownscaleMode.Half : BloomDownscaleMode.Quarter);
            }
            if (tier == 3)
            {
                // Lente de retrato, ligada só com a câmera girando em volta do carro (GraphicsQuality.Lens).
                DepthOfField lens = Add<DepthOfField>(p);
                lens.mode.Override(DepthOfFieldMode.Bokeh);
                lens.focusDistance.Override(6f);
                lens.focalLength.Override(85f);
                lens.aperture.Override(3.2f);
                lens.bladeCount.Override(7);
                lens.active = false;
            }
            // Sem o motion blur do URP: ele borra o próprio carro, que anda junto com a câmera. O do Extremo separa os carros.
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
