using UnityEditor;
using UnityEngine;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using TINS.Campaign;
if(!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)return "Need normal prices in batch edit mode";
var c=Resources.Load<CampaignCatalog>("CampaignCatalog");
string file="Library/CampaignWork/Economy-"+System.Guid.NewGuid().ToString("N")+".tsv";
var details=new List<string>{"route\tworld\tstage\tminIncome\tavailable\tpick\tbalance"};
var output=new List<string>();
foreach(string third in new[]{"marevia","asterim"}){
    var p=new CampaignProfile();
    int missed=0,income=0;
    var order=third=="marevia"?new[]{"velaria","nivora","marevia","dorsalia","asterim","varkora"}:new[]{"velaria","nivora","asterim","marevia","dorsalia","varkora"};
    for(int cycle=0;cycle<2;cycle++){
        foreach(var id in order){
            var planet=c.GetPlanet(id);
            if(!p.IsUnlocked(c,c.IndexOf(id)))throw new System.Exception(id);
            for(int i=(cycle>0 && id=="velaria"?1:0);i<planet.missionsToPurify;i++){
                int old=p.souls;
                if(id=="velaria" && i==0){
                    var tutorial=(CampaignPlanet)typeof(CampaignPlanet).GetMethod("CopyForMission",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(planet,null);
                    tutorial.rewardPerMission=0;
                    p.souls+=CampaignMissionTutorial.SoulGoal;
                    p.CompleteIntroMission(tutorial);
                }else{
                    p.souls+=planet.ExpeditionSouls(0,true);
                    p.CompleteMission(planet);
                }
                income+=p.souls-old;
                if(cycle==1)continue;
                var available=c.skills.Where(s=>p.CanBuy(s)).OrderByDescending(s=>s.CostForRank(p.Rank(s.id))).ToArray();
                var choice=!p.HasFlash?c.FlashSkill:available.FirstOrDefault();
                if(!choice || !p.TryBuy(choice))missed++;
                details.Add($"{third}\t{id}\t{i+1}\t{income}\t{available.Length}\t{choice?.id}\t{p.souls}");
            }
        }
        if(cycle==0)output.Add($"{third} missed={missed} first income={income} balance={p.souls}");
    }
    for(int i=0;i<100;i++)foreach(var s in c.skills)p.TryBuy(s);
    output.Add($"{third} total={income} costs={income-p.souls} balance={p.souls} incomplete="+string.Join(",",c.skills.Where(s=>s.maximumRank>p.Rank(s.id)).Select(s=>s.id)));
}
File.WriteAllLines(file,details);
return new{file,output};
