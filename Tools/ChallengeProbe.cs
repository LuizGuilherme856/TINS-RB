using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEditor;
using TINS.Campaign;
using System.Reflection;
using System.IO;
using System.Linq;
using TMPro;
var path=SessionState.GetString(CampaignProfile.PlaytestPathKey,"");
if(!Application.isBatchMode || !EditorApplication.isPlaying || string.IsNullOrEmpty(path))return "Requires isolated Journey in batch";
var log="Library/CampaignWork/Extra-"+System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".txt";
const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
object Get(object obj,string key)=>obj.GetType().GetField(key,flags)?.GetValue(obj)??obj.GetType().GetProperty(key,flags)?.GetValue(obj);
void Set(object obj,string key,object val)=>obj.GetType().GetField(key,flags).SetValue(obj,val);
object Call(object obj,string key,params object[] args)=>obj.GetType().GetMethod(key,flags).Invoke(obj,args);
void Record(string msg)=>File.AppendAllText(log,msg+"\n");
bool Press(string key){
    var button=Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(t=>
      t.GetComponentInParent<Canvas>().sortingOrder>32000 && t.GetComponentInChildren<TMP_Text>().text.StartsWith(key));
    if(!button || !button.interactable)return false;
    button.onClick.Invoke();return true;
}
int phase=0,frame=-1;
double next=0,started=EditorApplication.timeSinceStartup;
EditorApplication.CallbackFunction check=null;
check=()=>{
    try{
        if(!EditorApplication.isPlaying||SessionState.GetString(CampaignProfile.PlaytestPathKey,"")!=path){EditorApplication.update-=check;return;}
        double now=EditorApplication.timeSinceStartup;
        if(now-started>150)throw new System.Exception("timeout "+phase);
        if(now<next || frame==Time.frameCount)return;
        frame=Time.frameCount;
        var m=CampaignMissionRuntime.Active;
        var ship=Object.FindFirstObjectByType<CampaignBaseController>();
        if(phase==0){
            if(!Press("Eclipse"))throw new System.Exception("Open the modes panel");
            phase=1;next=now+.55;
            return;
        }
        if(phase==1){
            if(!(bool)Get(Get(CampaignProfile.Load(),"logbook"),"eclipse"))throw new System.Exception("Eclipse");
            Record("PASS Eclipse");
            if(!Press("Single weapon"))throw new System.Exception("Weapon");
            phase=2;return;
        }
        if(phase==3){
            if(!ship || !ship.IsReady || SceneManager.GetActiveScene().name!=CampaignTravel.BaseScene)return;
            var book=Get(CampaignProfile.Load(),"logbook");
            if(((System.Collections.IList)Get(book,"weaponVictories")).Count==0)throw new System.Exception("no weapon victory");
            Record("PASS weapon return and mark");
            next=now+1.5;
            phase=4;return;
        }
        if(phase==4){
            if(!ship)return;
            Call(ship,"OpenModes");
            if(!Press("Endless survival"))throw new System.Exception("Survival");
            phase=5;return;
        }
        if(!m || !m.FurnaceReady)return;
        var h=(Health)Get(m,"playerHealth");
        if(m.IsResolved){
            if(phase!=2 || (int)Get(m,"EnemiesDefeated")<40)throw new System.Exception("unexpected result");
            var beam=Get(m,"extractionBeam") as Component;
            if(beam && !(bool)Get(m,"Boarding"))h.transform.position=beam.transform.position;
            if((bool)Get(m,"Boarding")){
                Record("PASS challenge kills="+(int)Get(m,"EnemiesDefeated"));
                phase=3;
            }
            return;
        }
        h.SetInvulnerableTime(60);
        var boost=Get(m,"bonuses");
        if((bool)Get(boost,"Blocking")){Call(boost,"Pick",0);return;}
        var kind=Get(m,"Mode").ToString();
        if(kind!=(phase==2?"Weapon":"Survival"))throw new System.Exception("mode "+kind);
        Time.timeScale=2;
        m.TowerLight.Radius=m.Planet.missionTargetRadius;
        foreach(var enemy in Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None)){
            enemy.ApplyCampaignFlashStun(2);
            enemy.SetDamage(999999f);
        }
        if(phase==5){
            Set(m,"defenseTime",96f);
            phase=6;next=now+2;
        }else if(phase==6){
            int waves=(int)Get(m,"endlessWave");
            Call(m,"Finish",false,"end",false);
            int record=(int)Get(Get(CampaignProfile.Load(),"logbook"),"bestEndless");
            if(waves<4 || record<96)throw new System.Exception("endless "+waves+" "+record);
            Record("PASS survival waves="+waves+" seconds="+record);
            EditorApplication.update-=check;
            EditorApplication.ExitPlaymode();
        }
    }catch(System.Exception e){Record(e.ToString());EditorApplication.update-=check;}
};
EditorApplication.update+=check;
return log;
