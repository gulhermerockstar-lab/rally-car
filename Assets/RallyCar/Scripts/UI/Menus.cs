using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>Menu principal, garagem com loja e personalização, escolha de mapa, opções, editor de controles, pausa e resultado.</summary>
    public partial class Menus : MonoBehaviour
    {
        enum Page { None, Home, Garage, Workshop, Parts, Creator, Maps, Options, Layout, Install, Pause, Finish, World }

        public static readonly string[] TierNames = { "BAIXA", "MÉDIA", "ALTA", "EXTREMA" };
        static readonly string[] LevelNames = { "FÁCIL", "MÉDIA", "DIFÍCIL" };
        const string MeterKey = "rally.medidor";
        /// <summary>Mostra tempo de quadro, resolução e economia no painel.</summary>
        public static bool Meter { get; private set; }

        static readonly Vector2 TopLeft = new Vector2(0f, 1f), Top = new Vector2(0.5f, 1f), TopRight = Vector2.one, Bottom = new Vector2(0.5f, 0f), Center = new Vector2(0.5f, 0.5f),
                                Left = new Vector2(0f, 0.5f), Right = new Vector2(1f, 0.5f), BottomLeft = Vector2.zero, BottomRight = new Vector2(1f, 0f);
        /// <summary>Botão comum, fundo de linha e texto de apoio. O vermelho fica só para a ação principal de cada tela.</summary>
        static readonly Color Quiet = new Color(0.72f, 0.82f, 1f, 0.17f), Faint = new Color(0.72f, 0.82f, 1f, 0.07f), Mild = new Color(0.90f, 0.94f, 1f, 0.78f);

        UiKit ui;
        Transform root;
        RaceManager race;
        GraphicsQuality quality;
        TouchLayout layout;
        bool touching;

        readonly Dictionary<Page, RectTransform> pages = new Dictionary<Page, RectTransform>();
        Page page = Page.None, before = Page.Home;
        RectTransform wallet;
        Text coins, screenLabel, screenLabel2;

        // Início.
        Text homeBest, homeRace, onlineLabel;
        // Garagem.
        Text carBrand, carName, carKind, buyLabel, workLabel, carCount;
        RectTransform[] bars;
        GameObject buyButton, workButton;
        readonly Text[] partValues = new Text[10];
        readonly Image[] partSwatches = new Image[10];
        int shownCar;
        GameObject partsButton, creatorButton;
        RectTransform leaveGarage;
        // Peças: nível que está sendo olhado em cada uma, que pode ainda não ser do jogador.
        CarParts viewed = new CarParts();
        readonly Text[] tuneValues = new Text[CarParts.Count], tuneEffects = new Text[CarParts.Count];
        Text tuneSheet;
        // Mapas.
        Image[] cards;
        Text[] cardPrices;
        RawImage[] cardRoutes;
        Text mapBest, levelValue, contactValue, lapsValue, lineValue, rivalsValue, runLabel;
        GameObject standing;
        Text standingNames, standingTimes;
        GameObject freeButton;
        int shownMap;
        // Opções.
        Text gearboxValue, qualityValue, meterValue, rateValue, lineOption, clockValue, weatherValue, homeRun;
        SlideBar volume, engineVolume, musicVolume, alphaBar;
        Text layoutName;
        // Resultado.
        Text finishTitle, finishTime, finishLap, finishRecord, finishCoins, finishAgain;
        Text restart;

        public void Setup(UiKit kit, Transform parent, RaceManager manager, GraphicsQuality graphics, TouchLayout controls, bool phone)
        {
            ui = kit;
            root = parent;
            race = manager;
            quality = graphics;
            layout = controls;
            touching = phone;
            Meter = PlayerPrefs.GetInt(MeterKey, 0) == 1;
            // Esc nas opções abertas pela pausa volta à pausa, e não à corrida.
            race.Escape = () => page == Page.Options || page == Page.Install || escaped == Time.frameCount;
            BuildHome();
            BuildGarage();
            BuildWorkshop();
            BuildParts();
            BuildCreator();
            BuildMaps();
            BuildPause();
            BuildFinish();
            BuildOptions();
            BuildLayout();
            BuildInstall();
            BuildWorld();
            wallet = UiKit.Rect("Moedas", Body(root), TopRight, -36f, -30f, 260f, 84f);
            ui.Box(wallet, ui.Panel, UiKit.Solid, false);
            MenuIcon coin = Sketch.On<MenuIcon>(UiKit.Rect("Moeda", wallet, Left, 20f, 0f, 46f, 46f));
            coin.color = UiKit.Amber;
            coin.Mark = Mark.Coin;
            coins = ui.Label(UiKit.Rect("Valor", wallet, Right, -26f, 0f, 170f, 60f), "", 50, UiKit.Paper, TextAnchor.MiddleRight, true);
            layout.Changed += RefreshLayout;
            race.Net.AccountChanged += OnAccount;
            race.ResultsChanged += OnResults;
            quality.Changed += RefreshOptions;
            layout.Load();
            Go(Page.None);
        }

        void OnDestroy()
        {
            if (quality != null) quality.Changed -= RefreshOptions;
            if (race == null) return;
            race.ResultsChanged -= OnResults;
            if (race.Net != null) race.Net.AccountChanged -= OnAccount;
        }

        void OnAccount()
        {
            shownCar = Profile.Car;
            shownMap = Profile.Map;
            if (page != Page.None) Go(page == Page.Garage || page == Page.Workshop || page == Page.Parts || page == Page.Creator ? Page.Home : page);
        }

        void OnResults() { if (page == Page.Finish) RefreshFinish(); }

        static string CoinText { get { return Profile.Infinite ? "∞" : Profile.Coins.ToString(); } }

        // ------------------------------------------------------------ navegação
        /// <summary>Chamado quando o estado da corrida muda.</summary>
        public void Show(RaceState s)
        {
            if (layout.Editing) layout.Edit(false);
            Go(s == RaceState.Menu ? Page.Home : s == RaceState.Paused ? race.MapWanted ? Page.World : Page.Pause : s == RaceState.Finished ? Page.Finish : Page.None);
        }

        void Go(Page next)
        {
            bool turned = page != next;
            page = next;
            PlayerInput.InMenu = next != Page.None;
            Focus(null);
            foreach (KeyValuePair<Page, RectTransform> p in pages) if (p.Value.gameObject.activeSelf != (p.Key == next)) p.Value.gameObject.SetActive(p.Key == next);
            wallet.gameObject.SetActive(next == Page.Home || next == Page.Garage || next == Page.Parts || next == Page.Maps || next == Page.Finish);
            if (coins != null) coins.text = CoinText;
            // O carro vai para o lado livre da tela.
            race.CameraRig.Shift = next == Page.Home || next == Page.Garage || next == Page.Workshop || next == Page.Finish ? 0.36f : next == Page.Parts || next == Page.Creator ? 0.46f : 0f;
            switch (next)
            {
                case Page.Home: RefreshHome(); break;
                case Page.Garage: RefreshGarage(); break;
                case Page.Workshop: RefreshWorkshop(); break;
                case Page.Parts: OpenParts(); break;
                case Page.Creator: RefreshCreator(); break;
                case Page.Maps: RefreshMaps(); StartCoroutine(DrawRoutes()); break;
                case Page.Options: RefreshOptions(); break;
                case Page.World: OpenWorld(); break;
                case Page.Pause: ShowMapButton(); restart.text = race.Versus ? "VOLTAR À SALA" : "RECOMEÇAR"; break;
                case Page.Finish: RefreshFinish(); break;
            }
            RefreshScreen();
            Fit();
            if (turned) Enter(next);
        }

        void Update()
        {
            if (page != Page.None) { Fit(); Slide(); }
            if (page == Page.World) FollowWorld();
            if (page == Page.Options && tab == 3) TiltNote();
            if (page == Page.None) return;
            Page now = page;
            Navigate();
            Keyboard k = Keyboard.current;
            if (k == null || page != now) return;
            int way = (k.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (k.leftArrowKey.wasPressedThisFrame ? 1 : 0);
            if (way != 0 && page == Page.Garage) TurnCar(way);
            if (way != 0 && page == Page.Maps && !(focus is StepRow)) PickMap((shownMap + way + MapInfo.All.Length) % MapInfo.All.Length);
            if (page == Page.World && k.mKey.wasPressedThisFrame && Time.frameCount > openedAt) { CloseWorld(); return; }
            if (k.escapeKey.wasPressedThisFrame) Back();
        }

        int escaped = -1;

        void Back()
        {
            if (page == Page.Garage || page == Page.Maps) Home();
            else if (page == Page.Workshop || page == Page.Creator) Go(Page.Garage);
            else if (page == Page.Parts) CloseParts();
            else if (page == Page.World) CloseWorld();
            else if (page == Page.Options || page == Page.Install) { escaped = Time.frameCount; Go(before); }
            else if (page == Page.Layout) CloseLayout();
        }

        // ------------------------------------------------------------ peças
        RectTransform New(Page p, bool shade)
        {
            RectTransform r = UiKit.Fill(p.ToString(), root);
            r.gameObject.AddComponent<CanvasGroup>();
            pages[p] = r;
            if (shade)
            {
                RectTransform s = UiKit.Fill("Fundo", r);
                // Passa das margens seguras para cobrir a tela toda.
                s.offsetMin = new Vector2(-600f, -300f);
                s.offsetMax = new Vector2(600f, 300f);
                ui.Box(s, null, new Color(0.02f, 0.04f, 0.07f, 0.74f), true);
            }
            return Body(r);
        }

        Text Press(Transform parent, Vector2 anchor, float x, float y, float width, float height, string text, int size, Color back, System.Action click)
        {
            return ui.Button(UiKit.Rect(text.Length > 0 ? text : "Botao", parent, anchor, x, y, width, height), text, size, back, UiKit.Paper, click);
        }

        /// <summary>Altura das linhas de ajuste; nas opções, onde sobra espaço, são mais altas para o dedo.</summary>
        float rowHigh = 76f;
        const float OptionHigh = 92f;

        /// <summary>Título, seta para trás, valor e seta para a frente.</summary>
        Text Stepper(Transform parent, float y, float width, string label, System.Action<int> step, out Image swatch)
        {
            RectTransform r = UiKit.Rect(label, parent, TopLeft, 0f, y, width, rowHigh);
            ui.Box(r, ui.Panel, Faint, true);
            ui.Label(UiKit.Rect("Nome", r, Left, 24f, 0f, width - 380f, 60f), label, width < 600f ? 30 : 34, Mild, TextAnchor.MiddleLeft, false);
            float key = Mathf.Min(rowHigh - 12f, 74f);
            Arrow(r, -296f, key, rowHigh, -1, step);
            Arrow(r, -6f, key, rowHigh, 1, step);
            RectTransform box = UiKit.Rect("Valor", r, Right, -80f, 0f, 206f, 60f);
            swatch = ui.Box(UiKit.Rect("Cor", box, Center, 0f, 0f, 120f, 42f), ui.Panel, Color.white, false);
            swatch.enabled = false;
            Row(r, step).Tap = true;
            return ui.Label(box, "", 36, UiKit.Paper, TextAnchor.MiddleCenter, true);
        }

        Text Stepper(Transform parent, float y, float width, string label, System.Action<int> step)
        {
            Image unused;
            return Stepper(parent, y, width, label, step, out unused);
        }

        // ------------------------------------------------------------ início
        void BuildHome()
        {
            RectTransform m = New(Page.Home, false);
            RectTransform side = UiKit.Rect("Coluna", m, Left, 90f, 0f, 640f, 940f);
            UiKit.Shade(ui.Label(UiKit.Rect("Titulo", side, TopLeft, 0f, -4f, 640f, 150f), "RALLY CAR", 160, UiKit.Paper, TextAnchor.MiddleLeft, true));
            ui.Box(UiKit.Rect("Risco", side, TopLeft, 4f, -152f, 120f, 12f), ui.Panel, UiKit.Red, false);
            // O que vai ser corrido: mapa, voltas, carro e recorde.
            RectTransform next = UiKit.Rect("Resumo", side, TopLeft, 0f, -184f, 560f, 130f);
            ui.Box(next, ui.Panel, UiKit.Solid, false);
            homeMap = ui.Label(UiKit.Rect("Mapa", next, TopLeft, 26f, -8f, 508f, 44f), "", 40, UiKit.Paper, TextAnchor.MiddleLeft, true);
            homeRace = ui.Label(UiKit.Rect("Corrida", next, TopLeft, 26f, -50f, 508f, 36f), "", 30, Mild, TextAnchor.MiddleLeft, false);
            homeBest = ui.Label(UiKit.Rect("Recorde", next, TopLeft, 26f, -86f, 508f, 36f), "", 30, UiKit.Amber, TextAnchor.MiddleLeft, false);
            homeRun = Press(side, TopLeft, 0f, -330f, 340f, 130f, "CORRER", 64, UiKit.Red, Mark.Flag, delegate { race.LoadMap(Profile.Map, true, false); });
            Press(side, TopLeft, 356f, -330f, 204f, 130f, "MUNDO\nABERTO", 40, UiKit.Green, delegate { race.LoadMap(MapInfo.IndexOf("mundo"), true, true); }).lineSpacing = 0.72f;
            onlineLabel = Press(side, TopLeft, 0f, -476f, 560f, 100f, "ONLINE", 48, UiKit.Solid, Mark.People, delegate { race.Net.OpenPanel(); });
            Press(side, TopLeft, 0f, -592f, 272f, 100f, "GARAGEM", 42, UiKit.Solid, Mark.Car, delegate { shownCar = Profile.Car; Go(Page.Garage); });
            Press(side, TopLeft, 288f, -592f, 272f, 100f, "MAPAS", 42, UiKit.Solid, Mark.Pin, delegate { shownMap = Profile.Map; Go(Page.Maps); });
            Press(side, TopLeft, 0f, -708f, 272f, 92f, "OPÇÕES", 40, UiKit.Solid, Mark.Gear, delegate { before = Page.Home; Go(Page.Options); });
            screenLabel = Press(side, TopLeft, 288f, -708f, 272f, 92f, "TELA CHEIA", 36, UiKit.Solid, Mark.Expand, FullScreen);
            // Atalhos só fazem sentido para quem tem teclado.
            if (touching) return;
            RectTransform keys = UiKit.Rect("Teclas", m, BottomLeft, 90f, 36f, 1680f, 112f);
            ui.Box(keys, ui.Panel, UiKit.Solid, false);
            string[][] columns =
            {
                new[] { "W S", "acelera e freia", "A D", "vira" }, new[] { "ESPAÇO", "freio de mão", "E Q", "marchas" }, new[] { "C", "câmera", "V", "ver a frente" },
                new[] { "R", "voltar à pista", "T", "câmbio" }, new[] { "L", "traçado", "M", "mapa (passeio)" }, new[] { "MOUSE", "gira a câmera", "Z X", "limite" }
            };
            float[] at = { 28f, 306f, 614f, 858f, 1110f, 1354f }, wide = { 70f, 112f, 42f, 42f, 46f, 104f };
            for (int i = 0; i < columns.Length; i++) Keys(keys, at[i], -12f, 270f, wide[i], 44f, 28, columns[i]);
        }

        Text homeMap;

        void RefreshHome()
        {
            MapInfo map = MapInfo.All[Profile.Map];
            homeRun.text = map.Explore ? "EXPLORAR" : "CORRER";
            onlineLabel.text = race.Net.Tag.Length > 0 ? "ONLINE  •  " + race.Net.Tag : "ONLINE";
            onlineLabel.fontSize = Mathf.Min(48, 1000 / onlineLabel.text.Length);
            int laps = Profile.LapsOn(map);
            homeMap.text = map.Name;
            homeRace.text = (map.Explore ? "Passeio livre" : laps + (laps > 1 ? " voltas" : " volta")) + "   •   " + CarSpec.All[Profile.Car].Name;
            string suffix = Profile.Map == 0 ? "" : "." + map.Key;
            float run = PlayerPrefs.GetFloat("rally.melhorCorrida" + suffix + Profile.LapSuffix(map, Profile.LapsOn(map)), 0f), lap = PlayerPrefs.GetFloat("rally.melhorVolta" + suffix, 0f);
            homeBest.text = run > 0f ? "Recorde " + RaceManager.FormatTime(run) + "   •   Melhor volta " + RaceManager.FormatTime(lap) : map.Explore ? "Drift vale moedas" : "Ainda sem recorde neste mapa";
        }

        void Home()
        {
            if (race.State == RaceState.Menu && race.Shown != Profile.Car) race.ShowCar(Profile.Car);
            Go(Page.Home);
        }

        // ------------------------------------------------------------ garagem e loja
        void BuildGarage()
        {
            RectTransform m = New(Page.Garage, false);
            Swipe(m);
            RectTransform c = UiKit.Rect("Ficha", m, Left, 70f, 0f, 620f, 900f);
            ui.Box(c, ui.Panel, UiKit.Solid, true);
            carBrand = ui.Label(UiKit.Rect("Marca", c, TopLeft, 40f, -30f, 540f, 42f), "", 34, UiKit.Amber, TextAnchor.MiddleLeft, true);
            carName = ui.Label(UiKit.Rect("Nome", c, TopLeft, 40f, -72f, 560f, 96f), "", 88, UiKit.Paper, TextAnchor.MiddleLeft, true);
            carKind = ui.Label(UiKit.Rect("Tipo", c, TopLeft, 40f, -176f, 550f, 100f), "", 34, Mild, TextAnchor.UpperLeft, false);
            carKind.lineSpacing = 0.85f;
            string[] names = { "VELOCIDADE", "FORÇA", "ADERÊNCIA", "TERRENO RUIM" };
            bars = new RectTransform[names.Length];
            notes = new Text[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                float y = -296f - i * 78f;
                ui.Label(UiKit.Rect(names[i], c, TopLeft, 40f, y, 400f, 40f), names[i], 30, Mild, TextAnchor.MiddleLeft, false);
                notes[i] = ui.Label(UiKit.Rect("Valor", c, TopLeft, 440f, y, 140f, 40f), "", 32, UiKit.Paper, TextAnchor.MiddleRight, true);
                RectTransform b = UiKit.Rect("Barra", c, TopLeft, 40f, y - 42f, 540f, 16f);
                ui.Box(b, ui.Panel, Quiet, false);
                bars[i] = UiKit.Fill("Nota", b);
                ui.Box(bars[i], ui.Panel, UiKit.Amber, false);
            }
            partsButton = Press(c, TopLeft, 40f, -630f, 262f, 110f, "PEÇAS", 48, UiKit.Red, Mark.Wrench, delegate { Go(Page.Parts); }).transform.parent.gameObject;
            workLabel = Press(c, TopLeft, 318f, -630f, 262f, 110f, "VISUAL", 46, Quiet, Mark.Drop, delegate { Go(Page.Workshop); });
            workButton = workLabel.transform.parent.gameObject;
            buyLabel = Press(c, TopLeft, 40f, -630f, 540f, 110f, "COMPRAR", 50, UiKit.Red, Mark.Coin, BuyCar);
            buyButton = buyLabel.transform.parent.gameObject;
            creatorButton = Press(c, TopLeft, 40f, -756f, 262f, 104f, "CRIADOR", 44, Quiet, Mark.Blocks, delegate { Go(Page.Creator); }).transform.parent.gameObject;
            leaveGarage = (RectTransform)Press(c, TopLeft, 318f, -756f, 262f, 104f, "VOLTAR", 44, Quiet, Mark.Back, Home).transform.parent;
            // Setas grandes dos dois lados do contador, embaixo do carro.
            Press(m, BottomRight, -760f, 60f, 130f, 130f, "", 10, UiKit.Solid, Mark.Left, delegate { TurnCar(-1); });
            Press(m, BottomRight, -70f, 60f, 130f, 130f, "", 10, UiKit.Solid, Mark.Right, delegate { TurnCar(1); });
            RectTransform t = UiKit.Rect("Contador", m, BottomRight, -220f, 60f, 520f, 130f);
            ui.Box(t, ui.Panel, UiKit.Solid, true);
            carCount = ui.Label(UiKit.Rect("Numero", t, Top, 0f, -14f, 500f, 56f), "", 44, UiKit.Paper, TextAnchor.MiddleCenter, true);
            carState = ui.Label(UiKit.Rect("Estado", t, Bottom, 0f, 14f, 500f, 44f), "", 32, UiKit.Amber, TextAnchor.MiddleCenter, false);
            Press(m, TopRight, -36f, -140f, 400f, 84f, "SORTEAR NOMES", 38, UiKit.Solid, Mark.Dice, delegate { Profile.DrawNames(); race.Net.SendNames(); race.Refit(); RefreshGarage(); });
        }

        Text[] notes;
        Text carState;

        void Swipe(RectTransform parent)
        {
            RectTransform s = UiKit.Fill("Deslizar", parent);
            s.offsetMin = new Vector2(700f, 0f);
            ui.Box(s, null, new Color(0f, 0f, 0f, 0f), true);
            SwipeArea area = s.gameObject.AddComponent<SwipeArea>();
            area.Swiped = delegate (int way) { if (page == Page.Garage) TurnCar(way); };
            area.Turned = delegate (float degrees) { race.CameraRig.Spin += degrees; };
        }

        void TurnCar(int way)
        {
            int n = CarSpec.All.Length;
            shownCar = (shownCar + way + n) % n;
            RefreshGarage();
        }

        void BuyCar()
        {
            if (Profile.BuyCar(shownCar)) race.PlayCoin();
            coins.text = CoinText;
            RefreshGarage();
        }

        void RefreshGarage()
        {
            CarSpec s = Profile.Spec(shownCar);
            // O carro escolhido passa a ser o da corrida; um que ainda não foi comprado só aparece.
            if (Profile.OwnsCar(shownCar)) Profile.PickCar(shownCar);
            if (race.Shown != shownCar) race.ShowCar(shownCar);
            bool mine = Profile.OwnsCar(shownCar);
            carBrand.text = s.Brand;
            carName.text = s.Name;
            carName.fontSize = Mathf.Min(88, 1080 / Mathf.Max(1, s.Name.Length));
            carKind.text = s.Kind + "  •  " + s.Horsepower + " cv\n" + s.Summary;
            float[] scores = { s.SpeedScore, s.PowerScore, s.GripScore, s.OffRoadScore };
            for (int i = 0; i < bars.Length; i++) 
            {
                bars[i].anchorMax = new Vector2(0.08f + 0.92f * Mathf.Clamp01(scores[i]), 1f);
                notes[i].text = Mathf.RoundToInt(Mathf.Clamp01(scores[i]) * 100f).ToString();
            }
            workButton.SetActive(mine);
            partsButton.SetActive(mine);
            creatorButton.SetActive(mine);
            leaveGarage.anchoredPosition = new Vector2(mine ? 318f : 40f, -756f);
            leaveGarage.sizeDelta = new Vector2(mine ? 262f : 540f, 104f);
            buyButton.SetActive(!mine);
            bool enough = Profile.CanPay(s.Price);
            buyLabel.text = enough ? "COMPRAR  " + s.Price : "FALTAM " + (s.Price - Profile.Coins) + " MOEDAS";
            buyLabel.transform.parent.GetComponent<Button>().interactable = enough;
            carCount.text = "CARRO " + (shownCar + 1) + " / " + CarSpec.All.Length;
            carState.text = mine ? "É seu e está escolhido" : "Custa " + s.Price + " moedas";
        }

        // ------------------------------------------------------------ personalização
        void BuildWorkshop()
        {
            RectTransform m = New(Page.Workshop, false);
            Swipe(m);
            RectTransform c = UiKit.Rect("Oficina", m, Left, 70f, 0f, 640f, 1012f);
            ui.Box(c, ui.Panel, UiKit.Solid, true);
            string[] names = { "PINTURA", "ACABAMENTO", "RODAS", "COR DA RODA", "AEROFÓLIO", "ADESIVO", "COR ADESIVO", "NÚMERO", "SUSPENSÃO" };
            Head(c, 30f, -22f, Mark.Drop, "VISUAL", 60);
            RectTransform list = UiKit.Rect("Lista", c, TopLeft, 30f, -106f, 580f, 752f);
            for (int i = 0; i < names.Length; i++)
            {
                int part = i < 8 ? i : 9; // a cor da lente (8) continua gravada, mas não se escolhe mais
                partValues[i] = Stepper(list, -i * 84f, 580f, names[i], delegate (int way) { Change(part, way); }, out partSwatches[i]);
            }
            Press(c, TopLeft, 30f, -872f, 282f, 108f, "PRONTO", 48, UiKit.Red, Mark.Check, delegate { Profile.SaveLook(shownCar); Go(Page.Garage); });
            Press(c, TopLeft, 328f, -872f, 282f, 108f, "ORIGINAL", 42, Quiet, Mark.Again, delegate { Profile.ResetLook(shownCar); race.Refit(); RefreshWorkshop(); });
        }

        void Change(int part, int way)
        {
            Profile.Look(shownCar).Step(part, way);
            Profile.SaveLook(shownCar);
            race.Refit();
            RefreshWorkshop();
        }

        void RefreshWorkshop()
        {
            CarLook l = Profile.Look(shownCar);
            Swatch(0, CarLook.Paints[l.Paint]);
            partValues[1].text = CarLook.Finishes[l.Finish];
            partValues[2].text = CarLook.Wheels[l.Wheel];
            Swatch(3, CarLook.Rims[l.Rim]);
            partValues[4].text = CarLook.Wings[l.Wing];
            partValues[5].text = CarLook.Decals[l.Decal];
            Swatch(6, CarLook.Paints[l.DecalColor]);
            partValues[7].text = l.Number.ToString();
            partValues[8].text = CarLook.Heights[l.Height];
        }

        void Swatch(int i, Color c)
        {
            partSwatches[i].enabled = true;
            partSwatches[i].color = c;
        }

        // ------------------------------------------------------------ peças
        void BuildParts()
        {
            RectTransform m = New(Page.Parts, false);
            RectTransform c = UiKit.Rect("Pecas", m, Left, 40f, 0f, 1000f, 1040f);
            ui.Box(c, ui.Panel, UiKit.Solid, true);
            tuneSheet = ui.Label(UiKit.Rect("Ficha", c, TopLeft, 34f, -16f, 940f, 56f), "", 40, UiKit.Amber, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < CarParts.Count; i++)
            {
                int part = i;
                RectTransform r = UiKit.Rect(CarParts.Names[i], c, TopLeft, 30f, -84f - i * 102f, 940f, 94f);
                ui.Box(r, ui.Panel, Faint, true);
                ui.Label(UiKit.Rect("Nome", r, TopLeft, 24f, -8f, 300f, 40f), CarParts.Names[i], 36, UiKit.Paper, TextAnchor.MiddleLeft, true);
                tuneEffects[i] = ui.Label(UiKit.Rect("Efeito", r, TopLeft, 24f, -50f, 500f, 36f), "", 28, Mild, TextAnchor.MiddleLeft, false);
                Arrow(r, -338f, 72f, 94f, -1, delegate (int way) { ViewPart(part, way); });
                tuneValues[i] = ui.Label(UiKit.Rect("Nivel", r, TopRight, -82f, -8f, 250f, 78f), "", 30, UiKit.Paper, TextAnchor.MiddleCenter, true);
                tuneValues[i].lineSpacing = 0.80f;
                Arrow(r, -8f, 72f, 94f, 1, delegate (int way) { ViewPart(part, way); });
                Row(r, delegate (int way) { ViewPart(part, way); }).Tap = true;
            }
            Press(c, TopLeft, 30f, -910f, 300f, 104f, "PRONTO", 48, Quiet, Mark.Check, CloseParts);
            Press(c, TopLeft, 346f, -910f, 250f, 104f, "ACELERAR", 38, Quiet, Mark.Sound, delegate { race.Rev(); });
            buyParts = Press(c, TopLeft, 612f, -910f, 358f, 104f, "COMPRAR", 40, UiKit.Red, Mark.Coin, BuyParts);
        }

        Text buyParts;

        void OpenParts()
        {
            viewed = CarParts.Load(Profile.Parts(shownCar).Save());
            RefreshParts();
        }

        /// <summary>Um nível já comprado é montado na hora; os outros aparecem no carro para ver e ouvir antes de pagar.</summary>
        void ViewPart(int part, int way)
        {
            int n = CarParts.Top(part) + 1;
            viewed.Fitted[part] = (viewed.Fitted[part] + way + n) % n;
            if (viewed.Fitted[part] <= Profile.Parts(shownCar).Owned[part]) Profile.FitPart(shownCar, part, viewed.Fitted[part]);
            race.Refit(viewed);
            if (part == CarParts.Engine || part == CarParts.Turbo || part == CarParts.Exhaust) race.Rev();
            RefreshParts();
        }

        int PartsCost()
        {
            int cost = 0;
            for (int i = 0; i < CarParts.Count; i++)
                if (viewed.Fitted[i] > Profile.Parts(shownCar).Owned[i]) cost += CarParts.Price(CarSpec.All[shownCar], i, viewed.Fitted[i]);
            return cost;
        }

        void BuyParts()
        {
            if (!Profile.CanPay(PartsCost())) return;
            bool any = false;
            for (int i = 0; i < CarParts.Count; i++)
                if (viewed.Fitted[i] > Profile.Parts(shownCar).Owned[i]) any |= Profile.BuyPart(shownCar, i, viewed.Fitted[i]);
            if (any) race.PlayCoin();
            coins.text = CoinText;
            race.Refit();
            OpenParts();
        }

        /// <summary>O que só estava sendo olhado sai do carro.</summary>
        void CloseParts()
        {
            race.Refit();
            Go(Page.Garage);
        }

        void RefreshParts()
        {
            CarParts mine = Profile.Parts(shownCar);
            for (int i = 0; i < CarParts.Count; i++)
            {
                int level = viewed.Fitted[i];
                bool owned = level <= mine.Owned[i];
                tuneEffects[i].text = level == 0 ? "Peça de fábrica" : CarParts.Effect(CarSpec.All[shownCar], i, level);
                tuneValues[i].text = CarParts.LevelName(CarSpec.All[shownCar], i, level) + "\n" + (owned ? "MONTADO" : CarParts.Price(CarSpec.All[shownCar], i, level) + " MOEDAS");
                tuneValues[i].color = owned ? UiKit.Paper : UiKit.Amber;
            }
            CarSpec now = Profile.Spec(shownCar), next = CarBuild.Apply(viewed.Apply(CarSpec.All[shownCar]), Profile.Look(shownCar));
            tuneSheet.text = now.Name + "   " + Swap(now.Horsepower, next.Horsepower) + " cv   " + Swap(Mathf.RoundToInt(now.Mass), Mathf.RoundToInt(next.Mass)) + " kg   "
                + Swap(Mathf.RoundToInt(now.TopSpeedKmh), Mathf.RoundToInt(next.TopSpeedKmh)) + " km/h";
            // Nome comprido e três trocas de número: a letra diminui para caber na linha.
            tuneSheet.fontSize = Mathf.Min(40, 2480 / Mathf.Max(1, tuneSheet.text.Length));
            int cost = PartsCost();
            bool enough = Profile.CanPay(cost);
            buyParts.text = cost == 0 ? "TUDO MONTADO" : enough ? "COMPRAR  " + cost : "FALTAM  " + (cost - Profile.Coins);
            buyParts.transform.parent.GetComponent<Button>().interactable = cost > 0 && enough;
        }

        static string Swap(int now, int next) { return now == next ? now.ToString() : now + " > " + next; }

        // ------------------------------------------------------------ criador de carros
        static readonly string[] BuildNames = { "FRENTE", "TRASEIRA", "CABINE", "KIT DO CARRO", "BLINDAGEM", "ESPINHOS NA RODA" };
        readonly Text[] buildValues = new Text[6], buildEffects = new Text[6];
        Text buildSheet;

        void BuildCreator()
        {
            RectTransform m = New(Page.Creator, false);
            Swipe(m);
            RectTransform c = UiKit.Rect("Criador", m, Left, 40f, 0f, 1000f, 860f);
            ui.Box(c, ui.Panel, UiKit.Solid, true);
            buildSheet = ui.Label(UiKit.Rect("Ficha", c, TopLeft, 34f, -18f, 940f, 60f), "", 40, UiKit.Amber, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < BuildNames.Length; i++)
            {
                int part = i;
                RectTransform r = UiKit.Rect(BuildNames[i], c, TopLeft, 30f, -92f - i * 104f, 940f, 96f);
                ui.Box(r, ui.Panel, Faint, true);
                ui.Label(UiKit.Rect("Nome", r, TopLeft, 24f, -8f, 420f, 42f), BuildNames[i], 36, UiKit.Paper, TextAnchor.MiddleLeft, true);
                buildEffects[i] = ui.Label(UiKit.Rect("Efeito", r, TopLeft, 24f, -52f, 520f, 36f), "", 26, Mild, TextAnchor.MiddleLeft, false);
                Arrow(r, -328f, 72f, 96f, -1, delegate (int way) { Rebuild(part, way); });
                buildValues[i] = ui.Label(UiKit.Rect("Valor", r, TopRight, -82f, -9f, 240f, 78f), "", 32, UiKit.Paper, TextAnchor.MiddleCenter, true);
                buildValues[i].lineSpacing = 0.80f;
                Arrow(r, -8f, 72f, 96f, 1, delegate (int way) { Rebuild(part, way); });
                Row(r, delegate (int way) { Rebuild(part, way); }).Tap = true;
            }
            Press(c, TopLeft, 30f, -732f, 300f, 104f, "PRONTO", 48, UiKit.Red, Mark.Check, delegate { Go(Page.Garage); });
            Press(c, TopLeft, 346f, -732f, 300f, 104f, "MISTURAR", 44, Quiet, Mark.Dice, Mix);
            Press(c, TopLeft, 662f, -732f, 308f, 104f, "ORIGINAL", 44, Quiet, Mark.Again, delegate
            {
                CarLook l = Profile.Look(shownCar);
                l.Nose = l.Tail = l.Cab = l.Kit = l.Armor = l.Spikes = 0;
                Rebuilt();
            });
        }

        void Rebuild(int part, int way)
        {
            Profile.Look(shownCar).Step(10 + part, way, CarSpec.All[shownCar]);
            Rebuilt();
        }

        /// <summary>Sorteia uma mistura inteira.</summary>
        void Mix()
        {
            CarLook l = Profile.Look(shownCar);
            for (int part = 10; part < 16; part++)
                for (int k = Random.Range(0, 15); k > 0; k--) l.Step(part, 1, CarSpec.All[shownCar]);
            Rebuilt();
        }

        void Rebuilt()
        {
            Profile.SaveLook(shownCar);
            race.Refit();
            RefreshCreator();
        }

        void RefreshCreator()
        {
            CarLook l = Profile.Look(shownCar);
            CarSpec own = CarSpec.All[shownCar], now = Profile.Spec(shownCar);
            Kit kit = Kit.Of(own);
            int[] from = { l.Nose, l.Tail, l.Cab };
            for (int i = 0; i < 3; i++)
            {
                CarSpec d = Kit.Donor(from[i]);
                buildValues[i].text = d == null ? "ORIGINAL" : d.Name.Length > 14 ? d.Name.Insert(d.Name.IndexOf(' ') + 1, "\n") : d.Name;
                buildEffects[i].text = own.Open ? "Carro de tubos não troca a lataria" : own.Fixed ? "Este carro é inteiriço: não troca a lataria" : d == null ? "A peça deste carro" : "Veio de outro carro: " + d.Kind;
            }
            buildValues[3].text = l.Kit > 0 ? kit.Name : "SEM KIT";
            buildEffects[3].text = l.Kit > 0 ? kit.Effect : "Só este carro tem: " + kit.Name;
            buildValues[4].text = CarBuild.Armors[l.Armor];
            buildEffects[4].text = l.Armor > 0 ? CarBuild.ArmorEffects[l.Armor] : "Protege das batidas e empurra a terra";
            buildValues[5].text = CarBuild.Spikes[l.Spikes];
            buildEffects[5].text = l.Spikes > 0 ? CarBuild.SpikeEffects[l.Spikes] : "Para furar o pneu dos outros";
            buildSheet.text = now.Name + "   " + now.Horsepower + " cv   " + Mathf.RoundToInt(now.Mass) + " kg   " + Mathf.RoundToInt(now.TopSpeedKmh) + " km/h";
            buildSheet.fontSize = Mathf.Min(40, 2480 / Mathf.Max(1, buildSheet.text.Length));
        }

        // ------------------------------------------------------------ mapas
        void BuildMaps()
        {
            RectTransform m = New(Page.Maps, true);
            RectTransform top = UiKit.Rect("Alto", m, Top, 0f, -30f, 1736f, 84f);
            Head(top, 0f, -8f, Mark.Pin, "MAPAS", 72);
            int n = MapInfo.All.Length;
            cards = new Image[n];
            cardPrices = new Text[n];
            cardRoutes = new RawImage[n];
            cardLocks = new GameObject[n];
            // Duas fileiras: percurso à esquerda, nome e resumo ao lado.
            const int across = 5;
            const float width = 334f, high = 246f, gap = 16f;
            RectTransform grid = UiKit.Rect("Cartoes", m, Top, 0f, -124f, across * width + (across - 1) * gap, 2f * high + gap);
            for (int i = 0; i < n; i++)
            {
                int map = i;
                RectTransform c = UiKit.Rect(MapInfo.All[i].Name, grid, TopLeft, i % across * (width + gap), -(i / across) * (high + gap), width, high);
                Press(c, Center, 0f, 0f, width, high, "", 10, UiKit.Solid, delegate { PickMap(map); });
                cards[i] = c.GetChild(0).GetComponent<Image>();
                RectTransform pic = UiKit.Rect("Percurso", c, TopLeft, 10f, -66f, 134f, 134f);
                cardRoutes[i] = pic.gameObject.AddComponent<RawImage>();
                cardRoutes[i].raycastTarget = false;
                cardRoutes[i].enabled = false;
                ui.Label(UiKit.Rect("Nome", c, TopLeft, 22f, -8f, 300f, 52f), MapInfo.All[i].Name, 40, UiKit.Paper, TextAnchor.MiddleLeft, true);
                Text about = ui.Label(UiKit.Rect("Resumo", c, TopLeft, 152f, -64f, 168f, 124f), MapInfo.All[i].Summary, 26, Mild, TextAnchor.UpperLeft, false);
                about.horizontalOverflow = HorizontalWrapMode.Wrap;
                about.lineSpacing = 0.80f;
                cardPrices[i] = ui.Label(UiKit.Rect("Preco", c, BottomLeft, 62f, 10f, 260f, 44f), "", 32, UiKit.Amber, TextAnchor.MiddleLeft, true);
                MenuIcon locked = Sketch.On<MenuIcon>(UiKit.Rect("Cadeado", c, BottomLeft, 22f, 17f, 30f, 30f));
                locked.color = UiKit.Amber;
                locked.Mark = Mark.Lock;
                cardLocks[i] = locked.gameObject;
            }
            mapBest = ui.Label(UiKit.Rect("Recorde", m, Top, 0f, -640f, 1700f, 44f), "", 36, UiKit.Amber, TextAnchor.MiddleCenter, false);
            const float third = 568f;
            RectTransform[] column = new RectTransform[3];
            for (int i = 0; i < 3; i++) column[i] = UiKit.Rect("Ajustes " + i, m, Top, (i - 1) * (third + 16f), -694f, third, 164f);
            rivalsValue = Stepper(column[0], 0f, third, "ADVERSÁRIOS", delegate (int way) { Profile.StepRivals(way); RefreshMaps(); });
            levelValue = Stepper(column[0], -84f, third, "DIFICULDADE", delegate (int way) { Profile.SetLevel((Difficulty)(((int)Profile.Level + way + 3) % 3)); RefreshMaps(); });
            lapsValue = Stepper(column[1], 0f, third, "VOLTAS", delegate (int way) { Profile.StepLaps(way); RefreshMaps(); });
            contactValue = Stepper(column[1], -84f, third, "COLISÃO", delegate { Profile.SetContact(!Profile.Contact); RefreshMaps(); });
            lineValue = Stepper(column[2], 0f, third, "TRAÇADO", delegate (int way) { race.StepLine(way); RefreshMaps(); });
            Press(column[2], TopLeft, 0f, -84f, third, 76f, "CORRER OU PASSEAR ONLINE", 36, UiKit.Solid, Mark.People, delegate { race.Net.OpenPanel(); });
            RectTransform go = UiKit.Rect("Acoes", m, Top, 0f, -878f, 1736f, 130f);
            Press(go, TopLeft, 0f, 0f, 340f, 130f, "VOLTAR", 48, Quiet, Mark.Back, Home);
            freeButton = Press(go, TopLeft, 364f, 0f, 660f, 130f, "PASSEIO LIVRE", 52, UiKit.Green, Mark.Globe, delegate { race.LoadMap(Profile.Map, true, true); }).transform.parent.gameObject;
            runLabel = Press(go, TopLeft, 1048f, 0f, 688f, 130f, "CORRER", 66, UiKit.Red, Mark.Flag, RunOrBuy);
        }

        GameObject[] cardLocks;

        static readonly string[] LineShort = { "DESLIGADO", "NAS FREADAS", "COMPLETO" }, RateNames = { "AUTO", "30", "60", "LIVRE" };

        /// <summary>Comprimento da rodovia do mundo aberto, em centenas de metros.</summary>
        const int WorldKm = 82;

        void PickMap(int i) { shownMap = i; RefreshMaps(); }

        void RunOrBuy()
        {
            if (Profile.OwnsMap(shownMap)) { race.LoadMap(Profile.Map, true, false); return; }
            if (Profile.BuyMap(shownMap)) race.PlayCoin();
            coins.text = CoinText;
            RefreshMaps();
        }

        void RefreshMaps()
        {
            bool mine = Profile.OwnsMap(shownMap);
            if (mine) Profile.PickMap(shownMap);
            for (int i = 0; i < cards.Length; i++)
            {
                bool open = Profile.OwnsMap(i);
                cards[i].color = i == shownMap ? new Color(0.13f, 0.22f, 0.34f, 0.97f) : UiKit.Solid;
                cards[i].GetComponent<Bevel>().Edge(i == shownMap ? UiKit.Amber : Color.white, i == shownMap ? 3f : 1f);
                cardRoutes[i].color = open ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                cardPrices[i].text = open ? "" : MapInfo.All[i].Price + " moedas";
                cardLocks[i].SetActive(!open);
            }
            MapInfo map = MapInfo.All[shownMap];
            int laps = Profile.LapsOn(map);
            float run = PlayerPrefs.GetFloat("rally.melhorCorrida" + (shownMap == 0 ? "" : "." + map.Key) + Profile.LapSuffix(map, laps), 0f);
            mapBest.text = map.Explore ? "Rodovia de " + (WorldKm / 10f).ToString("0.0") + " km, trilhas e cidade   •   sem corrida: só explorar   •   drift vale moedas" : laps + (laps > 1 ? " voltas" : " volta") + "   •   vitória vale " + Profile.Reward(1, map, Profile.Level, false, laps, Profile.Rivals) + " moedas" + (run > 0f ? "   •   recorde " + RaceManager.FormatTime(run) : "");
            rivalsValue.text = Profile.Rivals == 0 ? "NENHUM" : Profile.Rivals.ToString();
            levelValue.text = LevelNames[(int)Profile.Level];
            lapsValue.text = Profile.Laps == 0 ? "DO MAPA: " + map.Laps : laps.ToString();
            lineValue.text = LineShort[Profile.Line];
            contactValue.text = Profile.Contact ? "LIGADO" : "DESLIGADO";
            freeButton.SetActive(mine && !map.Explore);
            bool enough = mine || Profile.CanPay(map.Price);
            runLabel.text = mine ? map.Explore ? "EXPLORAR" : "CORRER" : enough ? "COMPRAR  " + map.Price : "FALTAM " + (map.Price - Profile.Coins);
            runLabel.transform.parent.GetComponent<Button>().interactable = enough;
        }

        /// <summary>Desenha o percurso de cada cartão, um por quadro, na primeira vez que a página abre.</summary>
        IEnumerator DrawRoutes()
        {
            for (int i = 0; i < cardRoutes.Length; i++)
            {
                if (cardRoutes[i].enabled) continue;
                yield return null;
                if (cardRoutes[i].enabled) continue; // a página foi reaberta e a outra volta já desenhou este
                Rect area;
                cardRoutes[i].texture = MiniMap.Paint(new TrackLayout(MapInfo.All[i]), 256, out area);
                cardRoutes[i].enabled = true;
            }
        }

        // ------------------------------------------------------------ opções
        void BuildOptions()
        {
            RectTransform m = New(Page.Options, true);
            RectTransform c = UiKit.Rect("Cartao", m, Center, 0f, 0f, 1730f, 890f);
            ui.Box(c, ui.Panel, UiKit.Solid, true);
            Head(c, 50f, -28f, Mark.Gear, "OPÇÕES", 64);
            for (int i = 0; i < tabs.Length; i++)
            {
                int t = i;
                tabMarks[i] = Press(c, TopRight, -50f - (tabs.Length - 1 - i) * 282f, -22f, 270f, 80f, tabs[i], 36, Quiet, TabMarks[i], delegate { OpenTab(t); }).transform.parent.GetComponent<Image>();
                tabPages[i] = UiKit.Rect("Aba " + tabs[i], c, TopLeft, 50f, -134f, 1630f, 600f);
            }
            rowHigh = OptionHigh;
            // Jogo.
            RectTransform list = Column(0, 0), other = Column(0, 1);
            gearboxValue = Stepper(list, 0f, 800f, "CÂMBIO", delegate { race.ToggleGearbox(); RefreshOptions(); });
            lineOption = Stepper(list, -102f, 800f, "TRAÇADO IDEAL", delegate (int way) { race.StepLine(way); RefreshOptions(); });
            clockValue = Stepper(list, -204f, 800f, "HORA DO DIA", delegate (int way) { race.StepClock(way); RefreshOptions(); });
            weatherValue = Stepper(list, -306f, 800f, "CLIMA", delegate (int way) { race.Weather.Step(way); RefreshOptions(); });
            panelValue = Stepper(other, 0f, 800f, "PAINEL", delegate { ControlSettings.TogglePanel(); RefreshOptions(); });
            mapValue = Stepper(other, -102f, 800f, "MAPA PEQUENO", delegate { ControlSettings.ToggleMap(); RefreshOptions(); });
            // Só para a conta que tem esse poder no banco.
            enemyValue = Stepper(other, -306f, 800f, "INIMIGO", delegate (int way) { PickEnemy(way); RefreshOptions(); });
            enemyRow = enemyValue.transform.parent.gameObject;
            boomLabel = Press(other, TopLeft, 0f, -408f, 800f, OptionHigh, "EXPLODIR E MANDAR PARA TRÁS", 38, UiKit.Red, Mark.Boom, delegate
            {
                if (race.State == RaceState.Paused) race.SetPaused(false);
                race.Blow(enemy);
            });
            // Áudio.
            list = Column(1, 0);
            other = Column(1, 1);
            volume = Bar(list, 0f, "VOLUME GERAL", Profile.SetVolume);
            engineVolume = Bar(list, -102f, "MOTOR", Profile.SetEngineVolume);
            ambientVolume = Bar(list, -204f, "AMBIENTE", ControlSettings.SetAmbient);
            musicVolume = Bar(list, -306f, "MÚSICA", Profile.SetMusicVolume);
            Press(other, TopLeft, 0f, 0f, 800f, OptionHigh, "PRÓXIMA MÚSICA", 38, Quiet, Mark.Next, WebBridge.NextTrack);
            Note(other, -116f, "Ambiente: cidade, mata, mar, bichos, chuva no teto e o trânsito.\nCom a câmera dentro do carro, o som de fora fica abafado.");
            // Gráficos.
            list = Column(2, 0);
            other = Column(2, 1);
            qualityValue = Stepper(list, 0f, 800f, "QUALIDADE", delegate { quality.Next(); });
            rateValue = Stepper(list, -102f, 800f, "QUADROS POR SEG.", delegate (int way) { quality.StepRate(way); RefreshOptions(); });
            meterValue = Stepper(list, -204f, 800f, "MEDIDOR", delegate { Meter = !Meter; PlayerPrefs.SetInt(MeterKey, Meter ? 1 : 0); RefreshOptions(); });
            screenLabel2 = Press(list, TopLeft, 0f, -306f, 800f, OptionHigh, "TELA CHEIA", 38, Quiet, Mark.Expand, FullScreen);
            // Controles.
            list = Column(3, 0);
            other = Column(3, 1);
            senseBar = Bar(list, 0f, "SENSIBILIDADE", ControlSettings.SetSensitivity);
            deadBar = Bar(list, -102f, "FOLGA DO ANALÓGICO", ControlSettings.SetDeadZone);
            rumbleValue = Stepper(list, -204f, 800f, "VIBRAÇÃO", delegate { ControlSettings.ToggleRumble(); RefreshOptions(); });
            steerValue = Stepper(list, -306f, 800f, "DIREÇÃO NA TELA", delegate (int way) { ControlSettings.StepSteering(way); RefreshOptions(); });
            Press(list, TopLeft, 0f, -408f, 800f, OptionHigh, "EDITAR CONTROLES DA TELA", 38, Quiet, Mark.Hand, OpenLayout);
            tiltNote = Note(list, -520f, "");
            RectTransform help = UiKit.Rect("Ajuda", other, TopLeft, 0f, 0f, 800f, 560f);
            ui.Box(help, ui.Panel, Faint, false);
            ui.Label(UiKit.Rect("Titulo", help, TopLeft, 28f, -10f, 740f, 44f), "CONTROLE", 34, UiKit.Paper, TextAnchor.MiddleLeft, true);
            Keys(help, 28f, -56f, 380f, 130f, 42f, 28, new[] { "RT  LT", "acelera e freia", "A", "freio de mão", "RB  LB", "marchas", "SELECT", "volta à pista", "START", "pausa" });
            Keys(help, 410f, -56f, 380f, 130f, 42f, 28, new[] { "ALAVANCAS", "direção e câmera", "Y", "troca a câmera", "CIMA", "câmbio", "ESQUERDA", "traçado", "BAIXO", "mapa" });
            ui.Label(UiKit.Rect("Titulo", help, TopLeft, 28f, -284f, 740f, 44f), "NOS MENUS", 34, UiKit.Paper, TextAnchor.MiddleLeft, true);
            Keys(help, 28f, -330f, 760f, 220f, 42f, 28, new[] { "SETAS", "andam entre os botões e mudam o valor", "A  OU  ENTER", "confirma", "B  OU  ESC", "volta", "RB  LB", "troca de aba, de carro ou de mapa", "TAB", "passa por todos os botões" });
            MoreOptions(Column(0, 1), Column(2, 1));
            rowHigh = 76f;
            Press(c, Bottom, 0f, 28f, 800f, 100f, "PRONTO", 50, UiKit.Red, Mark.Check, delegate { Go(before); });
        }

        static readonly Mark[] TabMarks = { Mark.Flag, Mark.Sound, Mark.Expand, Mark.Hand };
        static readonly string[] tabs = { "JOGO", "ÁUDIO", "GRÁFICOS", "CONTROLES" }, SteerNames = { "VOLANTE", "SETAS", "INCLINAR" };
        readonly Image[] tabMarks = new Image[tabs.Length];
        readonly RectTransform[] tabPages = new RectTransform[tabs.Length];
        int tab;
        Text panelValue, mapValue, rumbleValue, steerValue, tiltNote;
        SlideBar ambientVolume, senseBar, deadBar;

        /// <summary>Metade esquerda ou direita de uma aba.</summary>
        RectTransform Column(int page, int side)
        {
            string name = side == 0 ? "Lista" : "Lista 2";
            Transform there = tabPages[page].Find(name);
            return there != null ? (RectTransform)there : UiKit.Rect(name, tabPages[page], TopLeft, side * 830f, 0f, 800f, 600f);
        }

        Text Note(Transform parent, float y, string text)
        {
            Text t = ui.Label(UiKit.Rect("Dica", parent, TopLeft, 24f, y, 752f, 120f), text, 30, Mild, TextAnchor.UpperLeft, false);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.lineSpacing = 0.85f;
            return t;
        }

        void OpenTab(int i)
        {
            tab = i;
            last.Remove(Page.Options);
            if (focus != null) Focus(null);
            RefreshOptions();
        }

        /// <summary>Sombras, efeitos, alcance da visão e trânsito (MenusGraphics.cs).</summary>
        partial void MoreOptions(RectTransform game, RectTransform graphics);
        partial void RefreshMore();

        Text enemyValue, boomLabel;
        GameObject enemyRow;
        /// <summary>Carro escolhido para explodir; 0 = todos.</summary>
        int enemy;

        void PickEnemy(int way)
        {
            for (int tries = 0; tries <= race.Racers; tries++)
            {
                enemy = (enemy + way + race.Racers) % Mathf.Max(1, race.Racers);
                if (enemy == 0 || race.Running(enemy)) return;
            }
            enemy = 0;
        }

        SlideBar Bar(Transform parent, float y, string label, System.Action<float, bool> moved)
        {
            RectTransform r = UiKit.Rect(label, parent, TopLeft, 0f, y, 800f, rowHigh);
            ui.Box(UiKit.Fill("Fundo", r), ui.Panel, Faint, false);
            ui.Label(UiKit.Rect("Nome", r, Left, 24f, 0f, 320f, 60f), label, 34, Mild, TextAnchor.MiddleLeft, false);
            SlideBar bar = ui.Slider(UiKit.Rect("Valor", r, Right, -14f, 0f, 430f, rowHigh), moved);
            Row(r, delegate (int way) { bar.Set(Mathf.Round(bar.Value * 20f + way) / 20f); moved(bar.Value, true); });
            return bar;
        }

        /// <summary>A permissão do sensor chega depois do toque; o aviso acompanha.</summary>
        void TiltNote()
        {
            TiltState t = Immersion.Tilt;
            string text = ControlSettings.Steering != TouchSteer.Tilt ? "" : t == TiltState.Ready ? "Gire o celular como um volante. NIVELAR, na tela, acerta o meio." : t == TiltState.Denied ? "O navegador negou o sensor: o volante continua na tela." : t == TiltState.Missing ? "Este aparelho não tem o sensor de inclinação." : "Toque na tela e permita o uso do sensor de movimento.";
            if (tiltNote.text != text) tiltNote.text = text;
        }

        void RefreshOptions()
        {
            if (gearboxValue == null) return;
            volume.Set(Profile.Volume);
            engineVolume.Set(Profile.EngineVolume);
            musicVolume.Set(Profile.MusicVolume);
            for (int i = 0; i < tabs.Length; i++)
            {
                tabMarks[i].color = i == tab ? new Color(0.13f, 0.22f, 0.34f, 0.97f) : Quiet;
                tabMarks[i].GetComponent<Bevel>().Edge(i == tab ? UiKit.Amber : Color.white, i == tab ? 3f : 1f);
                if (tabPages[i].gameObject.activeSelf != (i == tab)) tabPages[i].gameObject.SetActive(i == tab);
            }
            ambientVolume.Set(ControlSettings.Ambient);
            senseBar.Set(Mathf.InverseLerp(ControlSettings.MinSense, ControlSettings.MaxSense, ControlSettings.Sensitivity));
            deadBar.Set(ControlSettings.DeadZone / ControlSettings.MaxDead);
            rumbleValue.text = ControlSettings.Rumble ? "LIGADA" : "DESLIGADA";
            steerValue.text = SteerNames[(int)ControlSettings.Steering];
            panelValue.text = ControlSettings.SimplePanel ? "SIMPLES" : "RELÓGIOS";
            mapValue.text = ControlSettings.WholeMap ? "INTEIRO" : "GIRANDO";
            RefreshMore();
            gearboxValue.text = race.Manual ? "MANUAL" : "AUTOMÁTICO";
            qualityValue.text = quality.Automatic ? "AUTO: " + TierNames[(int)quality.Tier] : TierNames[(int)quality.Tier];
            rateValue.text = RateNames[quality.Rate];
            lineOption.text = LineShort[Profile.Line];
            clockValue.text = RaceManager.ClockNames[race.Atmosphere.Clock];
            weatherValue.text = Weather.Names[race.Weather.Mode];
            bool racing = race.State == RaceState.Paused && race.Racers > 1;
            enemyRow.SetActive(Profile.Power);
            boomLabel.transform.parent.gameObject.SetActive(Profile.Power);
            if (!racing || enemy >= race.Racers || enemy > 0 && !race.Running(enemy)) enemy = 0;
            enemyValue.text = !racing ? "SÓ NA CORRIDA" : enemy == 0 ? "TODOS" : race.NameOf(enemy);
            enemyValue.fontSize = enemyValue.text.Length > 10 ? 26 : 36;
            boomLabel.transform.parent.GetComponent<Button>().interactable = racing;
            meterValue.text = Meter ? "LIGADO" : "DESLIGADO";
        }

        // ------------------------------------------------------------ tela cheia
        void FullScreen()
        {
            if (WebBridge.Mode == ScreenMode.Unsupported) { if (page != Page.Install) before = page == Page.Options ? before : page; Go(Page.Install); return; }
            WebBridge.ToggleFullscreen();
            StartCoroutine(RefreshSoon());
        }

        /// <summary>O navegador demora um instante para trocar de modo.</summary>
        IEnumerator RefreshSoon()
        {
            yield return new WaitForSecondsRealtime(0.6f);
            RefreshScreen();
        }

        void RefreshScreen()
        {
            ScreenMode s = WebBridge.Mode;
            string text = s == ScreenMode.Active ? "SAIR DA TELA CHEIA" : "TELA CHEIA";
            screenLabel.text = s == ScreenMode.Active ? "SAIR DA TELA" : text;
            screenLabel2.text = text;
            // Aberto pelo ícone já ocupa a tela toda.
            screenLabel.transform.parent.gameObject.SetActive(s != ScreenMode.Installed);
            screenLabel2.transform.parent.gameObject.SetActive(s != ScreenMode.Installed);
        }

        void BuildInstall()
        {
            RectTransform m = New(Page.Install, true);
            RectTransform c = UiKit.Rect("Cartao", m, Center, 0f, 0f, 1160f, 740f);
            ui.Box(c, ui.Panel, UiKit.Solid, true);
            Head(c, 60f, -50f, Mark.Expand, "TELA CHEIA NO SEU APARELHO", 60);
            string[] steps =
            {
                "Este navegador não deixa o jogo abrir a tela cheia.\nVocê pode colocar o jogo na tela de início:",
                "1.  Toque em Compartilhar.",
                "2.  Escolha Adicionar à Tela de Início.",
                "3.  Abra o Rally Car pelo ícone novo."
            };
            float[] y = { -160f, -312f, -382f, -452f };
            for (int i = 0; i < steps.Length; i++)
                ui.Label(UiKit.Rect("Passo " + i, c, TopLeft, 60f, y[i], 1040f, 100f), steps[i], 42, i == 0 ? Mild : UiKit.Paper, TextAnchor.UpperLeft, false);
            Press(c, Bottom, 0f, 46f, 700f, 110f, "ENTENDI", 50, UiKit.Red, Mark.Check, delegate { Go(before); });
        }

        // ------------------------------------------------------------ editor de controles
        void BuildLayout()
        {
            RectTransform m = New(Page.Layout, false);
            RectTransform c = UiKit.Rect("Barra", m, Top, 0f, -150f, 760f, 420f);
            ui.Box(c, ui.Panel, UiKit.Solid, true);
            layoutName = ui.Label(UiKit.Rect("Nome", c, Top, 0f, -18f, 700f, 50f), "", 38, UiKit.Paper, TextAnchor.MiddleCenter, true);
            ui.Label(UiKit.Rect("Tamanho", c, TopLeft, 36f, -86f, 260f, 84f), "TAMANHO", 34, Mild, TextAnchor.MiddleLeft, false);
            Press(c, TopRight, -230f, -86f, 180f, 84f, "", 10, Quiet, Mark.Less, delegate { layout.Resize(-0.1f); });
            Press(c, TopRight, -36f, -86f, 180f, 84f, "", 10, Quiet, Mark.More, delegate { layout.Resize(0.1f); });
            ui.Label(UiKit.Rect("Transparencia", c, TopLeft, 36f, -184f, 300f, 84f), "OPACIDADE", 34, Mild, TextAnchor.MiddleLeft, false);
            alphaBar = ui.Slider(UiKit.Rect("Valor", c, TopRight, -36f, -196f, 374f, 60f), delegate (float v, bool done) { layout.SetAlpha(v); });
            Press(c, TopLeft, 36f, -290f, 218f, 100f, "SALVAR", 42, UiKit.Red, delegate { layout.Save(); CloseLayout(); });
            Press(c, TopLeft, 271f, -290f, 218f, 100f, "RESTAURAR", 36, Quiet, delegate { layout.Restore(); });
            Press(c, TopLeft, 506f, -290f, 218f, 100f, "CANCELAR", 36, Quiet, CloseLayout);
        }

        void OpenLayout()
        {
            layout.Edit(true);
            Go(Page.Layout);
            RefreshLayout();
        }

        /// <summary>Sair sem salvar volta ao que estava gravado.</summary>
        void CloseLayout()
        {
            layout.Load();
            layout.Edit(false);
            Go(Page.Options);
        }

        void RefreshLayout()
        {
            if (layoutName == null) return;
            layoutName.text = layout.ChosenName.Length == 0 ? "Arraste um controle para mover" : layout.ChosenName + "   " + Mathf.RoundToInt(layout.ChosenSize * 100f) + "%";
            alphaBar.Set(layout.Alpha);
        }

        // ------------------------------------------------------------ mapa do passeio
        GameObject mapButton;
        RawImage land, roads;
        RectTransform pin;
        Text pinText;
        Rect worldArea;
        readonly RectTransform[] people = new RectTransform[RaceManager.MaxCars];
        readonly List<Text> places = new List<Text>();
        Vector2 chosen;
        bool picked;
        int drawn = -1, openedAt;
        Text goLabel;

        void BuildWorld()
        {
            RectTransform m = New(Page.World, true);
            RectTransform board = UiKit.Rect("Mapa", m, Left, 60f, 0f, 1010f, 1010f);
            ui.Box(board, ui.Panel, UiKit.Solid, true);
            RectTransform pic = UiKit.Rect("Desenho", board, Center, 0f, 0f, 980f, 980f);
            land = pic.gameObject.AddComponent<RawImage>();
            MapTap tap = pic.gameObject.AddComponent<MapTap>();
            tap.Tapped = PickPlace;
            roads = UiKit.Fill("Estradas", pic).gameObject.AddComponent<RawImage>();
            roads.raycastTarget = false;
            for (int i = people.Length - 1; i >= 0; i--)
            {
                people[i] = UiKit.Rect("Carro", pic, Center, 0f, 0f, i == 0 ? 30f : 20f, i == 0 ? 30f : 20f);
                ui.Box(people[i], ui.Disc, i == 0 ? UiKit.Red : UiKit.Amber, false);
            }
            pin = UiKit.Rect("Lugar", pic, Center, 0f, 0f, 44f, 44f);
            ui.Box(pin, ui.Ring, UiKit.Paper, false);
            ui.Box(UiKit.Rect("Ponto", pin, Center, 0f, 0f, 16f, 16f), ui.Disc, UiKit.Paper, false);

            RectTransform side = UiKit.Rect("Lado", m, Left, 1094f, 0f, 592f, 1010f);
            RectTransform card = UiKit.Rect("Cartao", side, TopLeft, 0f, 0f, 592f, 660f);
            ui.Box(card, ui.Panel, UiKit.Solid, true);
            Head(card, 30f, -28f, Mark.Pin, "MAPA", 72);
            pinText = ui.Label(UiKit.Rect("Dica", card, TopLeft, 30f, -122f, 532f, 210f), "", 38, Mild, TextAnchor.UpperLeft, false);
            pinText.horizontalOverflow = HorizontalWrapMode.Wrap;
            pinText.lineSpacing = 0.85f;
            MapKey(card, -300f, 30f, UiKit.Red, "Você");
            MapKey(card, -300f, 290f, UiKit.Amber, "Outros carros");
            goLabel = Press(card, TopLeft, 30f, -370f, 532f, 130f, "IR PARA LÁ", 56, UiKit.Red, Mark.Flag, delegate { if (picked) race.Teleport(chosen.x, chosen.y); });
            Press(card, TopLeft, 30f, -516f, 532f, 104f, "FECHAR", 46, Quiet, Mark.Back, CloseWorld);
        }

        /// <summary>Legenda do mapa: o ponto colorido e quem ele é.</summary>
        void MapKey(Transform parent, float y, float x, Color c, string text)
        {
            ui.Box(UiKit.Rect("Ponto", parent, TopLeft, x, y - 10f, 24f, 24f), ui.Disc, c, false);
            ui.Label(UiKit.Rect("Quem", parent, TopLeft, x + 38f, y, 220f, 44f), text, 32, Mild, TextAnchor.MiddleLeft, false);
        }

        void OpenWorld()
        {
            race.MapWanted = false;
            openedAt = Time.frameCount;
            if (drawn != race.Going) { drawn = race.Going; DrawWorld(); }
            picked = false;
            pin.gameObject.SetActive(false);
            goLabel.transform.parent.GetComponent<Button>().interactable = false;
            pinText.text = "Toque no mapa para escolher um lugar. Você aparece na estrada mais próxima.";
            FollowWorld();
        }

        void DrawWorld()
        {
            if (land.texture != null) Destroy(land.texture);
            if (roads.texture != null) Destroy(roads.texture);
            roads.texture = MiniMap.Paint(race.World.Track, 768, out worldArea);
            land.texture = MiniMap.Land(race.World, 220, worldArea);
            foreach (Text t in places) Destroy(t.gameObject);
            places.Clear();
            if (race.Map.CityBlocks > 0) Place("CIDADE", race.Map.CityMin + Vector2.one * (race.Map.CityBlocks * MapInfo.Street * 0.5f));
            if (race.Map.Zones != null)
                foreach (Biomes.Zone z in race.Map.Zones) Place(RallyCar.Props.PlaceOf(MapInfo.Of(z.Key)), z.At);
        }

        void Place(string name, Vector2 at)
        {
            Vector2 p = OnMap(at.x, at.y);
            if (p.x < -0.1f || p.y < 0.03f || p.x > 1.1f || p.y > 0.97f) return;
            p.x = Mathf.Clamp(p.x, 0.13f, 0.87f); // o nome inteiro cabe no quadro
            foreach (Text other in places) if ((other.rectTransform.anchorMin - p).magnitude < (other.text == name ? 0.25f : 0.07f)) return;
            RectTransform r = UiKit.Rect("Lugar", land.transform, Center, 0f, 0f, 360f, 46f);
            r.anchorMin = r.anchorMax = p;
            Text t = ui.Label(r, name, 32, UiKit.Paper, TextAnchor.MiddleCenter, true);
            UiKit.Shade(t);
            places.Add(t);
        }

        Vector2 OnMap(float x, float z) { return new Vector2((x - worldArea.x) / worldArea.width, (z - worldArea.y) / worldArea.height); }

        void PickPlace(Vector2 at)
        {
            Vector3 road = race.NearestRoad(worldArea.x + at.x * worldArea.width, worldArea.y + at.y * worldArea.height);
            chosen = new Vector2(road.x, road.z);
            picked = true;
            pin.anchorMin = pin.anchorMax = OnMap(road.x, road.z);
            pin.gameObject.SetActive(true);
            goLabel.transform.parent.GetComponent<Button>().interactable = true;
            int far = Mathf.RoundToInt((new Vector2(race.Player.transform.position.x, race.Player.transform.position.z) - chosen).magnitude / 10f) * 10;
            pinText.text = "Lugar escolhido, a " + (far >= 1000 ? (far / 1000f).ToString("0.0") + " km" : far + " m") + " de você.";
        }

        void FollowWorld()
        {
            for (int i = 0; i < people.Length; i++)
            {
                bool on = race.Running(i);
                if (people[i].gameObject.activeSelf != on) people[i].gameObject.SetActive(on);
                if (!on) continue;
                Vector3 p = race.Cars[i].transform.position;
                people[i].anchorMin = people[i].anchorMax = OnMap(p.x, p.z);
            }
        }

        void CloseWorld() { race.SetPaused(false); }

        // ------------------------------------------------------------ pausa e resultado
        void BuildPause()
        {
            RectTransform m = New(Page.Pause, true);
            pauseCard = UiKit.Rect("Cartao", m, Center, 0f, 0f, 620f, 690f);
            RectTransform c = pauseCard;
            ui.Box(c, ui.Panel, UiKit.Solid, true);
            ui.Label(UiKit.Rect("Titulo", c, Top, 0f, -36f, 560f, 100f), "PAUSA", 84, UiKit.Paper, TextAnchor.MiddleCenter, true);
            Press(c, Top, 0f, -160f, 520f, 120f, "CONTINUAR", 54, UiKit.Red, Mark.Play, delegate { race.SetPaused(false); });
            restart = Press(c, Top, 0f, -298f, 520f, 104f, "RECOMEÇAR", 44, Quiet, Mark.Again, Again);
            Press(c, Top, 0f, -416f, 520f, 104f, "OPÇÕES", 44, Quiet, Mark.Gear, delegate { before = Page.Pause; Go(Page.Options); });
            Press(c, Top, 0f, -534f, 520f, 104f, "MENU", 44, Quiet, Mark.Home, race.ToMenu);
            mapButton = Press(c, Top, 0f, -652f, 520f, 104f, "ABRIR O MAPA", 44, UiKit.Green, Mark.Pin, delegate { race.MapWanted = false; Go(Page.World); }).transform.parent.gameObject;
        }

        RectTransform pauseCard;

        /// <summary>No passeio o cartão cresce para baixo com o botão do mapa; os outros ficam onde sempre estão.</summary>
        void ShowMapButton()
        {
            mapButton.SetActive(race.Free);
            pauseCard.sizeDelta = new Vector2(620f, race.Free ? 808f : 690f);
            pauseCard.anchoredPosition = new Vector2(0f, race.Free ? -59f : 0f);
        }

        void BuildFinish()
        {
            RectTransform m = New(Page.Finish, false);
            RectTransform f = UiKit.Rect("Resultado", m, Left, 90f, 15f, 600f, 870f);
            ui.Box(f, ui.Panel, UiKit.Solid, true);
            finishTitle = ui.Label(UiKit.Rect("Posicao", f, Top, 0f, -36f, 560f, 170f), "", 170, UiKit.Paper, TextAnchor.MiddleCenter, true);
            finishTime = ui.Label(UiKit.Rect("Tempo", f, Top, 0f, -226f, 560f, 60f), "", 50, UiKit.Paper, TextAnchor.MiddleCenter, false);
            finishLap = ui.Label(UiKit.Rect("Volta", f, Top, 0f, -290f, 560f, 50f), "", 38, Mild, TextAnchor.MiddleCenter, false);
            finishRecord = ui.Label(UiKit.Rect("Recorde", f, Top, 0f, -352f, 560f, 60f), "", 44, UiKit.Paper, TextAnchor.MiddleCenter, true);
            RectTransform prize = UiKit.Rect("Premio", f, Top, 0f, -446f, 500f, 96f);
            ui.Box(prize, ui.Panel, new Color(1f, 0.74f, 0.24f, 0.13f), false);
            finishCoins = ui.Label(UiKit.Rect("Moedas", f, Top, 0f, -446f, 500f, 96f), "", 56, UiKit.Amber, TextAnchor.MiddleCenter, true);
            finishAgain = Press(f, Top, 0f, -576f, 500f, 120f, "CORRER DE NOVO", 50, UiKit.Red, Mark.Again, Again);
            Press(f, Top, 0f, -712f, 500f, 104f, "MENU", 44, Quiet, Mark.Home, race.ToMenu);

            RectTransform s = UiKit.Rect("Classificacao", m, Right, -90f, 15f, 560f, 610f);
            ui.Box(s, ui.Panel, UiKit.Solid, false);
            standing = s.gameObject;
            ui.Label(UiKit.Rect("Titulo", s, TopLeft, 36f, -24f, 480f, 60f), "CLASSIFICAÇÃO", 44, UiKit.Paper, TextAnchor.MiddleLeft, true);
            standingNames = ui.Label(UiKit.Rect("Nomes", s, TopLeft, 36f, -96f, 352f, 520f), "", 38, UiKit.Paper, TextAnchor.UpperLeft, false);
            standingTimes = ui.Label(UiKit.Rect("Tempos", s, TopRight, -36f, -96f, 200f, 520f), "", 38, Mild, TextAnchor.UpperRight, false);
        }

        /// <summary>Todos os carros da corrida, na ordem de agora.</summary>
        void RefreshStanding()
        {
            standing.SetActive(race.Racers > 1);
            string names = "", times = "";
            int place = 1;
            foreach (int i in race.Standing())
            {
                float t = race.FinishOf(i);
                string name = race.NameOf(i);
                if (i == 0) name = "<color=#FFBD3D>" + name + "</color>";
                names += place++ + "   " + name + "\n";
                times += (t > 0f ? RaceManager.FormatTime(t) : race.Running(i) ? "correndo" : "saiu") + "\n";
            }
            standingNames.text = names;
            standingTimes.text = times;
        }

        void Again()
        {
            if (!race.Versus) { race.StartRace(); return; }
            race.ToMenu();
            race.Net.OpenPanel();
        }

        void RefreshFinish()
        {
            finishAgain.text = race.Versus ? "VOLTAR À SALA" : "CORRER DE NOVO";
            finishTitle.text = "P" + race.Position;
            finishTitle.color = race.Position == 1 ? UiKit.Amber : UiKit.Paper;
            finishTime.text = "Tempo  " + RaceManager.FormatTime(race.PlayerProgress.FinishTime);
            finishLap.text = race.Drift.Total > 0 ? "Drift  " + race.Drift.Total + " pontos  •  + " + race.Drift.Coins + " moedas" : "Melhor volta  " + RaceManager.FormatTime(race.PlayerProgress.BestLap);
            finishRecord.text = race.NewRecord ? "NOVO RECORDE" : "Recorde  " + RaceManager.FormatTime(race.BestRace);
            finishCoins.text = "+ " + race.Earned + " MOEDAS";
            RefreshStanding();
        }
    }
}
