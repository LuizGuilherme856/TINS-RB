#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    [Serializable] internal sealed class StudyState
    {
        public AIBuildOptimizer optimizer;
        public TrialResult last;
        public string carry,initial,pilot,search,limits;
        public double survival;
        public int legitimate,timeouts;
        public int wins,errors,offset,seed;
    }

    internal sealed partial class SimulationManager
    {
        private AIBuildOptimizer optimizer;
        private AISkillTreeStrategy shopper;
        private readonly Dictionary<string,int> visits=new();
        private string modelPath,context,partition;
        private string[] warm,genes,pair;
        private int candidate,cell,offset;
        private TrialResult prior;
        private int Length=>config.start==StartingPoint.Sequence?config.sequenceLength:1;
        private static string[] Parse(string ids)=>(ids??"").Split(new[]{',',' ',';','\n'},StringSplitOptions.RemoveEmptyEntries);
        private string ContextKey()
        {
            string ranks=string.Join(",",initial.skillRanks.Select(x=>x.skillId+"="+x.rank));
            string balance=string.Join(",",initial.resources.Select(x=>x.resourceId+"="+x.amount));
            string key=$"{config.version}/{config.mission}/{config.skill}/{config.difficulty}/{config.goal}/{config.start}/"+
                $"{LabProtocol.Revision}/{JsonUtility.ToJson(tuning)}/{Length}/{initial.souls}/{initial.SelectedWeaponSkillId}/{ranks}/{balance}/{config.maxDuration:R}/"+
                $"{initial.logbook.cycles}/{initial.logbook.eclipse}/{config.purchaseLimit}/{JsonUtility.ToJson(settings.search)}";
            return Hash128.Compute(key).ToString();
        }
        partial void InitializeStudy()
        {
            if(PlaytestSession.CommandLine && replay==null)
            {
                string patch=LabProtocol.Arg("settings");
                if(patch!=null)JsonUtility.FromJsonOverwrite(File.ReadAllText(patch),settings);
            }
            pair=Parse(config.pair);
            genes=Parse(config.fixedBuild);
            context=ContextKey();
            modelPath=Path.Combine(LabProtocol.Home,"Models",context+".json");
            warm=Array.Empty<string>();
            if(File.Exists(modelPath) && config.strategy==BuildPolicy.Optimized)
                warm=JsonUtility.FromJson<Genome>(File.ReadAllText(modelPath)).genes;
            if(replay==null && PlaytestSession.CommandLine && LabProtocol.Arg("resume") is string resume)
            {
                var saved=JsonUtility.FromJson<StudyState>(File.ReadAllText(Path.Combine(resume,"checkpoint.json")));
                initial=JsonUtility.FromJson<CampaignProfile>(saved.initial);
                JsonUtility.FromJsonOverwrite(saved.pilot,tuning);
                settings.search=JsonUtility.FromJson<SearchSettings>(saved.search);
                settings.limits=JsonUtility.FromJson<LabLimits>(saved.limits);
                optimizer=saved.optimizer;
                if(!config.evolve || config.seed!=saved.seed || optimizer.context!=ContextKey())throw new ArgumentException("Contexto da busca incompatível.");
                number=optimizer.next;wins=saved.wins;faults=saved.errors;offset=saved.offset;
                carry=string.IsNullOrEmpty(saved.carry)?null:JsonUtility.FromJson<CampaignProfile>(saved.carry);
                prior=saved.last;
                RestoreSummary(saved);
                directory=Path.GetFullPath(resume);
                id=Path.GetFileName(directory.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar));
                context=optimizer.context;
                modelPath=Path.Combine(LabProtocol.Home,"Models",context+".json");
                RepairInterruptedWrite();
            }
            if(config.evolve)
            {
                if(optimizer==null)
                {
                    optimizer=new AIBuildOptimizer{context=context};
                    optimizer.Init(initial,catalog,config,settings.search,warm);
                }
                total=optimizer.Total(settings.search,Length);
            }
            else if(replay==null)
            {
                if(pair.Length!=0)
                {
                    if(pair.Length!=2 || pair[0]==pair[1] || pair.Any(x=>initial.Rank(x)>0 || genes.Contains(x)))
                        throw new ArgumentException("Informe dois IDs distintos fora da base e sem níveis iniciais.");
                    for(int i=0;i<4;i++)CheckFixed(Arm(i));
                    total=checked(config.runs*8);
                }
                else if(config.strategy==BuildPolicy.Fixed)CheckFixed(genes);
            }
            LabProtocol.Save(Path.Combine(directory,"thresholds.json"),JsonUtility.ToJson(settings.limits,true));
            LabProtocol.Save(Path.Combine(directory,"pilot.json"),JsonUtility.ToJson(tuning,true));
            LabProtocol.Save(Path.Combine(directory,"weights.json"),JsonUtility.ToJson(settings.search,true));
            if(optimizer!=null)Checkpoint();
        }
        private void RestoreSummary(StudyState saved)
        {
            survival=saved.survival;legitimate=saved.legitimate;timeouts=saved.timeouts;
        }
        private void RepairInterruptedWrite()
        {
            string file=Path.Combine(directory,"runs.jsonl");
            if(!File.Exists(file))return;
            string tmp=file+".repair";
            using(var writer=new StreamWriter(tmp))
                foreach(string line in File.ReadLines(file).Take(number))writer.WriteLine(line);
            File.Replace(tmp,file,null);
            string table=Path.Combine(directory,"summary.csv");
            if(!File.Exists(table))return;
            using(var writer=new StreamWriter(tmp))
                foreach(string line in File.ReadLines(table).Take(number+1))writer.WriteLine(line);
            File.Replace(tmp,table,null);
        }
        private string[] Arm(int i)=>Parse(config.fixedBuild).Concat(pair.Where((_,j)=>(i&(1<<j))!=0)).ToArray();
        private void CheckFixed(string[] build)
        {
            if(build.Length>config.purchaseLimit)throw new ArgumentException("Sequência maior que o limite de compras.");
            var test=new AISkillTreeStrategy(catalog,settings.search,BuildPolicy.Fixed,1,null,build,0,visits);
            test.Buy(initial.SandboxCopy(),config.purchaseLimit,null);
        }
        partial void PrepareStudy(ref CampaignProfile basis)
        {
            partition="sample";candidate=-1;
            if(number%Length==0){offset=0;prior=null;}
            if(replay!=null)
            {
                seed=replay.seed;
                partition="replay";
            }
            else if(optimizer!=null)
            {
                genes=optimizer.Schedule(number,Length,config,settings.search,out seed,out candidate,out partition);
            }
            else if(pair.Length==2)
            {
                int block=number/4;
                cell=(number%4+(LabProtocol.Stream(config.seed,33,block)&3))%4;
                genes=Arm(cell);
                partition=block>=config.runs?"validation":"discovery";
                seed=LabProtocol.Stream(config.seed,partition=="validation"?12:11,block%config.runs);
            }
            else if(config.strategy!=BuildPolicy.Fixed)genes=config.strategy==BuildPolicy.Optimized?warm:Array.Empty<string>();
        }
        partial void PrepareBuild()
        {
            row.generation=optimizer?.generation??-1;row.candidate=candidate;row.partition=partition;
            bool controlled=pair.Length==2;
            if(controlled)
            {
                row.group=new[]{"none","A","B","AB"}[cell];
                row.pair=config.pair;
                row.strategy="Fixed";
            }
            var policy=controlled?BuildPolicy.Fixed:config.strategy;
            shopper=new AISkillTreeStrategy(catalog,settings.search,policy,LabProtocol.Stream(seed,3),prior,
                genes,number,visits);
            if(replay!=null)row.purchases.AddRange(replay.purchases);
            else
            {
                var p=PlaytestSession.Profile;
                offset=shopper.Buy(p,config.purchaseLimit,row.purchases,0,offset);
                foreach(var buy in row.purchases)
                {
                    visits.TryGetValue(buy.id,out int seen);visits[buy.id]=seen+1;
                }
                nextSkill=offset<genes.Length?genes[offset]:"Sem compra programada";
            }
        }
        partial void SelectCard(CampaignMissionBonus bonus,ref int choice)
        {
            choice=shopper.Card(bonus,bot.Current,row);
        }
        partial void Evaluate()=>row.fitness=AIBuildOptimizer.Score(row,config,settings.search);
        partial void EndStudyRun()
        {
            prior=row;
            if(optimizer==null || row.outcome=="Cancelled")return;
            optimizer.Observe(row,Length,initial,catalog,config,settings.search);
            Checkpoint();
            if(optimizer.best==null)return;
            LabProtocol.Save(Path.Combine(directory,"best.json"),JsonUtility.ToJson(optimizer.best,true));
            if(number==total && optimizer.validation.trials==settings.search.validation*Length)
                LabProtocol.Save(modelPath,JsonUtility.ToJson(optimizer.validation,true));
        }
        private void Checkpoint()
        {
            var state=new StudyState{seed=config.seed,survival=survival,legitimate=legitimate,timeouts=timeouts,optimizer=optimizer,wins=wins,errors=faults,offset=offset,
                carry=carry==null?"":JsonUtility.ToJson(carry),last=prior,initial=JsonUtility.ToJson(initial),
                search=JsonUtility.ToJson(settings.search),limits=JsonUtility.ToJson(settings.limits),pilot=JsonUtility.ToJson(tuning)};
            LabProtocol.Save(Path.Combine(directory,"checkpoint.json"),JsonUtility.ToJson(state));
        }
    }
}
#endif
