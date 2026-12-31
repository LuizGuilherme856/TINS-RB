using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    internal sealed class CatCouriers
    {
        private sealed class Companion
        {
            internal CampaignCat cat;
            internal BlueCrystalPickup target;
            internal bool returning;
            internal float agility;
        }

        private readonly List<Companion> crew = new();
        private readonly BlueCrystalInventory inventory;
        private float nextSearch;

        internal CatCouriers(CampaignProfile profile, BlueCrystalInventory inventory, CampaignPlanetProgress guide)
        {
            this.inventory = inventory;
            foreach (var item in profile.planetProgress)
            {
                if (item == null || item == guide || !item.rescued || !item.accompany || item.away || item.post!=0 || item.recovery>0) continue;
                var cat = new CampaignCat(Heel(crew.Count), null, null, item.catCoat);
                cat.Transform.name = "Courier · " + item.catName;
                crew.Add(new Companion { cat = cat, agility=profile.Trait(item,2)*.4f });
            }
        }

        private Vector2 Heel(int i) => (Vector2)inventory.transform.position +
            new Vector2((i % 2 == 0 ? -1 : 1) * (.8f + .3f * (i / 2)), -.68f - .76f * (i / 2));

        internal void Gather()
        {
            if (!inventory) return;
            for (int i = 0; i < crew.Count; i++)
            {
                var cat = crew[i].cat;
                cat.Move(Heel(i), 9f);
                cat.Animate((cat.Position - Heel(i)).sqrMagnitude > .01f ? CampaignCat.Pose.Run : CampaignCat.Pose.Idle);
            }
        }

        internal void Board()
        {
            if (!inventory) return;
            foreach (var member in crew)
            {
                member.cat.Animate(CampaignCat.Pose.Jump);
                member.cat.Transform.position = inventory.transform.position +
                    Vector3.ClampMagnitude(member.cat.Transform.position - inventory.transform.position, 1.5f);
                member.cat.Transform.SetParent(inventory.transform, true);
            }
        }

        internal void Tick()
        {
            if (!inventory || crew.Count == 0 || Time.deltaTime <= 0) return;
            Vector2 player = inventory.transform.position;
            bool search = Time.time >= nextSearch;
            if (search) nextSearch = Time.time + .24f;
            BlueCrystalPickup[] loose = null;
            for (int i = 0; i < crew.Count; i++)
            {
                var c = crew[i];
                var cat = c.cat;
                if (!c.target) c.returning = false;
                if (!c.returning)
                {
                    if (c.target && (!c.target.Loose || ((Vector2)c.target.transform.position - player).sqrMagnitude > 144))
                        c.target = null;
                    if (!c.target && search)
                    {
                        loose ??= Object.FindObjectsByType<BlueCrystalPickup>(FindObjectsSortMode.None);
                        float best = float.PositiveInfinity;
                        foreach (var soul in loose)
                        {
                            if (!soul.Loose) continue;
                            Vector2 p = soul.transform.position;
                            float distance = (p - cat.Position).sqrMagnitude;
                            if (distance >= best || (p - player).sqrMagnitude > 81) continue;
                            bool taken = false;
                            foreach (var other in crew)
                                if (other.target == soul) { taken = true; break; }
                            if (taken) continue;
                            best = distance;
                            c.target = soul;
                        }
                    }
                }
                Vector2 goal = c.returning ? player : c.target ? (Vector2)c.target.transform.position : Heel(i);
                float gap = (goal - cat.Position).sqrMagnitude;
                if (gap > .06f)
                {
                    cat.Move(goal, Mathf.Max((c.returning ? 8 : 6)+c.agility, Mathf.Sqrt(gap) * 1.6f));
                    cat.Animate(CampaignCat.Pose.Run);
                }
                else cat.Animate(CampaignCat.Pose.Idle);
                if (!c.target || gap > .35f) continue;
                if (!c.returning) c.returning = c.target.Fetch(cat.Transform);
                else
                {
                    c.target.Deliver(inventory, cat.Transform);
                    c.target = null;
                    c.returning = false;
                }
            }
        }
    }
}
