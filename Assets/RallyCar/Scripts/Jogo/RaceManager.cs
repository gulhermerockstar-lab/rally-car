using System;
using System.Collections;
using UnityEngine;

namespace RallyCar
{
    public enum RaceState { Loading, Menu, Countdown, Racing, Paused, Finished }

    /// <summary>
    /// Comanda o jogo: carrega o mapa, coloca os 4 carros no grid, conta a largada, marca checkpoints,
    /// posições, cronômetro, recordes, drift e moedas. Também cuida do passeio livre e da corrida entre jogadores (Online).
    /// </summary>
    public class RaceManager : MonoBehaviour
    {
        const string BestLapKey = "rally.melhorVolta", BestRaceKey = "rally.melhorCorrida", GearboxKey = "rally.manual", ViewKey = "rally.camera";
        /// <summary>Camadas livres do projeto: servem só para ligar ou desligar a batida com os adversários.</summary>
        const int PlayerLayer = 8, RivalLayer = 9;

        public World World;
        public CarController CarPrefab;
        public CameraRig CameraRig;
        public PlayerInput PlayerInput;
        public GraphicsQuality Quality;
        public Snowfall Snowfall;
        public Atmosphere Atmosphere;
        /// <summary>Material do traçado ideal.</summary>
        public Material LineMaterial;

        public RaceState State { get; private set; }
        /// <summary>0 é o jogador; 1 a 3 são os adversários.</summary>
        public CarController[] Cars { get; private set; }
        public RaceProgress[] Progress { get; private set; }
        public CarController Player { get { return Cars[0]; } }
        public RaceProgress PlayerProgress { get { return Progress[0]; } }
        public int Position { get; private set; }
        public float Countdown { get; private set; }
        public float BestLap { get; private set; }
        public float BestRace { get; private set; }
        public bool NewRecord { get; private set; }
        public int Earned { get; private set; }
        public bool Manual { get; private set; }
        /// <summary>Passeio livre: sem voltas nem posição; os adversários seguem treinando no circuito.</summary>
        public bool Free { get; private set; }
        public MapInfo Map { get { return MapInfo.All[loaded]; } }
        public int Laps { get { return Versus ? Map.Laps : Profile.LapsOn(Map); } }
        /// <summary>Corrida entre jogadores: sem adversários do computador e sem congelar na pausa.</summary>
        public Online Net { get; private set; }
        public bool Versus { get { return Net != null && Net.Active; } }
        /// <summary>Todos os carros prontos, esperando os outros aparelhos carregarem.</summary>
        public bool Waiting { get; private set; }
        public readonly DriftScore Drift = new DriftScore();
        /// <summary>Alguém chegou ou saiu: a lista do resultado mudou.</summary>
        public event Action ResultsChanged;
        /// <summary>Carro mostrado na garagem; pode ainda não ser do jogador.</summary>
        public int Shown { get; private set; }
        public float Loading { get; private set; }
        public bool WrongWay { get { return State == RaceState.Racing && !Free && PlayerProgress.WrongWaySeconds > 1.2f; } }
        /// <summary>Preso, longe da pista, capotado ou na contramão: o painel oferece o botão de voltar.</summary>
        public bool NeedsHelp { get; private set; }
        /// <summary>Mensagem rápida para o painel: checkpoint, volta, câmbio.</summary>
        public event Action<string> Message;

        static readonly float[] LevelSkill = { 0.80f, 0.93f, 1.07f }, LevelBand = { 0.0010f, 0.0006f, 0.0003f };

        readonly Nature[] natures = new Nature[4];
        /// <summary>Lugar de cada carro no grid, sorteado a cada corrida.</summary>
        readonly int[] rows = { 3, 0, 1, 2 };
        readonly AiDriver[] drivers = new AiDriver[4];
        readonly CarEffects[] effects = new CarEffects[4];
        readonly CarAudio[] audios = new CarAudio[4];
        CarAudio.Bank bank;
        AudioSource voice;
        RacingGuide guide;
        float respawnCooldown, lastBeep, overturned, stuck, lost, ghost, rev;
        bool contact, warmed;
        RaceState beforePause;
        int loaded = -1;

