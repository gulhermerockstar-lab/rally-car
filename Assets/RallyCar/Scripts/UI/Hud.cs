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
        static readonly Vector2 BottomLeft = Vector2.zero, BottomRight = new Vector2(1f, 0f), Center = new Vector2(0.5f, 0.5f), Left = new Vector2(0f, 0.5f);
        /// <summary>Fim da escala do conta-giros: cresce nas motos, que giram muito mais.</summary>
        float TopRpm = 9000f;
        GameObject help;

        UiKit ui;
        Menus menus;
        TouchLayout layout;
        RectTransform safe, panel, touch, rotate, centerText, loading, loadingLevel, limitMark, raceBox, timeBox;
        Text driftPoints, driftTimes;
        readonly Text[] tags = new Text[4]; // até 4 pessoas em uma sala
        int lastDrift = -1, lastTimes = -1;
        Text position, field, lap, checkpoint, time, best, speed, gear, rpm, mode, limit, big, message, warning, fps, loadingText;
        Image rpmBar;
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
                e.AddComponent<EventSystem>();
                // Este módulo entende vários dedos ao mesmo tempo.
                InputSystemUIInputModule module = e.AddComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
                module.pointerBehavior = UIPointerBehavior.SingleMouseOrPenButMultiTouchAndTrack;
            }

            safe = UiKit.Fill("Area segura", o.transform);
            safe.gameObject.AddComponent<SafeArea>();
            touching = GraphicsQuality.IsMobile;
            BuildPanel();
            BuildTouch();
            menus = gameObject.AddComponent<Menus>();
            menus.Setup(ui, safe, Race, Quality, layout, touching);
            BuildLoading(o.transform);
            BuildRotate(o.transform);
            Race.Message += Show;
        }

        void OnDestroy() { if (Race != null) Race.Message -= Show; }

        void Show(string text)
        {
            message.text = text;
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

            raceBox = UiKit.Rect("Posicao", panel, TopLeft, 36f, -30f, 330f, 132f);
            ui.Box(raceBox, ui.Panel, UiKit.Ink, false);
            position = ui.Label(UiKit.Rect("P", raceBox, Left, 26f, 0f, 120f, 120f), "P4", 104, UiKit.Paper, TextAnchor.MiddleLeft, true);
            field = ui.Label(UiKit.Rect("De", raceBox, TopLeft, 164f, -92f, 160f, 34f), "", 28, UiKit.Soft, TextAnchor.MiddleLeft, false);
            lap = ui.Label(UiKit.Rect("Volta", raceBox, TopLeft, 164f, -10f, 160f, 40f), "", 36, UiKit.Paper, TextAnchor.MiddleLeft, false);
            checkpoint = ui.Label(UiKit.Rect("Checkpoint", raceBox, TopLeft, 164f, -52f, 160f, 40f), "", 36, UiKit.Soft, TextAnchor.MiddleLeft, false);

            timeBox = UiKit.Rect("Tempo", panel, Top, 0f, -30f, 330f, 132f);
            ui.Box(timeBox, ui.Panel, UiKit.Ink, false);
            time = ui.Label(UiKit.Rect("Cronometro", timeBox, Top, 0f, -10f, 330f, 74f), "0:00.00", 70, UiKit.Paper, TextAnchor.MiddleCenter, true);
            best = ui.Label(UiKit.Rect("Melhor", timeBox, Bottom, 0f, 10f, 330f, 38f), "", 32, UiKit.Soft, TextAnchor.MiddleCenter, false);

            RectTransform c = UiKit.Rect("Velocidade", panel, Bottom, 0f, 28f, 470f, 176f);
            // Camadas separadas: o que muda todo quadro não obriga a refazer o resto da interface.
            c.gameObject.AddComponent<Canvas>();
            ui.Box(c, ui.Panel, UiKit.Ink, false);
            speed = ui.Label(UiKit.Rect("Kmh", c, Left, 20f, 14f, 210f, 120f), "0", 124, UiKit.Paper, TextAnchor.MiddleRight, true);
            ui.Label(UiKit.Rect("Unidade", c, Left, 244f, -14f, 90f, 40f), "km/h", 34, UiKit.Soft, TextAnchor.MiddleLeft, false);
            gear = ui.Label(UiKit.Rect("Marcha", c, new Vector2(1f, 0.5f), -24f, 30f, 96f, 110f), "1", 112, UiKit.Amber, TextAnchor.MiddleRight, true);
            mode = ui.Label(UiKit.Rect("Modo", c, TopLeft, 244f, -30f, 100f, 40f), "", 30, UiKit.Soft, TextAnchor.MiddleLeft, false);
            RectTransform bar = UiKit.Rect("Giro", c, Bottom, 0f, 16f, 430f, 16f);
            ui.Box(bar, null, new Color(1f, 1f, 1f, 0.16f), false);
            rpmBar = ui.Box(UiKit.Fill("Barra", bar), null, UiKit.Paper, false);
            limitMark = UiKit.Fill("Limite", bar);
            ui.Box(limitMark, null, UiKit.Red, false);
            rpm = ui.Label(UiKit.Rect("RPM", c, new Vector2(1f, 0f), -20f, 40f, 200f, 30f), "", 26, UiKit.Soft, TextAnchor.MiddleRight, false);
            limit = ui.Label(UiKit.Rect("Acelerador", c, BottomLeft, 20f, 36f, 220f, 30f), "", 26, UiKit.Amber, TextAnchor.MiddleLeft, false);

            centerText = UiKit.Rect("Avisos", panel, Center, 0f, 0f, 1200f, 600f);
            big = ui.Label(UiKit.Rect("Contagem", centerText, Center, 0f, 130f, 600f, 300f), "", 300, UiKit.Paper, TextAnchor.MiddleCenter, true);
            message = ui.Label(UiKit.Rect("Mensagem", centerText, Center, 0f, 245f, 1200f, 90f), "", 74, UiKit.Paper, TextAnchor.MiddleCenter, true);
            warning = ui.Label(UiKit.Rect("Contramao", centerText, Center, 0f, 150f, 1200f, 90f), "CONTRAMÃO", 74, UiKit.Red, TextAnchor.MiddleCenter, true);
            UiKit.Shade(big); UiKit.Shade(message); UiKit.Shade(warning);
            // Aparece só quando o carro está preso, longe da pista, capotado ou na contramão.
            RectTransform back = UiKit.Rect("Voltar", panel, Bottom, 0f, 226f, 520f, 120f);
            helpText = ui.Button(back, "VOLTAR À PISTA", 54, UiKit.Red, UiKit.Paper, delegate { TouchPad.Respawn = true; });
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

            RectTransform m = UiKit.Rect("Mapa", panel, TopLeft, 36f, -178f, 220f, 220f);
            m.gameObject.AddComponent<Canvas>();
            map = m.gameObject.AddComponent<MiniMap>();
            map.Setup(ui, Race);
            // No passeio, tocar no mapa pequeno abre o grande.
            m.gameObject.AddComponent<GraphicRaycaster>();
            RectTransform open = UiKit.Fill("Abrir mapa", m);
            TapButton tap = open.gameObject.AddComponent<TapButton>();
            tap.Graphic = ui.Box(open, ui.Panel, new Color(1f, 1f, 1f, 0f), true);
            tap.Idle = new Color(1f, 1f, 1f, 0f);
            tap.Active = new Color(1f, 1f, 1f, 0.35f);
            tap.Pressed = delegate { TouchPad.Map = true; };
            Text name = ui.Label(UiKit.Rect("Nome", open, Bottom, 0f, 6f, 210f, 34f), touching ? "TOQUE: MAPA" : "MAPA (M)", 26, UiKit.Paper, TextAnchor.MiddleCenter, true);
            UiKit.Shade(name);
            openMap = open.gameObject;
            BuildDamage();
            RectTransform v = UiKit.Rect("Vacuo", panel, Bottom, 322f, 28f, 130f, 176f);
            v.gameObject.AddComponent<Canvas>();
            ui.Box(v, ui.Panel, UiKit.Ink, false);
            ui.Label(UiKit.Rect("Nome", v, Bottom, 0f, 10f, 130f, 36f), "VÁCUO", 32, UiKit.Paper, TextAnchor.MiddleCenter, true);
            RectTransform tube = UiKit.Rect("Tubo", v, Top, 0f, -14f, 40f, 110f);
            ui.Box(tube, null, new Color(1f, 1f, 1f, 0.16f), false);
            draftLevel = UiKit.Fill("Nivel", tube);
            ui.Box(draftLevel, null, new Color(0.35f, 0.78f, 1f, 1f), false);
            draftBox = v.gameObject;
            draftBox.SetActive(false);
            fps = ui.Label(UiKit.Rect("FPS", panel, TopLeft, 42f, -404f, 420f, 30f), "", 24, UiKit.Soft, TextAnchor.MiddleLeft, false);
        }

        // ------------------------------------------------------------ estrago
        GameObject openMap, damageBox, look, draftBox;
        RectTransform draftLevel;
        Text helpText;
        readonly Image[] tyres = new Image[4];
        Image motor;
        int lastDamage = -1;
        static readonly Color Good = new Color(0.30f, 0.78f, 0.46f, 1f);

        /// <summary>Carro visto de cima: quatro rodas e o motor, de verde a vermelho. Só aparece quando algo quebrou.</summary>
        void BuildDamage()
        {
            RectTransform d = UiKit.Rect("Estrago", panel, Bottom, -322f, 28f, 130f, 176f);
            ui.Box(d, ui.Panel, UiKit.Ink, false);
            ui.Box(UiKit.Rect("Lataria", d, Center, 0f, 0f, 50f, 132f), ui.Panel, new Color(1f, 1f, 1f, 0.30f), false);
            motor = ui.Box(UiKit.Rect("Motor", d, Center, 0f, 40f, 38f, 34f), ui.Panel, Good, false);
            for (int i = 0; i < 4; i++) tyres[i] = ui.Box(UiKit.Rect("Roda", d, Center, i % 2 == 0 ? -38f : 38f, i < 2 ? 40f : -42f, 18f, 38f), ui.Panel, Good, false);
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
            ui.Box(w, ui.Disc, new Color(0.035f, 0.055f, 0.085f, 0.34f), true);
            RectTransform rim = UiKit.Fill("Aro", w);
            ui.Box(rim, ui.Ring, new Color(0.95f, 0.97f, 1f, 0.88f), false);
            ui.Box(UiKit.Rect("Raio", rim, Center, 0f, -6f, 360f, 40f), null, new Color(0.95f, 0.97f, 1f, 0.80f), false);
            ui.Box(UiKit.Rect("Raio baixo", rim, Bottom, 0f, 24f, 40f, 180f), null, new Color(0.95f, 0.97f, 1f, 0.80f), false);
            ui.Box(UiKit.Rect("Miolo", rim, Center, 0f, 0f, 130f, 130f), ui.Disc, UiKit.Solid, false);
            ui.Box(UiKit.Rect("Marca", rim, Top, 0f, 2f, 34f, 34f), null, UiKit.Red, false);
            TouchWheel wheel = w.gameObject.AddComponent<TouchWheel>();
            wheel.Rim = rim;
            layout.Add("VOLANTE", w);

            // Acelerador regulável na borda direita.
            RectTransform t = UiKit.Rect("Acelerador", touch, BottomRight, -44f, 40f, 170f, 480f);
            ui.Box(t, ui.Panel, UiKit.Ink, true);
            RectTransform level = UiKit.Fill("Nivel", t);
            level.anchorMax = new Vector2(1f, 0.06f);
            ui.Box(level, ui.Panel, new Color(0.24f, 0.72f, 0.42f, 0.75f), false);
            RectTransform knob = UiKit.Rect("Puxador", t, Center, 0f, 0f, 170f, 22f);
            ui.Box(knob, null, UiKit.Paper, false);
            ui.Label(UiKit.Rect("Nome", t, Bottom, 0f, 62f, 170f, 44f), "ACELERA", 32, UiKit.Paper, TextAnchor.MiddleCenter, true);
            TouchThrottle throttle = t.gameObject.AddComponent<TouchThrottle>();
            throttle.Level = level;
            throttle.Knob = knob;
            layout.Add("ACELERADOR", t);

            // Freio e freio de mão ao lado.
            Hold("FREIO", "FREIO", -238f, 40f, 190f, 230f, new Color(0.93f, 0.20f, 0.13f, 0.85f), 4.5f, delegate (float v) { TouchPad.Brake = v; });
            Hold("FREIO DE MÃO", "FREIO\nDE MÃO", -238f, 290f, 190f, 230f, new Color(1f, 0.62f, 0.12f, 0.90f), 9f, delegate (float v) { TouchPad.Handbrake = v; });
            // Marchas.
            Tap("MARCHA +", "+", BottomRight, -452f, 40f + 125f, 120f, 105f, 76, delegate { TouchPad.ShiftUp = true; });
            Tap("MARCHA -", "–", BottomRight, -452f, 40f, 120f, 105f, 76, delegate { TouchPad.ShiftDown = true; });
            // Câmera, reposicionar e pausa no alto.
            Tap("PAUSA", "PAUSA", TopRight, -36f, -30f, 150f, 92f, 34, delegate { TouchPad.Pause = true; });
            Tap("CÂMERA", "CÂMERA", TopRight, -200f, -30f, 170f, 92f, 34, delegate { TouchPad.NextCamera = true; });
            Tap("PISTA", "PISTA", TopRight, -384f, -30f, 150f, 92f, 34, delegate { TouchPad.Respawn = true; });
        }

        void Hold(string label, string text, float x, float y, float width, float height, Color active, float rise, System.Action<float> changed)
        {
            RectTransform r = UiKit.Rect(label, touch, BottomRight, x, y, width, height);
            HoldButton b = r.gameObject.AddComponent<HoldButton>();
            b.Graphic = ui.Box(r, ui.Panel, UiKit.Ink, true);
            b.Idle = UiKit.Ink;
            b.Active = active;
            b.Rise = rise;
            b.Changed = changed;
            ui.Label(UiKit.Fill("Texto", r), text, 40, UiKit.Paper, TextAnchor.MiddleCenter, true);
            layout.Add(label, r);
        }

        void Tap(string label, string text, Vector2 anchor, float x, float y, float width, float height, int size, System.Action pressed)
        {
            RectTransform r = UiKit.Rect(label, touch, anchor, x, y, width, height);
            TapButton b = r.gameObject.AddComponent<TapButton>();
            b.Graphic = ui.Box(r, ui.Panel, UiKit.Ink, true);
            b.Idle = UiKit.Ink;
            b.Active = new Color(0.95f, 0.97f, 1f, 0.55f);
            b.Pressed = pressed;
            ui.Label(UiKit.Fill("Texto", r), text, size, UiKit.Paper, TextAnchor.MiddleCenter, true);
            layout.Add(label, r);
        }

        // ------------------------------------------------------------ carregamento e celular em pé
        void BuildLoading(Transform root)
        {
            loading = UiKit.Fill("Carregando", root);
            ui.Box(loading, null, new Color(0.06f, 0.09f, 0.13f, 1f), true);
            loadingText = ui.Label(UiKit.Rect("Nome", loading, Left, 130f, 40f, 1200f, 130f), "", 120, UiKit.Paper, TextAnchor.MiddleLeft, true);
            RectTransform bar = UiKit.Rect("Barra", loading, Left, 134f, -60f, 700f, 12f);
            ui.Box(bar, null, new Color(1f, 1f, 1f, 0.2f), false);
            loadingLevel = UiKit.Fill("Nivel", bar);
            ui.Box(loadingLevel, null, UiKit.Paper, false);
        }

        void BuildRotate(Transform root)
        {
            rotate = UiKit.Fill("Gire o celular", root);
            ui.Box(rotate, null, new Color(0.03f, 0.05f, 0.08f, 1f), true);
            // Em pé, a altura de referência ocupa a tela alta: textos pequenos para caber na largura.
            RectTransform phone = UiKit.Rect("Celular", rotate, Center, 0f, 70f, 150f, 84f);
            ui.Box(phone, ui.Panel, UiKit.Paper, false);
            RectTransform screen = UiKit.Fill("Tela", phone);
            screen.offsetMin = new Vector2(16f, 8f);
            screen.offsetMax = new Vector2(-16f, -8f);
            ui.Box(screen, null, new Color(0.03f, 0.05f, 0.08f, 1f), false);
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
                message.text = "";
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
                limitMark.offsetMax = new Vector2(0f, 5f);
                lastLap = lastCheckpoint = -1;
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

            if (!Race.Free) RaceNumbers(p);
            DriftNumbers();
            DamageNumbers(car);
            Gamertags();

            int count = Race.State == RaceState.Countdown && Race.Countdown <= 3f ? Mathf.CeilToInt(Race.Countdown) : 0;
            if (count != lastCount) { lastCount = count; big.text = count > 0 ? Numbers[count] : ""; }
            messageTime -= Time.deltaTime;
            if (Race.Waiting) { if (message.text != WaitText) message.text = WaitText; messageTime = 0.2f; }
            bool talk = messageTime > 0f && (Race.State == RaceState.Racing || Race.Waiting);
            if (message.enabled != talk) message.enabled = talk;
            bool lost = Race.NeedsHelp && Race.State == RaceState.Racing;
            if (help.activeSelf != lost) help.SetActive(lost);
            if (warning.enabled != Race.WrongWay) warning.enabled = Race.WrongWay;

            if (Time.unscaledTime < nextMeter) return;
            nextMeter = Time.unscaledTime + 1f;
            fps.text = !Menus.Meter ? Numbers[Mathf.Clamp(Mathf.RoundToInt(Quality.Fps), 0, 399)] + " FPS"
                : Mathf.RoundToInt(Quality.Fps) + " FPS   " + Quality.FrameMs.ToString("0.0") + " ms   1% " + Quality.WorstMs.ToString("0.0") + " ms\n"
                  + Menus.TierNames[(int)Quality.Tier] + "   resolução " + Mathf.RoundToInt(Quality.Scale * 100f) + "%   economia " + Quality.Relief;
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
            if (driftTimes.enabled != (on && !message.enabled)) driftTimes.enabled = on && !message.enabled;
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
            if (Race.Position != lastPosition) { lastPosition = Race.Position; position.text = "P" + lastPosition; }
            if (Race.Racers != lastRacers) { lastRacers = Race.Racers; field.text = lastRacers > 1 ? "DE " + lastRacers : "SOLO"; }
            if (p.Lap != lastLap) { lastLap = p.Lap; lap.text = "VOLTA " + (p.Lap + 1) + "/" + Race.Laps; }
            if (p.NextCheckpoint != lastCheckpoint) { lastCheckpoint = p.NextCheckpoint; checkpoint.text = "CHECK " + p.NextCheckpoint + "/" + (Race.World.Track.Checkpoints.Length - 1); }
            // Décimos durante a corrida; os centésimos aparecem no resultado.
            int t = Mathf.FloorToInt(p.FinishTime * 10f);
            if (t != lastTime) { lastTime = t; time.text = RaceManager.FormatTenths(t); }
            if (Race.BestLap != lastBest) { lastBest = Race.BestLap; best.text = "MELHOR VOLTA " + RaceManager.FormatTime(Race.BestLap); }
        }

        static readonly string[] rpmTexts = new string[220];
        static string Thousands(int hundreds)
        {
            hundreds = Mathf.Clamp(hundreds, 0, rpmTexts.Length - 1);
            return rpmTexts[hundreds] ?? (rpmTexts[hundreds] = hundreds * 100 + " RPM");
        }
    }

    /// <summary>Mapa pequeno: estradas desenhadas uma vez em uma textura e um ponto para cada carro.</summary>
    public class MiniMap : MonoBehaviour
    {
        const int Size = 192;
        RaceManager race;
        RawImage picture;
        readonly RectTransform[] dots = new RectTransform[RaceManager.MaxCars];
        readonly Image[] marks = new Image[RaceManager.MaxCars];
        static readonly Color Friend = new Color(0.30f, 0.72f, 1f, 1f);
        Texture2D texture;
        Rect area;

        public void Setup(UiKit ui, RaceManager manager)
        {
            race = manager;
            ui.Box((RectTransform)transform, ui.Panel, UiKit.Ink, false);
            RectTransform r = UiKit.Fill("Desenho", transform);
            picture = r.gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            for (int i = dots.Length - 1; i >= 0; i--)
            {
                dots[i] = UiKit.Rect("Carro", r, new Vector2(0.5f, 0.5f), 0f, 0f, i == 0 ? 20f : 14f, i == 0 ? 20f : 14f);
                marks[i] = ui.Box(dots[i], ui.Disc, i == 0 ? UiKit.Red : UiKit.Amber, false);
            }
        }

        void OnDestroy() { if (texture != null) Destroy(texture); }

        public void Draw()
        {
            if (texture != null) Destroy(texture);
            texture = Paint(race.World.Track, Size, out area);
            picture.texture = texture;
        }

        /// <summary>Desenha as estradas de um mapa em branco sobre fundo transparente.</summary>
        public static Texture2D Paint(TrackLayout track, int size, out Rect area)
        {
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (RoadPath.Sample s in track.Samples) { min = Vector3.Min(min, s.Position); max = Vector3.Max(max, s.Position); }
            foreach (SideRoad e in track.Extra) foreach (RoadPath.Sample s in e.Samples) { min = Vector3.Min(min, s.Position); max = Vector3.Max(max, s.Position); }
            float side = Mathf.Max(max.x - min.x, max.z - min.z) * 1.14f;
            Vector3 c = (min + max) * 0.5f;
            area = new Rect(c.x - side * 0.5f, c.z - side * 0.5f, side, side);
            Color32[] p = new Color32[size * size];
            for (int i = 0; i < p.Length; i++) p[i] = new Color32(255, 255, 255, 0);
            foreach (SideRoad e in track.Extra) Line(p, size, e, area, 1.5f, 120);
            Line(p, size, track, area, 2.4f, 235);
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.SetPixels32(p);
            t.Apply(false, true);
            return t;
        }

        /// <summary>Fundo do mapa grande: a cor do chão de cada região, água, cidade e o relevo sombreado.</summary>
        public static Texture2D Land(World world, int size, Rect area)
        {
            TrackLayout track = world.Track;
            Biomes b = track.Biomes;
            float[] mix = b != null ? new float[b.Sheets.Length] : null;
            float[] high = new float[size * size];
            Color32[] p = new Color32[size * size];
            float step = area.width / size;
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float x = area.x + (i + 0.5f) * step, z = area.y + (j + 0.5f) * step, h = world.Tiles.GroundHeight(x, z);
                    high[j * size + i] = h;
                    Color c = Color.clear;
                    if (b == null) c = track.Map.LooseA;
                    else
                    {
                        b.Weigh(x, z, mix);
                        for (int k = 0; k < mix.Length; k++) c += b.Sheets[k].LooseA * mix[k];
                    }
                    if (track.CityDistance(x, z) < 0f) c = new Color(0.36f, 0.37f, 0.40f);
                    float light = Mathf.Clamp(1f + (i > 0 ? h - high[j * size + i - 1] : 0f) / step * 1.2f - (j > 0 ? h - high[(j - 1) * size + i] : 0f) / step * 0.8f, 0.55f, 1.35f) * 0.72f;
                    c = h < track.WaterLevel(x, z) ? new Color(0.10f, 0.28f, 0.42f) : c * light;
                    c.a = 1f;
                    p[j * size + i] = c;
                }
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.SetPixels32(p);
            t.Apply(false, true);
            return t;
        }

        static void Line(Color32[] p, int size, RoadPath road, Rect area, float radius, byte alpha)
        {
            int n = Mathf.CeilToInt(radius + 1f);
            for (int i = 0; i < road.Samples.Length; i++)
            {
                float x = (road.Samples[i].Position.x - area.x) / area.width * size, y = (road.Samples[i].Position.z - area.y) / area.height * size;
                for (int a = -n; a <= n; a++)
                    for (int b = -n; b <= n; b++)
                    {
                        int px = (int)x + a, py = (int)y + b;
                        if (px < 0 || py < 0 || px >= size || py >= size) continue;
                        float d = Mathf.Sqrt((px + 0.5f - x) * (px + 0.5f - x) + (py + 0.5f - y) * (py + 0.5f - y));
                        byte v = (byte)(alpha * Mathf.Clamp01(radius + 0.5f - d));
                        if (p[py * size + px].a < v) p[py * size + px].a = v;
                    }
            }
        }

        void LateUpdate()
        {
            if (texture == null || race.Cars == null) return;
            for (int i = 0; i < dots.Length; i++)
            {
                // Quem saiu da corrida não aparece no mapa. Azul é gente, amarelo é o computador.
                bool there = race.Running(i);
                if (dots[i].gameObject.activeSelf != there) dots[i].gameObject.SetActive(there);
                if (!there) continue;
                Color want = i == 0 ? UiKit.Red : race.IsBot(i) ? UiKit.Amber : Friend;
                if (marks[i].color != want) marks[i].color = want;
                Vector3 p = race.Cars[i].transform.position;
                Vector2 at = new Vector2(Mathf.Clamp01((p.x - area.x) / area.width), Mathf.Clamp01((p.z - area.y) / area.height));
                // Movimento menor que um pixel não refaz a interface.
                if ((dots[i].anchorMin - at).sqrMagnitude < 0.00002f) continue;
                dots[i].anchorMin = dots[i].anchorMax = at;
            }
        }
    }
}
