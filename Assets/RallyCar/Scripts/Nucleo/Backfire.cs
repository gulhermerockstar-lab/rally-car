using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Decide quando o escapamento estoura e solta fogo: ao tirar o pé em giro alto, na troca de marcha, no corte de giro e,
    /// com anti-lag, enquanto o carro espera a próxima aceleração. É lógica pura: o efeito e o som só obedecem.
    /// </summary>
    public class Backfire
    {
        readonly System.Random random;
        float lift, wait, held;
        int shifts = -1;

        public Backfire(int seed) { random = new System.Random(seed); }

        float Roll { get { return (float)random.NextDouble(); } }

        public void Reset() { lift = wait = held = 0f; shifts = -1; }

        /// <summary>Força do estouro deste passo, de 0 (nenhum) a 1.</summary>
        /// <param name="revs">Giro dividido pelo giro de corte.</param>
        public float Step(float dt, CarSpec spec, float throttle, float revs, bool limiter, int shiftCount)
        {
            wait -= dt;
            float strength = 0f;
            if (shifts < 0) shifts = shiftCount;
            if (shiftCount != shifts)
            {
                shifts = shiftCount;
                // Troca com o pé embaixo: um estouro só, mais certo quanto mais aberto o escapamento.
                if (held > 0.5f && revs > 0.55f && Roll < 0.25f + spec.Flames * 0.75f) strength = 0.55f + 0.45f * Roll;
            }
            if (held > 0.6f && throttle < 0.25f && revs > 0.5f) lift = spec.AntiLag ? 1.6f : 0.35f + spec.Flames * 0.8f;
            held = Mathf.MoveTowards(held, throttle, dt * (throttle > held ? 4f : 9f));
            if (limiter && wait <= 0f && Roll < spec.Flames) { strength = Mathf.Max(strength, 0.45f + 0.4f * Roll); wait = 0.09f; }
            if (lift > 0f)
            {
                lift -= dt;
                if (throttle > 0.35f || revs < (spec.AntiLag ? 0.25f : 0.35f)) lift = 0f;
                else if (wait <= 0f && Roll < dt * (6f + 16f * spec.Flames))
                {
                    strength = Mathf.Max(strength, 0.35f + 0.65f * Roll);
                    wait = 0.045f;
                }
            }
            return strength * Mathf.Lerp(0.55f, 1f, spec.Flames);
        }
    }
}
