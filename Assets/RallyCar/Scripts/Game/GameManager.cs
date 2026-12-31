using System;
using UnityEngine;

namespace RallyCar
{
    public enum RaceState { Title, Countdown, Running, Paused, Won, Lost }

    /// <summary>
    /// The only component in the scene. Builds the whole game and owns the race:
    /// pass six checkpoints and return to the gate before the clock runs out.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public const float GoldTime = 125f, SilverTime = 140f, BronzeTime = 165f;

        const float StartSeconds = 40f;
        const float CheckpointSeconds = 27f;
        const float GridPosition = -9f;
        const string BestKey = "RallyCar.BestTime", GearboxKey = "RallyCar.Gearbox", VolumeKey = "RallyCar.Volume", TouchKey = "RallyCar.Touch";

        public RaceState State { get; private set; }
        public float RaceTime { get; private set; }
        public float TimeLeft { get; private set; }
        public float CountdownLeft { get; private set; }
        public int NextCheckpoint { get; private set; }
        public float BestTime { get; private set; }
        public bool NewRecord { get; private set; }
        public float DriftScore { get; private set; }
        public float CurrentDrift { get; private set; }
        public float Volume { get; private set; }
        public bool TouchControls { get; private set; }
        public bool Manual { get { return Car.Model.Drivetrain.Mode == GearboxMode.Manual; } }

        public TrackLayout Track { get; private set; }
        public CarController Car { get; private set; }
        public RallyInput Input { get; private set; }

        public event Action<RaceState> StateChanged;
        /// <summary>Checkpoint number and seconds gained.</summary>
        public event Action<int, float> CheckpointPassed;
        public event Action SettingsChanged;

        ChaseCamera view;
        RallyAudio sound;
        SnowEffects effects;
        float driftGrace, stuckTime;
        int lastBeep;

