using UnityEngine;

namespace RallyCar
{
    /// <summary>Comandos de um piloto, humano ou não.</summary>
    public struct DriveInput
    {
        public float Steer;      // -1 a 1
        public float Throttle;   // 0 a 1
        public float Brake;      // 0 a 1
        public float Handbrake;  // 0 a 1
        /// <summary>Direcional puxado para baixo, de 0 a 1: na moto, com acelerador, levanta a frente.</summary>
        public float Pull;
        /// <summary>Empinada que veio de outro aparelho, em graus; 0 = nenhuma.</summary>
        public float Lift;
    }

    /// <summary>Jeito de um piloto: cada adversário é sorteado, então nenhuma corrida repete a anterior.</summary>
    public struct Nature
    {
        public float Skill;     // 1 = no limite da neve
        public float Lane;      // lado preferido da pista
        public float Mood;      // quanto o ritmo varia ao longo da corrida
        public float Wander;    // quanto troca de faixa por conta própria
        public float Mistakes;  // erros por minuto
        public float Reaction;  // atraso na largada, em segundos
        public int Seed;
    }

    /// <summary>
    /// Piloto automático: mira um ponto à frente na estrada, calcula a velocidade que a curva permite
    /// e usa os mesmos comandos do jogador (nenhuma força extra).
    /// </summary>
    public class AiDriver
    {
        readonly TrackLayout track;
        readonly float skill;   // 1 = no limite da neve
        readonly float lane;    // lado preferido da pista
        float offset, stuck, reversing;

        readonly Nature nature;
        readonly System.Random random;
        float form = 1f, formGoal = 1f, laneNow, change, delay, mistake, untilMistake;
        int kind;

        public AiDriver(TrackLayout track, float skill, float lane) { this.track = track; this.skill = skill; this.lane = laneNow = lane; offset = lane; }

        public AiDriver(TrackLayout track, Nature n) : this(track, n.Skill, n.Lane)
        {
            nature = n;
            random = new System.Random(n.Seed);
            delay = n.Reaction;
            untilMistake = NextMistake();
        }

        float Roll(float from, float to) { return from + (to - from) * (float)random.NextDouble(); }
        float NextMistake() { return nature.Mistakes > 0f ? Roll(0.5f, 1.5f) * 60f / nature.Mistakes : float.MaxValue; }

        /// <summary>Ritmo, faixa e erros mudam sozinhos durante a corrida.</summary>
        void Feel(float dt)
        {
            if (random == null) return;
            change -= dt;
            if (change <= 0f)
            {
                change = Roll(4f, 11f);
                formGoal = 1f + Roll(-nature.Mood, nature.Mood);
                laneNow = Mathf.Clamp(lane + Roll(-nature.Wander, nature.Wander), -3f, 3f);
            }
            form = Mathf.MoveTowards(form, formGoal, dt * 0.05f);
            mistake -= dt;
            untilMistake -= dt;
            if (untilMistake > 0f) return;
            untilMistake = NextMistake();
            mistake = Roll(0.6f, 1.4f);
            kind = random.Next(3);
        }

        /// <summary>Pede para recolocar o carro depois de muito tempo preso.</summary>
        public bool WantsRespawn { get; private set; }
        public void Reset() { stuck = reversing = 0f; WantsRespawn = false; offset = laneNow; }

        /// <param name="gap">Distância até o carro da frente (grande se não houver).</param>
        /// <param name="gapLateral">Lado em que esse carro está na pista.</param>
        /// <param name="tyres">Aderência dos pneus do carro (CarSpec.Grip).</param>
        /// <param name="pace">Ajuste de ritmo para manter a disputa: 0,92 a 1,06.</param>
        public DriveInput Step(float dt, Vector3 position, Vector3 forward, Vector3 velocity, float distance, float lateral, float gap, float gapLateral, float pace, float tyres = 1f)
        {
            DriveInput d = new DriveInput();
            Feel(dt);
            float speed = Vector3.Dot(velocity, forward);

            // Desvia de quem está na frente; senão volta aos poucos para a sua faixa.
            float wanted = laneNow;
            if (gap < 16f && Mathf.Abs(gapLateral - lateral) < 2.4f) wanted = gapLateral > 0f ? gapLateral - 3.1f : gapLateral + 3.1f;
            offset = Mathf.MoveTowards(offset, Mathf.Clamp(wanted, -3.6f, 3.6f), dt * 2.2f);

            float look = 7f + Mathf.Max(speed, 0f) * 0.52f;
            RoadPath.Sample aim = track.At(distance + look);
            // Corta um pouco para dentro da curva.
            float inside = Mathf.Clamp(aim.Curvature * 95f, -1.6f, 1.6f);
            Vector3 to = aim.Position + aim.Right * track.Out(Mathf.Clamp(offset + inside, -4f, 4f)) - position;
            to.y = 0f;
            Vector3 flat = new Vector3(forward.x, 0f, forward.z).normalized;
            float angle = Vector3.SignedAngle(flat, to, Vector3.up);
            // Contraesterço: corrige pela direção em que o carro realmente anda.
            float slip = speed > 5f ? Vector3.SignedAngle(flat, new Vector3(velocity.x, 0f, velocity.z), Vector3.up) : 0f;
            d.Steer = Mathf.Clamp(angle / 21f + slip * 0.012f, -1f, 1f);

            // Menor velocidade segura nos próximos metros, contando a freada até lá.
            float grip = 5.1f * skill * form * pace * tyres, limit = 60f;
            for (float s = 4f; s < 95f; s += 6f)
            {
                float k = Mathf.Abs(track.At(distance + s).Curvature);
                // Cada piso segura diferente: o asfalto permite curvas mais rápidas.
                float hold = TrackLayout.Grip(track.RoadSurface(distance + s)) / 0.95f;
                float corner = Mathf.Sqrt(grip * hold / Mathf.Max(k, 0.0008f));
                limit = Mathf.Min(limit, Mathf.Sqrt(corner * corner + 2f * 3.4f * Mathf.Max(0f, s - 5f)));
            }
            if (Mathf.Abs(slip) > 25f) limit *= 0.8f;
            // Erros de gente: freia tarde, alivia sem precisar ou abre demais na curva.
            if (mistake > 0f)
            {
                limit *= kind == 0 ? 1.13f : kind == 1 ? 0.78f : 1.04f;
                if (kind == 2) d.Steer *= 0.72f;
            }
            float error = limit - speed;
            d.Throttle = Mathf.Clamp01(error * 0.35f + 0.12f);
            d.Brake = error < -1.2f ? Mathf.Clamp01(-error * 0.16f) : 0f;

            if (delay > 0f) { delay -= dt; d.Throttle = 0f; return d; }

            // Preso no barranco: dá ré; se não resolver, pede para voltar à pista.
            stuck = Mathf.Abs(speed) < 1.2f ? stuck + dt : Mathf.Max(0f, stuck - dt * 2f);
            if (stuck > 1.8f && reversing <= 0f) reversing = 1.6f;
            WantsRespawn = stuck > 6f || Mathf.Abs(lateral) > 24f;
            if (reversing > 0f)
            {
                reversing -= dt;
                d.Throttle = 0f;
                d.Brake = 1f;
                d.Steer = -d.Steer;
            }
            return d;
        }
    }
}
