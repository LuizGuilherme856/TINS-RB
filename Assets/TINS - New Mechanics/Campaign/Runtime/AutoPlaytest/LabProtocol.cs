#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TINS.Campaign
{
    internal sealed class LabMission
    {
        internal readonly CampaignPlanet world;
        internal readonly string key, label, planet;
        internal readonly int node;
        internal readonly FlightMode mode;
        internal LabMission(CampaignPlanet p,int index,FlightMode flight=FlightMode.Campaign)
        {
            world=p;
            node=index;
            mode=flight;
            planet=index==-2 ? "sun" : p.id;
            key=index==-2 ? planet : planet+":"+(index<0 ? flight.ToString().ToLowerInvariant() : (index+1).ToString());
            label=index==-2 ? "Sol" : p.id+" • "+(index<0 ? flight.ToString() :
                $"{index+1} {ExpeditionTask.Resolve(p,mode,index,index)}");
        }
        internal static List<LabMission> All(CampaignCatalog catalog)
        {
            var result=new List<LabMission>();
            foreach(var p in catalog.planets)
            {
                if(p==null || !CampaignEdition.Includes(p.id)) continue;
                for(int i=0;i<(p.route ? p.SectorCount : 1);i++) result.Add(new LabMission(p,i));
                if(CampaignEdition.Demo) continue;
                result.Add(new LabMission(p,-1,FlightMode.Survival));
                result.Add(new LabMission(p,-1,FlightMode.Weapon));
            }
            if(!CampaignEdition.Demo) result.Add(new LabMission(catalog.GetPlanet("varkora"),-2));
            return result;
        }

        internal CampaignProfile Initial(CampaignCatalog catalog,Experiment e)
        {
            if(e.start==StartingPoint.Snapshot)
            {
                var snapshot=CampaignProfile.ReadSandbox();
                if(snapshot.saveLocked || (mode!=FlightMode.Campaign && !snapshot.logbook.Finished) ||
                    (node==-2 ? !SolarFinale.Ready(catalog,snapshot) :
                    !snapshot.IsUnlocked(catalog,catalog.IndexOf(planet)) || !snapshot.ClearedOrbit(world) ||
                    (world.route && node>=0 && !world.route.Open(snapshot.RouteMask(world),node))))
                    throw new ArgumentException("Setor bloqueado no save. Use Sector ou Budget.");
                return snapshot;
            }
            var point=node==-2 ? DevPoint.Sun : node<0 ? DevPoint.Postgame : DevPoint.Surface;
            var profile=new CampaignProfile().ForDevTest(catalog,world,point,Mathf.Max(0,node));
            profile.logbook.cycles=e.difficulty==LabDifficulty.Cycle ? 1 : 0;
            profile.logbook.eclipse=e.difficulty==LabDifficulty.Eclipse;
            if(e.start is StartingPoint.Budget or StartingPoint.Sequence)
            {
                profile.souls=e.souls;
                foreach(string id in catalog.planets.Select(p=>p.rewardResourceId).Where(x=>!string.IsNullOrEmpty(x)).Distinct())
                    profile.AddResource(id,e.materials);
            }
            return profile;
        }
    }

    internal static class LabProtocol
    {
        internal const string Revision="tins-driver-2";
        internal static string Home=>Path.Combine(Application.persistentDataPath,"AutoPlaytest");
        internal static string Arg(string name)
        {
            string[] args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-"+name);
            return i>=0 && i+1<args.Length ? args[i+1] : null;
        }
        internal static T Copy<T>(T item)=>JsonUtility.FromJson<T>(JsonUtility.ToJson(item));
        internal static void Save(string file,string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp=file+".tmp";
            File.WriteAllText(tmp,content);
            if(File.Exists(file)) File.Replace(tmp,file,null);
            else File.Move(tmp,file);
        }
        internal static int Stream(int seed,int channel,int index=0)
        {
            unchecked {
                uint n=(uint)seed+0x9e3779b9u*(uint)(channel+1)+0x85ebca6bu*(uint)index;
                n=(n^(n>>16))*0x7feb352du;
                n=(n^(n>>15))*0x846ca68bu;
                return (int)(n^(n>>16));
            }
        }
        internal static Experiment Command(PlaytestSettings defaults)
        {
            if(Arg("replay") is string ticket)
            {
                var recorded=JsonUtility.FromJson<ReplayTicket>(File.ReadAllText(ticket)).preset;
                recorded.runs=1;recorded.evolve=false;recorded.pair="";
                recorded.output=Arg("output")??Home;
                recorded.mode=Application.isBatchMode?PlayModeKind.Headless:PlayModeKind.Visual;
                recorded.autoSpeed=Application.isBatchMode;
                recorded.detail=true;
                return recorded;
            }
            string file=Arg("preset")??(Arg("resume") is string folder?Path.Combine(folder,"preset.json"):null);
            var e=file==null ? Copy(defaults.presets[0]) : JsonUtility.FromJson<Experiment>(File.ReadAllText(file));
            e.mode=Application.isBatchMode ? PlayModeKind.Headless : PlayModeKind.Fast;
            if(file==null)e.autoSpeed=true;
            foreach(var field in typeof(Experiment).GetFields())
            {
                string key=field.Name;
                string value=Arg(key) ?? (key=="skill"?Arg("profile"):key=="runs"?Arg("count"):null);
                if(value==null) continue;
                var type=field.FieldType;
                field.SetValue(e,type.IsEnum ? Enum.Parse(type,value,true) :
                    Convert.ChangeType(value,type,CultureInfo.InvariantCulture));
            }
            if(Arg("speed")!=null && Arg("autoSpeed")==null)e.autoSpeed=false;
            if(Arg("strategy")==null && file==null)e.strategy=defaults.pilots[(int)e.skill].defaultStrategy;
            return e;
        }
        internal static void Validate(Experiment e)
        {
            foreach(var f in typeof(Experiment).GetFields())
                if(f.FieldType.IsEnum && !Enum.IsDefined(f.FieldType,f.GetValue(e))) throw new ArgumentException(f.Name);
            if(e.runs<1 || e.runs>10000000 || e.purchaseLimit<0 || e.purchaseLimit>500 ||
                e.souls<0 || e.materials<0 || e.sequenceLength<1 ||
                !(e.maxDuration>=1 && e.maxDuration<=86400) || !(e.speed>=1 && e.speed<=100))
                throw new ArgumentException("Verifique quantidade, duração, velocidade e orçamento.");
            if(e.evolve && (!string.IsNullOrEmpty(e.pair) || e.start==StartingPoint.Sector))
                throw new ArgumentException("Busca requer orçamento ou snapshot e nenhum par.");
            if(e.start==StartingPoint.Sequence && !string.IsNullOrEmpty(e.pair))
                throw new ArgumentException("Controle por par requer partidas independentes.");
            if(e.mode==PlayModeKind.Headless && !Application.isBatchMode)
                throw new ArgumentException("Headless requer -batchmode -nographics.");
            if(e.seed==0) e.seed=Guid.NewGuid().GetHashCode()|1;
        }
    }
}
#endif
