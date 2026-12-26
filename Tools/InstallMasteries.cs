using UnityEditor;
using UnityEngine;
using TINS.Campaign;
using System.Linq;
using System.Collections.Generic;
using E=TINS.Campaign.CampaignSkillEffectType;
if(EditorApplication.isPlayingOrWillChangePlaymode)throw new System.InvalidOperationException("Edit mode only");
var catalog=Resources.Load<CampaignCatalog>("CampaignCatalog");
string dir="Assets/TINS - New Mechanics/Campaign/Skills/";
var skills=catalog.skills.ToList();
foreach (var old in new[]{"guardian-blades","blade-turret"}){
    var s=AssetDatabase.LoadAssetAtPath<CampaignSkill>(dir+old+".asset");
    if(!s)throw new System.Exception(old);
    if(!skills.Contains(s))skills.Add(s);
}
void Add(string id,E effect,string parent,int rank,int x,int y,int cost,string icon)
{
    id="mastery-"+id;
    var prereq=skills.First(s=>s && s.id==parent);
    string path=dir+id+".asset";
    var skill=AssetDatabase.LoadAssetAtPath<CampaignSkill>(path);
    if(!skill){
        skill=ScriptableObject.CreateInstance<CampaignSkill>();
        skill.id=id;
        skill.displayName=id;
        skill.maximumRank=1;
        skill.soulCost=cost;
        skill.requiredResourceId=id switch {
            "mastery-light" or "mastery-ballistics"=>"poeira-solar",
            "mastery-motion"=>"sal-estelar",
            "mastery-bastion"=>"fragmento-umbral",
            _=>"nucleo-rubro"
        };
        skill.requiredResourceAmount=2;
        skill.effectType=effect;
        skill.effectPerRank=1;
        skill.icon=skills.First(s=>s && s.id==icon).icon;
        skill.prerequisites=new[]{new CampaignSkillPrerequisite{skill=prereq,minimumRank=rank}};
        skill.revealPrerequisites=new[]{new CampaignSkillPrerequisite{skill=prereq,minimumRank=1}};
        skill.editorPosition=new Vector2(x,y);
        AssetDatabase.CreateAsset(skill,path);
        EditorUtility.SetDirty(skill);
        AssetDatabase.SaveAssetIfDirty(skill);
    }
    if(!skills.Contains(skill))skills.Add(skill);
}
Add("light",E.ChainFlash,"flash-recharge",2,716,433,410,"flash-area");
Add("ballistics",E.RailShot,"super-critical",1,892,245,450,"last-shot");
Add("souls",E.SoulBurst,"crystal-magnet",2,-823,370,355,"soul-drop");
Add("motion",E.SolarWake,"extra-dash",1,-930,5,355,"speed");
Add("bastion",E.Sanctuary,"guardian-blades",2,-827,-594,390,"tower-health");
if(catalog.skills.Length!=skills.Count){
    catalog.skills=skills.ToArray();
    EditorUtility.SetDirty(catalog);
    AssetDatabase.SaveAssetIfDirty(catalog);
}
return skills.Count;
