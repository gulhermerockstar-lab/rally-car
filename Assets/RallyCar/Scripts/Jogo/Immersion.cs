#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace RallyCar
{
    /// <summary>Situação do sensor de inclinação do celular.</summary>
    public enum TiltState { Missing, Asking, Ready, Denied }

    /// <summary>
    /// O que só o navegador sabe fazer pela imersão: abafar o som dentro do carro, vibrar o controle ou o celular e ler a
    /// inclinação do aparelho (Assets/Plugins/WebGL/RallyImersao.jslib). No Android quem faz
    /// é o próprio aparelho; nos outros, nada.
    /// </summary>
    public static class Immersion
    {
        static float muffled = -1f;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void RallyMuffle(float amount);
        [DllImport("__Internal")] static extern void RallyShake(float strong, float weak, int ms);
        [DllImport("__Internal")] static extern int RallyTiltState();
        [DllImport("__Internal")] static extern void RallyTiltAsk();
        [DllImport("__Internal")] static extern float RallyTilt();
#elif UNITY_ANDROID && !UNITY_EDITOR
        static UnityEngine.AudioLowPassFilter glass;
        static float angle;
        static int read = -1;
        static UnityEngine.InputSystem.Accelerometer Sensor { get { return UnityEngine.InputSystem.Accelerometer.current; } }

        static void RallyMuffle(float amount)
        {
            if (glass == null)
            {
                UnityEngine.AudioListener ear = UnityEngine.Object.FindFirstObjectByType<UnityEngine.AudioListener>();
                if (ear == null) return;
                glass = ear.gameObject.AddComponent<UnityEngine.AudioLowPassFilter>();
                ear.gameObject.AddComponent<SoundLimiter>(); // depois do filtro
            }
            glass.enabled = amount > 0.01f;
            glass.cutoffFrequency = 20000f * UnityEngine.Mathf.Pow(1500f / 20000f, amount);
        }

        /// <summary>No celular só as pancadas: troca de marcha vibrando o aparelho todo cansaria.</summary>
        static void RallyShake(float strong, float weak, int ms) { if (strong > 0.25f) WebBridge.Vibrate((int)UnityEngine.Mathf.Min(ms, 20f + 90f * strong), (int)(255f * UnityEngine.Mathf.Clamp01(strong))); }
        static int RallyTiltState() { return Sensor == null ? 0 : Sensor.enabled ? 2 : 1; }
        static void RallyTiltAsk() { if (Sensor != null && !Sensor.enabled) UnityEngine.InputSystem.InputSystem.EnableDevice(Sensor); }
        static float RallyTilt()
        {
            if (Sensor == null || !Sensor.enabled || read == UnityEngine.Time.frameCount) return angle;
            read = UnityEngine.Time.frameCount;
            UnityEngine.Vector3 down = Sensor.acceleration.ReadValue();
            // Aparelho quase deitado na mesa: não dá para saber o giro.
            if (down.x * down.x + down.y * down.y < 0.06f) { angle *= 0.9f; return angle; }
            float now = UnityEngine.Mathf.Atan2(down.x, -down.y) * UnityEngine.Mathf.Rad2Deg;
            angle = UnityEngine.Mathf.LerpAngle(angle, now, 1f - UnityEngine.Mathf.Exp(-12f * UnityEngine.Time.unscaledDeltaTime)); // o sensor treme com a mão
            return angle;
        }
#else
        static void RallyMuffle(float amount) { }
        static void RallyShake(float strong, float weak, int ms) { }
        static int RallyTiltState() { return 0; }
        static void RallyTiltAsk() { }
        static float RallyTilt() { return 0f; }
#endif

        /// <summary>0 = ouvindo de fora; 1 = com os vidros fechados. Um filtro de verdade na saída de som do jogo.</summary>
        public static void Muffle(float amount)
        {
            if (amount == muffled) return;
            muffled = amount;
            RallyMuffle(amount);
        }

        /// <summary>Vibra o controle (motor forte e motor fraco, de 0 a 1) ou, na falta dele, o celular.</summary>
        public static void Shake(float strong, float weak, int ms) { RallyShake(strong, weak, ms); }
        public static TiltState Tilt { get { return (TiltState)RallyTiltState(); } }
        /// <summary>O iPhone só mostra o pedido de permissão em um toque: a página espera o próximo.</summary>
        public static void AskTilt() { RallyTiltAsk(); }
        public static float TiltAngle { get { return RallyTilt(); } }
    }
}
