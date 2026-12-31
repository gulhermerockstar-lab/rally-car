using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>
    /// Painel, menus, controles de toque e o aviso "Gire o celular".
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

        UiKit ui;
        RectTransform safe, panel, touch, menu, pause, finish, rotate, centerText;
        Text position, lap, checkpoint, time, best, speed, gear, rpm, mode, limit, big, message, warning, fps;
        Text finishTitle, finishTime, finishLap, finishRecord, menuBest;
        Text[] qualityLabels, gearboxLabels;
        Image rpmBar;
        float messageTime;
        bool touching;
        RaceState shown = (RaceState)(-1);
        int lastSpeed = -1, lastGear = -9, lastRpm = -1, lastPosition = -1, lastLap = -1, lastCheckpoint = -1, lastTime = -1, lastLimit = -1;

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
            BuildMenus(o.transform);
            BuildRotate(o.transform);
            Race.Message += Show;
            Quality.Changed += RefreshOptions;
            RefreshOptions();
        }

        void OnDestroy()
        {
            if (Race != null) Race.Message -= Show;
            if (Quality != null) Quality.Changed -= RefreshOptions;
        }

        void Show(string text)
        {
            message.text = text;
            messageTime = 2f;
        }

        // ------------------------------------------------------------ painel da corrida
        void BuildPanel()
        {
            panel = UiKit.Fill("Painel", safe);

            RectTransform a = UiKit.Rect("Posicao", panel, TopLeft, 36f, -30f, 330f, 132f);
            ui.Box(a, ui.Panel, UiKit.Ink, false);
            position = ui.Label(UiKit.Rect("P", a, Left, 26f, 0f, 120f, 120f), "P4", 104, UiKit.Paper, TextAnchor.MiddleLeft, true);
            lap = ui.Label(UiKit.Rect("Volta", a, TopLeft, 164f, -22f, 160f, 40f), "", 36, UiKit.Paper, TextAnchor.MiddleLeft, false);
            checkpoint = ui.Label(UiKit.Rect("Checkpoint", a, TopLeft, 164f, -68f, 160f, 40f), "", 36, UiKit.Soft, TextAnchor.MiddleLeft, false);

            RectTransform b = UiKit.Rect("Tempo", panel, Top, 0f, -30f, 330f, 132f);
            ui.Box(b, ui.Panel, UiKit.Ink, false);
            time = ui.Label(UiKit.Rect("Cronometro", b, Top, 0f, -10f, 330f, 74f), "0:00.00", 70, UiKit.Paper, TextAnchor.MiddleCenter, true);
            best = ui.Label(UiKit.Rect("Melhor", b, Bottom, 0f, 10f, 330f, 38f), "", 32, UiKit.Soft, TextAnchor.MiddleCenter, false);

            RectTransform c = UiKit.Rect("Velocidade", panel, Bottom, 0f, 28f, 470f, 176f);
            ui.Box(c, ui.Panel, UiKit.Ink, false);
            speed = ui.Label(UiKit.Rect("Kmh", c, Left, 20f, 14f, 210f, 120f), "0", 124, UiKit.Paper, TextAnchor.MiddleRight, true);
            ui.Label(UiKit.Rect("Unidade", c, Left, 244f, -14f, 90f, 40f), "km/h", 34, UiKit.Soft, TextAnchor.MiddleLeft, false);
            gear = ui.Label(UiKit.Rect("Marcha", c, new Vector2(1f, 0.5f), -24f, 30f, 96f, 110f), "1", 112, UiKit.Amber, TextAnchor.MiddleRight, true);
            mode = ui.Label(UiKit.Rect("Modo", c, TopLeft, 244f, -30f, 100f, 40f), "", 30, UiKit.Soft, TextAnchor.MiddleLeft, false);
            RectTransform bar = UiKit.Rect("Giro", c, Bottom, 0f, 16f, 430f, 16f);
            ui.Box(bar, null, new Color(1f, 1f, 1f, 0.16f), false);
            RectTransform fill = UiKit.Fill("Barra", bar);
            rpmBar = ui.Box(fill, null, UiKit.Paper, false);
            RectTransform red = UiKit.Fill("Limite", bar);
            red.anchorMin = new Vector2(Drivetrain.RedlineRpm * 0.93f / 7500f, 1f);
            red.offsetMin = Vector2.zero;
            red.offsetMax = new Vector2(0f, 5f);
            ui.Box(red, null, UiKit.Red, false);
            rpm = ui.Label(UiKit.Rect("RPM", c, new Vector2(1f, 0f), -20f, 34f, 200f, 30f), "", 26, UiKit.Soft, TextAnchor.MiddleRight, false);
            limit = ui.Label(UiKit.Rect("Acelerador", c, BottomLeft, 20f, 36f, 220f, 30f), "", 26, UiKit.Amber, TextAnchor.MiddleLeft, false);

            centerText = UiKit.Rect("Avisos", panel, Center, 0f, 0f, 1200f, 600f);
            big = ui.Label(UiKit.Rect("Contagem", centerText, Center, 0f, 130f, 600f, 300f), "", 300, UiKit.Paper, TextAnchor.MiddleCenter, true);
            message = ui.Label(UiKit.Rect("Mensagem", centerText, Center, 0f, 245f, 1200f, 90f), "", 74, UiKit.Paper, TextAnchor.MiddleCenter, true);
            warning = ui.Label(UiKit.Rect("Contramao", centerText, Center, 0f, 150f, 1200f, 90f), "CONTRAMÃO", 74, UiKit.Red, TextAnchor.MiddleCenter, true);
            Outline(big); Outline(message); Outline(warning);
            fps = ui.Label(UiKit.Rect("FPS", panel, TopLeft, 42f, -172f, 200f, 30f), "", 24, UiKit.Soft, TextAnchor.MiddleLeft, false);
        }

        static void Outline(Text t)
        {
            Shadow s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0.02f, 0.04f, 0.08f, 0.55f);
            s.effectDistance = new Vector2(0f, -5f);
        }

        // ------------------------------------------------------------ controles de toque
        void BuildTouch()
        {
            touch = UiKit.Fill("Toque", safe);
            // Volante à esquerda.
            RectTransform w = UiKit.Rect("Volante", touch, BottomLeft, 48f, 40f, 430f, 430f);
            ui.Box(w, ui.Disc, new Color(0.035f, 0.055f, 0.085f, 0.34f), true);
            RectTransform rim = UiKit.Fill("Aro", w);
            ui.Box(rim, ui.Ring, new Color(0.95f, 0.97f, 1f, 0.88f), false);
            ui.Box(UiKit.Rect("Raio", rim, Center, 0f, -6f, 360f, 40f), null, new Color(0.95f, 0.97f, 1f, 0.80f), false);
            ui.Box(UiKit.Rect("Raio baixo", rim, Bottom, 0f, 24f, 40f, 180f), null, new Color(0.95f, 0.97f, 1f, 0.80f), false);
            ui.Box(UiKit.Rect("Miolo", rim, Center, 0f, 0f, 130f, 130f), ui.Disc, UiKit.Solid, false);
            ui.Box(UiKit.Rect("Marca", rim, Top, 0f, 2f, 34f, 34f), null, UiKit.Red, false);
            w.gameObject.AddComponent<TouchWheel>().Rim = rim;

            // Acelerador regulável na borda direita.
            RectTransform t = UiKit.Rect("Acelerador", touch, BottomRight, -44f, 40f, 170f, 480f);
            ui.Box(t, ui.Panel, UiKit.Ink, true);
            RectTransform level = UiKit.Fill("Nivel", t);
            level.anchorMax = new Vector2(1f, 0.06f);
            ui.Box(level, ui.Panel, new Color(0.24f, 0.72f, 0.42f, 0.75f), false);
            RectTransform knob = UiKit.Rect("Puxador", t, Center, 0f, 0f, 170f, 22f);
            ui.Box(knob, null, UiKit.Paper, false);
            ui.Label(UiKit.Rect("Nome", t, Bottom, 0f, 20f, 170f, 40f), "ACELERA", 32, UiKit.Paper, TextAnchor.MiddleCenter, true);
            TouchThrottle throttle = t.gameObject.AddComponent<TouchThrottle>();
            throttle.Level = level;
            throttle.Knob = knob;

            // Freio e freio de mão ao lado.
            Hold("FREIO", -238f, 40f, 190f, 230f, new Color(0.93f, 0.20f, 0.13f, 0.85f), 4.5f, delegate (float v) { TouchPad.Brake = v; });
            Hold("FREIO\nDE MÃO", -238f, 290f, 190f, 230f, new Color(1f, 0.62f, 0.12f, 0.90f), 9f, delegate (float v) { TouchPad.Handbrake = v; });
            // Marchas.
            Tap("+", BottomRight, -452f, 40f + 125f, 120f, 105f, 76, delegate { TouchPad.ShiftUp = true; });
            Tap("–", BottomRight, -452f, 40f, 120f, 105f, 76, delegate { TouchPad.ShiftDown = true; });
            // Câmera, reposicionar e pausa no alto.
            Tap("PAUSA", TopRight, -36f, -30f, 150f, 92f, 34, delegate { TouchPad.Pause = true; });
            Tap("CÂMERA", TopRight, -200f, -30f, 170f, 92f, 34, delegate { TouchPad.NextCamera = true; });
            Tap("PISTA", TopRight, -384f, -30f, 150f, 92f, 34, delegate { TouchPad.Respawn = true; });
        }

        void Hold(string text, float x, float y, float width, float height, Color active, float rise, System.Action<float> changed)
        {
            RectTransform r = UiKit.Rect(text.Replace("\n", " "), touch, BottomRight, x, y, width, height);
            HoldButton b = r.gameObject.AddComponent<HoldButton>();
            b.Graphic = ui.Box(r, ui.Panel, UiKit.Ink, true);
            b.Idle = UiKit.Ink;
            b.Active = active;
            b.Rise = rise;
            b.Changed = changed;
            ui.Label(UiKit.Fill("Texto", r), text, 40, UiKit.Paper, TextAnchor.MiddleCenter, true);
        }

        void Tap(string text, Vector2 anchor, float x, float y, float width, float height, int size, System.Action pressed)
        {
            RectTransform r = UiKit.Rect(text, touch, anchor, x, y, width, height);
            TapButton b = r.gameObject.AddComponent<TapButton>();
            b.Graphic = ui.Box(r, ui.Panel, UiKit.Ink, true);
            b.Idle = UiKit.Ink;
            b.Active = new Color(0.95f, 0.97f, 1f, 0.55f);
            b.Pressed = pressed;
            ui.Label(UiKit.Fill("Texto", r), text, size, UiKit.Paper, TextAnchor.MiddleCenter, true);
        }

        // ------------------------------------------------------------ menus
        void BuildMenus(Transform root)
        {
            qualityLabels = new Text[2];
            gearboxLabels = new Text[2];

            menu = UiKit.Fill("Menu", safe);
            RectTransform side = UiKit.Rect("Coluna", menu, Left, 90f, 0f, 640f, 860f);
            ui.Label(UiKit.Rect("Titulo", side, TopLeft, 0f, -10f, 640f, 170f), "RALLY CAR", 170, UiKit.Paper, TextAnchor.MiddleLeft, true);
            ui.Label(UiKit.Rect("Resumo", side, TopLeft, 4f, -196f, 640f, 50f), RaceManager.Laps + " voltas na neve contra 3 carros", 42, UiKit.Paper, TextAnchor.MiddleLeft, false);
            menuBest = ui.Label(UiKit.Rect("Recorde", side, TopLeft, 4f, -252f, 640f, 50f), "", 38, UiKit.Amber, TextAnchor.MiddleLeft, false);
            ui.Button(UiKit.Rect("Correr", side, TopLeft, 0f, -340f, 520f, 130f), "CORRER", 70, UiKit.Red, UiKit.Paper, Race.StartRace);
            Options(side, 0, -490f);
            // Atalhos só fazem sentido para quem tem teclado.
            Text keys = ui.Label(UiKit.Rect("Teclas", side, TopLeft, 4f, -730f, 700f, 130f),
                touching ? "" : "W/S acelera e freia   A/D vira   Espaço freio de mão\nE/Q marchas   T câmbio   C câmera   R volta à pista   Z/X limite", 30, UiKit.Paper, TextAnchor.UpperLeft, false);
            Outline(keys);

            pause = Dialog("Pausa");
            RectTransform p = Card(pause, 620f, 800f);
            ui.Label(UiKit.Rect("Titulo", p, Top, 0f, -40f, 560f, 100f), "PAUSA", 92, UiKit.Paper, TextAnchor.MiddleCenter, true);
            RectTransform inner = UiKit.Rect("Botoes", p, Top, 0f, -160f, 520f, 620f);
            ui.Button(UiKit.Rect("Continuar", inner, TopLeft, 0f, 0f, 520f, 110f), "CONTINUAR", 54, UiKit.Red, UiKit.Paper, delegate { Race.SetPaused(false); });
            Options(inner, 1, -126f);
            ui.Button(UiKit.Rect("Recomecar", inner, TopLeft, 0f, -356f, 520f, 100f), "RECOMEÇAR", 44, new Color(1f, 1f, 1f, 0.14f), UiKit.Paper, Race.StartRace);
            ui.Button(UiKit.Rect("Menu", inner, TopLeft, 0f, -472f, 520f, 100f), "MENU", 44, new Color(1f, 1f, 1f, 0.14f), UiKit.Paper, Race.ToMenu);

            finish = UiKit.Fill("Chegada", safe);
            RectTransform f = UiKit.Rect("Resultado", finish, Left, 90f, 0f, 600f, 780f);
            ui.Box(f, ui.Panel, UiKit.Solid, false);
            finishTitle = ui.Label(UiKit.Rect("Posicao", f, Top, 0f, -36f, 560f, 170f), "", 180, UiKit.Paper, TextAnchor.MiddleCenter, true);
            finishTime = ui.Label(UiKit.Rect("Tempo", f, Top, 0f, -226f, 560f, 60f), "", 50, UiKit.Paper, TextAnchor.MiddleCenter, false);
            finishLap = ui.Label(UiKit.Rect("Volta", f, Top, 0f, -290f, 560f, 50f), "", 40, UiKit.Soft, TextAnchor.MiddleCenter, false);
            finishRecord = ui.Label(UiKit.Rect("Recorde", f, Top, 0f, -350f, 560f, 60f), "", 48, UiKit.Amber, TextAnchor.MiddleCenter, true);
            ui.Button(UiKit.Rect("De novo", f, Top, 0f, -450f, 500f, 120f), "CORRER DE NOVO", 54, UiKit.Red, UiKit.Paper, Race.StartRace);
            ui.Button(UiKit.Rect("Menu", f, Top, 0f, -592f, 500f, 100f), "MENU", 44, new Color(1f, 1f, 1f, 0.14f), UiKit.Paper, Race.ToMenu);
        }

        RectTransform Dialog(string name)
        {
            RectTransform r = UiKit.Fill(name, safe);
            RectTransform shade = UiKit.Fill("Fundo", r);
            // Passa das margens seguras para cobrir a tela toda.
            shade.offsetMin = new Vector2(-600f, -300f);
            shade.offsetMax = new Vector2(600f, 300f);
            ui.Box(shade, null, new Color(0.02f, 0.04f, 0.07f, 0.55f), true);
            return r;
        }

        RectTransform Card(RectTransform parent, float width, float height)
        {
            RectTransform r = UiKit.Rect("Cartao", parent, Center, 0f, 0f, width, height);
            ui.Box(r, ui.Panel, UiKit.Solid, true);
            return r;
        }

        /// <summary>Botões de câmbio e qualidade, iguais no menu e na pausa.</summary>
        void Options(RectTransform parent, int slot, float y)
        {
            gearboxLabels[slot] = ui.Button(UiKit.Rect("Cambio", parent, TopLeft, 0f, y, 520f, 100f), "", 42, slot == 0 ? UiKit.Solid : new Color(1f, 1f, 1f, 0.14f), UiKit.Paper,
                delegate { Race.ToggleGearbox(); RefreshOptions(); });
            qualityLabels[slot] = ui.Button(UiKit.Rect("Qualidade", parent, TopLeft, 0f, y - 115f, 520f, 100f), "", 42, slot == 0 ? UiKit.Solid : new Color(1f, 1f, 1f, 0.14f), UiKit.Paper, Quality.Next);
        }

        void RefreshOptions()
        {
            if (qualityLabels == null) return;
            string[] names = { "BAIXA", "MÉDIA", "ALTA" };
            string q = "QUALIDADE: " + (Quality.Automatic ? "AUTO (" + names[(int)Quality.Tier] + ")" : names[(int)Quality.Tier]);
            string g = Race.Manual ? "CÂMBIO: MANUAL" : "CÂMBIO: AUTOMÁTICO";
            for (int i = 0; i < 2; i++) { qualityLabels[i].text = q; gearboxLabels[i].text = g; }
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
            if (Race.State != RaceState.Menu) Refresh();
        }

        void Switch(RaceState s)
        {
            shown = s;
            bool driving = s == RaceState.Racing || s == RaceState.Countdown;
            panel.gameObject.SetActive(driving || s == RaceState.Paused);
            touch.gameObject.SetActive(driving && touching);
            menu.gameObject.SetActive(s == RaceState.Menu);
            pause.gameObject.SetActive(s == RaceState.Paused);
            finish.gameObject.SetActive(s == RaceState.Finished);
            RefreshOptions();
            if (s == RaceState.Countdown) { message.text = ""; messageTime = 0f; }
            if (s == RaceState.Menu)
                menuBest.text = Race.BestRace > 0f ? "Melhor corrida " + RaceManager.FormatTime(Race.BestRace) + "   Melhor volta " + RaceManager.FormatTime(Race.BestLap) : "";
            if (s == RaceState.Finished)
            {
                finishTitle.text = "P" + Race.Position;
                finishTitle.color = Race.Position == 1 ? UiKit.Amber : UiKit.Paper;
                finishTime.text = "Tempo  " + RaceManager.FormatTime(Race.PlayerProgress.FinishTime);
                finishLap.text = "Melhor volta  " + RaceManager.FormatTime(Race.PlayerProgress.BestLap);
                finishRecord.text = Race.NewRecord ? "NOVO RECORDE" : "Recorde  " + RaceManager.FormatTime(Race.BestRace);
            }
        }

        /// <summary>Só troca o texto quando o número muda: refazer texto todo quadro custa caro no celular.</summary>
        void Refresh()
        {
            CarController car = Race.Player;
            RaceProgress p = Race.PlayerProgress;
            int v = Mathf.RoundToInt(car.SpeedKmh);
            if (v != lastSpeed) { lastSpeed = v; speed.text = v.ToString(); }
            int g = car.Drivetrain.Gear;
            if (g != lastGear) { lastGear = g; gear.text = g < 0 ? "R" : g == 0 ? "N" : g.ToString(); }
            string m = Race.Manual ? "MAN" : "AUT";
            if (mode.text != m) mode.text = m;
            float revs = car.DisplayRpm;
            int r = Mathf.RoundToInt(revs / 50f) * 50;
            if (r != lastRpm) { lastRpm = r; rpm.text = r + " RPM"; }
            rpmBar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(revs / 7500f), 1f);
            rpmBar.color = revs > Drivetrain.RedlineRpm * 0.93f ? UiKit.Red : UiKit.Paper;
            int l = Mathf.RoundToInt(PlayerInput.ThrottleLimit * 100f);
            if (l != lastLimit) { lastLimit = l; limit.text = l >= 100 ? "" : "ACEL. ATÉ " + l + "%"; }

            if (Race.Position != lastPosition) { lastPosition = Race.Position; position.text = "P" + lastPosition; }
            if (p.Lap != lastLap) { lastLap = p.Lap; lap.text = "VOLTA " + (p.Lap + 1) + "/" + RaceManager.Laps; }
            if (p.NextCheckpoint != lastCheckpoint) { lastCheckpoint = p.NextCheckpoint; checkpoint.text = "CHECK " + p.NextCheckpoint + "/" + (TrackLayout.CheckpointCount - 1); }
            int t = Mathf.FloorToInt(p.FinishTime * 20f);
            if (t != lastTime)
            {
                lastTime = t;
                time.text = p.FinishTime <= 0f ? "0:00.00" : RaceManager.FormatTime(p.FinishTime);
                string b = "MELHOR VOLTA " + RaceManager.FormatTime(Race.BestLap);
                if (best.text != b) best.text = b;
            }

            string count = Race.State == RaceState.Countdown && Race.Countdown <= 3f ? Mathf.CeilToInt(Race.Countdown).ToString() : "";
            if (big.text != count) big.text = count;
            messageTime -= Time.deltaTime;
            message.enabled = messageTime > 0f && Race.State == RaceState.Racing;
            warning.enabled = Race.WrongWay;
            string f = Mathf.RoundToInt(Quality.Fps) + " FPS";
            if (fps.text != f) fps.text = f;
        }
    }
}
