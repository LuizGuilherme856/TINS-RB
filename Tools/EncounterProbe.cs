using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using System.Reflection;
using System.Linq;
using System.IO;
using TINS.Campaign;
using GraveyardShift.Gameplay;
var path=SessionState.GetString(CampaignProfile.PlaytestPathKey,"");
if(!Application.isBatchMode || !EditorApplication.isPlaying || string.IsNullOrEmpty(path))return "Use an isolated journey";
var log="Library/CampaignWork/Encounter-"+System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".txt";
const BindingFlags f=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance|BindingFlags.Static;
object Get(object obj,string k)=>obj.GetType().GetField(k,f)?.GetValue(obj)??obj.GetType().GetProperty(k,f)?.GetValue(obj);
void Set(object obj,string k,object value)=>obj.GetType().GetField(k,f).SetValue(obj,value);
object Call(object obj,string k,params object[] args)=>obj.GetType().GetMethod(k,f).Invoke(obj,args);
void Log(string msg)=>File.AppendAllText(log,msg+"\n");
void Test(bool ok,string msg){Log((ok?"PASS ":"FAIL ")+msg);}
string[] worlds={"velaria","nivora","marevia","asterim","dorsalia","varkora"};
var t=typeof(CampaignProfile).Assembly.GetType("TINS.Campaign.PlanetFoe");
var index=-1;
int scene=-1;
double started=0,next=0;
bool advance=true;
EditorApplication.CallbackFunction check=null;
check=()=>{
    try{
        if(!EditorApplication.isPlaying||SessionState.GetString(CampaignProfile.PlaytestPathKey,"")!=path){
            EditorApplication.update-=check;return;
        }
        double now=EditorApplication.timeSinceStartup;
        if(now<next)return;
        if(advance){
            if(++index==worlds.Length){Log("DONE");EditorApplication.update-=check;EditorApplication.ExitPlaymode();return;}
            Time.timeScale=1;
            AudioListener.volume=0;
            var planet=worlds[index];
            CampaignTravel.QueueMission(planet);
            scene=SceneManager.GetActiveScene().handle;
            advance=false;
            started=now;
            next=now+1.5;
            SceneManager.LoadScene(CampaignTravel.ChooseMissionScene(planet,null));
            return;
        }
        if(now-started>50)throw new System.Exception("timeout "+worlds[index]);
        var m=CampaignMissionRuntime.Active;
        if(SceneManager.GetActiveScene().handle==scene || !m || !m.FurnaceReady || Time.timeScale<=0)return;
        string id=m.Planet.id;
        var center=m.DefenseCore.position;
        var spawner=Object.FindFirstObjectByType<EnemySpawnManager>();
        EnemyHealth NewEnemy(Vector3 offset){
            var unit=spawner.SpawnCampaignInvader(center+offset);
            unit.transform.position=center+offset;
            return unit.GetComponent<EnemyHealth>();
        }
        var main=NewEnemy(Vector3.up*2.5f);
        var other=NewEnemy(Vector3.up*2.8f);
        var hero=(Health)Get(m,"playerHealth");
        hero.transform.position=center+Vector3.down*1.35f;
        hero.SetInvulnerableTime(60);
        m.TowerLight.Radius=8;
        foreach(bool second in new[]{false,true}){
            var kind=t.GetMethod("Resident",f).Invoke(null,new object[]{id,second});
            string name=kind.ToString();
            Call(m,"SetVariant",main,kind);
            var effect=Get(main,"Variant");
            main.transform.position=center+Vector3.up*(name=="Stalker"?10:name=="Mimic"?4:name=="Parasite"?1:2.6f);
            if(name=="Thief")BlueCrystalPickup.Spawn(main.transform.position,4);
            if(name=="Stalker")Set(effect,"next",Time.time+10f);
            else Set(effect,"next",0f);
            float before=m.TowerLight.Radius;
            Call(effect,"Update");
            bool ok=name switch{
                "Sentry"=>(float)t.GetMethod("Mitigate",f).Invoke(null,new object[]{other,10f})<6f,
                "Thief"=>(int)Get(effect,"stolen")>=4,
                "Leech"=>m.TowerLight.Radius<before,
                "Eclipse" or "Parasite"=>(SpriteRenderer)Get(effect,"field")!=null,
                "Mimic" or "Stalker"=>(bool)Get(effect,"masked"),
                "Bomber"=>(int)Get(effect,"volley")==1,
                "Shard"=>(int)Get(effect,"volley")==3,
                "Splitter"=>true,
                "Prowler" or "Runner"=>(float)Get(effect,"strike")>Time.time,
                _=>false
            };
            if(name=="Splitter"){
                var number=Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).Length;
                var split=(System.Collections.IEnumerator)Call(m,"SplitAfterDeath",(Vector2)main.transform.position);
                while(split.MoveNext()){}
                ok=Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).Length>=number+2;
            }
            Test(ok,id+" "+name);
        }
        var boss=NewEnemy(Vector3.up*3);
        var champion=System.Enum.Parse(t.GetMethod("Resident",f).ReturnType,"Champion");
        Call(m,"SetVariant",boss,champion);
        var actor=Get(boss,"Variant");
        Set(actor,"next",0f);
        Call(actor,"Update");
        Test((float)Get(actor,"strike")>Time.time,id+" boss windup");
        boss.ApplyCampaignFlashStun(3);
        Call(actor,"Update");
        Test((float)Get(actor,"strike")==0,id+" boss stagger");
        var mastery=new[]{"ChainFlash","RailShot","SolarWake","Sanctuary","SoulBurst"};
        Test(mastery.All(k=>(bool)Call(m,"Has",System.Enum.Parse(typeof(CampaignSkillEffectType),k))),id+" masteries");
        next=now+.7;
        advance=true;
    }catch(System.Exception e){Log(e.ToString());EditorApplication.update-=check;}
};
EditorApplication.update+=check;
return log;
