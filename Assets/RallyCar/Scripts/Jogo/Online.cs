using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Scripting;

namespace RallyCar
{
    /// <summary>
    /// Lado do jogo no modo online. A página (online.js) cuida da conta, das salas e da conexão entre os aparelhos;
    /// aqui os carros dos outros jogadores são guiados pelos comandos e posições que chegam.
    /// Os métodos que a página chama por SendMessage ficam no objeto "Jogo".
    /// </summary>
    public class Online : MonoBehaviour
    {
        const float SendEvery = 1f / 12f;

        /// <summary>O que se sabe de outro jogador.</summary>
        class Remote
        {
            public bool Present, Fresh;
            public string Name;
            public int Car, Slot, Sequence;
            public CarLook Look;
            public Vector3 Position, Velocity, Spin;
            public Quaternion Rotation;
            public DriveInput Input;
            public float Total, FinishTime, Heard;
        }

        readonly Remote[] cars = new Remote[4]; // mesma ordem de RaceManager.Cars; 0 é o próprio jogador
        readonly StringBuilder text = new StringBuilder(200);
        RaceManager race;
        float nextSend, saveAt;
        int sequence;
        bool wantSave;

        /// <summary>Verdadeiro em uma corrida entre jogadores.</summary>
        public bool Active { get; private set; }
        public bool Contact { get; private set; }
        public int Map { get; private set; }
        /// <summary>Lugar do próprio jogador na sala, de 0 a 3.</summary>
        public int Slot { get; private set; }
        /// <summary>Gamertag da conta aberta; vazio para visitante.</summary>
        public string Tag { get; private set; }
        public event System.Action AccountChanged;

        public void Setup(RaceManager manager)
        {
            race = manager;
            Tag = "";
            Profile.Changed += OnProfileChanged;
        }

        void OnDestroy() { Profile.Changed -= OnProfileChanged; }

        // ------------------------------------------------------------ consulta
        public bool Present(int i) { return i == 0 || cars[i] != null && cars[i].Present; }
        public string Name(int i) { return i == 0 ? Tag : cars[i] == null ? "" : cars[i].Name; }
        public int Row(int i) { return i == 0 ? Slot : cars[i].Slot; }
        public int Car(int i) { return cars[i].Car; }
        public CarLook Look(int i) { return cars[i].Look; }
        public float Total(int i) { return cars[i].Total; }
        /// <summary>Tempo de chegada, ou 0 enquanto ainda corre.</summary>
        public float FinishTime(int i) { return cars[i] == null ? 0f : cars[i].FinishTime; }

        // ------------------------------------------------------------ conta
        public void OpenPanel() { WebBridge.OpenOnline(PlayerLine()); }

        string PlayerLine() { return CarSpec.All[Profile.Car].Key + ";" + Profile.Look(Profile.Car).Save(); }

        /// <summary>Primeira linha: gamertag;admin;revisão. O resto é o progresso guardado na conta.</summary>
        [Preserve]
        public void AccountIn(string data)
        {
            int cut = data.IndexOf('\n');
            string[] head = (cut < 0 ? data : data.Substring(0, cut)).Split(';');
            int revision;
            if (head.Length < 3 || !int.TryParse(head[2], out revision)) return;
            Tag = head[0];
            Profile.Infinite = head[1] == "1";
            if (Profile.EnterAccount(Tag, revision, cut < 0 ? "" : data.Substring(cut + 1))) { wantSave = true; saveAt = 0f; }
            Refresh();
        }

        [Preserve]
        public void AccountOut()
        {
            if (Tag.Length == 0 && !Profile.HasAccount) return; // sem internet na abertura, a conta fica só no aparelho
            Tag = "";
            Profile.Infinite = false;
            wantSave = false;
            Profile.LeaveAccount();
            Refresh();
        }

        /// <summary>A página confirma que gravou no banco e informa a revisão nova.</summary>
        [Preserve]
        public void AccountSaved(string revision)
        {
            int r;
            if (Tag.Length > 0 && int.TryParse(revision, out r)) Profile.MarkSaved(r, !wantSave);
        }

        /// <summary>Volta do painel: atualiza o carro mostrado na sala.</summary>
        [Preserve]
        public void PanelClosed() { Refresh(); }

