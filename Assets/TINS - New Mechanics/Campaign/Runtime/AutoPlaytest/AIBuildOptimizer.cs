#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    [Serializable]
    internal sealed class Genome
    {
        public string[] genes;
        public float sum;
        public int trials;
        public float Mean=>trials>0?sum/trials:float.NegativeInfinity;
        internal Genome Reset()=>new(){genes=genes};
    }

    // One generation uses common random numbers for all candidates. Validation holds out
    // entire seeds, including every mission within a sequence. No feedback to breeding.
    [Serializable]
    internal sealed class AIBuildOptimizer
    {
        public Genome[] population;
        public Genome best;
        public Genome validation=new();
        public int next;
        public string context;
        public int generation;
        public int Total(SearchSettings s,int length)=>
            checked((s.population*s.repeats*s.generations+s.validation)*length);
        internal void Init(CampaignProfile initial,CampaignCatalog catalog,Experiment e,SearchSettings s,string[] warm)
        {
            if(s.population<4 || s.repeats<2 || s.generations<2 || s.validation<2)
                throw new ArgumentException("Use pelo menos 4 candidatos, 2 repetições, 2 gerações e 2 validações.");
            population=new Genome[s.population];
            for(int i=0;i<population.Length;i++)
                population[i]=Generate(initial,catalog,e,s,i,i==0?warm:Array.Empty<string>(),
                    i==0?BuildPolicy.Heuristic:i%3==0?BuildPolicy.Experimental:BuildPolicy.Random);
        }

        private Genome Generate(CampaignProfile basis,CampaignCatalog catalog,Experiment e,SearchSettings s,
            int i,string[] requested,BuildPolicy policy)
        {
            var p=basis.SandboxCopy();
            var ledger=new List<Purchase>();
            int seed=LabProtocol.Stream(e.seed,31+generation,i);
            var planner=new AISkillTreeStrategy(catalog,s,requested.Length>0?BuildPolicy.Optimized:policy,
                seed,null,requested,i,new Dictionary<string,int>());
            planner.Buy(p,e.purchaseLimit,ledger);
            if(ledger.Count==0)throw new ArgumentException("A árvore não oferece compras com este orçamento e progresso.");
            return new Genome{genes=ledger.Select(x=>x.id).ToArray()};
        }
        internal string[] Schedule(int index,int length,Experiment e,SearchSettings s,out int seed,
            out int candidate,out string partition)
        {
            int block=index/length;
            int step=index%length;
            if(generation>=s.generations)
            {
                partition="validation";candidate=-1;
                seed=LabProtocol.Stream(e.seed,12,block*length+step);
                return best.genes;
            }
            partition="discovery";
            candidate=block/s.repeats%s.population;
            seed=LabProtocol.Stream(e.seed,11,(generation*s.repeats+block%s.repeats)*length+step);
            return population[candidate].genes;
        }
        internal void Observe(TrialResult result,int length,CampaignProfile basis,CampaignCatalog catalog,Experiment e,SearchSettings s)
        {
            var genome=result.candidate<0?validation:population[result.candidate];
            if(result.Valid){genome.sum+=result.fitness;genome.trials++;}
            next++;
            if(result.candidate<0 || next%(s.population*s.repeats*length)!=0)return;
            var ranking=population.Where(g=>g.trials==s.repeats*length).OrderByDescending(g=>g.Mean).ToArray();
            if(ranking.Length==0)throw new InvalidOperationException("Nenhum candidato com todas as réplicas válidas.");
            if(best==null || ranking[0].Mean>best.Mean)best=ranking[0];
            generation++;
            if(generation==s.generations){validation.genes=best.genes;return;}
            var rng=new System.Random(LabProtocol.Stream(e.seed,20,generation));
            var nextPopulation=new Genome[s.population];
            int keep=Math.Min(ranking.Length,Math.Max(1,s.population/5));
            int explore=Mathf.Clamp(Mathf.RoundToInt(s.exploration*s.population),1,s.population-keep-1);
            Genome Parent()=>ranking[rng.Next(Math.Max(1,(ranking.Length+1)/2))];
            for(int i=0;i<s.population;i++)
            {
                if(i<keep){nextPopulation[i]=ranking[i].Reset();continue;}
                var genes=new List<string>();
                if(i<s.population-explore)
                {
                    string[] left=Parent().genes,right=Parent().genes;
                    genes.AddRange(left.Take(rng.Next(left.Length+1)));
                    genes.AddRange(right.Skip(rng.Next(right.Length)));
                    if(genes.Count==0)genes.AddRange(right);
                    for(int j=0;j<genes.Count;j++)
                    {
                        if(rng.NextDouble()>=s.mutation)continue;
                        int k=rng.Next(genes.Count);
                        if(rng.NextDouble()<.5)(genes[j],genes[k])=(genes[k],genes[j]);
                        else genes[j]=catalog.skills[rng.Next(catalog.skills.Length)].id;
                    }
                }
                nextPopulation[i]=Generate(basis,catalog,e,s,i,genes.ToArray(),BuildPolicy.Random);
            }
            population=nextPopulation;
        }

        internal static float Score(TrialResult r,Experiment e,SearchSettings s)
        {
            if(!r.Valid)return 0;
            float Sat(float v,float scale)=>Mathf.Max(0,v)/(Mathf.Max(.01f,scale)+Mathf.Max(0,v));
            float win=r.Won?1:0;
            float completion=r.Won?1:Mathf.Min(.98f,r.progress);
            float time=Mathf.Clamp01(r.seconds/e.maxDuration);
            float survival=r.Won?1:time*(.25f+.75f*completion);
            float speed=r.Won?1-.8f*time:0;
            float dps=Sat(r.dps,s.dpsScale);
            float economy=Sat(r.income,s.incomeScale);
            float score=Sat(r.score,s.scoreScale);
            float tank=Sat(r.danger,s.pressureSeconds)*(1+r.coreLife)/(1f+r.received+r.coreLife);
            float efficiency=Sat(r.efficiency,s.scoreScale/100);
            // A failed early run must not win by buying once at t=0 and losing immediately.
            float window=r.Won?r.seconds:e.maxDuration;
            float tree=Sat(r.purchases.Count(p=>!p.id.StartsWith("card/"))*60/Mathf.Max(1,window),s.ranksPerMinute);
            if(!r.Won)tree*=.25f+.75f*completion;
            float exploit=Mathf.Max(dps,Sat(r.peak,2*s.dpsScale),economy,
                r.bossKills>0?speed:0,r.stationary/Mathf.Max(.1f,r.seconds)*completion,
                r.received==0?completion:0);
            float balanced=s.victory*win+s.survival*survival+s.speed*speed+s.progress*completion+s.tank*tank+
                s.damage*dps+s.income*economy+s.score*score+s.tree*tree+s.efficiency*efficiency;
            float sum=s.victory+s.survival+s.speed+s.progress+s.tank+s.damage+s.income+s.score+s.tree+s.efficiency;
            return e.goal switch
            {
                MetricGoal.WinRate=>win,MetricGoal.Survival=>survival,MetricGoal.Speedrun=>speed,
                MetricGoal.Damage=>dps,MetricGoal.Tank=>tank,MetricGoal.Economy=>economy,
                MetricGoal.Efficiency=>efficiency,MetricGoal.Progression=>tree,MetricGoal.ExploitDiscovery=>exploit,
                MetricGoal.Score=>score,_=>balanced/Mathf.Max(.001f,sum)
            };
        }
    }
}
#endif
