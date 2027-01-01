// Run in an idle TINS-RB editor with Unity CLI script eval. TINS_EDITION defaults to Playtest.
using UnityEditor;
using UnityEngine;
using System.Linq;
using System.IO;

if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer ||
    EditorApplication.isCompiling) return "Editor is busy";
var edition = System.Environment.GetEnvironmentVariable("TINS_EDITION") ?? "Playtest";
if (!(new[]{"Full","Demo","Playtest","Verify"}).Contains(edition)) return "Invalid edition";
var symbols = PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Standalone).Split(';');
if(symbols.Any(s=>s=="TINS_DEMO" || s=="TINS_SANDBOX" || s=="TINS_AUTOMATED"))
    return "Remove TINS build-only symbols from Player Settings before building";
string root = "Builds/Windows/"+edition+"-"+System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
if(Directory.Exists(root))return "Build folder already exists";
var options = new BuildPlayerOptions {
    scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
    target=BuildTarget.StandaloneWindows64,
    locationPathName=root+"/TINS.exe",
    options=BuildOptions.CompressWithLz4 | (edition=="Full" || edition=="Demo" ? BuildOptions.None : BuildOptions.Development),
    extraScriptingDefines=edition=="Demo"? new[]{"TINS_DEMO"} : edition=="Verify"?new[]{"TINS_AUTOMATED"}:new string[0]
};
if(options.scenes.Length==0 || !options.scenes[0].EndsWith("/CampaignTitle.unity"))return "Check scene order";
EditorApplication.delayCall+=()=>{
    string reportPath=root+"/Build.txt";
    try {
        Directory.CreateDirectory(root);
        var summary=BuildPipeline.BuildPlayer(options).summary;
        File.WriteAllText(reportPath,summary.result+" errors="+summary.totalErrors+" warnings="+summary.totalWarnings+" time="+summary.totalTime);
        if(summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)return;
        if((options.options & BuildOptions.Development)!=0){
            string tools = Path.Combine(root, "Tools", "AutoPlaytest");
            Directory.CreateDirectory(Path.Combine(tools, "presets"));
            foreach (var name in new[]{"balance.py","dashboard.html","run.py","verify.py"})
                File.Copy(Path.Combine("Tools", "AutoPlaytest", name), Path.Combine(tools, name));
            foreach (var preset in Directory.GetFiles("Tools/AutoPlaytest/presets", "*.json"))
                File.Copy(preset, Path.Combine(tools, "presets", Path.GetFileName(preset)));
        }
        if(edition=="Playtest"){
            string config=root+"/TINS_Data/boot.config";
            var lines=File.ReadAllLines(config).Where(line=>!line.StartsWith("player-connection-ip=")).ToArray();
            File.WriteAllLines(config,lines,new System.Text.UTF8Encoding(false));
            File.Copy("Tools/Start-AvenueOnline.ps1",root+"/Start-AvenueOnline.ps1");
            File.Copy("Docs/Testes-Avenida.md",root+"/Testes-Avenida.md");
        }
        var notices=File.ReadAllLines("Docs/Avisos-build.txt")
            .Where(s=>!string.IsNullOrWhiteSpace(s)).ToArray();
        Directory.CreateDirectory(root+"/Notices");
        foreach(var file in notices){
            string source=file;
            if(file.StartsWith("Packages/")){
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(file);
                source=Path.Combine(package.resolvedPath,Path.GetFileName(file));
            }
            File.Copy(source,root+"/Notices/"+file.Replace('/','_'));
        }
    } catch(System.Exception e){File.WriteAllText(reportPath,e.ToString());}
};
return root;