        void Refresh()
        {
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
            if (!wantSave || Time.unscaledTime < saveAt) return;
            wantSave = false;
            WebBridge.SaveAccount(Profile.Export());
        }

        // ------------------------------------------------------------ corrida
        /// <summary>
        /// Primeira linha: mapa;lugar;colisão. Depois, uma linha por jogador: lugar;gamertag;carro;visual.
        /// </summary>
        [Preserve]
        public void OnlineStart(string data)
        {
            string[] lines = data.Split('\n');
            string[] head = lines[0].Split(';');
            int map = 0;
            for (int i = 0; i < MapInfo.All.Length; i++) if (MapInfo.All[i].Key == head[0]) map = i;
            Map = map;
            Slot = Mathf.Clamp(int.Parse(head[1], CultureInfo.InvariantCulture), 0, 3);
            Contact = head[2] == "1";
            for (int i = 0; i < 4; i++) cars[i] = null;
            int next = 1;
            for (int k = 1; k < lines.Length && next < 4; k++)
            {
                string[] p = lines[k].Split(';');
                int slot;
                if (p.Length < 4 || !int.TryParse(p[0], out slot) || slot == Slot) continue;
                int car = CarSpec.IndexOf(p[2]);
                cars[next++] = new Remote { Present = true, Slot = Mathf.Clamp(slot, 0, 3), Name = p[1], Car = car, Look = CarLook.Load(p[3], CarSpec.All[car]), Rotation = Quaternion.identity, Sequence = -1, Heard = Time.unscaledTime + 30f };
            }
            sequence = 0;
            Active = true;
            race.StartOnline();
        }

        /// <summary>Todos carregaram: começa a contagem.</summary>
        [Preserve]
        public void OnlineGo() { if (Active) race.Release(); }

        [Preserve]
        public void OnlineLeft(string slot)
        {
            int i = Find(slot);
            if (i > 0) Remove(i);
        }

        /// <summary>Chegada de outro jogador: lugar;centésimos.</summary>
        [Preserve]
        public void OnlineFinish(string data)
        {
            string[] p = data.Split(';');
            int i = Find(p[0]), t;
            if (i < 1 || p.Length < 2 || !int.TryParse(p[1], out t) || cars[i].FinishTime > 0f) return;
            cars[i].FinishTime = Mathf.Max(0.01f, t * 0.01f);
            race.RemoteFinished();
        }

