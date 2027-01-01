using System;
using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    // IDs are part of the campaign save format. Order only determines the four journal pages.
    [Serializable]
    internal sealed class CampaignAchievements
    {
        internal sealed class Goal
        {
            internal readonly string id;
            internal readonly int target;

            internal Goal(string id, int target = 1)
            {
                this.id = id;
                this.target = target;
            }
        }

        private static readonly Goal Intro = new("intro");
        private static readonly Goal Dumont = new("dumont");
        private static readonly Goal Landing = new("landing");
        private static readonly Goal Kepler = new("kepler");
        internal static readonly Goal Pristine = new("pristine");
        private static readonly Goal Hundred = new("hundred", 100);
        private static readonly Goal Legion = new("legion", 900);
        private static readonly Goal Stand = new("stand", 85);
        private static readonly Goal Timing = new("timing");
        private static readonly Goal Rhythm = new("rhythm", 5);
        private static readonly Goal Souls = new("souls", 100);
        private static readonly Goal Feast = new("feast", 55);
        private static readonly Goal Cache = new("cache");
        private static readonly Goal Salvage = new("salvage", 16);
        internal static readonly Goal Boost = new("boost", 2);
        private static readonly Goal Flash = new("flash");
        private static readonly Goal Ranks = new("ranks", 10);
        private static readonly Goal Arsenal = new("arsenal", 3);
        private static readonly Goal Rescue = new("rescue");
        internal static readonly Goal Hiss = new("hiss");

        internal static readonly Goal[] All =
        {
            Intro, Dumont, Landing, Kepler, Pristine,
            Hundred, Legion, Stand, Timing, Rhythm,
            Souls, Feast, Cache, Salvage, Boost,
            Flash, Ranks, Arsenal, Rescue, Hiss
        };

        [Serializable]
        private sealed class Record
        {
            public string id;
            public int best;
            public bool revisedGoals;
        }

        [SerializeField] private List<Record> records = new();
        [NonSerialized] private List<Goal> pending;
        internal CampaignAchievements CopyForPurchase()
        {
            var copy = (CampaignAchievements)MemberwiseClone();
            copy.records = records.ConvertAll(r => r == null ? null : new Record
                { id = r.id, best = r.best, revisedGoals = r.revisedGoals });
            copy.pending = pending == null ? null : new List<Goal>(pending);
            return copy;
        }

        internal bool HasNew => pending is { Count: > 0 };

        private Record Find(Goal goal)
        {
            if (records != null)
                foreach (var entry in records)
                    if (entry != null && entry.id == goal.id)
                    {
                        if (!entry.revisedGoals)
                        {
                            // Honor earned badges in saves made before the higher targets.
                            int previous = goal.id switch
                            {
                                "legion" => 500, "stand" => 50, "rhythm" => 3,
                                "feast" => 35, "salvage" => 10, _ => goal.target
                            };
                            if (entry.best >= previous) entry.best = goal.target;
                            entry.revisedGoals = true;
                        }
                        return entry;
                    }
            return null;
        }

        internal int Progress(Goal goal) => Find(goal)?.best ?? 0;
        internal bool Earned(Goal goal) => Progress(goal) >= goal.target;

        // Always keep personal bests, including after a skill refund or a shorter run.
        internal void Reach(Goal goal, int value)
        {
            if (value <= 0) return;
            var record = Find(goal);
            if (record == null)
            {
                record = new Record { id = goal.id, revisedGoals = true };
                (records ??= new List<Record>()).Add(record);
            }
            if (record.best >= value || record.best >= goal.target) return;
            record.best = Math.Min(value, goal.target);
            if (record.best == goal.target) (pending ??= new List<Goal>()).Add(goal);
        }

        internal void Kill(int inMission)
        {
            Reach(Hundred, Progress(Hundred) + 1);
            Reach(Legion, Progress(Legion) + 1);
            Reach(Stand, inMission);
        }

        internal void Deliver(int delta, int inMission)
        {
            Reach(Souls, Progress(Souls) + delta);
            Reach(Feast, inMission);
        }

        internal void OpenCaches(int delta)
        {
            Reach(Cache, 1);
            Reach(Salvage, Progress(Salvage) + delta);
        }

        internal void PerfectRecharge(int inMission)
        {
            Reach(Timing, 1);
            Reach(Rhythm, inMission);
        }

        // Backfill only facts the existing profile can prove. Never infer kills or deliveries from currency.
        internal void Sync(CampaignProfile profile, bool loading)
        {
            var catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
            if (profile.IntroVictoryClaimed) Reach(Intro, 1);
            if (profile.MissionsOn("nivora") > 0) Reach(Landing, 1);
            if (profile.HasFlash) Reach(Flash, 1);
            foreach (var planet in profile.planetProgress)
                if (planet != null && planet.rescued) Reach(Rescue, 1);
            if (catalog)
            {
                if (profile.IsPurified(catalog.GetPlanet("velaria"))) Reach(Dumont, 1);
                if (profile.IsPurified(catalog.GetPlanet("nivora"))) Reach(Kepler, 1);
                int ranks = 0, weapons = 0;
                foreach (var skill in catalog.skills)
                {
                    if (!skill) continue;
                    int rank = profile.Rank(skill.id);
                    if (rank <= 0) continue;
                    ranks += rank;
                    if (skill.effectType == CampaignSkillEffectType.WeaponUnlock) weapons++;
                }
                Reach(Ranks, ranks);
                Reach(Arsenal, weapons);
            }
            if (loading) pending = null;
        }

        internal void NotifySaved()
        {
            if (!HasNew) return;
            if (Application.isPlaying)
                foreach (var goal in pending) AchievementToast.Enqueue(goal);
            pending.Clear();
        }
    }
}