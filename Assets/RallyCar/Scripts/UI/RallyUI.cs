using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>Every screen: title, HUD, on-screen controls, pause and results. Laid out for landscape.</summary>
    public class RallyUI : MonoBehaviour
    {
        const float TachSweep = 0.75f; // share of the full circle

        static readonly Color Ink = Palette.WithAlpha(Palette.Ink, 0.62f);
        static readonly Color White = Palette.CarWhite;
        static readonly Color Muted = Palette.WithAlpha(Palette.CarWhite, 0.72f);

        GameManager game;
        RectTransform safe, title, hud, touch, pause, result;
        Image fader;

        Text raceTime, bestTime, timeLeft, checkpoint, message, drift, gear, speed, mode, throttleText;
        Image tach, throttleFill;
        RectTransform throttleLimit, dial, throttleBox, carDot;
        GameObject throttleMark;
        Minimap minimap;
        Text resultHeading, resultMedal, resultTime, resultDetails;
        Text titleBest, titleGearbox, titleTouch, titleVolume, pauseGearbox, pauseVolume, pauseTouch;
        Button titleFirst, pauseFirst, resultFirst;
        GameObject shiftUpButton, shiftDownButton;
        float messageUntil;
        bool fading;

        public void Setup(GameManager manager)
        {
            game = manager;
            BuildCanvas();
            BuildTitle();
            BuildHud();
            BuildTouch();
            BuildPause();
            BuildResult();

            fader = UiKit.Panel("Fade", transform, Palette.WithAlpha(Palette.Ink, 0f), null);
            UiKit.Stretch(fader.rectTransform);

            game.StateChanged += OnState;
            game.SettingsChanged += RefreshSettings;
            game.CheckpointPassed += (number, gained) =>
                Message("CHECKPOINT " + number + "/" + game.Track.Checkpoints.Length + "   +" + gained.ToString("0") + " s", Palette.Good, 1.8f);
            RefreshSettings();
        }

        // ---------------------------------------------------------------- construction

        void BuildCanvas()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();

            GameObject events = new GameObject("Event System");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();

            safe = UiKit.Stretch(UiKit.Rect("Safe Area", transform));
            safe.gameObject.AddComponent<SafeArea>();
        }

        RectTransform Screen(string label) { return UiKit.Stretch(UiKit.Rect(label, safe)); }

        void BuildTitle()
        {
            title = Screen("Title");
            Text shadow = UiKit.Label("Name Shadow", title, "RALLY CAR", 150, Palette.WithAlpha(Palette.Ink, 0.55f), TextAnchor.MiddleLeft, true);
            UiKit.Pin(shadow.rectTransform, 0f, 0.5f, 127f, 283f, 900f, 170f);
            Text heading = UiKit.Label("Name", title, "RALLY CAR", 150, Palette.Accent, TextAnchor.MiddleLeft, true);
            UiKit.Pin(heading.rectTransform, 0f, 0.5f, 120f, 290f, 900f, 170f);
            Text tag = UiKit.Label("Tagline", title, "RALLY NA NEVE", 38, Palette.Ink, TextAnchor.MiddleLeft, true);
            UiKit.Pin(tag.rectTransform, 0f, 0.5f, 126f, 190f, 900f, 50f);

            titleFirst = MenuButton(title, "CORRER", true, 90f, StartRace, out _);
            MenuButton(title, "", false, 0f, game.ToggleGearbox, out titleGearbox);
            MenuButton(title, "", false, -90f, game.ToggleTouchControls, out titleTouch);
            MenuButton(title, "", false, -180f, game.CycleVolume, out titleVolume);
            titleBest = UiKit.Label("Best", title, "", 32, Palette.Ink, TextAnchor.MiddleLeft, true);
            UiKit.Pin(titleBest.rectTransform, 0f, 0.5f, 126f, -260f, 900f, 50f);

            Image strip = UiKit.Panel("Help Strip", title, Ink, UiKit.Rounded);
            UiKit.Pin(strip.rectTransform, 0.5f, 0f, 0f, 36f, 1680f, 116f);
            Text help = UiKit.Label("Help", strip.transform,
                "W/S acelera e freia   •   A/D vira   •   ESPAÇO freio de mão   •   E/Q sobe e desce marcha   •   T troca o câmbio\n" +
                "RODA DO MOUSE ou Z/X regula o limite do acelerador   •   C câmera   •   R volta à pista   •   ESC pausa   •   Controle: gatilhos analógicos",
                25, White, TextAnchor.MiddleCenter, false);
            help.lineSpacing = 1.3f;
            UiKit.Stretch(help.rectTransform);
        }

        Button MenuButton(RectTransform parent, string caption, bool primary, float y, Action action, out Text text)
        {
            Button b = UiKit.Button(parent, caption, primary, () => { game.PlayClick(); action(); }, out text);
            UiKit.Pin((RectTransform)b.transform, 0f, 0.5f, 120f, y, 560f, 76f);
            return b;
        }

        void BuildHud()
        {
            hud = Screen("HUD");

            Image clock = UiKit.Panel("Clock", hud, Ink, UiKit.Rounded);
            UiKit.Pin(clock.rectTransform, 0f, 1f, 36f, -32f, 330f, 150f);
            raceTime = UiKit.Label("Race Time", clock.transform, "", 56, White, TextAnchor.UpperLeft, true);
            UiKit.Pin(raceTime.rectTransform, 0f, 1f, 24f, -12f, 290f, 64f);
            bestTime = UiKit.Label("Best Time", clock.transform, "", 25, Muted, TextAnchor.UpperLeft, false);
            UiKit.Pin(bestTime.rectTransform, 0f, 1f, 26f, -78f, 290f, 30f);
            checkpoint = UiKit.Label("Checkpoint", clock.transform, "", 25, Muted, TextAnchor.UpperLeft, false);
            UiKit.Pin(checkpoint.rectTransform, 0f, 1f, 26f, -109f, 290f, 30f);

            Image left = UiKit.Panel("Time Left", hud, Ink, UiKit.Rounded);
            UiKit.Pin(left.rectTransform, 0.5f, 1f, 0f, -32f, 210f, 112f);
            Text leftCaption = UiKit.Label("Caption", left.transform, "TEMPO", 20, Muted, TextAnchor.UpperCenter, true);
            UiKit.Pin(leftCaption.rectTransform, 0.5f, 1f, 0f, -10f, 200f, 24f);
            timeLeft = UiKit.Label("Value", left.transform, "", 58, White, TextAnchor.LowerCenter, true);
            UiKit.Pin(timeLeft.rectTransform, 0.5f, 0f, 0f, 8f, 200f, 64f);

            message = UiKit.Label("Message", hud, "", 62, White, TextAnchor.MiddleCenter, true);
            UiKit.Pin(message.rectTransform, 0.5f, 0.5f, 0f, 230f, 1200f, 160f);
            Outlined(message);
            drift = UiKit.Label("Drift", hud, "", 46, Palette.Accent, TextAnchor.MiddleCenter, true);
            UiKit.Pin(drift.rectTransform, 0.5f, 0.5f, 0f, 130f, 900f, 60f);
            Outlined(drift);

            BuildMinimap();
            BuildDial();
        }

        static void Outlined(Text text)
        {
            Outline outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = Palette.WithAlpha(Palette.Ink, 0.75f);
            outline.effectDistance = new Vector2(3f, -3f);
        }

        void BuildMinimap()
        {
            Text caption;
            Button pauseButton = UiKit.Button(hud, "II", false, () => { game.PlayClick(); game.TogglePause(); }, out caption);
            UiKit.Pin((RectTransform)pauseButton.transform, 1f, 1f, -36f, -32f, 84f, 84f);
            NoNavigation(pauseButton);

            Image box = UiKit.Panel("Map", hud, Ink, UiKit.Rounded);
            UiKit.Pin(box.rectTransform, 1f, 1f, -136f, -32f, 250f, 230f);
            RectTransform lines = UiKit.Rect("Stage", box.transform);
            UiKit.Pin(lines, 0.5f, 0.5f, 0f, 0f, 205f, 205f);
            minimap = lines.gameObject.AddComponent<Minimap>();
            minimap.color = Palette.WithAlpha(White, 0.85f);
            minimap.Setup(game.Track);
            Image dot = UiKit.Panel("Car", lines, Palette.CarRed, UiKit.Disc);
            carDot = UiKit.Pin(dot.rectTransform, 0.5f, 0.5f, 0f, 0f, 20f, 20f);
        }

        void BuildDial()
        {
            dial = UiKit.Rect("Dial", hud);
            Image face = UiKit.Panel("Face", dial, Palette.WithAlpha(Palette.Ink, 0.72f), UiKit.Disc);
            UiKit.Stretch(face.rectTransform);
            Image scale = Arc(dial, Palette.WithAlpha(White, 0.18f));
            scale.fillAmount = TachSweep;
            tach = Arc(dial, White);

            gear = UiKit.Label("Gear", dial, "1", 104, White, TextAnchor.MiddleCenter, true);
            UiKit.Pin(gear.rectTransform, 0.5f, 0.5f, 0f, 34f, 200f, 110f);
            speed = UiKit.Label("Speed", dial, "0", 50, White, TextAnchor.MiddleCenter, true);
            UiKit.Pin(speed.rectTransform, 0.5f, 0.5f, 0f, -50f, 200f, 54f);
            Text unit = UiKit.Label("Unit", dial, "km/h", 22, Muted, TextAnchor.MiddleCenter, false);
            UiKit.Pin(unit.rectTransform, 0.5f, 0.5f, 0f, -86f, 200f, 26f);
            mode = UiKit.Label("Mode", dial, "", 22, Palette.Accent, TextAnchor.MiddleCenter, true);
            UiKit.Pin(mode.rectTransform, 0.5f, 0.5f, 0f, -118f, 200f, 26f);

            // Throttle gauge with the adjustable limit mark.
            Image box = UiKit.Panel("Throttle", hud, Ink, UiKit.Rounded);
            throttleBox = box.rectTransform;
            RectTransform well = UiKit.Pin(UiKit.Rect("Well", box.transform), 0.5f, 1f, 0f, -16f, 34f, 208f);
            UiKit.Stretch(UiKit.Panel("Back", well, Palette.WithAlpha(White, 0.16f), null).rectTransform);
            throttleFill = UiKit.Panel("Fill", well, Palette.Good, null);
            UiKit.Stretch(throttleFill.rectTransform);
            Image mark = UiKit.Panel("Limit", well, Palette.Accent, null);
            throttleLimit = mark.rectTransform;
            throttleMark = mark.gameObject;
            throttleLimit.sizeDelta = new Vector2(20f, 6f);
            throttleText = UiKit.Label("Percent", box.transform, "", 22, White, TextAnchor.MiddleCenter, true);
            UiKit.Pin(throttleText.rectTransform, 0.5f, 0f, 0f, 14f, 100f, 28f);
        }

        static Image Arc(Transform parent, Color color)
        {
            Image arc = UiKit.Panel("Arc", parent, color, UiKit.Ring);
            UiKit.Stretch(arc.rectTransform);
            arc.rectTransform.offsetMin = new Vector2(12f, 12f);
            arc.rectTransform.offsetMax = new Vector2(-12f, -12f);
            arc.type = Image.Type.Filled;
            arc.fillMethod = Image.FillMethod.Radial360;
            arc.fillOrigin = (int)Image.Origin360.Bottom;
            arc.fillClockwise = true;
            arc.rectTransform.localEulerAngles = new Vector3(0f, 0f, -360f * (1f - TachSweep) * 0.5f);
            return arc;
        }

        void BuildTouch()
        {
            touch = Screen("Touch Controls");
            RallyInput input = game.Input;

            TouchControl steering = Control("Steering", TouchControl.Kind.Steering, 0f, 0f, 40f, 40f, 560f, 210f, "", input.SetTouchSteer);
            Text arrows = UiKit.Label("Arrows", steering.transform, "◄                              ►", 44, Muted, TextAnchor.MiddleCenter, true);
            UiKit.Stretch(arrows.rectTransform);
            Image knob = UiKit.Panel("Knob", steering.transform, Palette.WithAlpha(White, 0.85f), UiKit.Disc);
            steering.Fill = UiKit.Pin(knob.rectTransform, 0.5f, 0.5f, 0f, 0f, 120f, 120f);
            Control("Handbrake", TouchControl.Kind.Button, 0f, 0f, 40f, 270f, 270f, 130f, "FREIO DE\nMÃO", input.SetTouchHandbrake);

            TouchControl throttle = Control("Throttle", TouchControl.Kind.Pedal, 1f, 0f, -40f, 40f, 190f, 430f, "", input.SetTouchThrottle);
            throttle.Fill = PedalFill(throttle, Palette.Good);
            PedalCaption(throttle, "ACELERA");
            TouchControl brake = Control("Brake", TouchControl.Kind.Pedal, 1f, 0f, -250f, 40f, 170f, 270f, "", input.SetTouchBrake);
            brake.Fill = PedalFill(brake, Palette.CarRed);
            PedalCaption(brake, "FREIA");

            shiftUpButton = Control("Shift Up", TouchControl.Kind.Button, 1f, 0f, -440f, 185f, 150f, 125f, "MARCHA\n+", v => { if (v > 0f) input.PressShiftUp(); }).gameObject;
            shiftDownButton = Control("Shift Down", TouchControl.Kind.Button, 1f, 0f, -440f, 40f, 150f, 125f, "MARCHA\n−", v => { if (v > 0f) input.PressShiftDown(); }).gameObject;
            Control("Camera", TouchControl.Kind.Button, 1f, 1f, -36f, -132f, 84f, 60f, "CÂM", v => { if (v > 0f) input.PressCamera(); });
            Control("Respawn", TouchControl.Kind.Button, 1f, 1f, -36f, -202f, 84f, 60f, "PISTA", v => { if (v > 0f) input.PressRespawn(); });
        }

        TouchControl Control(string label, TouchControl.Kind kind, float ax, float ay, float x, float y, float w, float h, string caption, Action<float> changed)
        {
            Image image = UiKit.Panel(label, touch, Ink, UiKit.Rounded);
            image.raycastTarget = true;
            UiKit.Pin(image.rectTransform, ax, ay, x, y, w, h);
            TouchControl control = image.gameObject.AddComponent<TouchControl>();
            control.Type = kind;
            control.Changed = changed;
            if (kind == TouchControl.Kind.Button) control.Face = image;
            if (caption.Length > 0)
            {
                Text text = UiKit.Label("Caption", image.transform, caption, h < 100f ? 22 : 28, White, TextAnchor.MiddleCenter, true);
                UiKit.Stretch(text.rectTransform);
            }
            return control;
        }

        static RectTransform PedalFill(TouchControl control, Color color)
        {
            Image fill = UiKit.Panel("Fill", control.transform, Palette.WithAlpha(color, 0.75f), null);
            UiKit.Stretch(fill.rectTransform);
            fill.rectTransform.anchorMax = new Vector2(1f, 0f);
            return fill.rectTransform;
        }

        static void PedalCaption(TouchControl control, string caption)
        {
            Text text = UiKit.Label("Caption", control.transform, caption, 28, White, TextAnchor.LowerCenter, true);
            UiKit.Stretch(text.rectTransform).offsetMin = new Vector2(0f, 18f);
        }

        void BuildPause()
        {
            pause = Screen("Pause");
            Scrim(pause);
            Heading(pause, "PAUSA", 300f, White);
            pauseFirst = CentreButton(pause, "CONTINUAR", true, 180f, game.TogglePause, out _);
            CentreButton(pause, "REINICIAR", false, 90f, StartRace, out _);
            CentreButton(pause, "", false, 0f, game.ToggleGearbox, out pauseGearbox);
            CentreButton(pause, "", false, -90f, game.ToggleTouchControls, out pauseTouch);
            CentreButton(pause, "", false, -180f, game.CycleVolume, out pauseVolume);
            CentreButton(pause, "MENU PRINCIPAL", false, -270f, GoToTitle, out _);
        }

        void BuildResult()
        {
            result = Screen("Result");
            Image box = UiKit.Panel("Box", result, Palette.WithAlpha(Palette.Ink, 0.84f), UiKit.Rounded);
            UiKit.Pin(box.rectTransform, 0f, 0.5f, 90f, 0f, 760f, 800f);
            resultHeading = ResultLine(box, "", 62, 40f, White);
            resultMedal = ResultLine(box, "", 40, 130f, Palette.Gold);
            resultTime = ResultLine(box, "", 110, 200f, White);
            resultDetails = ResultLine(box, "", 30, 350f, Muted);
            resultDetails.lineSpacing = 1.3f;
            Text caption;
            resultFirst = UiKit.Button(box.transform, "CORRER DE NOVO", true, () => { game.PlayClick(); StartRace(); }, out caption);
            UiKit.Pin((RectTransform)resultFirst.transform, 0.5f, 0f, 0f, 130f, 640f, 80f);
            Button menu = UiKit.Button(box.transform, "MENU PRINCIPAL", false, () => { game.PlayClick(); GoToTitle(); }, out caption);
            UiKit.Pin((RectTransform)menu.transform, 0.5f, 0f, 0f, 36f, 640f, 80f);
        }

        static Text ResultLine(Image box, string content, int size, float top, Color color)
        {
            Text t = UiKit.Label("Line", box.transform, content, size, color, TextAnchor.UpperLeft, size > 35);
            UiKit.Pin(t.rectTransform, 0f, 1f, 60f, -top, 640f, size * 1.3f);
            return t;
        }

        static void Scrim(RectTransform parent)
        {
            Image scrim = UiKit.Panel("Scrim", parent, Palette.WithAlpha(Palette.Ink, 0.66f), null);
            UiKit.Stretch(scrim.rectTransform);
            scrim.rectTransform.offsetMin = new Vector2(-400f, -400f);
            scrim.rectTransform.offsetMax = new Vector2(400f, 400f);
            scrim.raycastTarget = true;
        }

        static void Heading(RectTransform parent, string content, float y, Color color)
        {
            Text t = UiKit.Label("Heading", parent, content, 90, color, TextAnchor.MiddleCenter, true);
            UiKit.Pin(t.rectTransform, 0.5f, 0.5f, 0f, y, 900f, 110f);
        }

        Button CentreButton(RectTransform parent, string caption, bool primary, float y, Action action, out Text text)
        {
            Button b = MenuButton(parent, caption, primary, y, action, out text);
            UiKit.Pin((RectTransform)b.transform, 0.5f, 0.5f, 0f, y, 620f, 76f);
            return b;
        }

        static void NoNavigation(Button button)
        {
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
        }

        // ---------------------------------------------------------------- transitions

        void StartRace() { Fade(game.StartRace); }
        void GoToTitle() { Fade(game.GoToTitle); }

        void Fade(Action between)
        {
            if (!fading) StartCoroutine(FadeRoutine(between));
        }

        IEnumerator FadeRoutine(Action between)
        {
            fading = true;
            fader.raycastTarget = true;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.15f)
            {
                fader.color = Palette.WithAlpha(Palette.Ink, t);
                yield return null;
            }
            fader.color = Palette.Ink;
            between();
            yield return null;
            for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.15f)
            {
                fader.color = Palette.WithAlpha(Palette.Ink, t);
                yield return null;
            }
            fader.color = Palette.WithAlpha(Palette.Ink, 0f);
            fader.raycastTarget = false;
            fading = false;
        }

        void OnState(RaceState state)
        {
            bool racing = state == RaceState.Countdown || state == RaceState.Running;
            title.gameObject.SetActive(state == RaceState.Title);
            hud.gameObject.SetActive(racing);
            touch.gameObject.SetActive(racing && game.TouchControls);
            pause.gameObject.SetActive(state == RaceState.Paused);
            result.gameObject.SetActive(state == RaceState.Won || state == RaceState.Lost);

            Button first = null;
            if (state == RaceState.Title) first = titleFirst;
            else if (state == RaceState.Paused) first = pauseFirst;
            else if (state == RaceState.Won || state == RaceState.Lost) first = resultFirst;
            // Nothing stays selected while driving, or Space and Enter would press buttons.
            EventSystem.current.SetSelectedGameObject(first == null ? null : first.gameObject);

            if (state == RaceState.Countdown) messageUntil = 0f;
            if (state == RaceState.Running && game.RaceTime <= 0f) Message("VAI!", Palette.Good, 0.9f);
            if (state == RaceState.Won || state == RaceState.Lost) ShowResult(state == RaceState.Won);
            RefreshSettings();
        }

        void ShowResult(bool won)
        {
            float time = game.RaceTime;
            resultHeading.text = won ? "CHEGADA!" : "TEMPO ESGOTADO";
            resultTime.text = won ? UiKit.Clock(time) : game.NextCheckpoint + "/" + game.Track.Checkpoints.Length;
            if (!won) SetMedal("Passe pelos checkpoints para ganhar tempo", Muted);
            else if (time <= GameManager.GoldTime) SetMedal("MEDALHA DE OURO", Palette.Gold);
            else if (time <= GameManager.SilverTime) SetMedal("MEDALHA DE PRATA", Palette.Silver);
            else if (time <= GameManager.BronzeTime) SetMedal("MEDALHA DE BRONZE", Palette.Bronze);
            else SetMedal("SEM MEDALHA", Muted);

            string best = game.BestTime > 0f ? UiKit.Clock(game.BestTime) : "—";
            resultDetails.text = (game.NewRecord ? "NOVO RECORDE!" : "Melhor tempo: " + best)
                + "\nPontos de drift: " + game.DriftScore.ToString("0")
                + "\nOuro " + UiKit.Clock(GameManager.GoldTime) + "   Prata " + UiKit.Clock(GameManager.SilverTime)
                + "\nBronze " + UiKit.Clock(GameManager.BronzeTime);
        }

        void SetMedal(string content, Color color)
        {
            resultMedal.text = content;
            resultMedal.color = color;
            resultMedal.fontSize = content.Length > 24 ? 28 : 40;
        }

        void RefreshSettings()
        {
            string box = "CÂMBIO: " + (game.Manual ? "MANUAL" : "AUTOMÁTICO");
            string screen = "CONTROLES NA TELA: " + (game.TouchControls ? "SIM" : "NÃO");
            string volume = "VOLUME: " + Mathf.RoundToInt(game.Volume * 100f) + "%";
            titleGearbox.text = pauseGearbox.text = box;
            titleTouch.text = pauseTouch.text = screen;
            titleVolume.text = pauseVolume.text = volume;
            mode.text = game.Manual ? "MANUAL" : "AUTO";
            titleBest.text = game.BestTime > 0f ? "Melhor tempo: " + UiKit.Clock(game.BestTime) : "";
            shiftUpButton.SetActive(game.Manual);
            shiftDownButton.SetActive(game.Manual);

            // The dial moves to the centre to make room for the pedals.
            if (game.TouchControls)
            {
                UiKit.Pin(dial, 0.5f, 0f, 60f, 24f, 280f, 280f);
                UiKit.Pin(throttleBox, 0.5f, 0f, -150f, 24f, 90f, 272f);
            }
            else
            {
                UiKit.Pin(dial, 1f, 0f, -36f, 32f, 300f, 300f);
                UiKit.Pin(throttleBox, 1f, 0f, -356f, 44f, 90f, 272f);
            }
            throttleMark.SetActive(!game.TouchControls);
        }

        void Message(string content, Color color, float seconds)
        {
            message.text = content;
            message.color = color;
            message.fontSize = 62;
            messageUntil = Time.time + seconds;
        }

        // ---------------------------------------------------------------- live values

        void Update()
        {
            if (game == null || !hud.gameObject.activeSelf) return;
            CarController car = game.Car;
            Drivetrain box = car.Model.Drivetrain;

            raceTime.text = UiKit.Clock(game.RaceTime);
            bestTime.text = game.BestTime > 0f ? "Melhor  " + UiKit.Clock(game.BestTime) : "Ouro  " + UiKit.Clock(GameManager.GoldTime);
            checkpoint.text = "Checkpoint  " + game.NextCheckpoint + "/" + game.Track.Checkpoints.Length;
            timeLeft.text = game.TimeLeft.ToString("0.0");
            bool urgent = game.TimeLeft < 10f;
            timeLeft.color = urgent ? Palette.Mix(Palette.CarRed, White, Mathf.PingPong(Time.time * 3f, 1f) * 0.6f) : White;

            gear.text = box.Gear < 0 ? "R" : box.Gear == 0 ? "N" : box.Gear.ToString();
            speed.text = Mathf.RoundToInt(car.SpeedKmh).ToString();
            tach.fillAmount = Mathf.Clamp01(box.Rpm / (Drivetrain.RedlineRpm + 300f)) * TachSweep;
            bool redline = box.Rpm > 6400f;
            tach.color = redline ? Palette.CarRed : White;
            gear.color = redline && game.Manual ? Palette.Accent : White;

            float pedal = Mathf.Clamp01(car.ThrottleApplied);
            throttleFill.rectTransform.anchorMax = new Vector2(1f, pedal);
            float limit = game.Input.ThrottleLimit;
            throttleLimit.anchorMin = new Vector2(0f, limit);
            throttleLimit.anchorMax = new Vector2(1f, limit);
            throttleText.text = Mathf.RoundToInt((game.TouchControls ? pedal : limit) * 100f) + "%";

            carDot.anchoredPosition = minimap.ToMap(car.transform.position);

            if (game.State == RaceState.Countdown)
            {
                message.fontSize = 200;
                message.color = White;
                message.text = game.CountdownLeft > 3f ? "" : Mathf.CeilToInt(game.CountdownLeft).ToString();
            }
            else if (Time.time > messageUntil)
            {
                message.text = "";
            }

            drift.text = game.CurrentDrift > 20f ? "DRIFT  " + game.CurrentDrift.ToString("0") : "";
        }
    }
}
