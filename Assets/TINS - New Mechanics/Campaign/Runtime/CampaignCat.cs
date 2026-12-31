using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // The sprite rows run from top to bottom. Each frame is anchored at the paws.
    internal sealed class CampaignCat
    {
        internal enum Pose { Idle, Idle2, Clean, Clean2, Walk, Run, Sleep, Paw, Jump, Hiss }
        private static readonly int[] First = { 0, 4, 8, 12, 16, 24, 32, 36, 42, 49, 57 };
        private static readonly float[] Fps = { 4, 4, 6, 6, 10, 14, 3, 10, 10, 9 };
        private readonly Sprite[] frames;
        private readonly SpriteRenderer body;
        private readonly TMP_Text hud;
        private readonly string action;
        internal CampaignPlanetProgress Resident { get; set; }
        private Image prompt;
        private SpriteRenderer[] hearts;
        private float affection, elapsed;
        private Pose pose;

        internal Transform Transform => body.transform;
        internal Vector2 Position => Transform.position;
        internal bool Happy => affection > 0f;

        internal bool FinishedCycle(Pose animation)
        {
            int row = (int)animation;
            return pose == animation && elapsed * Fps[row] >= First[row + 1] - First[row];
        }

        internal CampaignCat(Vector2 position, TMP_Text hud, string action, string coat)
        {
            this.hud = hud;
            this.action = action;
            frames = Resources.LoadAll<Sprite>(coat == "Original" ? "RescueCat" : "CatCoats/" + coat);
            if (frames.Length != First[First.Length - 1]) frames = Resources.LoadAll<Sprite>("RescueCat");
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            body = new GameObject("Gato").AddComponent<SpriteRenderer>();
            body.sortingLayerName = "Player";
            body.sortingOrder = 2;
            body.spriteSortPoint = SpriteSortPoint.Pivot;
            Transform.position = position;
            body.sprite = frames[0];
        }

        internal void Prompt(bool show)
        {
            if (show && hud && !prompt) prompt = CampaignPrompt.Station(hud, Resident == null ? action : action + " · " + Resident.catName);
            if (!show && prompt)
            {
                Object.Destroy(prompt.gameObject);
                prompt = null;
            }
        }

        internal void Face(float dx)
        {
            if (Mathf.Abs(dx) > .04f) body.flipX = dx < 0f;
        }

        internal void Move(Vector2 target, float speed)
        {
            Face(target.x - Position.x);
            Transform.position = Vector2.MoveTowards(Position, target, speed * Time.deltaTime);
        }

        internal void Celebrate()
        {
            affection = 1.3f;
            if (hearts != null) return;
            hearts = new SpriteRenderer[3];
            for (int i = 0; i < hearts.Length; i++)
            {
                var heart = new GameObject("Coração").AddComponent<SpriteRenderer>();
                heart.transform.SetParent(Transform, false);
                heart.sprite = UIChrome.T.heart;
                heart.sortingLayerName = "AbovePlayer";
                heart.sortingOrder = 12 + i;
                heart.enabled = false;
                hearts[i] = heart;
            }
        }

        // The paws leave the ground once. Hold the airborne pose until the hatch closes.
        internal void Embark(float lift)
        {
            if (hearts != null)
                foreach (var heart in hearts) heart.enabled = false;
            int row = (int)Pose.Jump;
            int frame = Mathf.Clamp(Mathf.FloorToInt((lift - .23f) * Fps[row]), 0, 3);
            body.flipX = true;
            body.sprite = frames[First[row] + frame];
        }

        internal void Animate(Pose next)
        {
            if (pose != next) { pose = next; elapsed = 0f; }
            int row = (int)pose;
            int frame = Mathf.FloorToInt(elapsed * Fps[row]) % (First[row + 1] - First[row]);
            body.sprite = frames[First[row] + frame];
            elapsed += Time.deltaTime;
            if (!Happy) return;
            affection = Mathf.Max(0f, affection - Time.deltaTime);
            for (int i = 0; i < hearts.Length; i++)
            {
                float t = Mathf.Clamp01((1.3f - affection - i * .16f) / .95f);
                var heart = hearts[i];
                heart.enabled = t > 0f && t < 1f;
                float drift = (i == 0 ? 0 : i == 1 ? -1 : 1) * (.16f + t * .38f);
                heart.transform.localPosition = new Vector3(drift, .85f + t * 1.05f);
                float pop = Mathf.SmoothStep(0f, 1f, t * 6f);
                heart.transform.localScale = Vector3.one * (.42f * pop / heart.sprite.bounds.size.x);
                heart.color = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - t) * 3f));
            }
        }
    }

    internal sealed class CampaignShipCats
    {
        private const int PetLimit = 5;
        private const float PetWindow = 4f;
        private enum Reaction { Normal, Hissing, Retreating }

        private sealed class Resident
        {
            public CampaignCat cat;
            public int previous = -1;
            public int destination;
            public float rest, lookAtPlayer, shyDelay;
            public int trait, nest;
            public bool greeted;
            public int pets;
            public Reaction reaction;
            public bool CanPet => reaction == Reaction.Normal && !cat.Happy;
        }

        private readonly Transform player;
        internal Transform Partner { get; set; }
        private Vector2 Closest(Vector2 point)
        {
            Vector2 p1 = player.position;
            return Partner && ((Vector2)Partner.position - point).sqrMagnitude < (p1 - point).sqrMagnitude
                ? (Vector2)Partner.position : p1;
        }
        private readonly Vector2 home;
        private readonly CampaignProfile profile;
        private readonly System.Collections.Generic.List<Resident> residents = new();
        // Offsets from the cabin aisle. Keep the three station approaches clear.
        private static readonly Vector2[] Stops =
        {
            new(3.6f, 0f), new(-3.6f, 0f), new(-6.4f, -.45f), new(6.4f, -.45f),
            new(-3.6f, 2.65f), new(3.6f, 2.65f),
            new(-5.8f, -2.55f), new(-1.6f, -2.15f), new(1.6f, -2.15f), new(5.8f, -2.55f),
            new(0f, -.25f), new(-3.7f, -2.9f), new(3.7f, -2.9f), new(4.78f, 0f)
        };

        internal CampaignShipCats(CampaignProfile profile, Transform player, TMP_Text hud, Vector2 home)
        {
            this.player = player;
            this.home = home;
            this.profile = profile;
            foreach (var progress in profile.planetProgress)
            {
                if (progress == null || !progress.rescued) continue;
                int slot = residents.Count;
                if (slot >= Stops.Length) break;
                profile.NameCat(progress);
                int bed=slot==1 ? 13 : slot;
                var cat = new CampaignCat(home + Stops[bed], hud, CampaignText.Get("cat.pet.cat"), progress.catCoat) { Resident = progress };
                cat.Animate(CampaignCat.Pose.Sleep);
                residents.Add(new Resident { cat=cat, destination=bed, nest=bed, trait=progress.personality,
                    rest=slot<=1 ? 5.5f : 2f + slot*.85f });
            }
        }

        private static bool TooClose(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 path = end - start;
            float t = Mathf.Clamp01(Vector2.Dot(point - start, path) / Mathf.Max(.0001f, path.sqrMagnitude));
            return (point - start - t * path).sqrMagnitude < 1.35f * 1.35f;
        }

        // Reserve the remaining segment, including pauses for petting. A sleeping cat reserves a point.
        private bool ClearPath(Resident mover, Vector2 goal, Resident partner = null)
        {
            Vector2 start = mover.cat.Position;
            foreach (var other in residents)
            {
                if (other == mover || other == partner || other == chaser) continue;
                // A playing pair reserves the entire path, including the return chase.
                Vector2 a = other == runner ? home + Stops[chaser.destination] : other.cat.Position;
                Vector2 b = home + Stops[other.destination];
                if (TooClose(a, start, goal) || TooClose(b, start, goal) ||
                    TooClose(start, a, b) || TooClose(goal, a, b)) return false;

                Vector2 n = Vector2.Perpendicular(goal - start);
                Vector2 m = Vector2.Perpendicular(b - a);
                if (Vector2.Dot(a - start, n) * Vector2.Dot(b - start, n) < 0f &&
                    Vector2.Dot(start - a, m) * Vector2.Dot(goal - a, m) < 0f) return false;
            }
            return true;
        }

        private enum PlayPhase { Approach, Paw, Chase }
        private const float PlayGap = 1.4f;
        private Resident runner, chaser;
        private PlayPhase playPhase;
        private int runsLeft;
        private float playDelay = 1.6f;

        private bool ReadyToPlay(Resident resident) =>
            !resident.cat.Resident.away && resident.cat.Resident.post==0 && resident.cat.Resident.recovery<=0 && resident.rest > 0f && resident.CanPet && resident.lookAtPlayer <= 0f &&
            (resident.cat.Position - Closest(resident.cat.Position)).sqrMagnitude > 2.2f * 2.2f;

        private void TryStartPlay()
        {
            // Pick an unobstructed stretch between two idle cats, away from the player.
            playDelay = Random.Range(1f, 2f);
            int pairs = 0;
            Resident first = null, second = null;
            for (int i = 0; i < residents.Count; i++)
            {
                var a = residents[i];
                if (!ReadyToPlay(a)) continue;
                for (int j = i + 1; j < residents.Count; j++)
                {
                    var b = residents[j];
                    if (!ReadyToPlay(b)) continue;
                    Vector2 start = a.cat.Position, end = b.cat.Position;
                    float length = Vector2.Distance(start, end);
                    if (length < 3.8f || length > 7.5f || TooClose(player.position, start, end) || (Partner && TooClose(Partner.position, start, end))) continue;
                    if (!ClearPath(a,end,b)) continue;
                    int weight=a.trait==4 || b.trait==4 ? 4:1;
                    pairs+=weight;
                    if (Random.Range(0,pairs)>=weight) continue;
                    first = a;
                    second = b;
                }
            }
            if (first == null) return;
            (runner, chaser) = Random.value < .5f ? (first, second) : (second, first);
            playPhase = PlayPhase.Approach;
            runsLeft = Random.Range(1, 3);
        }

        private void EndPlay()
        {
            // Each cat can walk back to its own stop, even after a pet interrupts the game.
            runner.rest = chaser.rest = 0f;
            runner = chaser = null;
            playDelay = Random.Range(14f, 26f);
        }

        private void UpdatePlay(Resident nearest)
        {
            if (runner == null)
            {
                playDelay -= Time.deltaTime;
                if (playDelay <= 0f) TryStartPlay();
                if (runner == null) return;
            }
            if (nearest == runner || nearest == chaser)
            {
                EndPlay();
                return;
            }

            var lead = runner.cat;
            var tail = chaser.cat;
            Vector2 finish = home + Stops[runner.destination];
            Vector2 direction = (finish - tail.Position).normalized;
            if (playPhase == PlayPhase.Approach)
            {
                Vector2 meeting = tail.Position + direction * PlayGap;
                lead.Move(meeting, 3.2f);
                lead.Animate(CampaignCat.Pose.Walk);
                tail.Face(lead.Position.x - tail.Position.x);
                tail.Animate(CampaignCat.Pose.Idle2);
                if (lead.Position == meeting) playPhase = PlayPhase.Paw;
            }
            else if (playPhase == PlayPhase.Paw)
            {
                lead.Face(tail.Position.x - lead.Position.x);
                tail.Face(lead.Position.x - tail.Position.x);
                lead.Animate(CampaignCat.Pose.Paw);
                tail.Animate(CampaignCat.Pose.Paw);
                if (lead.FinishedCycle(CampaignCat.Pose.Paw)) playPhase = PlayPhase.Chase;
            }
            else
            {
                lead.Move(finish, 5f);
                tail.Move(lead.Position - direction * PlayGap, 5.2f);
                lead.Animate(CampaignCat.Pose.Run);
                tail.Animate(CampaignCat.Pose.Run);
                if (lead.Position != finish) return;
                if (--runsLeft == 0) EndPlay();
                else
                {
                    (runner, chaser) = (chaser, runner);
                    playPhase = PlayPhase.Paw;
                }
            }
        }

        private void ChooseDestination(Resident mover)
        {
            int choice = -1, candidates = 0;
            for (int i = 0; i < Stops.Length; i++)
            {
                if (i == mover.destination || i == mover.previous) continue;
                Vector2 step = Stops[i] - Stops[mover.destination];
                if (step.sqrMagnitude > 49f || Mathf.Abs(step.y) < 1f || !ClearPath(mover, home + Stops[i])) continue;
                if (mover.trait==6 && i==mover.nest) { choice=i; break; }
                int weight=mover.trait==5 && (i==4 || i==5 || i==2 || i==3) ? 6:1;
                candidates+=weight;
                if (Random.Range(0,candidates)<weight) choice=i;
            }
            if (choice < 0)
            {
                mover.previous = -1;
                mover.rest = Random.Range(1f, 2f);
                return;
            }
            mover.previous = mover.destination;
            mover.destination = choice;
        }

        // Prefer a short dash away from the player, keeping other cats' routes free.
        private bool TryChooseRetreat(Resident resident)
        {
            Vector2 start = resident.cat.Position;
            Vector2 away = (start - Closest(start)).normalized;
            float best = float.NegativeInfinity;
            int choice = -1;
            for (int i = 0; i < Stops.Length; i++)
            {
                Vector2 goal = home + Stops[i];
                Vector2 step = goal - start;
                float distance = step.magnitude;
                if (distance < 1.5f || distance > 7f || (goal - Closest(goal)).sqrMagnitude < 4f)
                    continue;
                float score = 3f * Vector2.Dot(away, step / distance) - Mathf.Abs(distance - 4f);
                if (score <= best || !ClearPath(resident, goal)) continue;
                best = score;
                choice = i;
            }
            if (choice < 0) return false;
            resident.previous = resident.destination;
            resident.destination = choice;
            return true;
        }

        private Resident Nearest(Transform visitor)
        {
            Resident nearest = null;
            float best = 1.25f * 1.25f;
            foreach (var resident in residents)
            {
                if(resident.cat.Resident.away)continue;
                float distance = ((Vector2)visitor.position - resident.cat.Position).sqrMagnitude;
                if (distance > best) continue;
                best = distance;
                nearest = resident;
            }
            return nearest;
        }

        internal void Tick(bool active, bool nearStation)
        {
            var nearest = active && !nearStation ? Nearest(player) : null;
            var partner = active && Partner ? Nearest(Partner) : null;
            if (active && Time.timeScale > 0f && residents.Count > 1) UpdatePlay(nearest);
            foreach (var resident in residents)
            {
                var record=resident.cat.Resident;
                var actor=resident.cat;
                actor.Transform.gameObject.SetActive(!record.away);
                if(record.away || record.recovery>0 || record.post>0)
                {
                    if(resident==runner||resident==chaser)EndPlay();
                    actor.Prompt(!record.away && active && (resident==nearest || resident==partner));
                    if(record.away)continue;
                    Vector2 point=record.recovery>0?home+Stops[resident.nest]:home+ShipFittings.Post(record.post);
                    if(Vector2.Distance(point,actor.Position)>.12f){actor.Move(point,2f);actor.Animate(CampaignCat.Pose.Walk);}
                    else actor.Animate(record.recovery>0?CampaignCat.Pose.Sleep:CampaignCat.Pose.Paw);
                    continue;
                }
                if(profile.cabinFurniture!=0 && resident.rest>1f && resident.lookAtPlayer<=0 && resident!=runner && resident!=chaser)
                {
                    int item=(resident.nest+(int)(Time.time/9))%7;
                    if(profile.Owns(item) && Time.time%9<4f)
                    {
                        var point=home+new Vector2(-3.2f+item*1.08f,-3.75f);
                        if(ClearPath(resident,point))
                        {
                            if(Vector2.Distance(point,actor.Position)>.15f){actor.Move(point,2f);actor.Animate(CampaignCat.Pose.Walk);}
                            else actor.Animate(item==0||item==6?CampaignCat.Pose.Sleep:CampaignCat.Pose.Paw);
                            continue;
                        }
                    }
                }
                bool close = resident == nearest || resident == partner;
                resident.cat.Prompt(close && resident.CanPet);
                if (!active || Time.timeScale <= 0f) continue;
                if (!close) resident.pets = 0;
                if (resident != runner && resident != chaser) UpdateResident(resident, close);
            }
        }

        private void UpdateResident(Resident resident, bool close)
        {
            var cat = resident.cat;
            Vector2 delta = Closest(cat.Position) - cat.Position;
            if (resident.reaction == Reaction.Hissing)
            {
                cat.Face(delta.x);
                // Hold the last frame if the other cats are still crossing the escape route.
                if (!cat.FinishedCycle(CampaignCat.Pose.Hiss)) cat.Animate(CampaignCat.Pose.Hiss);
                else if (TryChooseRetreat(resident))
                    resident.reaction = Reaction.Retreating;
                return;
            }
            if (resident.reaction == Reaction.Retreating)
            {
                Travel(resident);
                return;
            }

            if (resident.trait==3 && !cat.Happy && delta.magnitude<1.9f && Time.time>resident.shyDelay)
            {
                resident.shyDelay=Time.time+12;
                if(TryChooseRetreat(resident)){resident.reaction=Reaction.Retreating;return;}
            }
            if (resident.trait==1 && !close && !cat.Happy && delta.magnitude>1.8f)
            {
                Vector2 target=Closest(cat.Position)-home-delta.normalized*1.4f;
                target.x=Mathf.Clamp(target.x,-6.35f,6.35f);
                target.y=Mathf.Clamp(target.y,-2.7f,.25f);
                target+=home;
                if ((cat.Position-target).sqrMagnitude>.12f && ClearPath(resident,target))
                {
                    cat.Move(target,2.5f);
                    cat.Animate(CampaignCat.Pose.Walk);
                    return;
                }
            }
            if (delta.magnitude > 3f) resident.greeted = false;
            if (!resident.greeted && delta.magnitude < 2.2f)
            {
                resident.greeted = true;
                resident.lookAtPlayer = Mathf.Max(resident.lookAtPlayer, 2.5f);
                CampaignAudio.Meow(.32f, interval: 3f);
            }
            resident.lookAtPlayer -= Time.deltaTime;
            if (resident.lookAtPlayer <= 0f) resident.pets = 0;
            if ((close && resident.lookAtPlayer > 0f) || cat.Happy)
            {
                cat.Face(delta.x);
                cat.Animate(cat.Happy ? CampaignCat.Pose.Paw : CampaignCat.Pose.Idle2);
            }
            else if (resident.rest > 0f)
            {
                resident.rest -= Time.deltaTime;
                if (resident.rest <= 0f) ChooseDestination(resident);
                cat.Animate(resident.rest < 1.25f ? CampaignCat.Pose.Clean : CampaignCat.Pose.Sleep);
            }
            else Travel(resident);
        }

        private void Travel(Resident resident)
        {
            bool run = resident.reaction == Reaction.Retreating;
            Vector2 goal = home + Stops[resident.destination];
            resident.cat.Move(goal, run ? 4.5f : 1.8f);
            resident.cat.Animate(run ? CampaignCat.Pose.Run : CampaignCat.Pose.Walk);
            if (resident.cat.Position != goal) return;
            resident.reaction = Reaction.Normal;
            resident.rest = resident.trait==2 ? Random.Range(16f,26f) : Random.Range(4.5f,8f);
        }

        internal void TryPet(Transform visitor = null)
        {
            var resident = Nearest(visitor ? visitor : player);
            if (resident == null || !resident.CanPet || Time.timeScale <= 0f) return;
            if (resident == runner || resident == chaser) EndPlay();
            var cat = resident.cat;
            cat.Prompt(false);
            if(resident.pets==0 && cat.Resident.recovery>0)cat.Resident.recovery=Mathf.Max(0,cat.Resident.recovery-10);
            if (++resident.pets >= PetLimit)
            {
                resident.pets = 0;
                resident.lookAtPlayer = 0f;
                resident.reaction = Reaction.Hissing;
                profile.achievements.Reach(CampaignAchievements.Hiss, 1);
                if (profile.achievements.HasNew) profile.Save();
                CampaignAudio.Play(CampaignSound.CatHiss, .32f, .025f);
                return;
            }
            resident.lookAtPlayer = PetWindow;
            cat.Celebrate();
            CampaignAudio.Play(CampaignSound.CatPurr, .95f, .025f);
        }
    }
}
