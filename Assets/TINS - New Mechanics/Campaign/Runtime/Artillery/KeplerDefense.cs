using System;
using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    // All distances use pixels in the authored 640 x 360 frame. Origin = middle of the deck, Y up.
    internal sealed class KeplerDefense
    {
        internal enum Cue { Kill, Launch, Damage, Wave }
        internal sealed class Enemy
        {
            internal readonly KeplerDefenseData.Entry Spawn;
            internal readonly int Side;
            internal readonly bool Flying;
            internal Vector2 Position;
            internal float Age, Timer, Charge, Lunge;
            internal float HP;
            internal readonly int Life;
            internal bool Arrived;

            internal Enemy(KeplerDefenseData.Entry entry, KeplerDefenseData data)
            {
                Spawn = entry;
                Side = entry.right ? 1 : -1;
                Flying = entry.altitude > 0;
                HP = Life = Flying ? data.flyerHP : data.runnerHP;
                Position = new Vector2(Side * 320, Flying ? entry.altitude : 10);
            }
        }

        internal sealed class Bolt
        {
            internal Vector2 Position, Target;
        }

        internal readonly List<Enemy> Enemies = new();
        internal readonly List<Bolt> Bolts = new();
        internal event Action<Cue, Vector2, int> Effect;
        internal int Hull { get; private set; }
        internal int Wave { get; private set; } = 1;
        internal int ClawHits { get; private set; }
        internal float TimeInWave { get; private set; }
        internal float Angle { get; private set; }
        internal bool Firing { get; private set; }
        internal bool Finished { get; private set; }
        internal bool Contact { get; private set; }
        internal Vector2 Origin { get; private set; } = new(0, 35);
        internal Vector2 Direction { get; private set; } = Vector2.up;
        internal float Length { get; private set; }
        internal int Accuracy => fired <= 0 ? 0 : Mathf.FloorToInt(100 * landed / fired);
        private readonly KeplerDefenseData data;
        private float fired, landed, remainder;

        internal KeplerDefense(KeplerDefenseData settings)
        {
            data = settings;
            Hull = data.hull;
            Schedule(data.firstWave);
        }

        private void Schedule(KeplerDefenseData.Entry[] wave)
        {
            Enemies.Clear();
            foreach (var entry in wave) Enemies.Add(new Enemy(entry, data));
        }

        // The emitter rides an ellipse, so a ray from its centre would miss nearby targets.
        internal static float AimAt(Vector2 point)
        {
            if (point.y <= 0) return point.x < 0 ? -90 : 90;
            float lo = -90, hi = 90;
            for (int i = 0; i < 14; i++)
            {
                float mid = (lo + hi) * .5f, a = mid * Mathf.Deg2Rad;
                if (point.x * Mathf.Cos(a) > (point.y + 15 * Mathf.Cos(a)) * Mathf.Sin(a)) lo = mid;
                else hi = mid;
            }
            return (lo + hi) * .5f;
        }

        internal void Advance(float delta, float axis, float? pointer, bool trigger)
        {
            // Two samples per 60 Hz frame keep the swept laser narrower than the smallest target.
            const float dt = 1f / 120;
            remainder += Mathf.Min(delta, .15f);
            while (remainder >= dt && !Finished)
            {
                remainder -= dt;
                TimeInWave += dt;
                Firing = trigger && TimeInWave >= 0;
                float move = dt * data.turnSpeed * (Firing ? data.firingSpeed : 1f);
                Angle = pointer.HasValue ? Mathf.MoveTowards(Angle, pointer.Value, move)
                    : Mathf.Clamp(Angle + axis * move, -90, 90);
                float a = Angle * Mathf.Deg2Rad;
                Direction = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                Origin = Vector2.Scale(Direction, new Vector2(50, 35));
                Contact = false;
                if (TimeInWave < 0) continue;

                Enemy first = null;
                Length = 520;
                bool live = false;
                foreach (var enemy in Enemies)
                {
                    if (enemy.HP <= 0) continue;
                    live = true;
                    enemy.Age = TimeInWave - enemy.Spawn.second;
                    if (enemy.Age < 0) continue;
                    Move(enemy, dt);
                    if (!Firing) continue;
                    Vector2 diff = enemy.Position - Origin;
                    float along = Vector2.Dot(diff, Direction);
                    float side = diff.x * Direction.y - diff.y * Direction.x;
                    float radius = (enemy.Flying ? 11f : 9.5f) + 2.25f;
                    float square = radius * radius - side * side;
                    if (square < 0) continue;
                    float half = Mathf.Sqrt(square);
                    if (along + half < 0 || along - half >= Length) continue;
                    Length = Mathf.Max(0, along - half);
                    first = enemy;
                }

                if (Firing) fired += dt;
                if (first != null)
                {
                    Contact = true;
                    landed += dt;
                    first.HP -= data.laserDps * dt;
                    if (first.HP < .0001f)
                    {
                        first.HP = 0;
                        Effect?.Invoke(Cue.Kill, first.Position, first.Flying ? 1 : 0);
                    }
                }

                // A kill cancels an attack in preparation, never an already released shot.
                foreach (var enemy in Enemies)
                    if (enemy.HP > 0 && enemy.Arrived && enemy.Timer <= 0) Attack(enemy);
                for (int i = Bolts.Count - 1; i >= 0; i--)
                {
                    var bolt = Bolts[i];
                    bolt.Position = Vector2.MoveTowards(bolt.Position, bolt.Target, data.boltSpeed * dt);
                    if (bolt.Position != bolt.Target) continue;
                    Damage(data.boltDamage, bolt.Target);
                    Bolts.RemoveAt(i);
                }
                if (Hull == 0) Finished = true;
                else if (!live && Bolts.Count == 0)
                {
                    if (Wave == 2) Finished = true;
                    else
                    {
                        Wave++;
                        TimeInWave = -data.intermission;
                        Schedule(data.secondWave);
                        Effect?.Invoke(Cue.Wave, Vector2.zero, 0);
                    }
                }
                if (Finished || TimeInWave < 0) Firing = Contact = false;
            }
        }

        private void Move(Enemy enemy, float dt)
        {
            float stop = enemy.Flying ? 190 : 62;
            float run = enemy.Flying ? data.flySpeed : data.runSpeed;
            float windup = enemy.Flying ? data.chargeTime : data.clawWindup;
            float x = Mathf.Max(stop, 320 - run * enemy.Age);
            if (x <= stop)
            {
                if (!enemy.Arrived) enemy.Timer = windup;
                enemy.Arrived = true;
                enemy.Timer -= dt;
                enemy.Charge = Mathf.Clamp01(1 - enemy.Timer / windup);
                enemy.Lunge = Mathf.Max(0, enemy.Lunge - dt * 4);
            }
            if (enemy.Flying)
                enemy.Position = new Vector2(x * enemy.Side, enemy.Spawn.altitude + 4 * Mathf.Sin(4 * enemy.Age));
            else
                enemy.Position = new Vector2((x - 9 * enemy.Lunge) * enemy.Side, 10);
        }

        private void Attack(Enemy enemy)
        {
            enemy.Charge = 0;
            if (enemy.Flying)
            {
                enemy.Timer = data.recovery + data.chargeTime;
                Vector2 muzzle = enemy.Position + new Vector2(-enemy.Side * 3, -17);
                Bolts.Add(new Bolt { Position = muzzle, Target = new Vector2(35 * enemy.Side, 25) });
                Effect?.Invoke(Cue.Launch, muzzle, 0);
            }
            else
            {
                enemy.Timer = data.clawRecovery + data.clawWindup;
                enemy.Lunge = 1;
                ClawHits++;
                Damage(data.clawDamage, new Vector2(49 * enemy.Side, 7));
            }
        }

        private void Damage(int amount, Vector2 at)
        {
            if (CampaignDev.ProtectHull) return;
            Hull = Mathf.Max(0, Hull - amount);
            Effect?.Invoke(Cue.Damage, at, amount);
        }
    }
}
