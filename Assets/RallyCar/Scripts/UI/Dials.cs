using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>
    /// Painel de relógios: conta-giros com a marcha no centro, luzes de troca e temperatura; velocímetro com o número no centro
    /// e o estado do carro. No computador fica no canto direito de baixo; no celular, menor, embaixo dos botões do alto, para não
    /// cobrir o carro nem os pedais.
    /// O fundo, os textos e os ponteiros ficam em camadas separadas: girar um ponteiro não refaz o resto.
    /// </summary>
    public class Dials : MonoBehaviour
    {
        const float Gap = 14f;
        /// <summary>No celular, a partir do alto: logo embaixo de PISTA, CÂMERA e PAUSA.</summary>
        public const float Top = -138f;
        static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        static readonly Color Cool = new Color(0.40f, 0.76f, 1f, 1f), Good = new Color(0.30f, 0.82f, 0.50f, 1f);

        UiKit ui;
        RectTransform root, leftDial, rightDial, rpmNeedle, speedNeedle;
        ClockFace rpmFace, speedFace;
        ClockFill rpmFill, speedFill;
        DialLevel heat, state;
        ShiftLights lights;
        Text gear, mode, speed, heatText, stateText, limit;
        readonly List<Text> rpmMarks = new List<Text>(), speedMarks = new List<Text>();
        readonly Coolant water = new Coolant();
        float size, topRpm = 8000f, topSpeed = 240f, rpmShown, speedShown;
        int lastSpeed = -1, lastGear = -9, lastMode = -1, lastHeat = -1, lastState = -1, lastLimit = -1;

        /// <summary>Tamanho do conjunto na tela de referência.</summary>
        public Vector2 Size { get { return new Vector2(size * 2f + Gap, size); } }

        public void Build(UiKit kit, Transform parent, bool phone)
        {
            ui = kit;
            size = phone ? 210f : 296f;
            root = phone ? UiKit.Rect("Relogios", parent, Vector2.one, -36f, Top, Size.x, size) : UiKit.Rect("Relogios", parent, new Vector2(1f, 0f), -36f, 28f, Size.x, size);
            root.gameObject.AddComponent<Canvas>();
            leftDial = UiKit.Rect("Conta-giros", root, new Vector2(0f, 0.5f), 0f, 0f, size, size);
            rightDial = UiKit.Rect("Velocimetro", root, new Vector2(1f, 0.5f), 0f, 0f, size, size);
            rpmFace = Sketch.On<ClockFace>(leftDial);
            speedFace = Sketch.On<ClockFace>(rightDial);

            int small = Mathf.RoundToInt(phone ? 28f : 29f);
            gear = Number("Marcha", leftDial, 0.012f, phone ? 86 : 118, UiKit.Amber, true);
            mode = Number("Modo", leftDial, -0.20f, small, UiKit.Soft, false);
            heatText = Number("Temperatura", leftDial, -0.345f, small, UiKit.Paper, false);
            speed = Number("Kmh", rightDial, 0.045f, phone ? 72 : 94, UiKit.Paper, true);
            Number("Unidade", rightDial, -0.17f, small, UiKit.Soft, false).text = "KM/H";
            stateText = Number("Estado", rightDial, -0.345f, small, UiKit.Paper, false);
            limit = ui.Label(UiKit.Rect("Acelerador", root, new Vector2(0.5f, 1f), 0f, 40f, 300f, 32f), "", 28, UiKit.Amber, TextAnchor.MiddleCenter, false);
            if (phone) limit.rectTransform.anchoredPosition = new Vector2(0f, -size - 6f);
            UiKit.Shade(limit);

            RectTransform moving = UiKit.Fill("Ponteiros", root);
            moving.gameObject.AddComponent<Canvas>();
            RectTransform left = UiKit.Rect("Giro", moving, new Vector2(0f, 0.5f), 0f, 0f, size, size), right = UiKit.Rect("Velocidade", moving, new Vector2(1f, 0.5f), 0f, 0f, size, size);
            heat = Sketch.On<DialLevel>(UiKit.Fill("Agua", left));
            state = Sketch.On<DialLevel>(UiKit.Fill("Carro", right));
            lights = Sketch.On<ShiftLights>(UiKit.Fill("Luzes", left));
            rpmFill = Sketch.On<ClockFill>(UiKit.Fill("Faixa", left));
            rpmFill.Cool = UiKit.Amber;
            speedFill = Sketch.On<ClockFill>(UiKit.Fill("Faixa", right));
            speedFill.Cool = new Color(0.62f, 0.84f, 1f, 1f);
            rpmNeedle = UiKit.Rect("Ponteiro", left, Center, 0f, 0f, size, size);
            speedNeedle = UiKit.Rect("Ponteiro", right, Center, 0f, 0f, size, size);
            Sketch.On<ClockNeedle>(rpmNeedle);
            Sketch.On<ClockNeedle>(speedNeedle);
        }

        /// <param name="y">Altura em relação ao centro, em partes do diâmetro.</param>
        Text Number(string name, RectTransform dial, float y, int font, Color c, bool heavy)
        {
            return ui.Label(UiKit.Rect(name, dial, Center, 0f, y * size, size * 0.52f, font * 1.1f), "", font, c, TextAnchor.MiddleCenter, heavy);
        }

        public void Show(bool on) { if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on); }
        public void Remove() { Destroy(root.gameObject); Destroy(this); }

        /// <summary>Carro novo ou largada: acerta as escalas.</summary>
        public void Fit(CarController car)
        {
            water.Reset();
            float red = car.Drivetrain.RedlineRpm, fast = car.Spec.TopSpeedKmh;
            int thousands = Mathf.CeilToInt(red * 1.06f / 1000f), step = thousands > 10 ? 2 : 1, parts = Mathf.CeilToInt((float)thousands / step);
            topRpm = parts * step * 1000f;
            rpmFace.Set(parts, 2, red * 0.93f / topRpm);
            rpmFill.Limit(red * 0.93f / topRpm);
            Marks(rpmMarks, leftDial, parts, step);
            // Sempre seis partes; a escala cresce com a velocidade máxima do carro.
            int each = 30;
            while (each * 6 < fast * 1.06f) each += 10;
            topSpeed = each * 6f;
            speedFace.Set(6, each % 20 == 0 ? 4 : 2, 2f);
            Marks(speedMarks, rightDial, 6, each);
        }

        void Marks(List<Text> marks, RectTransform dial, int parts, int each)
        {
            int font = size < 250f ? 25 : 28;
            for (int i = 0; i <= parts || i < marks.Count; i++)
            {
                if (i == marks.Count) marks.Add(ui.Label(UiKit.Rect("Marca", dial, Center, 0f, 0f, 60f, 32f), "", font, UiKit.Paper, TextAnchor.MiddleCenter, false));
                marks[i].enabled = i <= parts;
                if (i > parts) continue;
                float a = Mathf.Lerp(-DialFace.Sweep, DialFace.Sweep, (float)i / parts) * Mathf.Deg2Rad, r = size * 0.5f * (each >= 10 ? 0.615f : 0.645f);
                marks[i].rectTransform.anchoredPosition = new Vector2(Mathf.Sin(a) * r, Mathf.Cos(a) * r);
                // No relógio pequeno, números de três algarismos só um sim, um não.
                marks[i].text = size < 250f && each >= 10 && i % 2 == 1 ? "" : (i * each).ToString();
            }
        }

        public void Follow(CarController car, bool manual, float throttleLimit, string[] numbers)
        {
            float dt = Time.deltaTime, revs = car.DisplayRpm, redline = car.Drivetrain.RedlineRpm;
            float ease = 1f - Mathf.Exp(-dt * 22f);
            rpmShown += (revs - rpmShown) * ease;
            speedShown += (car.SpeedKmh - speedShown) * ease;
            Turn(rpmNeedle, rpmShown / topRpm);
            Turn(speedNeedle, speedShown / topSpeed);
            rpmFill.Set(rpmShown / topRpm);
            speedFill.Set(speedShown / topSpeed);
            lights.Follow(car.Engaged ? revs / redline : 0f, Time.time);

            int v = Mathf.Clamp(Mathf.RoundToInt(car.SpeedKmh), 0, numbers.Length - 1);
            if (v != lastSpeed) { lastSpeed = v; speed.text = numbers[v]; }
            int g = car.Drivetrain.Gear;
            if (g != lastGear) { lastGear = g; gear.text = g < 0 ? "R" : g == 0 ? "N" : numbers[g]; }
            int m = manual ? 1 : 0;
            if (m != lastMode) { lastMode = m; mode.text = manual ? "MAN" : "AUT"; }
            int l = Mathf.RoundToInt(throttleLimit * 100f);
            if (l != lastLimit) { lastLimit = l; limit.text = l >= 100 ? "" : "ACEL. ATÉ " + l + "%"; }

            water.Step(dt, car.EffectiveThrottle, Mathf.Clamp01(revs / redline), car.SpeedKmh, Mathf.Min(car.Health, 1f - 0.75f * car.Overheat));
            int t = Mathf.RoundToInt(water.Degrees);
            if (t != lastHeat)
            {
                lastHeat = t;
                heatText.text = Degrees[Mathf.Clamp(t, 0, Degrees.Length - 1)];
                Color c = t < 76 ? Cool : t < 103 ? Good : t < Coolant.Hot + 4f ? UiKit.Amber : UiKit.Red;
                heatText.color = t < 103 ? UiKit.Paper : c;
                heat.Set((t - Coolant.Cold) / (Coolant.Top - Coolant.Cold), c);
            }
            int h = Mathf.RoundToInt(car.Health * 100f);
            if (h != lastState)
            {
                lastState = h;
                stateText.text = Percent[Mathf.Clamp(h, 0, 100)];
                Color c = h > 70 ? Good : h > 35 ? UiKit.Amber : UiKit.Red;
                stateText.color = h > 70 ? UiKit.Paper : c;
                state.Set(car.Health, c);
            }
        }

        static void Turn(RectTransform needle, float t) { needle.localRotation = Quaternion.Euler(0f, 0f, DialFace.Sweep - 2f * DialFace.Sweep * Mathf.Clamp(t, -0.01f, 1.02f)); }

        /// <summary>Textos prontos: o painel não cria lixo de memória enquanto anda.</summary>
        static readonly string[] Degrees = Ready(140, "°C"), Percent = Ready(101, "%");
        static string[] Ready(int n, string unit)
        {
            string[] a = new string[n];
            for (int i = 0; i < n; i++) a[i] = i + unit;
            return a;
        }
    }
}
