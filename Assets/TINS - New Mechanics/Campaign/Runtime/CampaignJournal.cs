using System;
using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    [Serializable]
    internal sealed class CampaignJournal
    {
        [Serializable]
        internal sealed class Run
        {
            public string key;
            public int wins, attempts;
            public float best, duration;
        }
        [Serializable]
        internal sealed class Specimen
        {
            public string key;
            public int kills;
            public bool analyzed;
        }
        public List<Run> missions = new();
        public List<Specimen> specimens = new();
        public int kills, soulsDelivered, shots, bestEndless, cycles;
        public float aboard;
        public bool eclipse, sunFreed, epilogue;
        public bool Finished => cycles > 0 || epilogue;
        public List<string> weaponVictories = new();
        public void Restore()
        {
            missions ??= new(); specimens ??= new(); weaponVictories ??= new();
            missions.RemoveAll(x => x == null || string.IsNullOrEmpty(x.key));
            specimens.RemoveAll(x => x == null || string.IsNullOrEmpty(x.key));
        }
        internal void Seen(string key, bool killed)
        {
            var item = specimens.Find(x => x.key == key);
            if (item == null) specimens.Add(item = new Specimen { key = key });
            if (killed) item.kills++;
        }
        internal string RecordKey(string id, int stage) =>
            id + "/" + stage + (eclipse ? "/e" : "") + (cycles > 0 ? "/" + cycles : "");

        internal void Finish(string id, int stage, bool won, float length, int delivered)
        {
            string key = RecordKey(id, stage);
            var item = missions.Find(x => x.key == key);
            if (item == null) missions.Add(item = new Run { key = key });
            item.duration += length;
            item.attempts++;
            soulsDelivered += delivered;
            if (!won) return;
            item.wins++;
            if (item.best <= 0 || item.best > length) item.best = length;
        }
        internal static string Clock(float t)
        {
            int s = Mathf.FloorToInt(t);
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }
    }

    public sealed partial class CampaignProfile
    {
        [SerializeField] internal CampaignJournal logbook = new();
        [NonSerialized] internal bool saveLocked;

        private static readonly string[] CatNames = { "Lua", "Fubá", "Pixel", "Mimo", "Vega", "Nori", "Pingo", "Kiko", "Íris", "Bento", "Lumi", "Juno" };
        internal void NameCat(CampaignPlanetProgress item)
        {
            if (string.IsNullOrWhiteSpace(item.catName))
            {
                // Tie the first choice to the randomized coat. Keep it stable when migrating old profiles.
                int seed = Array.IndexOf(RescueCoats, item.catCoat) + 1;
                for (int i = 0; i < CatNames.Length; i++)
                {
                    string name = CatNames[(seed + i) % CatNames.Length];
                    if (planetProgress.Exists(x => x != null && x.catName == name)) continue;
                    item.catName = name;
                    break;
                }
            }
            if (item.personality < 1 || item.personality > 6)
                item.personality = UnityEngine.Random.Range(1, 7);
        }

        internal bool Ascend()
        {
            if (!logbook.epilogue || trial || saveLocked || CampaignEdition.Demo) return false;
            if (!SaveTo(SavePath + ".cycle-" + logbook.cycles)) return false;
            string previous = JsonUtility.ToJson(this);
            logbook.cycles++;
            logbook.sunFreed = logbook.epilogue = false;
            foreach (var p in planetProgress) if (p != null) { p.surfaceNodes=0; p.orbitClear=false; p.missionsCompleted = p.planetId == "velaria" ? 1 : 0; p.nodoaRecoilPending=false; p.nodoaRecoilOrder=p.nodoaPreviousStage=0; }
            lastVisitedPlanetId = "velaria";
            lastVelariaScene = null;
            if (Save()) return true;
            JsonUtility.FromJsonOverwrite(previous, this);
            return false;
        }
    }
}
