#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using System;
using UnityEngine;

namespace TINS.Campaign
{
    // Scoped streams preserve the game's Random.Range and insideUnitCircle distributions.
    internal sealed class LabRandom
    {
        internal static readonly LabRandom Drops=new(), Spawns=new(), Cards=new();
        private UnityEngine.Random.State state;
        internal static void Reset(int seed)
        {
            var previous=UnityEngine.Random.state;
            void Seed(LabRandom stream,int channel)
            {
                UnityEngine.Random.InitState(LabProtocol.Stream(seed,channel));
                stream.state=UnityEngine.Random.state;
            }
            Seed(Drops,4);Seed(Spawns,5);Seed(Cards,6);
            UnityEngine.Random.state=previous;
        }
        internal Scope Enter()=>new(PlaytestSession.Active?this:null);
        internal readonly struct Scope : IDisposable
        {
            private readonly LabRandom stream;
            private readonly UnityEngine.Random.State old;
            internal Scope(LabRandom owner)
            {
                stream=owner;
                old=default;
                if(stream==null)return;
                old=UnityEngine.Random.state;
                UnityEngine.Random.state=stream.state;
            }
            public void Dispose()
            {
                if(stream==null)return;
                stream.state=UnityEngine.Random.state;
                UnityEngine.Random.state=old;
            }
        }
    }
    internal static class SpawnRandom
    {
        public static Vector2 insideUnitCircle {get{using var s=LabRandom.Spawns.Enter();return UnityEngine.Random.insideUnitCircle;}}
        public static int Range(int min,int max){using var s=LabRandom.Spawns.Enter();return UnityEngine.Random.Range(min,max);}
        public static float Range(float min,float max){using var s=LabRandom.Spawns.Enter();return UnityEngine.Random.Range(min,max);}
    }

    internal readonly struct DamageOrigin : IDisposable
    {
        internal static string Source;
        internal static int Shot;
        internal static int Attacker;
        private readonly string previous;
        private readonly int id,previousAttacker;
        internal DamageOrigin(string label,int shot=0)
        {
            previous=Source;id=Shot;previousAttacker=Attacker;
            Attacker=0;
            Source=label;Shot=shot;
        }
        internal DamageOrigin(BulletStats bullet):this(bullet && SimulationRecorder.Live!=null && bullet.GetGunData() ?
            "weapon/"+bullet.GetGunData().name : "impact",bullet ? bullet.PlaytestShot:0){}
        internal DamageOrigin(EnemyHealth attacker):this(SimulationRecorder.Live!=null ? SimulationRecorder.Kind(attacker) : null)
            => Attacker=SimulationRecorder.Live?.EnemyId(attacker)??0;
        public void Dispose(){Source=previous;Shot=id;Attacker=previousAttacker;}
    }
}
#endif
