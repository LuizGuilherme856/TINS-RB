using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using UnityEngine.TextCore.LowLevel;
if(!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)return "Batch edit mode only";
var codes=new[]{"en","pt-BR","es-ES","fr","de","pl","ru","zh-Hans","ja","ko"};
var problems=new List<string>();
StringTable Table(string code)=>AssetDatabase.LoadAssetAtPath<StringTable>("Assets/Localization/Campaign_"+code+".asset");
var source=Table("en");
int checkedEntries=0, glyphs=0;
var seen=new HashSet<char>();
string Fields(string s)=>string.Join(",",Regex.Matches(s,@"(?<!\{)\{(\d+)(?:[^}]*)\}").Cast<Match>().Select(m=>m.Groups[1].Value).Distinct().OrderBy(x=>x));
foreach(var code in codes){
    var table=Table(code);
    string family = code=="ja" ? "JP" : code=="ko" ? "KR" : code=="zh-Hans" ? "SC" : "Latin";
    var font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Localization/Fonts/TinsUI"+family+".ttf");
    if(!font || FontEngine.LoadFontFace(font,42)!=FontEngineError.Success)throw new System.Exception("Invalid font "+family);
    seen.Clear();
    foreach(var item in source.SharedData.Entries){
        var e=source.GetEntry(item.Id)?.Value;
        var value=table.GetEntry(item.Id)?.Value;
        if(string.IsNullOrWhiteSpace(e)||string.IsNullOrWhiteSpace(value))problems.Add(code+" empty "+item.Key);
        else if(Fields(e)!=Fields(value))problems.Add(code+" params "+item.Key);
        if(!string.IsNullOrEmpty(value)){
            foreach(char ch in value+value.ToUpperInvariant()+value.ToLowerInvariant()){
                if(char.IsWhiteSpace(ch) || !seen.Add(ch))continue;
                glyphs++;
                if(!FontEngine.TryGetGlyphWithUnicodeValue(ch,GlyphLoadFlags.LOAD_NO_BITMAP,out var _))problems.Add(code+" missing "+ch+" in "+item.Key);
            }
        }
        checkedEntries++;
    }
}
System.IO.File.WriteAllLines("Library/CampaignWork/TranslationAudit.txt",problems);
return new{checkedEntries,glyphs,count=problems.Count,first=problems.Take(6).ToArray()};
