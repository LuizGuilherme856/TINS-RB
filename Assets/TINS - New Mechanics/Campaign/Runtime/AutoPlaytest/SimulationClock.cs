#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using UnityEngine;
using UnityEngine.Rendering;
using System;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace TINS.Campaign
{
    // Speed is a wall-clock budget. Do not enlarge the physics step or override MMTimeManager's slow motion.
    internal sealed class SimulationClock : IDisposable
    {
        private const float Step=1f/60;
        private readonly float fixedStep=Time.fixedDeltaTime, maximum=Time.maximumDeltaTime, scale=Time.timeScale,
            capture=Time.captureDeltaTime, volume=AudioListener.volume;
        private readonly int target=Application.targetFrameRate, sync=QualitySettings.vSyncCount,
            interval=OnDemandRendering.renderFrameInterval;
        private readonly bool background=Application.runInBackground;
        private readonly UnityEngine.Random.State random=UnityEngine.Random.state;
        private readonly Stopwatch watch=Stopwatch.StartNew();
        private double budget, sample;
        private float simulated, total, pausedScale;
        private int frames, bad;
        private readonly Experiment options;
        private readonly LabLimits limits;
        internal double Real=>watch.Elapsed.TotalSeconds;
        internal bool Paused {get; private set;}
        internal float Fps {get; private set;}
        internal float Effective {get; private set;}
        internal float Simulated=>total;
        internal float Requested {get; private set;}
        internal bool Unstable=>bad>10;
        internal SimulationClock(Experiment config,LabLimits settings)
        {
            options=config;
            limits=settings;
            Application.runInBackground=true;
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=-1;
            Time.captureDeltaTime=Step;
            Requested=config.autoSpeed ? Mathf.Min(3,limits.autoCeiling) : config.speed;
            if(config.mode!=PlayModeKind.Visual)
            {
                OnDemandRendering.renderFrameInterval=limits.fastRenderInterval;
                AudioListener.volume=0;
            }
            ResetStep();
        }
        internal void ResetStep()
        {
            MissionTime.Reset();
            Time.timeScale=1;
            Time.fixedDeltaTime=fixedStep;
            Time.maximumDeltaTime=maximum;
            bad=0;
            BeginPacing();
        }
        internal void BeginPacing()
        {
            sample=budget=Real;
            frames=0;simulated=0;
        }
        internal void Pause()
        {
            if(!Paused){ pausedScale=Time.timeScale;Time.timeScale=0;watch.Stop(); }
            else {Time.timeScale=pausedScale;watch.Start();budget=Real;}
            Paused=!Paused;
            MissionTime.Frozen=Paused;
        }
        internal void Pace()
        {
            if(Paused){Time.timeScale=0;return;}
            MissionTime.Step();
            float elapsed=Time.captureDeltaTime;
            bool drift=!float.IsFinite(elapsed) || Mathf.Abs(elapsed-Step)>.001f || Time.deltaTime>Step*1.05f;
            bad=drift ? bad+1 : Mathf.Max(0,bad-1);
            simulated+=Time.deltaTime;
            total+=Time.deltaTime;
            frames++;
            double now=Real;
            if(now-sample>=.7)
            {
                Fps=(float)(frames/(now-sample));
                Effective=(float)(simulated/(now-sample));
                if(options.autoSpeed)
                {
                    float capacity=Fps*Step;
                    Requested=Mathf.Clamp(bad>0 ? Requested*.6f :
                        capacity<Requested*.90f ? capacity : Requested*1.18f,1,limits.autoCeiling);
                }
                frames=0; simulated=0; sample=now;
            }
            budget=Math.Max(now-Step,budget+Step/Requested);
            // The editor ignores targetFrameRate. Use short sleeps only while ahead, without accumulating lag.
            if(budget>now+.001) System.Threading.Thread.Sleep(Math.Min(17,(int)((budget-now)*1000)));
        }
        public void Dispose()
        {
            Time.captureDeltaTime=capture; Time.maximumDeltaTime=maximum;
            Time.fixedDeltaTime=fixedStep; Time.timeScale=scale;
            Application.runInBackground=background;
            Application.targetFrameRate=target;
            QualitySettings.vSyncCount=sync;
            AudioListener.volume=volume;
            OnDemandRendering.renderFrameInterval=interval;
            UnityEngine.Random.state=random;
        }
    }
}
#endif