        void Awake()
        {
            Time.fixedDeltaTime = 0.01f;
            Time.maximumDeltaTime = 0.1f;
            if (Application.isMobilePlatform) Application.targetFrameRate = 60;
            else QualitySettings.vSyncCount = 1;

            Track = new TrackLayout();
            WorldBuilder.Build(Track, transform);
            Input = gameObject.AddComponent<RallyInput>();
            Car = CarController.Create(Track, Input, WorldBuilder.LitMaterial("Car", 0f), WorldBuilder.LitMaterial("Brake Lights", 0f));
            view = ChaseCamera.Create(Car);
            effects = new GameObject("Snow Effects").AddComponent<SnowEffects>();
            effects.Setup(Car, view.transform);
            sound = new GameObject("Audio").AddComponent<RallyAudio>();
            sound.Setup(Car);

            BestTime = PlayerPrefs.GetFloat(BestKey, 0f);
            Volume = PlayerPrefs.GetFloat(VolumeKey, 0.8f);
            AudioListener.volume = Volume;
            TouchControls = PlayerPrefs.GetInt(TouchKey, Application.isMobilePlatform ? 1 : 0) == 1;
            Car.Model.Drivetrain.Mode = (GearboxMode)PlayerPrefs.GetInt(GearboxKey, 0);

            Input.ShiftUp += () => Shift(true);
            Input.ShiftDown += () => Shift(false);
            Input.ToggleGearbox += () => { if (State == RaceState.Running) ToggleGearbox(); };
            Input.Respawn += Respawn;
            Input.ChangeCamera += () => { if (State == RaceState.Running) view.NextView(); };
            Input.Pause += TogglePause;

            new GameObject("Rally UI").AddComponent<RallyUI>().Setup(this);
            GoToTitle();
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        public void GoToTitle()
        {
            ResetRun();
            view.Orbit = true;
            Set(RaceState.Title);
        }

        public void StartRace()
        {
            ResetRun();
            view.Orbit = false;
            view.Snap();
            CountdownLeft = 3.2f;
            lastBeep = 4;
            Set(RaceState.Countdown);
        }

        void ResetRun()
        {
            Unfreeze();
            RaceTime = 0f;
            TimeLeft = StartSeconds;
            NextCheckpoint = 0;
            DriftScore = CurrentDrift = 0f;
            driftGrace = stuckTime = 0f;
            NewRecord = false;
            Input.ReleaseTouch();
            Car.ControlsEnabled = false;
            Car.Place(GridPosition);
            effects.Clear();
        }

        public void TogglePause()
        {
            if (State == RaceState.Running)
            {
                Time.timeScale = 0f;
                AudioListener.pause = true;
                Set(RaceState.Paused);
            }
            else if (State == RaceState.Paused)
            {
                Unfreeze();
                Input.ReleaseTouch();
                Set(RaceState.Running);
            }
        }

        static void Unfreeze()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && State == RaceState.Running) TogglePause();
        }

        void Shift(bool up)
        {
            if (State != RaceState.Running || !Manual) return;
            Drivetrain box = Car.Model.Drivetrain;
            if (up) box.ShiftUp();
            else if (box.Gear > 1 || Car.ForwardSpeed < 4f) box.ShiftDown(); // no reverse at speed
        }

        public void ToggleGearbox()
        {
            Drivetrain box = Car.Model.Drivetrain;
            box.Mode = Manual ? GearboxMode.Automatic : GearboxMode.Manual;
            PlayerPrefs.SetInt(GearboxKey, (int)box.Mode);
            SettingsChanged?.Invoke();
        }

        public void ToggleTouchControls()
        {
            TouchControls = !TouchControls;
            Input.ReleaseTouch();
            PlayerPrefs.SetInt(TouchKey, TouchControls ? 1 : 0);
            SettingsChanged?.Invoke();
        }

        public void CycleVolume()
        {
            Volume = Volume > 0.9f ? 0f : Mathf.Min(1f, Volume + 0.2f);
            AudioListener.volume = Volume;
            PlayerPrefs.SetFloat(VolumeKey, Volume);
            SettingsChanged?.Invoke();
        }

        public void PlayClick() { sound.PlayClick(); }

        public void Respawn()
        {
            if (State != RaceState.Running) return;
            // Return to the nearest point of the road, but never beyond the next checkpoint.
            float from = NextCheckpoint == 0 ? GridPosition : Track.Checkpoints[NextCheckpoint - 1];
            float ahead = Mathf.Repeat(Car.RoadDistance - from, Track.Length);
            float sector = Track.Checkpoints[NextCheckpoint] - from;
            float distance = ahead < sector ? from + Mathf.Min(ahead, sector - 15f) : from;
            Car.Place(distance);
            view.Snap();
            stuckTime = 0f;
            CurrentDrift = 0f;
        }

        void Update()
        {
            if (State == RaceState.Countdown)
            {
                CountdownLeft -= Time.deltaTime;
                int beep = Mathf.CeilToInt(CountdownLeft);
                if (beep < lastBeep && beep <= 3)
                {
                    lastBeep = beep;
                    sound.PlayCountdown(beep <= 0);
                }
                if (CountdownLeft > 0f) return;
                Car.ControlsEnabled = true;
                Set(RaceState.Running);
            }
        }

        void FixedUpdate()
        {
            if (State != RaceState.Running) return;
            float dt = Time.fixedDeltaTime;
            RaceTime += dt;
            TimeLeft -= dt;
            ScoreDrift(dt);
            CheckGates();
            if (State != RaceState.Running) return;
            RescueIfLost(dt);
            if (TimeLeft <= 0f)
            {
                TimeLeft = 0f;
                Finish(false);
            }
        }

        void CheckGates()
        {
            float target = Track.Checkpoints[NextCheckpoint];
            float offset = Mathf.Repeat(Car.RoadDistance - target + Track.Length * 0.5f, Track.Length) - Track.Length * 0.5f;
            if (offset < 0f || offset > 8f || Mathf.Abs(Car.RoadLateral) > 9f) return;

            NextCheckpoint++;
            if (NextCheckpoint >= Track.Checkpoints.Length)
            {
                NextCheckpoint = Track.Checkpoints.Length - 1;
                Finish(true);
                return;
            }
            TimeLeft += CheckpointSeconds;
            sound.PlayCheckpoint();
            CheckpointPassed?.Invoke(NextCheckpoint, CheckpointSeconds);
        }

        void ScoreDrift(float dt)
        {
            float angle = Mathf.Abs(Car.Model.DriftAngle);
            bool drifting = angle > 14f && angle < 110f && Car.SpeedKmh > 30f && Car.GroundedWheels >= 2;
            if (drifting)
            {
                CurrentDrift += angle * Car.SpeedKmh * 0.035f * dt;
                driftGrace = 0.7f;
                return;
            }
            driftGrace -= dt;
            if (driftGrace > 0f || CurrentDrift <= 0f) return;
            if (CurrentDrift > 20f) DriftScore += CurrentDrift;
            CurrentDrift = 0f;
        }

        void RescueIfLost(float dt)
        {
            bool overturned = Car.transform.up.y < 0.3f && Car.SpeedKmh < 12f;
            bool lost = Mathf.Abs(Car.RoadLateral) > 55f;
            stuckTime = overturned || lost ? stuckTime + dt : 0f;
            if (stuckTime > 1.8f) Respawn();
        }

        void Finish(bool won)
        {
            DriftScore += CurrentDrift;
            CurrentDrift = 0f;
            if (won && (BestTime <= 0f || RaceTime < BestTime))
            {
                BestTime = RaceTime;
                NewRecord = true;
                PlayerPrefs.SetFloat(BestKey, BestTime);
                PlayerPrefs.Save();
            }
            Car.ControlsEnabled = false;
            view.Orbit = true;
            sound.PlayEnd(won);
            Set(won ? RaceState.Won : RaceState.Lost);
        }

        void Set(RaceState state)
        {
            State = state;
            StateChanged?.Invoke(state);
        }
    }
}
