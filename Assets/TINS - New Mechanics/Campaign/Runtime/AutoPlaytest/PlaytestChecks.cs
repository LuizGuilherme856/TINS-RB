#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    // No TestAssemblies -> Assembly-CSharp dependency. The EditMode bridge calls these by name.
    internal static class PlaytestChecks
    {
        private static void Require(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException(message);
        }
        private static PlaytestSettings Settings=>Resources.Load<PlaytestSettings>("AutoPlaytest/Settings");
        private static CampaignCatalog Catalog=>Resources.Load<CampaignCatalog>("CampaignCatalog");
        internal static void Profiles()
        {
            foreach(var p in Settings.pilots)
            {
                var a=new AIHumanization(p,33);
                var b=new AIHumanization(p,33);
                Require(p.defaultStrategy==(p.skill==PlayerSkill.Beginner ? BuildPolicy.Random :
                    p.skill==PlayerSkill.Medium ? BuildPolicy.Heuristic : BuildPolicy.Optimized),"default");
                for(int i=0;i<100;i++)
                {
                    float t=a.Delay();
                    Require(t>=p.reactionSeconds.x && t<=p.reactionSeconds.y && t==b.Delay(),"latency");
                }
                var o=new Observation{origin=Vector2.zero,nearest=.3f,health=1,escape=true};
                var brain=new AIDecisionMaking(p);
                brain.Choose(o,1,0,a);
                Require(brain.Action==PilotAction.Evade,"escape");
                var move=new AIMovement(p);
                for(int t=1;t<70;t++)move.Plan(o,brain,a,t*.1f,.1f,Vector2.zero);
                Require(move.Recoveries>0,"obstacle recovery");
            }
        }
        internal static void Commands()
        {
            var p=Settings.pilots[2];
            var motor=new AIAiming(p);
            var human=new AIHumanization(p,42);
            var move=new AIMovement(p);
            var o=new Observation{target=true,focus=Vector2.right,range=10,rounds=0};
            AvenueCommands Step(float t)=>motor.Execute(o,move,human,Vector2.zero,t,1f/60);
            var a=Step(1);
            Require(a.Tap(AvenueButtons.Reload) && !a.Tap(AvenueButtons.Fire),"empty magazine");
            Require(!Step(1.05f).Tap(AvenueButtons.Reload),"repeated reload");
            o.rounds=1;o.flash=true;o.charges=1;o.near=3;
            var b=Step(2);
            Require(b.Tap(AvenueButtons.Fire) && b.Tap(AvenueButtons.Flash),"fire and flash");
            var c=Step(2.0167f);
            Require(c.Hold(AvenueButtons.Fire) && !c.Tap(AvenueButtons.Fire) && !c.Tap(AvenueButtons.Flash),"edge cooldown");
            o.checking=true;o.marker=.6f;o.goalMarker=.5f;
            var d=Step(3);
            Require(d.Tap(AvenueButtons.Interact) && !d.Hold(AvenueButtons.Fire),"skill check");
            Require(!Step(3.1f).Tap(AvenueButtons.Interact),"double confirmation");
        }
        internal static void Sandbox()
        {
            Require(!PlaytestSession.Active && !Application.isPlaying,"requires EditMode");
            var prevent=CampaignDev.ProtectFurnace;var disabled=CampaignDev.ResourcesFree;
            var hull=CampaignDev.ProtectHull;var ammo=CampaignDev.UnlimitedAmmo;var flash=CampaignDev.UnlimitedFlash;
            var src=new CampaignProfile{souls=75};
            string before=JsonUtility.ToJson(src);
            try
            {
                PlaytestSession.Begin(src);
                var copy=CampaignProfile.Load();
                copy.souls=0;
                Require(copy.Save() && !src.Save(),"guard");
                Require(JsonUtility.ToJson(src)==before,"profile alias");
                Require(!CampaignOptions.InfiniteResources && !CampaignDev.UnlimitedFlash && !CampaignDev.ProtectFurnace,"cheats");
            }
            finally
            {
                PlaytestSession.Reset();
                CampaignDev.ProtectFurnace=prevent;CampaignDev.ResourcesFree=disabled;
                CampaignDev.ProtectHull=hull;CampaignDev.UnlimitedAmmo=ammo;CampaignDev.UnlimitedFlash=flash;
            }
        }
        private static CampaignProfile Basis()
        {
            var e=new Experiment{start=StartingPoint.Budget,mission="nivora:1",seed=41};
            return LabMission.All(Catalog).First(m=>m.key==e.mission).Initial(Catalog,e);
        }
        internal static void Purchases()
        {
            var p=Basis();string start=JsonUtility.ToJson(p);
            foreach(BuildPolicy policy in Enum.GetValues(typeof(BuildPolicy)))
            {
                var planner=new AISkillTreeStrategy(Catalog,Settings.search,policy,12,null,
                    new[]{"gun-damage"},0,new Dictionary<string,int>());
                var ledger=new List<Purchase>();
                var bought=p.SandboxCopy();
                planner.Buy(bought,12,ledger);
                Require(ledger.Count>0 && bought.souls>=0,"no purchases");
                var replay=p.SandboxCopy();
                foreach(var buy in ledger)
                {
                    Require(buy.available.Contains(buy.id),"not offered");
                    var skill=Catalog.skills.First(s=>s.id==buy.id);
                    int wallet=replay.souls;
                    Require(replay.TryBuy(skill) && wallet-replay.souls==buy.souls && replay.Rank(buy.id)==buy.level,"invalid");
                }
                Require(bought.souls==replay.souls && JsonUtility.ToJson(p)==start,"leaked");
            }
            bool rejected=false;
            try{new AISkillTreeStrategy(Catalog,Settings.search,BuildPolicy.Fixed,12,null,new[]{"missing"},0,
                new Dictionary<string,int>()).Buy(p.SandboxCopy(),1,null);}
            catch(ArgumentException){rejected=true;}
            Require(rejected,"illegal fixed build");
        }
        internal static void WeaponBudget()
        {
            foreach(var policy in new[]{BuildPolicy.Heuristic,BuildPolicy.Optimized})
            {
                var planner=new AISkillTreeStrategy(Catalog,Settings.search,policy,12,null,
                    Array.Empty<string>(),0,new Dictionary<string,int>());
                var pilot=Basis();
                var ledger=new List<Purchase>();
                planner.Buy(pilot,24,ledger);
                Require(pilot.SelectedWeaponSkillId=="weapon-auto-pistol" && pilot.Rank("gun-damage")==2,
                    "Weapon and damage should be compared before spending");
                Require(ledger.Sum(x=>x.souls)==473 && pilot.souls==27,"simulated purchases leaked");
                var poor=Basis();
                poor.souls=200;
                planner.Buy(poor,24,null);
                Require(poor.souls>=0 && poor.SelectedWeaponSkillId=="","unaffordable weapon");
            }
        }

        internal static void OpeningDefense()
        {
            var world=LabMission.All(Catalog).First(m=>m.key=="nivora:1").world;
            var original=world.enemySettings;
            var first=original.BuildEncounter(world,0,0);
            var second=original.BuildEncounter(world,1,1);
            var duo=original.BuildEncounter(world,0,0,duo:true);
            try
            {
                Require(first.FirstOfferSouls==18 && second.FirstOfferSouls==0 && duo.FirstOfferSouls==0 &&
                    original.FirstOfferSouls==0,"sector isolation");
                var heavy=first.enemies.Single(e=>e.prefab==first.eliteWave[0].prefab);
                var common=first.enemies.First(e=>e.prefab!=heavy.prefab);
                Require(first.SpawnWeight(heavy,17)==heavy.weight*.5f && first.SpawnWeight(heavy,18)==heavy.weight &&
                    first.SpawnWeight(common,0)==common.weight && second.SpawnWeight(heavy,0)==heavy.weight,"opening weights");
                Require(!CampaignMissionBonus.ReachedOffer(0,.33f,.21f,17,18) &&
                    CampaignMissionBonus.ReachedOffer(0,.33f,.21f,18,18) &&
                    !CampaignMissionBonus.ReachedOffer(1,.66f,.33f,28,18) &&
                    CampaignMissionBonus.ReachedOffer(1,.66f,.66f,55,18) &&
                    !CampaignMissionBonus.ReachedOffer(0,.33f,.21f,18,0),"offer milestones");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
                UnityEngine.Object.DestroyImmediate(duo);
            }
        }

        internal static void CoverWhileEvading()
        {
            var expert=Settings.pilots.First(p=>p.skill==PlayerSkill.Expert);
            var brain=new AIDecisionMaking(expert);
            var human=new AIHumanization(expert,13);
            var o=new Observation{count=2,escape=true,health=1,muzzleSpeed=15,range=12,nearest=1};
            o.threats[0]=new Contact{id=1,position=Vector2.left,distance=1,priority=2};
            o.threats[1]=new Contact{id=2,position=Vector2.right*4,distance=4,priority=9,imminent=true};
            brain.Choose(o,1,0,human);
            Require(brain.Action==PilotAction.Evade && o.defending && o.focusId==2 && o.focus.x>0,
                "escape displaced defense target");
        }

        internal static void Optimization()
        {
            var settings=new SearchSettings{population=4,repeats=2,generations=2,validation=2};
            var p=Basis();var e=new Experiment{seed=25};
            var a=new AIBuildOptimizer();
            a.Init(p,Catalog,e,settings,Array.Empty<string>());
            var seen=new HashSet<int>();
            int count=a.Total(settings,1);
            for(int i=0;i<count;i++)
            {
                var genes=a.Schedule(i,1,e,settings,out int seed,out int candidate,out string partition);
                if(partition=="discovery")seen.Add(seed);
                else Require(!seen.Contains(seed),"validation overlap");
                var test=p.SandboxCopy();
                foreach(var id in genes)Require(test.TryBuy(Catalog.skills.First(s=>s.id==id)),"mutation");
                a.Observe(new TrialResult{outcome="Win",candidate=candidate,fitness=i%4},1,p,Catalog,e,settings);
                a=LabProtocol.Copy(a);
            }
            Require(a.generation==2 && a.best!=null && a.validation.trials==2 && a.next==count,"checkpoint");
            foreach(MetricGoal goal in Enum.GetValues(typeof(MetricGoal)))
            {
                e.goal=goal;
                Require(AIBuildOptimizer.Score(new TrialResult{outcome="Technical",score=500},e,settings)==0,"technical");
            }
        }
    }
}
#endif
