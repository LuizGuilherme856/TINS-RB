using UnityEngine;
using UnityEditor;
using TINS.Campaign;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Reflection;
using System.IO;
using System.Linq;
using TMPro;
var path=SessionState.GetString(CampaignProfile.PlaytestPathKey,"");
if(!Application.isBatchMode || !EditorApplication.isPlaying || string.IsNullOrEmpty(path))return "Use an isolated journey";
var b=Object.FindFirstObjectByType<CampaignBaseController>();
if(!b || !b.IsReady)return "Open the ship in a completed playtest";
var log="Library/CampaignWork/Panels-"+System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".txt";
const BindingFlags f=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance|BindingFlags.Static;
var a=b.GetType().Assembly;
var text=a.GetType("TINS.Campaign.CampaignText");
var access=a.GetType("TINS.Campaign.CampaignAccess");
var panel=a.GetType("TINS.Campaign.CampaignPanel");
var labels=(string[])text.GetField("Codes",f).GetValue(null);
int old=(int)text.GetProperty("CurrentIndex",f).GetValue(null);
int size=(int)access.GetField("larger",f).GetValue(null);
void Choose(int n)=>text.GetMethod("Select",f).Invoke(null,new object[]{n});
void Log(string msg)=>File.AppendAllText(log,msg+"\n");
int index=0,phase=0,checkedPanels=0,issues=0,frame=-1,checkedPages=0;
double next=0;
EditorApplication.CallbackFunction check=null;
void Missing(string msg,string trace,LogType severity){
    if(!msg.Contains("character with Unicode value") || !msg.Contains("was not found"))return;
    issues++;Log("glyph "+index+" "+msg);
}
Application.logMessageReceived+=Missing;
void End(){
    Application.logMessageReceived-=Missing;
    EditorApplication.update-=check;
    access.GetField("larger",f).SetValue(null,size);
    Choose(old);
}
check=()=>{
    try {
        if(!EditorApplication.isPlaying || !b || SessionState.GetString(CampaignProfile.PlaytestPathKey,"")!=path){
            Application.logMessageReceived-=Missing;EditorApplication.update-=check;return;
        }
        double now=EditorApplication.timeSinceStartup;
        if(next>now || Time.frameCount==frame)return;
        frame=Time.frameCount;
        int lang=index/10,tab=index%5,large=(index/5)%2;
        if(lang==labels.Length){End();Log("DONE panels="+checkedPanels+" pages="+checkedPages+" issues="+issues);return;}
        if(phase==0){
            access.GetField("larger",f).SetValue(null,large);
            Choose(lang);
            phase=1;next=now+.11;return;
        }
        if(phase==1){
            if(tab<3)b.GetType().GetMethod("Visit",f).Invoke(b,new object[]{new[]{BaseStationType.Lab,BaseStationType.Shelter,BaseStationType.Archive}[tab]});
            else if(tab==3)b.GetType().GetMethod("OpenModes",f).Invoke(b,null);
            else access.GetMethod("Open",f).Invoke(null,null);
            phase=2;next=now+.1;return;
        }
        if(phase==2){
            var p=(MonoBehaviour)panel.GetField("active",f).GetValue(null);
            if(!p)throw new System.Exception("missing panel "+index);
            var nextButton=p.GetComponentsInChildren<Button>().FirstOrDefault(v=>v.GetComponentInChildren<TMP_Text>().text=="›");
            var pages=new System.Collections.Generic.HashSet<string>();
            for(int step=0;step<60;step++){
            string page=string.Join(" ",p.GetComponentsInChildren<TMP_Text>().Select(l=>l.text));
            if(!pages.Add(page))break;
            checkedPages++;
            Canvas.ForceUpdateCanvases();
            foreach(var label in p.GetComponentsInChildren<TMP_Text>()){
                label.ForceMeshUpdate();
                if(label.isTextOverflowing || label.isTextTruncated){
                    Log($"overflow {labels[lang]} {large} {tab} {label.text}");issues++;
                }
            }
            if(!nextButton || !nextButton.interactable)break;
            nextButton.onClick.Invoke();
            }
            var selection=EventSystem.current.currentSelectedGameObject;
            if(!selection || !selection.transform.IsChildOf(p.transform)){
                Log("focus "+index);issues++;
            }
            foreach(var button in p.GetComponentsInChildren<Button>()){
                if(button.interactable && (button.FindSelectableOnDown()?.IsInteractable()!=true || button.FindSelectableOnUp()?.IsInteractable()!=true)){
                    Log("navigation "+index);issues++;
                }
            }
            panel.GetMethod("Close",f).Invoke(p,null);
            checkedPanels++;
            index++;phase=0;next=now+.06;
        }
    }catch(System.Exception e){End();Log(e.ToString());}
};
EditorApplication.update+=check;
return log;
