using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Scripting;

namespace RallyCar
{
    /// <summary>
    /// Lado do jogo no modo online. A página (online.js) cuida da conta, das salas e da conexão entre os aparelhos;
    /// aqui os carros dos outros jogadores são guiados pelos comandos e posições que chegam.
    /// Os adversários do computador são iguais em todos os aparelhos (mesma semente) e quem os dirige é um aparelho só:
    /// o do jogador de lugar mais baixo que estiver mandando o estado deles. Se ele parar, o seguinte assume de onde os carros estão.
    /// Os métodos que a página chama por SendMessage ficam no objeto "Jogo".
    /// </summary>
    public class Online : MonoBehaviour
    {
        const float SendEvery = 1f / 12f;

        /// <summary>Lugares 0 a 3 são de pessoas; do 4 em diante, do computador.</summary>
        const int FirstBot = 4;

        /// <summary>O que se sabe de outro carro.</summary>
        class Remote
        {
            public bool Present, Away, Fresh, Bot;
            public string Name;
            public int Car, Slot, Sequence, Damage = 16384;
            public CarLook Look;
            public readonly NetTrack Track = new NetTrack();
            public DriveInput Input;
            public float Total, FinishTime, Heard, Leading = -99f;
        }

        readonly Remote[] cars = new Remote[RaceManager.MaxCars]; // mesma ordem de RaceManager.Cars; 0 é o próprio jogador
        readonly StringBuilder text = new StringBuilder(800);
        RaceManager race;
        float nextSend, saveAt, lastStep, awake;
        int sequence;
        bool leading;
        bool wantSave;
        /// <summary>Gravações pedidas à página desde que o jogo abriu; ela devolve o número da que o banco confirmou.</summary>
        int asked;

        /// <summary>Verdadeiro em uma corrida entre jogadores.</summary>
        public bool Active { get; private set; }
        public bool Contact { get; private set; }
        public int Map { get; private set; }
        /// <summary>Lugar do próprio jogador na sala, de 0 a 3.</summary>
        public int Slot { get; private set; }
        /// <summary>Gamertag da conta aberta; vazio para visitante.</summary>
        public string Tag { get; private set; }
        public event System.Action AccountChanged;
        /// <summary>Passeio no mapa com os amigos: sem voltas nem chegada.</summary>
        public bool FreeRoam { get; private set; }
        /// <summary>Voltas da sala; 0 usa o número do mapa.</summary>
        public int Laps { get; private set; }
        /// <summary>Pessoas na largada, contando este jogador.</summary>
        public int People { get; private set; }
        public int Bots { get; private set; }
        /// <summary>Dificuldade dos adversários do computador, de 0 a 2.</summary>
        public int Level { get; private set; }
        /// <summary>Semente do sorteio, a mesma em todos os aparelhos.</summary>
        public int Seed { get; private set; }
        /// <summary>Carro médio das pessoas da sala: os adversários ficam perto dele.</summary>
        public int Middle { get; private set; }

        public void Setup(RaceManager manager)
        {
            race = manager;
            Tag = "";
            Profile.Changed += OnProfileChanged;
        }

        void OnDestroy() { Profile.Changed -= OnProfileChanged; }

        // ------------------------------------------------------------ consulta
        public bool Present(int i) { return i == 0 || cars[i] != null && cars[i].Present && !cars[i].Away; }
        public string Name(int i) { return i == 0 ? Tag : cars[i] == null ? "" : cars[i].Name; }
        public int Row(int i) { return i == 0 ? Slot : cars[i].Slot; }
        public bool IsBot(int i) { return i > 0 && cars[i] != null && cars[i].Bot; }
        public int Car(int i) { return cars[i].Car; }
        public CarLook Look(int i) { return cars[i].Look; }
        public float Total(int i) { return cars[i].Total; }
        /// <summary>Tempo de chegada, ou 0 enquanto ainda corre.</summary>
        public float FinishTime(int i) { return cars[i] == null ? 0f : cars[i].FinishTime; }

        // ------------------------------------------------------------ conta
        public void OpenPanel() { SendNames(); WebBridge.OpenOnline(PlayerLine()); }

