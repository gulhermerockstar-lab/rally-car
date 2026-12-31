using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RallyCar.EditorTools
{
    /// <summary>
    /// Gera a versão Web. No Editor: menu "Rally Car > Gerar versão Web". Em linha de comando:
    /// Unity -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod RallyCar.EditorTools.WebBuild.Run
    /// </summary>
    public static class WebBuild
    {
        const string DefaultFolder = "Build/Web";

        [MenuItem("Rally Car/Gerar versão Web", priority = 20)]
        static void FromMenu()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                EditorUtility.DisplayDialog("Rally Car", "Falta o módulo Web Build Support. No Unity Hub: Installs > engrenagem desta versão > Add modules.", "OK");
                return;
            }
            if (Make(DefaultFolder)) EditorUtility.RevealInFinder(DefaultFolder + "/index.html");
        }

        /// <summary>Entrada da linha de comando e do GitHub Actions (aceita -customBuildPath).</summary>
        public static void Run()
        {
            string folder = DefaultFolder;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-customBuildPath") folder = args[i + 1];
            bool ok = false;
            try { ok = Make(folder); }
            catch (Exception e) { Debug.LogException(e); }
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Make(string folder)
        {
            // Em linha de comando remonta sempre, para o resultado vir direto do código.
            if (Application.isBatchMode || !File.Exists(SceneBuilder.ScenePath)) SceneBuilder.Build();
            else ProjectSetup.Apply();

            BuildPlayerOptions o = new BuildPlayerOptions();
            o.scenes = new[] { SceneBuilder.ScenePath };
            o.locationPathName = folder;
            o.target = BuildTarget.WebGL;
            o.targetGroup = BuildTargetGroup.WebGL;
            o.options = BuildOptions.CleanBuildCache;
            BuildSummary s = BuildPipeline.BuildPlayer(o).summary;
            if (s.result != BuildResult.Succeeded)
            {
                Debug.LogError("Rally Car: o build falhou com " + s.totalErrors + " erro(s).");
                return false;
            }
            Debug.Log("Rally Car: versão Web pronta em " + folder + " (" + (s.totalSize / 1048576f).ToString("0.0") + " MB).");
            return true;
        }
    }
}
