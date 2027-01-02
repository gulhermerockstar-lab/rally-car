#if UNITY_ANDROID
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar.EditorTools
{
    /// <summary>
    /// Gera o aplicativo Android (.aab da Play Store ou .apk, conforme o nome do arquivo). Em linha de comando:
    /// Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod RallyCar.EditorTools.AndroidBuild.Run -customBuildPath Build/RallyCar.aab -versao 3
    /// A assinatura da loja é posta depois, fora da Unity: a chave nunca entra no projeto.
    /// </summary>
    public static class AndroidBuild
    {
        const string Page = "Assets/WebGLTemplates/RallyCar", Inside = "Assets/StreamingAssets/web";

        [MenuItem("Rally Car/Gerar aplicativo Android", priority = 21)]
        static void FromMenu() { if (Make("Build/RallyCar.aab", 1)) EditorUtility.RevealInFinder("Build/RallyCar.aab"); }

        public static void Run()
        {
            string file = "Build/RallyCar.aab";
            int version = 1;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-customBuildPath") file = args[i + 1];
                if (args[i] == "-versao") int.TryParse(args[i + 1], out version);
            }
            bool ok = false;
            try { ok = Make(file, Mathf.Max(1, version)); }
            catch (Exception e) { Debug.LogException(e); }
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Settings(int version)
        {
            NamedBuildTarget android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "gui.consutas"); // o nome do app na Play Console; não pode mudar
            PlayerSettings.bundleVersion = "1." + version;
            PlayerSettings.Android.bundleVersionCode = version;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(android, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetIl2CppCompilerConfiguration(android, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Medium);
            // ARM64 é o que os celulares usam; x86_64 serve aos emuladores e Chromebooks. A loja entrega só a parte de cada aparelho.
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)25;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36; // exigência da Play Store para aplicativos novos
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.Android.useCustomKeystore = false;
            // A mesma linguagem gráfica do navegador, onde os shaders do jogo foram testados.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            Icons();
            AssetDatabase.SaveAssets();
        }

        static void Icons()
        {
            string path = AssetFactory.Folder + "/Icone.png";
            File.Copy(Page + "/icone-512.png", path, true);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter t = (TextureImporter)AssetImporter.GetAtPath(path);
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.mipmapEnabled = false;
            t.npotScale = TextureImporterNPOTScale.None;
            t.SaveAndReimport();
            Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            foreach (PlatformIconKind kind in new[] { AndroidPlatformIconKind.Adaptive, AndroidPlatformIconKind.Round, AndroidPlatformIconKind.Legacy })
            {
                PlatformIcon[] all = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (PlatformIcon i in all) for (int k = 0; k < i.maxLayerCount; k++) i.SetTexture(icon, k);
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, all);
            }
        }

        /// <summary>A página interna leva os mesmos arquivos do navegador, para as duas versões falarem a mesma língua.</summary>
        static void CopyPage()
        {
            AssetDatabase.DeleteAsset(Inside);
            Directory.CreateDirectory(Inside + "/musica");
            foreach (string f in new[] { "online.js", "audio.js", "servidor.js", "pagina.css" }) File.Copy(Page + "/" + f, Inside + "/" + f, true);
            foreach (string f in Directory.GetFiles(Page + "/musica", "*.mp3")) File.Copy(f, Inside + "/musica/" + Path.GetFileName(f), true);
            File.Copy("Android/app.html", Inside + "/app.html", true);
            AssetDatabase.Refresh();
        }

        static bool Make(string file, int version)
        {
            if (Application.isBatchMode || !File.Exists(SceneBuilder.ScenePath)) SceneBuilder.Build();
            else ProjectSetup.Apply();
            Settings(version);
            CopyPage();
            string folder = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            EditorUserBuildSettings.buildAppBundle = file.EndsWith(".aab");
            try
            {
                BuildPlayerOptions o = new BuildPlayerOptions();
                o.scenes = new[] { SceneBuilder.ScenePath };
                o.locationPathName = file;
                o.target = BuildTarget.Android;
                o.targetGroup = BuildTargetGroup.Android;
                o.options = BuildOptions.None;
                BuildSummary s = BuildPipeline.BuildPlayer(o).summary;
                if (s.result != BuildResult.Succeeded)
                {
                    Debug.LogError("Rally Car: o build Android falhou com " + s.totalErrors + " erro(s).");
                    return false;
                }
                Debug.Log("Rally Car: aplicativo pronto em " + file + " (" + (s.totalSize / 1048576f).ToString("0.0") + " MB).");
                return true;
            }
            finally { AssetDatabase.DeleteAsset(Inside); }
        }
    }

    /// <summary>Ajustes do manifesto que a Unity não oferece no painel.</summary>
    sealed class AndroidManifest : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder { get { return 10; } }

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = path + "/src/main/AndroidManifest.xml";
            string xml = File.ReadAllText(file);
            if (!xml.Contains("android.permission.VIBRATE")) xml = xml.Replace("<application", "<uses-permission android:name=\"android.permission.VIBRATE\" />\n  <application");
            // O botão voltar chega ao jogo como Esc: sem isto o Android 16 fecharia o aplicativo.
            if (!xml.Contains("enableOnBackInvokedCallback")) xml = xml.Replace("<application", "<application android:enableOnBackInvokedCallback=\"false\"");
            File.WriteAllText(file, xml);
        }
    }
}
#endif
