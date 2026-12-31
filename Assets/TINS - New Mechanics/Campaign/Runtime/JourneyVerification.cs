#if TINS_AUTOMATED && DEVELOPMENT_BUILD && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Profiling;

namespace TINS.Campaign
{
    // Included only in the validation player. The command line can never select a real save path.
    internal sealed class JourneyVerification : MonoBehaviour
    {
        internal static readonly bool Enabled=Array.IndexOf(Environment.GetCommandLineArgs(),"-tins-journey-probe")>=0;
        internal static readonly string PathForSave=Path.Combine(Application.temporaryCachePath,"Journey-"+Guid.NewGuid().ToString("N"),"probe.json");
        private static readonly string[] Order=Array.IndexOf(Environment.GetCommandLineArgs(),"-tins-west-first")>=0
            ? new[]{"velaria","nivora","asterim","marevia","dorsalia","varkora"}
            : new[]{"velaria","nivora","marevia","asterim","dorsalia","varkora"};
        private static readonly bool Capture=Array.IndexOf(Environment.GetCommandLineArgs(),"-tins-capture-run")>=0;
        private bool captured;
        private int cards;
        private static void Photo(string suffix)
        {
            if(Capture)ScreenCapture.CaptureScreenshot("preview-"+suffix+".png");
        }
        private int lastScene=-1,previous=-1,frames,errors;
        private float started,deadline,seconds,worst;
        private bool launched,ending;
        private string id;
        private int expected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if(!Enabled)return;
            var test=new GameObject("Campaign verification");
            DontDestroyOnLoad(test);
            test.AddComponent<JourneyVerification>();
            Application.runInBackground=true;
            AudioListener.volume=0;
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=60;
        }
        private void OnEnable()
        {
            Application.logMessageReceived+=Log;
            deadline=Time.realtimeSinceStartup+120;
        }
        private void OnDisable()=>Application.logMessageReceived-=Log;
        private void Log(string text,string trace,LogType level)
        {
            if(level==LogType.Error || level==LogType.Exception || level==LogType.Assert)errors++;
        }
        private void Report(string text)=>Debug.Log("[Journey] "+text);
        private void Stop(string reason)
        {
            Report("FAIL "+reason);
            enabled=false;
            Application.Quit(1);
        }
        private void Update()
        {
            if(Time.realtimeSinceStartup>deadline){Stop("timeout "+SceneManager.GetActiveScene().name+" "+id+" "+expected);return;}
            if(CampaignMissionVignette.IsLoading)return;
            var scene=SceneManager.GetActiveScene();
            if(scene.handle!=lastScene)
            {
                if(frames>0)Report($"frames={frames} meanMs={seconds*1000/frames:F1} worstMs={worst*1000:F1} allocatedMB={Profiler.GetTotalAllocatedMemoryLong()/1048576}");
                frames=0;seconds=worst=0;captured=false;cards=0;
                started=Time.realtimeSinceStartup;
                deadline=started+115;
                lastScene=scene.handle;
                Report($"scene {scene.name} {Screen.width}x{Screen.height}");
            }
            if(Time.realtimeSinceStartup-started<1.5f)return;
            if(scene.name==CampaignMainMenu.TitleScene)
            {
                if(ending)
                {
                    if(!CampaignProfile.Load().logbook.epilogue || !FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(x=>x.text=="Luiz Guilherme Aquino"))return;
                    Report((errors==0?"PASS":"FAIL")+" credits errors="+errors);
                    enabled=false; Application.Quit(errors==0?0:1);
                }
                else if(!launched && FindFirstObjectByType<CampaignMainMenu>())
                {
                    if(CampaignProfile.HasSavedProfile){Stop("profile not empty");return;}
                    id="velaria"; expected=1; launched=true;
                    CampaignMissionVignette.LoadScene(CampaignTravel.BaseScene);
                }
                return;
            }
            var popup=FindFirstObjectByType<CampaignJourneyPopup>();
            if(popup){popup.SendMessage("Dismiss");return;}
            if(CampaignMissionRuntime.Active && CampaignMissionRuntime.Active.ChoosingBonus)
            {
                if (cards++==18 && expected==1 && id=="asterim") Photo("upgrades");
                CampaignMissionRuntime.Active.VerifyMission();
                return;
            }
            if(CampaignJourneyPopup.IsOpen || CampaignInterface.Switching)return;
            var panel=FindFirstObjectByType<CampaignPanel>();
            if(panel){panel.Close();return;}
            if(CampaignPanel.Blocking)return;
            var results=FindFirstObjectByType<CampaignExpeditionResultScreen>();
            if(results)
            {
                var button=results.GetComponentInChildren<Button>();
                if(button && button.interactable)button.onClick.Invoke();
                return;
            }
            var ship=CampaignBaseController.Active;
            if(ship && ship.IsReady)
            {
                if(previous==scene.handle)return;
                var p=ship.Profile;
                if(!captured && (id=="sun" || id=="nivora" && expected==5)){
                    captured=true;
                    Photo("ship-"+id);
                    return;
                }
                if(id=="sun")
                {
                    Time.timeScale=1;
                    if(!p.logbook.sunFreed){Stop("Sun not saved");return;}
                    if(!ship.VerifyReunion())return;
                    ending=true;
                    previous=scene.handle;
                    return;
                }
                Report($"returned {id} {p.MissionsOn(id)} expected={expected} souls={p.souls}");
                if(p.MissionsOn(id)!=expected){Stop("progress");return;}
                Time.timeScale=1;
                var flash=ship.Catalog.FlashSkill;
                var choice=!p.HasFlash?flash:p.AffordableUpgrade(ship.Catalog.skills);
                if(choice && p.TryBuy(choice)){Report("purchase "+choice.id);p.Save();}
                else Report("no affordable upgrade after "+id+" "+expected);
                previous=scene.handle;
                string next=Order.FirstOrDefault(key=>!p.IsPurified(ship.Catalog.GetPlanet(key)));
                if(next==null){id="sun";ship.LaunchSun();return;}
                id=next;
                expected=p.MissionsOn(id)+1;
                ship.VerifyLaunch(ship.Catalog.IndexOf(id));
                return;
            }
            var run=CampaignMissionRuntime.Active;
            if(!run || !run.FurnaceReady)return;
            if(run.Planet.id!=id){Stop("wrong planet "+run.Planet.id);return;}
            if(!run.IsResolved && Time.timeScale>0)
            {
                frames++;seconds+=Time.unscaledDeltaTime;
                worst=Mathf.Max(worst,Time.unscaledDeltaTime);
            }
            if(!captured && frames>=145 && (expected==1 || expected==2 || id=="sun")){
                captured=true;
                Photo(id+"-"+expected);
            }
            run.VerifyMission();
        }
    }

    public sealed partial class CampaignBaseController
    {
        internal void VerifyLaunch(int index)=>LaunchMission(index);
        internal bool VerifyReunion()
        {
            if(!reunion || orange==null || !playerInput.MovementInputEnabled)return false;
            playerInput.transform.position=orange.Position+Vector2.down*.9f;
            InteractWithNearestStation();
            return launchingMission;
        }
    }

    public sealed partial class CampaignMissionRuntime
    {
        private float probeStart,probeLast;
        internal void VerifyMission()
        {
            if(resolved)
            {
                if(extractionBeam && !Boarding)playerHealth.transform.position=extractionBeam.transform.position;
                return;
            }
            playerHealth.SetInvulnerableTime(60);
            tower.currentLife=tower.maxLife;
            if(ChoosingBonus){bonuses.VerifyPick();return;}
            if(Time.timeScale<=0)return;
            Time.timeScale=3;
            if(probeStart<=0)
            {
                probeStart=Time.time;
                Debug.Log("[Journey] "+planet.id+" "+Task?.Kind);
            }
            if(Time.time-probeStart<4 || Time.time<probeLast)return;
            if((int)((Time.time-probeStart)/16)>(int)((probeLast-probeStart)/16))
                Debug.Log($"[Journey] state {planet.id} r={lightReveal.Radius}/{planet.missionTargetRadius} bonuses={bonusesChosen} enemies={EnemiesDefeated}");
            probeLast=Time.time+.18f;
            foreach(var e in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
            {
                if(e.currentHealth<=0)continue;
                e.ApplyCampaignFlashStun(1);
                e.SetDamage(999999);
            }
            if(IsIntroMission)
            {
                playerHealth.transform.position=tower.transform.position+Vector3.down*.72f;
                foreach(var soul in FindObjectsByType<BlueCrystalPickup>(FindObjectsSortMode.None))
                    if(soul.Loose)soul.CollectOnVictory(soulInventory);
                return;
            }
            float target=bonusesChosen==0?.39f:bonusesChosen==1?.74f:1;
            lightReveal.Radius=Mathf.Lerp(planet.initialLightRadius,planet.missionTargetRadius,target);
            if(bonusesChosen<2)return;
            Task.VerifyStage();
            if(rescueCat!=null && !rescueCat.Befriended && !resourceCaches.Busy)
            {
                playerHealth.transform.position=rescueCat.Position;
                rescueCat.TryInteract();
                rescueCat.VerifyPet();
            }
            if (Field?.Trail != null)
            {
                playerHealth.transform.position = Field.Trail.Next;
                if (!Field.Trail.IgniteFurnace() && soulInventory.Count == 0) soulInventory.Add(TorchTrail.Cost);
            }
        }
    }
}
#endif
