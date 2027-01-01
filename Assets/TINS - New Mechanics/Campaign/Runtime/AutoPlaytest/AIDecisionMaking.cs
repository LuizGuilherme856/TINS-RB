#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using UnityEngine;
using System;

namespace TINS.Campaign
{
    internal enum PilotAction { Guard, Intercept, Evade, Orbit, Gather, Deliver, Heart, Explore, Exit, Recover, Scavenge }

    internal sealed class AIDecisionMaking
    {
        internal readonly float[] utility = new float[11];
        internal PilotAction Action { get; private set; }
        internal string Reason { get; private set; } = "Observando";
        internal Vector2 Goal;
        private float reconsider;
        private int previous;
        private readonly PilotTuning t;
        internal AIDecisionMaking(PilotTuning settings) => t = settings;

        internal void Choose(Observation o, float now, float recovery, AIHumanization human)
        {
            float best = float.NegativeInfinity;
            int incoming = 0;
            for (int i=0; i<o.count; i++)
            {
                var e = o.threats[i];
                if (e.missile)
                {
                    float dt = Mathf.Clamp(Vector2.Dot(o.origin-e.position, e.velocity) / Mathf.Max(.01f,e.velocity.sqrMagnitude),0,t.anticipation);
                    if ((e.position + e.velocity * dt - o.origin).sqrMagnitude < 1.7f) incoming++;
                    continue;
                }
                float score = Mathf.Lerp(4/(1+e.distance), e.priority,t.peripheralAwareness)
                    + (previous == e.id ? t.hysteresis : 0) + (o.burst ? 1/(1+e.distance) : 0);
                if (score <= best) continue;
                best = score;
                o.focusId = e.id;
                o.defending = e.imminent;
                o.focus = e.position + Vector2.ClampMagnitude(e.velocity * ((now-o.time) + e.distance/o.muzzleSpeed) * t.anticipation, 2.2f);
                o.target = true;
            }
            bool notice = now >= t.objectiveDelay;
            float distance = Vector2.Distance(o.objective,o.origin);
            bool routine = o.collectNeeded && o.carried > 0 && notice;
            utility[(int)PilotAction.Guard] = .4f;
            utility[(int)PilotAction.Intercept] = o.target ? t.offense * (.63f + (o.sacrifice ? .36f : 0) + (o.boss ? .14f : 0)) : 0;
            utility[(int)PilotAction.Orbit] = o.target && o.nearest < t.spacing ? .82f * t.safety : 0;
            utility[(int)PilotAction.Evade] = (o.escape || incoming > 0) ? t.safety *
                (1.1f + .45f * (1-o.health) + .4f*o.load + .5f*incoming) : 0;
            utility[(int)PilotAction.Gather] = o.collect && o.collectNeeded && notice ?
                t.objective * ((o.carried < t.depositAt ? .86f : .46f) + .45f / (1 + o.collectionDistance) + t.greed * .22f) : 0;
            utility[(int)PilotAction.Deliver] = routine ? t.objective * (.5f +
                Mathf.Min(1f,o.carried/(float)t.depositAt) + (o.escort || o.coreHP < 3 || !o.collect ? .42f : 0) +
                (o.delivering || distance < 1.5f ? 1.1f : 0)) : 0;
            utility[(int)PilotAction.Heart] = o.exposed && notice ? 2.25f * t.objective : 0;
            utility[(int)PilotAction.Explore] = o.interact || o.search ? 2.1f * t.objective : 0;
            utility[(int)PilotAction.Scavenge] = o.checking ? 6 :
                o.optional && !o.interact && !o.escape && notice && !o.exposed && o.coreHP>2 && o.near==0 && !o.target ?
                    .68f+t.greed/(.8f+Vector2.Distance(o.loot,o.origin)) : 0;
            utility[(int)PilotAction.Exit] = o.extracting ? 10 : 0;
            utility[(int)PilotAction.Recover] = now < recovery ? 4 : 0;
            int chosen = (int)Action;
            float top = utility[chosen] > 0 ? utility[chosen] + t.hysteresis : 0;
            for (int i=0; i<utility.Length; i++)
                if (utility[i] > top) { chosen = i; top = utility[i]; }
            if (now < reconsider && utility[(int)Action] > 0 && top < 1.7f) chosen = (int)Action;
            if ((int)Action != chosen)
            {
                Action = (PilotAction)chosen;
                reconsider = now + t.commit;
            }
            bool switched = o.target && previous != o.focusId;
            previous = o.target ? o.focusId : 0;
            Goal = o.objective;
            switch (Action)
            {
                case PilotAction.Evade:
                    Reason = o.defending ? "Esquivar cobrindo a Fornalha" : incoming>0 ? "Projétil em rota de colisão" : "Pouco espaço";
                    if(o.defending)Goal=o.defend;
                    break;
                case PilotAction.Orbit: Reason = "Manter distância"; break;
                case PilotAction.Intercept: Reason = "Ameaça prioritária"; Goal = o.focus; break;
                case PilotAction.Gather: Reason = "Alma ao alcance"; Goal = o.pickup; break;
                case PilotAction.Deliver: Reason = "Abastecer objetivo"; break;
                case PilotAction.Heart: Reason = "Coração exposto"; o.focus = o.defend; o.target = true; break;
                case PilotAction.Explore: Reason = "Seguir sinal da missão"; break;
                case PilotAction.Exit: Reason = "Ir à extração"; break;
                case PilotAction.Recover: Reason = "Contornar bloqueio"; break;
                case PilotAction.Scavenge:
                    Reason = o.checking ? "Acertar a faixa" : "Investigar o sinal";
                    o.interact=true;
                    Goal=o.objective=o.checking ? o.origin : o.loot;
                    break;
                default: Reason = "Proteger a área"; break;
            }
            human.React(o,switched,now,Action);
        }
    }

    // Perception lag, task switching and motor error are sampled independently.
    internal sealed class AIHumanization
    {
        private readonly System.Random rng;
        private readonly PilotTuning t;
        private float nextError, stopUntil, delayUntil, bias;
        internal bool PauseMovement(float now) => now < stopUntil;
        internal bool Hesitates(float now) => now < delayUntil;
        internal float Error { get; private set; }
        internal float Reaction { get; private set; }
        internal float Side { get; private set; }
        internal float Roll() => (float)rng.NextDouble();
        internal AIHumanization(PilotTuning config, int seed)
        {
            t = config;
            rng = new System.Random(seed);
            Side = Roll() < .5f ? -1 : 1;
        }
        internal void Reverse() => Side *= -1;
        internal float Delay() => Mathf.Lerp(t.reactionSeconds.x,t.reactionSeconds.y,Roll());
        internal void React(Observation o,bool switched,float now,PilotAction action)
        {
            Reaction = now - o.time;
            if (switched || now >= nextError)
            {
                float pressure = t.pressureError * o.load;
                float angular = Mathf.Lerp(t.errorDegrees.x,t.errorDegrees.y, Roll()) * (1 + pressure);
                bias = Mathf.Lerp(bias,(Roll() < .5f ? 1 : -1)*angular,switched ? 1 : .64f);
                nextError = now + Mathf.Max(.11f,t.commit*.8f);
                if (o.target && (switched || o.escape || pressure > .19f))
                {
                    if (Roll() < t.stopToAim + pressure * .24f) stopUntil = now + Delay() * .82f;
                    if (Roll() < t.hesitation + pressure * .42f) delayUntil = now + Delay() * .66f;
                }
            }
            Error = bias;
            if (action == PilotAction.Exit) { stopUntil = delayUntil = 0; }
        }
    }
}
#endif
