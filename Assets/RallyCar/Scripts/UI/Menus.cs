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

        public static readonly string[] TierNames = { "BAIXA", "MÉDIA", "ALTA" };
        static readonly string[] LevelNames = { "FÁCIL", "MÉDIA", "DIFÍCIL" };
        const string MeterKey = "rally.medidor";
        /// <summary>Mostra tempo de quadro, resolução e economia no painel.</summary>
        public static bool Meter { get; private set; }

        static readonly Vector2 TopLeft = new Vector2(0f, 1f), Top = new Vector2(0.5f, 1f), TopRight = Vector2.one, Bottom = new Vector2(0.5f, 0f), Center = new Vector2(0.5f, 0.5f),
                                Left = new Vector2(0f, 0.5f), Right = new Vector2(1f, 0.5f), BottomLeft = Vector2.zero, BottomRight = new Vector2(1f, 0f);
        static readonly Color Quiet = new Color(1f, 1f, 1f, 0.14f);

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
            wallet = UiKit.Rect("Moedas", root, TopRight, -36f, -30f, 260f, 84f);
            ui.Box(wallet, ui.Panel, UiKit.Solid, false);
            ui.Box(UiKit.Rect("Moeda", wallet, Left, 20f, 0f, 44f, 44f), ui.Disc, UiKit.Amber, false);
            coins = ui.Label(UiKit.Rect("Valor", wallet, Right, -24f, 0f, 170f, 60f), "", 50, UiKit.Paper, TextAnchor.MiddleRight, true);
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
                case Page.Pause: mapButton.SetActive(race.Free); restart.text = race.Versus ? "VOLTAR À SALA" : "RECOMEÇAR"; break;
                case Page.Finish: RefreshFinish(); break;
            }
            RefreshScreen();
        }

        void Update()
        {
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
            pages[p] = r;
            if (!shade) return r;
            RectTransform s = UiKit.Fill("Fundo", r);
            // Passa das margens seguras para cobrir a tela toda.
            s.offsetMin = new Vector2(-600f, -300f);
            s.offsetMax = new Vector2(600f, 300f);
            ui.Box(s, null, new Color(0.02f, 0.04f, 0.07f, 0.72f), true);
            return r;
        }

        Text Press(Transform parent, Vector2 anchor, float x, float y, float width, float height, string text, int size, Color back, System.Action click)
        {
            return ui.Button(UiKit.Rect(text.Length > 0 ? text : "Botao", parent, anchor, x, y, width, height), text, size, back, UiKit.Paper, click);
        }

        /// <summary>Título, seta para trás, valor e seta para a frente.</summary>
        Text Stepper(Transform parent, float y, float width, string label, System.Action<int> step, out Image swatch)
        {
            RectTransform r = UiKit.Rect(label, parent, TopLeft, 0f, y, width, 76f);
            ui.Box(r, ui.Panel, Quiet, false);
            ui.Label(UiKit.Rect("Nome", r, Left, 22f, 0f, width - 380f, 60f), label, width < 600f ? 30 : 34, UiKit.Soft, TextAnchor.MiddleLeft, false);
            Press(r, Right, -290f, 0f, 76f, 76f, "‹", 64, Quiet, delegate { step(-1); });
            Press(r, Right, 0f, 0f, 76f, 76f, "›", 64, Quiet, delegate { step(1); });
            RectTransform box = UiKit.Rect("Valor", r, Right, -80f, 0f, 206f, 60f);
            swatch = ui.Box(UiKit.Rect("Cor", box, Center, 0f, 0f, 120f, 40f), ui.Panel, Color.white, false);
            swatch.enabled = false;
            Row(r, step);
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
            ui.Label(UiKit.Rect("Titulo", side, TopLeft, 0f, -10f, 640f, 170f), "RALLY CAR", 170, UiKit.Paper, TextAnchor.MiddleLeft, true);
            homeRace = ui.Label(UiKit.Rect("Resumo", side, TopLeft, 4f, -196f, 640f, 50f), "", 42, UiKit.Paper, TextAnchor.MiddleLeft, false);
            homeBest = ui.Label(UiKit.Rect("Recorde", side, TopLeft, 4f, -250f, 640f, 50f), "", 36, UiKit.Amber, TextAnchor.MiddleLeft, false);
            homeRun = Press(side, TopLeft, 0f, -330f, 272f, 130f, "CORRER", 62, UiKit.Red, delegate { race.LoadMap(Profile.Map, true, false); });
            Press(side, TopLeft, 288f, -330f, 272f, 130f, "MUNDO\nABERTO", 46, new Color(0.10f, 0.42f, 0.30f, 0.96f), delegate { race.LoadMap(MapInfo.IndexOf("mundo"), true, true); });
            onlineLabel = Press(side, TopLeft, 0f, -474f, 560f, 104f, "ONLINE", 50, UiKit.Solid, delegate { race.Net.OpenPanel(); });
            Press(side, TopLeft, 0f, -592f, 272f, 100f, "GARAGEM", 46, UiKit.Solid, delegate { shownCar = Profile.Car; Go(Page.Garage); });
            Press(side, TopLeft, 288f, -592f, 272f, 100f, "MAPAS", 46, UiKit.Solid, delegate { shownMap = Profile.Map; Go(Page.Maps); });
            Press(side, TopLeft, 0f, -706f, 272f, 92f, "OPÇÕES", 42, UiKit.Solid, delegate { before = Page.Home; Go(Page.Options); });
            screenLabel = Press(side, TopLeft, 288f, -706f, 272f, 92f, "TELA CHEIA", 42, UiKit.Solid, FullScreen);
            // Atalhos só fazem sentido para quem tem teclado.
            UiKit.Shade(ui.Label(UiKit.Rect("Teclas", side, TopLeft, 4f, -816f, 700f, 110f),
                touching ? "" : "W/S acelera e freia   A/D vira   Arraste com o mouse: gira a câmera   V vê a frente\nEspaço freio de mão   E/Q marchas   T câmbio   C câmera   R volta à pista   L traçado   M mapa (passeio)   Z/X limite", 30, UiKit.Paper, TextAnchor.UpperLeft, false));
        }

        void RefreshHome()
        {
            MapInfo map = MapInfo.All[Profile.Map];
            homeRun.text = map.Explore ? "EXPLORAR" : "CORRER";
            onlineLabel.text = race.Net.Tag.Length > 0 ? "ONLINE  •  " + race.Net.Tag : "ONLINE";
            int laps = Profile.LapsOn(map);
            homeRace.text = map.Name + "  •  " + (map.Explore ? "passeio livre  •  " : laps + (laps > 1 ? " voltas  •  " : " volta  •  ")) + CarSpec.All[Profile.Car].Name;
            string suffix = Profile.Map == 0 ? "" : "." + map.Key;
            float run = PlayerPrefs.GetFloat("rally.melhorCorrida" + suffix + Profile.LapSuffix(map, Profile.LapsOn(map)), 0f), lap = PlayerPrefs.GetFloat("rally.melhorVolta" + suffix, 0f);
            homeBest.text = run > 0f ? "Melhor corrida " + RaceManager.FormatTime(run) + "   Volta " + RaceManager.FormatTime(lap) : "";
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
            carBrand = ui.Label(UiKit.Rect("Marca", c, TopLeft, 40f, -34f, 540f, 46f), "", 38, UiKit.Amber, TextAnchor.MiddleLeft, true);
            carName = ui.Label(UiKit.Rect("Nome", c, TopLeft, 40f, -80f, 560f, 96f), "", 88, UiKit.Paper, TextAnchor.MiddleLeft, true);
            carKind = ui.Label(UiKit.Rect("Tipo", c, TopLeft, 40f, -180f, 560f, 90f), "", 34, UiKit.Soft, TextAnchor.UpperLeft, false);
            string[] names = { "VELOCIDADE", "FORÇA", "ADERÊNCIA", "TERRENO RUIM" };
            bars = new RectTransform[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                float y = -306f - i * 78f;
                ui.Label(UiKit.Rect(names[i], c, TopLeft, 40f, y, 400f, 40f), names[i], 32, UiKit.Paper, TextAnchor.MiddleLeft, false);
                RectTransform b = UiKit.Rect("Barra", c, TopLeft, 40f, y - 42f, 540f, 14f);
                ui.Box(b, null, Quiet, false);
                bars[i] = UiKit.Fill("Nota", b);
                ui.Box(bars[i], null, UiKit.Paper, false);
            }
            partsButton = Press(c, TopLeft, 40f, -630f, 262f, 110f, "PEÇAS", 50, UiKit.Red, delegate { Go(Page.Parts); }).transform.parent.gameObject;
            workLabel = Press(c, TopLeft, 318f, -630f, 262f, 110f, "VISUAL", 50, UiKit.Red, delegate { Go(Page.Workshop); });
            workButton = workLabel.transform.parent.gameObject;
            buyLabel = Press(c, TopLeft, 40f, -630f, 540f, 110f, "COMPRAR", 50, UiKit.Red, BuyCar);
            buyButton = buyLabel.transform.parent.gameObject;
            creatorButton = Press(c, TopLeft, 40f, -756f, 262f, 100f, "CRIADOR", 46, UiKit.Red, delegate { Go(Page.Creator); }).transform.parent.gameObject;
            leaveGarage = (RectTransform)Press(c, TopLeft, 318f, -756f, 262f, 100f, "VOLTAR", 42, Quiet, Home).transform.parent;
            // Setas grandes dos dois lados do carro.
            Press(m, BottomRight, -760f, 60f, 130f, 130f, "‹", 110, UiKit.Solid, delegate { TurnCar(-1); });
            Press(m, BottomRight, -70f, 60f, 130f, 130f, "›", 110, UiKit.Solid, delegate { TurnCar(1); });
            RectTransform t = UiKit.Rect("Contador", m, BottomRight, -220f, 60f, 520f, 130f);
            carCount = ui.Label(t, "", 44, UiKit.Paper, TextAnchor.MiddleCenter, true);
            UiKit.Shade(carCount);
            Press(m, TopRight, -36f, -140f, 400f, 84f, "SORTEAR NOMES", 42, UiKit.Solid, delegate { Profile.DrawNames(); race.Net.SendNames(); race.Refit(); RefreshGarage(); });
        }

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
            float[] notes = { s.SpeedScore, s.PowerScore, s.GripScore, s.OffRoadScore };
            for (int i = 0; i < bars.Length; i++) bars[i].anchorMax = new Vector2(0.08f + 0.92f * notes[i], 1f);
            workButton.SetActive(mine);
            partsButton.SetActive(mine);
            creatorButton.SetActive(mine);
            leaveGarage.anchoredPosition = new Vector2(mine ? 318f : 40f, -756f);
            leaveGarage.sizeDelta = new Vector2(mine ? 262f : 540f, 100f);
            buyButton.SetActive(!mine);
            bool enough = Profile.CanPay(s.Price);
            buyLabel.text = enough ? "COMPRAR  " + s.Price : "FALTAM " + (s.Price - Profile.Coins) + " MOEDAS";
            buyLabel.transform.parent.GetComponent<Button>().interactable = enough;
            carCount.text = "CARRO " + (shownCar + 1) + " / " + CarSpec.All.Length + (mine ? "" : "   " + s.Price + " MOEDAS");
        }

        // ------------------------------------------------------------ personalização
        void BuildWorkshop()
        {
            RectTransform m = New(Page.Workshop, false);
            Swipe(m);
            RectTransform c = UiKit.Rect("Oficina", m, Left, 70f, 0f, 640f, 1010f);
            ui.Box(c, ui.Panel, UiKit.Solid, true);
            string[] names = { "PINTURA", "ACABAMENTO", "RODAS", "COR DA RODA", "AEROFÓLIO", "ADESIVO", "COR ADESIVO", "NÚMERO", "SUSPENSÃO" };
            RectTransform list = UiKit.Rect("Lista", c, TopLeft, 30f, -30f, 580f, 840f);
            for (int i = 0; i < names.Length; i++)
            {
                int part = i < 8 ? i : 9; // a cor da lente (8) continua gravada, mas não se escolhe mais
                partValues[i] = Stepper(list, -i * 91f, 580f, names[i], delegate (int way) { Change(part, way); }, out partSwatches[i]);
            }
            Press(c, TopLeft, 30f, -872f, 282f, 104f, "PRONTO", 48, UiKit.Red, delegate { Profile.SaveLook(shownCar); Go(Page.Garage); });
            Press(c, TopLeft, 328f, -872f, 282f, 104f, "ORIGINAL", 42, Quiet, delegate { Profile.ResetLook(shownCar); race.Refit(); RefreshWorkshop(); });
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
                ui.Box(r, ui.Panel, Quiet, false);
                ui.Label(UiKit.Rect("Nome", r, TopLeft, 22f, -8f, 300f, 40f), CarParts.Names[i], 36, UiKit.Paper, TextAnchor.MiddleLeft, true);
                tuneEffects[i] = ui.Label(UiKit.Rect("Efeito", r, TopLeft, 22f, -50f, 500f, 36f), "", 28, UiKit.Soft, TextAnchor.MiddleLeft, false);
                Press(r, Right, -334f, 0f, 80f, 94f, "‹", 64, Quiet, delegate { ViewPart(part, -1); });
                tuneValues[i] = ui.Label(UiKit.Rect("Nivel", r, TopRight, -82f, -8f, 250f, 78f), "", 30, UiKit.Paper, TextAnchor.MiddleCenter, true);
                Press(r, Right, 0f, 0f, 80f, 94f, "›", 64, Quiet, delegate { ViewPart(part, 1); });
                Row(r, delegate (int way) { ViewPart(part, way); });
            }
            Press(c, TopLeft, 30f, -910f, 300f, 104f, "PRONTO", 48, Quiet, CloseParts);
            Press(c, TopLeft, 346f, -910f, 250f, 104f, "ACELERAR", 42, Quiet, delegate { race.Rev(); });
            buyParts = Press(c, TopLeft, 612f, -910f, 358f, 104f, "COMPRAR", 42, UiKit.Red, BuyParts);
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
                ui.Box(r, ui.Panel, Quiet, false);
                ui.Label(UiKit.Rect("Nome", r, TopLeft, 22f, -8f, 420f, 42f), BuildNames[i], 36, UiKit.Paper, TextAnchor.MiddleLeft, true);
                buildEffects[i] = ui.Label(UiKit.Rect("Efeito", r, TopLeft, 22f, -52f, 510f, 36f), "", 24, UiKit.Soft, TextAnchor.MiddleLeft, false);
                Press(r, Right, -324f, 0f, 80f, 96f, "‹", 64, Quiet, delegate { Rebuild(part, -1); });
                buildValues[i] = ui.Label(UiKit.Rect("Valor", r, TopRight, -82f, -9f, 240f, 78f), "", 32, UiKit.Paper, TextAnchor.MiddleCenter, true);
                Press(r, Right, 0f, 0f, 80f, 96f, "›", 64, Quiet, delegate { Rebuild(part, 1); });
                Row(r, delegate (int way) { Rebuild(part, way); });
            }
            Press(c, TopLeft, 30f, -732f, 300f, 104f, "PRONTO", 48, UiKit.Red, delegate { Go(Page.Garage); });
            Press(c, TopLeft, 346f, -732f, 300f, 104f, "MISTURAR", 46, Quiet, Mix);
            Press(c, TopLeft, 662f, -732f, 308f, 104f, "ORIGINAL", 42, Quiet, delegate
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
        }

        // ------------------------------------------------------------ mapas
        void BuildMaps()
        {
            RectTransform m = New(Page.Maps, true);
            ui.Label(UiKit.Rect("Titulo", m, TopLeft, 90f, -34f, 800f, 90f), "MAPAS", 88, UiKit.Paper, TextAnchor.MiddleLeft, true);
            int n = MapInfo.All.Length;
            cards = new Image[n];
            cardPrices = new Text[n];
            cardRoutes = new RawImage[n];
            // Duas fileiras: percurso à esquerda, nome e resumo ao lado.
            const int across = 5;
            const float width = 334f, high = 246f, gap = 16f;
            RectTransform grid = UiKit.Rect("Cartoes", m, Top, 0f, -124f, across * width + (across - 1) * gap, 2f * high + gap);
            for (int i = 0; i < n; i++)
            {
                int map = i;
                RectTransform c = UiKit.Rect(MapInfo.All[i].Name, grid, TopLeft, i % across * (width + gap), -(i / across) * (high + gap), width, high);
                Press(c, Center, 0f, 0f, width, high, "", 10, Color.white, delegate { PickMap(map); });
                cards[i] = c.GetChild(0).GetComponent<Image>();
                RectTransform pic = UiKit.Rect("Percurso", c, TopLeft, 6f, -58f, 138f, 138f);
                cardRoutes[i] = pic.gameObject.AddComponent<RawImage>();
                cardRoutes[i].raycastTarget = false;
                cardRoutes[i].enabled = false;
                ui.Label(UiKit.Rect("Nome", c, TopLeft, 18f, -6f, 310f, 52f), MapInfo.All[i].Name, 42, UiKit.Paper, TextAnchor.MiddleLeft, true);
                Text about = ui.Label(UiKit.Rect("Resumo", c, TopLeft, 148f, -62f, 178f, 130f), MapInfo.All[i].Summary, 26, UiKit.Soft, TextAnchor.UpperLeft, false);
                about.horizontalOverflow = HorizontalWrapMode.Wrap;
                cardPrices[i] = ui.Label(UiKit.Rect("Preco", c, BottomLeft, 148f, 10f, 180f, 40f), "", 30, UiKit.Amber, TextAnchor.MiddleLeft, true);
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
            Press(column[2], TopLeft, 0f, -84f, third, 76f, "CORRER OU PASSEAR ONLINE", 38, UiKit.Solid, delegate { race.Net.OpenPanel(); });
            RectTransform go = UiKit.Rect("Acoes", m, Top, 0f, -878f, 1736f, 130f);
            Press(go, TopLeft, 0f, 0f, 340f, 130f, "VOLTAR", 46, Quiet, Home);
            freeButton = Press(go, TopLeft, 364f, 0f, 660f, 130f, "PASSEIO LIVRE", 54, Quiet, delegate { race.LoadMap(Profile.Map, true, true); }).transform.parent.gameObject;
            runLabel = Press(go, TopLeft, 1048f, 0f, 688f, 130f, "CORRER", 66, UiKit.Red, RunOrBuy);
        }

        static readonly string[] LineShort = { "DESLIGADO", "NAS FREADAS", "COMPLETO" }, RateNames = { "AUTO", "30", "60" };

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
                cards[i].color = i == shownMap ? new Color(0.20f, 0.32f, 0.44f, 0.96f) : new Color(0.07f, 0.10f, 0.14f, 0.92f);
                cardPrices[i].text = Profile.OwnsMap(i) ? "" : MapInfo.All[i].Price + " MOEDAS";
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
            RectTransform c = UiKit.Rect("Cartao", m, Center, 0f, 0f, 1730f, 810f);
            ui.Box(c, ui.Panel, UiKit.Solid, true);
            ui.Label(UiKit.Rect("Titulo", c, TopLeft, 50f, -14f, 800f, 80f), "OPÇÕES", 72, UiKit.Paper, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < tabs.Length; i++)
            {
                int t = i;
                tabMarks[i] = Press(c, TopRight, -50f - (tabs.Length - 1 - i) * 246f, -18f, 238f, 76f, tabs[i], 38, Quiet, delegate { OpenTab(t); }).transform.parent.GetComponent<Image>();
                tabPages[i] = UiKit.Rect("Aba " + tabs[i], c, TopLeft, 50f, -118f, 1630f, 560f);
            }
            // Jogo.
            RectTransform list = Column(0, 0), other = Column(0, 1);
            gearboxValue = Stepper(list, 0f, 800f, "CÂMBIO", delegate { race.ToggleGearbox(); RefreshOptions(); });
            lineOption = Stepper(list, -78f, 800f, "TRAÇADO IDEAL", delegate (int way) { race.StepLine(way); RefreshOptions(); });
            clockValue = Stepper(list, -156f, 800f, "HORA DO DIA", delegate (int way) { race.StepClock(way); RefreshOptions(); });
            weatherValue = Stepper(list, -234f, 800f, "CLIMA", delegate (int way) { race.Weather.Step(way); RefreshOptions(); });
            panelValue = Stepper(other, 0f, 800f, "PAINEL", delegate { ControlSettings.TogglePanel(); RefreshOptions(); });
            mapValue = Stepper(other, -78f, 800f, "MAPA PEQUENO", delegate { ControlSettings.ToggleMap(); RefreshOptions(); });
            // Só para a conta que tem esse poder no banco.
            enemyValue = Stepper(other, -390f, 800f, "INIMIGO", delegate (int way) { PickEnemy(way); RefreshOptions(); });
            enemyRow = enemyValue.transform.parent.gameObject;
            boomLabel = Press(other, TopLeft, 0f, -468f, 800f, 76f, "EXPLODIR E MANDAR PARA TRÁS", 42, UiKit.Red, delegate
            {
                if (race.State == RaceState.Paused) race.SetPaused(false);
                race.Blow(enemy);
            });
            // Áudio.
            list = Column(1, 0);
            other = Column(1, 1);
            volume = Bar(list, 0f, "VOLUME GERAL", Profile.SetVolume);
            engineVolume = Bar(list, -78f, "MOTOR", Profile.SetEngineVolume);
            ambientVolume = Bar(list, -156f, "AMBIENTE", ControlSettings.SetAmbient);
            musicVolume = Bar(list, -234f, "MÚSICA", Profile.SetMusicVolume);
            Press(other, TopLeft, 0f, 0f, 800f, 76f, "PRÓXIMA MÚSICA", 40, Quiet, WebBridge.NextTrack);
            Note(other, -96f, "Ambiente: cidade, mata, mar, bichos, chuva no teto e o trânsito.\nCom a câmera dentro do carro, o som de fora fica abafado.");
            // Gráficos.
            list = Column(2, 0);
            other = Column(2, 1);
            qualityValue = Stepper(list, 0f, 800f, "QUALIDADE", delegate { quality.Next(); });
            rateValue = Stepper(list, -78f, 800f, "QUADROS POR SEG.", delegate (int way) { quality.StepRate(way); RefreshOptions(); });
            meterValue = Stepper(list, -156f, 800f, "MEDIDOR", delegate { Meter = !Meter; PlayerPrefs.SetInt(MeterKey, Meter ? 1 : 0); RefreshOptions(); });
            screenLabel2 = Press(list, TopLeft, 0f, -234f, 800f, 76f, "TELA CHEIA", 42, Quiet, FullScreen);
            // Controles.
            list = Column(3, 0);
            other = Column(3, 1);
            senseBar = Bar(list, 0f, "SENSIBILIDADE", ControlSettings.SetSensitivity);
            deadBar = Bar(list, -78f, "FOLGA DO ANALÓGICO", ControlSettings.SetDeadZone);
            rumbleValue = Stepper(list, -156f, 800f, "VIBRAÇÃO", delegate { ControlSettings.ToggleRumble(); RefreshOptions(); });
            steerValue = Stepper(list, -234f, 800f, "DIREÇÃO NA TELA", delegate (int way) { ControlSettings.StepSteering(way); RefreshOptions(); });
            Press(list, TopLeft, 0f, -312f, 800f, 76f, "EDITAR CONTROLES DA TELA", 42, Quiet, OpenLayout);
            tiltNote = Note(list, -400f, "");
            Note(other, 0f, "CONTROLE\nRT e LT: acelera e freia, conforme a força\nAnalógico esquerdo: direção     Direito: câmera\nA: freio de mão     Y: troca a câmera\nRB e LB: marchas     Direcional para cima: câmbio\nDirecional para a esquerda: traçado     Para baixo: mapa\nSelect: volta à pista     Start: pausa\n\nNOS MENUS\nDirecional ou setas: anda     A ou Enter: confirma\nB ou Esc: volta     RB e LB: troca de aba, carro ou mapa");
            MoreOptions(Column(0, 1), Column(2, 1));
            Press(c, Bottom, 0f, 24f, 800f, 100f, "PRONTO", 50, UiKit.Red, delegate { Go(before); });
        }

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
            return there != null ? (RectTransform)there : UiKit.Rect(name, tabPages[page], TopLeft, side * 830f, 0f, 800f, 560f);
        }

        Text Note(Transform parent, float y, string text)
        {
            return ui.Label(UiKit.Rect("Dica", parent, TopLeft, 22f, y, 770f, 120f), text, 32, UiKit.Soft, TextAnchor.UpperLeft, false);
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
            RectTransform r = UiKit.Rect(label, parent, TopLeft, 0f, y, 800f, 76f);
            ui.Label(UiKit.Rect("Nome", r, Left, 22f, 0f, 320f, 60f), label, 34, UiKit.Soft, TextAnchor.MiddleLeft, false);
            SlideBar bar = ui.Slider(UiKit.Rect("Valor", r, Right, 0f, 0f, 430f, 60f), moved);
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
                tabMarks[i].color = i == tab ? UiKit.Red : Quiet;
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
            ui.Label(UiKit.Rect("Titulo", c, TopLeft, 60f, -46f, 1040f, 90f), "TELA CHEIA NO SEU APARELHO", 72, UiKit.Paper, TextAnchor.MiddleLeft, true);
            string[] steps =
            {
                "Este navegador não deixa o jogo abrir a tela cheia.\nVocê pode colocar o jogo na tela de início:",
                "1.  Toque em Compartilhar.",
                "2.  Escolha Adicionar à Tela de Início.",
                "3.  Abra o Rally Car pelo ícone novo."
            };
            float[] y = { -170f, -300f, -370f, -440f };
            for (int i = 0; i < steps.Length; i++)
                ui.Label(UiKit.Rect("Passo " + i, c, TopLeft, 60f, y[i], 1040f, 100f), steps[i], 44, i == 0 ? UiKit.Soft : UiKit.Paper, TextAnchor.UpperLeft, false);
            Press(c, Bottom, 0f, 46f, 700f, 110f, "ENTENDI", 50, UiKit.Red, delegate { Go(before); });
        }

        // ------------------------------------------------------------ editor de controles
        void BuildLayout()
        {
            RectTransform m = New(Page.Layout, false);
            RectTransform c = UiKit.Rect("Barra", m, Top, 0f, -150f, 760f, 420f);
            ui.Box(c, ui.Panel, UiKit.Solid, true);
            layoutName = ui.Label(UiKit.Rect("Nome", c, Top, 0f, -18f, 700f, 50f), "", 38, UiKit.Paper, TextAnchor.MiddleCenter, true);
            ui.Label(UiKit.Rect("Tamanho", c, TopLeft, 36f, -86f, 260f, 84f), "TAMANHO", 34, UiKit.Soft, TextAnchor.MiddleLeft, false);
            Press(c, TopRight, -230f, -86f, 180f, 84f, "−", 64, Quiet, delegate { layout.Resize(-0.1f); });
            Press(c, TopRight, -36f, -86f, 180f, 84f, "+", 64, Quiet, delegate { layout.Resize(0.1f); });
            ui.Label(UiKit.Rect("Transparencia", c, TopLeft, 36f, -184f, 300f, 84f), "OPACIDADE", 34, UiKit.Soft, TextAnchor.MiddleLeft, false);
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

            RectTransform side = UiKit.Rect("Lado", m, Left, 1110f, 0f, 560f, 1010f);
            ui.Label(UiKit.Rect("Titulo", side, TopLeft, 0f, 0f, 560f, 110f), "MAPA", 110, UiKit.Paper, TextAnchor.MiddleLeft, true);
            pinText = ui.Label(UiKit.Rect("Dica", side, TopLeft, 0f, -130f, 560f, 210f), "", 42, UiKit.Soft, TextAnchor.UpperLeft, false);
            pinText.horizontalOverflow = HorizontalWrapMode.Wrap;
            goLabel = Press(side, TopLeft, 0f, -370f, 560f, 130f, "IR PARA LÁ", 60, UiKit.Red, delegate { if (picked) race.Teleport(chosen.x, chosen.y); });
            Press(side, TopLeft, 0f, -516f, 560f, 104f, "FECHAR", 46, Quiet, CloseWorld);
        }

        void OpenWorld()
        {
            race.MapWanted = false;
            openedAt = Time.frameCount;
            if (drawn != race.Going) { drawn = race.Going; DrawWorld(); }
            picked = false;
            pin.gameObject.SetActive(false);
            goLabel.transform.parent.GetComponent<Button>().interactable = false;
            pinText.text = "Toque no mapa para escolher o lugar. Você aparece na estrada mais próxima.";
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
            RectTransform c = UiKit.Rect("Cartao", m, Center, 0f, 0f, 620f, 690f);
            ui.Box(c, ui.Panel, UiKit.Solid, true);
            mapButton = Press(m, Center, 0f, 410f, 620f, 104f, "ABRIR O MAPA", 50, new Color(0.10f, 0.42f, 0.30f, 0.96f), delegate { race.MapWanted = false; Go(Page.World); }).transform.parent.gameObject;
            ui.Label(UiKit.Rect("Titulo", c, Top, 0f, -36f, 560f, 100f), "PAUSA", 92, UiKit.Paper, TextAnchor.MiddleCenter, true);
            Press(c, Top, 0f, -160f, 520f, 120f, "CONTINUAR", 54, UiKit.Red, delegate { race.SetPaused(false); });
            restart = Press(c, Top, 0f, -298f, 520f, 104f, "RECOMEÇAR", 44, Quiet, Again);
            Press(c, Top, 0f, -416f, 520f, 104f, "OPÇÕES", 44, Quiet, delegate { before = Page.Pause; Go(Page.Options); });
            Press(c, Top, 0f, -534f, 520f, 104f, "MENU", 44, Quiet, race.ToMenu);
        }

        void BuildFinish()
        {
            RectTransform m = New(Page.Finish, false);
            RectTransform f = UiKit.Rect("Resultado", m, Left, 90f, 0f, 600f, 900f);
            ui.Box(f, ui.Panel, UiKit.Solid, true);
            finishTitle = ui.Label(UiKit.Rect("Posicao", f, Top, 0f, -36f, 560f, 170f), "", 180, UiKit.Paper, TextAnchor.MiddleCenter, true);
            finishTime = ui.Label(UiKit.Rect("Tempo", f, Top, 0f, -226f, 560f, 60f), "", 50, UiKit.Paper, TextAnchor.MiddleCenter, false);
            finishLap = ui.Label(UiKit.Rect("Volta", f, Top, 0f, -290f, 560f, 50f), "", 40, UiKit.Soft, TextAnchor.MiddleCenter, false);
            finishRecord = ui.Label(UiKit.Rect("Recorde", f, Top, 0f, -346f, 560f, 130f), "", 44, UiKit.Paper, TextAnchor.MiddleCenter, true);
            finishCoins = ui.Label(UiKit.Rect("Moedas", f, Top, 0f, -482f, 560f, 70f), "", 60, UiKit.Amber, TextAnchor.MiddleCenter, true);
            finishAgain = Press(f, Top, 0f, -576f, 500f, 120f, "CORRER DE NOVO", 54, UiKit.Red, Again);
            Press(f, Top, 0f, -712f, 500f, 100f, "MENU", 44, Quiet, race.ToMenu);

            RectTransform s = UiKit.Rect("Classificacao", m, Right, -90f, 0f, 560f, 640f);
            ui.Box(s, ui.Panel, UiKit.Solid, false);
            standing = s.gameObject;
            ui.Label(UiKit.Rect("Titulo", s, TopLeft, 36f, -24f, 480f, 60f), "CLASSIFICAÇÃO", 46, UiKit.Paper, TextAnchor.MiddleLeft, true);
            standingNames = ui.Label(UiKit.Rect("Nomes", s, TopLeft, 36f, -96f, 340f, 520f), "", 42, UiKit.Paper, TextAnchor.UpperLeft, false);
            standingTimes = ui.Label(UiKit.Rect("Tempos", s, TopRight, -36f, -96f, 200f, 520f), "", 42, UiKit.Soft, TextAnchor.UpperRight, false);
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
