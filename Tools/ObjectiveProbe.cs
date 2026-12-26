using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using TINS.Campaign;
using GraveyardShift.Gameplay;
using System.Reflection;
using System.IO;
using System.Linq;
using System.Collections.Generic;

var path=SessionState.GetString(CampaignProfile.PlaytestPathKey,"");
if(!Application.isBatchMode || !EditorApplication.isPlaying || string.IsNullOrEmpty(path))return "Requires isolated Journey in batch";
var log = "Library/CampaignWork/Goals-" + System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".txt";
var cat=Resources.Load<CampaignCatalog>("CampaignCatalog");
var journey=new List<(string id,int index)>();
foreach(var id in new[]{"velaria","nivora","marevia","asterim","dorsalia","varkora"})
    for(int step=id=="velaria"?1:0;step<cat.GetPlanet(id).missionsToPurify;step++)journey.Add((id,step));
const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
object Get(object obj,string key)=>obj.GetType().GetField(key,flags)?.GetValue(obj)??obj.GetType().GetProperty(key,flags)?.GetValue(obj);
void Set(object obj,string key,object val)=>obj.GetType().GetField(key,flags).SetValue(obj,val);
object Call(object obj,string key,params object[] args)=>obj.GetType().GetMethod(key,flags).Invoke(obj,args);
void Record(string msg)=>File.AppendAllText(log,msg+"\n");
int i=-1,scene=-1,frame=-1,phase=0;
double next=0,start=0;
string run="",last="";
var win=new SkillCheckBar.SkillCheckResult {hitTarget=true,accuracy=1};
EditorApplication.CallbackFunction check=null;
check=()=>{
    try {
        if(!EditorApplication.isPlaying || SessionState.GetString(CampaignProfile.PlaytestPathKey,"")!=path){EditorApplication.update-=check;return;}
        double now=EditorApplication.timeSinceStartup;
        if(now<next || frame==Time.frameCount)return;
        frame=Time.frameCount;
        var m=CampaignMissionRuntime.Active;
        var activeScene=SceneManager.GetActiveScene();
        if(i>=0 && now-start>85){
            Record("TIMEOUT "+run+" "+last+" phase="+phase+" scale="+Time.timeScale);
            phase=0;
        }
        if(phase==0){
            if(++i==journey.Count){
                EditorApplication.update-=check;Record("DONE");EditorApplication.ExitPlaymode();return;
            }
            Time.timeScale=1;
            AudioListener.volume=0;
            string planet=journey[i].id;
            int index=journey[i].index;
            var p=new CampaignProfile();
            p.CompleteIntroMission(cat.GetPlanet("velaria"));
            p.planetProgress.Clear();
            foreach(var world in cat.planets)p.planetProgress.Add(new CampaignPlanetProgress{planetId=world.id,missionsCompleted=world.id==planet?index:world.missionsToPurify});
            p.inheritedFlash=true;
            foreach(var hint in new[]{"cache-timing","flash-stunned","dash-use","flash-recharge-timing","ship-board-visited"})p.MarkJourneyHint(hint);
            if(!p.Save())throw new System.Exception("isolated save failed");
            run=planet+" "+index;
            last="loading";
            start=now;
            scene=activeScene.handle;
            CampaignTravel.QueueMission(planet);
            SceneManager.LoadScene(CampaignTravel.ChooseMissionScene(planet,null));
            phase=1;
            next=now+1.5;
            return;
        }
        if(activeScene.handle==scene)return;
        if(phase==3 && activeScene.name==CampaignTravel.BaseScene){
            var profile=CampaignProfile.Load();
            var expected=journey[i];
            var ok=profile.MissionsOn(expected.id)==expected.index+1;
            Record((ok?"PASS ":"FAIL ")+run+" "+last+" souls="+profile.souls+" MB="+UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576);
            next=now+1.25;
            phase=0;
            return;
        }
        if(!m || !m.FurnaceReady || !m.Planet.enemySettings)return;
        var hero=(Health)Get(m,"playerHealth");
        hero.SetInvulnerableTime(60);
        var task=Get(m,"Task");
        var kind=Get(task,"Kind").ToString();
        var loot=Get(m,"resourceCaches");
        var bonus=Get(m,"bonuses");
        int choices=bonus==null?2:(int)Get(bonus,"count");
        last=kind+" bonuses="+choices+" targets="+Get(task,"completed")+" caches="+(loot==null?0:Get(loot,"Opened"));
        if(phase==1){
            Record("RUN "+run+" "+kind+" "+activeScene.name);
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(log+"-"+i+".png"));
            phase=2;
        }
        if(m.IsResolved){
            phase=3;
            var beam=Get(m,"extractionBeam") as Component;
            if(beam && !(bool)Get(m,"Boarding"))hero.transform.position=beam.transform.position;
            return;
        }
        if(bonus!=null && (bool)Get(bonus,"Blocking")){Call(bonus,"Pick",0);return;}
        Time.timeScale=2;
        m.TowerLight.Radius=Mathf.Lerp(m.Planet.initialLightRadius,m.Planet.missionTargetRadius,choices==0?.37f:choices==1?.72f:1f);
        foreach(var e in Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None)){
            e.ApplyCampaignFlashStun(2);
            e.SetDamage(999999f);
        }
        if(choices<2)return;
        if(kind=="Hunt")Set(task,"nextSpawn",0f);
        if(kind=="Siege")Set(task,"time",500f);
        if(kind=="Rescue"){
            var animal=Get(m,"rescueCat");
            if(!(bool)Get(animal,"Befriended")){
                hero.transform.position=(Vector2)Get(animal,"Position");
                Call(animal,"TryInteract");Call(animal,"OnResult",win);
            }
        }
        if(kind=="Purify")Call(task,"Flash",(Vector2)hero.transform.position,Vector2.right,80f,180f);
        if(kind=="Expedition" && (int)Get(loot,"Opened")<2){
            var list=(List<SpriteRenderer>)Get(loot,"remaining");
            Set(loot,"activeCache",list[0]);Set(loot,"stage",1);Set(loot,"stageCount",1);Call(loot,"ResolveTiming",win);
        }
    }catch(System.Exception e){EditorApplication.update-=check;Record("EXCEPTION "+run+" "+e);EditorApplication.ExitPlaymode();}
};
EditorApplication.update+=check;
return log;