        /// <summary>O painel mostra os mesmos nomes sorteados que a garagem.</summary>
        public void SendNames()
        {
            System.Text.StringBuilder s = new System.Text.StringBuilder("nomes");
            foreach (CarSpec c in CarSpec.All) s.Append(';').Append(c.Key).Append('=').Append(c.Name);
            WebBridge.NetEvent(s.ToString());
        }

        string PlayerLine() { return CarSpec.All[Profile.Car].Key + ";" + Profile.Look(Profile.Car).Save(); }

        /// <summary>Primeira linha: gamertag;admin;revisão;poder. O resto é o progresso guardado na conta.</summary>
        [Preserve]
        public void AccountIn(string data)
        {
            int cut = data.IndexOf('\n');
            string[] head = (cut < 0 ? data : data.Substring(0, cut)).Split(';');
            int revision;
            if (head.Length < 3 || !int.TryParse(head[2], out revision)) return;
            Tag = head[0];
            Profile.Infinite = head[1] == "1";
            Profile.Power = head.Length > 3 && head[3] == "1";
            if (Profile.EnterAccount(Tag, revision, cut < 0 ? "" : data.Substring(cut + 1))) { wantSave = true; saveAt = 0f; }
            Refresh();
        }

        [Preserve]
        public void AccountOut()
        {
            if (Tag.Length == 0 && !Profile.HasAccount) return; // sem internet na abertura, a conta fica só no aparelho
            Tag = "";
            Profile.Infinite = Profile.Power = false;
            wantSave = false;
            Profile.LeaveAccount();
            Refresh();
        }

        /// <summary>A página confirma que gravou no banco: revisão nova;número do pedido. Se já há um pedido mais novo, ainda falta gravar.</summary>
        [Preserve]
        public void AccountSaved(string data)
        {
            string[] p = data.Split(';');
            int r;
            if (Tag.Length > 0 && int.TryParse(p[0], out r)) Profile.MarkSaved(r, !wantSave && (p.Length < 2 || Part(p, 1) == asked));
        }

        /// <summary>
        /// Grava já o que está esperando: a página ou o aplicativo pode fechar. Chamado pelo próprio jogo ao perder o foco e pela
        /// página ao ser escondida, fechada ou ao sair da conta.
        /// </summary>
        [Preserve]
        public void SaveNow()
        {
            Profile.Flush();
            if (wantSave) Save();
        }

        void Save()
        {
            wantSave = false;
            if (Tag.Length == 0) return;
            asked++;
            WebBridge.SaveAccount(Profile.Send());
        }

        void OnApplicationFocus(bool focus) { if (!focus) SaveNow(); }
        void OnApplicationPause(bool pause) { if (pause) SaveNow(); }

        /// <summary>Volta do painel: atualiza o carro mostrado na sala.</summary>
        [Preserve]
        public void PanelClosed() { Refresh(); }

        void Refresh()
        {
            // As preferências de som vieram junto com a conta.
            ControlSettings.Forget();
            WebBridge.Music(Profile.MusicVolume * Profile.Volume);
            race.ReadRecords();
            if (race.State == RaceState.Menu) race.ShowCar(Profile.Car);
            if (AccountChanged != null) AccountChanged();
        }

        void OnProfileChanged()
        {
            if (Tag.Length == 0) return;
            WebBridge.NetEvent("carro;" + PlayerLine()); // quem está na sala vê o carro novo
            wantSave = true;
            saveAt = Time.unscaledTime + 2.5f; // junta várias mudanças em uma gravação só
        }

        void Update()
        {
            Deliver();
            if (!wantSave || Time.unscaledTime < saveAt) return;
            Save();
        }

        // ------------------------------------------------------------ avisos que chegam durante o carregamento
        struct Notice { public char Kind; public string Data; }
        readonly List<Notice> held = new List<Notice>();

