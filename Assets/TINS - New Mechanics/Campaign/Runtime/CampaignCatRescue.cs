using System.Collections.Generic;
using GraveyardShift.Gameplay;
using TMPro;
using UnityEngine;
using Pose = TINS.Campaign.CampaignCat.Pose;

namespace TINS.Campaign
{
    internal sealed class CampaignCatRescue
    {
        private const float Reach = 1.05f;
        private const float StandGround = 2.8f;
        private readonly CampaignCat cat;
        private readonly CampaignMissionRuntime mission;
        private readonly SkillCheckBar timing;
        private readonly Collider2D[] threats = new Collider2D[24];
        private readonly ContactFilter2D enemies;
        private readonly Queue<Vector2> trail = new();
        private Vector2 lastStep, flight;
        private float nextDecision, retryAt, unattended;
        private bool defensive, checking;
        private int startedFrame;
        private int pressedFrame = -1;

        private Vector2 Player => mission.SpawnPlayer.position;
        private Vector2 Core => mission.TowerLight.transform.position;
        private bool InReach => Vector2.Distance(Player, cat.Position) <= Reach;
        internal Vector2 Position => cat.Position;
        internal string Coat { get; }
        internal float FoundAt {get;private set;}=float.PositiveInfinity;
        internal int Attempts {get;private set;}
        internal bool Befriended { get; private set; }

        internal CampaignCatRescue(CampaignMissionRuntime mission, TMP_Text hud, SkillCheckBar timing, string coat, bool search = false)
        {
            Coat = coat;
            this.mission = mission;
            this.timing = timing;
            enemies = new ContactFilter2D
            {
                useTriggers = true, useLayerMask = true,
                layerMask = LayerMask.GetMask("Enemy/DefaultEnemy", "GhostEnemy", "Enemy/CantTouchEnemies")
            };
            this.search = search;
            float phase = search ? Random.Range(0f, 2f * Mathf.PI) : 0;
            Vector2 start = Core;
            for (int i = 0; i < 16; i++)
            {
                float angle = phase + i * Mathf.PI / 8f;
                Vector2 point = Core + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (search ? 13f : 6f);
                if (Walkable(point) && Vector2.Distance(point, Player) > 4f)
                {
                    start = point;
                    break;
                }
            }
            cat = new CampaignCat(start, hud, CampaignText.Get("cat.rescue.rescue.cat"), coat);
            timing.ResultResolved += OnResult;
        }

        private readonly bool search;
        private bool Walkable(Vector2 point) =>
            (search ? Vector2.Distance(point, Core) < 18f : Vector2.Distance(point, Core) < Mathf.Min(8f, mission.EnemySpawnBoundary - .8f)) &&
            (mission.CityRoutes == null || mission.CityRoutes.CanSpawn(point));

        // Stay in the reachable streets around the tower. Pick a side when a direct escape is blocked.
        private void Flee()
        {
            if (Time.time >= nextDecision)
            {
                nextDecision = Time.time + .14f;
                Vector2 inward = Core - cat.Position;
                Vector2 away = Vector2.zero;
                int count = Physics2D.OverlapCircle(cat.Position, 5f, enemies, threats);
                for (int i = 0; i < count; i++)
                {
                    Vector2 offset = cat.Position - (Vector2)threats[i].bounds.center;
                    away += offset.normalized / Mathf.Max(.2f, offset.sqrMagnitude);
                }
                Vector2 preferred = away.sqrMagnitude > .001f
                    ? away.normalized
                    : (Vector2.Perpendicular(inward.normalized) + inward.normalized * (inward.magnitude - (search ? 13f : 4.8f))).normalized;
                flight = Vector2.zero;
                float best = float.NegativeInfinity;
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * Mathf.PI / 6f;
                    Vector2 candidate = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Vector2 next = cat.Position + candidate * .8f;
                    if (!Walkable(next)) continue;
                    float score = Vector2.Dot(candidate, preferred);
                    if (Vector2.Distance(Core, next) < (search ? 9f : 2f)) score -= 2f;
                    if (score <= best) continue;
                    best = score;
                    flight = candidate;
                }
            }
            cat.Move(cat.Position + flight, 3.1f);
            cat.Animate(flight == Vector2.zero ? Pose.Idle : Pose.Run);
        }

