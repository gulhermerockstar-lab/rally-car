using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>
    /// Painel da corrida, controles de toque, tela de carregamento e o aviso "Gire o celular". Os menus ficam em Menus.cs.
    /// A tela de referência tem 1080 de altura; a largura cresce de 16:9 até 21:9.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public RaceManager Race;
        public PlayerInput PlayerInput;
        public GraphicsQuality Quality;
        public Font Bold;
        public Font Black;

        static readonly Vector2 TopLeft = new Vector2(0f, 1f), Top = new Vector2(0.5f, 1f), TopRight = Vector2.one, Bottom = new Vector2(0.5f, 0f);
        static readonly Vector2 BottomLeft = Vector2.zero, BottomRight = new Vector2(1f, 0f), Center = new Vector2(0.5f, 0.5f), Left = new Vector2(0f, 0.5f), Right = new Vector2(1f, 0.5f);
        /// <summary>Fim da escala do painel simples.</summary>
        float TopRpm = 9000f;
        GameObject help;
        Dials dials;
        bool dialsSmall;
        int panelKind = -1;
        RectTransform simple, damageRect, draftRect, helpRect, wheelBox, arrowLeft, arrowRight, levelBox;

        UiKit ui;
        Menus menus;
        TouchLayout layout;
        RectTransform safe, panel, touch, rotate, centerText, loading, loadingLevel, limitMark, raceBox, timeBox;
        Text driftPoints, driftTimes;
        readonly Text[] tags = new Text[4]; // até 4 pessoas em uma sala
        int lastDrift = -1, lastTimes = -1;
        Text position, field, lap, checkpoint, time, best, speed, gear, rpm, mode, limit, big, message, warning, fps, loadingText;
        HudPlate rpmBar, badge;
        RectTransform raceBar, messageBox, warningBox;
        GameObject countBox;
        int lastBar = -1;
        MiniMap map;
        float messageTime;
        bool touching;
        RaceState shown = (RaceState)(-1);
        MapInfo shownMap;
        int lastSpeed = -1, lastGear = -9, lastRpm = -1, lastPosition = -1, lastLap = -1, lastCheckpoint = -1, lastTime = -1, lastLimit = -1, lastCount = -1, lastMode = -1, lastRacers = -1;
        float lastBest = -1f, nextMeter;

        void Start()
        {
            ui = new UiKit(Bold, Black);
            GameObject o = new GameObject("Interface", typeof(RectTransform));
            Canvas canvas = o.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = o.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            o.AddComponent<GraphicRaycaster>();

            if (EventSystem.current == null)
            {
                GameObject e = new GameObject("Eventos");
                EventSystem.current = e.AddComponent<EventSystem>();
                // Este módulo entende vários dedos ao mesmo tempo.
                InputSystemUIInputModule module = e.AddComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
                module.pointerBehavior = UIPointerBehavior.SingleMouseOrPenButMultiTouchAndTrack;
                // Setas e controle nos menus são tratados em MenusFocus.cs.
                EventSystem.current.sendNavigationEvents = false;
            }

            safe = UiKit.Fill("Area segura", o.transform);
            safe.gameObject.AddComponent<SafeArea>();
            touching = GraphicsQuality.IsMobile;
            BuildPanel();
            BuildTouch();
            menus = gameObject.AddComponent<Menus>();
            menus.Setup(ui, safe, Race, Quality, layout, touching);
            ControlSettings.Join();
            BuildLoading(o.transform);
            BuildRotate(o.transform);
            Race.Message += Show;
            new GameObject("Som do lugar").AddComponent<SoundScape>().Setup(Race);
        }

        void OnDestroy() { if (Race != null) Race.Message -= Show; }

        void Show(string text)
        {
            Write(message, messageBox, text);
            messageTime = 2f;
        }

        // ------------------------------------------------------------ painel da corrida
        void BuildPanel()
        {
            // Atrás de tudo: arrastar fora dos botões gira a câmera.
            RectTransform free = UiKit.Fill("Girar câmera", safe);
            ui.Box(free, null, new Color(0f, 0f, 0f, 0f), true);
            free.gameObject.AddComponent<LookArea>();
            look = free.gameObject;
            panel = UiKit.Fill("Painel", safe);

            raceBox = UiKit.Rect("Posicao", panel, TopLeft, 36f, -30f, 372f, 136f);
            HudPlate.On(raceBox, HudPlate.Ink, 26f, false);
            RectTransform p = UiKit.Rect("Lugar", raceBox, Left, 12f, 0f, 142f, 112f);
            badge = HudPlate.On(p, BadgeFill, 20f, false);
            position = ui.Label(UiKit.Rect("P", p, Center, 0f, 13f, 142f, 90f), "P4", 86, UiKit.Paper, TextAnchor.MiddleCenter, true);
            field = ui.Label(UiKit.Rect("De", p, Bottom, 0f, 7f, 142f, 28f), "", 26, UiKit.Soft, TextAnchor.MiddleCenter, true);
            lap = ui.Label(UiKit.Rect("Volta", raceBox, TopLeft, 174f, -14f, 190f, 42f), "", 39, UiKit.Paper, TextAnchor.MiddleLeft, true);
            checkpoint = ui.Label(UiKit.Rect("Checkpoint", raceBox, TopLeft, 174f, -58f, 190f, 36f), "", 31, UiKit.Soft, TextAnchor.MiddleLeft, false);
            RectTransform road = UiKit.Rect("Percurso", raceBox, TopLeft, 174f, -103f, 180f, 12f);
            HudPlate.On(road, new Color(1f, 1f, 1f, 0.16f), 6f, false).Width = 0f;
            raceBar = UiKit.Fill("Andou", road);
            HudPlate.On(raceBar, UiKit.Amber, 6f, false).Width = 0f;

            timeBox = UiKit.Rect("Tempo", panel, Top, 0f, -30f, 344f, 136f);
            HudPlate.On(timeBox, HudPlate.Ink, 26f, false);
            time = ui.Label(UiKit.Rect("Cronometro", timeBox, Top, 0f, -10f, 344f, 76f), "0:00.00", 74, UiKit.Paper, TextAnchor.MiddleCenter, true);
            HudPlate.On(UiKit.Rect("Divisa", timeBox, Bottom, 0f, 47f, 296f, 2.4f), HudPlate.Rim, 1f, false).Width = 0f;
            best = ui.Label(UiKit.Rect("Melhor", timeBox, Bottom, 0f, 8f, 320f, 36f), "", 30, UiKit.Soft, TextAnchor.MiddleCenter, false);

            dials = gameObject.AddComponent<Dials>();
            dials.Build(ui, panel, touching);
            dialsSmall = touching;
            // Painel simples: só os números e a barra de giro.
            RectTransform c = simple = UiKit.Rect("Velocidade", panel, BottomRight, -36f, 28f, SimpleWide, 176f);
            // Camadas separadas: o que muda todo quadro não obriga a refazer o resto da interface.
            c.gameObject.AddComponent<Canvas>();
            HudPlate.On(c, HudPlate.Ink, 26f, false);
            speed = ui.Label(UiKit.Rect("Kmh", c, Left, 20f, 14f, 210f, 120f), "0", 124, UiKit.Paper, TextAnchor.MiddleRight, true);
            ui.Label(UiKit.Rect("Unidade", c, Left, 244f, -14f, 90f, 40f), "km/h", 34, UiKit.Soft, TextAnchor.MiddleLeft, false);
            gear = ui.Label(UiKit.Rect("Marcha", c, new Vector2(1f, 0.5f), -24f, 30f, 96f, 110f), "1", 112, UiKit.Amber, TextAnchor.MiddleRight, true);
            mode = ui.Label(UiKit.Rect("Modo", c, TopLeft, 244f, -30f, 100f, 40f), "", 30, UiKit.Soft, TextAnchor.MiddleLeft, false);
            RectTransform bar = UiKit.Rect("Giro", c, Bottom, 0f, 16f, 426f, 18f);
            HudPlate.On(bar, new Color(1f, 1f, 1f, 0.16f), 9f, false).Width = 0f;
            rpmBar = HudPlate.On(UiKit.Fill("Barra", bar), UiKit.Paper, 9f, false);
            rpmBar.Width = 0f;
            limitMark = UiKit.Fill("Limite", bar);
            HudPlate.On(limitMark, UiKit.Red, 2f, false).Width = 0f;
            rpm = ui.Label(UiKit.Rect("RPM", c, new Vector2(1f, 0f), -20f, 40f, 200f, 30f), "", 26, UiKit.Soft, TextAnchor.MiddleRight, false);
            limit = ui.Label(UiKit.Rect("Acelerador", c, BottomLeft, 20f, 36f, 220f, 30f), "", 26, UiKit.Amber, TextAnchor.MiddleLeft, false);

            centerText = UiKit.Rect("Avisos", panel, Center, 0f, 0f, 1200f, 600f);
            RectTransform count = UiKit.Rect("Largada", centerText, Center, 0f, 130f, 300f, 300f);
            HudPlate.On(count, HudPlate.Ink, 150f, false).Border(UiKit.Amber, 7f);
            big = ui.Label(UiKit.Rect("Contagem", count, Center, 0f, 4f, 300f, 300f), "", 230, UiKit.Paper, TextAnchor.MiddleCenter, true);
            countBox = count.gameObject;
            countBox.SetActive(false);
            messageBox = Notice("Mensagem", 245f, HudPlate.Ink, HudPlate.Rim, out message);
            warningBox = Notice("Contramao", 150f, new Color(0.62f, 0.09f, 0.05f, 0.86f), new Color(1f, 0.72f, 0.66f, 0.9f), out warning);
            Write(warning, warningBox, "CONTRAMÃO");
            // Aparece só quando o carro está preso, longe da pista, capotado ou na contramão.
            RectTransform back = UiKit.Rect("Voltar", panel, Bottom, 0f, 226f, 520f, 120f);
            helpText = ui.Button(back, "VOLTAR À PISTA", 54, UiKit.Red, UiKit.Paper, delegate { TouchPad.Respawn = true; });
            helpRect = back;
            help = back.gameObject;
            help.SetActive(false);

            RectTransform d = UiKit.Rect("Drift", panel, Top, 0f, -178f, 520f, 150f);
            d.gameObject.AddComponent<Canvas>();
            driftPoints = ui.Label(UiKit.Rect("Pontos", d, Top, 0f, 0f, 520f, 96f), "", 92, UiKit.Amber, TextAnchor.MiddleCenter, true);
            driftTimes = ui.Label(UiKit.Rect("Vezes", d, Top, 0f, -92f, 520f, 46f), "", 40, UiKit.Paper, TextAnchor.MiddleCenter, true);
            UiKit.Shade(driftPoints); UiKit.Shade(driftTimes);

            // Gamertag em cima de cada jogador da sala.
            RectTransform names = UiKit.Fill("Gamertags", panel);
            names.gameObject.AddComponent<Canvas>();
            for (int i = 1; i < 4; i++)
            {
                RectTransform r = UiKit.Rect("Gamertag", names, Center, 0f, 0f, 400f, 44f);
                r.anchorMin = r.anchorMax = Vector2.zero;
                tags[i] = ui.Label(r, "", 34, UiKit.Paper, TextAnchor.MiddleCenter, true);
                UiKit.Shade(tags[i]);
                tags[i].enabled = false;
            }

            RectTransform m = UiKit.Rect("Mapa", panel, TopLeft, 36f, -182f, 244f, 244f);
            m.gameObject.AddComponent<Canvas>();
            map = m.gameObject.AddComponent<MiniMap>();
            map.Setup(ui, Race);
            // No passeio, tocar no mapa pequeno abre o grande.
            m.gameObject.AddComponent<GraphicRaycaster>();
            RectTransform open = UiKit.Fill("Abrir mapa", m);
            TapButton tap = open.gameObject.AddComponent<TapButton>();
            tap.Graphic = HudPlate.On(open, new Color(1f, 1f, 1f, 0f), 122f, true).Border(Color.clear, 2.4f);
            tap.Idle = new Color(1f, 1f, 1f, 0f);
            tap.Active = new Color(1f, 1f, 1f, 0.35f);
            tap.Pressed = delegate { TouchPad.Map = true; };
            RectTransform tip = UiKit.Rect("Aba", open, Bottom, 0f, -14f, 176f, 42f);
            HudPlate.On(tip, UiKit.Solid, 21f, false);
            ui.Label(UiKit.Fill("Nome", tip), touching ? "TOQUE: MAPA" : "MAPA (M)", 25, UiKit.Paper, TextAnchor.MiddleCenter, true);
            openMap = open.gameObject;
            BuildDamage();
            RectTransform v = UiKit.Rect("Vacuo", panel, Bottom, 322f, 28f, 130f, 176f);
            v.gameObject.AddComponent<Canvas>();
            HudPlate.On(v, HudPlate.Ink, 24f, false);
            ui.Label(UiKit.Rect("Nome", v, Bottom, 0f, 10f, 130f, 34f), "VÁCUO", 28, UiKit.Paper, TextAnchor.MiddleCenter, true);
            RectTransform tube = UiKit.Rect("Tubo", v, Top, 0f, -16f, 34f, 110f);
            HudPlate.On(tube, new Color(1f, 1f, 1f, 0.14f), 12f, false);
            draftLevel = UiKit.Fill("Nivel", tube);
            HudPlate.On(draftLevel, new Color(0.35f, 0.78f, 1f, 1f), 12f, false).Width = 0f;
            draftRect = v;
            draftBox = v.gameObject;
            draftBox.SetActive(false);
            fps = ui.Label(UiKit.Rect("FPS", panel, TopLeft, 42f, -452f, 420f, 30f), "", 24, UiKit.Soft, TextAnchor.MiddleLeft, false);
        }

        const float SimpleWide = 470f;
        static readonly Color BadgeFill = new Color(0.16f, 0.21f, 0.29f, 0.85f);

        /// <summary>Aviso no meio da tela, em uma caixa do tamanho do texto.</summary>
        RectTransform Notice(string name, float y, Color fill, Color edge, out Text text)
        {
            RectTransform r = UiKit.Rect(name, centerText, Center, 0f, y, 400f, 104f);
            HudPlate.On(r, fill, 30f, false).Border(edge, 2.8f);
            text = ui.Label(UiKit.Fill("Texto", r), "", 64, UiKit.Paper, TextAnchor.MiddleCenter, true);
            r.gameObject.SetActive(false);
            return r;
        }

        static void Write(Text text, RectTransform box, string words)
        {
            text.text = words;
            box.sizeDelta = new Vector2(text.preferredWidth + 84f, box.sizeDelta.y);
        }

        // ------------------------------------------------------------ estrago
        GameObject openMap, damageBox, look, draftBox;
        RectTransform draftLevel;
        Text helpText;
        readonly HudPlate[] tyres = new HudPlate[4];
        HudPlate motor;
        int lastDamage = -1;
        static readonly Color Good = new Color(0.30f, 0.78f, 0.46f, 1f);

        /// <summary>Carro visto de cima: quatro rodas e o motor, de verde a vermelho. Só aparece quando algo quebrou.</summary>
        void BuildDamage()
        {
            RectTransform d = UiKit.Rect("Estrago", panel, Bottom, -322f, 28f, 130f, 176f);
            HudPlate.On(d, HudPlate.Ink, 24f, false);
            HudPlate.On(UiKit.Rect("Lataria", d, Center, 0f, 0f, 50f, 136f), new Color(1f, 1f, 1f, 0.16f), 17f, false).Border(new Color(0.90f, 0.95f, 1f, 0.70f), 2.6f);
            HudPlate.On(UiKit.Rect("Vidro", d, Center, 0f, 4f, 34f, 20f), new Color(0.90f, 0.95f, 1f, 0.50f), 7f, false).Width = 0f;
            HudPlate.On(UiKit.Rect("Vidro de trás", d, Center, 0f, -42f, 32f, 14f), new Color(0.90f, 0.95f, 1f, 0.35f), 6f, false).Width = 0f;
            motor = HudPlate.On(UiKit.Rect("Motor", d, Center, 0f, 41f, 34f, 34f), Good, 9f, false);
            for (int i = 0; i < 4; i++) tyres[i] = HudPlate.On(UiKit.Rect("Roda", d, Center, i % 2 == 0 ? -38f : 38f, i < 2 ? 42f : -42f, 17f, 38f), Good, 7f, false);
            damageRect = d;
            damageBox = d.gameObject;
            damageBox.SetActive(false);
        }

        void DraftLevel(CarController car)
        {
            bool on = car.Draft > 0.08f;
            if (draftBox.activeSelf != on) draftBox.SetActive(on);
            if (on) draftLevel.anchorMax = new Vector2(1f, Mathf.Round(car.Draft * 22f) / 22f);
        }

        void DamageNumbers(CarController car)
        {
            DraftLevel(car);
            int now = car.Damage;
            if (now == lastDamage) return;
            lastDamage = now;
            bool any = car.Broken || car.Health < 0.85f;
            if (damageBox.activeSelf != any) damageBox.SetActive(any);
            motor.color = car.Health > 0.5f ? Color.Lerp(UiKit.Amber, Good, car.Health * 2f - 1f) : Color.Lerp(UiKit.Red, UiKit.Amber, car.Health * 2f);
            for (int i = 0; i < 4; i++) tyres[i].color = car.Tyres[i] == CarController.Tyre.Fine ? Good : car.Tyres[i] == CarController.Tyre.Burst ? UiKit.Amber : UiKit.Red;
            string what = car.Broken ? Race.Free ? "RESTAURAR" : "RESTAURAR NO CHECKPOINT" : "VOLTAR À PISTA";
            if (helpText.text != what) { helpText.text = what; helpText.fontSize = what.Length > 16 ? 40 : 54; }
        }

        // ------------------------------------------------------------ controles de toque
        void BuildTouch()
        {
            touch = UiKit.Fill("Toque", safe);
            touch.gameObject.AddComponent<Canvas>();
            touch.gameObject.AddComponent<GraphicRaycaster>();
            layout = touch.gameObject.AddComponent<TouchLayout>();
            // Volante à esquerda.
            RectTransform w = UiKit.Rect("Volante", touch, BottomLeft, 48f, 40f, 430f, 430f);
            HudPlate.On(w, new Color(0.03f, 0.05f, 0.085f, 0.30f), 215f, true).Border(Color.clear, 2.4f);
            RectTransform rim = UiKit.Fill("Aro", w);
            Sketch.On<HudWheel>(rim);
            TouchWheel wheel = w.gameObject.AddComponent<TouchWheel>();
            wheel.Rim = rim;
            layout.Add("VOLANTE", w);
            wheelBox = w;
            // Setas no lugar do volante, para quem prefere.
            TouchArrows arrows = touch.gameObject.AddComponent<TouchArrows>();
            arrowLeft = Arrow("ESQUERDA", HudSign.Left, 40f, delegate (float v) { arrows.Left = v; });
            arrowRight = Arrow("DIREITA", HudSign.Right, 282f, delegate (float v) { arrows.Right = v; });
            // Celular como volante: só um botão, que faz da posição de agora o "reto".
            levelBox = UiKit.Rect("NIVELAR", touch, BottomLeft, 48f, 40f, 210f, 110f);
            TiltSteer tilt = levelBox.gameObject.AddComponent<TiltSteer>();
            TapButton flat = levelBox.gameObject.AddComponent<TapButton>();
            flat.Graphic = Key(levelBox, HudSign.Level, "NIVELAR", 30, 60f);
            flat.Idle = HudPlate.Ink;
            flat.Active = Touched;
            flat.Pressed = tilt.Level;
            layout.Add("NIVELAR", levelBox);
            if (touching && ControlSettings.Steering == TouchSteer.Tilt) Immersion.AskTilt();

            // Acelerador regulável na borda direita.
            RectTransform t = UiKit.Rect("Acelerador", touch, BottomRight, -44f, 40f, 170f, 480f);
            HudPlate.On(t, HudPlate.Ink, 30f, true);
            RectTransform level = UiKit.Fill("Nivel", t);
            level.offsetMin = new Vector2(7f, 7f);
            level.offsetMax = new Vector2(-7f, -7f);
            level.anchorMax = new Vector2(1f, 0.06f);
            HudPlate.On(level, new Color(0.20f, 0.72f, 0.42f, 0.80f), 24f, false).Width = 0f;
            for (int i = 1; i < 4; i++) HudPlate.On(UiKit.Rect("Marca", t, new Vector2(1f, 0.06f + 0.88f * i / 4f), -14f, 0f, i == 2 ? 44f : 28f, 4f), new Color(1f, 1f, 1f, 0.45f), 2f, false).Width = 0f;
            RectTransform knob = UiKit.Rect("Puxador", t, Center, 0f, 0f, 158f, 30f);
            HudPlate.On(knob, UiKit.Paper, 15f, false).Border(new Color(0.03f, 0.05f, 0.085f, 0.45f), 2.4f);
            HudPlate.On(UiKit.Rect("Ranhura", knob, Center, 0f, 0f, 56f, 5f), new Color(0.03f, 0.05f, 0.085f, 0.55f), 2.5f, false).Width = 0f;
            Icon(UiKit.Rect("Pedal", t, Bottom, 0f, 112f, 84f, 84f), HudSign.Gas);
            ui.Label(UiKit.Rect("Nome", t, Bottom, 0f, 56f, 170f, 40f), "ACELERA", 31, UiKit.Paper, TextAnchor.MiddleCenter, true);
            TouchThrottle throttle = t.gameObject.AddComponent<TouchThrottle>();
            throttle.Level = level;
            throttle.Knob = knob;
            layout.Add("ACELERADOR", t);

            // Freio e freio de mão ao lado.
            Hold("FREIO", HudSign.Brake, "FREIO", -238f, 40f, 190f, 230f, new Color(0.93f, 0.20f, 0.13f, 0.85f), 4.5f, delegate (float v) { TouchPad.Brake = v; });
            Hold("FREIO DE MÃO", HudSign.Hand, "FREIO\nDE MÃO", -238f, 290f, 190f, 230f, new Color(1f, 0.62f, 0.12f, 0.90f), 9f, delegate (float v) { TouchPad.Handbrake = v; });
            // Marchas.
            Tap("MARCHA +", HudSign.Plus, "", BottomRight, -452f, 40f + 125f, 120f, 105f, delegate { TouchPad.ShiftUp = true; });
            Tap("MARCHA -", HudSign.Minus, "", BottomRight, -452f, 40f, 120f, 105f, delegate { TouchPad.ShiftDown = true; });
            // Câmera, reposicionar e pausa no alto.
            Tap("PAUSA", HudSign.Pause, "PAUSA", TopRight, -36f, -30f, 150f, 92f, delegate { TouchPad.Pause = true; });
            Tap("CÂMERA", HudSign.Camera, "CÂMERA", TopRight, -200f, -30f, 170f, 92f, delegate { TouchPad.NextCamera = true; });
            Tap("PISTA", HudSign.Back, "PISTA", TopRight, -384f, -30f, 150f, 92f, delegate { TouchPad.Respawn = true; });
        }

        static readonly Color Touched = new Color(0.45f, 0.58f, 0.74f, 0.80f);

        /// <summary>Desenho de um botão de toque: fundo com borda, ícone e nome embaixo.</summary>
        HudPlate Key(RectTransform r, HudSign sign, string text, int size, float icon)
        {
            HudPlate plate = HudPlate.On(r, HudPlate.Ink, 24f, true);
            RectTransform c = plate.Content = UiKit.Fill("Desenho", r);
            int lines = text.Length == 0 ? 0 : text.IndexOf('\n') < 0 ? 1 : 2;
            float words = lines * size * 1.12f, gap = lines > 0 ? size * 0.22f : 0f, whole = icon + gap + words;
            Icon(UiKit.Rect("Icone", c, Center, 0f, (whole - icon) * 0.5f, icon, icon), sign);
            if (lines > 0) ui.Label(UiKit.Rect("Texto", c, Center, 0f, (words - whole) * 0.5f, r.sizeDelta.x, words), text, size, UiKit.Paper, TextAnchor.MiddleCenter, true);
            return plate;
        }

        static void Icon(RectTransform r, HudSign sign)
        {
            HudIcon i = Sketch.On<HudIcon>(r);
            i.Sign = sign;
            i.color = UiKit.Paper;
        }

        void Hold(string label, HudSign sign, string text, float x, float y, float width, float height, Color active, float rise, System.Action<float> changed)
        {
            RectTransform r = UiKit.Rect(label, touch, BottomRight, x, y, width, height);
            HoldButton b = r.gameObject.AddComponent<HoldButton>();
            b.Graphic = Key(r, sign, text, 34, 100f);
            b.Idle = HudPlate.Ink;
            b.Active = active;
            b.Rise = rise;
            b.Changed = changed;
            layout.Add(label, r);
        }

        RectTransform Arrow(string label, HudSign sign, float x, System.Action<float> changed)
        {
            RectTransform r = UiKit.Rect(label, touch, BottomLeft, x, 40f, 226f, 270f);
            HoldButton b = r.gameObject.AddComponent<HoldButton>();
            b.Graphic = Key(r, sign, "", 0, 130f);
            b.Idle = HudPlate.Ink;
            b.Active = Touched;
            b.Rise = 60f; // a suavidade vem do TouchArrows
            b.Changed = changed;
            layout.Add(label, r);
            return r;
        }

        /// <summary>Volante, setas ou inclinação. Sem o sensor funcionando, o volante continua na tela.</summary>
        void SteeringMode()
        {
            TouchSteer want = ControlSettings.Steering;
            if (want == TouchSteer.Tilt && Immersion.Tilt != TiltState.Ready) want = TouchSteer.Wheel;
            Set(wheelBox, want == TouchSteer.Wheel);
            Set(arrowLeft, want == TouchSteer.Buttons);
            Set(arrowRight, want == TouchSteer.Buttons);
            Set(levelBox, want == TouchSteer.Tilt);
        }

        static void Set(RectTransform r, bool on) { if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on); }

        // ------------------------------------------------------------ relógios ou painel simples
        void PanelMode()
        {
            if (dialsSmall != touching)
            {
                // Um computador com tela de toque mostrou os botões: o painel passa para o meio.
                dials.Remove();
                dials = gameObject.AddComponent<Dials>();
                dials.Build(ui, panel, touching);
                dials.Fit(Race.Player);
                dialsSmall = touching;
                panelKind = -1;
            }
            int kind = ControlSettings.SimplePanel ? 0 : touching ? 1 : 2;
            if (kind == panelKind) return;
            panelKind = kind;
            dials.Show(kind != 0);
            Set(simple, kind == 0);
            lastSpeed = lastGear = lastMode = lastRpm = lastLimit = -9;
            // Estrago e vácuo: ao lado do painel no computador; embaixo dele no celular, longe do carro e dos pedais.
            float wide = kind == 0 ? SimpleWide : dials.Size.x, high = kind == 0 ? 176f : dials.Size.y;
            if (touching)
            {
                Place(simple, TopRight, -36f, Dials.Top);
                Place(damageRect, TopRight, -36f, Dials.Top - high - 12f);
                Place(draftRect, TopRight, -178f, Dials.Top - high - 12f);
            }
            else
            {
                Place(simple, BottomRight, -36f, 28f);
                Place(damageRect, BottomRight, -50f - wide, 28f);
                Place(draftRect, BottomRight, -192f - wide, 28f);
            }
            // Em uma tela quase quadrada não cabe entre o volante e as marchas: sobe.
            Place(helpRect, Bottom, 0f, !touching ? 226f : safe.rect.width < 1700f ? 300f : 40f);
        }

        static void Place(RectTransform r, Vector2 anchor, float x, float y)
        {
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = new Vector2(x, y);
        }

        void Tap(string label, HudSign sign, string text, Vector2 anchor, float x, float y, float width, float height, System.Action pressed)
        {
            RectTransform r = UiKit.Rect(label, touch, anchor, x, y, width, height);
            TapButton b = r.gameObject.AddComponent<TapButton>();
            b.Graphic = Key(r, sign, text, 27, text.Length == 0 ? 62f : 44f);
            b.Idle = HudPlate.Ink;
            b.Active = Touched;
            b.Pressed = pressed;
            layout.Add(label, r);
        }

        // ------------------------------------------------------------ carregamento e celular em pé
        void BuildLoading(Transform root)
        {
            loading = UiKit.Fill("Carregando", root);
            HudPlate back = HudPlate.On(loading, new Color(0.03f, 0.05f, 0.085f, 1f), 1f, true);
            back.Width = 0f;
            ui.Label(UiKit.Rect("Aviso", loading, Left, 134f, 132f, 900f, 44f), "CARREGANDO O MAPA", 36, UiKit.Amber, TextAnchor.MiddleLeft, true);
            loadingText = ui.Label(UiKit.Rect("Nome", loading, Left, 130f, 40f, 1200f, 130f), "", 120, UiKit.Paper, TextAnchor.MiddleLeft, true);
            RectTransform bar = UiKit.Rect("Barra", loading, Left, 134f, -64f, 760f, 26f);
            HudPlate.On(bar, new Color(1f, 1f, 1f, 0.10f), 13f, false);
            RectTransform inside = UiKit.Fill("Dentro", bar);
            inside.offsetMin = new Vector2(5f, 5f);
            inside.offsetMax = new Vector2(-5f, -5f);
            loadingLevel = UiKit.Fill("Nivel", inside);
            HudPlate.On(loadingLevel, UiKit.Red, 8f, false).Width = 0f;
            RectTransform note = UiKit.Rect("Dica", loading, Left, 134f, -190f, 1100f, 84f);
            HudPlate.On(note, new Color(0.30f, 0.42f, 0.58f, 0.22f), 22f, false);
            hint = ui.Label(UiKit.Rect("Texto", note, Left, 30f, 0f, 1050f, 60f), "", 34, UiKit.Paper, TextAnchor.MiddleLeft, false);
        }

        Text hint;
        int hinted;
        /// <summary>Uma dica por carregamento, conforme o aparelho.</summary>
        static readonly string[] TouchHints =
        {
            "Arraste um dedo fora dos botões para olhar em volta. Dois toques voltam a câmera.",
            "A altura do dedo no acelerador define a força: saia das curvas com ele pela metade.",
            "Mude o lugar e o tamanho dos botões em OPÇÕES, CONTROLES.",
            "Prefere setas ou inclinar o celular? Troque em OPÇÕES, CONTROLES, DIREÇÃO NA TELA.",
            "Preso ou capotado? O botão PISTA põe o carro de volta na estrada."
        };
        static readonly string[] KeyHints =
        {
            "W acelera, S freia, A e D viram. Espaço puxa o freio de mão.",
            "C troca a câmera. Segure V para ver a frente do carro.",
            "L liga o traçado ideal: verde é acelerar, vermelho é frear.",
            "T troca o câmbio. No manual, E sobe a marcha e Q desce.",
            "Preso ou capotado? R põe o carro de volta na estrada.",
            "Andar colado atrás de outro carro dá velocidade: é o vácuo."
        };

        void BuildRotate(Transform root)
        {
            rotate = UiKit.Fill("Gire o celular", root);
            ui.Box(rotate, null, new Color(0.03f, 0.05f, 0.08f, 1f), true);
            // Em pé, a altura de referência ocupa a tela alta: textos pequenos para caber na largura.
            RectTransform phone = UiKit.Rect("Celular", rotate, Center, 0f, 70f, 150f, 84f);
            HudPlate.On(phone, new Color(0.10f, 0.15f, 0.22f, 1f), 18f, false).Border(UiKit.Paper, 6f);
            ui.Label(UiKit.Rect("Texto", rotate, Center, 0f, -40f, 440f, 60f), "Gire o celular", 54, UiKit.Paper, TextAnchor.MiddleCenter, true);
        }

        // ------------------------------------------------------------ atualização
        void Update()
        {
            bool portrait = Screen.height > Screen.width;
            if (rotate.gameObject.activeSelf != portrait) rotate.gameObject.SetActive(portrait);

            // Mostra os botões ao primeiro toque, mesmo em um computador com tela de toque.
            if (!touching && Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed) { touching = true; shown = (RaceState)(-1); }
            if (Race.State != shown) Switch(Race.State);
            if (shown == RaceState.Loading)
            {
                loadingLevel.anchorMax = new Vector2(Mathf.Max(loadingLevel.anchorMax.x, Race.Loading), 1f);
                return;
            }
            // O editor de controles mostra os botões mesmo fora da corrida.
            bool buttons = layout.Editing || touching && (shown == RaceState.Racing || shown == RaceState.Countdown);
            if (touch.gameObject.activeSelf != buttons) touch.gameObject.SetActive(buttons);
            if (buttons) SteeringMode();
            if (shown != RaceState.Menu) PanelMode();
            if (shown != RaceState.Menu) Refresh();
        }

        void Switch(RaceState s)
        {
            shown = s;
            bool driving = s == RaceState.Racing || s == RaceState.Countdown;
            loading.gameObject.SetActive(s == RaceState.Loading);
            if (s == RaceState.Loading)
            {
                loadingLevel.anchorMax = new Vector2(0f, 1f);
                loadingText.text = MapInfo.All[Race.Going].Name;
                string[] hints = touching ? TouchHints : KeyHints;
                hint.text = hints[hinted++ % hints.Length];
            }
            else if (shownMap != Race.Map) { shownMap = Race.Map; map.Draw(); }
            panel.gameObject.SetActive(driving || s == RaceState.Paused);
            look.SetActive(driving);
            raceBox.gameObject.SetActive(!Race.Free);
            timeBox.gameObject.SetActive(!Race.Free);
            openMap.SetActive(Race.Free);
            lastDamage = -1;
            menus.Show(s);
            if (s == RaceState.Countdown)
            {
                messageTime = 0f;
            }
            // O passeio livre pode passar direto para a corrida, sem contagem.
            if (driving)
            {
                TopRpm = Mathf.Max(9000f, Race.Player.Drivetrain.RedlineRpm * 1.12f);
                float red = Race.Player.Drivetrain.RedlineRpm * 0.93f / TopRpm;
                limitMark.anchorMin = new Vector2(red, 1f);
                limitMark.anchorMax = new Vector2(Race.Player.Drivetrain.RedlineRpm / TopRpm, 1f);
                limitMark.offsetMin = Vector2.zero;
                limitMark.offsetMax = new Vector2(0f, 6f);
                lastLap = lastCheckpoint = lastBar = -1;
                dials.Fit(Race.Player);
            }
        }

        static readonly string[] Numbers = MakeNumbers();
        /// <summary>Textos de 0 a 399 prontos: mudar o velocímetro não cria lixo de memória.</summary>
        static string[] MakeNumbers()
        {
            string[] a = new string[400];
            for (int i = 0; i < a.Length; i++) a[i] = i.ToString();
            return a;
        }

        /// <summary>Só troca o texto quando o número muda: refazer texto todo quadro custa caro no celular.</summary>
        void Refresh()
        {
            CarController car = Race.Player;
            RaceProgress p = Race.PlayerProgress;
            if (ControlSettings.SimplePanel) SimpleNumbers(car);
            else dials.Follow(car, Race.Manual, PlayerInput.ThrottleLimit, Numbers);

            if (!Race.Free) RaceNumbers(p);
            DriftNumbers();
            DamageNumbers(car);
            Gamertags();

            int count = Race.State == RaceState.Countdown && Race.Countdown <= 3f ? Mathf.CeilToInt(Race.Countdown) : 0;
            if (count != lastCount) { lastCount = count; big.text = count > 0 ? Numbers[count] : ""; countBox.SetActive(count > 0); }
            messageTime -= Time.deltaTime;
            if (Race.Waiting) { if (message.text != WaitText) Write(message, messageBox, WaitText); messageTime = 0.2f; }
            bool talk = messageTime > 0f && (Race.State == RaceState.Racing || Race.Waiting);
            Set(messageBox, talk);
            bool lost = Race.NeedsHelp && Race.State == RaceState.Racing;
            if (help.activeSelf != lost) help.SetActive(lost);
            Set(warningBox, Race.WrongWay);

            if (Time.unscaledTime < nextMeter) return;
            nextMeter = Time.unscaledTime + 1f;
            fps.text = !Menus.Meter ? Numbers[Mathf.Clamp(Mathf.RoundToInt(Quality.Fps), 0, 399)] + " FPS"
                : Mathf.RoundToInt(Quality.Fps) + " FPS   " + Quality.FrameMs.ToString("0.0") + " ms   1% " + Quality.WorstMs.ToString("0.0") + " ms\n"
                  + Menus.TierNames[(int)Quality.Tier] + "   resolução " + Mathf.RoundToInt(Quality.Scale * 100f) + "%   economia " + Quality.Relief;
        }

        void SimpleNumbers(CarController car)
        {
            int v = Mathf.Clamp(Mathf.RoundToInt(car.SpeedKmh), 0, 399);
            if (v != lastSpeed) { lastSpeed = v; speed.text = Numbers[v]; }
            int g = car.Drivetrain.Gear;
            if (g != lastGear) { lastGear = g; gear.text = g < 0 ? "R" : g == 0 ? "N" : Numbers[g]; }
            int m = Race.Manual ? 1 : 0;
            if (m != lastMode) { lastMode = m; mode.text = Race.Manual ? "MAN" : "AUT"; }
            float revs = car.DisplayRpm;
            int r = Mathf.RoundToInt(revs / 100f);
            if (r != lastRpm)
            {
                lastRpm = r;
                rpm.text = Thousands(r);
                rpmBar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(revs / TopRpm), 1f);
                Color want = revs > car.Drivetrain.RedlineRpm * 0.93f ? UiKit.Red : UiKit.Paper;
                if (rpmBar.color != want) rpmBar.color = want;
            }
            int l = Mathf.RoundToInt(PlayerInput.ThrottleLimit * 100f);
            if (l != lastLimit) { lastLimit = l; limit.text = l >= 100 ? "" : "ACEL. ATÉ " + l + "%"; }
        }

        const string WaitText = "ESPERANDO OS OUTROS JOGADORES";
        static readonly string[] Times = { "", "DRIFT", "DRIFT  x2", "DRIFT  x3", "DRIFT  x4", "DRIFT  x5" };

        /// <summary>Pontos do drift, de 10 em 10 e no máximo 10 vezes por segundo.</summary>
        void DriftNumbers()
        {
            DriftScore d = Race.Drift;
            bool on = d.Points >= 30f && Race.State == RaceState.Racing;
            if (driftPoints.enabled != on) driftPoints.enabled = on;
            // O nome sai de baixo do aviso, quando os dois aparecem juntos.
            if (driftTimes.enabled != (on && !messageBox.gameObject.activeSelf)) driftTimes.enabled = on && !messageBox.gameObject.activeSelf;
            if (!on) { lastDrift = -1; return; }
            int v = (int)(d.Points / 10f);
            if (v != lastDrift && Time.unscaledTime >= nextDrift)
            {
                nextDrift = Time.unscaledTime + 0.1f;
                lastDrift = v;
                driftPoints.text = (v * 10).ToString();
            }
            if (d.Multiplier != lastTimes) { lastTimes = d.Multiplier; driftTimes.text = Times[Mathf.Clamp(d.Multiplier, 0, 5)]; }
        }

        float nextDrift;

        void Gamertags()
        {
            for (int i = 1; i < 4; i++)
            {
                bool on = Race.Versus && Race.Running(i) && !Race.IsBot(i);
                Vector3 at = on ? Race.World.Eye.WorldToViewportPoint(Race.Cars[i].transform.position + Vector3.up * 2.1f) : Vector3.zero;
                on = on && at.z > 2f && at.z < 160f && at.x > 0f && at.x < 1f && at.y > 0f && at.y < 1f;
                if (tags[i].enabled != on) tags[i].enabled = on;
                if (!on) continue;
                if (tags[i].text != Race.Net.Name(i)) tags[i].text = Race.Net.Name(i);
                tags[i].rectTransform.anchorMin = tags[i].rectTransform.anchorMax = new Vector2(at.x, at.y);
            }
        }

        void RaceNumbers(RaceProgress p)
        {
            if (Race.Position != lastPosition)
            {
                lastPosition = Race.Position;
                position.text = "P" + lastPosition;
                // Na frente, a placa fica dourada.
                badge.color = lastPosition == 1 ? UiKit.Amber : BadgeFill;
                position.color = lastPosition == 1 ? UiKit.Solid : UiKit.Paper;
                field.color = lastPosition == 1 ? new Color(0.03f, 0.05f, 0.085f, 0.75f) : UiKit.Soft;
            }
            if (Race.Racers != lastRacers) { lastRacers = Race.Racers; field.text = lastRacers > 1 ? "DE " + lastRacers : "SOLO"; }
            if (p.Lap != lastLap) { lastLap = p.Lap; lap.text = "VOLTA " + (p.Lap + 1) + "/" + Race.Laps; }
            if (p.NextCheckpoint != lastCheckpoint) { lastCheckpoint = p.NextCheckpoint; checkpoint.text = "CHECK " + p.NextCheckpoint + "/" + (Race.World.Track.Checkpoints.Length - 1); }
            // Décimos durante a corrida; os centésimos aparecem no resultado.
            int t = Mathf.FloorToInt(p.FinishTime * 10f);
            if (t != lastTime) { lastTime = t; time.text = RaceManager.FormatTenths(t); }
            if (Race.BestLap != lastBest) { lastBest = Race.BestLap; best.text = "MELHOR  " + RaceManager.FormatTime(Race.BestLap); }
            // Quanto do percurso já foi, em 60 degraus.
            int done = Mathf.RoundToInt(Mathf.Clamp01(p.Total / (Race.World.Track.Length * Mathf.Max(1, Race.Laps))) * 60f);
            if (done != lastBar) { lastBar = done; raceBar.anchorMax = new Vector2(done / 60f, 1f); raceBar.gameObject.SetActive(done > 1); }
        }

        static readonly string[] rpmTexts = new string[220];
        static string Thousands(int hundreds)
        {
            hundreds = Mathf.Clamp(hundreds, 0, rpmTexts.Length - 1);
            return rpmTexts[hundreds] ?? (rpmTexts[hundreds] = hundreds * 100 + " RPM");
        }
    }
}
