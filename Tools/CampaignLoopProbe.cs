using System;
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using TINS.Campaign;

// Exercise the genuine results, extraction and return flow in a disposable profile.
// Deliberately bypass combat and the departure UI so runs have the same income.
var path = SessionState.GetString(CampaignProfile.PlaytestPathKey, "");
if (!EditorApplication.isPlaying || !path.Contains("CampaignWork") ||
    SceneManager.GetActiveScene().name != CampaignTravel.BaseScene || !CampaignProfile.Load().IntroVictoryClaimed)
    return "Requires an isolated post-intro profile at the Base";
var log = Path.Combine(Path.GetDirectoryName(path), "trips.txt");
const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
var type = typeof(CampaignMissionRuntime);
var finish = type.GetMethod("Finish", flags);
int stage = 0, runs = 0;
double start = EditorApplication.timeSinceStartup, next = start;
int souls = CampaignProfile.Load().souls;
void Record(string text) => File.AppendAllText(log, text + Environment.NewLine);
void Tick()
{
    double now = EditorApplication.timeSinceStartup;
    if (!Application.isPlaying || SessionState.GetString(CampaignProfile.PlaytestPathKey, "") != path || now-start>180)
    {
        EditorApplication.update -= Tick;
        Record("Interrupted at " + runs + " stage " + stage);
        return;
    }
    if (now < next) return;
    next = now + .12;
    try
    {
        var mission = CampaignMissionRuntime.Active;
        if (stage == 0 || stage == 3)
        {
            if (SceneManager.GetActiveScene().name != CampaignTravel.BaseScene || mission) return;
            var baseView = UnityEngine.Object.FindFirstObjectByType<CampaignBaseController>();
            if (!baseView || !baseView.IsReady) return;
            if (stage == 3)
            {
                int after = CampaignProfile.Load().souls;
                var active = UnityEngine.Object.FindObjectsByType<CampaignMissionRuntime>(FindObjectsSortMode.None);
                int clones = Resources.FindObjectsOfTypeAll<RunData>().Count(r=>r && !EditorUtility.IsPersistent(r));
                int enemies = UnityEngine.Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).Length;
                int memory = (int)(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576);
                Record($"run {++runs} gain {after-souls} active {active.Length} enemies {enemies} runs {clones} memory {memory} MiB");
                if (active.Length != 0 || enemies != 0 || after-souls != 220) throw new Exception("Residual state or wrong payout");
                souls=after;
                if (runs == 5) { EditorApplication.update -= Tick; Record("PASS"); return; }
                stage=0;next=now+.8;
                return;
            }
            Time.timeScale=1;
            CampaignTravel.QueueMission("velaria");
            SceneManager.LoadScene("Velaria");
            stage=1;next=now+2.5;
            return;
        }
        if (!mission) return;
        if (stage==1)
        {
            if (!mission.FurnaceReady || mission.IsIntroMission || Time.timeScale==0) return;
            finish.Invoke(mission, new object[]{true, "Probe", false});
            stage=2;
            return;
        }
        var beam=(Component)type.GetField("extractionBeam",flags).GetValue(mission);
        if (!beam) return;
        ((Health)type.GetField("playerHealth",flags).GetValue(mission)).transform.position=beam.transform.position;
        stage=3;next=now+3;
    }
    catch(Exception e) { EditorApplication.update-=Tick; Record(e.ToString()); }
}
EditorApplication.update+=Tick;
return log;
