using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEditor;
using TINS.Campaign;
using System.Reflection;
using System.IO;
using System.Linq;
var path=SessionState.GetString(CampaignProfile.PlaytestPathKey,"");
if(!Application.isBatchMode || !EditorApplication.isPlaying || string.IsNullOrEmpty(path))return "Requires isolated Journey in batch";
var ship=Object.FindFirstObjectByType<CampaignBaseController>();
if(!ship || !ship.IsReady)return "Load the ship first";
var log="Library/CampaignWork/Crew-"+System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".txt";
const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
object Get(object obj,string key)=>obj.GetType().GetField(key,flags)?.GetValue(obj)??obj.GetType().GetProperty(key,flags)?.GetValue(obj);
object Call(object obj,string key,params object[] args)=>obj.GetType().GetMethod(key,flags).Invoke(obj,args);
void Record(string msg)=>File.AppendAllText(log,msg+"\n");
var crew=Get(ship,"crew");
if((bool)Get(crew,"Joined"))return "Already paired";
var x=(Gamepad)InputSystem.AddDevice("Gamepad","TINS-Xbox");
var s=(Gamepad)InputSystem.AddDevice("Gamepad","TINS-PlayStation");
int phase=0,frame=-1;
double next=0,started=EditorApplication.timeSinceStartup;
Vector2 a0=default,b0=default;
int ammo=-1,flash=-1;
EditorApplication.CallbackFunction check=null;
void End(){
    EditorApplication.update-=check;
    if(x.added)InputSystem.RemoveDevice(x);
    if(s.added)InputSystem.RemoveDevice(s);
}
check=()=>{
    try {
        if(!EditorApplication.isPlaying||SessionState.GetString(CampaignProfile.PlaytestPathKey,"")!=path){End();return;}
        double now=EditorApplication.timeSinceStartup;
        if(now-started>70)throw new System.Exception("timeout "+phase);
        if(now<next || frame==Time.frameCount)return;
        frame=Time.frameCount;
        if(phase==0){
            if(InputPromptDeviceDetector_TechBooh.Detect(x)!=InputPromptDeviceType.Xbox ||
                InputPromptDeviceDetector_TechBooh.Detect(s)!=InputPromptDeviceType.PlayStation)
                throw new System.Exception("icons");
            Call(crew,"Join",x,s);
            phase=1;next=now+.8;
            return;
        }
        if(phase==1){
            if(!(bool)Get(crew,"Joined"))throw new System.Exception("guest missing");
            Record("PASS ship pair "+Get(Get(crew,"host"),"Device")+" "+Get(Get(crew,"guest"),"Device"));
            InputSystem.QueueStateEvent(s,new GamepadState().WithButton(GamepadButton.Start));
            phase=2;next=now+.3;
            return;
        }
        if(phase==2){
            InputSystem.QueueStateEvent(s,new GamepadState());
            if(!(bool)Get(crew,"Ready"))throw new System.Exception("ready input");
            ship.ShowMissionBoard();
            phase=3;next=now+.5;return;
        }
        var mission=CampaignMissionRuntime.Active;
        if(!mission || !mission.FurnaceReady)return;
        var duo=Get(mission,"Duo");
        if(duo==null)throw new System.Exception("seat");
        var a=(Health)Get(mission,"playerHealth");
        var b=(Health)Get(duo,"Guest");
        a.SetInvulnerableTime(30);b.SetInvulnerableTime(30);
        var gun=b.GetComponentInChildren<GunManager>(true).Ammo;
        var uses=b.GetComponent<BeamMeleeUsesManager>();
        if(phase==3){
            if(Time.timeScale==0)return;
            phase=4;next=now+.8;return;
        }
        if(phase==4){
            a0=a.transform.position;b0=b.transform.position;
            ammo=gun.Rounds;flash=uses.UsesRemaining;
            var move=new GamepadState{leftStick=Vector2.down,rightStick=Vector2.right,rightTrigger=1};
            InputSystem.QueueStateEvent(s,move);
            phase=5;next=now+.48;return;
        }
        if(phase==5){
            float p1=Vector2.Distance(a0,a.transform.position);
            float p2=Vector2.Distance(b0,b.transform.position);
            Record($"Avenue p1={p1} p2={p2} ammo={ammo} -> {gun.Rounds}");
            if(p2<.2f || p1>.5f || gun.Rounds>=ammo)throw new System.Exception("movement or shot");
            InputSystem.QueueStateEvent(s,new GamepadState{rightStick=Vector2.right}.WithButton(GamepadButton.RightShoulder));
            phase=6;next=now+.25;return;
        }
        if(phase==6){
            InputSystem.QueueStateEvent(s,new GamepadState());
            if(uses.UsesRemaining>=flash)throw new System.Exception("Flash");
            Record("PASS independent inputs + Flash");
            End();
            EditorApplication.ExitPlaymode();
        }
    }catch(System.Exception e){Record(e.ToString());End();EditorApplication.ExitPlaymode();}
};
EditorApplication.update+=check;
return log;
