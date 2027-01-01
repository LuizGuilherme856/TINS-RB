#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using UnityEngine;
using UnityEngine.Profiling;

namespace TINS.Campaign
{
    [Serializable] internal sealed class ReplayTicket
    {
        public string pilot,profile,scene,driver;
        public int seed;
        public Experiment preset;
        public SearchSettings search;
        public LabLimits limits;
        public List<Purchase> purchases;
    }

    internal sealed partial class SimulationManager
    {
        private TrialResult row;
        private ReplayTicket replay;
        private SimulationRecorder recorder;
        private double realStart;
        private int baselineSouls,baselineMaterials;
        private void BeginRecord()
        {
            realStart=clock.Real;
            var p=PlaytestSession.Profile;
            row=new TrialResult
            {
                experiment=id,id=(number+1).ToString("D7"),index=number,utc=DateTime.UtcNow.ToString("O"),
                game=Application.version,version=config.version,driver=LabProtocol.Revision,seed=seed,
                profile=config.skill.ToString(),strategy=config.strategy.ToString(),mode=config.mode.ToString(),
                difficulty=config.difficulty.ToString(),start=config.start.ToString(),mission=config.mission,
                objective=config.goal.ToString(),initialSouls=p.souls,
                sequenceStep=config.start==StartingPoint.Sequence?number%config.sequenceLength:0
            };
        }
        partial void StartRecord()
        {
            var p=PlaytestSession.Profile;
            if(replay!=null)
            {
                if(!CampaignTravel.IsMissionScene(replay.scene))throw new ArgumentException("Cena inválida para replay");
                scene=replay.scene;
            }
            row.scene=scene;
            row.build=string.Join(",",p.skillRanks.Where(x=>x.rank>0).Select(x=>x.skillId+"="+x.rank).OrderBy(x=>x,StringComparer.Ordinal))+"|"+p.SelectedWeaponSkillId;
            row.finalRanks=p.skillRanks.Sum(x=>x.rank);
            baselineSouls=p.souls;
            baselineMaterials=p.resources.Sum(x=>x.amount);
            row.spent=replay==null ? row.initialSouls-baselineSouls : row.purchases.Sum(x=>x.souls);
            row.spentMaterials=row.purchases.Sum(x=>x.materials);
            row.cost=p.skillPurchases.Sum(x=>x.soulsPaid+x.resourcePaid*settings.search.materialValue);
            var path=Path.Combine(directory,"runs",row.id);
            var ticket=new ReplayTicket{seed=seed,driver=row.driver,profile=JsonUtility.ToJson(p),pilot=JsonUtility.ToJson(tuning),
                scene=scene,preset=config,search=settings.search,limits=settings.limits,purchases=row.purchases};
            LabProtocol.Save(path+".json",JsonUtility.ToJson(ticket));
            recorder=new SimulationRecorder(row,settings.limits,config.detail?path+".events.jsonl":null);
        }
        partial void RecordStep()=>recorder.Frame(run,bot,elapsed);
        partial void FinalRecord(string result,string reason)
        {
            var p=PlaytestSession.Profile;
            row.outcome=result;row.reason=reason;row.seconds=elapsed;row.unscaled=unscaled;
            row.real=(float)(clock.Real-realStart);
            row.requested=clock.Requested;row.rate=elapsed/Mathf.Max(.001f,row.real-row.loading);
            row.fps=clock.Fps;
            row.managedMB=GC.GetTotalMemory(false)/1048576f;
            row.allocatedMB=Profiler.GetTotalAllocatedMemoryLong()/1048576f;
            row.left=p.souls;row.remaining=p.resources;
            row.gained=p.souls-baselineSouls;
            row.earnedMaterials=p.resources.Sum(x=>x.amount)-baselineMaterials;
            recorder.Finish(run);
            recorder.Dispose();recorder=null;
            row.wasted=Mathf.Max(0,row.souls-row.gained);
            // The campaign has no arcade score. Keep this proxy distinct from resources actually banked.
            row.score=row.kills+100*row.progress+(row.Won?200:0);
            row.efficiency=row.score/(row.cost+1);
            row.income=(row.gained+row.earnedMaterials*settings.search.materialValue)*60/Mathf.Max(1,elapsed);
            Evaluate();
            TrackSummary(row);
            File.AppendAllText(Path.Combine(directory,"runs.jsonl"),JsonUtility.ToJson(row)+"\n");
            string file=Path.Combine(directory,"summary.csv");
            if(!File.Exists(file))File.WriteAllText(file,"id,seed,profile,strategy,mission,outcome,seconds,kills,shots,hits,dps,progress,income,cost,fitness\n");
            File.AppendAllText(file,FormattableString.Invariant(
                $"{row.id},{seed},{row.profile},{row.strategy},{row.mission},{result},{elapsed:F3},{row.kills},{row.shots},{row.hits},{row.dps:F3},{row.progress:F4},{row.income:F3},{row.cost:F2},{row.fitness:F5}\n"));
        }
        partial void CloseFiles()=>recorder?.Dispose();
    }
}
#endif
