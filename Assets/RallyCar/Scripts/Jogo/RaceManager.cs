using System;
using System.Collections;
using UnityEngine;

namespace RallyCar
{
    public enum RaceState { Loading, Menu, Countdown, Racing, Paused, Finished }

    /// <summary>
    /// Comanda o jogo: carrega o mapa, coloca os carros no grid (até 8), conta a largada, marca checkpoints,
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
        /// <summary>Jogador e adversários, no máximo: o grid tem este tanto de lugares.</summary>
        public const int MaxCars = 8;
        /// <summary>0 é o jogador; depois vêm os outros jogadores da sala e os pilotos do computador. Só cresce quando uma corrida pede mais carros.</summary>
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
        /// <summary>Mapa que está sendo carregado; online ele pode não ser o escolhido no menu.</summary>
        public int Going { get; private set; }
        public int Laps { get { return Versus ? Net.Laps > 0 ? Net.Laps : Map.Laps : Profile.LapsOn(Map); } }
        /// <summary>Corrida entre jogadores: com ou sem pilotos do computador, e sem congelar na pausa.</summary>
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

        readonly Nature[] natures = new Nature[MaxCars];
        /// <summary>Lugar de cada carro no grid, sorteado a cada corrida.</summary>
        readonly int[] rows = new int[MaxCars];
        readonly string[] names = new string[MaxCars];
        readonly AiDriver[] drivers = new AiDriver[MaxCars];
        readonly CarEffects[] effects = new CarEffects[MaxCars];
        readonly CarDistance[] distances = new CarDistance[MaxCars];
        readonly CarAudio[] audios = new CarAudio[MaxCars];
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
            Cars = new CarController[0];
            Progress = new RaceProgress[MaxCars];
            Net = gameObject.AddComponent<Online>();
            Net.Setup(this);
            Quality.Probe = new GameObject("Reflexo do carro").AddComponent<CarProbe>();
            Quality.Setup(effects);
            Atmosphere.Clock = Mathf.Clamp(PlayerPrefs.GetInt(ClockKey, 0), 0, ClockNames.Length - 1);
            Fleet(1);
            Quality.Probe.Target = Cars[0].transform;
            Cars[0].Impact += PlayerHit;
            Cars[0].WheelHurt += i => Say(Player.Wrecked ? "" : Player.Tyres[i] == CarController.Tyre.Lost ? "PERDEU UMA RODA" : "PNEU FURADO");
            Dress(0, Profile.Car, Profile.Look(Profile.Car), Profile.Parts(Profile.Car));
            guide = gameObject.AddComponent<RacingGuide>();
            guide.Setup(LineMaterial);
            Snowfall.Setup(CameraRig.transform);
            Weather = new GameObject("Clima").AddComponent<Weather>();
            Weather.Setup(Snowfall, Atmosphere, CameraRig.transform);
            Atmosphere.SunMoved += World.MoveSun;
            Quality.Weather = Weather;
            CameraRig.Setup(Cars[0], World);
            CameraRig.SetView(PlayerPrefs.GetInt(ViewKey, 0));
            StartCoroutine(Enter(Profile.Map));
        }

        /// <summary>Garante "count" carros. Cada um só é criado quando uma corrida precisa dele: no celular, memória parada faz falta.</summary>
        void Fleet(int count)
        {
            for (int i = Cars.Length; i < count; i++)
            {
                CarController car = Instantiate(CarPrefab);
                car.name = i == 0 ? "Carro do jogador" : "Adversario " + i;
                foreach (Transform t in car.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = i == 0 ? PlayerLayer : RivalLayer;
                effects[i] = car.GetComponent<CarEffects>();
                effects[i].Setup(World, i == 0);
                distances[i] = car.gameObject.AddComponent<CarDistance>();
                distances[i].Setup();
                audios[i] = car.GetComponent<CarAudio>();
                audios[i].Setup(bank, i == 0);
                if (i == 0) ExtremeRendererFeature.Movers.Clear();
                ExtremeRendererFeature.Movers.Add(car.transform);
                int me = i;
                car.Fragile = i == 0 ? 1f : 0.5f;
                car.Exploded += () => Blast(me);
                CarController[] more = Cars;
                Array.Resize(ref more, i + 1);
                more[i] = car;
                Cars = more;
                if (World.Track != null)
                {
                    car.Setup(World.Track);
                    effects[i].SetMap(Map);
                }
                Quality.Dress(effects[i]);
                World.Anchors.Add(car.transform);
                // Parado e invisível até o cenário existir.
                car.gameObject.SetActive(false);
            }
        }

        /// <param name="parts">Peças montadas; null para o carro de fábrica.</param>
        void Dress(int i, int car, CarLook look, CarParts parts)
        {
            CarSpec spec = parts != null ? parts.Apply(CarSpec.All[car]) : CarSpec.All[car];
            spec = CarBuild.Apply(spec, look);
            Cars[i].Configure(spec, look.Raise);
            effects[i].Dress(spec, look);
            distances[i].Dress();
            audios[i].Tune(spec);
        }

        // ------------------------------------------------------------ mapa
        long heap;

        /// <summary>
        /// Um quadro da tela de carregamento: faz quantas etapas couberem em 45 ms, em vez de uma etapa (às vezes de 1 ms) por
        /// quadro. Falso quando acabou. No navegador a memória só cresce: o que já foi usado na montagem é liberado no caminho.
        /// </summary>
        bool Work(IEnumerator work)
        {
            float stop = Time.realtimeSinceStartup + 0.045f;
            bool more = true;
            while (more && Time.realtimeSinceStartup < stop) more = work.MoveNext();
            long now = GC.GetTotalMemory(false);
            if (now < heap) heap = now; // o coletor já passou sozinho
            if (now - heap > (GraphicsQuality.IsMobile ? 24L : 64L) << 20) { GC.Collect(); heap = now; }
            return more;
        }

        /// <summary>Troca de mapa: a tela de carregamento fica por cima enquanto o cenário é montado.</summary>
        public void LoadMap(int map, bool race, bool free)
        {
            if (State == RaceState.Loading) return;
            if (map == loaded) { if (race) StartRace(free); else ToMenu(); return; }
            StartCoroutine(Enter(map, race, free));
        }

        IEnumerator Enter(int map, bool race = false, bool free = false)
        {
            Going = map;
            State = RaceState.Loading;
            Loading = 0f;
            Time.timeScale = 1f;
            AudioListener.pause = true;
            foreach (CarController c in Cars) c.gameObject.SetActive(false);
            yield return null; // deixa a tela de carregamento aparecer
            // Atrás dela nada se vê: sem desenhar o 3D, o mapa fica pronto bem mais cedo em aparelho fraco.
            World.Eye.enabled = false;
            loaded = map;
            heap = GC.GetTotalMemory(false);
            MapInfo info = MapInfo.All[map];
            Weather.Begin(info, info.Snowfall);
            Atmosphere.Prepare(info, Weather.Now);
            IEnumerator sky = Atmosphere.Wait();
            IEnumerator work = World.Load(info, p => Loading = p);
            while (Work(work)) yield return null;

            Atmosphere.Apply(info);
            while (sky.MoveNext()) yield return null;
            ReadRecords();
            for (int i = 0; i < Cars.Length; i++)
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
                while (Work(work)) yield return null;
            }
            else ToMenu();
            World.Eye.enabled = true;
            World.ReviewAll();
            // O que sobrou da montagem sai da memória agora, e não no meio da corrida.
            MeshExtensions.Trim();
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

        // ------------------------------------------------------------ adversários
        static readonly string[] BotNames = { "CAIO", "LARA", "TECO", "NINA", "BRUNO", "IARA", "DANTE", "MALU", "RICO", "ZECA", "JADE", "OTTO", "LINA", "TITO", "DORA", "GAEL" };
        /// <summary>Sorteio da corrida. Na sala, a semente vem com a largada: todos os aparelhos montam os mesmos adversários.</summary>
        System.Random dice = new System.Random();

        /// <summary>Quantos carros correm agora, contando o do jogador.</summary>
        public int Racers { get; private set; }
        /// <summary>O carro está nesta corrida (quem saiu da sala não conta).</summary>
        public bool Running(int i) { return i < Cars.Length && Cars[i].gameObject.activeSelf; }
        public bool IsBot(int i) { return i > 0 && (!Versus || Net.IsBot(i)); }
        public string NameOf(int i) { return i == 0 ? Versus ? Net.Tag : "VOCÊ" : IsBot(i) ? names[i] : Net.Name(i); }

        /// <summary>Sorteia carro, visual, jeito de dirigir e lugar no grid; os carros têm força parecida com a de quem joga.</summary>
        /// <param name="from">Primeiro lugar de Cars que é do computador; antes dele estão as pessoas.</param>
        /// <param name="middle">Carro de referência: os adversários vêm de carros próximos dele em preço e desempenho.</param>
        IEnumerator PickRivals(int from, int count, int middle, float stage, int hard)
        {
            // Ordem de preço também é ordem de desempenho: com mais adversários, a faixa de carros se abre.
            int range = Mathf.Clamp(count + 2, 5, CarSpec.All.Length), first = Mathf.Clamp(middle - range / 2, 0, CarSpec.All.Length - range);
            int[] pool = Shuffle(range), force = Shuffle(count), called = Shuffle(BotNames.Length);
            for (int k = 0; k < count; k++)
            {
                int i = from + k, car = first + pool[k % range];
                CarLook look = CarLook.For(CarSpec.All[car]);
                look.Step(0, Any(0, CarLook.Paints.Length));
                look.Step(1, Any(0, CarLook.Finishes.Length));
                look.Step(2, Any(0, CarLook.Wheels.Length));
                look.Step(3, Any(0, CarLook.Rims.Length));
                look.Step(5, Any(0, CarLook.Decals.Length));
                look.DecalColor = (look.Paint + Any(1, CarLook.Paints.Length)) % CarLook.Paints.Length;
                look.Number = Any(2, 100);
                // Um em cada três vem com o kit do carro. Blindado e com espinhos, só contra quem também está armado.
                look.Kit = Any(0, 3) == 0 ? 1 : 0;
                CarLook mine = Profile.Look(Shown);
                if (!Versus && mine.Armor + mine.Spikes > 0 && Any(0, 5) < 2)
                {
                    look.Armor = Any(1, CarBuild.Armors.Length);
                    look.Spikes = Any(0, CarBuild.Spikes.Length);
                }
                names[i] = BotNames[called[k]];
                // Peças no nível das do jogador: preparar o carro ajuda, mas a corrida continua disputada.
                Dress(i, car, look, CarParts.Random(stage * 0.9f, new System.Random(Any(1, 1000000))));
                float strength = count > 1 ? Mathf.Lerp(0.94f, 1.05f, force[k] / (count - 1f)) : 1f;
                natures[i] = new Nature
                {
                    Skill = (strength + Roll(-0.035f, 0.035f)) * LevelSkill[hard],
                    Lane = Roll(-2.2f, 2.2f),
                    Mood = Roll(0.02f, 0.09f),
                    Wander = Roll(0.4f, 2f),
                    Mistakes = Roll(0.5f, 1.5f) * (2.6f - 0.8f * hard),
                    Reaction = Roll(0f, 0.65f - 0.15f * hard),
                    Seed = Any(1, 1000000)
                };
                // Um carro por quadro, atrás da tela de carregamento.
                Loading = (k + 1f) / (count + 1f);
                yield return null;
            }
        }

        int Any(int from, int below) { return dice.Next(from, below); }
        float Roll(float from, float to) { return from + (to - from) * (float)dice.NextDouble(); }

        /// <summary>Números de 0 a count - 1 em ordem sorteada.</summary>
        int[] Shuffle(int count)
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

        /// <summary>Lugares no grid. Na sala, o sorteio segue a ordem dos lugares dela, que é igual em todos os aparelhos.</summary>
        void PickGrid()
        {
            int[] order = new int[Racers], grid = Shuffle(Racers);
            for (int i = 0; i < Racers; i++) order[i] = i;
            if (Versus) Array.Sort(order, (a, b) => Net.Row(a).CompareTo(Net.Row(b)));
            for (int k = 0; k < Racers; k++) rows[order[k]] = grid[k];
            if (!Free || Versus) return;
            // No passeio os outros saem na hora: atrás de quem ainda está parado, batiam na traseira dele.
            for (int k = 1; k < Racers; k++) if (rows[k] == Racers - 1) { rows[k] = rows[0]; rows[0] = Racers - 1; break; }
        }

        /// <summary>Grid de dois em dois, na ordem sorteada.</summary>
        void PlaceOnGrid()
        {
            if (World.Wreck != null) World.Wreck.Heal();
            for (int i = 0; i < Cars.Length; i++)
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
                doomed[i] = limp[i] = 0f;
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
            rows[0] = 0;
            Racers = 1;
            // No menu só aparece o carro do jogador: nada tampa a câmera e o aparelho descansa.
            for (int i = 0; i < Cars.Length; i++) Cars[i].gameObject.SetActive(i == 0);
            State = RaceState.Menu;
            ShowCar(Profile.Car);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            CameraRig.Orbit = true;
            Cut();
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
            Free = free || Map.Explore;
            ReadRecords();
            Shown = Profile.Car;
            Dress(0, Shown, Profile.Look(Shown), Profile.Parts(Shown));
            contact = Versus ? Net.Contact : Profile.Contact;
            ghost = 0f;
            Physics.IgnoreLayerCollision(PlayerLayer, RivalLayer, !contact);
            int people = Versus ? Net.People : 1, rivals = Mathf.Min(Versus ? Net.Bots : Profile.Rivals, MaxCars - people), middle = Shown;
            Racers = people + rivals;
            for (int i = Cars.Length; i < Racers; i++) { Fleet(i + 1); yield return null; }
            dice = Versus ? new System.Random(Net.Seed) : new System.Random();
            if (Versus)
            {
                // Carros da sala, cada um com o visual do seu dono.
                middle = Net.Middle;
                for (int i = 1; i < people; i++) { Dress(i, Net.Car(i), Net.Look(i), null); yield return null; }
            }
            IEnumerator pick = PickRivals(people, rivals, middle, Versus ? 0.35f : Profile.Parts(Shown).Stage, Versus ? Net.Level : (int)Profile.Level);
            while (Work(pick)) yield return null;
            PickGrid();
            if (Free && !Versus && World.Traffic != null) foreach (int made in World.Traffic.Prepare()) yield return null;
            // Só depois de vestidos: um carro ligado sem ficha não tem física.
            for (int i = 0; i < Cars.Length; i++)
            {
                Cars[i].gameObject.SetActive(i < Racers && (!Versus || Net.Present(i)));
                drivers[i] = i < Racers && IsBot(i) ? new AiDriver(World.Track, Free && World.Traffic != null ? Traffic.OnRight(natures[i]) : natures[i]) : null;
            }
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
                    if (k < 2) for (int i = 0; i < Cars.Length; i++) if (Running(i)) effects[i].Warm();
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
            Cut();
            Quality.StartRace();
            if (Versus) Net.Loaded();
        }

        /// <summary>Corrida ou passeio da sala: carrega o mapa dela, mesmo que o jogador não o tenha comprado.</summary>
        public void StartOnline() { LoadMap(Net.Map, true, Net.FreeRoam); }

        /// <summary>Todos os aparelhos carregaram.</summary>
        public void Release() { Waiting = false; }

        public void RemoteLeft(int i, string who, bool finished)
        {
            if (i >= Cars.Length) return;
            Cars[i].gameObject.SetActive(false);
            if (!finished) Say(who + " SAIU");
            if (ResultsChanged != null) ResultsChanged();
        }

        /// <summary>Voltou a responder depois de um tempo sem sinal.</summary>
        public void RemoteBack(int i, string who)
        {
            if (i >= Cars.Length || State == RaceState.Loading || State == RaceState.Menu) return;
            Cars[i].gameObject.SetActive(true);
            Cars[i].Engaged = Phase != RaceState.Countdown;
            effects[i].OnPlaced();
            Say(who + " VOLTOU");
            if (ResultsChanged != null) ResultsChanged();
        }

        public void RemoteFinished()
        {
            // A chegada pode ter sido quase junta: o tempo de cada um decide.
            if (State == RaceState.Finished) Position = OnlinePlace();
            if (ResultsChanged != null) ResultsChanged();
        }

        /// <summary>Metros percorridos: os outros jogadores contam a própria corrida; os do computador são contados aqui.</summary>
        float Gone(int i) { return Versus && i > 0 && !Net.IsBot(i) ? Net.Total(i) : Progress[i].Total; }

        /// <summary>Tempo de chegada, ou 0 enquanto ainda corre.</summary>
        public float FinishOf(int i) { return Versus && i > 0 ? Net.FinishTime(i) : Progress[i].Finished ? Progress[i].FinishTime : 0f; }

        /// <summary>Ordem da corrida agora: quem chegou, pelo tempo; depois os outros, pela distância. Quem saiu fica no fim.</summary>
        public int[] Standing()
        {
            int[] order = new int[Racers];
            float[] key = new float[Racers];
            for (int i = 0; i < Racers; i++)
            {
                float t = FinishOf(i);
                order[i] = i;
                key[i] = t > 0f ? t : Running(i) ? 1e6f - Gone(i) : 1e8f;
            }
            Array.Sort(key, order);
            return order;
        }

        int OnlinePlace()
        {
            int place = 1;
            float mine = Progress[0].Finished ? Progress[0].FinishTime : 0f;
            for (int i = 1; i < Racers; i++)
            {
                if (!Net.Present(i)) continue;
                float other = Net.FinishTime(i);
                bool ahead = mine > 0f ? other > 0f && other < mine : other > 0f || Gone(i) > Progress[0].Total;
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

        const string ClockKey = "rally.hora";
        public static readonly string[] ClockNames = { "AUTOMÁTICO", "MANHÃ", "DIA", "ENTARDECER", "NOITE", "CICLO" };
        public Weather Weather { get; private set; }
        public void StepClock(int way)
        {
            Atmosphere.Clock = (Atmosphere.Clock + way + ClockNames.Length) % ClockNames.Length;
            PlayerPrefs.SetInt(ClockKey, Atmosphere.Clock);
        }

        string region = "";
        float regionTime;

        /// <summary>Mundo aberto: diz o nome da região quando o jogador entra nela.</summary>
        void NameRegion()
        {
            if (State != RaceState.Racing) return;
            Vector3 p = Player.transform.position;
            string now = World.Track.CityDistance(p.x, p.z) < 0f ? "CIDADE" : RallyCar.Props.PlaceOf(World.Tiles.SheetAt(p.x, p.z));
            // Na fronteira espera um pouco, para não ficar trocando.
            regionTime = now == region ? 0f : regionTime + Time.deltaTime;
            if (regionTime < 1.2f) return;
            region = now;
            regionTime = 0f;
            Say(now);
        }

        /// <summary>Hora do dia, neve caindo e o checkpoint aceso.</summary>
        void LateUpdate()
        {
            if (State == RaceState.Loading || World.Track == null) return;
            Vector3 eye = World.Eye.transform.position;
            Weather.Follow(Map, Map.Explore ? World.Tiles.SheetAt(eye.x, eye.z).Snowfall : Map.Snowfall, Time.unscaledDeltaTime);
            Atmosphere.Follow(World.Track.Biomes, eye, World.Track.CityLevel);
            // Chão molhado segura menos. Na sala online vale o piso seco para todos: cada um escolhe o clima que vê.
            TrackLayout.Rain = Versus ? 0f : Mathf.Max(0f, Weather.Wet - Map.Wet);
            if (Map.Explore) NameRegion();
            // Modo Extremo: foco de retrato com a câmera girando em volta do carro; na corrida, tudo nítido.
            Quality.Lens(CameraRig.Orbit ? Vector3.Distance(eye, Player.transform.position + Vector3.up * 0.7f) - 0.9f : 0f);
            World.MarkGate(Free || State == RaceState.Menu ? -1 : PlayerProgress.NextCheckpoint, Time.time);
        }

        void Say(string text) { if (Message != null && text.Length > 0) Message(text); }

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
            if (PlayerInput.Pause && (Escape == null || !Escape())) SetPaused(State != RaceState.Paused);
            CameraRig.Front = PlayerInput.Front && State != RaceState.Paused;
            if (State == RaceState.Paused) return;
            if (PlayerInput.Look.sqrMagnitude > 0.03f) { TouchPad.Look += PlayerInput.Look * (190f * Time.unscaledDeltaTime); TouchPad.Parked = false; }

            if (PlayerInput.NextCamera && State != RaceState.Finished) {
                CameraRig.Next();
                PlayerPrefs.SetInt(ViewKey, (int)CameraRig.View);
            }
            if (PlayerInput.ToggleGearbox) ToggleGearbox();
            if (PlayerInput.ToggleLine && !Free) StepLine(1);
            if (PlayerInput.Map) OpenMap();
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
            if (World.Wreck != null) World.Wreck.Step(Cars, Free, dt);
            if (World.Traffic != null) World.Traffic.Step(Cars, Free && !Versus && phase == RaceState.Racing, dt);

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
            if (Versus)
            {
                // O relógio da corrida não para para quem trocou de aba.
                float asleep = Net.Step();
                if (asleep > 0f && phase == RaceState.Racing) for (int i = 0; i < Racers; i++) Progress[i].Wait(asleep);
            }
            for (int i = 1; i < Racers; i++)
            {
                if (!Running(i)) continue;
                Cars[i].Puppet = Versus && Net.Steered(i);
                if (Cars[i].Puppet) Net.Guide(i, Cars[i], dt); else Drive(i, dt);
            }
            if (Versus) Net.Send(Cars, Progress);
            if (phase == RaceState.Countdown) return;
            Drafts(dt);
            Stab(dt);
            Weather.Rush = CameraRig.View == CameraView.Interior ? 0f : Player.Draft;
            for (int i = 0; i < Racers; i++) if (doomed[i] > 0f && (doomed[i] -= dt) <= 0f && Running(i)) SendBack(i);

            for (int i = 0; i < Racers; i++)
            {
                // Cada aparelho conta a própria corrida e a dos carros do computador.
                if (!Running(i) || Versus && i > 0 && !Net.IsBot(i)) continue;
                RaceProgress p = Progress[i];
                int lap = p.Lap, checkpoint = p.NextCheckpoint;
                float forward = Vector3.Dot(Cars[i].Body.linearVelocity, World.Track.At(Cars[i].RoadDistance).Forward);
                bool passed = p.Step(dt, Cars[i].RoadDistance, Cars[i].RoadLateral, forward);
                if (passed && i == 0) PlayerPassed(p, lap, checkpoint);
                else if (passed && p.Finished && State == RaceState.Finished && ResultsChanged != null && !Versus) ResultsChanged();
            }
            if (!Free) UpdatePosition();
            if (Phase == RaceState.Racing) CountDrift(dt);
            if (Phase == RaceState.Racing) WatchPlayer(dt);
        }

        float stabbed;

        /// <summary>Espinhos das rodas: quem anda colado do lado, com a roda perto da dele, fura o pneu. Cada aparelho decide pelos carros que dirige.</summary>
        void Stab(float dt)
        {
            stabbed -= dt;
            if (!contact || ghost > 0f || stabbed > 0f) return;
            for (int a = 0; a < Racers; a++)
            {
                if (!Running(a) || Cars[a].Wrecked || Cars[a].Spec.Spikes == 0 || Cars[a].Body.linearVelocity.sqrMagnitude < 9f) continue;
                CarController armed = Cars[a];
                Quaternion back = Quaternion.Inverse(armed.Body.rotation);
                float tip = armed.Spec.HalfTrack + armed.Spec.TyreWidth * 0.5f + CarBuild.Reach(armed.Spec.Spikes) + 0.05f;
                for (int b = 0; b < Racers; b++)
                {
                    if (b == a || !Running(b) || Cars[b].Puppet || Cars[b].Grace > 0f || (Cars[b].Body.position - armed.Body.position).sqrMagnitude > 36f) continue;
                    CarController other = Cars[b];
                    Vector3 offset = other.Body.position - armed.Body.position;
                    for (int j = 0; j < 4; j++)
                    {
                        Vector3 p = back * (offset + other.Body.rotation * new Vector3((j % 2 == 0 ? -1f : 1f) * other.Spec.HalfTrack, other.Spec.WheelRadius, j < 2 ? other.Spec.FrontAxle : other.Spec.RearAxle));
                        float side = Mathf.Abs(p.x);
                        if (side < armed.Spec.HalfTrack || side - other.Spec.TyreWidth * 0.5f > tip || Mathf.Abs(p.y - armed.Spec.WheelRadius) > 0.4f) continue;
                        float near = Mathf.Min(Mathf.Abs(p.z - armed.Spec.FrontAxle), Mathf.Abs(p.z - armed.Spec.RearAxle));
                        int mine = (p.z > 0f ? 0 : 2) + (p.x > 0f ? 1 : 0);
                        if (near > other.Spec.WheelRadius + 0.10f || armed.Tyres[mine] == CarController.Tyre.Lost || !other.Pierce(j)) continue;
                        stabbed = 1.2f;
                        if (a == 0) Say("FUROU O PNEU DE " + NameOf(b)); else if (b == 0) Say(NameOf(a) + " FUROU O SEU PNEU");
                        return;
                    }
                }
            }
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
            NeedsHelp = Player.Broken || overturned > 0.4f || stuck > 1.8f || lost > 1.5f || WrongWay;
            // Quebrado, quem decide a hora de restaurar é o jogador.
            if ((overturned > 1.5f || stuck > 4f) && !Player.Broken || Sunk(0)) Respawn(0);
            if (ghost <= 0f) return;
            ghost -= dt;
            // Só volta a bater quando não há ninguém encostado.
            if (ghost > 0f) return;
            for (int i = 1; i < Cars.Length; i++)
                if (Running(i) && (Cars[i].Body.position - Player.Body.position).sqrMagnitude < 30f) { ghost = 0.2f; return; }
            Physics.IgnoreLayerCollision(PlayerLayer, RivalLayer, !contact);
        }

        // ------------------------------------------------------------ carro quebrado
        /// <summary>Segundos até um carro explodido de propósito voltar, e há quanto tempo um adversário anda quebrado.</summary>
        readonly float[] doomed = new float[MaxCars], limp = new float[MaxCars];

        /// <summary>Carro de outro aparelho que voltou inteiro.</summary>
        public void Repaired(int i) { effects[i].OnPlaced(); }

        /// <summary>A explosão empurra e estraga quem está perto.</summary>
        void Blast(int i)
        {
            if (i == 0 && doomed[0] <= 0f) Say("CARRO DESTRUÍDO");
            const float range = 9f;
            for (int k = 0; k < Cars.Length; k++)
            {
                if (k == i || !Running(k) || Cars[k].Puppet || !contact && (k == 0 || i == 0)) continue;
                Vector3 d = Cars[k].Body.position - Cars[i].Body.position;
                float far = d.magnitude;
                if (far > range || far < 0.1f) continue;
                Cars[k].Shove((d / far + Vector3.up * 0.5f).normalized * ((range - far) * 1.1f));
            }
        }

        /// <summary>Explode o carro de um adversário (0 = todos) e manda para o penúltimo checkpoint dele.</summary>
        public void Blow(int target)
        {
            for (int k = 1; k < Racers; k++)
                if (Running(k) && (target == 0 || target == k)) { if (Versus) Net.AskBoom(k); else Doom(k); }
            Say(target == 0 ? "TODOS EXPLODIRAM" : NameOf(target) + " EXPLODIU");
        }

        public void Doom(int i)
        {
            if (i >= Cars.Length || !Running(i) || Phase != RaceState.Racing && Phase != RaceState.Finished || Progress[i].Finished) return;
            doomed[i] = 2.4f;
            Cars[i].Explode();
            if (i == 0) Say("EXPLODIRAM O SEU CARRO");
        }

        /// <summary>Do penúltimo checkpoint em diante é preciso passar tudo de novo.</summary>
        void SendBack(int i)
        {
            float d;
            if (!Free) d = Progress[i].Rewind();
            else
            {
                float[] gates = World.Track.Checkpoints;
                int last = 0;
                while (last < gates.Length - 1 && gates[last] <= Cars[i].RoadDistance) last++;
                d = last >= 2 ? gates[last - 2] : 0f;
            }
            Put(i, d);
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
            // Quebrado: sai da frente devagar e volta consertado.
            limp[i] = c.Broken ? limp[i] + dt : 0f;
            if (c.Broken && doomed[i] <= 0f && i > 0 && limp[i] > (c.Limp <= 0f ? 4f : 7f))
            {
                float back = c.Wrecked ? Progress[i].LastGate : Progress[i].RespawnDistance();
                if (Clear(i, back)) { Put(i, back); return; }
            }
            if (c.Wrecked) { c.Input = new DriveInput(); return; }
            // Carro mais próximo à frente, para desviar.
            float gap = 99f, side = 0f, length = World.Track.Length;
            int next = -1;
            for (int k = 0; k < Racers; k++)
            {
                if (k == i || !Running(k)) continue;
                float d = Mathf.Repeat(Cars[k].RoadDistance - c.RoadDistance, length);
                if (d > 0.5f && d < gap && Mathf.Abs(Cars[k].RoadLateral) < 9f) { gap = d; side = Cars[k].RoadLateral; next = k; }
            }
            float room = gap, line = side;
            if (World.Traffic != null) World.Traffic.Ahead(c, ref gap, ref side);
            // Ritmo levemente ajustado pela distância ao jogador, para a disputa não acabar cedo.
            float lead = i == 0 || Versus ? 0f : Progress[i].Total - Progress[0].Total;
            float pace = Map.Explore ? 0.55f : Free ? 1f : Mathf.Clamp(1f - lead * LevelBand[(int)Profile.Level], 0.90f, 1.05f);
            c.Input = drivers[i].Step(dt, c.Body.position, c.Body.rotation * Vector3.forward, c.Body.linearVelocity, c.RoadDistance, c.RoadLateral, gap, side, pace, c.Spec.Grip);
            // Vai bater na traseira de quem está parado ou freando na mesma linha: freia, em vez de destruir o carro dele na largada.
            if (next >= 0 && Mathf.Abs(line - c.RoadLateral) < 2.1f)
            {
                float closing = c.ForwardSpeed - Cars[next].ForwardSpeed;
                if (closing > 2.5f && room < 5.5f + closing * closing / 14f) { DriveInput d = c.Input; d.Throttle = 0f; d.Brake = 1f; c.Input = d; }
            }
            if ((drivers[i].WantsRespawn || Sunk(i)) && Clear(i, Progress[i].RespawnDistance())) Respawn(i);
        }

        /// <summary>
        /// Vácuo: atrás de outro carro rápido, na mesma linha, o ar já vem aberto. Cresce em um segundo e dura um pouco
        /// depois de sair de trás, que é a hora de ultrapassar. Vale igual para todos.
        /// </summary>
        void Drafts(float dt)
        {
            for (int i = 0; i < Racers; i++)
            {
                CarController c = Cars[i];
                if (!Running(i) || c.Puppet) { c.Draft = 0f; continue; }
                float best = 0f, speed = c.ForwardSpeed;
                if (speed > 14f && c.GroundedWheels > 0)
                {
                    Vector3 way = c.Body.rotation * Vector3.forward;
                    for (int k = 0; k < Racers; k++)
                    {
                        if (k == i || !Running(k) || Cars[k].ForwardSpeed < 14f) continue;
                        Vector3 to = Cars[k].Body.position - c.Body.position;
                        float ahead = Vector3.Dot(to, way);
                        if (ahead < 3f || ahead > 32f || Vector3.Dot(Cars[k].Body.rotation * Vector3.forward, way) < 0.85f) continue;
                        float aside = (to - way * ahead).magnitude, width = 1.7f + ahead * 0.05f;
                        best = Mathf.Max(best, Mathf.Clamp01((32f - ahead) / 20f) * Mathf.Clamp01((width - aside) / (width * 0.5f)));
                    }
                }
                c.Draft = Mathf.MoveTowards(c.Draft, best, dt * (best > c.Draft ? 1f : 0.7f));
            }
        }

        /// <summary>Caiu no mar ou no lago.</summary>
        bool Sunk(int i)
        {
            Vector3 p = Cars[i].Body.position;
            return p.y < World.Track.WaterLevel(p.x, p.z) - 0.35f;
        }

        /// <summary>Não recoloca um carro em cima de outro.</summary>
        bool Clear(int i, float distance)
        {
            for (int k = 0; k < Racers; k++)
                if (k != i && Running(k) && Mathf.Abs(Mathf.DeltaAngle(Cars[k].RoadDistance / World.Track.Length * 360f, distance / World.Track.Length * 360f)) / 360f * World.Track.Length < 7f) return false;
            return true;
        }

        void Respawn(int i)
        {
            if (i == 0 && respawnCooldown > 0f) return;
            if (i == 0 && Free) { RespawnFree(); return; }
            // Quebrado ou explodido, volta do último checkpoint; só fora da pista, volta do ponto mais perto.
            Put(i, i == 0 && Player.Broken ? Progress[i].LastGate : Progress[i].RespawnDistance());
        }

        /// <summary>Coloca o carro consertado na pista, sem cair em cima de outro.</summary>
        void Put(int i, float d)
        {
            doomed[i] = limp[i] = 0f;
            for (int tries = 0; tries < MaxCars && !Clear(i, d); tries++) d -= 8f;
            World.Require(World.Track.At(d).Position, 22f);
            Cars[i].Place(d, i == 0 ? 0f : natures[i].Lane);
            effects[i].OnPlaced();
            if (drivers[i] != null) drivers[i].Reset();
            if (i == 0) Settle();
        }

        /// <summary>No passeio livre volta para a estrada mais próxima, seja o circuito ou uma estrada do campo.</summary>
        void RespawnFree()
        {
            Ride(Player.Body.position);
        }

        /// <summary>Lugar escolhido no mapa: o carro aparece na estrada mais próxima dele.</summary>
        public void Teleport(float x, float z)
        {
            if (!Free || State == RaceState.Loading || State == RaceState.Menu) return;
            SetPaused(false);
            Ride(new Vector3(x, 0f, z));
        }

        /// <summary>Quem mostra os menus pode usar o Esc para voltar uma tela; devolve true quando usou.</summary>
        public Func<bool> Escape;

        /// <summary>O jogador pediu o mapa grande; quem mostra é o menu.</summary>
        public bool MapWanted;

        public void OpenMap()
        {
            if (!Free || State != RaceState.Racing) return;
            MapWanted = true;
            SetPaused(true);
        }

        /// <summary>Estrada mais próxima de um ponto.</summary>
        public Vector3 NearestRoad(float x, float z)
        {
            RoadPath road;
            float at;
            Nearest(x, z, out road, out at);
            return road.At(at).Position;
        }

        void Nearest(float x, float z, out RoadPath best, out float at)
        {
            Vector3 p = new Vector3(x, 0f, z);
            best = World.Track;
            float side, height, nearest;
            best.Project(p.x, p.z, out at, out side, out height);
            nearest = Mathf.Abs(side);
            foreach (SideRoad road in World.Track.Extra)
            {
                float d, l, h;
                if (!road.Near(p.x, p.z, nearest)) continue;
                road.Project(p.x, p.z, out d, out l, out h);
                if (Mathf.Abs(l) < nearest) { nearest = Mathf.Abs(l); best = road; at = d; }
            }
        }

        void Ride(Vector3 p)
        {
            RoadPath best;
            float at;
            Nearest(p.x, p.z, out best, out at);
            doomed[0] = 0f;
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
            Cut();
        }

        /// <summary>
        /// Corte da câmera para o carro. Ela sai de longe (do aquecimento, do mapa, do último checkpoint): é preciso levá-la
        /// antes, senão o cenário é revisto do lugar antigo e a pista debaixo do carro demora a aparecer.
        /// </summary>
        void Cut()
        {
            World.Eye.transform.position = Player.transform.position + Vector3.up * 2f;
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
                Profile.Later(); // mesmo que a corrida não termine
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
            Earned = Profile.Reward(Position, Map, Versus ? Net.Bots > 0 ? (Difficulty)Net.Level : Difficulty.Medium : Profile.Level, NewRecord, Laps, Versus ? Mathf.Max(3, Racers - 1) : Racers - 1);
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
            for (int i = 1; i < Racers; i++)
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