        /// <summary>A sala fechou ou o jogador foi retirado.</summary>
        [Preserve]
        public void OnlineEnd()
        {
            if (!Active) return;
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

        int Find(string slot)
        {
            int s;
            if (!Active || !int.TryParse(slot, out s)) return -1;
            for (int i = 1; i < 4; i++) if (cars[i] != null && cars[i].Present && cars[i].Slot == s) return i;
            return -1;
        }

        void Remove(int i)
        {
            cars[i].Present = false;
            race.RemoteLeft(i, cars[i].Name, cars[i].FinishTime > 0f);
        }

        // ------------------------------------------------------------ posições
        /// <summary>Envia o próprio carro 12 vezes por segundo, só com números inteiros.</summary>
        public void Send(CarController c, float total)
        {
            if (Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + SendEvery;
            text.Length = 0;
            Vector3 p = c.Body.position, v = c.Body.linearVelocity, w = c.Body.angularVelocity;
            Quaternion q = c.Body.rotation;
            Put(sequence++, 1f); Put(p.x, 100f); Put(p.y, 100f); Put(p.z, 100f);
            Put(q.x, 10000f); Put(q.y, 10000f); Put(q.z, 10000f); Put(q.w, 10000f);
            Put(v.x, 100f); Put(v.y, 100f); Put(v.z, 100f); Put(w.x, 100f); Put(w.y, 100f); Put(w.z, 100f);
            Put(c.Input.Steer, 100f); Put(c.Input.Throttle, 100f); Put(c.Input.Brake, 100f); Put(c.Input.Handbrake, 100f); Put(total, 10f);
            WebBridge.NetState(text.ToString());
        }

        void Put(float value, float scale)
        {
            if (text.Length > 0) text.Append(',');
            text.Append(Mathf.RoundToInt(value * scale));
        }

        readonly float[] read = new float[19];

        /// <summary>Posição de outro jogador: lugar:números. Pacote atrasado, incompleto ou absurdo é ignorado.</summary>
        [Preserve]
        public void OnlineState(string data)
        {
            int cut = data.IndexOf(':');
            if (cut < 1) return;
            int i = Find(data.Substring(0, cut));
            if (i < 1 || !Numbers(data, cut + 1)) return;
            Remote r = cars[i];
            if (read[0] <= r.Sequence) return;
            Vector3 p = new Vector3(read[1], read[2], read[3]) * 0.01f, v = new Vector3(read[8], read[9], read[10]) * 0.01f;
            Quaternion q = new Quaternion(read[4], read[5], read[6], read[7]);
            float size = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (p.magnitude > 6000f || v.magnitude > 150f || size < 5000f) return;
            r.Sequence = (int)read[0];
            r.Position = p;
            r.Velocity = v;
            r.Rotation = new Quaternion(q.x / size, q.y / size, q.z / size, q.w / size);
            r.Spin = Vector3.ClampMagnitude(new Vector3(read[11], read[12], read[13]) * 0.01f, 12f);
            r.Input = new DriveInput { Steer = Mathf.Clamp(read[14] * 0.01f, -1f, 1f), Throttle = Mathf.Clamp01(read[15] * 0.01f), Brake = Mathf.Clamp01(read[16] * 0.01f), Handbrake = Mathf.Clamp01(read[17] * 0.01f) };
            r.Total = read[18] * 0.1f;
            r.Heard = Time.unscaledTime;
            r.Fresh = true;
        }

        /// <summary>Lê inteiros separados por vírgula sem criar textos novos.</summary>
        bool Numbers(string s, int at)
        {
            int n = 0;
            long value = 0;
            bool minus = false, digit = false;
            for (int k = at; k <= s.Length; k++)
            {
                char c = k < s.Length ? s[k] : ',';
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
        /// Leva o carro de outro jogador para onde ele deve estar agora. A física local continua valendo, com os comandos
        /// recebidos: rodas, poeira, som e batida saem de graça, e a diferença é corrigida pela velocidade.
        /// </summary>
        public void Guide(int i, CarController c, float dt)
        {
            Remote r = cars[i];
            float silence = Time.unscaledTime - r.Heard;
            if (silence > 12f) { Remove(i); return; }
            if (r.Sequence < 0) { c.Input = new DriveInput { Throttle = 0.3f }; return; }
            c.Input = silence > 1.5f ? new DriveInput { Brake = 1f } : r.Input;
            if (silence > 1.5f) return;
            float age = Mathf.Min(silence + 0.05f, 0.4f); // mais o tempo médio de viagem do pacote
            Vector3 goal = r.Position + r.Velocity * age, error = goal - c.Body.position;
            if (r.Fresh && error.sqrMagnitude > 64f)
            {
                // Longe demais: recolocou na pista ou a conexão travou.
                c.Body.position = goal;
                c.Body.rotation = r.Rotation;
                c.transform.SetPositionAndRotation(goal, r.Rotation);
                c.Body.linearVelocity = r.Velocity;
                c.Body.angularVelocity = r.Spin;
                r.Fresh = false;
                return;
            }
            r.Fresh = false;
            float k = 1f - Mathf.Exp(-9f * dt);
            Vector3 want = r.Velocity + error * 3.5f;
            Vector3 now = c.Body.linearVelocity;
            // Na vertical a suspensão manda; só diferença grande é corrigida.
            if (Mathf.Abs(error.y) < 0.35f) want.y = now.y;
            c.Body.linearVelocity = Vector3.Lerp(now, want, k);
            Quaternion turn = r.Rotation * Quaternion.Inverse(c.Body.rotation);
            float sign = turn.w < 0f ? -1f : 1f;
            Vector3 twist = new Vector3(turn.x, turn.y, turn.z) * (2f * sign);
            c.Body.angularVelocity = Vector3.Lerp(c.Body.angularVelocity, r.Spin + twist * 5f, k);
        }
    }
}