        internal bool Tick(bool cacheBusy)
        {
            if (!cat.Transform.gameObject.activeSelf || mission.Boarding || Time.timeScale <= 0f || CampaignJourneyPopup.IsOpen) return false;
            if (Befriended)
            {
                Follow();
                return false;
            }
            if (mission.IsResolved) return false;
            if (Attempts == 0 && !checking && !cacheBusy && !mission.Duo &&
                !mission.Profile.HasJourneyHint("cat-rescue") && (unattended += Time.deltaTime) >= 30f &&
                CampaignJourneyPopup.Show(mission.Profile, "cat-rescue", target: cat.Transform)) return true;
            float distance = Vector2.Distance(Player, cat.Position);
            if (!defensive && distance <= StandGround)
            {
                defensive = true;
                FoundAt=Mathf.Min(FoundAt,mission.Elapsed);
                CampaignAudio.Play(CampaignSound.CatHiss, .26f, .025f, interval: 2.5f);
            }
            else if (distance > StandGround + .7f) defensive = false;

            if (defensive)
            {
                cat.Face(Player.x - cat.Position.x);
                cat.Animate(Pose.Hiss);
            }
            else Flee();

            if (checking)
            {
                if (distance > Reach + .35f) CancelCheck();
                else if (timing.CurrentMarkerPosition >= 1f || (Time.frameCount > startedFrame && CampaignResourceCaches.ConfirmWithSpace)) timing.ResolveSkillCheck();
            }
            if (retryAt > 0f && Time.time >= retryAt)
            {
                timing.HideUntilStarted();
                retryAt = 0f;
            }
            bool canRescue = !cacheBusy && !Befriended && InReach;
            cat.Prompt(canRescue && !checking && retryAt == 0f);
            return canRescue || checking || retryAt > 0f;
        }

        internal bool TryInteract()
        {
            if (pressedFrame == Time.frameCount || retryAt > 0f) return true;
            if (Befriended || (!checking && !InReach)) return false;
            pressedFrame = Time.frameCount;
            if (checking)
            {
                if (Vector2.Distance(Player, cat.Position) <= Reach + .35f) timing.ResolveSkillCheck();
                else CancelCheck();
            }
            else
            {
                cat.Prompt(false);
                checking = true;
                Attempts++;
                FoundAt=Mathf.Min(FoundAt,mission.Elapsed);
                startedFrame = Time.frameCount;
                CampaignAudio.Play(CampaignSound.Timing, .12f, .02f, pitch: 1.12f);
                timing.BeginSkillCheckAt(Random.Range(.35f, .8f), 1.5f);
            }
            return true;
        }

#if TINS_AUTOMATED
        internal void VerifyPet()=>OnResult(new SkillCheckBar.SkillCheckResult{hitTarget=true,accuracy=1});
#endif
        private void OnResult(SkillCheckBar.SkillCheckResult result)
        {
            if (!checking) return;
            checking = false;
            CampaignAudio.Stop(CampaignSound.Timing);
            if (!result.hitTarget)
            {
                retryAt = Time.time + .8f;
                CampaignAudio.Play(CampaignSound.CatHiss, .2f, .03f);
                return;
            }

            timing.HideUntilStarted();
            Befriended = true;
            lastStep = Player;
            cat.Celebrate();
            CampaignAudio.Play(CampaignSound.MaterialsTotal, .42f, pitch: 1.22f);
            CampaignAudio.Meow(.35f);
        }

        // Trace the player's path so the cat follows around buildings and corners.
        private void Follow()
        {
            if (Vector2.Distance(Player, lastStep) >= .25f)
            {
                lastStep = Player;
                trail.Enqueue(lastStep);
            }
            while (trail.Count > 0 && Vector2.Distance(cat.Position, trail.Peek()) < .1f) trail.Dequeue();
            if (trail.Count > 0 && (trail.Count > 5 || Vector2.Distance(Player, cat.Position) > 1f))
            {
                cat.Move(trail.Peek(), Mathf.Max(6f, trail.Count * 1.5f));
                cat.Animate(Pose.Run);
            }
            else
            {
                cat.Face(Player.x - cat.Position.x);
                cat.Animate(cat.Happy ? Pose.Paw : Pose.Idle);
            }
        }

        private void CancelCheck()
        {
            checking = false;
            timing.HideUntilStarted();
            CampaignAudio.Stop(CampaignSound.Timing);
        }

        internal void Finish(bool success)
        {
            timing.ResultResolved -= OnResult;
            if (checking || retryAt > 0f) CancelCheck();
            cat.Prompt(false);
            if (!success || !Befriended) cat.Transform.gameObject.SetActive(false);
        }

        internal Transform Board()
        {
            if (!Befriended) return null;
            cat.Animate(Pose.Jump);
            var sprite = cat.Transform.GetComponent<SpriteRenderer>();
            sprite.sortingLayerName = "AbovePlayer";
            sprite.sortingOrder = 88;
            return cat.Transform;
        }
    }
}
