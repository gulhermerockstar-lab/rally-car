#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace RallyCar
{
    /// <summary>Situação do sensor de inclinação do celular.</summary>
    public enum TiltState { Missing, Asking, Ready, Denied }

    /// <summary>
    /// O que só o navegador sabe fazer pela imersão: abafar o som dentro do carro, vibrar o controle ou o celular e ler a
    /// inclinação do aparelho (Assets/Plugins/WebGL/RallyImersao.jslib). Fora da Web, não faz nada.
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
