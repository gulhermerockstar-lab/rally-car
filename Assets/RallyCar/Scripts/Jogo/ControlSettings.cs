using System.Globalization;
using UnityEngine;

namespace RallyCar
{
    /// <summary>Como se vira o carro na tela de toque.</summary>
    public enum TouchSteer { Wheel, Buttons, Tilt }

    /// <summary>
    /// Preferências de controle, som do ambiente e painel. Valem na hora e ficam no aparelho; as de controle e as do painel
    /// também vão para a conta, no fim do texto dos controles da tela (Profile.Controls). O volume e o nível do celular são só do aparelho.
    /// </summary>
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

        static void Save(string key, float v, bool done)
        {
            PlayerPrefs.SetFloat(key, v);
            if (!done) return;
            PlayerPrefs.Save();
            if (key == SenseKey || key == DeadKey) Upload();
        }

        static void Save(string key, int v) { PlayerPrefs.SetInt(key, v); PlayerPrefs.Save(); Upload(); }

        // ------------------------------------------------------------ conta
        /// <summary>
        /// Trecho "#sensibilidade;folga;vibração;direção;painel;mapa". Versões antigas do jogo pulam o que não conhecem; opções
        /// novas entram no fim.
        /// </summary>
        const char Mark = '#';

        public static string Pack()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return Mark + Sensitivity.ToString("0.###", c) + ";" + DeadZone.ToString("0.###", c) + ";" + (Rumble ? 1 : 0) + ";" + steer + ";" + panel + ";" + map;
        }

        /// <summary>Troca só o trecho das opções; o lugar dos botões fica como está.</summary>
        static void Upload()
        {
            string[] parts = Profile.Controls.Split('|');
            // Quem nunca mexeu nos botões grava só a opacidade cheia: os lugares continuam os de fábrica.
            System.Text.StringBuilder s = new System.Text.StringBuilder(parts[0].Length == 0 || parts[0][0] == Mark ? "1" : parts[0]);
            for (int i = 1; i < parts.Length; i++) if (parts[i].Length > 0 && parts[i][0] != Mark) s.Append('|').Append(parts[i]);
            Profile.SaveControls(s.Append('|').Append(Pack()).ToString());
        }

        /// <summary>Ao abrir o jogo: opções gravadas antes de irem para a conta entram no texto.</summary>
        public static void Join() { if (Profile.Controls.IndexOf(Mark) < 0) Upload(); }

        /// <summary>Entrou ou saiu de uma conta: usa as opções dela. Conta sem opções recebe as deste aparelho.</summary>
        public static void Adopt()
        {
            string text = Profile.Controls;
            int at = text.LastIndexOf(Mark);
            if (at < 0) { Upload(); return; }
            if (!read) Load();
            string[] p = text.Substring(at + 1).Split('|')[0].Split(';');
            sense = Mathf.Clamp(Number(p, 0, sense), MinSense, MaxSense);
            dead = Mathf.Clamp(Number(p, 1, dead), 0f, MaxDead);
            rumble = Number(p, 2, rumble ? 1f : 0f) > 0.5f;
            steer = Mathf.Clamp(Mathf.RoundToInt(Number(p, 3, steer)), 0, 2);
            panel = Mathf.Clamp(Mathf.RoundToInt(Number(p, 4, panel)), 0, 1);
            map = Mathf.Clamp(Mathf.RoundToInt(Number(p, 5, map)), 0, 1);
            PlayerPrefs.SetFloat(SenseKey, sense);
            PlayerPrefs.SetFloat(DeadKey, dead);
            PlayerPrefs.SetInt(RumbleKey, rumble ? 1 : 0);
            PlayerPrefs.SetInt(SteerKey, steer);
            PlayerPrefs.SetInt(PanelKey, panel);
            PlayerPrefs.SetInt(MapKey, map);
            PlayerPrefs.Save();
            if (steer == (int)TouchSteer.Tilt && GraphicsQuality.IsMobile) Immersion.AskTilt();
        }

        static float Number(string[] p, int i, float otherwise)
        {
            float v;
            return i < p.Length && float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) ? v : otherwise;
        }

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
