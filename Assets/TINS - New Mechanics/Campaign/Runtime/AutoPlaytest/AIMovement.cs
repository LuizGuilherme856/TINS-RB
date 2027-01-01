#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using UnityEngine;

namespace TINS.Campaign
{
    internal sealed class AIMovement
    {
        private readonly PilotTuning tuning;
        private readonly Vector2[] exits;
        internal readonly float[] scores;
        internal Vector2 Direction { get; private set; }
        internal Vector2 Exit(int i) => exits[i];
        private float stall, recovery;
        private Vector2 last;
        internal float RecoveryUntil => recovery;
        internal int Recoveries { get; private set; }
        private readonly RaycastHit2D[] wallHit = new RaycastHit2D[1];
        private readonly ContactFilter2D walls = new() { useLayerMask = true, layerMask = AIPerception.Walls, useTriggers = false };
        internal AIMovement(PilotTuning settings)
        {
            tuning = settings;
            scores = new float[tuning.exits];
            exits = new Vector2[scores.Length];
            for (int i=0;i<exits.Length;i++)
            {
                float a = i * Mathf.PI * 2 / exits.Length;
                exits[i] = new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            }
        }
        internal void Plan(Observation o, AIDecisionMaking brain, AIHumanization human, float now, float dt, Vector2 position)
        {
            if (Direction.sqrMagnitude > .15f && (position-last).sqrMagnitude < .035f)
            {
                stall += dt;
                if (stall >= tuning.stuckSeconds)
                {
                    human.Reverse();
                    recovery = now + .8f;
                    Recoveries++;
                    last = position;
                    stall = 0;
                }
            }
            else { stall = 0; last = position; }
            var delta = brain.Goal-position;
            var goal = delta.normalized;
            bool near = delta.sqrMagnitude < .72f;
            var cross = new Vector2(-goal.y,goal.x)*human.Side;
            float space = Mathf.Min(tuning.spacing, Mathf.Max(1,o.range*.65f));
            Vector2 preferred = goal;
            bool evade = brain.Action == PilotAction.Evade;
            switch (brain.Action)
            {
                case PilotAction.Recover: preferred = cross - goal * .45f; break;
                case PilotAction.Scavenge:
                    if(o.checking || near){Direction=Vector2.zero;return;}
                    break;
                case PilotAction.Exit:
                case PilotAction.Deliver:
                    if (near) { Direction = Vector2.zero; return; }
                    break;
                case PilotAction.Explore:
                    if (o.search) preferred = cross + goal * (delta.magnitude-5)*.48f;
                    else if (near) { Direction = Vector2.zero; return; }
                    break;
                case PilotAction.Intercept:
                case PilotAction.Heart:
                    preferred = goal*Mathf.Clamp(delta.magnitude - space,-1,1) + cross * (o.sacrifice ? .29f : .54f);
                    break;
                case PilotAction.Orbit:
                    var v = (o.focus - position).normalized;
                    preferred = new Vector2(-v.y,v.x)*human.Side - v*.45f;
                    break;
                case PilotAction.Evade:
                    preferred = o.defending ? cross*.65f + goal*Mathf.Clamp((delta.magnitude-space)*.6f,-1,1) : goal*.22f;
                    break;
                case PilotAction.Guard:
                    preferred = cross + goal * Mathf.Clamp((delta.magnitude-3)*.6f,-1,1);
                    break;
            }
            if (human.PauseMovement(now) && brain.Action != PilotAction.Recover)
            { Direction = Vector2.zero; return; }

            float best = float.NegativeInfinity;
            var choice = Vector2.zero;
            for (int k=0;k<exits.Length;k++)
            {
                Vector2 u = exits[k];
                float score = Vector2.Dot(preferred,u) + .18f * Vector2.Dot(Direction,u);
                if (Physics2D.CircleCast(position,.32f,u,walls,wallHit,tuning.lookAhead)>0)
                {
                    var hit = wallHit[0];
                    if (hit.distance < .46f) score -= 12;
                    else score -= 1.2f*(1-hit.distance/tuning.lookAhead);
                }
                if (!o.extracting)
                {
                    float risk = 0;
                    for (int j=0;j<o.count;j++)
                    {
                        var e = o.threats[j];
                        Vector2 v = e.velocity - u * 4;
                        float t = Mathf.Clamp(Vector2.Dot(position-e.position,v) / Mathf.Max(.01f,v.sqrMagnitude),.1f,.56f);
                        var nearest = e.position + e.velocity * t * tuning.anticipation - position - u * t * 4;
                        risk += (e.missile ? 2 : e.charging ? 1.25f : .54f) * Mathf.Clamp(e.harm,1,3) / (.27f + nearest.sqrMagnitude);
                    }
                    if (o.danger && Vector2.Distance(position+u*1.7f,o.warning)<2.5f) risk+=3;
                    score -= risk * tuning.safety * (evade ? 2.1f : .58f);
                    if (o.sacrifice && Vector2.Distance(position+u,o.defend)<1.7f) score -= 2;
                }
                scores[k] = score;
                if (score > best) { best=score; choice=u; }
            }
            Direction = choice;
        }
    }
}
#endif
