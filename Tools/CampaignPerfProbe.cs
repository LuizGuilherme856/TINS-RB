using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using TINS.Campaign;

// Call via Unity script eval during an isolated run. Set TINS.Probe.Label before each sample.
var path = SessionState.GetString(CampaignProfile.PlaytestPathKey, "");
if (!Application.isPlaying || !path.Contains("CampaignWork")) return "Requires an isolated campaign";
var log = Path.Combine(Path.GetDirectoryName(path), "timing.txt");
var label = SessionState.GetString("TINS.Probe.Label", "baseline");
SessionState.EraseString("TINS.Probe.Label");
var names = new[]{"PlayerLoop","BehaviourUpdate","Physics2D.Simulate","GC Allocated In Frame","Total Used Memory","GC Used Memory","Main Thread"};
var list = new List<ProfilerRecorderHandle>();
ProfilerRecorderHandle.GetAvailable(list);
var handles = list.Select(h=>ProfilerRecorderHandle.GetDescription(h)).Where(d=>names.Contains(d.Name)).ToArray();
int frames = 120, last = Time.frameCount;
var probes = handles.Select(desc=>ProfilerRecorder.StartNew(desc.Category, desc.Name, frames)).ToArray();
double start=EditorApplication.timeSinceStartup;
int n=0;
var initial=SceneManager.GetActiveScene();
int Enemies()=>UnityEngine.Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).Count(e=>e.currentHealth>0);
int enemies=Enemies();
void Sample()
{
    bool stop=!Application.isPlaying || SceneManager.GetActiveScene()!=initial || EditorApplication.timeSinceStartup - start > 30;
    if (!stop && last==Time.frameCount) return;
    last=Time.frameCount;
    if (!stop && ++n<frames+8) return;
    EditorApplication.update-=Sample;
    try
    {
        var report=label+" n="+n+" live="+enemies+"->"+Enemies()+" timeScale="+Time.timeScale;
        for(int i=0;i<probes.Length;i++)
        {
            var values=new List<ProfilerRecorderSample>();
            probes[i].CopyTo(values);
            if(values.Count==0) continue;
            var data=values.Select(v=>v.Value).OrderBy(v=>v).ToArray();
            var desc=handles[i];
            double unit=desc.Name=="GC Allocated In Frame" ? 1024d : desc.UnitType.ToString()=="Bytes" ? 1048576d : 1000000d;
            report+=FormattableString.Invariant($" | {desc.Name} {data[data.Length/2]/unit:0.###}/{data[(data.Length-1)*95/100]/unit:0.###}/{data.Last()/unit:0.###}");
        }
        File.AppendAllText(log,report+Environment.NewLine);
    }
    finally {foreach(var probe in probes) probe.Dispose();}
}
EditorApplication.update+=Sample;
return new{label,log,enemies};
