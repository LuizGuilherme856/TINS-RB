using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEditor.Build.Reporting;
if(!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)return "Wait for Edit mode";
var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
var sceneDeps=AssetDatabase.GetDependencies(scenes,true);
var report=BuildReport.GetLatestReport();
var packed=new HashSet<string>(report.packedAssets.SelectMany(p=>p.contents.Select(a=>a.sourceAssetPath)).Where(p=>p.StartsWith("Assets/")));
var all=new HashSet<string>(packed.Concat(sceneDeps).Where(p=>p.StartsWith("Assets/")));
var groups=new HashSet<string>(new[]{".ttf",".otf",".ogg",".mp3",".wav",".mp4",".webm",".flac",".jpg",".png",".psd",".aseprite",".dll",".shader",".cs",".unity"});
var lines=new List<string>{"arquivo\textensão\tcena\tconteúdo do player"};
foreach(var p in all.OrderBy(s=>s)){
    var ext=Path.GetExtension(p).ToLowerInvariant();
    if(groups.Contains(ext))lines.Add($"{p}\t{ext}\t{(sceneDeps.Contains(p)?"sim":"")}\t{(packed.Contains(p)?"sim":"")}");
}
File.WriteAllLines("Library/CampaignWork/Inventario.tsv",lines);
return new{scenes=scenes.Length,files=lines.Count,packed=packed.Count,deps=sceneDeps.Length,report=Path.GetFileName(report.summary.outputPath)};
