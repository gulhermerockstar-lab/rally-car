using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// O som do lugar e o que se ouve dos outros. Lê o mapa em volta da câmera (cidade, mata, mar, campo aberto), a hora e o
    /// clima, e mistura só as camadas que combinam. Também escolhe quais adversários têm som e abafa tudo dentro do carro.
    /// </summary>
    public partial class SoundScape : MonoBehaviour
    {
        RaceManager race;
        Transform eye;
        AudioClip city, leaves, sea, breeze, crickets, roof, horn;
        readonly AudioClip[] birds = new AudioClip[4];
        SoundLoop cityBed, leavesBed, windBed, nightBed, roofBed, seaLoop;
        Transform shore, perch;
        AudioSource call;
        readonly CarAudio[] sounds = new CarAudio[RaceManager.MaxCars];
        readonly float[] away = new float[RaceManager.MaxCars];
        float look, warm, falling, nextBird = 3f, nextHorn = 20f;
        // Quanto de cada paisagem há em volta da câmera, de 0 a 1.
        float town, wood, open, coast = 9999f, chill;
        Theme theme;

        public void Setup(RaceManager manager)
        {
            race = manager;
            eye = race.World.Eye.transform;
            cityBed = new SoundLoop(gameObject, false);
            leavesBed = new SoundLoop(gameObject, false);
            windBed = new SoundLoop(gameObject, false);
            nightBed = new SoundLoop(gameObject, false);
            roofBed = new SoundLoop(gameObject, false);
            // O mar tem lugar: fica na linha da água mais perto.
            shore = new GameObject("Som do mar").transform;
            seaLoop = new SoundLoop(shore.gameObject, true, 30f, 420f);
            perch = new GameObject("Som de bicho").transform;
            call = perch.gameObject.AddComponent<AudioSource>();
            call.playOnAwake = false;
            call.spatialBlend = 1f;
            call.minDistance = 14f;
            call.maxDistance = 220f;
            call.dopplerLevel = 0f;
        }

        void OnDestroy()
        {
            if (shore != null) Destroy(shore.gameObject);
            if (perch != null) Destroy(perch.gameObject);
            Immersion.Muffle(0f);
        }

        void LateUpdate()
        {
            if (race == null || race.Cars == null || race.Cars.Length == 0) return;
            float dt = Time.deltaTime;
            bool inside = race.CameraRig.View == CameraView.Interior && !race.CameraRig.Orbit && race.State != RaceState.Menu;
            Ear.Follow(eye.position, dt, inside ? 1f : 0f);
            // Em degraus: a página só é chamada quando o filtro muda de verdade.
            Immersion.Muffle(Mathf.Round(Ear.Inside * 20f) / 20f);
            if (race.State == RaceState.Loading || race.World.Track == null || race.World.Tiles == null) return;

            if ((look -= dt) <= 0f) { look = 0.4f; Survey(); Rank(); }
            // Com o menu aberto há folga: os sons que faltam são calculados um a um.
            if (race.State == RaceState.Menu && (warm -= Time.unscaledDeltaTime) <= 0f) { warm = 0.12f; Warm(); }
            Beds(dt);
            Calls(dt);
            FollowTraffic(dt);
        }

        // ------------------------------------------------------------ o lugar
        void Survey()
        {
            TrackLayout track = race.World.Track;
            Vector3 p = eye.position;
            MapInfo sheet = race.World.Tiles.SheetAt(p.x, p.z);
            theme = sheet.Theme;
            town = 1f - Mathf.Clamp01((track.CityDistance(p.x, p.z) + 20f) / 200f);
            bool leafy = sheet.Trees != TreeKind.Cactus && sheet.Trees != TreeKind.Dry;
            wood = Mathf.Clamp01(sheet.TreeDensity * (leafy ? 0.9f : 0.3f)) * (1f - 0.85f * town);
            open = (theme == Theme.Snow || theme == Theme.Canyon ? 0.9f : theme == Theme.Mountain || theme == Theme.Dry ? 0.7f : 0.3f) * (1f - 0.8f * town);
            chill = theme == Theme.Snow ? 1f : 0f;
            coast = track.Coast(p.x, p.z);
            if (coast < 9000f) shore.position = new Vector3(p.x - Mathf.Max(coast, 0f) - 6f, track.SeaLevel, p.z);
        }

        void Beds(float dt)
        {
            Weather.Kind sky = race.Weather.Now;
            float night = race.Atmosphere.Night, rain = sky == Weather.Kind.Storm ? 1f : sky == Weather.Kind.Rain ? 0.65f : 0f, blow = sky == Weather.Kind.Storm ? 1f : sky == Weather.Kind.Snow ? 0.6f : 0f;
            falling = Mathf.MoveTowards(falling, rain, dt * 0.35f);
            // Correndo, o motor e o vento cobrem o resto.
            float level = ControlSettings.Ambient * (1f - 0.55f * Mathf.Clamp01(race.Player.SpeedKmh / 160f)) * (1f - 0.45f * Ear.Inside) * SoundMix.Under(Ear.Duck, 0.7f) * (race.State == RaceState.Menu ? 0.8f : 1f);
            Bed(cityBed, ref city, town * (1f - 0.35f * night) * 0.62f * level, 0, dt);
            Bed(leavesBed, ref leaves, wood * (0.30f + 0.5f * blow) * level, 1, dt);
            Bed(windBed, ref breeze, Mathf.Clamp01(open + blow * 0.5f) * 0.50f * level, 2, dt);
            Bed(nightBed, ref crickets, night * night * (1f - town * 0.9f) * (1f - chill) * (1f - falling) * 0.34f * level, 3, dt);
            Bed(seaLoop, ref sea, coast < 420f ? 0.95f * level : 0f, 4, dt);
            // Gotas no teto: de fora mal se percebe; dentro do carro é o som da chuva.
            Bed(roofBed, ref roof, falling * (0.05f + 0.62f * Ear.Inside) * ControlSettings.Ambient, 5, dt);
        }

        static void Bed(SoundLoop loop, ref AudioClip clip, float volume, int kind, float dt)
        {
            if (clip == null)
            {
                if (volume < 0.01f) return;
                clip = Make(kind);
            }
            loop.Set(clip, volume, 1f, dt, 1.6f);
        }

        static AudioClip Make(int kind)
        {
            switch (kind)
            {
                case 0: return CarAudio.Bank.Clip("Cidade", NatureSounds.City());
                case 1: return CarAudio.Bank.Clip("Folhas", NatureSounds.Leaves());
                case 2: return CarAudio.Bank.Clip("Campo aberto", NatureSounds.Breeze());
                case 3: return CarAudio.Bank.Clip("Grilos", NatureSounds.Crickets());
                case 4: return CarAudio.Bank.Clip("Mar", NatureSounds.Sea());
                default: return CarAudio.Bank.Clip("Chuva no teto", RoadSounds.Roof());
            }
        }

        int warmed;

        void Warm()
        {
            int k = warmed++;
            if (k < birds.Length) { if (birds[k] == null) birds[k] = CarAudio.Bank.Clip("Bicho", NatureSounds.Bird(k)); return; }
            if (k == birds.Length) { if (horn == null) horn = CarAudio.Bank.Clip("Buzina", NatureSounds.Horn()); return; }
            switch (k - birds.Length - 1)
            {
                case 0: if (city == null) city = Make(0); return;
                case 1: if (leaves == null) leaves = Make(1); return;
                case 2: if (breeze == null) breeze = Make(2); return;
                case 3: if (crickets == null) crickets = Make(3); return;
                case 4: if (sea == null) sea = Make(4); return;
                case 5: if (roof == null) roof = Make(5); return;
            }
            CarAudio mine = race.Player.GetComponent<CarAudio>();
            if (mine.Sounds == null || !mine.Sounds.Warm()) warm = 1e9f;
        }

        /// <summary>Pássaros de dia, coruja à noite e buzinas na cidade, cada um em um ponto em volta do jogador.</summary>
        void Calls(float dt)
        {
            if (race.State == RaceState.Paused && Time.timeScale == 0f) return;
            float night = race.Atmosphere.Night, level = ControlSettings.Ambient;
            nextBird -= dt;
            nextHorn -= dt;
            if (call.isPlaying) return;
            if (nextBird <= 0f)
            {
                bool dark = night > 0.6f;
                nextBird = dark ? Random.Range(9f, 22f) : Random.Range(1.6f, 6.5f) / Mathf.Max(0.25f, wood);
                // Na neve e na chuva os bichos se calam.
                if (wood < 0.12f || falling > 0.2f || chill > 0f && Random.value < 0.75f) return;
                int kind = dark ? 3 : theme == Theme.Coast ? Random.value < 0.6f ? 1 : 3 : Random.Range(0, 3);
                if (birds[kind] == null) birds[kind] = CarAudio.Bank.Clip("Bicho", NatureSounds.Bird(kind));
                Around(18f, 55f, 7f);
                call.pitch = dark ? 0.40f : Random.Range(0.88f, 1.14f);
                call.PlayOneShot(birds[kind], (dark ? 0.55f : 0.42f) * level);
            }
            else if (nextHorn <= 0f)
            {
                nextHorn = Random.Range(18f, 50f);
                if (town < 0.6f || night > 0.8f && Random.value < 0.5f) return;
                if (horn == null) horn = CarAudio.Bank.Clip("Buzina", NatureSounds.Horn());
                Around(70f, 130f, 1f);
                call.pitch = Random.Range(0.85f, 1.12f);
                call.PlayOneShot(horn, 0.5f * level);
            }
        }

        void Around(float near, float far, float high)
        {
            float a = Random.value * 6.2831853f, d = Random.Range(near, far);
            perch.position = eye.position + new Vector3(Mathf.Cos(a) * d, high, Mathf.Sin(a) * d) + Ear.Velocity * 0.6f;
        }

        // ------------------------------------------------------------ os outros carros
        /// <summary>Só os mais próximos têm motor: três no celular, cinco no computador. Quem já toca tem preferência, para não ficar trocando.</summary>
        void Rank()
        {
            int most = GraphicsQuality.IsMobile ? 3 : 5, n = race.Cars.Length;
            for (int i = 1; i < n; i++)
            {
                if (sounds[i] == null) sounds[i] = race.Cars[i].GetComponent<CarAudio>();
                away[i] = race.Running(i) ? (race.Cars[i].transform.position - Ear.Position).magnitude * (sounds[i].Heard ? 0.85f : 1f) : float.MaxValue;
            }
            for (int i = 1; i < n; i++)
            {
                int ahead = 0;
                for (int k = 1; k < n; k++) if (away[k] < away[i] || away[k] == away[i] && k < i) ahead++;
                sounds[i].Heard = ahead < most && away[i] < 160f;
            }
        }

        /// <summary>Trânsito (SoundScapeTraffic.cs); sem ele, a chamada some na compilação.</summary>
        partial void FollowTraffic(float dt);
    }
}
