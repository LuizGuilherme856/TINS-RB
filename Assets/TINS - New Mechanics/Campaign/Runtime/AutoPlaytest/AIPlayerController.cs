#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using UnityEngine;

namespace TINS.Campaign
{
    internal sealed class AIAiming
    {
        private readonly PilotTuning t;
        private float angle, nextPress, nextFlash, nextInteract, nextDash, nextReload;
        private AvenueButtons previous;
        internal Vector2 Aim { get; private set; } = Vector2.right;
        internal AIAiming(PilotTuning config) => t = config;
        internal AvenueCommands Execute(Observation o, AIMovement move, AIHumanization h, Vector2 origin, float now, float dt)
        {
            Vector2 delta = o.target ? o.focus - origin : o.search ?
                new Vector2(Mathf.Cos(now*2), Mathf.Sin(now*2)) : move.Direction;
            float desired = Mathf.Atan2(delta.y,delta.x) * Mathf.Rad2Deg;
            angle = Mathf.MoveTowardsAngle(angle,desired + (o.target ? h.Error : 0),dt * t.turnDegrees);
            Aim = new Vector2(Mathf.Cos(angle*Mathf.Deg2Rad),Mathf.Sin(angle*Mathf.Deg2Rad));
            float miss = Mathf.Abs(Mathf.DeltaAngle(angle,desired));
            AvenueButtons pressed = 0, held = 0;
            if (o.checking)
            {
                float predicted=o.marker+o.markerSpeed*(now-o.time)*t.anticipation;
                if(predicted>=o.goalMarker && now>=nextInteract)
                {
                    pressed|=AvenueButtons.Interact;
                    nextInteract=now+.45f;
                }
            }
            else if (o.interact && Vector2.Distance(origin,o.objective)<1.25f)
            {
                if(!o.optional)held |= AvenueButtons.Interact;
                if (now >= nextInteract) { pressed |= AvenueButtons.Interact; nextInteract = now + .35f; }
            }
            if (!h.Hesitates(now) && !o.extracting && !o.checking)
            {
                if (o.target && miss <= t.errorDegrees.y+7 && delta.magnitude <= o.range && o.rounds>0)
                {
                    held |= AvenueButtons.Fire;
                    if (now >= nextPress) { pressed |= AvenueButtons.Fire; nextPress = now + t.triggerInterval; }
                }
                else if (o.rounds==0 || o.reload && !o.target)
                {
                    if (now>=nextReload) { pressed |= AvenueButtons.Reload; nextReload = now+.8f; }
                }
                if (o.flash && now>=nextFlash && (o.target && miss < 32 || o.search))
                {
                    bool use = o.search || o.near>=2 || o.boss || o.escape || o.defending;
                    if (o.perfect || o.charges>0 && (use || h.Roll() < (1-t.flashDiscipline)*dt) && !o.exposed)
                    {
                        pressed |= AvenueButtons.Flash;
                        nextFlash = now + .38f + t.flashDiscipline*.3f;
                    }
                }
                if (o.escape && now>=nextDash && move.Direction!=Vector2.zero)
                {
                    pressed |= AvenueButtons.Dash;
                    nextDash = now + 1 + t.commit;
                }
            }
            pressed |= held & ~previous;
            previous = held;
            return new AvenueCommands(move.Direction,Aim,pressed,held);
        }
    }

    // An alternate seat source. FixedUpdate, weapon timers, reload, flash and interactions stay in game code.
    internal sealed class AIPlayerController : IAvenueInput
    {
        private readonly Observation[] samples;
        private readonly PilotTuning profile;
        private readonly AIPerception perception;
        internal readonly AIHumanization Human;
        internal readonly AIDecisionMaking Brain;
        internal readonly AIMovement Move;
        internal readonly AIAiming Aiming;
        internal Observation Current { get; private set; }
        private int cursor, pending;
        private float clock, nextScan, nextDecision, lastDecision;
        private readonly PlayerInputHandler seat;
        internal Vector2 Position => seat ? seat.transform.position : Vector3.zero;
        internal bool CanMove => seat && seat.MovementInputEnabled;
        public bool Connected => seat != null;
        internal AIPlayerController(CampaignMissionRuntime run, PilotTuning config, int seed)
        {
            profile = config;
            seat = run.SpawnPlayer.GetComponent<PlayerInputHandler>();
            perception = new AIPerception(run,config);
            Human = new AIHumanization(config,seed);
            Brain = new AIDecisionMaking(config);
            Move = new AIMovement(config);
            Aiming = new AIAiming(config);
            samples = new Observation[Mathf.CeilToInt(Mathf.Max(config.reactionSeconds.x,config.reactionSeconds.y) / config.scanInterval) + 5];
            for (int i=0;i<samples.Length;i++) samples[i] = new Observation();
            seat.UseSeatInput(true);
        }

        internal void Tick()
        {
            if (!seat) return;
            seat.ApplySeatInput(CanMove && Time.timeScale>0 && !CampaignJourneyPopup.IsOpen ?
                Read(seat.transform.position) : default);
        }
        public AvenueCommands Read(Vector2 origin)
        {
            float dt = Time.deltaTime;
            clock += dt;
            if (clock >= nextScan && pending < samples.Length-2)
            {
                int i = (cursor+pending) % samples.Length;
                var sample = samples[i];
                perception.Sense(sample,clock,Aiming.Aim);
                sample.ready = clock + Human.Delay();
                pending++;
                nextScan = clock+profile.scanInterval-.0001f;
            }
            if (clock >= nextDecision && pending>0 && samples[cursor].ready<=clock)
            {
                do
                {
                    Current = samples[cursor];
                    cursor = (cursor+1) % samples.Length;
                    pending--;
                } while (pending>0 && samples[cursor].ready<=clock);
                Brain.Choose(Current,clock,Move.RecoveryUntil,Human);
                Move.Plan(Current,Brain,Human,clock,clock-lastDecision,origin);
                lastDecision = clock;
                nextDecision = clock + 1f/profile.decisionsPerSecond - .0001f;
            }
            if (Current == null) return default;
            return Aiming.Execute(Current,Move,Human,origin,clock,dt);
        }
        public void Dispose()
        {
            if (seat) seat.ApplySeatInput(default);
        }
    }
}
#endif
