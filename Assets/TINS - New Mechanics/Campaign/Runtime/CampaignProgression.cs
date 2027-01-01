using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TINS.Campaign
{
    [Serializable]
    public sealed class CampaignPlanetProgress
    {
        public string planetId;
        public int missionsCompleted, surfaceNodes;
        public bool orbitClear;
        public bool nodoaRecoilPending;
        public int nodoaRecoilOrder, nodoaPreviousStage;
        public string catCoat;
        public bool rescued;
        public string catName;
        public bool accompany,away;
        public int post;
        public float recovery;
        public int personality;
    }
    [Serializable] public sealed class CampaignResourceAmount { public string resourceId; public int amount; }
    [Serializable] public sealed class CampaignSkillRank { public string skillId; public int rank; }
    [Serializable] public sealed class CampaignSkillGrant { public string skillId; public int rank; }
    [Serializable] public sealed class CampaignSkillPurchase
    {
        public string skillId;
        public int soulsPaid;
        public string resourceId;
        public int resourcePaid;
    }

    [Serializable]
    public sealed partial class CampaignProfile
    {
        [SerializeField] internal CampaignAchievements achievements = new();
        public const string FlashSkillId = "flash-duration";
        private const int CurrentVersion = 5;
        public static int IntroVictoryBonus => CampaignBalance.Current.economy.introVictoryBonus;
        public int version = CurrentVersion;
        [SerializeField] private bool introVictoryClaimed;
        [SerializeField] private bool firstNivoraDefeatSettled;
        [SerializeField] private List<string> journeyHints = new List<string>();
        public bool IntroVictoryClaimed => introVictoryClaimed;
        public static bool HasSavedProfile => File.Exists(SavePath) || File.Exists(SavePath + ".bak");

        public bool HasJourneyHint(string key) => journeyHints.Contains(key);

        public void MarkJourneyHint(string key)
        {
            if (!journeyHints.Contains(key)) journeyHints.Add(key);
        }

        public bool CompleteIntroMission(CampaignPlanet planet)
        {
            if (introVictoryClaimed || planet == null || planet.id != "velaria") return false;
            CompleteMission(planet);
            souls += IntroVictoryBonus;
            introVictoryClaimed = true;
            return true;
        }

        public bool firstExpeditionSettled;
        [SerializeField] private bool catRescued; // Legacy single-cat saves.

        // The orange cat belongs to the story. Keep both orange variants out of ordinary rescues.
        private static readonly string[] RescueCoats =
        {
            "GreyTabby", "Calico", "Tuxedo", "Siamese", "TurkishVan", "Tortoiseshell", "BlackWhite", "White"
        };

        private static bool StoryCoat(string coat) => coat == "OrangeTabby" || coat == "Ginger";

        private List<string> UnassignedCoats()
        {
            var available = new List<string>(RescueCoats);
            foreach (var item in planetProgress)
                if (item != null) available.Remove(item.catCoat);
            return available;
        }

        // In the refuge defense the player can befriend a cat even before reaching the normal encounter threshold.
        internal string PrepareCat(CampaignPlanet planet, ref bool changed, bool dedicated=false)
        {
            int rescueIndex = planet.id == "nivora" ? 2 : Mathf.Max(0, planet.missionsToPurify - 1);
            if (!dedicated && MissionsOn(planet.id) < rescueIndex) return null;
            var progress = FindPlanet(planet.id, true);
            if (progress.rescued) return null;
            if (string.IsNullOrEmpty(progress.catCoat) || StoryCoat(progress.catCoat))
            {
                var available = UnassignedCoats();
                if (available.Count == 0) return null;
                progress.catCoat = available[UnityEngine.Random.Range(0, available.Count)];
                changed = true;
            }
            return progress.catCoat;
        }

        internal void RescueCat(string planetId)
        {
            var cat=FindPlanet(planetId,true);
            cat.rescued=true;
            NameCat(cat);
        }

        public bool inheritedFlash;
        public string lastVisitedPlanetId;
        public string lastVelariaScene;
        // Empty is the starting pistol, including on profiles saved before the armory.
        [SerializeField] private string selectedWeaponSkillId = string.Empty;
        internal string SelectedWeaponSkillId => selectedWeaponSkillId ?? string.Empty;

        internal bool TrySelectWeapon(CampaignSkill unlock)
        {
            if (unlock && (unlock.effectType != CampaignSkillEffectType.WeaponUnlock ||
                Rank(unlock.id) <= 0 || !unlock.GetUnlockedWeapon())) return false;
            string previous = SelectedWeaponSkillId;
            selectedWeaponSkillId = unlock ? unlock.id : string.Empty;
            if (Save()) return true;
            selectedWeaponSkillId = previous;
            return false;
        }
        public bool HasFlash => Rank(FlashSkillId) > 0;
        public int souls;
        public int soulsInvested;
        public List<CampaignPlanetProgress> planetProgress = new List<CampaignPlanetProgress>();
        public List<CampaignResourceAmount> resources = new List<CampaignResourceAmount>();
        public List<CampaignSkillRank> skillRanks = new List<CampaignSkillRank>();
        public List<CampaignResourceAmount> investedResources = new List<CampaignResourceAmount>();
        public List<CampaignSkillGrant> freeSkillGrants = new List<CampaignSkillGrant>();
        public List<CampaignSkillPurchase> skillPurchases = new List<CampaignSkillPurchase>();
        public int SoulsInvested => soulsInvested;
        public int CampaignSkillsSoulsInvested
        {
            get
            {
                int total = 0;
                if (skillPurchases != null)
                    foreach (CampaignSkillPurchase purchase in skillPurchases)
                        if (purchase != null) total += Mathf.Max(0, purchase.soulsPaid);
                return total;
            }
        }

#if UNITY_EDITOR
        public const string PlaytestPathKey = "TINS.Journey.IsolatedSave";
#endif
        private static string SavePath
        {
            get
            {
#if UNITY_EDITOR
                string playtest = UnityEditor.SessionState.GetString(PlaytestPathKey, "");
                if (!string.IsNullOrEmpty(playtest)) return playtest;
#endif
#if TINS_AUTOMATED && DEVELOPMENT_BUILD && UNITY_STANDALONE_WIN && !UNITY_EDITOR
                if(JourneyVerification.Enabled)return JourneyVerification.PathForSave;
#endif
                if (CampaignEdition.Demo)
                    return Path.Combine(Application.persistentDataPath, "tins-demo.json");
                string path = Path.Combine(Application.persistentDataPath, "tins-campaign.json");
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
                MigrateWindowsSave(path);
#endif
                return path;
            }
        }
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        // Keep the old files untouched. The marker prevents a reset from restoring them again.
        private static bool migrationChecked;
        private static void MigrateWindowsSave(string path)
        {
            if (migrationChecked) return;
            lock (SaveLock)
            {
                if (migrationChecked) return;
                try
                {
                    string marker = path + ".migrated";
                    if (File.Exists(marker)) { migrationChecked = true; return; }
                    var directory = Directory.GetParent(Path.GetDirectoryName(path));
                    if (directory == null) return;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    if (!File.Exists(path) && !File.Exists(path + ".bak"))
                    {
#if UNITY_EDITOR
                        string[] folders = { "Raining Blood_ Hellfire", "Raining Blood Hellfire" };
#else
                        string[] folders = { "Raining Blood Hellfire", "Raining Blood_ Hellfire" };
#endif
                        foreach (string folder in folders)
                        {
                            string old = Path.Combine(directory.FullName, folder, Path.GetFileName(path));
                            string source = ReadProfile(old) != null ? old : old + ".bak";
                            if (ReadProfile(source) == null) continue;
                            File.Copy(source, path, false);
                            break;
                        }
                    }
                    File.WriteAllText(marker, "1");
                    migrationChecked = true;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Debug.LogWarning("Falha ao migrar o progresso: " + e.Message);
                }
            }
        }
#endif

        private static readonly object SaveLock = new object();
        [NonSerialized] private bool recoveredFromBackup;

        public static CampaignProfile Load()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
            if (PlaytestSession.Isolated) return PlaytestSession.Profile ?? new CampaignProfile { trial = true };
#endif
            if (CampaignDev.TestProfile != null) return CampaignDev.TestProfile;
            var profile = LoadFrom(SavePath);
            profile.achievements ??= new CampaignAchievements();
            profile.achievements.Sync(profile, true);
            if(!profile.saveLocked)SteamProgress.Submit(profile.achievements);
            return profile;
        }

        internal static CampaignProfile LoadFrom(string path)
        {
            lock (SaveLock)
            {
                CampaignProfile profile = ReadProfile(path);
                if (profile != null) return profile;
                profile = ReadProfile(path + ".bak");
                if (profile == null) return new CampaignProfile { saveLocked=File.Exists(path) || File.Exists(path+".bak") };
                profile.recoveredFromBackup = true;
                return profile;
            }
        }

        private static CampaignProfile ReadProfile(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                // Initialize the version to an invalid value so a document without it cannot mask the backup.
                var loaded = new CampaignProfile { version = 0 };
                JsonUtility.FromJsonOverwrite(File.ReadAllText(path), loaded);
                // Unity materializes null inline classes as empty records when saving a profile.
                if (string.IsNullOrEmpty(loaded.voyage?.cargo)) loaded.voyage = null;
                if (loaded.version > CurrentVersion)
                {
                    // A newer executable wrote this file. Never downgrade it via an older backup.
                    return new CampaignProfile {saveLocked=true};
                }
                if (loaded.version < 1)
                    throw new InvalidDataException("Versão do perfil de campanha inválida ou incompatível.");
                // Older profiles always travelled to the original city.
                if (loaded.lastVisitedPlanetId == "velaria" && string.IsNullOrEmpty(loaded.lastVelariaScene))
                    loaded.lastVelariaScene = CampaignTravel.VelariaScene;
                loaded.planetProgress ??= new List<CampaignPlanetProgress>();
                loaded.resources ??= new List<CampaignResourceAmount>();
                loaded.skillRanks ??= new List<CampaignSkillRank>();
                loaded.investedResources ??= new List<CampaignResourceAmount>();
                loaded.freeSkillGrants ??= new List<CampaignSkillGrant>();
                loaded.skillPurchases ??= new List<CampaignSkillPurchase>();
                if (loaded.version == 1)
                {
                    if (loaded.HasFlash || loaded.Rank("flash-capacity") > 0 || loaded.Rank("flash-recharge") > 0)
                    {
                        loaded.FindSkill(FlashSkillId, true).rank++;
                        loaded.inheritedFlash = true;
                    }
                    loaded.firstExpeditionSettled = loaded.HasFlash || loaded.planetProgress.Exists(p => p != null && p.missionsCompleted > 0);
                }
                if (loaded.inheritedFlash && loaded.FreeSkillRank(FlashSkillId) == 0)
                    loaded.freeSkillGrants.Add(new CampaignSkillGrant { skillId = FlashSkillId, rank = 1 });
                loaded.journeyHints ??= new List<string>();
                if (loaded.version < 4)
                {
                    var firstPlanet = loaded.FindPlanet("velaria", false);
                    if (firstPlanet != null)
                    {
                        // Earlier campaigns capped Velária at five victories.
                        firstPlanet.missionsCompleted = Mathf.Min(firstPlanet.missionsCompleted, 3);
                        loaded.introVictoryClaimed = firstPlanet.missionsCompleted > 0;
                    }
                }
                if (loaded.catRescued)
                {
                    var original = loaded.FindPlanet("velaria", true);
                    original.rescued = true;
                    original.catCoat = "Original";
                    loaded.catRescued = false;
                }
                // Preserve old rescues and their planets, replacing only the reserved appearance.
                foreach (var entry in loaded.planetProgress)
                {
                    if (entry == null || !entry.rescued || !StoryCoat(entry.catCoat)) continue;
                    var coats = loaded.UnassignedCoats();
                    entry.catCoat = coats.Count > 0 ? coats[0] : "Original";
                }
                loaded.logbook??=new CampaignJournal();
                loaded.logbook.Restore();
                loaded.achievements??=new CampaignAchievements();
                foreach(var item in loaded.planetProgress)
                    if(item!=null && item.rescued)loaded.NameCat(item);
                loaded.version = CurrentVersion;
                return loaded;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                exception is ArgumentException || exception is InvalidDataException)
            {
                Debug.LogWarning("Não foi possível ler o perfil " + Path.GetFileName(path) + ": " + exception.Message);
                return null;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
        internal CampaignProfile SandboxCopy()
        {
            var copy = JsonUtility.FromJson<CampaignProfile>(JsonUtility.ToJson(this));
            copy.trial = true;
            return copy;
        }
        internal static CampaignProfile ReadSandbox()
        {
            string file = CampaignEdition.Demo ? "tins-demo.json" : "tins-campaign.json";
            var source = LoadFrom(Path.Combine(Application.persistentDataPath, file));
            if (source.saveLocked) throw new InvalidOperationException("Save ilegível");
            return source.SandboxCopy();
        }
#endif
        private bool trial;

        internal static CampaignProfile AvenueTrial(CampaignCatalog catalog, string weapon = null)
        {
            var profile = new CampaignProfile { trial = true, introVictoryClaimed = true };
            profile.MarkJourneyHint("cache-timing");
            profile.GrantSkillRanks(FlashSkillId, 1);
            foreach (var skill in catalog.skills)
            {
                if (!skill) continue;
                if (skill.effectType == CampaignSkillEffectType.ExtraDash ||
                    (weapon != null && skill.effectType == CampaignSkillEffectType.WeaponUnlock))
                    profile.GrantSkillRanks(skill.id, 1);
            }
            if (weapon != null && profile.Rank(weapon) > 0) profile.selectedWeaponSkillId = weapon;
            return profile;
        }

        public bool Save()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
            if (PlaytestSession.Isolated) return trial;
#endif
            if (trial) return true;
            achievements.Sync(this, false);
            if (!SaveTo(SavePath)) return false;
            achievements.NotifySaved();
            SteamProgress.Submit(achievements);
            return true;
        }

        public static bool DeleteSavedProfile()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
            if (PlaytestSession.Isolated) return false;
#endif
            lock (SaveLock)
            {
                string path = SavePath;
                try
                {
                    // Remove recovery data first so a failed reset cannot restore an older campaign.
                    File.Delete(path + ".bak");
                    File.Delete(path);
                    CampaignTravel.ConsumeMission();
                    return true;
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                {
                    Debug.LogWarning("Não foi possível apagar o progresso: " + exception.Message);
                    return false;
                }
            }
        }

        internal bool SaveTo(string path)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
            if (PlaytestSession.Isolated) return false;
#endif
            if (saveLocked) return false;
            lock (SaveLock)
            {
                string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                    using (var stream = new FileStream(temporary, FileMode.CreateNew))
                    {
                        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(this, true));
                        stream.Write(bytes, 0, bytes.Length);
#if UNITY_WEBGL && !UNITY_EDITOR
                        stream.Flush();
#else
                        stream.Flush(true);
#endif
                    }
#if UNITY_WEBGL && !UNITY_EDITOR
                    // The web template persists writes to IndexedDB. Keep a valid backup on recovery.
                    if (!recoveredFromBackup && File.Exists(path))
                        File.Copy(path, path + ".bak", true);
                    File.Copy(temporary, path, true);
#else
                    if (File.Exists(path))
                        File.Replace(temporary, path, recoveredFromBackup ? null : path + ".bak", true);
                    else
                        File.Move(temporary, path);
#endif
                    if (!File.Exists(path + ".bak")) File.Copy(path,path+".bak",false);
                    recoveredFromBackup = false;
                    return true;
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                {
                    Debug.LogError("Não foi possível salvar a campanha: " + exception.Message);
                    return false;
                }
                finally
                {
                    try { File.Delete(temporary); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        public int MissionsOn(string planetId)
        {
            CampaignPlanetProgress progress = FindPlanet(planetId, false);
            return progress != null ? progress.missionsCompleted : 0;
        }

        public bool IsPurified(CampaignPlanet planet) => planet != null && MissionsOn(planet.id) >= Mathf.Max(1, planet.missionsToPurify);

        public bool IsUnlocked(CampaignCatalog catalog, int index)
        {
            if (catalog == null || catalog.planets == null || index < 0 || index >= catalog.planets.Length) return false;
            CampaignPlanet planet = catalog.planets[index];
            if (planet == null || !planet.AvailableInEdition) return false;
            if (MissionsOn(planet.id) > 0 || planet.prerequisitePlanetIds == null) return true;
            foreach (string requiredId in planet.prerequisitePlanetIds)
                if (!IsPurified(catalog.GetPlanet(requiredId))) return false;
            return true;
        }

        public CampaignPlanet FirstUnpurifiedPrerequisite(CampaignCatalog catalog, int index)
        {
            if (catalog?.planets == null || index < 0 || index >= catalog.planets.Length) return null;
            var requirements = catalog.planets[index]?.prerequisitePlanetIds;
            if (requirements == null) return null;
            foreach (string requiredId in requirements)
            {
                CampaignPlanet prerequisite = catalog.GetPlanet(requiredId);
                if (prerequisite != null && !IsPurified(prerequisite)) return prerequisite;
            }
            return null;
        }

        public void CompleteMission(CampaignPlanet planet)
        {
            if (planet == null) return;
            CampaignPlanetProgress progress = FindPlanet(planet.id, true);
            bool wasPurified = IsPurified(planet);
            int previous = progress.missionsCompleted;
            if (progress.missionsCompleted < Mathf.Max(1, planet.missionsToPurify))
                progress.missionsCompleted++;
            if (!wasPurified && IsPurified(planet)) MarkNodoaRecoil(planet, progress, previous);
            AddResource(planet.rewardResourceId, planet.rewardPerMission);
        }

        private void MarkNodoaRecoil(CampaignPlanet planet, CampaignPlanetProgress progress, int previous)
        {
            if (planet.id == "nivora" && progress.orbitClear) return;
            QueueRecoil(progress, CampaignPlanetRotation.StageFor(previous, planet.missionsToPurify));
        }

        private void QueueRecoil(CampaignPlanetProgress progress, int stage)
        {
            int order = 0;
            foreach (var entry in planetProgress)
                if (entry != null && entry.nodoaRecoilPending)
                    order = Mathf.Max(order, entry.nodoaRecoilOrder);
            progress.nodoaPreviousStage = stage;
            progress.nodoaRecoilOrder = order + 1;
            progress.nodoaRecoilPending = true;
        }

        public bool HasNodoaRecoil(string id) => FindPlanet(id, false)?.nodoaRecoilPending == true;

        internal int NodoaRecoilOrder(string id) => FindPlanet(id, false)?.nodoaRecoilOrder ?? 0;

        internal int NodoaPreviousStage(string id) => FindPlanet(id, false)?.nodoaPreviousStage ?? 0;

        public void FinishNodoaRecoil(string id)
        {
            var p = FindPlanet(id, false);
            if (p == null || !p.nodoaRecoilPending) return;
            p.nodoaRecoilPending = false;
            if (!Save()) p.nodoaRecoilPending = true;
        }

        public int Resource(string id)
        {
            CampaignResourceAmount value = FindResource(id, false);
            return value != null ? value.amount : 0;
        }

        public void AddResource(string id, int amount)
        {
            if (string.IsNullOrWhiteSpace(id) || amount <= 0) return;
            FindResource(id, true).amount = Mathf.Max(0, Resource(id) + amount);
        }

        public bool TrySpend(string resourceId, int amount)
        {
            if (amount <= 0 || CampaignOptions.InfiniteResources) return true;
            if (string.IsNullOrWhiteSpace(resourceId))
            {
                if (souls < amount) return false;
                souls -= amount;
                return true;
            }
            CampaignResourceAmount item = FindResource(resourceId, false);
            if (item == null || item.amount < amount) return false;
            item.amount -= amount;
            return true;
        }

        public bool HasPaidTreeSkill(string nodeId) => Rank("raining-blood-tree:" + nodeId) > 0;

        public void RecordTreeSkillPurchase(string nodeId)
        {
            if (string.IsNullOrWhiteSpace(nodeId)) return;
            FindSkill("raining-blood-tree:" + nodeId, true).rank++;
        }

        public bool RecordTreeSkillRefund(string nodeId)
        {
            if (string.IsNullOrWhiteSpace(nodeId)) return false;
            CampaignSkillRank item = FindSkill("raining-blood-tree:" + nodeId, false);
            if (item == null || item.rank <= 0) return false;
            item.rank--;
            return true;
        }

        public int FreeSkillRank(string id)
        {
            if (freeSkillGrants == null) return 0;
            CampaignSkillGrant grant = FindGrant(id, false);
            return grant != null ? Mathf.Max(0, grant.rank) : 0;
        }

        public void GrantSkillRanks(string id, int amount)
        {
            if (string.IsNullOrWhiteSpace(id) || amount <= 0) return;
            CampaignSkillGrant grant = FindGrant(id, true);
            grant.rank += amount;
            CampaignSkillRank skill = FindSkill(id, true);
            skill.rank += amount;
        }

        /// <summary>Backfills a one-time purchase ledger for saves created before exact refunds were recorded.</summary>
        public bool EnsurePurchaseLedger(IEnumerable<CampaignSkill> skills)
        {
            if (skills == null) return false;
            skillPurchases ??= new List<CampaignSkillPurchase>();
            freeSkillGrants ??= new List<CampaignSkillGrant>();
            bool changed = false;
            foreach (CampaignSkill skill in skills)
            {
                if (skill == null || string.IsNullOrWhiteSpace(skill.id)) continue;
                int totalRank = Rank(skill.id);
                int freeRanks = FreeSkillRank(skill.id);
                int paidRanks = Mathf.Max(0, totalRank - freeRanks);
                int recordedPurchases = 0;
                foreach (CampaignSkillPurchase purchase in skillPurchases)
                    if (purchase != null && string.Equals(purchase.skillId, skill.id, StringComparison.OrdinalIgnoreCase)) recordedPurchases++;

                while (recordedPurchases < paidRanks)
                {
                    int currentRank = freeRanks + recordedPurchases;
                    skillPurchases.Add(new CampaignSkillPurchase
                    {
                        skillId = skill.id,
                        soulsPaid = skill.CostForRank(currentRank),
                        resourceId = skill.ResourceIdForRank(currentRank),
                        resourcePaid = skill.ResourceCostForRank(currentRank)
                    });
                    recordedPurchases++;
                    changed = true;
                }
            }
            version = CurrentVersion;
            return changed;
        }

        public int Rank(string id)
        {
            CampaignSkillRank item = FindSkill(id, false);
            return item != null ? item.rank : 0;
        }

        public bool IsSkillVisible(CampaignSkill skill)
        {
            // Keep the retired decoy refundable. The full campaign restores both defensive branches.
            if (skill == null || skill.effectType == CampaignSkillEffectType.MonkeyDecoy ||
                (CampaignEdition.Demo && (skill.id.StartsWith("mastery-",StringComparison.Ordinal) ||
                skill.effectType is CampaignSkillEffectType.BladeTurret or CampaignSkillEffectType.GuardianBlades)))
                return false;
            if (Rank(skill.id) > 0) return true;
            if (skill.requiresFlash && !HasFlash) return false;
            if (skill.visibleAtStart) return true;
            if (skill.revealPrerequisites != null && skill.revealPrerequisites.Length > 0)
                return MeetsSkillPrerequisites(skill.revealPrerequisites, skill.requireAllRevealPrerequisites);
            return skill.prerequisites != null && skill.prerequisites.Length > 0 &&
                MeetsSkillPrerequisites(skill.prerequisites, skill.requireAllPrerequisites);
        }

        public bool MeetsSkillRequirements(CampaignSkill skill) => skill != null &&
            (skill.id != FlashSkillId || HasFlash || IntroVictoryClaimed) &&
            (!skill.requiresFlash || HasFlash) && ConflictingSkill(skill) == null &&
            MeetsSkillPrerequisites(skill.prerequisites, skill.requireAllPrerequisites);

        public CampaignSkill ConflictingSkill(CampaignSkill skill)
        {
            if (skill == null || skill.exclusiveWith == null) return null;
            foreach (CampaignSkill other in skill.exclusiveWith)
                if (other != null && Rank(other.id) > 0) return other;
            return null;
        }

        private bool MeetsSkillPrerequisites(CampaignSkillPrerequisite[] requirements, bool requireAll,
            string changedSkillId = null, int changedRank = 0)
        {
            if (requirements == null || requirements.Length == 0) return true;
            bool anyMet = false;
            foreach (CampaignSkillPrerequisite requirement in requirements)
            {
                bool met = false;
                if (requirement != null && requirement.skill != null)
                {
                    string requiredId = requirement.skill.id;
                    int rank = string.Equals(requiredId, changedSkillId, StringComparison.OrdinalIgnoreCase)
                        ? changedRank : Rank(requiredId);
                    met = rank >= Mathf.Max(1, requirement.minimumRank);
                }
                if (requireAll && !met) return false;
                anyMet |= met;
            }
            return anyMet;
        }

        private bool HasPurchaseRequirements(CampaignSkill skill)
        {
            if (skill == null || string.IsNullOrWhiteSpace(skill.id) || !IsSkillVisible(skill) ||
                !MeetsSkillRequirements(skill)) return false;
            int rank = Rank(skill.id);
            return rank < Mathf.Max(1, skill.maximumRank) &&
                (CampaignOptions.InfiniteResources || string.IsNullOrWhiteSpace(skill.ResourceIdForRank(rank)) || Resource(skill.ResourceIdForRank(rank)) >= skill.ResourceCostForRank(rank));
        }

        public bool CanBuy(CampaignSkill skill) =>
            HasPurchaseRequirements(skill) && (CampaignOptions.InfiniteResources || souls >= skill.CostForRank(Rank(skill.id)));

        internal CampaignSkill AffordableUpgrade(CampaignSkill[] skills)
        {
            CampaignSkill choice = null;
            if (skills == null) return null;
            foreach (var skill in skills)
            {
                if (!CanBuy(skill)) continue;
                if (skill.effectType == CampaignSkillEffectType.GunDamage) return skill;
                if (choice == null) choice = skill;
            }
            return choice;
        }

        internal CampaignSkill SettleFirstNivoraDefeat(CampaignSkill[] skills, ref int returnedSouls)
        {
            if (firstNivoraDefeatSettled || skills == null) return null;
            firstNivoraDefeatSettled = true;
            CampaignSkill cheapest = null;
            int price = int.MaxValue;
            foreach (CampaignSkill skill in skills)
            {
                if (!HasPurchaseRequirements(skill)) continue;
                int cost = skill.CostForRank(Rank(skill.id));
                // Prefer the first offensive improvement when available.
                if (skill.effectType == CampaignSkillEffectType.GunDamage && Rank(skill.id) == 0)
                {
                    cheapest = skill;
                    price = cost;
                    break;
                }
                if (cost >= price) continue;
                cheapest = skill;
                price = cost;
            }
            if (cheapest != null && !CampaignOptions.InfiniteResources)
                returnedSouls = Mathf.Max(returnedSouls, price - souls);
            return cheapest;
        }

        // Only publish a change after the ledger, wallet and achievements were saved together.
        // Preserve the live profile and the references held by ship panels and crew.
        internal bool CommitSkillChange(Func<CampaignProfile, bool> edit)
        {
            var draft = (CampaignProfile)MemberwiseClone();
            draft.skillRanks = skillRanks.ConvertAll(r => r == null ? null :
                new CampaignSkillRank { skillId = r.skillId, rank = r.rank });
            draft.resources = resources.ConvertAll(CopyAmount);
            draft.investedResources = investedResources.ConvertAll(CopyAmount);
            draft.skillPurchases = new List<CampaignSkillPurchase>(skillPurchases);
            draft.achievements = achievements.CopyForPurchase();
            if (!edit(draft) || !draft.Save()) return false;

            souls = draft.souls;
            soulsInvested = draft.soulsInvested;
            resources = draft.resources;
            investedResources = draft.investedResources;
            skillRanks = draft.skillRanks;
            skillPurchases = draft.skillPurchases;
            selectedWeaponSkillId = draft.selectedWeaponSkillId;
            achievements = draft.achievements;
            recoveredFromBackup = draft.recoveredFromBackup;
            return true;

            static CampaignResourceAmount CopyAmount(CampaignResourceAmount amount) =>
                amount == null ? null : new CampaignResourceAmount { resourceId = amount.resourceId, amount = amount.amount };
        }

        public bool TryBuy(CampaignSkill skill)
        {
            if (!CanBuy(skill)) return false;
            int currentRank = Rank(skill.id);
            // Record the amount actually spent, including zero for cheat purchases.
            int soulCost = CampaignOptions.InfiniteResources ? 0 : skill.CostForRank(currentRank);
            int resourceCost = CampaignOptions.InfiniteResources ? 0 : skill.ResourceCostForRank(currentRank);
            string resourceId = skill.ResourceIdForRank(currentRank);
            souls -= soulCost;
            soulsInvested += soulCost;
            if (resourceCost > 0 && !string.IsNullOrWhiteSpace(resourceId))
            {
                TrySpend(resourceId, resourceCost);
                CampaignResourceAmount spent = FindInList(investedResources, resourceId);
                if (spent == null)
                {
                    spent = new CampaignResourceAmount { resourceId = resourceId };
                    investedResources.Add(spent);
                }
                spent.amount += resourceCost;
            }
            skillPurchases ??= new List<CampaignSkillPurchase>();
            skillPurchases.Add(new CampaignSkillPurchase
            {
                skillId = skill.id,
                soulsPaid = soulCost,
                resourceId = resourceId,
                resourcePaid = resourceCost
            });
            FindSkill(skill.id, true).rank++;
            if (skill.effectType == CampaignSkillEffectType.WeaponUnlock && skill.GetUnlockedWeapon())
                selectedWeaponSkillId = skill.id;
            return true;
        }

        public bool HasRefundableRank(CampaignSkill skill) => LastPurchaseIndex(skill) >= 0;

        private int LastPurchaseIndex(CampaignSkill skill)
        {
            if (skill == null || skillPurchases == null || Rank(skill.id) <= FreeSkillRank(skill.id)) return -1;
            return skillPurchases.FindLastIndex(purchase => purchase != null &&
                string.Equals(purchase.skillId, skill.id, StringComparison.OrdinalIgnoreCase));
        }

        public CampaignSkill GetRefundBlocker(CampaignSkill skill, IEnumerable<CampaignSkill> skills)
        {
            if (skill == null || skills == null) return null;
            int remainingRank = Rank(skill.id) - 1;
            bool losesFlash = remainingRank <= 0 && string.Equals(skill.id, FlashSkillId, StringComparison.OrdinalIgnoreCase);
            foreach (CampaignSkill owned in skills)
            {
                if (owned == null || owned == skill || Rank(owned.id) <= 0) continue;
                if ((losesFlash && owned.requiresFlash) ||
                    (MeetsSkillPrerequisites(owned.prerequisites, owned.requireAllPrerequisites) &&
                     !MeetsSkillPrerequisites(owned.prerequisites, owned.requireAllPrerequisites, skill.id, remainingRank)))
                    return owned;
            }
            return null;
        }

        public bool TryRefundRank(CampaignSkill skill, IEnumerable<CampaignSkill> skills)
        {
            int index = LastPurchaseIndex(skill);
            if (index < 0 || GetRefundBlocker(skill, skills) != null) return false;

            RefundPurchase(skillPurchases[index]);
            skillPurchases.RemoveAt(index);
            CampaignSkillRank rank = FindSkill(skill.id, false);
            if (--rank.rank == 0) skillRanks.Remove(rank);
            if (rank.rank == 0 && skill.id == selectedWeaponSkillId) selectedWeaponSkillId = string.Empty;
            return true;
        }

        public static int RefundFeePercent => CampaignBalance.Current.economy.refundFeePercent;

        public static int NetRefund(int paid) =>
            Mathf.Max(0, paid - Mathf.CeilToInt(paid * RefundFeePercent / 100f));

        public int RefundValue(CampaignSkill skill)
        {
            int index = LastPurchaseIndex(skill);
            return index < 0 ? 0 : NetRefund(skillPurchases[index].soulsPaid);
        }

        private void RefundPurchase(CampaignSkillPurchase purchase)
        {
            int refundedSouls = Mathf.Max(0, purchase.soulsPaid);
            souls += NetRefund(refundedSouls);
            soulsInvested = Mathf.Max(0, soulsInvested - refundedSouls);
            if (string.IsNullOrWhiteSpace(purchase.resourceId) || purchase.resourcePaid <= 0) return;

            AddResource(purchase.resourceId, purchase.resourcePaid);
            CampaignResourceAmount invested = FindInList(investedResources, purchase.resourceId);
            if (invested != null) invested.amount = Mathf.Max(0, invested.amount - purchase.resourcePaid);
        }

        public void ResetCampaignSkills(IEnumerable<CampaignSkill> skills)
        {
            EnsurePurchaseLedger(skills);
            HashSet<string> resetIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (skillPurchases != null)
            {
                foreach (CampaignSkillPurchase purchase in skillPurchases)
                {
                    if (purchase == null) continue;
                    if (!string.IsNullOrWhiteSpace(purchase.skillId)) resetIds.Add(purchase.skillId);
                    RefundPurchase(purchase);
                }
                skillPurchases.Clear();
            }

            foreach (string id in resetIds)
            {
                CampaignSkillRank rank = FindSkill(id, false);
                if (rank == null) continue;
                rank.rank = FreeSkillRank(id);
                if (rank.rank <= 0) skillRanks.Remove(rank);
            }
            if (!string.IsNullOrEmpty(selectedWeaponSkillId) && Rank(selectedWeaponSkillId) <= 0)
                selectedWeaponSkillId = string.Empty;
        }

        private CampaignPlanetProgress FindPlanet(string id, bool create)
        {
            foreach (CampaignPlanetProgress item in planetProgress)
                if (item != null && string.Equals(item.planetId, id, StringComparison.OrdinalIgnoreCase)) return item;
            if (!create) return null;
            CampaignPlanetProgress created = new CampaignPlanetProgress { planetId = id };
            planetProgress.Add(created);
            return created;
        }

        private CampaignResourceAmount FindResource(string id, bool create)
        {
            foreach (CampaignResourceAmount item in resources)
                if (item != null && string.Equals(item.resourceId, id, StringComparison.OrdinalIgnoreCase)) return item;
            if (!create) return null;
            CampaignResourceAmount created = new CampaignResourceAmount { resourceId = id };
            resources.Add(created);
            return created;
        }

        private CampaignSkillRank FindSkill(string id, bool create)
        {
            foreach (CampaignSkillRank item in skillRanks)
                if (item != null && string.Equals(item.skillId, id, StringComparison.OrdinalIgnoreCase)) return item;
            if (!create) return null;
            CampaignSkillRank created = new CampaignSkillRank { skillId = id };
            skillRanks.Add(created);
            return created;
        }

        private CampaignSkillGrant FindGrant(string id, bool create)
        {
            freeSkillGrants ??= new List<CampaignSkillGrant>();
            foreach (CampaignSkillGrant item in freeSkillGrants)
                if (item != null && string.Equals(item.skillId, id, StringComparison.OrdinalIgnoreCase)) return item;
            if (!create) return null;
            CampaignSkillGrant created = new CampaignSkillGrant { skillId = id };
            freeSkillGrants.Add(created);
            return created;
        }

        private static CampaignResourceAmount FindInList(List<CampaignResourceAmount> values, string id)
        {
            foreach (CampaignResourceAmount value in values)
                if (value != null && string.Equals(value.resourceId, id, StringComparison.OrdinalIgnoreCase)) return value;
            return null;
        }
    }

    public static class CampaignTravel
    {
        public const string BaseScene = "CampaignBase";
        public const string MissionScene = "HR Floor one";
        public const string VelariaScene = "Velaria";
        public static string ChooseMissionScene(string planetId, string lastVelariaScene)
        {
            if (planetId != "velaria") return MissionScene;

            var cities = new List<string>();
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string name = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
                if (IsVelariaScene(name)) cities.Add(name);
            }

            if (cities.Count == 0) return VelariaScene;
            if (cities.Count > 1) cities.Remove(lastVelariaScene);
            return cities[UnityEngine.Random.Range(0, cities.Count)];
        }

        public static bool IsVelariaScene(string scene) => scene == VelariaScene ||
            (scene != null && scene.StartsWith(VelariaScene + " - ", StringComparison.Ordinal));
        public static bool IsMissionScene(string scene) => scene == MissionScene || IsVelariaScene(scene);
        internal static CampaignExpeditionResult ReturnResult { get; set; }
        private static string pendingPlanet;
        internal static FlightMode Requested { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTravel()
        {
            pendingPlanet = null;
            Node=-1;
            Requested=FlightMode.Campaign;
            ReturnResult = null;
        }
        public static string PendingPlanet => pendingPlanet;
        public static void QueueMission(string planetId) => QueueMission(planetId,FlightMode.Campaign);
        internal static int Node { get; private set; }=-1;
        internal static void QueueMission(string id,FlightMode mode,int node=-1) { pendingPlanet=id; Requested=mode; Node=node; }
        public static string ConsumeMission() { string id = pendingPlanet; pendingPlanet = null; Node=-1; Requested=FlightMode.Campaign; return id; }
    }
}
