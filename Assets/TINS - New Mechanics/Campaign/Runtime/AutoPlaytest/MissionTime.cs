using UnityEngine;

namespace TINS.Campaign
{
    // Unity's capture step advances scaled time only. Keep unscaled mechanics on the same
    // virtual frame clock during trials (also while the card picker holds timeScale at zero).
    internal static class MissionTime
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
        private static double virtualTime;
        internal static bool Frozen;
        internal static void Reset(){virtualTime=0;Frozen=false;}
        internal static void Step(){if(!Frozen)virtualTime+=1.0/60;}
        internal static double Now=>PlaytestSession.Active?virtualTime:Time.unscaledTimeAsDouble;
        internal static float Seconds=>PlaytestSession.Active?(float)virtualTime:Time.unscaledTime;
        internal static float Delta=>PlaytestSession.Active?(Frozen?0:1f/60):Time.unscaledDeltaTime;
        private sealed class Delay : CustomYieldInstruction
        {
            private readonly double deadline;
            internal Delay(float seconds)=>deadline=Now+seconds;
            public override bool keepWaiting=>Now<deadline;
        }
        internal static CustomYieldInstruction Wait(float duration)=>PlaytestSession.Active?
            new Delay(duration):new WaitForSecondsRealtime(duration);
#else
        internal static double Now=>Time.unscaledTimeAsDouble;
        internal static float Seconds=>Time.unscaledTime;
        internal static float Delta=>Time.unscaledDeltaTime;
        internal static CustomYieldInstruction Wait(float duration)=>new WaitForSecondsRealtime(duration);
#endif
    }
}
