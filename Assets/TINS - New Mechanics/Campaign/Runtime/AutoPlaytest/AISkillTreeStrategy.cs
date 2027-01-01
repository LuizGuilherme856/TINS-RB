#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using E=TINS.Campaign.CampaignSkillEffectType;

namespace TINS.Campaign
{
    internal sealed class AISkillTreeStrategy
    {
        private enum Group { Offense, Defense, Movement, Economy, Utility }
        private readonly CampaignCatalog catalog;
        private readonly SearchSettings settings;
        private readonly System.Random dice;
        private readonly BuildPolicy policy;
        private readonly TrialResult prior;
        private readonly string[] priority;
        private readonly int stress;
        private readonly Dictionary<string,int> usage;
        private readonly List<CampaignSkill> choices=new();
        private readonly List<double> scores=new();
        internal string Desired {get;private set;}="–";

        internal AISkillTreeStrategy(CampaignCatalog catalog,SearchSettings weights,BuildPolicy policy,int seed,
            TrialResult prior,string[] priority,int focus,Dictionary<string,int> usage)
        {
            this.catalog=catalog;this.policy=policy;this.prior=prior;this.priority=priority;
            settings=weights;dice=new System.Random(seed);stress=focus;this.usage=usage;
        }

        private static Group Category(E effect)=>effect switch
        {
            E.ExtraDash or E.MovementSpeed or E.SolarWake=>Group.Movement,
            E.TowerHealth or E.FurnaceRepair or E.Sanctuary or E.ImpactResistance or E.FlashRepulsion or E.FlashConePush=>Group.Defense,
            E.CrystalMagnet or E.LightGrowth or E.SoulDropChance or E.DeliverySpeed or E.CatCourier=>Group.Economy,
            E.FlashArea or E.FlashDuration or E.FlashCapacity or E.FlashRecharge or E.EliteFlashRecovery=>Group.Utility,
            _=>Group.Offense
        };
        private float Weight(Group group)=>group switch
        {
            Group.Offense=>settings.offense,Group.Defense=>settings.defense,
            Group.Movement=>settings.mobility,Group.Economy=>settings.economy,_=>settings.utility
        };
        private bool Stress(E effect)=>(stress%9) switch
        {
            0=>effect is E.GunDamage or E.WeaponUnlock,
            1=>effect is E.GunCritical or E.SuperCritical or E.ScatterShot or E.DoubleTap,
            2=>effect is E.FlashRecharge or E.FlashCapacity or E.EliteFlashRecovery,
            3=>effect is E.FurnaceRepair or E.TowerHealth or E.Sanctuary,
            4=>effect is E.ImpactResistance or E.ExtraDash or E.FlashRepulsion or E.Sanctuary,
            5=>Category(effect)==Group.Economy,
            6=>effect is E.ChainFlash or E.SoulBurst or E.EliteFlashRecovery or E.FlashDuration,
            7=>effect is E.BladeTurret or E.GuardianBlades or E.CatCourier or E.CrystalMagnet,
            _=>effect is E.LastShot or E.ExplosiveReload or E.RailShot or E.GunDamage
        };

        private double Value(CampaignProfile p,CampaignSkill skill)
        {
            if(policy==BuildPolicy.Random)return 1;
            var type=skill.effectType;
            var category=Category(type);
            if(policy==BuildPolicy.Weighted)return Weight(category);
            int level=p.Rank(skill.id);
            if(policy==BuildPolicy.Experimental)
            {
                usage.TryGetValue(skill.id,out int seen);
                return (Stress(type)?20:1)*(1+.8*level)/Math.Sqrt(1+seen);
            }
            float cost=skill.CostForRank(level)+settings.materialValue*skill.ResourceCostForRank(level);
            float score=1;
            if(category==Group.Offense)
            {
                if(prior==null || prior.dps<settings.dpsScale || prior.bosses>prior.bossKills)score+=1;
                if(type is E.ScatterShot or E.GuardianBlades && prior?.encircled>1)score+=2;
                if(type==E.SuperCritical && p.Rank("gun-critical")>0)score+=2;
                if(type is E.GunDamage or E.DoubleTap && p.SelectedWeaponSkillId.Length>0)score+=1;
            }
            if(category==Group.Defense && prior?.coreLife<3)score+=2;
            if(category==Group.Utility && p.HasFlash)score+=.6f;
            if(category==Group.Economy && (prior==null || prior.progress<.45f))score+=1.2f;
            if(category==Group.Movement && prior?.danger>10)score+=.9f;
            return score*(1+level*.1)/Math.Sqrt(1+cost*.04);
        }

        // Compare legal loadouts before cheaper individual ranks consume the weapon budget.
        // Read base values, never the modifiers of a player still in the previous scene.
        private static float SustainedDamage(GunData gun,float bonus)
        {
            if(!gun)return 0;
            int shots=Mathf.Max(1,gun.maxAmmoOnClip/Mathf.Max(1,gun.ammoConsumedPerShot));
            float cycle=shots*Mathf.Max(.01f,gun.fireRate)+Mathf.Max(0,gun.reloadTime);
            if(gun.gunType==GunType.burst && gun.burstSize>1)
            {
                int bursts=Mathf.CeilToInt((float)shots/gun.burstSize);
                cycle=bursts*gun.fireRate+(shots-bursts)*gun.burstRate+gun.reloadTime;
            }
            // Discount additional pellets because a spread does not hit one target at full range.
            float pellets=1+.5f*Mathf.Max(0,gun.scatteredBulletsPerShot-1);
            return gun.GetDamage(true)*(1+bonus)*pellets*shots/Mathf.Max(.01f,cycle);
        }

