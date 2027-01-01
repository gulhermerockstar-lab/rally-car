using UnityEngine;

namespace RallyCar
{
    /// <summary>Como se vira o carro na tela de toque.</summary>
    public enum TouchSteer { Wheel, Buttons, Tilt }

    /// <summary>Preferências de controle, som do ambiente e painel. Ficam no aparelho e valem na hora.</summary>
    public static class ControlSettings
    {
        const string SenseKey = "rally.sensibilidade", DeadKey = "rally.zonaMorta", RumbleKey = "rally.vibracao", SteerKey = "rally.direcaoToque", AmbientKey = "rally.volumeAmbiente",
                     PanelKey = "rally.painel", MapKey = "rally.minimapa", LevelKey = "rally.nivelCelular";
        public const float MinSense = 0.5f, MaxSense = 1.5f, MaxDead = 0.3f;

        static bool read;
        static float sense, dead, ambient, level;
        static bool rumble;
        static int steer, panel, map;

        static void Load()
        {
            read = true;
            sense = Mathf.Clamp(PlayerPrefs.GetFloat(SenseKey, 1f), MinSense, MaxSense);
            dead = Mathf.Clamp(PlayerPrefs.GetFloat(DeadKey, 0.10f), 0f, MaxDead);
            ambient = Mathf.Clamp01(PlayerPrefs.GetFloat(AmbientKey, 0.7f));
            level = Mathf.Clamp(PlayerPrefs.GetFloat(LevelKey, 0f), -35f, 35f);
            rumble = PlayerPrefs.GetInt(RumbleKey, 1) == 1;
            steer = Mathf.Clamp(PlayerPrefs.GetInt(SteerKey, 0), 0, 2);
            panel = Mathf.Clamp(PlayerPrefs.GetInt(PanelKey, 0), 0, 1);
            map = Mathf.Clamp(PlayerPrefs.GetInt(MapKey, 0), 0, 1);
        }

        /// <summary>Quanto a direção responde: 1 é o normal. Vale para teclado, controle, volante da tela e inclinação.</summary>
        public static float Sensitivity { get { if (!read) Load(); return sense; } }
        /// <summary>Folga do analógico antes de o carro começar a virar, de 0 a 0,3.</summary>
        public static float DeadZone { get { if (!read) Load(); return dead; } }
        public static bool Rumble { get { if (!read) Load(); return rumble; } }
        public static TouchSteer Steering { get { if (!read) Load(); return (TouchSteer)steer; } }
        public static float Ambient { get { if (!read) Load(); return ambient; } }
        /// <summary>Ângulo em que o jogador segura o celular quando vai reto.</summary>
        public static float TiltLevel { get { if (!read) Load(); return level; } }
        /// <summary>Painel antigo, só com números e a barra de giro.</summary>
        public static bool SimplePanel { get { if (!read) Load(); return panel == 1; } }
        /// <summary>Mapa pequeno parado, com o percurso inteiro; senão ele gira com o carro e mostra só o que está perto.</summary>
        public static bool WholeMap { get { if (!read) Load(); return map == 1; } }

        /// <param name="v">De 0 a 1 na barra.</param>
        public static void SetSensitivity(float v, bool done) { sense = Mathf.Lerp(MinSense, MaxSense, v); Save(SenseKey, sense, done); }
        public static void SetDeadZone(float v, bool done) { dead = v * MaxDead; Save(DeadKey, dead, done); }
        public static void SetAmbient(float v, bool done) { ambient = v; Save(AmbientKey, ambient, done); if (done) Profile.Touch(); }
        /// <summary>Os valores guardados mudaram por fora (entrou em uma conta): lê de novo.</summary>
        public static void Forget() { read = false; }
        public static void SetTiltLevel(float v) { level = Mathf.Clamp(v, -35f, 35f); Save(LevelKey, level, true); }
        public static void ToggleRumble() { rumble = !Rumble; Save(RumbleKey, rumble ? 1 : 0); Shake(0.6f, 0.6f, 200); }
        public static void TogglePanel() { panel = SimplePanel ? 0 : 1; Save(PanelKey, panel); }
        public static void ToggleMap() { map = WholeMap ? 0 : 1; Save(MapKey, map); }

        public static void StepSteering(int way)
        {
            steer = ((int)Steering + way + 3) % 3;
            // Aparelho sem o sensor: pula a opção.
            if (steer == (int)TouchSteer.Tilt && Immersion.Tilt == TiltState.Missing) steer = (steer + way + 3) % 3;
            if (steer == (int)TouchSteer.Tilt) Immersion.AskTilt();
            Save(SteerKey, steer);
        }

        static void Save(string key, float v, bool done) { PlayerPrefs.SetFloat(key, v); if (done) PlayerPrefs.Save(); }
        static void Save(string key, int v) { PlayerPrefs.SetInt(key, v); PlayerPrefs.Save(); }

        /// <summary>Vibra o controle ou o celular, se o jogador quiser.</summary>
        public static void Shake(float strong, float weak, int ms) { if (Rumble) Immersion.Shake(strong, weak, ms); }

        /// <summary>Tira a folga e devolve o resto de -1 a 1, com mais precisão perto do centro quanto menor a sensibilidade.</summary>
        public static float Stick(float x)
        {
            float far = Mathf.Abs(x), free = DeadZone;
            if (far <= free) return 0f;
            return Mathf.Sign(x) * Mathf.Pow(Mathf.Clamp01((far - free) / (0.97f - free)), 2.5f - Sensitivity);
        }

        /// <summary>Gatilho analógico: uma folga pequena embaixo e curso cheio um pouco antes do fim.</summary>
        public static float Trigger(float x) { return Mathf.Clamp01((x - 0.04f) / 0.92f); }
    }
}
