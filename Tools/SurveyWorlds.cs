using UnityEditor;
using UnityEngine;
using TINS.Campaign;
using UnityEngine.SceneManagement;
using System.Linq;
using System.IO;
var test = SessionState.GetString(CampaignProfile.PlaytestPathKey, "");
if (!Application.isPlaying || !Application.isBatchMode || string.IsNullOrEmpty(test)) return "Requires the isolated Journey test";
var log = "Library/CampaignWork/Survey-" + System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".txt";
var all = new[]{"nivora","marevia","asterim","dorsalia","varkora"};
var c = Resources.Load<CampaignCatalog>("CampaignCatalog");
int i = -1;
double next = 0;
int scene = -1;
EditorApplication.CallbackFunction tick = null;
tick = () => {
    try {
        if (!EditorApplication.isPlaying || SessionState.GetString(CampaignProfile.PlaytestPathKey,"") != test) {
            EditorApplication.update -= tick;
            return;
        }
        if (EditorApplication.timeSinceStartup < next) return;
        var m=CampaignMissionRuntime.Active;
        if (i>=0) {
            if (m && (m.gameObject.scene.handle == scene || !m.FurnaceReady) && EditorApplication.timeSinceStartup < next+9) return;
            string info = m ? m.Planet?.id + " " + m.enabled + " " + m.FurnaceReady + " " + m.TowerLight?.Radius : "MISSING";
            var floors=Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Where(e=>e.enabled && e.name=="Expedition floor").Select(e=>e.sprite.name);
            File.AppendAllText(log, all[i/5]+" "+(i%5)+" => "+info+" "+string.Join(" ",floors)+" enemies="+Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).Length+" timeScale="+Time.timeScale+"\n");
        }
        i++;
        if (i >= all.Length * 5) {
            EditorApplication.update -= tick;
            File.AppendAllText(log,"Done\n");
            EditorApplication.ExitPlaymode();
            return;
        }
        string id=all[i/5];
        var p = new CampaignProfile();
        foreach(var planet in c.planets)
            p.planetProgress.Add(new CampaignPlanetProgress {planetId=planet.id,missionsCompleted=planet.id==id ? i%5 : planet.missionsToPurify});
        p.inheritedFlash=true;
        foreach (var hint in new[]{"cache-timing","flash-stunned","dash-use","flash-recharge-timing"})p.MarkJourneyHint(hint);
        if (!p.Save()) throw new System.Exception("Isolated save failed");
        Time.timeScale = 1;
        AudioListener.volume=0;
        scene = SceneManager.GetActiveScene().handle;
        CampaignTravel.QueueMission(id);
        SceneManager.LoadScene(CampaignTravel.ChooseMissionScene(id,null));
        next = EditorApplication.timeSinceStartup + 3.5;
    } catch (System.Exception e) {
        EditorApplication.update -= tick;
        File.AppendAllText(log,e.ToString());
        EditorApplication.ExitPlaymode();
    }
};
EditorApplication.update += tick;
return log;
