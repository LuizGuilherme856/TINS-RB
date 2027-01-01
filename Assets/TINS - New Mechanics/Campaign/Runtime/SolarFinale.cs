using System.Collections.Generic;
using UnityEngine;
using TMPro;
using static TINS.Campaign.CampaignText;

namespace TINS.Campaign
{
    // The Sun is a finale, never a seventh economic or unlock node.
    internal sealed class SolarFinale
    {
        internal static bool Ready(CampaignCatalog catalog, CampaignProfile profile) =>
            !CampaignEdition.Demo && catalog && profile != null && !profile.logbook.sunFreed &&
            catalog.planets.Length >= 6 && System.Array.TrueForAll(catalog.planets, p => p != null && profile.IsPurified(p));

        internal static CampaignPlanet Destination(CampaignPlanet source)
        {
            var sun = source.CopyForMission();
            sun.id = "sun";
            sun.displayName = Get("final.sun");
            sun.resourceCacheCount = 0;
            sun.missionsToPurify = 1;
            sun.initialLightRadius = 6;
            sun.initialPenumbraRadius = 10;
            sun.missionTargetRadius = 24;
            sun.finalPenumbraRadius = 30;
            sun.lightGrowthPerSoul = .1f;
            sun.rewardPerMission = 3;
            return sun;
        }

        private readonly CampaignMissionRuntime mission;
        private readonly TMP_Text hud;
        private readonly Vector2 origin;
        private readonly SpriteRenderer direction, shell, corona;
        private readonly Sprite[] frames;
        private readonly List<SpriteRenderer> trail = new();
        private SpriteRenderer weak, danger, veil;
        private CampaignCat companion;
        private int phase = 1, count, hearts = 5;
        private float reveal, time, next, detonate, waveAt;
        private Vector2 target;
        private bool discovered;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
        internal bool Searching => phase == 2 && !discovered;
        internal Vector2? VisibleWeakSpot => weak && weak.enabled ? (Vector2)weak.transform.position : null;
        internal int VisibleCount => count;
        internal Vector2? Warning => danger && danger.enabled ? (Vector2)danger.transform.position : null;
#endif
        internal bool Lost => hearts <= 0;
        internal string Hint { get; private set; }
        internal CampaignCat Passenger => companion;

        internal SolarFinale(CampaignMissionRuntime game, TMP_Text label)
        {
            mission = game; hud = label;
            origin = game.DefenseCore.position;
            Hint = Get("task.sun");
            direction = game.Signals.Draw(WorldSignal.Mark.Arrow, new Color(1, .9f, .38f), .72f, origin);
            direction.enabled = false;
            Vector2 above = origin + Vector2.up * 4;
            corona = game.Signals.Draw(WorldSignal.Mark.Star, new Color(1, .55f, .13f), 4, above);
            shell = game.Signals.Draw(WorldSignal.Mark.Eye, Color.white, 5, above);
            var sheet = Resources.Load<Texture2D>("PlanetMap/Nodoa-112");
            if (sheet)
            {
                frames = new Sprite[96];
                int w = sheet.width / 12, h = sheet.height / 8;
                for (int i = 0; i < frames.Length; i++)
                    frames[i] = Sprite.Create(sheet, new Rect(i % 12 * w, (7 - i / 12) * h, w, h), Vector2.one * .5f, w, 0, SpriteMeshType.FullRect);
            }
            next = 7;
        }

        private Vector2 SafeSpot(float a, float distance)
        {
            for (int i = 0; i < 40; i++)
            {
                float angle = a + .12f * (i % 2 == 0 ? -i : i);
                Vector2 point = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                if (mission.CityRoutes == null || mission.CityRoutes.CanSpawn(point)) return point;
            }
            return origin + Vector2.up * 3;
        }

        private void Target()
        {
            Vector2 point = phase == 2 ? SafeSpot(.35f + count * 1.16f, 5 + count * 2) : SafeSpot(1.35f + count * 2.0944f, 8 + count * 1.4f);
            weak = mission.Signals.Draw(WorldSignal.Mark.Core, new Color(1, .32f, .65f), 2.3f, point);
            weak.enabled = phase == 3;
            discovered = false;
            reveal = 0;
            Hint = phase == 2 ? Get("final.seek") + "   " + count + " / 4" : Format("final.guard", hearts, count);
        }

        private void Darken()
        {
            phase = 2;
            veil = mission.Signals.Draw(WorldSignal.Mark.Mist, new Color(.095f, .02f, .2f, .68f), 48, origin, -30000);
            shell.transform.localScale = Vector3.one * 8;
            CampaignAudio.Play(CampaignSound.FurnaceHit, .65f);
            Target();
        }

