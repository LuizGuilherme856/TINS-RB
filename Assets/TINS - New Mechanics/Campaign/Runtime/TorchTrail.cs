using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Mark = TINS.Campaign.WorldSignal.Mark;

namespace TINS.Campaign
{
    // The existing scene furnace is the destination. The player and guide land at the other end.
    internal sealed class TorchTrail
    {
        internal const int Count = 3, Cost = 10;
        private const int PackHealth = 5;
        private const float Reach = 1.65f;
        private readonly CampaignMissionRuntime run;
        private readonly TowerController furnace;
        private readonly BlueCrystalInventory bag;
        private readonly TMP_Text status;
        private readonly Vector2[] path = new Vector2[Count + 1];
        private readonly SpriteRenderer[] flames = new SpriteRenderer[Count];
        private readonly SpriteRenderer arrow, lantern;
        private readonly Queue<Vector2> steps = new();
        private Vector2 lastStep;
        private bool transferring;
        private float flashUntil;

        internal CampaignCat Cat { get; }
        internal TowerController Pack { get; }
        internal bool Ignited { get; private set; }
        internal bool Failed => Pack.currentLife <= 0;
        internal bool Unhurt { get; private set; } = true;
        internal bool Quick { get; private set; }
        internal int Delivered { get; private set; }
        internal int Lit => Delivered / Cost;
        internal Vector2 Next => Lit < Count ? path[Lit + 1] : furnace.transform.position;
        private Vector2 Hero => run.SpawnPlayer.position;

        internal TorchTrail(CampaignMissionRuntime mission, CampaignPlanetProgress companion, TMP_Text hud,
            BlueCrystalInventory inventory, TowerController core)
        {
            run = mission;
            status = hud;
            furnace = core;
            bag = inventory;
            Vector2 end = core.transform.position;
            Vector2 from = new Vector2(run.AlternateTrail ? 1 : -1, -.55f).normalized;
            for (int i = 0; i < path.Length; i++)
                path[i] = end + from * (4.25f * (path.Length - i));
            run.CityRoutes?.TraceTrail(end, path[0], path);
            lastStep = path[0];
            CampaignMissionTutorial.PlacePlayerAtLanding(run.SpawnPlayer,
                new Vector3(lastStep.x, lastStep.y, run.SpawnPlayer.position.z));

            Cat = new CampaignCat(Vector2.MoveTowards(lastStep, path[1], .8f), null, null, companion.catCoat)
                { Resident = companion };
            Cat.Transform.name = "Guia · " + companion.catName;
            // EnemyTowerAttack keeps the same range, windup, interruption and damage cooldown.
            Pack = Cat.Transform.gameObject.AddComponent<TowerController>();
            Pack.maxLife = Pack.currentLife = PackHealth;
            Pack.immunityAfterDamage = 1.5f;
            Pack.Damaged += Hit;
            lantern = run.Signals.Draw(Mark.Lantern, Color.white, 1, Cat.Position, 3);
            lantern.transform.SetParent(Cat.Transform, false);
            lantern.transform.localPosition = new Vector3(0, .46f);
            for (int i = 0; i < Count; i++)
            {
                var foot = path[i + 1];
                run.Signals.Draw(Mark.Torch, Color.white, 1, foot, 1);
                flames[i] = run.Signals.Draw(Mark.Ember, Color.white, 1, foot + Vector2.up * .75f, 2);
            }
            arrow = run.Signals.Draw(Mark.Arrow, UIChrome.T.gold, .65f, Hero);
        }

        private void Hit()
        {
            Unhurt = false;
            flashUntil = Time.time + .28f;
            CampaignAudio.Play(CampaignSound.CatHiss, .34f, .08f, interval: .5f);
        }

        internal void Follow()
        {
            if ((Hero - lastStep).sqrMagnitude >= .0625f)
            {
                lastStep = Hero;
                steps.Enqueue(lastStep);
            }
            while (steps.Count > 0 && (Cat.Position - steps.Peek()).sqrMagnitude < .012f)
                steps.Dequeue();
            if (steps.Count > 0 && (steps.Count > 4 || (Hero - Cat.Position).sqrMagnitude > 1))
            {
                Cat.Move(steps.Peek(), Mathf.Max(6f, steps.Count * 1.5f));
                Cat.Animate(CampaignCat.Pose.Run);
            }
            else
            {
                Cat.Face(Hero.x - Cat.Position.x);
                Cat.Animate(Cat.Happy ? CampaignCat.Pose.Paw : CampaignCat.Pose.Idle);
            }
        }

