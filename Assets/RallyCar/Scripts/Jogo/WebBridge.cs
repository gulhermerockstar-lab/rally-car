using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace RallyCar
{
    /// <summary>Situação da tela cheia neste navegador.</summary>
    public enum ScreenMode { Unsupported, Available, Active, Installed }

    /// <summary>Conversa com a página do navegador (Assets/Plugins/WebGL/RallyCar.jslib).</summary>
    public static class WebBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int RallyIsTouch();
        [DllImport("__Internal")] static extern void RallyEnterRace();
        [DllImport("__Internal")] static extern float RallyMemory();
        [DllImport("__Internal")] static extern void RallyToggleFullscreen();
        [DllImport("__Internal")] static extern int RallyScreenMode();
        [DllImport("__Internal")] static extern float RallyInset(int side);
        [DllImport("__Internal")] static extern void RallyReady();
        [DllImport("__Internal")] static extern void RallyMusic(float volume);
        [DllImport("__Internal")] static extern void RallyNextTrack();
        [DllImport("__Internal")] static extern void RallyOpenOnline(string player);
        [DllImport("__Internal")] static extern void RallySaveAccount(string data);
        [DllImport("__Internal")] static extern void RallyNetEvent(string text);
        [DllImport("__Internal")] static extern void RallyNetState(string text);

        /// <summary>A trilha toca pela página: fica fora do pacote do jogo e só baixa quando é usada.</summary>
        public static void Music(float volume) { RallyMusic(volume); }
        public static void NextTrack() { RallyNextTrack(); }
        public static void OpenOnline(string player) { RallyOpenOnline(player); }
        public static void SaveAccount(string data) { RallySaveAccount(data); }
        public static void NetEvent(string text) { RallyNetEvent(text); }
        public static void NetState(string text) { RallyNetState(text); }

        public static bool IsTouch { get { return RallyIsTouch() != 0; } }
        /// <summary>Memória do aparelho em GB; 0 quando não dá para saber.</summary>
        public static float Memory { get { return RallyMemory(); } }
        /// <summary>No celular, tenta tela cheia e trava na horizontal ao começar a corrida.</summary>
        public static void EnterRace() { RallyEnterRace(); }
        public static void ToggleFullscreen() { RallyToggleFullscreen(); }
        public static ScreenMode Mode { get { return (ScreenMode)RallyScreenMode(); } }
        public static void Ready() { RallyReady(); }
        /// <summary>Margens da área segura (furo da câmera, cantos): x = esquerda, y = direita, z = baixo, w = cima, de 0 a 1.</summary>
        public static Vector4 SafeInsets { get { return new Vector4(RallyInset(0), RallyInset(1), RallyInset(2), RallyInset(3)); } }
#elif UNITY_ANDROID && !UNITY_EDITOR
        // No aplicativo, conta, salas e trilha rodam em uma página interna com o mesmo online.js (Assets/Plugins/Android/RallyWeb.java).
        static AndroidJavaClass web;
        static void Call(string function, string text)
        {
            if (web == null) { web = new AndroidJavaClass("com.rallycar.web.RallyWeb"); web.CallStatic("start"); }
            web.CallStatic("call", function, text);
        }

        public static void Music(float volume) { Call("rallyVolume", volume.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
        public static void NextTrack() { Call("rallyMusica.proxima", null); }
        public static void OpenOnline(string player) { Call("rallyOnline.abrir", player); }
        public static void SaveAccount(string data) { Call("rallyOnline.salvar", data); }
        public static void NetEvent(string text) { Call("rallyOnline.evento", text); }
        public static void NetState(string text) { Call("rallyOnline.estado", text); }
        public static void Vibrate(int ms, int force) { if (web != null) web.CallStatic("vibrate", ms, force); }

        public static bool IsTouch { get { return true; } }
        public static float Memory { get { return SystemInfo.systemMemorySize / 1024f; } }
        public static void EnterRace() { }
        public static void ToggleFullscreen() { }
        /// <summary>O aplicativo já ocupa a tela toda: o botão de tela cheia some.</summary>
        public static ScreenMode Mode { get { return ScreenMode.Installed; } }
        public static void Ready() { Screen.sleepTimeout = SleepTimeout.NeverSleep; Call("rallyPronto", null); }
        public static Vector4 SafeInsets { get { return ScreenInsets(); } }
#else
        public static bool IsTouch { get { return Application.isMobilePlatform; } }
        public static float Memory { get { return SystemInfo.systemMemorySize / 1024f; } }
        public static void EnterRace() { }
        public static void ToggleFullscreen() { Screen.fullScreen = !Screen.fullScreen; }
        public static ScreenMode Mode { get { return Screen.fullScreen ? ScreenMode.Active : ScreenMode.Available; } }
        public static void Ready() { }
        public static void Music(float volume) { }
        public static void NextTrack() { }
        public static void OpenOnline(string player) { Debug.Log("Rally Car: conta e salas só existem na versão Web e no aplicativo Android."); }
        public static void SaveAccount(string data) { }
        public static void NetEvent(string text) { }
        public static void NetState(string text) { }
        public static Vector4 SafeInsets { get { return ScreenInsets(); } }
#endif

#if !UNITY_WEBGL || UNITY_EDITOR
        static Vector4 ScreenInsets()
        {
            Rect r = Screen.safeArea;
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            return new Vector4(r.xMin / w, 1f - r.xMax / w, r.yMin / h, 1f - r.yMax / h);
        }
#endif
    }
}
