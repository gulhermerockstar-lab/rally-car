using System;
using UnityEngine;

namespace RallyCar
{
    public enum RaceState { Menu, Countdown, Racing, Paused, Finished }

    /// <summary>
    /// Comanda o jogo: monta o cenário, coloca os 4 carros no grid, conta a largada, marca checkpoints,
    /// posições, cronômetro e melhor tempo.
    /// </summary>
    public class RaceManager : MonoBehaviour
    {
        public const int Laps = 2;
        const string BestLapKey = "rally.melhorVolta", BestRaceKey = "rally.melhorCorrida", GearboxKey = "rally.manual";

        public World World;
        public CarController CarPrefab;
        public CameraRig CameraRig;
        public PlayerInput PlayerInput;
        public GraphicsQuality Quality;
        public Snowfall Snowfall;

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
        public bool Manual { get; private set; }
        public bool WrongWay { get { return State == RaceState.Racing && PlayerProgress.WrongWaySeconds > 1.2f; } }
        /// <summary>Mensagem rápida para o painel: checkpoint, volta, câmbio.</summary>
        public event Action<string> Message;

        static readonly Color[] TeamColors =
        {
            new Color(0.72f, 0.03f, 0.02f), new Color(0.03f, 0.12f, 0.50f), new Color(0.85f, 0.45f, 0.03f), new Color(0.04f, 0.30f, 0.14f)
        };
        static readonly float[] Skill = { 1f, 0.90f, 0.99f, 1.07f };
        static readonly float[] Lane = { 0f, 1.9f, -1.7f, 0.6f };

        AiDriver[] drivers;
        CarAudio.Bank bank;
        AudioSource voice;
        float respawnCooldown, lastBeep;
        RaceState beforePause;
        float overturned;

        void Awake()
        {
            Time.timeScale = 1f;
            // Celular usa árvores mais simples; a escolha é feita uma vez, porque a malha nasce aqui.
            World.Build(GraphicsQuality.Detect() == QualityTier.Low ? 0 : 1);
            BestLap = PlayerPrefs.GetFloat(BestLapKey, 0f);
            BestRace = PlayerPrefs.GetFloat(BestRaceKey, 0f);
            Manual = PlayerPrefs.GetInt(GearboxKey, 0) == 1;

            bank = new CarAudio.Bank();
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            Cars = new CarController[4];
            Progress = new RaceProgress[4];
            drivers = new AiDriver[4];
            CarEffects[] effects = new CarEffects[4];
            for (int i = 0; i < 4; i++)
            {
                CarController car = Instantiate(CarPrefab);
                car.name = i == 0 ? "Carro do jogador" : "Adversario " + i;
                car.Setup(World.Track);
                effects[i] = car.GetComponent<CarEffects>();
                effects[i].TeamColor = TeamColors[i];
                effects[i].Setup(World, i == 0);
                car.GetComponent<CarAudio>().Setup(bank, i == 0);
                Cars[i] = car;
                if (i > 0) drivers[i] = new AiDriver(World.Track, Skill[i], Lane[i]);
            }
            Snowfall.Setup(CameraRig.transform);
            CameraRig.Setup(Cars[0], World);
            Quality.Setup(effects);
            ToMenu();
        }

        void Start() { WebBridge.Ready(); }

        /// <summary>Grid 2x2: o jogador larga em último e precisa ultrapassar.</summary>
        void PlaceOnGrid()
        {
            for (int i = 0; i < 4; i++)
            {
                int row = i == 0 ? 3 : i - 1;
                Progress[i] = new RaceProgress(World.Track, Laps);
                Cars[i].Engaged = false;
                Cars[i].Input = new DriveInput();
                Cars[i].Drivetrain.Mode = i == 0 && Manual ? GearboxMode.Manual : GearboxMode.Automatic;
                Cars[i].Place(RaceProgress.GridOffset - (row / 2) * 8.5f - (row % 2) * 2.5f, row % 2 == 0 ? -2.3f : 2.3f);
                Cars[i].GetComponent<CarEffects>().OnPlaced();
                Progress[i].Step(0f, Cars[i].RoadDistance, Cars[i].RoadLateral, 0f);
                if (drivers[i] != null) drivers[i].Reset();
            }
            Position = 4;
            NewRecord = false;
            respawnCooldown = overturned = 0f;
        }

