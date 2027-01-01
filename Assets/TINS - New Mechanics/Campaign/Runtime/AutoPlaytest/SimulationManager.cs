#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random=UnityEngine.Random;

namespace TINS.Campaign
{
    [DefaultExecutionOrder(500)]
    internal sealed partial class SimulationManager : MonoBehaviour
    {
        private enum Stage { Prepare, Loading, Playing, Next, Closing }
        private Stage stage;
        private static SimulationManager instance;
        internal static bool Running=>instance;
        private Experiment config;
        private PlaytestSettings settings;
        private PilotTuning tuning;
        private CampaignCatalog catalog;
        private LabMission mission;
        private CampaignProfile initial,carry;
        private SimulationClock clock;
        private AIPlayerController bot;
        private CampaignMissionRuntime run;
        private PilotOverlay overlay;
        private int number,total,seed,wins,faults,consecutiveFaults,previousKills,deliveries;
        private float elapsed,unscaled,lastChange,stalled,high,afterWin,previousHP,decisionWait;
        private Vector2 lastPosition;
        private string directory,id,scene,error,nextSkill="–",display;
        private double loadingAt,lastDisplay;
        private AsyncOperation loading;
        private bool unloading;
        private bool stop,restart,closed,debug;
        internal static void Command()
        {
            try
            {
                StartLab(LabProtocol.Command(Resources.Load<PlaytestSettings>("AutoPlaytest/Settings")));
            }
            catch(Exception ex){Debug.LogException(ex);Application.Quit(2);}
        }
        internal static void StartLab(Experiment options)
        {
            if(instance)throw new InvalidOperationException("Experimento em andamento");
            LabProtocol.Validate(options);
            var manager=new GameObject("TINS • Auto Playtest").AddComponent<SimulationManager>();
            instance=manager;
            DontDestroyOnLoad(manager);
            try{manager.Setup(options);}
            catch{manager.Dispose();Destroy(manager.gameObject);throw;}
        }
        private void Setup(Experiment options)
        {
            config=options;
            settings=Instantiate(Resources.Load<PlaytestSettings>("AutoPlaytest/Settings"));
            catalog=Resources.Load<CampaignCatalog>("CampaignCatalog");
            mission=LabMission.All(catalog).Find(m=>m.key==config.mission) ??
                throw new ArgumentException("Missão desconhecida: "+config.mission);
            tuning=Instantiate(settings.pilots[(int)config.skill]);
            if(config.start==StartingPoint.Snapshot && PlaytestSession.CommandLine && LabProtocol.Arg("replay")==null)
                throw new ArgumentException("Snapshot só no menu, para evitar ler o save no worker.");
            if(PlaytestSession.CommandLine && LabProtocol.Arg("replay") is string replayFile)
            {
                replay=JsonUtility.FromJson<ReplayTicket>(File.ReadAllText(replayFile));
                if(replay.driver!=LabProtocol.Revision)throw new ArgumentException("Reprodução de versão de IA incompatível.");
                initial=JsonUtility.FromJson<CampaignProfile>(replay.profile);
                settings.search=replay.search;settings.limits=replay.limits;
                JsonUtility.FromJsonOverwrite(replay.pilot,tuning);
            }
            else initial=mission.Initial(catalog,config);
            if(config.start==StartingPoint.Snapshot)
                config.difficulty=initial.logbook.eclipse?LabDifficulty.Eclipse:initial.logbook.cycles>0?LabDifficulty.Cycle:LabDifficulty.Normal;
            if(config.evolve)config.strategy=BuildPolicy.Optimized;
            total=config.runs;
            id=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8);
            directory=Path.Combine(string.IsNullOrWhiteSpace(config.output)?LabProtocol.Home:Path.GetFullPath(config.output),id);
            debug=config.debug;
            overlay=new PilotOverlay();
            InitializeStudy();
            LabProtocol.Save(Path.Combine(directory,"preset.json"),JsonUtility.ToJson(config,true));
            clock=new SimulationClock(config,settings.limits);
            SceneManager.sceneLoaded+=SceneReady;
            Application.logMessageReceived+=Log;
            Debug.Log("[AutoPlaytest] "+directory+" • "+total+" runs");
        }
        private void Prepare()
        {
            if(number>=total || consecutiveFaults>=3){Close();return;}
            clock.ResetStep();
            elapsed=unscaled=lastChange=stalled=high=afterWin=decisionWait=0;
            deliveries=previousKills=0;
            previousHP=-1;
            error=null;
            seed=LabProtocol.Stream(config.seed,0,number);
            bool sequence=config.start==StartingPoint.Sequence && number%config.sequenceLength!=0;
            CampaignProfile basis=sequence && carry!=null?carry:initial;
            PrepareStudy(ref basis);
            PlaytestSession.Begin(basis);
            BeginRecord();
            PrepareBuild();
            Random.InitState(LabProtocol.Stream(seed,1));
            scene=CampaignTravel.ChooseMissionScene(mission.planet,PlaytestSession.Profile.lastVelariaScene);
            StartRecord();
            LabRandom.Reset(seed);
            CampaignTravel.QueueMission(mission.planet,mission.mode,Mathf.Max(-1,mission.node));
            stage=Stage.Loading;
            // Loading can consume an arbitrary number of editor frames. Do not advance physics
            // while the old scene is retiring. Restore the normal scale before the first Start.
            Time.timeScale=0;
            loadingAt=clock.Real;
            loading=SceneManager.LoadSceneAsync(scene);
            if(loading==null)throw new InvalidOperationException("Cena fora do build: "+scene);
        }
        private void SceneReady(Scene active,LoadSceneMode _)
        {
            if(stage!=Stage.Loading || active.name!=scene)return;
            Random.InitState(LabProtocol.Stream(seed,7));
            Time.timeScale=1;
        }
        private void Log(string message,string trace,LogType type)
        {
            if((type==LogType.Error || type==LogType.Exception || type==LogType.Assert) && error==null)
                error=message.Substring(0,Math.Min(420,message.Length));
        }
        private void Update()
        {
            if(closed || clock==null)return;
            try
            {
                if(stage==Stage.Closing)
                {
                    if(loading==null || loading.isDone)Return();
                    return;
                }
                if(unloading)
                {
                    if(loading!=null && !loading.isDone)return;
                    unloading=false;
                }
                if(stage==Stage.Loading && !loading.isDone)
                {
                    if(clock.Real-loadingAt>settings.limits.sceneTimeout)
                    {
                        Finish("Technical","Tempo de carga excedido");
                        // An asynchronous Unity load cannot be cancelled. End this process instead of queuing more scenes.
                        Close();
                    }
                    return;
                }
                if(stop || restart)
                {
                    if(stage is Stage.Playing or Stage.Loading)Finish("Cancelled","Interrompida");
                    Close();return;
                }
                if(clock.Paused){Time.timeScale=0;return;}
                if(stage==Stage.Prepare){Prepare();return;}
                if(stage==Stage.Next)
                {
                    // A timed-out scene can still resolve while its successor loads. Retire it
                    // completely before resetting the profile, random streams and record.
                    var old=SceneManager.GetActiveScene();
                    var transit=SceneManager.CreateScene("Playtest transit");
                    SceneManager.SetActiveScene(transit);
                    unloading=true;
                    loading=SceneManager.UnloadSceneAsync(old);
                    stage=Stage.Prepare;
                    return;
                }
                if(error!=null){Finish("Technical",error);return;}
                if(stage==Stage.Loading)
                {
                    run=CampaignMissionRuntime.Active;
                    if(!run || !run.enabled || run.Profile!=PlaytestSession.Profile || !run.SpawnPlayer)
                    {
                        if(clock.Real-loadingAt>settings.limits.sceneTimeout || !CampaignTravel.IsMissionScene(SceneManager.GetActiveScene().name))
                            Finish("Technical","Cena ou perfil não inicializado");
                        return;
                    }
                    bot=new AIPlayerController(run,tuning,LabProtocol.Stream(seed,2));
                    lastPosition=bot.Position;
                    if(config.mode!=PlayModeKind.Visual && Camera.main &&
                        Camera.main.TryGetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(out var fx))
                        fx.renderPostProcessing=false;
                    row.loading=(float)(clock.Real-loadingAt);
                    clock.BeginPacing();
                    stage=Stage.Playing;
                    return;
                }
                if(!run || !bot.Connected){Finish("Technical","Controle desconectado");return;}
                Tick();
            }
            catch(Exception ex)
            {
                if(stage==Stage.Playing && !closed)
                {
                    try{Finish("Technical",ex.ToString());return;}
                    catch(Exception secondary){Debug.LogException(secondary);}
                }
                Abort(ex);
            }
        }
        private void Tick()
        {
            clock.Pace();
            if(clock.Unstable){Finish("Technical","Passo de simulação instável");return;}
            if(PlaytestSession.Result==false){Finish("Loss",PlaytestSession.Reason);return;}
            if(PlaytestSession.Extracted){Finish("Win",PlaytestSession.Reason);return;}
            if(PlaytestSession.Result==true)
            {
                afterWin+=MissionTime.Delta;
                if(afterWin>settings.limits.extractionTimeout){Finish("Technical","Extração travada");return;}
            }
            else
            {
                elapsed+=Time.deltaTime;
                unscaled+=MissionTime.Delta;
            }
            // IsOpen also covers the card overlay, including its arrival animation.
            bool card=run.PlaytestBonus?.CanDecide==true;
            if(card || (!run.ChoosingBonus && CampaignJourneyPopup.IsOpen))
            {
                decisionWait+=MissionTime.Delta;
                if(decisionWait>=tuning.reactionSeconds.y)
                {
                    if(card)ChooseBonus(run.PlaytestBonus);
                    else CampaignJourneyPopup.AcceptPlaytestHint();
                    decisionWait=0;
                }
            }
            else decisionWait=0;
            bot.Tick();
            if(PlaytestSession.Result.HasValue)return;
            RecordStep();
            if(Watchdog() is string reason){Finish("Technical",reason);return;}
            if(elapsed>=config.maxDuration)Finish("Timeout","Limite de tempo");
        }
        private string Watchdog()
        {
            float p=run.ObjectiveProgress;
            if(!float.IsFinite(p) || !float.IsFinite(bot.Position.x+bot.Position.y))return "Estado inválido";
            if(run.EnemiesDefeated!=previousKills || deliveries!=run.SoulsDelivered || p>high+.001f || run.CoreLife!=previousHP)
            {
                lastChange=unscaled;
                previousKills=run.EnemiesDefeated;deliveries=run.SoulsDelivered;
                high=Mathf.Max(high,p);previousHP=run.CoreLife;
            }
            if((bot.Position-lastPosition).sqrMagnitude>.09f){stalled=0;lastPosition=bot.Position;}
            else if(bot.CanMove && bot.Move.Direction.sqrMagnitude>.3f)stalled+=Time.deltaTime;
            else stalled=0;
            if(stalled>settings.limits.stuckSeconds)return "Movimento bloqueado";
            if(unscaled-lastChange>settings.limits.noProgress)return "Sem progresso";
            return null;
        }
        private void Finish(string result,string reason)
        {
            stage=Stage.Next;
            if(result=="Technical"){faults++;consecutiveFaults++;}else consecutiveFaults=0;
            if(result=="Win")wins++;
            FinalRecord(result,reason??"");
            Debug.Log($"[AutoPlaytest] {number+1}/{total} {seed} {result} {elapsed:F2}s • {run?.EnemiesDefeated} • {reason}");
            carry=result is "Win" or "Loss"?PlaytestSession.Profile.SandboxCopy():null;
            if(run)run.RetirePlaytest();
            Time.timeScale=0;
            bot?.Dispose();bot=null;
            run=null;
            number++;
            EndStudyRun();
        }
        private void Close()
        {
            stage=Stage.Closing;
            CompleteStudy();
            if(PlaytestSession.CommandLine){Return();return;}
            if(clock.Paused)clock.Pause();
            clock.ResetStep();
            // Sandbox remains active through OnDisable/OnDestroy of the last mission.
            loading=SceneManager.LoadSceneAsync(CampaignMainMenu.TitleScene);
        }
        private void Return()
        {
            Debug.Log($"[AutoPlaytest] Complete {number} wins={wins} faults={faults} {directory}");
            Dispose();
            Destroy(gameObject);
            if(PlaytestSession.CommandLine)Application.Quit(faults==0?0:3);
            else if(restart)StartLab(config);
        }
        private void Abort(Exception ex)
        {
            Debug.LogException(ex);
            Dispose();
            Destroy(gameObject);
            if(PlaytestSession.CommandLine)Application.Quit(2);
            else SceneManager.LoadScene(CampaignMainMenu.TitleScene);
        }
        private void OnDestroy()=>Dispose();
        private void OnApplicationQuit()=>Dispose();
        private void Dispose()
        {
            if(closed)return;
            closed=true;
            SceneManager.sceneLoaded-=SceneReady;
            Application.logMessageReceived-=Log;
            try {CloseFiles();bot?.Dispose();}
            finally
            {
                PlaytestSession.Reset();
                clock?.Dispose();
                if(tuning)Destroy(tuning);
                if(settings)Destroy(settings);
                if(instance==this)instance=null;
            }
        }
        private void OnGUI()
        {
            if(closed || clock==null || Application.isBatchMode)return;
            var before=GUI.matrix;
            float scale=Mathf.Min(1.6f,Screen.width/1080f,Screen.height/670f);
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            if(display==null || clock.Real>=lastDisplay)
            {
                lastDisplay=clock.Real+.25;
                double real=clock.Real;
                string eta=number>0 ? TimeSpan.FromSeconds((total-number)*real/number).ToString("g") : "–";
                display=$"{config.skill}  •  {config.strategy}   {number}/{total}   Vitórias {wins}   Falhas {faults}\n"+
                    $"Pedido {clock.Requested:F2}×    Efetivo {clock.Effective:F2}×    {clock.Fps:F0} FPS\n"+
                    $"Real {real:F1}s   Simulado {clock.Simulated:F1}s   {3600*number/Math.Max(.1,real):F1}/h   ETA {eta}";
            }
            GUI.Box(new Rect(12,12,448,65),display);
            if(GUI.Button(new Rect(12,80,112,34),clock.Paused?"Continuar":"Pausar"))clock.Pause();
            if(GUI.Button(new Rect(128,80,108,34),"Interromper"))stop=true;
            if(GUI.Button(new Rect(240,80,110,34),"Reiniciar"))restart=true;
            if(GUI.Button(new Rect(354,80,106,34),"Debug"))debug=!debug;
            GUI.matrix=before;
            if(debug)overlay.Draw(bot,nextSkill);
        }
        private void ChooseBonus(CampaignMissionBonus bonus)
        {
            int choice=0;
            SelectCard(bonus,ref choice);
            var offered=new string[bonus.OfferCount];
            for(int j=0;j<offered.Length;j++)offered[j]="card/"+bonus.Displayed[j].id;
            string pick=bonus.Displayed[choice].id;
            if(bonus.Accept(choice))recorder.Card(offered,pick);
        }
        partial void SelectCard(CampaignMissionBonus bonus,ref int choice);
        partial void Evaluate();
        partial void InitializeStudy();
        partial void PrepareStudy(ref CampaignProfile basis);
        partial void PrepareBuild();
        partial void StartRecord();
        partial void RecordStep();
        partial void FinalRecord(string result,string reason);
        partial void EndStudyRun();
        partial void CompleteStudy();
        partial void CloseFiles();
    }
}
#endif
