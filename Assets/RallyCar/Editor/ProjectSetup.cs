using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar.EditorTools
{
    /// <summary>Ajustes do projeto para a Web: download pequeno, WebGL 2, espaço linear e física estável.</summary>
    public static class ProjectSetup
    {
        public static void Apply()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = false;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false; // tira a imagem de 2,7 MB do pacote
            PlayerSettings.stripEngineCode = true;
            Time.fixedDeltaTime = 0.02f;
            Time.maximumDeltaTime = 0.1f; // aparelho lento: o jogo desacelera em vez de travar em passos de física
            Physics.defaultSolverIterations = 8;

            NamedBuildTarget web = NamedBuildTarget.WebGL;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetApiCompatibilityLevel(web, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetIl2CppCodeGeneration(web, Il2CppCodeGeneration.OptimizeSize);
            // Média: a Alta pode remover partes do Input System que só são usadas por reflexão.
            PlayerSettings.SetManagedStrippingLevel(web, ManagedStrippingLevel.Medium);
            PlayerSettings.WebGL.template = "PROJECT:RallyCar";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            // Funciona em qualquer hospedagem, mesmo nas que não enviam o cabeçalho Content-Encoding (GitHub Pages).
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true; // versão nova nunca mistura com arquivos antigos do cache
            PlayerSettings.WebGL.threadsSupport = false;   // evita exigir cabeçalhos especiais do servidor
            PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
            PlayerSettings.WebGL.initialMemorySize = 192; // o jogo usa uns 150: crescer no meio da partida trava o celular
            PlayerSettings.WebGL.maximumMemorySize = 1024;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.ASTC;
            AssetDatabase.SaveAssets();
        }
    }
}
