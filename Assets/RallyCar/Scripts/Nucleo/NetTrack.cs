using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Caminho de um carro que chega pela rede. As posições vêm em pacotes irregulares; aqui elas ganham um relógio liso e o
    /// carro é mostrado um pouco no passado, entre duas posições conhecidas. O atraso se ajusta sozinho: um intervalo entre
    /// pacotes mais a folga que a conexão pede. Se faltar pacote, o carro segue reto por pouco tempo e depois se solta.
    /// </summary>
    public class NetTrack
    {
        public struct State
        {
            public Vector3 Position, Velocity, Spin;
            public Quaternion Rotation;
        }

        /// <summary>Até quanto depois da última posição ainda se adivinha o caminho.</summary>
        public const float MostAhead = 0.35f;
        const float LeastDelay = 0.06f, MostDelay = 0.42f, Jump = 6f;
        const int Size = 16;

        readonly State[] shots = new State[Size];
        readonly float[] times = new float[Size]; // no relógio de quem envia
        int count, newest, sequence, gap;
        float offset, period = 0.095f, spacing = 0.1f, late, arrived, play;
        bool started;

        /// <summary>Atraso atual, em segundos, além da viagem do pacote.</summary>
        public float Delay { get { return Mathf.Clamp(spacing + late * 1.5f + 0.01f, LeastDelay, MostDelay); } }
        /// <summary>Faltou notícia por tempo demais: o que Sample devolve já não vale.</summary>
        public bool Lost { get; private set; }

        public void Clear() { count = 0; started = false; Lost = true; }

        /// <param name="number">Número do pacote; os que se perderam também contam tempo.</param>
        /// <param name="now">Hora da chegada neste aparelho.</param>
        public void Add(int number, float now, State s)
        {
            if (count > 0)
            {
                State last = shots[newest];
                int n = number - sequence;
                if (n <= 0) return;
                float nominal = n * period, step = nominal;
                Vector3 v = (last.Velocity + s.Velocity) * 0.5f, moved = s.Position - last.Position;
                if (n > 20 || (moved - v * nominal).magnitude > Jump + v.magnitude * nominal * 0.6f) { count = 0; started = false; } // recolocado na pista ou sumido há muito
                else
                {
                    // Andando, a própria distância diz quanto tempo passou, melhor que a hora da chegada.
                    float pace = v.sqrMagnitude, took = pace > 25f ? Vector3.Dot(moved, v) / pace : 0f;
                    bool sure = took > nominal * 0.7f && took < nominal * 1.4f && (moved - v * took).magnitude < 0.1f + moved.magnitude * 0.15f;
                    if (sure) { step = took; period += (took / n - period) * 0.08f; }
                    else if (n == gap) period += (Mathf.Clamp((now - arrived) / n, 0.06f, 0.15f) - period) * 0.02f;
                    float time = times[newest] + step, error = now - (time + offset);
                    if (Mathf.Abs(error) > 0.6f) { offset = now - time; started = false; }
                    else
                    {
                        // Quem chega adiantado mostra a viagem mais curta possível; quem atrasa só pede mais folga.
                        offset += error * (error < 0f ? 0.5f : 0.02f);
                        float delay = Mathf.Max(0f, error);
                        late += (delay - late) * (delay > late ? 0.35f : 0.03f);
                    }
                    spacing += (step - spacing) * (step > spacing ? 0.3f : 0.05f);
                    newest = (newest + 1) % Size;
                    count = Mathf.Min(count + 1, Size);
                    times[newest] = time;
                    shots[newest] = s;
                    gap = n;
                }
            }
            if (count == 0)
            {
                count = 1;
                newest = 0;
                times[0] = 0f;
                offset = now;
                shots[0] = s;
            }
            sequence = number;
            arrived = now;
        }

        /// <summary>Onde o carro deve aparecer agora. Chamado uma vez por passo da física; "dt" é o tempo desde a chamada anterior.</summary>
        public State Sample(float now, float dt)
        {
            if (count == 0) { Lost = true; return new State { Rotation = Quaternion.identity }; }
            float want = now - offset - Delay;
            if (!started || Mathf.Abs(want - play) > 0.5f) { started = true; play = want; }
            // O relógio nunca pula: anda um pouco mais depressa ou mais devagar até acertar.
            else play += dt * Mathf.Clamp(1f + (want - dt - play) * 2.5f, 0.8f, 1.25f);

            float ahead = play - times[newest];
            Lost = ahead > MostAhead;
            if (ahead >= 0f)
            {
                State s = shots[newest];
                float e = Mathf.Min(ahead, MostAhead);
                s.Position += s.Velocity * e;
                Turn(ref s, s.Spin, Mathf.Min(e, 0.15f));
                return s;
            }
            int b = newest, a = b;
            for (int i = 1; i < count; i++)
            {
                a = (newest - i + Size) % Size;
                if (times[a] <= play) break;
                b = a;
            }
            if (times[a] > play) return shots[a]; // antes da mais antiga: acabou de chegar
            return Between(shots[a], shots[b], times[b] - times[a], play - times[a]);
        }

        /// <summary>
        /// O mesmo, já adiantado pelo atraso (até "most" segundos): lado a lado, cada um vê o outro quase onde ele está. Como
        /// parte do caminho liso, o adiantamento não treme; por ser curto, erra centímetros até em freada forte.
        /// </summary>
        public State Lead(float now, float dt, float most)
        {
            State s = Sample(now, dt);
            // Pacotes muito espaçados (canal reserva): mais adivinhação só faria o carro ir e voltar.
            float t = Mathf.Min(Delay, most) * Mathf.Clamp01((0.30f - Delay) / 0.08f);
            lead += Mathf.Clamp(t - lead, -dt * 0.06f, dt * 0.06f);
            Vector3 h = s.Spin * (lead * 0.5f);
            // A velocidade gira junto com o carro: em curva o adiantamento segue o arco.
            s.Position += (s.Velocity + Vector3.Cross(h, s.Velocity)) * lead;
            Turn(ref s, s.Spin, lead);
            return s;
        }
        float lead;

        /// <summary>Curva que passa pelas duas posições com as velocidades certas em cada ponta.</summary>
        static State Between(State a, State b, float span, float at)
        {
            float h = Mathf.Max(span, 0.001f), u = Mathf.Clamp01(at / h), u2 = u * u, u3 = u2 * u;
            State s;
            s.Position = a.Position * (2f * u3 - 3f * u2 + 1f) + a.Velocity * (h * (u3 - 2f * u2 + u)) + b.Position * (3f * u2 - 2f * u3) + b.Velocity * (h * (u3 - u2));
            s.Velocity = (a.Position - b.Position) * ((6f * u2 - 6f * u) / h) + a.Velocity * (3f * u2 - 4f * u + 1f) + b.Velocity * (3f * u2 - 2f * u);
            s.Spin = Vector3.Lerp(a.Spin, b.Spin, u);
            Quaternion p = a.Rotation, q = b.Rotation;
            float side = p.x * q.x + p.y * q.y + p.z * q.z + p.w * q.w < 0f ? -u : u;
            s.Rotation = Unit(new Quaternion(p.x * (1f - u) + q.x * side, p.y * (1f - u) + q.y * side, p.z * (1f - u) + q.z * side, p.w * (1f - u) + q.w * side));
            return s;
        }

        static void Turn(ref State s, Vector3 spin, float t)
        {
            Vector3 h = spin * (t * 0.5f);
            s.Rotation = Unit(new Quaternion(h.x, h.y, h.z, 1f) * s.Rotation);
        }

        static Quaternion Unit(Quaternion q)
        {
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return m < 1e-6f ? Quaternion.identity : new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
        }
    }
}