        /// <summary>
        /// Atrás da tela de carregamento os carros estão sendo montados com os dados da corrida atual: trocar esses dados no
        /// meio quebrava a montagem e prendia o jogo ali. O aviso espera o mapa ficar pronto, na ordem em que chegou.
        /// </summary>
        bool Hold(char kind, string data)
        {
            if (race.State != RaceState.Loading) return false;
            if (kind == 'i' || kind == 'e')
            {
                // Largada nova ou fim da sala: o que estava guardado de uma largada que nem começou não vale mais.
                int from = held.FindIndex(n => n.Kind == 'i');
                if (from >= 0) held.RemoveRange(from, held.Count - from);
            }
            held.Add(new Notice { Kind = kind, Data = data });
            return true;
        }

        /// <summary>Há uma largada nova esperando: o que chega agora já é dela, e não da corrida que está na memória.</summary>
        bool Expecting { get { for (int i = 0; i < held.Count; i++) if (held[i].Kind == 'i') return true; return false; } }

        void Deliver()
        {
            while (held.Count > 0 && race.State != RaceState.Loading)
            {
                Notice n = held[0];
                held.RemoveAt(0);
                if (n.Kind == 'i') OnlineStart(n.Data);
                else if (n.Kind == 'v') OnlineGo();
                else if (n.Kind == 's') OnlineLeft(n.Data);
                else if (n.Kind == 'c') OnlineFinish(n.Data);
                else OnlineEnd();
            }
        }

        // ------------------------------------------------------------ corrida
        /// <summary>
        /// Primeira linha: mapa;lugar;colisão;modo;voltas;adversários;dificuldade;semente. Depois, uma linha por jogador: lugar;gamertag;carro;visual.
        /// </summary>
        [Preserve]
        public void OnlineStart(string data)
        {
            string[] lines = data.Split('\n');
            string[] head = lines[0].Split(';');
            if (head.Length < 3 || Hold('i', data)) return;
            int map = 0;
            for (int i = 0; i < MapInfo.All.Length; i++) if (MapInfo.All[i].Key == head[0]) map = i;
            Map = map;
            Slot = Mathf.Clamp(Part(head, 1), 0, 3);
            Contact = head[2] == "1";
            FreeRoam = head.Length > 3 && head[3] == "livre";
            Laps = Mathf.Clamp(Part(head, 4), 0, 10);
            Level = Mathf.Clamp(Part(head, 6), 0, 2);
            Seed = Part(head, 7);
            for (int i = 0; i < cars.Length; i++) cars[i] = null;
            int next = 1, sum = 0, known = 0;
            for (int k = 1; k < lines.Length && next <= FirstBot; k++)
            {
                string[] p = lines[k].Split(';');
                int slot;
                if (p.Length < 4 || !int.TryParse(p[0], out slot)) continue;
                int car = CarSpec.IndexOf(p[2]);
                sum += car;
                known++;
                if (slot == Slot || next == FirstBot) continue;
                cars[next++] = new Remote { Present = true, Slot = Mathf.Clamp(slot, 0, 3), Name = p[1], Car = car, Look = CarLook.Load(p[3], CarSpec.All[car]), Sequence = -1, Heard = Time.unscaledTime + 30f };
            }
            People = next;
            Middle = known > 0 ? sum / known : Profile.Car;
            Bots = Mathf.Clamp(Part(head, 5), 0, cars.Length - People);
            for (int k = 0; k < Bots; k++) cars[next++] = new Remote { Present = true, Bot = true, Slot = FirstBot + k, Name = "", Sequence = -1, Heard = -99f };
            sequence = 0;
            lastStep = Time.unscaledTime;
            awake = 9f;
            leading = false;
            Active = true;
            race.StartOnline();
        }