        internal float Radius(int carried)
        {
            float progress = Ignited ? 1f : Mathf.Min(Delivered + carried, Count * Cost) / (Count * Cost + 1f);
            return Mathf.Lerp(run.Planet.initialLightRadius, run.Planet.missionTargetRadius, progress);
        }

        internal int WriteLights(Vector4[] lights)
        {
            int n = 0;
            // Low light overlaps from landing to the last furnace, including unlit torches.
            lights[n++] = new Vector4(path[0].x, path[0].y, .12f, 2.7f);
            for (int i = 0; i < Count; i++)
            {
                var point = path[i+1];
                lights[n++] = new Vector4(point.x, point.y, i < Lit ? 2.8f : .42f, 2.45f);
            }
            var end = furnace.transform.position;
            lights[n++] = new Vector4(end.x, end.y, Lit == Count ? 1.4f : .25f, 2.6f);
            if (!Failed) lights[n++] = new Vector4(Cat.Position.x, Cat.Position.y, 1.55f, 1.75f);
            return n;
        }

        internal void Tick(bool refresh)
        {
            if (Failed || Ignited) return;
            Follow();
            lantern.color = Time.time < flashUntil ? UIChrome.T.danger : Color.white;
            Vector2 delta = Next - Hero;
            bool near = delta.sqrMagnitude <= Reach * Reach;
            arrow.enabled = !near;
            arrow.transform.position = Hero + delta.normalized * 1.45f + Vector2.up * .45f;
            arrow.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            for (int i = 0; i < Lit; i++)
                flames[i].flipX = (Mathf.FloorToInt(Time.time * 8) + i) % 2 == 0;

            if (near && Lit < Count && !transferring && bag.TryAbsorbOneAt(Next + Vector2.up, .12f, out var flight))
                run.StartCoroutine(Deposit(flight));
            if (!refresh) return;
            string hint = Lit < Count ? $"Tocha {Lit+1}/{Count}   ·   {Delivered % Cost}/{Cost} almas" :
                near ? CampaignControls.Prompt("Interact", CampaignControls.DeviceType) + " Acender a Fornalha" : "Encontre a Fornalha";
            status.text = $"Mochila  {Pack.currentLife}/{Pack.maxLife} PV     ·     {hint}" +
                (near ? "" : $"   ·   {delta.magnitude:0.0} m");
        }

        private IEnumerator Deposit(IEnumerator flight)
        {
            transferring = true;
            yield return flight;
            transferring = false;
            if (run.IsResolved || Failed) yield break;
            Delivered++;
            TowerAudioFeedbacks.Instance?.PlayCrystalDeposit((Delivered - 1) % Cost + 1);
            if (Delivered % Cost != 0) yield break;
            var previous = flames[Lit - 1];
            flames[Lit - 1] = run.Signals.Draw(Mark.Flame, Color.white, 1, previous.transform.position, 2);
            Object.Destroy(previous.gameObject);
            CampaignAudio.Play(CampaignSound.Deposit, .55f);
            if (Lit == Count) Quick = run.Elapsed <= 120f;
        }

        internal bool IgniteFurnace()
        {
            if (Failed || Ignited || Lit != Count || (Hero - Next).sqrMagnitude > Reach * Reach) return false;
            Ignited = true;
            run.TowerLight.Radius = run.Planet.initialLightRadius;
            var arrival = furnace.GetComponentInChildren<FurnaceArrival>();
            if (arrival) arrival.Restore(1, run.FurnaceRank > 0);
            else furnace.GetComponentInChildren<FurnaceVisual>()?.Restore(1, run.FurnaceRank > 0);
            CampaignAudio.Play(CampaignSound.Purified, .5f);
            Cat.Celebrate();
            return true;
        }

        internal void Close()
        {
            Pack.Damaged -= Hit;
            arrow.enabled = false;
            if (Failed) lantern.enabled = false;
        }
    }
}