        private CampaignSkill PlanWeapon(CampaignProfile profile,int remaining)
        {
            if(!choices.Any(s=>s.effectType==E.WeaponUnlock))return null;
            var damage=catalog.skills.FirstOrDefault(s=>s && s.effectType==E.GunDamage);
            var equipped=catalog.skills.FirstOrDefault(s=>s && s.id==profile.SelectedWeaponSkillId);
            var current=equipped ? equipped.GetUnlockedWeapon() : Resources.Load<GunData>("CampaignGuns/TINS Starting Pistol");
            float Estimate(GunData gun,CampaignSkill unlock)
            {
                var trial=profile.SandboxCopy();
                if(unlock && !trial.TryBuy(unlock))return 0;
                int ranks=Mathf.Min(2,remaining-(unlock ? 1 : 0));
                for(int i=0;damage && i<ranks;i++)
                    if(!trial.TryBuy(damage))break;
                return SustainedDamage(gun,damage ? damage.EffectAtRank(trial.Rank(damage.id)).x : 0);
            }
            float best=Estimate(current,null)*1.1f;
            CampaignSkill selected=null;
            foreach(var option in choices)
            {
                if(option.effectType!=E.WeaponUnlock)continue;
                float score=Estimate(option.GetUnlockedWeapon(),option);
                if(score<=best)continue;
                best=score;
                selected=option;
            }
            return selected;
        }

        internal int Buy(CampaignProfile p,int limit,List<Purchase> ledger,float at=0,int offset=0)
        {
            int next=offset;
            bool planWeapons=policy is BuildPolicy.Heuristic or BuildPolicy.Optimized;
            for(int n=0;n<limit;n++)
            {
                choices.Clear();
                foreach(var skill in catalog.skills)if(skill && p.CanBuy(skill))choices.Add(skill);
                CampaignSkill buy=null;
                if(policy==BuildPolicy.Fixed)
                {
                    if(next>=priority.Length)break;
                    Desired=priority[next++];
                    buy=choices.Find(s=>s.id==Desired);
                    if(!buy)throw new ArgumentException($"Compra inválida #{next}: {Desired}. Confira pré-requisitos, recursos e limite de níveis.");
                }
                else
                {
                    if(choices.Count==0)break;
                    // A genome is an ordered list of preferences. Repair by skipping illegal genes.
                    while(next<priority.Length && !buy)
                    {
                        string gene=priority[next++];
                        buy=choices.Find(s=>s.id==gene);
                    }
                    if(!buy && planWeapons)buy=PlanWeapon(p,limit-n);
                    if(!buy)
                    {
                        double sum=0,best=-1;
                        scores.Clear();
                        foreach(var skill in choices)
                        {
                            if(planWeapons && skill.effectType==E.WeaponUnlock)continue;
                            double score=Value(p,skill);
                            scores.Add(score);sum+=score;
                            if(score>best){best=score;buy=skill;}
                        }
                        if(!buy)break;
                        if(policy is BuildPolicy.Random or BuildPolicy.Weighted or BuildPolicy.Experimental)
                        {
                            if(sum<=0)buy=choices[dice.Next(choices.Count)];
                            else
                            {
                                double threshold=dice.NextDouble()*sum;
                                for(int i=0;i<scores.Count;i++)if((threshold-=scores[i])<0){buy=choices[i];break;}
                            }
                        }
                    }
                }
                if(!p.TryBuy(buy))throw new InvalidOperationException("CanBuy/TryBuy: "+buy.id);
                var paid=p.skillPurchases[p.skillPurchases.Count-1];
                ledger?.Add(new Purchase{id=buy.id,at=at,available=choices.Select(s=>s.id).ToArray(),level=p.Rank(buy.id),
                    souls=paid.soulsPaid,materials=paid.resourcePaid,resource=paid.resourceId,
                    beforeDps=prior?.dps??-1,beforeProgress=prior?.progress??-1});
                Desired=buy.id;
            }
            return next;
        }

        internal int Card(CampaignMissionBonus bonus,Observation o,TrialResult row)
        {
            int count=bonus.OfferCount;
            if(policy==BuildPolicy.Random)return dice.Next(count);
            float best=-1;int chosen=0;
            for(int i=0;i<count;i++)
            {
                var card=bonus.Displayed[i];
                var effect=card.effect;
                bool defend=card.target==UpgradeTarget.Furnace;
                float score=1;
                if(policy==BuildPolicy.Weighted)
                {
                    // Exponential race samples categories according to their positive weights.
                    float weight=defend?settings.defense:settings.offense;
                    score=weight/(float)-Math.Log(Math.Max(1e-10,dice.NextDouble()));
                }
                else if(policy==BuildPolicy.Experimental)score=(defend==((stress%9) is 3 or 4 or 7)?2:0)+(float)dice.NextDouble();
                else if(policy==BuildPolicy.Fixed)score=i==0?1:0;
                else
                {
                    if(o!=null && o.coreHP<=2 && defend)score+=3;
                    if(o!=null && o.near>=3 && effect is MissionUpgradeEffect.Vortex or MissionUpgradeEffect.Purge or MissionUpgradeEffect.Ricochet)score+=2;
                    if(effect==MissionUpgradeEffect.Overdrive && row.dps<settings.dpsScale)score+=1.8f;
                    if(effect==MissionUpgradeEffect.Razor && row.encircled>1)score+=1.2f;
                    if(o?.boss==true && !defend)score+=1;
                }
                if(score>best){best=score;chosen=i;}
            }
            return chosen;
        }
    }
}
#endif
