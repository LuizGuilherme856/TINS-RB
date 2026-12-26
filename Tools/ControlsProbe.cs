using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Linq;
using System.Reflection;
using TINS.Campaign;
if(!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)return "Batch edit mode only";
const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
var c=Resources.Load<CampaignCatalog>("CampaignCatalog");
var t=c.GetType().Assembly.GetType("TINS.Campaign.CampaignControls");
var src=(InputActionAsset)c.GetType().GetField("inputActions",flags).GetValue(c);
var icons=(TMPro.TMP_SpriteAsset)c.GetType().GetField("inputIcons",flags).GetValue(c);
var a=Object.Instantiate(src);
int n=0, glyphs=0;
try{
    var method=t.GetMethod("Display",flags);
    var deviceType=method.GetParameters()[1].ParameterType;
    foreach(var act in a.FindActionMap("Player").actions){
        foreach(var b in act.bindings.ToArray()){
            string path=b.path;
            if(b.isComposite || !(path.StartsWith("<Keyboard>") || path.StartsWith("<Mouse>") || path.StartsWith("<Gamepad>")))continue;
            var connection=t.GetMethod("Connection",flags).Invoke(null,new object[]{a,b.id.ToString()});
            string sample=path.StartsWith("<Gamepad>")?"<Gamepad>/rightStickPress":path.StartsWith("<Mouse>")?"<Mouse>/middleButton":"<Keyboard>/p";
            connection.GetType().GetMethods().First(m=>m.Name=="Set" && m.GetParameters().Length==1 && m.GetParameters()[0].ParameterType==typeof(string)).Invoke(connection,new object[]{sample});
            string Current()=>act.bindings.First(x=>x.id==b.id).effectivePath;
            if(Current()!=sample)throw new System.Exception("set "+path+" "+Current());
            connection.GetType().GetMethod("ClearOverride").Invoke(connection,null);
            if(Current()!=path)throw new System.Exception("reset "+path);
            n++;
            foreach(var device in System.Enum.GetValues(deviceType)){
                string value=(string)method.Invoke(null,new object[]{path,device,true});
                if(string.IsNullOrWhiteSpace(value))throw new System.Exception(path);
                if(!value.StartsWith("<sprite"))continue;
                string key=value.Split('"')[1];
                if(!icons.spriteCharacterTable.Any(s=>s!=null && s.name==key))throw new System.Exception(key);
                glyphs++;
            }
        }
    }
}finally{Object.DestroyImmediate(a);}
return new{n,glyphs};