        void Awake()
        {
            Time.timeScale = 1f;
            Profile.Load();
            Manual = PlayerPrefs.GetInt(GearboxKey, 0) == 1;
            // Colisões reaproveitam o mesmo objeto: nenhuma alocação a cada batida.
            Physics.reuseCollisionCallbacks = true;

            bank = new CarAudio.Bank();
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            Cars = new CarController[4];
            Progress = new RaceProgress[4];
            for (int i = 0; i < 4; i++)
            {
                CarController car = Instantiate(CarPrefab);
                car.name = i == 0 ? "Carro do jogador" : "Adversario " + i;
                foreach (Transform t in car.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = i == 0 ? PlayerLayer : RivalLayer;
                effects[i] = car.GetComponent<CarEffects>();
                effects[i].Setup(World, i == 0);
                audios[i] = car.GetComponent<CarAudio>();
                audios[i].Setup(bank, i == 0);
                Cars[i] = car;
                World.Anchors.Add(car.transform);
                // Parado e invisível até o cenário existir.
                car.gameObject.SetActive(false);
            }
            Net = gameObject.AddComponent<Online>();
            Net.Setup(this);
            Cars[0].Impact += PlayerHit;
            Dress(0, Profile.Car, Profile.Look(Profile.Car), Profile.Parts(Profile.Car));
            guide = gameObject.AddComponent<RacingGuide>();
            guide.Setup(LineMaterial);
            Snowfall.Setup(CameraRig.transform);
            CameraRig.Setup(Cars[0], World);
            CameraRig.SetView(PlayerPrefs.GetInt(ViewKey, 0));
            Quality.Setup(effects);
            StartCoroutine(Enter(Profile.Map));
        }

        /// <param name="parts">Peças montadas; null para o carro de fábrica.</param>
        void Dress(int i, int car, CarLook look, CarParts parts)
        {
            CarSpec spec = parts != null ? parts.Apply(CarSpec.All[car]) : CarSpec.All[car];
            Cars[i].Configure(spec, look.Raise);
            effects[i].Dress(spec, look);
            audios[i].Tune(spec);
        }

        // ------------------------------------------------------------ mapa
        /// <summary>Troca de mapa: a tela de carregamento fica por cima enquanto o cenário é montado.</summary>
        public void LoadMap(int map, bool race, bool free)
        {
            if (State == RaceState.Loading) return;
            if (map == loaded) { if (race) StartRace(free); else ToMenu(); return; }
            StartCoroutine(Enter(map, race, free));
        }

        IEnumerator Enter(int map, bool race = false, bool free = false)
        {
            State = RaceState.Loading;
            Loading = 0f;
            Time.timeScale = 1f;
            AudioListener.pause = true;
            foreach (CarController c in Cars) c.gameObject.SetActive(false);
            yield return null; // deixa a tela de carregamento aparecer
            // Atrás dela nada se vê: sem desenhar o 3D, o mapa fica pronto bem mais cedo em aparelho fraco.
            World.Eye.enabled = false;
            loaded = map;
            MapInfo info = MapInfo.All[map];
            IEnumerator work = World.Load(info, p => Loading = p);
            while (work.MoveNext()) yield return null;

            Atmosphere.Apply(info);
            Snowfall.gameObject.SetActive(info.Snowfall);
            ReadRecords();
            for (int i = 0; i < 4; i++)
            {
                Cars[i].Setup(World.Track);
                effects[i].SetMap(info);
                drivers[i] = null;
            }
            guide.Build(World.Track);
            World.SetQuality(Quality.Tier);
            Quality.Settle();
            warmed = false;
            if (race)
            {
                work = Ready(free);
                while (work.MoveNext()) yield return null;
            }
            else ToMenu();
            World.Eye.enabled = true;
            World.ReviewAll();
            // O que sobrou da montagem sai da memória agora, e não no meio da corrida.
            Resources.UnloadUnusedAssets();
            System.GC.Collect();
            yield return null;
            WebBridge.Music(Profile.MusicVolume * Profile.Volume);
            WebBridge.Ready();
        }

        /// <summary>Também chamado ao entrar ou sair de uma conta.</summary>
        public void ReadRecords()
        {
            if (loaded < 0) return;
            BestLap = PlayerPrefs.GetFloat(BestLapKey + Suffix, 0f);
            BestRace = PlayerPrefs.GetFloat(BestRaceKey + Suffix + Profile.LapSuffix(Map, Laps), 0f);
        }

        /// <summary>O primeiro mapa mantém as chaves da versão anterior: os recordes antigos continuam valendo.</summary>
        string Suffix { get { return loaded == 0 ? "" : "." + Map.Key; } }

        // ------------------------------------------------------------ garagem
        public void ShowCar(int car)
        {
            Shown = car;
            Refit();
        }

        /// <summary>Aplica a personalização atual ao carro mostrado.</summary>
        public void Refit() { Refit(Profile.Parts(Shown)); }

        /// <summary>Mostra o carro com peças que ainda podem não ser do jogador, para ver e ouvir antes de comprar.</summary>
        public void Refit(CarParts parts)
        {
            Dress(0, Shown, Profile.Look(Shown), parts);
            effects[0].Wash();
            PlaceOnGrid();
        }

        /// <summary>Acelera o carro parado na garagem, para ouvir o motor e ver o fogo.</summary>
        public void Rev() { rev = 1.5f; CameraRig.ShowTail(); }

        public void PlayCoin() { voice.PlayOneShot(bank.Coin, 0.5f); }

        /// <summary>Sorteia carro, visual, jeito de dirigir e lugar no grid; os carros têm força parecida com a do jogador.</summary>
        IEnumerator PickRivals()
        {
            // Ordem de preço também é ordem de desempenho: sorteia 3 entre os 5 carros mais próximos do jogador.
            int first = Mathf.Clamp(Profile.Car - 2, 0, CarSpec.All.Length - 5);
            int[] pool = Shuffle(5);
            float[] base3 = { 0.94f, 1.0f, 1.05f };
            int[] force = Shuffle(3);
            float stage = Profile.Parts(Profile.Car).Stage;
            for (int i = 1; i < 4; i++)
            {
                int car = first + pool[i];
                CarLook look = CarLook.For(CarSpec.All[car]);
                look.Step(0, Any(0, CarLook.Paints.Length));
                look.Step(1, Any(0, CarLook.Finishes.Length));
                look.Step(2, Any(0, CarLook.Wheels.Length));
                look.Step(3, Any(0, CarLook.Rims.Length));
                look.Step(5, Any(0, CarLook.Decals.Length));
                look.DecalColor = (look.Paint + Any(1, CarLook.Paints.Length)) % CarLook.Paints.Length;
                look.Number = Any(2, 100);
                // Peças no nível das do jogador: preparar o carro ajuda, mas a corrida continua disputada.
                Dress(i, car, look, CarParts.Random(stage * 0.9f, new System.Random(Any(1, 1000000))));
                int hard = (int)Profile.Level;
                natures[i] = new Nature
                {
                    Skill = (base3[force[i - 1]] + UnityEngine.Random.Range(-0.035f, 0.035f)) * LevelSkill[hard],
                    Lane = UnityEngine.Random.Range(-2.2f, 2.2f),
                    Mood = UnityEngine.Random.Range(0.02f, 0.09f),
                    Wander = UnityEngine.Random.Range(0.4f, 2f),
                    Mistakes = UnityEngine.Random.Range(0.5f, 1.5f) * (2.6f - 0.8f * hard),
                    Reaction = UnityEngine.Random.Range(0f, 0.65f - 0.15f * hard),
                    Seed = Any(1, 1000000)
                };
                // Um carro por quadro, atrás da tela de carregamento.
                Loading = i / 4f;
                yield return null;
            }
            int[] grid = Shuffle(4);
            for (int i = 0; i < 4; i++) rows[i] = grid[i];
        }

        static int Any(int from, int below) { return UnityEngine.Random.Range(from, below); }

        /// <summary>Números de 0 a count - 1 em ordem sorteada.</summary>
        static int[] Shuffle(int count)
        {
            int[] a = new int[count];
            for (int i = 0; i < count; i++) a[i] = i;
            for (int i = count - 1; i > 0; i--)
            {
                int k = Any(0, i + 1), t = a[i];
                a[i] = a[k];
                a[k] = t;
            }
            return a;
        }

        /// <summary>Carros da sala, cada um com o visual do seu dono.</summary>
        void PickPlayers()
        {
            for (int i = 1; i < 4; i++)
            {
                rows[i] = 3;
                if (!Net.Present(i)) continue;
                Dress(i, Net.Car(i), Net.Look(i), null);
                rows[i] = Net.Row(i);
            }
            rows[0] = Net.Slot;
        }

        /// <summary>Grid 2x2, na ordem sorteada ou na ordem da sala.</summary>
        void PlaceOnGrid()
        {
            for (int i = 0; i < 4; i++)
            {
                int row = rows[i];
                Progress[i] = new RaceProgress(World.Track, Free ? int.MaxValue : Laps);
                if (!Cars[i].gameObject.activeSelf) continue;
                Cars[i].Engaged = false;
                Cars[i].Input = new DriveInput();
                Cars[i].Drivetrain.Mode = i == 0 && Manual ? GearboxMode.Manual : GearboxMode.Automatic;
                float at = RaceProgress.GridOffset - (row / 2) * 8.5f - (row % 2) * 2.5f;
                World.Require(World.Track.At(at).Position, 22f);
                Cars[i].Place(at, row % 2 == 0 ? -2.3f : 2.3f);
                effects[i].OnPlaced();
                Progress[i].Step(0f, Cars[i].RoadDistance, Cars[i].RoadLateral, 0f);
                if (drivers[i] != null) drivers[i].Reset();
            }
            Position = rows[0] + 1;
            Drift.Clear();
            Earned = 0;
            NewRecord = false;
            respawnCooldown = overturned = stuck = lost = 0f;
            NeedsHelp = false;
        }

        public void ToMenu()
        {
            if (Versus) Net.Close();
            Profile.Flush();
            Quality.EndRace();
            guide.Show(null, 0);
            Waiting = false;
            Free = false;
            rows[0] = 3;
            // No menu só aparece o carro do jogador: nada tampa a câmera e o aparelho descansa.
            for (int i = 0; i < 4; i++) Cars[i].gameObject.SetActive(i == 0);
            State = RaceState.Menu;
            ShowCar(Profile.Car);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            CameraRig.Orbit = true;
            CameraRig.Snap();
        }

        public void StartRace() { StartRace(Free); }

        public void StartRace(bool free)
        {
            if (State == RaceState.Loading) return;
            WebBridge.EnterRace();
            StartCoroutine(Ready(free));
        }

        /// <summary>Monta os carros da corrida atrás da tela de carregamento e só então mostra o grid.</summary>
        IEnumerator Ready(bool free)
        {
            State = RaceState.Loading;
            Loading = 0f;
            Time.timeScale = 1f;
            AudioListener.pause = true;
            Quality.EndRace();
            guide.Show(null, 0);
            yield return null;
            Free = free && !Versus;
            ReadRecords();
            Shown = Profile.Car;
            Dress(0, Shown, Profile.Look(Shown), Profile.Parts(Shown));
            contact = Versus ? Net.Contact : Profile.Contact;
            ghost = 0f;
            Physics.IgnoreLayerCollision(PlayerLayer, RivalLayer, !contact);
            if (Versus) PickPlayers();
            else
            {
                IEnumerator pick = PickRivals();
                while (pick.MoveNext()) yield return null;
            }
            // Só depois de vestidos: um carro ligado sem ficha não tem física.
            for (int i = 0; i < 4; i++) Cars[i].gameObject.SetActive(!Versus || Net.Present(i));
            for (int i = 1; i < 4; i++) drivers[i] = Versus ? null : new AiDriver(World.Track, natures[i]);
            drivers[0] = null;
            Waiting = Versus;
            PlaceOnGrid();
            CameraRig.Orbit = false;
            CameraRig.Shift = 0f;
            if (!warmed)
            {
                // Desenha a pista e os efeitos uma vez agora: a placa de vídeo prepara tudo aqui, e não na primeira curva.
                warmed = true;
                World.Eye.enabled = true;
                guide.Show(Player, 2);
                CameraRig.enabled = false;
                for (int k = 0; k < 7; k++)
                {
                    if (k < 2) for (int i = 0; i < 4; i++) if (Cars[i].gameObject.activeSelf) effects[i].Warm();
                    float d = k < 2 ? RaceProgress.GridOffset - 24f : World.Track.Length * (k - 1) / 6f;
                    RoadPath.Sample s = World.Track.At(d);
                    World.Eye.transform.SetPositionAndRotation(s.Position + Vector3.up * 2.4f, Quaternion.LookRotation(s.Forward));
                    World.ReviewAll();
                    Loading = 0.75f + 0.25f * k / 7f;
                    yield return null;
                }
                CameraRig.enabled = true;
                PlaceOnGrid();
            }
            guide.Show(Free ? null : Player, Profile.Line);
            TouchPad.Clear();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Countdown = Free ? 0.05f : 3.6f; // o passeio começa na hora
            lastBeep = 4f;
            State = RaceState.Countdown;
            CameraRig.Snap();
            Quality.StartRace();
            if (Versus) Net.Loaded();
        }

        /// <summary>Corrida da sala: carrega o mapa dela, mesmo que o jogador não o tenha comprado.</summary>
        public void StartOnline()
        {
            if (State == RaceState.Loading) { StartCoroutine(StartWhenReady()); return; }
            LoadMap(Net.Map, true, false);
        }

        IEnumerator StartWhenReady()
        {
            while (State == RaceState.Loading) yield return null;
            if (Versus) LoadMap(Net.Map, true, false);
        }

        /// <summary>Todos os aparelhos carregaram.</summary>
        public void Release() { Waiting = false; }

        public void RemoteLeft(int i, string who, bool finished)
        {
            Cars[i].gameObject.SetActive(false);
            if (!finished) Say(who + " SAIU");
            if (ResultsChanged != null) ResultsChanged();
        }

        public void RemoteFinished()
        {
            // A chegada pode ter sido quase junta: o tempo de cada um decide.
            if (State == RaceState.Finished) Position = OnlinePlace();
            if (ResultsChanged != null) ResultsChanged();
        }

        int OnlinePlace()
        {
            int place = 1;
            float mine = Progress[0].Finished ? Progress[0].FinishTime : 0f;
            for (int i = 1; i < 4; i++)
            {
                if (!Net.Present(i)) continue;
                float other = Net.FinishTime(i);
                bool ahead = mine > 0f ? other > 0f && other < mine : other > 0f || Net.Total(i) > Progress[0].Total;
                if (ahead) place++;
            }
            return place;
        }

        /// <summary>Estado por baixo da pausa: online, a corrida continua com o menu aberto.</summary>
        RaceState Phase { get { return State == RaceState.Paused && Versus ? beforePause : State; } }

        void Become(RaceState next)
        {
            if (State == RaceState.Paused && next == RaceState.Racing) beforePause = next; else State = next;
        }

        public void SetPaused(bool paused)
        {
            if (paused && (State == RaceState.Racing || State == RaceState.Countdown))
            {
                beforePause = State;
                State = RaceState.Paused;
                if (!Versus)
                {
                    Time.timeScale = 0f;
                    AudioListener.pause = true;
                }
                TouchPad.Clear();
                Profile.Flush();
            }
            else if (!paused && State == RaceState.Paused)
            {
                State = beforePause;
                Time.timeScale = 1f;
                AudioListener.pause = false;
            }
        }

        public void ToggleGearbox()
        {
            Manual = !Manual;
            PlayerPrefs.SetInt(GearboxKey, Manual ? 1 : 0);
            PlayerPrefs.Save();
            Drivetrain d = Player.Drivetrain;
            d.Mode = Manual ? GearboxMode.Manual : GearboxMode.Automatic;
            if (!Manual && d.Gear == 0) d.SetGear(1);
            Say(Manual ? "CÂMBIO MANUAL" : "CÂMBIO AUTOMÁTICO");
        }

        public static readonly string[] LineNames = { "DESLIGADO", "SÓ NAS FREADAS", "COMPLETO" };

        public void StepLine(int way)
        {
            Profile.SetLine(Profile.Line + way);
            if (State != RaceState.Racing && State != RaceState.Countdown && State != RaceState.Paused) return;
            guide.Show(Free ? null : Player, Profile.Line);
            Say("TRAÇADO " + LineNames[Profile.Line]);
        }

        void Say(string text) { if (Message != null) Message(text); }

        // Sair da aba ou bloquear o celular pausa a corrida.
        void OnApplicationFocus(bool focus) { if (!focus && !Application.isEditor) SetPaused(true); }
        void OnApplicationPause(bool pause) { if (pause) SetPaused(true); }

        void Update()
        {
            if (Screen.height > Screen.width) SetPaused(true); // celular em pé
            PlayerInput.Read(Time.unscaledDeltaTime, Player.SpeedKmh);
            if (State == RaceState.Menu)
            {
                rev -= Time.deltaTime;
                Player.Input = new DriveInput { Throttle = rev > 0.65f ? 1f : 0f };
            }
            if (State == RaceState.Loading || State == RaceState.Menu) return;
            if (PlayerInput.Pause) SetPaused(State != RaceState.Paused);
            if (State == RaceState.Paused) return;

            if (PlayerInput.NextCamera && State != RaceState.Finished) {
                CameraRig.Next();
                PlayerPrefs.SetInt(ViewKey, (int)CameraRig.View);
            }
            if (PlayerInput.ToggleGearbox) ToggleGearbox();
            if (PlayerInput.ToggleLine && !Free) StepLine(1);
            if (State == RaceState.Racing)
            {
                if (Manual && PlayerInput.ShiftUp) Player.Drivetrain.ShiftUp();
                if (Manual && PlayerInput.ShiftDown) Player.Drivetrain.ShiftDown();
                if (PlayerInput.Respawn) Respawn(0);
            }
        }

        void FixedUpdate() { Tick(Time.fixedDeltaTime); }

        /// <summary>Um passo da corrida, no mesmo ritmo da física.</summary>
        public void Tick(float dt)
        {
            RaceState phase = Phase;
            if (Cars == null || phase == RaceState.Loading || phase == RaceState.Menu || phase == RaceState.Paused) return;
            respawnCooldown -= dt;

            if (phase == RaceState.Countdown)
            {
                if (!Waiting) Countdown -= dt;
                float second = Mathf.Ceil(Countdown);
                if (second < lastBeep && second >= 1f && second <= 3f)
                {
                    lastBeep = second;
                    voice.PlayOneShot(bank.Beep, 0.7f);
                }
                if (Countdown <= 0f)
                {
                    Become(RaceState.Racing);
                    phase = RaceState.Racing;
                    foreach (CarController c in Cars) c.Engaged = true;
                    voice.PlayOneShot(bank.Go, 0.8f);
                    Say("VAI!");
                }
            }

            // Jogador; depois da chegada, um piloto automático leva o carro.
            if (phase == RaceState.Finished)
            {
                if (drivers[0] == null) drivers[0] = new AiDriver(World.Track, 0.7f, 0f);
                Drive(0, dt);
            }
            // Online com o menu aberto o carro freia, mas o tempo continua.
            else Cars[0].Input = State == RaceState.Paused ? new DriveInput { Brake = Player.ForwardSpeed > 1f ? 0.6f : 0f } : PlayerInput.Drive;
            for (int i = 1; i < 4; i++)
            {
                if (!Versus) Drive(i, dt);
                else if (Net.Present(i)) Net.Guide(i, Cars[i], dt);
            }
            if (Versus) Net.Send(Player, Progress[0].Total);
            if (phase == RaceState.Countdown) return;

            for (int i = 0; i < 4; i++)
            {
                if (Versus && i > 0) break; // cada aparelho conta a própria corrida
                RaceProgress p = Progress[i];
                int lap = p.Lap, checkpoint = p.NextCheckpoint;
                float forward = Vector3.Dot(Cars[i].Body.linearVelocity, World.Track.At(Cars[i].RoadDistance).Forward);
                bool passed = p.Step(dt, Cars[i].RoadDistance, Cars[i].RoadLateral, forward);
                if (passed && i == 0) PlayerPassed(p, lap, checkpoint);
            }
            if (!Free) UpdatePosition();
            if (Phase == RaceState.Racing) CountDrift(dt);

            if (Phase == RaceState.Racing) WatchPlayer(dt);
        }

        /// <summary>Percebe quando o jogador precisa voltar à pista: oferece o botão e, se ele estiver mesmo preso, volta sozinho.</summary>
        void WatchPlayer(float dt)
        {
            DriveInput n = Player.Input;
            Drivetrain d = Player.Drivetrain;
            // Segurar o freio parado, no manual, não é estar preso.
            bool pushing = d.Gear != 0 && n.Handbrake < 0.5f && (n.Throttle > 0.4f || !Manual && n.Brake > 0.4f);
            float speed = Player.SpeedKmh;
            overturned = Player.transform.up.y < 0.35f && speed < 15f ? overturned + dt : 0f;
            stuck = pushing && speed < 6f ? stuck + dt : Mathf.Max(0f, stuck - dt * 2f);
            lost = !Free && Mathf.Abs(Player.RoadLateral) > 14f ? lost + dt : 0f;
            NeedsHelp = overturned > 0.4f || stuck > 1.8f || lost > 1.5f || WrongWay;
            if (overturned > 1.5f || stuck > 4f) Respawn(0);
            if (ghost <= 0f) return;
            ghost -= dt;
            // Só volta a bater quando não há ninguém encostado.
            if (ghost > 0f) return;
            for (int i = 1; i < 4; i++)
                if (Cars[i].gameObject.activeSelf && (Cars[i].Body.position - Player.Body.position).sqrMagnitude < 30f) { ghost = 0.2f; return; }
            Physics.IgnoreLayerCollision(PlayerLayer, RivalLayer, !contact);
        }

        void CountDrift(float dt)
        {
            int coins = Drift.Step(dt, Player.SpeedKmh, Player.SlipAngle, Player.GroundedWheels, Player.ForwardSpeed > 0f);
            if (coins > 0) PayDrift(coins);
        }

        void PayDrift(int coins)
        {
            Profile.Earn(coins, true);
            voice.PlayOneShot(bank.Coin, 0.35f);
            Say("DRIFT  +" + coins + " MOEDAS");
        }

        void PlayerHit(float speed, Vector3 point)
        {
            if (speed > 4.5f && Phase == RaceState.Racing && Drift.Drop()) Say("DRIFT PERDIDO");
        }

        void Drive(int i, float dt)
        {
            CarController c = Cars[i];
            if (Phase == RaceState.Countdown) { c.Input = new DriveInput { Throttle = 0.35f }; return; }
            // Carro mais próximo à frente, para desviar.
            float gap = 99f, side = 0f, length = World.Track.Length;
            for (int k = 0; k < 4; k++)
            {
                if (k == i || !Cars[k].gameObject.activeSelf) continue;
                float d = Mathf.Repeat(Cars[k].RoadDistance - c.RoadDistance, length);
                if (d > 0.5f && d < gap && Mathf.Abs(Cars[k].RoadLateral) < 9f) { gap = d; side = Cars[k].RoadLateral; }
            }
            // Ritmo levemente ajustado pela distância ao jogador, para a disputa não acabar cedo.
            float lead = i == 0 || Versus ? 0f : Progress[i].Total - Progress[0].Total;
            float pace = Free ? 1f : Mathf.Clamp(1f - lead * LevelBand[(int)Profile.Level], 0.90f, 1.05f);
            c.Input = drivers[i].Step(dt, c.Body.position, c.Body.rotation * Vector3.forward, c.Body.linearVelocity, c.RoadDistance, c.RoadLateral, gap, side, pace, c.Spec.Grip);
            if (drivers[i].WantsRespawn && Clear(i, Progress[i].RespawnDistance())) Respawn(i);
        }

        /// <summary>Não recoloca um carro em cima de outro.</summary>
        bool Clear(int i, float distance)
        {
            for (int k = 0; k < 4; k++)
                if (k != i && Cars[k].gameObject.activeSelf && Mathf.Abs(Mathf.DeltaAngle(Cars[k].RoadDistance / World.Track.Length * 360f, distance / World.Track.Length * 360f)) / 360f * World.Track.Length < 7f) return false;
            return true;
        }

        void Respawn(int i)
        {
            if (i == 0 && respawnCooldown > 0f) return;
            if (i == 0 && Free) { RespawnFree(); return; }
            float d = Progress[i].RespawnDistance();
            for (int tries = 0; tries < 4 && !Clear(i, d); tries++) d -= 8f;
            World.Require(World.Track.At(d).Position, 22f);
            Cars[i].Place(d, i == 0 ? 0f : natures[i].Lane);
            effects[i].OnPlaced();
            if (drivers[i] != null) drivers[i].Reset();
            if (i == 0) Settle();
        }

        /// <summary>No passeio livre volta para a estrada mais próxima, seja o circuito ou uma estrada do campo.</summary>
        void RespawnFree()
        {
            Vector3 p = Player.Body.position;
            RoadPath best = World.Track;
            float at, side, height, nearest;
            best.Project(p.x, p.z, out at, out side, out height);
            nearest = Mathf.Abs(side);
            foreach (SideRoad road in World.Track.Extra)
            {
                float d, l, h;
                road.Project(p.x, p.z, out d, out l, out h);
                if (Mathf.Abs(l) < nearest) { nearest = Mathf.Abs(l); best = road; at = d; }
            }
            RoadPath.Sample s = best.At(at);
            // Mantém o sentido em que o carro estava andando.
            Vector3 facing = Vector3.Dot(Player.transform.forward, s.Forward) < 0f ? -s.Forward : s.Forward;
            World.Require(s.Position, 22f);
            Player.PlaceFree(s.Position, Quaternion.LookRotation(facing));
            effects[0].OnPlaced();
            Settle();
        }

        void Settle()
        {
            respawnCooldown = 0.6f;
            Drift.Drop();
            overturned = stuck = lost = 0f;
            NeedsHelp = false;
            // Volta andando e, por dois segundos, atravessa os adversários em vez de bater neles.
            Player.Roll(8f);
            ghost = 2f;
            Physics.IgnoreLayerCollision(PlayerLayer, RivalLayer, true);
            CameraRig.Snap();
        }

        void PlayerPassed(RaceProgress p, int lap, int checkpoint)
        {
            if (Free) return;
            voice.PlayOneShot(bank.Beep, 0.6f);
            if (p.NextCheckpoint != 0 && !p.Finished) { Say("CHECKPOINT " + (checkpoint + 1)); return; }
            if (BestLap <= 0f || p.LastLap < BestLap)
            {
                BestLap = p.LastLap;
                PlayerPrefs.SetFloat(BestLapKey + Suffix, BestLap);
            }
            if (!p.Finished)
            {
                Say((p.Lap + 1 >= Laps ? "VOLTA FINAL  " : "VOLTA  ") + FormatTime(p.LastLap));
                return;
            }
            // O drift que ainda estava em andamento conta na chegada.
            int last = Drift.Finish();
            if (last > 0) Profile.Earn(last, true);
            NewRecord = BestRace <= 0f || p.FinishTime < BestRace;
            if (NewRecord)
            {
                BestRace = p.FinishTime;
                PlayerPrefs.SetFloat(BestRaceKey + Suffix + Profile.LapSuffix(Map, Laps), BestRace);
            }
            UpdatePosition();
            Earned = Profile.Reward(Position, Map, Versus ? Difficulty.Medium : Profile.Level, NewRecord, Laps);
            Profile.Earn(Earned);
            State = RaceState.Finished;
            NeedsHelp = false;
            guide.Show(null, 0);
            Quality.EndRace();
            voice.PlayOneShot(bank.Go, 0.8f);
            CameraRig.Orbit = true;
            if (Versus) Net.Finished(p.FinishTime);
        }

        void UpdatePosition()
        {
            if (State == RaceState.Finished) return; // a posição de chegada não muda mais
            if (Versus) { Position = OnlinePlace(); return; }
            RaceProgress me = Progress[0];
            int place = 1;
            for (int i = 1; i < 4; i++)
            {
                RaceProgress p = Progress[i];
                bool ahead = p.Finished && me.Finished ? p.FinishTime < me.FinishTime : p.Finished ? true : me.Finished ? false : p.Total > me.Total;
                if (ahead) place++;
            }
            Position = place;
        }

        /// <summary>Tempo com décimos, para o painel.</summary>
        public static string FormatTenths(int tenths) { return tenths / 600 + ":" + (tenths / 10 % 60).ToString("00") + "." + tenths % 10; }

        public static string FormatTime(float seconds)
        {
            if (seconds <= 0f) return "--:--.--";
            int c = Mathf.FloorToInt(seconds * 100f);
            return (c / 6000) + ":" + (c / 100 % 60).ToString("00") + "." + (c % 100).ToString("00");
        }
    }
}