        static int Part(string[] p, int i)
        {
            int v;
            return i < p.Length && int.TryParse(p[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        /// <summary>Todos carregaram: começa a contagem.</summary>
        [Preserve]
        public void OnlineGo() { if (!Hold('v', "") && Active) race.Release(); }

        [Preserve]
        public void OnlineLeft(string slot)
        {
            if (Hold('s', slot)) return;
            int i = Find(slot);
            if (i > 0) Remove(i);
        }

        /// <summary>Chegada de outro carro: lugar;centésimos.</summary>
        [Preserve]
        public void OnlineFinish(string data)
        {
            if (Hold('c', data)) return;
            string[] p = data.Split(';');
            int i = Find(p[0]), t;
            if (i < 1 || p.Length < 2 || !int.TryParse(p[1], out t) || cars[i].FinishTime > 0f) return;
            cars[i].FinishTime = Mathf.Max(0.01f, t * 0.01f);
            race.RemoteFinished();
        }

        /// <summary>Um jogador com poder mandou explodir o carro deste lugar. Cada aparelho cuida dos carros que dirige.</summary>
        [Preserve]
        public void OnlineBoom(string slot)
        {
            int s, i;
            if (!Active || !int.TryParse(slot, out s)) return;
            i = s == Slot ? 0 : Find(slot);
            if (i == 0 || i > 0 && !Steered(i)) race.Doom(i);
        }

        /// <summary>Pede aos outros aparelhos que explodam o carro; o do computador dirigido aqui explode na hora.</summary>
        public void AskBoom(int i)
        {
            WebBridge.NetEvent("explodir;" + cars[i].Slot);
            if (!Steered(i)) race.Doom(i);
        }

        /// <summary>A sala fechou ou o jogador foi retirado.</summary>
        [Preserve]
        public void OnlineEnd()
        {
            if (Hold('e', "") || !Active) return;
            Active = false;
            race.ToMenu();
        }

        public void Close()
        {
            if (!Active) return;
            Active = false;
            WebBridge.NetEvent("saiu");
        }

        public void Loaded() { WebBridge.NetEvent("pronto"); }
        public void Finished(float seconds) { WebBridge.NetEvent("chegou;" + Mathf.RoundToInt(seconds * 100f)); }

        /// <summary>Chegada de um carro do computador, contada por quem o dirige.</summary>
        void BotFinished(int i, float seconds)
        {
            cars[i].FinishTime = Mathf.Max(0.01f, seconds);
            WebBridge.NetEvent("chegou;" + Mathf.RoundToInt(seconds * 100f) + ";" + cars[i].Slot);
            race.RemoteFinished();
        }

        int Find(string slot)
        {
            int s;
            if (!Active || !int.TryParse(slot, out s)) return -1;
            for (int i = 1; i < cars.Length; i++) if (cars[i] != null && cars[i].Present && cars[i].Slot == s) return i;
            return -1;
        }

        void Remove(int i)
        {
            cars[i].Present = false;
            race.RemoteLeft(i, cars[i].Name, cars[i].FinishTime > 0f);
        }

        // ------------------------------------------------------------ quem dirige os carros do computador
        /// <summary>Chamado a cada passo da física, antes de mover os carros. Devolve quantos segundos este aparelho passou parado.</summary>
        public float Step()
        {
            float now = Time.unscaledTime, asleep = now - lastStep;
            lastStep = now;
            awake += asleep;
            if (asleep > 1.5f)
            {
                // A aba ficou parada: recomeça a contar o silêncio de cada um e, antes de voltar a dirigir os carros do
                // computador, deixa chegar onde eles estão agora.
                awake = 0f;
                foreach (Remote r in cars) if (r != null && !r.Bot) r.Heard = Mathf.Max(r.Heard, now);
            }
            for (int i = 1; i < People; i++)
            {
                Remote r = cars[i];
                if (!r.Present || r.Away || now - r.Heard < 12f) continue;
                r.Away = true;
                race.RemoteLeft(i, r.Name, r.FinishTime > 0f);
            }
            leading = awake > 1f && Leader(Slot) < 0;
            return asleep > 1.5f ? asleep : 0f;
        }

        /// <summary>Quem, com lugar menor que "below", está mandando o estado dos carros do computador; -1 se ninguém.</summary>
        int Leader(int below)
        {
            int best = -1;
            for (int i = 1; i < People; i++)
                if (cars[i].Present && Time.unscaledTime - cars[i].Leading < 0.7f && cars[i].Slot < below) { below = cars[i].Slot; best = i; }
            return best;
        }

        /// <summary>
        /// O carro segue o que chega de outro aparelho. Um carro do computador sem notícia recente continua com o piloto daqui:
        /// assim ninguém vê os adversários pararem quando quem os dirigia sai.
        /// </summary>
        public bool Steered(int i) { return !cars[i].Bot || !leading && cars[i].Sequence >= 0 && Time.unscaledTime - cars[i].Heard < 0.7f; }

        // ------------------------------------------------------------ posições
        /// <summary>
        /// Envia o próprio carro 12 vezes por segundo, só com números inteiros. Quem dirige os carros do computador manda
        /// junto o estado deles: números|lugar:números|lugar:números.
        /// </summary>
        public void Send(CarController[] all, RaceProgress[] progress)
        {
            if (Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + SendEvery;
            text.Length = 0;
            Write(all[0], sequence++, progress[0].Total);
            for (int i = People; leading && i < People + Bots; i++)
            {
                if (progress[i].Finished && cars[i].FinishTime <= 0f) BotFinished(i, progress[i].FinishTime);
                text.Append('|').Append(cars[i].Slot).Append(':');
                Write(all[i], ++cars[i].Sequence, progress[i].Total);
            }
            WebBridge.NetState(text.ToString());
        }

        void Write(CarController c, int number, float total)
        {
            Vector3 p = c.Body.position, v = c.Body.linearVelocity, w = c.Body.angularVelocity;
            Quaternion q = c.Body.rotation;
            text.Append(number); Put(p.x, 100f); Put(p.y, 100f); Put(p.z, 100f);
            Put(q.x, 10000f); Put(q.y, 10000f); Put(q.z, 10000f); Put(q.w, 10000f);
            Put(v.x, 100f); Put(v.y, 100f); Put(v.z, 100f); Put(w.x, 100f); Put(w.y, 100f); Put(w.z, 100f);
            Put(c.Input.Steer, 100f); Put(c.Input.Throttle, 100f); Put(c.Input.Brake, 100f); Put(c.Input.Handbrake, 100f); Put(total, 10f); Put(c.Damage, 1f);
        }

        void Put(float value, float scale) { text.Append(',').Append(Mathf.RoundToInt(value * scale)); }

        readonly float[] read = new float[20];

        /// <summary>Estado que chegou: lugar:números, e os carros do computador depois de cada "|". Pacote atrasado, incompleto ou absurdo é ignorado.</summary>
        [Preserve]
        public void OnlineState(string data)
        {
            int cut = data.IndexOf(':');
            if (cut < 1 || Expecting) return;
            int i = Find(data.Substring(0, cut));
            if (i < 1 || cars[i].Bot) return;
            int at = cut + 1, end = data.IndexOf('|', at);
            if (Take(cars[i], data, at, end < 0 ? data.Length : end) && cars[i].Away)
            {
                cars[i].Away = false;
                race.RemoteBack(i, cars[i].Name);
            }
            if (end < 0) return;
            cars[i].Leading = Time.unscaledTime;
            // Só vale a palavra de quem dirige agora.
            if (leading && Slot < cars[i].Slot || Leader(99) != i) return;
            while (end >= 0)
            {
                at = end + 1;
                end = data.IndexOf('|', at);
                cut = data.IndexOf(':', at);
                if (cut < 0) return;
                int bot = Find(data.Substring(at, cut - at));
                if (bot > 0 && cars[bot].Bot && Take(cars[bot], data, cut + 1, end < 0 ? data.Length : end) && race.Progress[bot] != null) race.Progress[bot].Sync(cars[bot].Total);
            }
        }

        bool Take(Remote r, string data, int from, int to)
        {
            if (!Numbers(data, from, to) || read[0] <= r.Sequence) return false;
            Vector3 p = new Vector3(read[1], read[2], read[3]) * 0.01f, v = new Vector3(read[8], read[9], read[10]) * 0.01f;
            Quaternion q = new Quaternion(read[4], read[5], read[6], read[7]);
            float size = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (p.magnitude > 6000f || v.magnitude > 150f || size < 5000f) return false;
            r.Sequence = (int)read[0];
            r.Track.Add(r.Sequence, Time.unscaledTime, new NetTrack.State
            {
                Position = p, Velocity = v, Rotation = new Quaternion(q.x / size, q.y / size, q.z / size, q.w / size),
                Spin = Vector3.ClampMagnitude(new Vector3(read[11], read[12], read[13]) * 0.01f, 12f)
            });
            r.Input = new DriveInput { Steer = Mathf.Clamp(read[14] * 0.01f, -1f, 1f), Throttle = Mathf.Clamp01(read[15] * 0.01f), Brake = Mathf.Clamp01(read[16] * 0.01f), Handbrake = Mathf.Clamp01(read[17] * 0.01f) };
            r.Total = read[18] * 0.1f;
            r.Damage = Mathf.RoundToInt(Mathf.Clamp(read[19], 0f, 16383f));
            r.Heard = Time.unscaledTime;
            r.Fresh = true;
            return true;
        }

        /// <summary>Lê inteiros separados por vírgula sem criar textos novos.</summary>
        bool Numbers(string s, int at, int end)
        {
            int n = 0;
            long value = 0;
            bool minus = false, digit = false;
            for (int k = at; k <= end; k++)
            {
                char c = k < end ? s[k] : ',';
                if (c == ',')
                {
                    if (!digit || n >= read.Length) return false;
                    read[n++] = minus ? -value : value;
                    value = 0;
                    minus = digit = false;
                }
                else if (c == '-' && !digit) minus = true;
                else if (c >= '0' && c <= '9' && value < 100000000) { value = value * 10 + (c - '0'); digit = true; }
                else return false;
            }
            return n == read.Length;
        }

        /// <summary>
        /// Leva o carro de outro aparelho pelo caminho que ele fez, um instante atrás (NetTrack). A física local continua valendo, com os comandos
        /// recebidos: rodas, poeira, som e batida saem de graça, e a diferença é corrigida pela velocidade.
        /// </summary>
        public void Guide(int i, CarController c, float dt)
        {
            Remote r = cars[i];
            float silence = Time.unscaledTime - r.Heard;
            if (r.Sequence < 0) { c.Input = new DriveInput { Throttle = 0.3f }; return; }
            c.Input = silence > 1.5f ? new DriveInput { Brake = 1f } : r.Input;
            if (silence > 1.5f) return;
            // Estrago do carro: quem conta é o aparelho de quem dirige. Voltou inteiro? Conserta aqui também.
            if (c.Broken && (r.Damage & 511) == 0 && r.Damage / 512 > 24 || r.Damage / 512 / 31f > c.Health + 0.2f) race.Repaired(i);
            c.Damage = r.Damage;
            NetTrack.State to = r.Track.Lead(Time.unscaledTime, dt, 0.15f);
            // Sem notícia há pouco: o carro segue sozinho, sem acelerar, até chegar outra.
            if (r.Track.Lost) { c.Input = new DriveInput { Steer = r.Input.Steer }; return; }
            Vector3 error = to.Position - c.Body.position;
            if (r.Fresh && error.sqrMagnitude > 64f)
            {
                // Longe demais: recolocou na pista ou a conexão travou.
                c.Body.position = to.Position;
                c.Body.rotation = to.Rotation;
                c.transform.SetPositionAndRotation(to.Position, to.Rotation);
                c.Body.linearVelocity = to.Velocity;
                c.Body.angularVelocity = to.Spin;
                r.Fresh = false;
                return;
            }
            r.Fresh = false;
            // O caminho já é liso: dá para seguir de perto sem tremer.
            float k = 1f - Mathf.Exp(-15f * dt);
            Vector3 want = to.Velocity + error * 6f;
            Vector3 now = c.Body.linearVelocity;
            // Na vertical a suspensão manda; só diferença grande é corrigida.
            if (Mathf.Abs(error.y) < 0.35f) want.y = now.y;
            c.Body.linearVelocity = Vector3.Lerp(now, want, k);
            Quaternion turn = to.Rotation * Quaternion.Inverse(c.Body.rotation);
            float sign = turn.w < 0f ? -1f : 1f;
            Vector3 twist = new Vector3(turn.x, turn.y, turn.z) * (2f * sign);
            c.Body.angularVelocity = Vector3.Lerp(c.Body.angularVelocity, to.Spin + twist * 6f, k);
        }
    }
}
