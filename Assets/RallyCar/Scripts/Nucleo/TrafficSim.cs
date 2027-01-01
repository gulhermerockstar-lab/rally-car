using System;
using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Motoristas do trânsito: cada um segue a sua faixa, guarda distância de quem vai na frente, respeita sinal e preferência, troca de
    /// faixa na rodovia, desvia de carro parado e de quem vem na contramão. Só conta posições: a física e as malhas ficam em Traffic.
    /// </summary>
    public class TrafficSim
    {
        public class Driver
        {
            public bool On;
            public int Model;
            /// <summary>Meio comprimento do carro e ritmo do motorista (1 = no limite da via).</summary>
            public float Half = 2.2f, Pace = 1f;
            public TrafficNet.Lane Lane, Next;
            public float S, Speed, Accel;
            /// <summary>Afastamento do meio da faixa, positivo para a direita, e para onde ele está indo.</summary>
            public float Offset, Goal;
            /// <summary>Quanto o carro aponta para o lado enquanto desvia.</summary>
            public float Lean;
            /// <summary>Já garantiu a passagem pelo cruzamento à frente.</summary>
            public bool Go;
            /// <summary>Solto na física depois de uma batida: a posição vem de fora.</summary>
            public bool Loose;
            public float Waiting, Stuck, Blocked, Passing, Age, Changed;
            public Vector3 Position, Forward, Velocity;
            public bool Braking;
            public int Roll;
        }

        /// <summary>Quem não é do trânsito: o jogador, os rivais.</summary>
        public struct Body { public Vector3 Position, Velocity, Forward; public float Half, Wide; }

        public const float Near = 120f;
        const float Gap = 2.6f, Headway = 1.25f, Comfort = 2.6f;

        public readonly TrafficNet Net;
        public readonly Driver[] Drivers;
        /// <summary>Carros de fora, preenchidos a cada passo por quem chama.</summary>
        public readonly Body[] Others = new Body[12];
        public int OtherCount;
        /// <summary>Hora dos semáforos.</summary>
        public float Clock;
        /// <summary>Quantos carros manter na rua.</summary>
        public int Target;
        /// <summary>Diz se um ponto está à vista da câmera.</summary>
        public Func<Vector3, bool> Seen;

        readonly System.Random random;

        public TrafficSim(TrafficNet net, int most, int seed)
        {
            Net = net;
            random = new System.Random(seed);
            Drivers = new Driver[most];
            for (int i = 0; i < most; i++) Drivers[i] = new Driver();
        }

        float Roll() { return (float)random.NextDouble(); }

        // ------------------------------------------------------------ aparecer e sumir
        /// <summary>Tenta pôr um carro na rua em volta de "center". "first": ao chegar a um lugar, aceita perto e à vista.</summary>
        public bool Spawn(Driver d, Vector3 center, Vector3 heading, bool first)
        {
            float speed = Mathf.Sqrt(heading.x * heading.x + heading.z * heading.z), a = Roll() * Mathf.PI * 2f;
            // Quem anda rápido encontra os carros lá na frente.
            if (speed > 8f && Roll() < 0.7f) a = Mathf.Atan2(heading.x, heading.z) + (Roll() - 0.5f) * 1.2f;
            float r = first ? 55f + 230f * Roll() : 130f + (190f + Mathf.Min(speed, 50f) * 2.4f) * Roll();
            TrafficNet.Lane lane;
            float s;
            if (!Net.Near(new Vector3(center.x + Mathf.Sin(a) * r, 0f, center.z + Mathf.Cos(a) * r), Roll(), out lane, out s)) return false;
            Vector3 p, f;
            lane.At(s, out p, out f);
            float x = p.x - center.x, z = p.z - center.z, away = Mathf.Sqrt(x * x + z * z);
            if (away < (first ? 45f : 110f)) return false;
            if (!first && away < 290f && Seen != null && Seen(p + Vector3.up)) return false;
            // Lugar vazio, com folga para quem já vem vindo.
            for (int i = 0; i < Drivers.Length; i++)
            {
                Driver o = Drivers[i];
                if (!o.On || o == d) continue;
                float dx = o.Position.x - p.x, dz = o.Position.z - p.z, keep = o.Lane == lane ? 38f : 9f;
                if (dx * dx + dz * dz < keep * keep) return false;
            }
            for (int i = 0; i < OtherCount; i++)
            {
                float dx = Others[i].Position.x - p.x, dz = Others[i].Position.z - p.z;
                if (dx * dx + dz * dz < 40f * 40f) return false;
            }
            d.On = true;
            d.Loose = d.Go = false;
            d.Lane = lane;
            d.S = s;
            d.Roll = random.Next(1 << 20);
            d.Pace = 0.86f + 0.24f * Roll();
            d.Offset = d.Goal = (Roll() - 0.5f) * 0.3f;
            d.Waiting = d.Stuck = d.Blocked = d.Passing = d.Age = 0f;
            d.Changed = 4f;
            d.Accel = d.Lean = 0f;
            Choose(d);
            d.Speed = Mathf.Min(lane.LimitAt(s), lane.Cruise * d.Pace) * 0.9f;
            if (lane.End != null) d.Speed = Mathf.Min(d.Speed, Mathf.Sqrt(2f * 2f * Mathf.Max(0f, lane.Length - s - 4f)));
            Pose(d);
            return true;
        }

        /// <summary>Um carro que ficou longe ou travado fora da vista sai da rua.</summary>
        public bool Gone(Driver d, Vector3 center, Vector3 heading)
        {
            float x = d.Position.x - center.x, z = d.Position.z - center.z, away = Mathf.Sqrt(x * x + z * z), speed = Mathf.Sqrt(heading.x * heading.x + heading.z * heading.z);
            bool ahead = x * heading.x + z * heading.z > 0f;
            if (away > 360f + (ahead ? speed * 2.4f : 0f)) return true;
            if (away < 12f) return false;
            bool hidden = Seen == null || !Seen(d.Position + Vector3.up);
            return hidden && (away > (ahead ? 300f : 200f) || d.Stuck > 20f) || d.Stuck > 60f && away > 60f;
        }

        void Choose(Driver d)
        {
            d.Go = false;
            d.Waiting = 0f;
            List<TrafficNet.Lane> next = d.Lane.Next;
            d.Next = next[0];
            if (next.Count == 1) return;
            // Seguir em frente é o mais comum.
            float total = 0f;
            for (int i = 0; i < next.Count; i++) total += Weight(next[i]);
            float pick = Roll() * total;
            for (int i = 0; i < next.Count; i++)
            {
                pick -= Weight(next[i]);
                if (pick <= 0f) { d.Next = next[i]; return; }
            }
        }

        static float Weight(TrafficNet.Lane t) { return t.Rank >= 3 ? 1.4f : t.Rank == 2 ? 0.7f : 0.55f; }

        // ------------------------------------------------------------ um passo
        public void Step(float dt)
        {
            Clock += dt;
            for (int i = 0; i < Drivers.Length; i++) if (Drivers[i].On && !Drivers[i].Loose) Think(Drivers[i], dt);
            for (int i = 0; i < Drivers.Length; i++) if (Drivers[i].On && !Drivers[i].Loose) Move(Drivers[i], dt);
        }

        void Think(Driver d, float dt)
        {
            TrafficNet.Lane lane = d.Lane;
            float v = d.Speed, left = lane.Length - d.S;
            float want = Mathf.Min(lane.Cruise * d.Pace, lane.LimitAt(d.S + v * 0.3f));
            // Curva depois da emenda: chega nela já na velocidade certa.
            float enter = Mathf.Min(d.Next.Limit[0], d.Next.Slowest + (d.Next.Inside == null ? 99f : 0f));
            want = Mathf.Min(want, Mathf.Sqrt(enter * enter + 2f * 1.9f * Mathf.Max(0f, left)));
            if (lane.Inside != null) want = Mathf.Min(want, lane.Slowest);
            if (Mathf.Abs(d.Offset) > 1f && Mathf.Abs(d.Goal) > 1f && d.Passing > 0f) want = Mathf.Min(want, 6f);

            float gap = 999f, speed = 0f;
            bool stop = false;
            // O sinal fechou antes de ele chegar: ainda dá para parar, então não passa mais.
            if (d.Go && lane.End != null && lane.End.Light && v * v / (2f * 3.4f) < left - d.Half && SignalFor(lane) == TrafficNet.Signal.Red) d.Go = false;
            if (lane.End != null && !d.Go)
            {
                float need = v * v / (2f * Comfort) + 7f;
                if (left < need || left < 9f)
                {
                    if (MayEnter(d, left)) { d.Go = true; d.Waiting = 0f; }
                    else
                    {
                        gap = Mathf.Max(0.05f, left - d.Half - 1.2f + Gap);
                        stop = true;
                        if (v < 0.5f) d.Waiting += dt;
                        // Cansou de esperar para virar: escolhe outro caminho.
                        if (d.Waiting > 14f && lane.Next.Count > 1 && SignalFor(lane) != TrafficNet.Signal.Red) { TrafficNet.Lane old = d.Next; Choose(d); if (d.Next == old) d.Waiting = 7f; }
                    }
                }
            }

            // Quem vai na frente, na mesma faixa e nas seguintes.
            Driver lead = null;
            for (int i = 0; i < Drivers.Length; i++)
            {
                Driver o = Drivers[i];
                if (o == d || !o.On || o.Loose) continue;
                float ahead;
                if (o.Lane == lane && (o.S > d.S || o.S == d.S && Array.IndexOf(Drivers, d) > i)) ahead = o.S - d.S;
                else if (o.Lane == d.Next) ahead = left + o.S;
                else if (lane.Inside == null && d.Next.Inside != null && o.Lane == d.Next.Out) ahead = left + d.Next.Length + o.S;
                else if (lane.Inside != null && o.Lane.Inside == lane.Inside && o.Lane.From == lane.From && o.S > d.S && o.S < 9f) ahead = o.S - d.S;
                else if (lane.Inside == null && o.Lane.Inside != null && o.Lane.From == lane && o.S < 7f) ahead = left + o.S;
                else if (lane.Inside != null && d.Next.Next.Count > 0 && o.Lane == d.Next.Next[0]) ahead = left + d.Next.Length + o.S;
                else continue;
                // De lado, já fora do caminho.
                if (ahead < 30f && Mathf.Abs(o.Offset - d.Offset) > 2.3f && Mathf.Abs(o.Goal - d.Goal) > 2.3f) continue;
                ahead -= o.Half + d.Half;
                if (ahead < gap) { gap = ahead; speed = o.Speed; lead = o; stop = false; }
            }

            // Jogador, rivais e carros batidos: conta quem está no corredor da faixa.
            bool still = false, oncoming = false;
            float dodge = 0f, aside = 0f;
            for (int i = 0; i < OtherCount + Drivers.Length; i++)
            {
                Body b;
                if (i < OtherCount) b = Others[i];
                else
                {
                    Driver o = Drivers[i - OtherCount];
                    if (o == d || !o.On) continue;
                    // Os outros motoristas só entram na conta quando alguém saiu da própria faixa.
                    bool strays = o.Loose || d.Passing > 0f && (Vector3.Dot(o.Forward, d.Forward) < 0f) || o.Passing > 0f && Mathf.Abs(o.Offset) > 1.2f && Vector3.Dot(o.Forward, d.Forward) < 0f;
                    if (!strays) continue;
                    b = new Body { Position = o.Position, Velocity = o.Velocity, Forward = o.Forward, Half = o.Half, Wide = 0.92f };
                }
                float dx = b.Position.x - d.Position.x, dz = b.Position.z - d.Position.z, along = dx * d.Forward.x + dz * d.Forward.z;
                if (along < -3f || along > Near || Mathf.Abs(b.Position.y - d.Position.y) > 5f) continue;
                Vector3 p, f;
                Ahead(d, along, out p, out f);
                along += (b.Position.x - p.x) * f.x + (b.Position.z - p.z) * f.z;
                Ahead(d, along, out p, out f);
                float side = (b.Position.x - p.x) * f.z - (b.Position.z - p.z) * f.x;
                // Atravessado na pista, ocupa o comprimento dele.
                float turned = Mathf.Abs(b.Forward.x * f.z - b.Forward.z * f.x), wide = b.Wide + (b.Half - b.Wide) * turned, deep = b.Half + (b.Wide - b.Half) * turned;
                float with = b.Velocity.x * f.x + b.Velocity.z * f.z, across = b.Velocity.x * f.z - b.Velocity.z * f.x;
                float reach = along - deep - d.Half, keep = wide + 0.95f + 0.25f;
                if (reach < -deep - d.Half) continue;
                // Onde ele estará quando os dois se encontrarem.
                float meet = Mathf.Clamp(reach / Mathf.Max(v - with, 1f), 0f, 1.2f), then = side + across * meet;
                if (with < -2.5f)
                {
                    if (Mathf.Abs(then) < keep + 0.5f && reach / (v - with) < 3.2f)
                    {
                        oncoming = true;
                        dodge = then > 0.9f ? Mathf.Max(-1.6f, then - keep - 0.6f) : Mathf.Min(lane.Shoulder, then + keep + 0.6f);
                        if (Mathf.Abs(then - d.Offset) < keep && reach < gap) { gap = Mathf.Max(reach, 0.1f); speed = 0f; stop = false; lead = null; }
                    }
                    continue;
                }
                bool hits = Mathf.Abs(side - d.Offset) < keep || Mathf.Abs(then - d.Offset) < keep;
                bool inWay = Mathf.Abs(side - d.Goal) < keep;
                if (Mathf.Abs(with) < 1f && reach < 15f && (Mathf.Abs(side) < keep || inWay))
                {
                    still = true;
                    aside = side - keep - 0.35f;
                    if (d.Passing > 0f && !inWay && Mathf.Abs(d.Offset - d.Goal) < 1.4f) hits = Mathf.Abs(side - d.Offset) < keep - 0.5f;
                }
                if (!hits) continue;
                float extra = Mathf.Abs(with) < 1f ? 5f : 0f; // parado: para mais longe, para ter como sair
                if (d.Passing > 0f) extra = 0f;
                if (reach - extra < gap) { gap = Mathf.Max(reach - extra, 0.05f); speed = Mathf.Max(0f, with); stop = false; lead = null; }
            }

            // Carro parado no caminho: espera um pouco e passa por fora.
            d.Passing -= dt;
            d.Blocked = still && v < 1.2f ? d.Blocked + dt : Mathf.Max(0f, d.Blocked - dt * 2f);
            if (still && d.Passing <= 0f && d.Blocked > 2f && lane.Inside == null && aside > -5f && Clear(d, 75f)) { d.Passing = 7f; d.Goal = aside; d.Blocked = 0f; }
            else if (still && d.Passing > 0f) { d.Passing = Mathf.Max(d.Passing, 1.2f); d.Goal = Mathf.Min(d.Goal, aside); }
            if (oncoming) d.Goal = dodge;
            else if (d.Passing <= 0f && !still) d.Goal = 0f;

            // Rodovia: ultrapassa quem anda devagar pela esquerda e depois volta.
            d.Changed += dt;
            if (d.Changed > 5f && lane.End == null == false && left > 90f || d.Changed > 5f && lane.End == null)
            {
                if (lane.Left != null && gap < 42f && speed < want - 2f && v > 8f) Change(d, lane.Left);
                else if (lane.Right != null && d.Changed > 11f && Mathf.Abs(d.Offset) < 0.4f) Change(d, lane.Right);
            }

            // Modelo de motorista: acelera até a velocidade da via e guarda uma distância que cresce com a velocidade.
            float a = v <= want ? 2.1f * (1f - Mathf.Pow(v / Mathf.Max(want, 0.5f), 4f)) : Mathf.Max(-3.2f, (want - v) * 1.6f);
            if (gap < 200f)
            {
                float safe = Gap + Mathf.Max(0f, v * (stop ? 0f : Headway) + v * (v - speed) / (2f * Mathf.Sqrt(2.1f * Comfort)));
                float ratio = safe / Mathf.Max(gap, 0.1f);
                a = Mathf.Min(a, 2.1f * (1f - ratio * ratio));
            }
            d.Accel = Mathf.Clamp(a, -8.5f, 2.1f);
            bool red = stop && lane.End != null && lane.End.Light && SignalFor(lane) == TrafficNet.Signal.Red;
            d.Stuck = v < 0.3f && !red ? d.Stuck + dt : v > 1.5f ? 0f : d.Stuck;
            d.Braking = d.Accel < -0.7f || v < 0.3f;
        }

        TrafficNet.Signal SignalFor(TrafficNet.Lane lane)
        {
            return lane.End == null || !lane.End.Light ? TrafficNet.Signal.Green : TrafficNet.SignalAt(lane.End.Delay, lane.Axis, Clock);
        }

        /// <summary>Ponto da faixa (ou das seguintes) a uma distância à frente do carro, sem o desvio dele.</summary>
        static void Ahead(Driver d, float along, out Vector3 p, out Vector3 f)
        {
            TrafficNet.Lane l = d.Lane, next = d.Next;
            float s = d.S + along;
            for (int i = 0; i < 2 && s > l.Length; i++) { s -= l.Length; l = next; next = l.Next[0]; }
            l.At(Mathf.Max(s, 0f), out p, out f);
        }

        /// <summary>Ninguém vindo de frente nos próximos metros.</summary>
        bool Clear(Driver d, float range)
        {
            for (int i = 0; i < OtherCount + Drivers.Length; i++)
            {
                Vector3 p, v;
                if (i < OtherCount) { p = Others[i].Position; v = Others[i].Velocity; }
                else
                {
                    Driver o = Drivers[i - OtherCount];
                    if (!o.On || o == d) continue;
                    p = o.Position;
                    v = o.Velocity;
                }
                float dx = p.x - d.Position.x, dz = p.z - d.Position.z, along = dx * d.Forward.x + dz * d.Forward.z, side = dx * d.Forward.z - dz * d.Forward.x;
                if (along > 2f && along < range && side < -1.5f && side > -8f && v.x * d.Forward.x + v.z * d.Forward.z < -1f) return false;
            }
            return true;
        }

        bool MayEnter(Driver d, float left)
        {
            TrafficNet.Lane turn = d.Next;
            TrafficNet.Node n = d.Lane.End;
            if (n.Light)
            {
                TrafficNet.Signal now = SignalFor(d.Lane);
                if (now == TrafficNet.Signal.Red) return false;
                // No amarelo só passa quem não consegue mais parar direito.
                if (now == TrafficNet.Signal.Yellow && d.Speed * d.Speed / (2f * 3.4f) < left) return false;
            }
            bool tired = d.Waiting > 11f;
            for (int i = 0; i < Drivers.Length; i++)
            {
                Driver o = Drivers[i];
                if (o == d || !o.On) continue;
                if (o.Loose)
                {
                    // Carro batido no meio do caminho.
                    if ((o.Position - n.Position).sqrMagnitude < 20f * 20f && Touches(turn, o.Position, 2.6f)) return false;
                    continue;
                }
                // Não fecha o cruzamento: só entra se couber do outro lado.
                if (o.Lane == turn.Out && o.Speed < 3f && o.S - o.Half < d.Half * 2f + 3.5f) return false;
                if (o.Lane.Inside == n || o.Lane.End == n && o.Go)
                {
                    TrafficNet.Lane other = o.Lane.Inside == n ? o.Lane : o.Next;
                    if (Opposes(turn, other)) return false;
                    if (other == turn && o.Lane.Inside == n && o.Speed < 1f && o.S < d.Half * 2f) return false;
                }
                else if (o.Lane.End == n && o.Next.Rank > turn.Rank && Opposes(turn, o.Next) && !(tired && o.Speed < 1f) && SignalFor(o.Lane) != TrafficNet.Signal.Red)
                {
                    float far = o.Lane.Length - o.S;
                    if (far / Mathf.Max(o.Speed, 2.5f) < (o.Next.Rank == 5 ? 5.5f : 4f) + turn.Length * 0.06f) return false;
                }
            }
            // O jogador e os rivais não avisam para onde vão: espera quem está chegando perto do caminho.
            if (d.Waiting < 9f)
                for (int i = 0; i < OtherCount; i++)
                {
                    Body b = Others[i];
                    if ((b.Position - n.Position).sqrMagnitude > 110f * 110f) continue;
                    if (Vector3.Dot(b.Position - d.Position, d.Forward) < 0f && Vector3.Dot(b.Velocity, d.Forward) > 0.7f * b.Velocity.magnitude) continue; // vem atrás
                    for (float t = 0f; t < 3f; t += 0.6f) if (Touches(turn, b.Position + b.Velocity * t, 3.4f)) return false;
                }
            return true;
        }

        static bool Opposes(TrafficNet.Lane turn, TrafficNet.Lane other)
        {
            TrafficNet.Lane[] a = turn.Against;
            for (int i = 0; i < a.Length; i++) if (a[i] == other) return true;
            return false;
        }

        static bool Touches(TrafficNet.Lane l, Vector3 p, float range)
        {
            for (int i = 0; i < l.Points.Length; i += 2)
            {
                float x = l.Points[i].x - p.x, z = l.Points[i].z - p.z;
                if (x * x + z * z < range * range) return true;
            }
            return false;
        }

        void Change(Driver d, TrafficNet.Lane to)
        {
            float s = d.S * to.Length / d.Lane.Length;
            for (int i = 0; i < Drivers.Length; i++)
            {
                Driver o = Drivers[i];
                if (o == d || !o.On) continue;
                float gap = (o.Position.x - d.Position.x) * d.Forward.x + (o.Position.z - d.Position.z) * d.Forward.z;
                if (o.Lane != to && !o.Loose && !(o.Lane.Inside != null && Mathf.Abs(gap) < 60f)) continue;
                if (Mathf.Abs(gap) > 90f) continue;
                if (gap > 0f ? gap < (to == d.Lane.Right ? 55f : 20f) && (to == d.Lane.Right || o.Speed < d.Speed + 1f) : gap > -14f - Mathf.Max(0f, o.Speed - d.Speed) * 3f) return;
            }
            for (int i = 0; i < OtherCount; i++)
            {
                Vector3 p = Others[i].Position - d.Position;
                float gap = p.x * d.Forward.x + p.z * d.Forward.z, with = Vector3.Dot(Others[i].Velocity, d.Forward);
                if (Mathf.Abs(p.x * d.Forward.z - p.z * d.Forward.x) < 7f && gap < 30f && gap > -16f - Mathf.Max(0f, with - d.Speed) * 3f) return;
            }
            Vector3 q, f;
            to.At(s, out q, out f);
            d.Offset = (d.Position.x - q.x) * f.z - (d.Position.z - q.z) * f.x;
            d.Lane = to;
            d.S = s;
            d.Goal = 0f;
            d.Changed = 0f;
            Choose(d);
        }

        void Move(Driver d, float dt)
        {
            d.Age += dt;
            d.Speed = Mathf.Max(0f, d.Speed + d.Accel * dt);
            if (d.Speed < 0.05f && d.Accel <= 0.05f) d.Speed = 0f;
            d.S += d.Speed * dt;
            while (d.S >= d.Lane.Length)
            {
                d.S -= d.Lane.Length;
                d.Lane = d.Next;
                Choose(d);
            }
            // De lado só enquanto anda: carro não desliza parado.
            float slide = Mathf.Min(1.9f, d.Speed * (d.Passing > 0f ? 0.62f : 0.42f)), before = d.Offset;
            d.Offset = Mathf.MoveTowards(d.Offset, d.Goal, slide * dt * Mathf.Clamp(Mathf.Abs(d.Goal - d.Offset) * 1.4f, d.Passing > 0f ? 0.5f : 0.12f, 1f));
            Pose(d);
            d.Lean = Mathf.MoveTowards(d.Lean, d.Speed > 0.5f ? Mathf.Clamp((d.Offset - before) / (d.Speed * dt), -0.45f, 0.45f) : d.Lean, dt * 0.9f);
            d.Forward = (d.Forward + new Vector3(d.Forward.z, 0f, -d.Forward.x) * d.Lean).normalized;
            d.Velocity = d.Forward * d.Speed;
        }

        static void Pose(Driver d)
        {
            Vector3 p, f;
            d.Lane.At(d.S, out p, out f);
            d.Position = p + new Vector3(f.z, 0f, -f.x).normalized * d.Offset;
            d.Forward = f;
            d.Velocity = f * d.Speed;
        }

        /// <summary>Depois de um toque leve, o motorista retoma a faixa de onde o carro parou. Falso se ele foi parar longe dela.</summary>
        public bool Resume(Driver d, Vector3 at, Vector3 forward)
        {
            float best = 9f, where = 0f;
            for (float s = Mathf.Max(0f, d.S - 15f); s < Mathf.Min(d.Lane.Length, d.S + 25f); s += 1f)
            {
                Vector3 p, f;
                d.Lane.At(s, out p, out f);
                float x = p.x - at.x, z = p.z - at.z, sq = x * x + z * z;
                if (sq < best && Vector3.Dot(f, forward) > 0.85f) { best = sq; where = s; }
            }
            if (best >= 9f) return false;
            Vector3 q, g;
            d.Lane.At(where, out q, out g);
            d.S = where;
            d.Offset = (at.x - q.x) * g.z - (at.z - q.z) * g.x;
            d.Goal = 0f;
            d.Speed = d.Accel = 0f;
            d.Loose = false;
            d.Go = d.Lane.Inside != null;
            Pose(d);
            return true;
        }
    }
}