        private void FreeCat()
        {
            if (veil) Object.Destroy(veil.gameObject);
            phase = 3;
            count = 0;
            companion = new CampaignCat(origin + Vector2.right * 1.8f, hud, Get("cat.pet.cat"), "OrangeTabby");
            companion.Celebrate();
            CampaignAudio.Meow(.45f);
            waveAt = time + 4;
            next = time + 5;
            Target();
        }

        internal void Reveal(Vector2 p, Vector2 direction, float distance, float angle)
        {
            if (!weak || phase != 2) return;
            Vector2 offset = (Vector2)weak.transform.position - p;
            if (offset.sqrMagnitude > distance * distance || Vector2.Angle(direction, offset) > angle) return;
            reveal = time + 7;
            if (discovered) return;
            discovered = true;
            weak.enabled = true;
            Hint = Get("final.touch") + "   " + count + " / 4";
            for (int i = 1; i < 8; i++)
            {
                var step = mission.Signals.Draw(WorldSignal.Mark.Star, new Color(.5f, .95f, 1), .38f, p + offset * i / 8);
                trail.Add(step);
            }
        }

        private void ClearTrail()
        {
            foreach (var step in trail) if (step) Object.Destroy(step.gameObject);
            trail.Clear();
        }

        internal bool Touch(Vector2 p)
        {
            if (!weak || !weak.enabled || ((Vector2)weak.transform.position - p).sqrMagnitude > 4) return false;
            var point = weak.transform.position;
            Object.Destroy(weak.gameObject);
            weak = null;
            ClearTrail();
            count++;
            mission.Pulse(point, 3.5f, new Color(1, .65f, .3f), .32f, 1);
            CampaignAudio.Play(CampaignSound.Deposit, .45f);
            if (phase == 2 && count == 4) FreeCat();
            else if (phase == 2 || count < 3) Target();
            else
            {
                Hint = Get("final.finish");
                shell.enabled = false;
                corona.transform.localScale = Vector3.one * 7;
            }
            return true;
        }

        internal bool Tick(bool full)
        {
            time += Time.deltaTime;
            if (frames != null) shell.sprite = frames[Mathf.FloorToInt(time * 12) % frames.Length];
            if (phase == 1 && mission.TowerLight.Radius >= 15) Darken();
            if (phase == 2 && discovered && time > reveal)
            {
                discovered = false;
                weak.enabled = false;
                ClearTrail();
                Hint = Get("final.seek") + "   " + count + " / 4";
            }
            Vector2 hero = mission.SpawnPlayer.position;
            if (weak)
            {
                Vector2 d = (Vector2)weak.transform.position - hero;
                direction.transform.position = hero + d.normalized * 1.45f;
                direction.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                direction.enabled = d.sqrMagnitude > 3 || !discovered && phase == 2;
            }
            else direction.enabled = false;
            if (phase == 3)
            {
                companion.Animate(CampaignCat.Pose.Idle2);
                if (count >= 3 && full) return true;
                if (time > waveAt)
                {
                    waveAt = time + 11;
                    mission.SpawnSplit(SafeSpot(time, 11));
                }
            }
            if (!danger && time > next)
            {
                target = phase == 3 ? companion.Position : hero;
                danger = mission.Signals.Draw(WorldSignal.Mark.Warning, new Color(1, .32f, .25f), 4.2f, target);
                detonate = time + (phase == 3 ? 3f : 1.9f);
            }
            if (danger && time > detonate)
            {
                Object.Destroy(danger.gameObject);
                if (phase == 3)
                {
                    foreach (var unit in Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
                    {
                        if (unit.currentHealth <= 0 || unit.IsCampaignFlashStunned ||
                            ((Vector2)unit.transform.position - target).sqrMagnitude > 4.41f) continue;
                        hearts--;
                        companion.Animate(CampaignCat.Pose.Hiss);
                        CampaignAudio.Play(CampaignSound.CatHiss, .48f);
                        Hint = Format("final.guard", hearts, count);
                        break;
                    }
                }
                else if ((hero - target).sqrMagnitude < 4.41f) mission.RepelExplorer(target);
                next = time + (phase == 3 ? 7 : 6);
            }
            return false;
        }

#if TINS_AUTOMATED
        internal void VerifyWeakPoint()
        {
            if(!weak)return;
            Vector2 p=weak.transform.position;
            if(!weak.enabled)Reveal(p-Vector2.right*2,Vector2.right,5,25);
            else Touch(p);
        }
#endif
        internal void End()
        {
            ClearTrail();
            foreach (var item in new[] { weak, shell, corona, danger, veil, direction }) if (item) Object.Destroy(item.gameObject);
            if (frames != null) foreach (var f in frames) if (f) Object.Destroy(f);
        }
    }
}
