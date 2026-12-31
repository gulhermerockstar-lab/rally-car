using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace RallyCar
{
    /// <summary>Conversa com a página do navegador (Assets/Plugins/WebGL/RallyCar.jslib).</summary>
    public static class WebBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int RallyIsTouch();
        [DllImport("__Internal")] static extern void RallyFullscreen();
        [DllImport("__Internal")] static extern float RallyInset(int side);
        [DllImport("__Internal")] static extern void RallyReady();

        public static bool IsTouch { get { return RallyIsTouch() != 0; } }
        public static void Fullscreen() { RallyFullscreen(); }
        public static void Ready() { RallyReady(); }
        /// <summary>Margens da área segura (furo da câmera, cantos): x = esquerda, y = direita, z = baixo, w = cima, de 0 a 1.</summary>
        public static Vector4 SafeInsets { get { return new Vector4(RallyInset(0), RallyInset(1), RallyInset(2), RallyInset(3)); } }
#else
        public static bool IsTouch { get { return Application.isMobilePlatform; } }
        public static void Fullscreen() { }
        public static void Ready() { }
        public static Vector4 SafeInsets
        {
            get
            {
                Rect r = Screen.safeArea;
                float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
                return new Vector4(r.xMin / w, 1f - r.xMax / w, r.yMin / h, 1f - r.yMax / h);
            }
        }
#endif
    }
}
