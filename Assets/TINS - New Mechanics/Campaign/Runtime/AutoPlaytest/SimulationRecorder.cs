#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TINS.Campaign
{
    [Serializable]
    internal sealed class TrialResult
    {
        public string experiment,id,utc,game,version,driver,profile,strategy,difficulty,mission,objective,mode,start,
            outcome,reason,scene,weapon,build,fatal,partition="sample",group="",pair="";
        public int seed,index,generation=-1,candidate=-1,sequenceStep;
        public float requested,real,seconds,unscaled,loading,rate,fps,managedMB,allocatedMB;
        public int flashes,shots,hits,kills,bosses,bossKills,coreLife,encircled,recoveries,decisions;
        public float damage,dps,peak,received,idleDamage,nearest,distance,stationary,danger,reaction,
            progress,score,efficiency,income,cost,fitness,x,y,groundX,groundY;
        public int souls,delivered,materials,wasted,spent,spentMaterials,gained,earnedMaterials,left,initialSouls,finalRanks;
        public List<CampaignResourceAmount> remaining;
        public List<Purchase> purchases=new();
        public List<Bucket> sources=new(),enemies=new(),defeated=new();
        public List<Sample> curve=new();
        public List<Wound> wounds=new();
        public List<string> bonuses=new();
        public bool Valid=>outcome is "Win" or "Loss" or "Timeout";
        public bool Won=>outcome=="Win";
    }
    [Serializable] internal sealed class Bucket
    {
        public string name;
        public int n;
        public float sum;
    }
    [Serializable] internal sealed class Purchase
    {
        public string[] available;
        public string id,resource;
        public int level,souls,materials;
        public float at,beforeDps,afterDps,beforeProgress,afterProgress;
    }
    [Serializable] internal struct Sample
    {
        public float t,dps,received,progress;
        public int kills,core,souls,delivered,material,near;
    }
    [Serializable] internal struct Wound { public float t,x,y,amount;public string source; }

    internal sealed class SimulationRecorder : IDisposable
    {
        [Serializable] private sealed class Entry
        {
            public string type,source,target;
            public float t,value,x,y;
            public int shot,enemyId;
        }
        internal static SimulationRecorder Live {get;private set;}
        internal int currentShot;
        private readonly Entry entry=new();
        private readonly TrialResult r;
        private readonly LabLimits limits;
        private readonly StreamWriter events;
        private readonly Dictionary<EnemyHealth,float> entered=new();
        private readonly Dictionary<EnemyHealth,int> identities=new();
        private int spawnSerial;
        internal int EnemyId(EnemyHealth enemy)=>enemy && identities.TryGetValue(enemy,out int id) ? id : 0;
        private readonly HashSet<EnemyHealth> bosses=new();
        private readonly HashSet<int> hit=new();
        private readonly Queue<(float t,float damage)> peak=new();
        private Vector2 previous,center;
        private float time,rolling,nearestTime,periodDamage,lastSample,nextSample,lastDecision=-1;
        private bool started,surrounded,hitThisFrame;
        private int souls,materials;
        internal SimulationRecorder(TrialResult data,LabLimits thresholds,string detail)
        {
            r=data;limits=thresholds;
            if(detail!=null)events=new StreamWriter(detail,false,new System.Text.UTF8Encoding(false),65536);
            Live=this;
            EnemyHealth.CampaignActivated+=Spawn;
        }
        internal static string Kind(EnemyHealth enemy)=>enemy && enemy.enemyData ?
            enemy.enemyData.name : enemy ? enemy.gameObject.name : "Infest";
        private void Event(string type,Vector2 point,string source=null,string target=null,float value=0,int shot=0,int enemyId=0)
        {
            if(events==null)return;
            entry.type=type;entry.source=source;entry.target=target;entry.enemyId=enemyId;
            entry.t=time;entry.x=point.x;entry.y=point.y;entry.value=value;entry.shot=shot;
            events.WriteLine(JsonUtility.ToJson(entry));
        }
        private static void Add(List<Bucket> buckets,string name,float v)
        {
            for(int i=0;i<buckets.Count;i++)
            {
                if(buckets[i].name!=name)continue;
                buckets[i].sum+=v;buckets[i].n++;return;
            }
            buckets.Add(new Bucket{name=name,n=1,sum=v});
        }
        private void Spawn(EnemyHealth enemy)
        {
            if(!enemy)return;
            entered[enemy]=time;
            bosses.Remove(enemy);
            if(events!=null)identities[enemy]=++spawnSerial;
            Event("spawn",enemy.transform.position,Kind(enemy),enemyId:spawnSerial);
        }
        internal void Boss(EnemyHealth e)
        {
            if(!bosses.Add(e))return;
            r.bosses++;Event("boss",e.transform.position,Kind(e));
        }
        internal void Kill(EnemyHealth enemy)
        {
            if(!enemy)return;
            bool boss=bosses.Remove(enemy);
            if(boss)r.bossKills++;
            string kind=Kind(enemy);
            float age=entered.TryGetValue(enemy,out float t)?time-t:-1;
            if(age>=0)Add(r.defeated,(boss?"boss/":"")+kind,age);
            Event(boss?"bossKill":"kill",enemy.transform.position,kind,null,age,enemyId:EnemyId(enemy));
            entered.Remove(enemy);
        }
        internal void Shot(GunData gun,Vector2 p)
        {
            currentShot=++r.shots;r.weapon=gun.name;
            float interval=gun.gunType==GunType.burst ? gun.burstRate :
                gun.fireRate*(CampaignMissionRuntime.Active?.FireInterval??1f);
            Event("shot",p,r.weapon,null,interval,currentShot);
        }
        internal void Flash(Vector2 position,int remaining)
        {
            r.flashes++;
            Event("flash",position,null,null,remaining);
        }
        // Combat time stops when the contract resolves. Movement continues through boarding,
        // so detach the instrumented weapon before subsequent inputs can reuse the final timestamp.
        internal void Resolved(bool victory)
        {
            Event("resolved",previous,victory?"boarding":"loss");
            if(Live==this)Live=null;
            EnemyHealth.CampaignActivated-=Spawn;
        }
        internal void Heart(float amount)=>Deal("Heart",center,amount);
        internal void Damage(EnemyHealth enemy,float amount)=>Deal(Kind(enemy),enemy.transform.position,amount,EnemyId(enemy));
        private void Deal(string kind,Vector2 p,float amount,int enemyId=0)
        {
            if(amount<=0 || !float.IsFinite(amount))return;
            string source=DamageOrigin.Source??"other";
            if(DamageOrigin.Shot>0 && hit.Add(DamageOrigin.Shot))r.hits++;
            Add(r.sources,source,amount);Add(r.enemies,kind,amount);
            r.damage+=amount;hitThisFrame=true;
            while(peak.Count>0 && peak.Peek().t<=time-limits.peakWindow)rolling-=peak.Dequeue().damage;
            peak.Enqueue((time,amount));rolling+=amount;
            r.peak=Mathf.Max(r.peak,rolling/limits.peakWindow);
            Event("damage",p,source,kind,amount,DamageOrigin.Shot,enemyId);
        }
        internal void Taken(TowerController core,int amount)
        {
            if(!core)return;
            Vector2 p=core.transform.position;
            string source=DamageOrigin.Source??"Infest";
            r.received+=amount;
            if(core.currentLife<=amount){r.fatal=source;r.x=p.x;r.y=p.y;}
            r.wounds.Add(new Wound{t=time,x=p.x,y=p.y,amount=amount,source=source});
            Event("wound",p,source,core.name,amount,enemyId:DamageOrigin.Attacker);
        }
        internal void Card(string[] pool,string chosen)
        {
            r.bonuses.Add(chosen);
            r.purchases.Add(new Purchase{id="card/"+chosen,available=pool,at=time,level=1,
                beforeDps=LocalDps(),beforeProgress=r.progress});
            Event("card",previous,chosen,string.Join(",",pool));
        }
        private float LocalDps()=>r.curve.Count>0?r.curve[r.curve.Count-1].dps:0;
        internal void Frame(CampaignMissionRuntime mission,AIPlayerController bot,float now)
        {
            time=now;
            float dt=Time.deltaTime;
            if(dt<=0)return;
            if(!started)
            {
                previous=bot.Position;
                center=mission.DefenseCore.position;
                r.groundX=center.x;r.groundY=center.y;
                started=true;
            }
            float moved=Vector2.Distance(bot.Position,previous);
            r.distance+=moved;
            if(moved<dt*.16f)r.stationary+=dt;
            previous=bot.Position;
            if(!hitThisFrame)r.idleDamage+=dt;
            hitThisFrame=false;
            var o=bot.Current;
            if(o!=null)
            {
                if(o.time!=lastDecision)
                {
                    lastDecision=o.time;
                    r.reaction+=bot.Human.Reaction;
                    r.decisions++;
                    if(events!=null)Event("decision",previous,bot.Brain.Action.ToString(),bot.Brain.Reason,bot.Human.Reaction);
                }
                if(float.IsFinite(o.nearest)){r.nearest+=o.nearest*dt;nearestTime+=dt;}
                if(o.escape)r.danger+=dt;
                if(o.occupied>=3 && !surrounded)r.encircled++;
                surrounded=o.occupied>=3;
            }
            r.recoveries=bot.Move.Recoveries;
            r.coreLife=mission.CoreLife;r.kills=mission.EnemiesDefeated;
            r.progress=Mathf.Clamp01(mission.ObjectiveProgress);
            if(souls!=mission.SoulsCollected || materials!=mission.CacheTotal)
            {
                souls=mission.SoulsCollected;materials=mission.CacheTotal;
                Event("loot",previous,mission.Planet.rewardResourceId,null,souls,materials);
            }
            if(r.delivered!=mission.SoulsDelivered)Event("delivery",previous,null,null,mission.SoulsDelivered);
            r.souls=souls;r.materials=materials;r.delivered=mission.SoulsDelivered;
            if(now>=nextSample)SampleAt(now,o?.near??0);
        }
        private void SampleAt(float t,int near)
        {
            r.curve.Add(new Sample{t=t,dps=(r.damage-periodDamage)/Mathf.Max(.016f,t-lastSample),
                core=r.coreLife,kills=r.kills,souls=r.souls,material=r.materials,
                progress=r.progress,delivered=r.delivered,near=near,received=r.received});
            periodDamage=r.damage;lastSample=t;nextSample=t+limits.sampleInterval;
            Event("sample",previous,null,null,r.progress);
        }
        internal void Finish(CampaignMissionRuntime mission)
        {
            if(mission)
            {
                r.coreLife=mission.CoreLife;r.kills=mission.EnemiesDefeated;
                r.souls=mission.SoulsCollected;r.delivered=mission.SoulsDelivered;r.materials=mission.CacheTotal;
            }
            if(r.Won)r.progress=1;
            if(r.outcome=="Loss" && string.IsNullOrEmpty(r.fatal))
            {r.fatal=r.reason;r.x=center.x;r.y=center.y;}
            if(time-lastSample>.1f)SampleAt(time,0);
            r.reaction/=Math.Max(1,r.decisions);
            r.nearest/=Mathf.Max(.001f,nearestTime);
            r.dps=r.damage/Mathf.Max(.016f,r.seconds);
            foreach(var purchase in r.purchases)
            {
                float sum=0;int n=0;
                foreach(var sample in r.curve)
                    if(sample.t>purchase.at && sample.t<=purchase.at+10)
                    {sum+=sample.dps;n++;purchase.afterProgress=sample.progress;}
                purchase.afterDps=n>0?sum/n:-1;
            }
            Event("end",previous,r.outcome,r.reason);
        }
        public void Dispose()
        {
            if(Live==this)Live=null;
            EnemyHealth.CampaignActivated-=Spawn;
            events?.Dispose();
        }
    }
}
#endif