        public void ToMenu()
        {
            PlaceOnGrid();
            State = RaceState.Menu;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            CameraRig.Orbit = true;
            CameraRig.Snap();
        }

        public void StartRace()
        {
            WebBridge.Fullscreen();
            PlaceOnGrid();
            TouchPad.Clear();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Countdown = 3.6f;
            lastBeep = 4f;
            State = RaceState.Countdown;
            CameraRig.Orbit = false;
            CameraRig.Snap();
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
            if (PlayerInput.Pause) SetPaused(State != RaceState.Paused);
            if (State == RaceState.Paused || State == RaceState.Menu) return;

            if (PlayerInput.NextCamera && State != RaceState.Finished) CameraRig.Next();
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
            if (Cars == null || State == RaceState.Menu || State == RaceState.Paused) return;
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
            UpdatePosition();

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
            float pace = Mathf.Clamp(1f - lead * 0.0006f, 0.93f, 1.05f);
            c.Input = drivers[i].Step(dt, c.Body.position, c.Body.rotation * Vector3.forward, c.Body.linearVelocity, c.RoadDistance, c.RoadLateral, gap, side, pace);
            if (drivers[i].WantsRespawn && Free(i, Progress[i].RespawnDistance())) Respawn(i);
        }

        /// <summary>Não recoloca um carro em cima de outro.</summary>
        bool Free(int i, float distance)
        {
            for (int k = 0; k < 4; k++)
                if (k != i && Mathf.Abs(Mathf.DeltaAngle(Cars[k].RoadDistance / World.Track.Length * 360f, distance / World.Track.Length * 360f)) / 360f * World.Track.Length < 7f) return false;
            return true;
        }

        void Respawn(int i)
        {
            if (i == 0 && respawnCooldown > 0f) return;
            float d = Progress[i].RespawnDistance();
            for (int tries = 0; tries < 4 && !Free(i, d); tries++) d -= 8f;
            Cars[i].Place(d, i == 0 ? 0f : Lane[i]);
            Cars[i].GetComponent<CarEffects>().OnPlaced();
            if (drivers[i] != null) drivers[i].Reset();
            if (i != 0) return;
            respawnCooldown = 1.5f;
            overturned = 0f;
            CameraRig.Snap();
        }

        void PlayerPassed(RaceProgress p, int lap, int checkpoint)
        {
            voice.PlayOneShot(bank.Beep, 0.6f);
            if (p.NextCheckpoint != 0 && !p.Finished) { Say("CHECKPOINT " + (checkpoint + 1)); return; }
            if (BestLap <= 0f || p.LastLap < BestLap)
            {
                BestLap = p.LastLap;
                PlayerPrefs.SetFloat(BestLapKey, BestLap);
            }
            if (!p.Finished)
            {
                PlayerPrefs.Save();
                Say("VOLTA FINAL  " + FormatTime(p.LastLap));
                return;
            }
            NewRecord = BestRace <= 0f || p.FinishTime < BestRace;
            if (NewRecord)
            {
                BestRace = p.FinishTime;
                PlayerPrefs.SetFloat(BestRaceKey, BestRace);
            }
            PlayerPrefs.Save();
            UpdatePosition();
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

        public static string FormatTime(float seconds)
        {
            if (seconds <= 0f) return "--:--.--";
            int c = Mathf.FloorToInt(seconds * 100f);
            return (c / 6000) + ":" + (c / 100 % 60).ToString("00") + "." + (c % 100).ToString("00");
        }
    }
}
