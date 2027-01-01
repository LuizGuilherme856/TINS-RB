#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    internal sealed class AutoPlayMenu
    {
        private CampaignPanel panel;
        private readonly List<Action> redraw=new();
        private readonly PlaytestSettings defaults=Resources.Load<PlaytestSettings>("AutoPlaytest/Settings");
        private readonly List<LabMission> destinations=LabMission.All(Resources.Load<CampaignCatalog>("CampaignCatalog"));
        private Experiment e;
        private TMP_Text status;
        private readonly List<Experiment> presets=new();
        private int index;
        private string Folder=>Path.Combine(LabProtocol.Home,"Presets");

        internal static void Attach(Button source,CanvasGroup owner)
        {
            var link=UnityEngine.Object.Instantiate(source,source.transform.parent,false);
            link.name="Auto Playtest";
            Place((RectTransform)link.transform,Center,0,-386,322,56);
            Action(link,false);
            link.GetComponentInChildren<TMP_Text>(true).text="Auto Playtest";
            link.onClick=new Button.ButtonClickedEvent();
            link.onClick.AddListener(()=>
            {
                if(CampaignPanel.Blocking || SimulationManager.Running)return;
                var menu=new AutoPlayMenu();
                menu.Open(owner);
            });
        }

        private void Refresh()
        {
            foreach(var a in redraw)a();
        }
        private void Open(CanvasGroup owner)
        {
            panel=CampaignPanel.Open("Auto Playtest",()=>owner.interactable=true,false,1180,704);
            owner.interactable=false;
            status=panel.Label("Seed 0 sorteia uma nova sequência. Setores começam em 1.",-238,18,36,T.light);
            presets.AddRange(defaults.presets);
            try
            {
                if(Directory.Exists(Folder)) foreach(string f in Directory.GetFiles(Folder,"*.json").OrderBy(x=>x))
                    presets.Add(JsonUtility.FromJson<Experiment>(File.ReadAllText(f)));
            }
            catch(Exception ex){status.text=ex.Message;}
            e=LabProtocol.Copy(presets[0]);
            Cycle(0,"Perfil",()=>e.skill,v=>{e.skill=v;e.strategy=defaults.pilots[(int)v].defaultStrategy;});
            Cycle(1,"Estratégia",()=>e.strategy,v=>e.strategy=v);
            Cycle(2,"Execução",()=>e.mode,v=>e.mode=v,2);
            Cycle(3,"Objetivo",()=>e.goal,v=>e.goal=v);
            Cycle(4,"Progressão",()=>e.start,v=>e.start=v);
            Cycle(5,"Dificuldade",()=>e.difficulty,v=>e.difficulty=v);
            Number(6,"Partidas",()=>e.runs,v=>e.runs=v);
            Number(7,"Seed",()=>e.seed,v=>e.seed=v);
            Number(8,"Limite em s",()=>(int)e.maxDuration,v=>e.maxDuration=v);
            Number(9,"Almas",()=>e.souls,v=>e.souls=v);
            Number(10,"Cada material",()=>e.materials,v=>e.materials=v);
            Number(11,"Por sequência",()=>e.sequenceLength,v=>e.sequenceLength=v);
            Toggle(12,"Auto Speed",()=>e.autoSpeed,v=>e.autoSpeed=v);
            Toggle(13,"Eventos",()=>e.detail,v=>e.detail=v);
            Toggle(14,"Debug",()=>e.debug,v=>e.debug=v);
            Toggle(15,"Evoluir",()=>e.evolve,v=>e.evolve=v);
            var mission=panel.Choice("",-43,()=>Select(1),-280,384,height:44);
            panel.ArrowChoice("Anterior",false,-510,-43,()=>Select(-1),48,44);
            panel.ArrowChoice("Próxima",true,-50,-43,()=>Select(1),48,44);
            void Select(int step)
            {
                int n=destinations.FindIndex(m=>m.key==e.mission);
                e.mission=destinations[(n+step+destinations.Count)%destinations.Count].key;
                Refresh();
            }
            redraw.Add(()=>mission.text=destinations.Find(m=>m.key==e.mission)?.label ?? e.mission);
            var speed=panel.Label("",-43,21,40,T.gold,103,146);
            var bar=Layer(panel.Card,"Velocidade",T.muted);
            Place(bar.rectTransform,new Vector2(.5f,.5f),364,-43,340,16);
            bar.raycastTarget=true;
            var handle=Layer(bar.transform,"Ajustar",T.light);
            Place(handle.rectTransform,Vector2.zero,0,0,18,34);
            var slider=bar.gameObject.AddComponent<Slider>();
            slider.targetGraphic=handle;
            slider.handleRect=handle.rectTransform;
            slider.minValue=1; slider.maxValue=defaults.limits.autoCeiling;
            slider.wholeNumbers=false;
            slider.onValueChanged.AddListener(x=>{e.speed=x;speed.text=$"{x:F2}×";});
            redraw.Add(()=>{slider.SetValueWithoutNotify(e.speed);slider.interactable=!e.autoSpeed;
                speed.text=e.autoSpeed ? "Auto" : $"{e.speed:F2}×";});
            Input("Build fixa • IDs em ordem",-106,()=>e.fixedBuild,v=>e.fixedBuild=v);
            Input("Teste 2×2 • A,B",-156,()=>e.pair,v=>e.pair=v);
            Input("Versão do balanço",-206,()=>e.version,v=>e.version=v);
            var preset=panel.Choice("",-291,()=>{index=(index+1)%presets.Count;e=LabProtocol.Copy(presets[index]);Refresh();},-446,200);
            redraw.Add(()=>preset.text=$"Preset {index+1}/{presets.Count}");
            panel.Choice("Salvar preset",-291,()=>Try(()=>
            {
                LabProtocol.Save(Path.Combine(Folder,DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+".json"),JsonUtility.ToJson(e,true));
                presets.Add(LabProtocol.Copy(e));index=presets.Count-1;Refresh();status.text="Preset salvo.";
            }),-215,212);
            panel.Choice("Resultados",-291,()=>Try(()=>{Directory.CreateDirectory(LabProtocol.Home);
                Application.OpenURL(new Uri(LabProtocol.Home).AbsoluteUri);}),4,190);
            panel.Choice("Voltar",-291,panel.Close,204,170);
            panel.Choice("Iniciar",-291,()=>Try(()=>{SimulationManager.StartLab(LabProtocol.Copy(e));panel.Close();}),434,220,true);
            Refresh();
        }
        private void Try(Action action){try{action();}catch(Exception ex){status.text=ex.Message;}}
        private TMP_Text Slot(int slot,Action click)
        {
            var text=panel.Choice("",206-slot/4*60,()=>{click();Refresh();},(slot%4-1.5f)*278,264,height:52);
            text.enableAutoSizing=true;text.fontSizeMax=20;text.fontSizeMin=14;
            return text;
        }
        private void Cycle<V>(int n,string title,Func<V> get,Action<V> set,int count=0) where V:struct,Enum
        {
            var list=(V[])Enum.GetValues(typeof(V));
            var label=Slot(n,()=>set(list[(Array.IndexOf(list,get())+1)%(count>0?count:list.Length)]));
            redraw.Add(()=>label.text=title+" · "+get());
        }
        private void Toggle(int n,string title,Func<bool> get,Action<bool> set)
        {
            var label=Slot(n,()=>set(!get()));
            redraw.Add(()=>label.text=title+(get()?" · Sim":" · Não"));
        }
        private void Number(int n,string title,Func<int> get,Action<int> set)
        {
            float x=(n%4-1.5f)*278,y=206-n/4*60;
            panel.Label(title,y,18,42,T.light,x-57,142);
            Field(x+71,y,119,()=>get().ToString(),s=>{if(int.TryParse(s,out int v))set(v);},true);
        }
        private void Input(string title,float y,Func<string> get,Action<string> set)
        {
            panel.Label(title,y,19,40,T.light,-404,280);
            Field(139,y,808,get,set,false);
        }
        private void Field(float x,float y,float width,Func<string> get,Action<string> set,bool integer)
        {
            var bg=Layer(panel.Card,"Valor",new Color(.13f,.10f,.21f));
            Place(bg.rectTransform,new Vector2(.5f,.5f),x,y,width,39);
            bg.raycastTarget=true;
            var text=panel.Label("",0,18,35);
            text.richText=false;
            text.transform.SetParent(bg.transform,false);
            Stretch(text.rectTransform,5);
            var field=bg.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic=bg;
            field.textViewport=bg.rectTransform;
            field.textComponent=text;
            field.characterLimit=integer?10:1500;
            field.contentType=integer?TMP_InputField.ContentType.IntegerNumber:TMP_InputField.ContentType.Standard;
            field.onEndEdit.AddListener(v=>{set(v.Trim());Refresh();});
            redraw.Add(()=>field.SetTextWithoutNotify(get()??""));
        }
    }
}
#endif
