using System;
using System.Collections;
using UnityEngine;

namespace RallyCar
{
    public enum RaceState { Loading, Menu, Countdown, Racing, Paused, Finished }

    /// <summary>
    /// Comanda o jogo: carrega o mapa, coloca os 4 carros no grid, conta a largada, marca checkpoints,
    /// posições, cronômetro, recordes e moedas. Também cuida do passeio livre. É um jogo para uma pessoa só.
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
        public int Laps { get { return Map.Laps; } }
        /// <summary>Carro mostrado na garagem; pode ainda não ser do jogador.</summary>
        public int Shown { get; private set; }
        public float Loading { get; private set; }
        public bool WrongWay { get { return State == RaceState.Racing && !Free && PlayerProgress.WrongWaySeconds > 1.2f; } }
        /// <summary>Mensagem rápida para o painel: checkpoint, volta, câmbio.</summary>
        public event Action<string> Message;

        static readonly float[] Skill = { 1f, 0.93f, 1.0f, 1.06f };
        static readonly float[] Lane = { 0f, 1.9f, -1.7f, 0.6f };
        static readonly float[] LevelSkill = { 0.80f, 0.93f, 1.07f }, LevelBand = { 0.0010f, 0.0006f, 0.0003f };

        readonly AiDriver[] drivers = new AiDriver[4];
        readonly CarEffects[] effects = new CarEffects[4];
        readonly CarAudio[] audios = new CarAudio[4];
        CarAudio.Bank bank;
        AudioSource voice;
        float respawnCooldown, lastBeep, overturned;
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
            Dress(0, Profile.Car, Profile.Look(Profile.Car));
            Snowfall.Setup(CameraRig.transform);
            CameraRig.Setup(Cars[0], World);
            CameraRig.SetView(PlayerPrefs.GetInt(ViewKey, 0));
            Quality.Setup(effects);
            StartCoroutine(Enter(Profile.Map));
        }

        void Dress(int i, int car, CarLook look)
        {
            CarSpec spec = CarSpec.All[car];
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
            BestLap = PlayerPrefs.GetFloat(BestLapKey + Suffix, 0f);
            BestRace = PlayerPrefs.GetFloat(BestRaceKey + Suffix, 0f);
            for (int i = 0; i < 4; i++)
            {
                Cars[i].Setup(World.Track);
                effects[i].SetMap(info);
                drivers[i] = null;
            }
            World.SetQuality(Quality.Tier);
            Quality.Settle();
            World.Eye.enabled = true;
            if (race) StartRace(free); else ToMenu();
            World.ReviewAll();
            yield return null;
            WebBridge.Ready();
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
        public void Refit()
        {
            Dress(0, Shown, Profile.Look(Shown));
            effects[0].Wash();
            PlaceOnGrid();
        }

        public void PlayCoin() { voice.PlayOneShot(bank.Coin, 0.5f); }

        /// <summary>Adversários com carros de força parecida com a do jogador, sem repetir.</summary>
        void PickRivals()
        {
            int mine = Profile.Car, count = CarSpec.All.Length;
            // Ordem de preço também é ordem de desempenho: os vizinhos mais próximos.
            for (int i = 1, step = 1; i < 4; step++)
            {
                int car = mine + (step % 2 == 0 ? -(step / 2) : (step + 1) / 2);
                if (car < 0 || car >= count) continue;
                CarLook look = CarLook.For(CarSpec.All[car]);
                look.Number = 11 + car * 9;
                Dress(i, car, look);
                i++;
            }
        }

        /// <summary>Grid 2x2: o jogador larga em último e precisa ultrapassar.</summary>
        void PlaceOnGrid()
        {
            for (int i = 0; i < 4; i++)
            {
                int row = i == 0 ? 3 : i - 1;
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
            Position = 4;
            Earned = 0;
            NewRecord = false;
            respawnCooldown = overturned = 0f;
        }

        public void ToMenu()
        {
            Free = false;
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
            Free = free;
            WebBridge.EnterRace();
            if (Shown != Profile.Car) { Shown = Profile.Car; Dress(0, Shown, Profile.Look(Shown)); }
            Physics.IgnoreLayerCollision(PlayerLayer, RivalLayer, !Profile.Contact);
            for (int i = 0; i < 4; i++) Cars[i].gameObject.SetActive(true);
            PickRivals();
            float level = LevelSkill[(int)Profile.Level];
            for (int i = 1; i < 4; i++) drivers[i] = new AiDriver(World.Track, Skill[i] * level, Lane[i]);
            drivers[0] = null;
            PlaceOnGrid();
            TouchPad.Clear();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Countdown = Free ? 0.05f : 3.6f; // o passeio começa na hora
            lastBeep = 4f;
            State = RaceState.Countdown;
            CameraRig.Orbit = false;
            CameraRig.Shift = 0f;
            CameraRig.Snap();
            Quality.Settle();
        }

        public void SetPaused(bool paused)
        {
            if (paused && (State == RaceState.Racing || State == RaceState.Countdown))
            {
                beforePause = State;
                State = RaceState.Paused;
                Time.timeScale = 0f;
                AudioListener.pause = true;
                TouchPad.Clear();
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

        void Say(string text) { if (Message != null) Message(text); }

        // Sair da aba ou bloquear o celular pausa a corrida.
        void OnApplicationFocus(bool focus) { if (!focus && !Application.isEditor) SetPaused(true); }
        void OnApplicationPause(bool pause) { if (pause) SetPaused(true); }

        void Update()
        {
            if (Screen.height > Screen.width) SetPaused(true); // celular em pé
            PlayerInput.Read(Time.unscaledDeltaTime, Player.SpeedKmh);
            if (State == RaceState.Loading || State == RaceState.Menu) return;
            if (PlayerInput.Pause) SetPaused(State != RaceState.Paused);
            if (State == RaceState.Paused) return;

            if (PlayerInput.NextCamera && State != RaceState.Finished) {
                CameraRig.Next();
                PlayerPrefs.SetInt(ViewKey, (int)CameraRig.View);
            }
            if (PlayerInput.ToggleGearbox) ToggleGearbox();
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
            if (Cars == null || State == RaceState.Loading || State == RaceState.Menu || State == RaceState.Paused) return;
            respawnCooldown -= dt;

            if (State == RaceState.Countdown)
            {
                Countdown -= dt;
                float second = Mathf.Ceil(Countdown);
                if (second < lastBeep && second >= 1f && second <= 3f)
                {
                    lastBeep = second;
                    voice.PlayOneShot(bank.Beep, 0.7f);
                }
                if (Countdown <= 0f)
                {
                    State = RaceState.Racing;
                    foreach (CarController c in Cars) c.Engaged = true;
                    voice.PlayOneShot(bank.Go, 0.8f);
                    Say("VAI!");
                }
            }

            // Jogador; depois da chegada, um piloto automático leva o carro.
            if (State == RaceState.Finished)
            {
                if (drivers[0] == null) drivers[0] = new AiDriver(World.Track, 0.7f, 0f);
                Drive(0, dt);
            }
            else Cars[0].Input = PlayerInput.Drive;
            for (int i = 1; i < 4; i++) Drive(i, dt);
            if (State == RaceState.Countdown) return;

            for (int i = 0; i < 4; i++)
            {
                RaceProgress p = Progress[i];
                int lap = p.Lap, checkpoint = p.NextCheckpoint;
                float forward = Vector3.Dot(Cars[i].Body.linearVelocity, World.Track.At(Cars[i].RoadDistance).Forward);
                bool passed = p.Step(dt, Cars[i].RoadDistance, Cars[i].RoadLateral, forward);
                if (passed && i == 0) PlayerPassed(p, lap, checkpoint);
            }
            if (!Free) UpdatePosition();

            // Capotou: volta sozinho depois de 2,5 s.
            overturned = Player.transform.up.y < 0.25f && Player.SpeedKmh < 12f ? overturned + dt : 0f;
            if (overturned > 2.5f && State == RaceState.Racing) Respawn(0);
        }

        void Drive(int i, float dt)
        {
            CarController c = Cars[i];
            if (State == RaceState.Countdown) { c.Input = new DriveInput { Throttle = 0.35f }; return; }
            // Carro mais próximo à frente, para desviar.
            float gap = 99f, side = 0f, length = World.Track.Length;
            for (int k = 0; k < 4; k++)
            {
                if (k == i) continue;
                float d = Mathf.Repeat(Cars[k].RoadDistance - c.RoadDistance, length);
                if (d > 0.5f && d < gap && Mathf.Abs(Cars[k].RoadLateral) < 9f) { gap = d; side = Cars[k].RoadLateral; }
            }
            // Ritmo levemente ajustado pela distância ao jogador, para a disputa não acabar cedo.
            float lead = i == 0 ? 0f : Progress[i].Total - Progress[0].Total;
            float pace = Free ? 1f : Mathf.Clamp(1f - lead * LevelBand[(int)Profile.Level], 0.90f, 1.05f);
            c.Input = drivers[i].Step(dt, c.Body.position, c.Body.rotation * Vector3.forward, c.Body.linearVelocity, c.RoadDistance, c.RoadLateral, gap, side, pace, c.Spec.Grip);
            if (drivers[i].WantsRespawn && Clear(i, Progress[i].RespawnDistance())) Respawn(i);
        }

        /// <summary>Não recoloca um carro em cima de outro.</summary>
        bool Clear(int i, float distance)
        {
            for (int k = 0; k < 4; k++)
                if (k != i && Mathf.Abs(Mathf.DeltaAngle(Cars[k].RoadDistance / World.Track.Length * 360f, distance / World.Track.Length * 360f)) / 360f * World.Track.Length < 7f) return false;
            return true;
        }

        void Respawn(int i)
        {
            if (i == 0 && respawnCooldown > 0f) return;
            if (i == 0 && Free) { RespawnFree(); return; }
            float d = Progress[i].RespawnDistance();
            for (int tries = 0; tries < 4 && !Clear(i, d); tries++) d -= 8f;
            World.Require(World.Track.At(d).Position, 22f);
            Cars[i].Place(d, i == 0 ? 0f : Lane[i]);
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
            respawnCooldown = 1.5f;
            overturned = 0f;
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
                PlayerPrefs.Save();
                Say((p.Lap + 1 >= Laps ? "VOLTA FINAL  " : "VOLTA  ") + FormatTime(p.LastLap));
                return;
            }
            NewRecord = BestRace <= 0f || p.FinishTime < BestRace;
            if (NewRecord)
            {
                BestRace = p.FinishTime;
                PlayerPrefs.SetFloat(BestRaceKey + Suffix, BestRace);
            }
            PlayerPrefs.Save();
            UpdatePosition();
            Earned = Profile.Reward(Position, Map, Profile.Level, NewRecord);
            Profile.Earn(Earned);
            State = RaceState.Finished;
            voice.PlayOneShot(bank.Go, 0.8f);
            CameraRig.Orbit = true;
        }

        void UpdatePosition()
        {
            if (State == RaceState.Finished) return; // a posição de chegada não muda mais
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
