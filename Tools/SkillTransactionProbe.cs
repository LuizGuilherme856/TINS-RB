using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using TINS.Campaign;

if (EditorApplication.isPlayingOrWillChangePlaymode) return "Run in Edit Mode";
var catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
var profile = new CampaignProfile { souls = 400 };
var flash = catalog.FlashSkill;
var key = CampaignProfile.PlaytestPathKey;
var prior = SessionState.GetString(key, "");
var path = Path.GetFullPath($"Library/CampaignWork/SkillCheck-{Guid.NewGuid():N}/test.json");
const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
var locked = typeof(CampaignProfile).GetField("saveLocked", flags);
var change = typeof(CampaignProfile).GetMethod("CommitSkillChange", flags);
var checks = 0;
void Check(bool passed, string test)
{
    if (!passed) throw new Exception(test);
    checks++;
}
bool Commit(Func<CampaignProfile, bool> edit) => (bool)change.Invoke(profile, new object[] { edit });
void Reject(Func<CampaignProfile, bool> edit)
{
    locked.SetValue(profile, true);
    string original = JsonUtility.ToJson(profile);
    bool allowed = false;
    Check(!Commit(draft => allowed = edit(draft)) && allowed, "Write should be refused after validation");
    Check(original == JsonUtility.ToJson(profile), "Failed write changed live profile");
    locked.SetValue(profile, false);
}
try
{
    SessionState.SetString(key, path);
    profile.CompleteIntroMission(catalog.GetPlanet("velaria"));
    int before = profile.souls;
    Reject(p => p.TryBuy(flash));
    Check(!File.Exists(path), "unexpected profile created");
    Check(Commit(p => p.TryBuy(flash)), "purchase");
    Check(profile.HasFlash && profile.souls == before - flash.CostForRank(0), "incorrect debit");
    Check(CampaignProfile.Load().Rank(flash.id) == 1, "purchase not persisted");
    Reject(p => p.TryRefundRank(flash, catalog.skills));
    Check(Commit(p => p.TryRefundRank(flash, catalog.skills)), "refund");
    Check(!profile.HasFlash && !CampaignProfile.Load().HasFlash, "refund not persisted");
    Check(Commit(p => p.TryBuy(flash)), "second purchase");
    Reject(p => { p.ResetCampaignSkills(catalog.skills); return true; });
    Check(Commit(p => { p.ResetCampaignSkills(catalog.skills); return true; }), "reset");
    Check(!CampaignProfile.Load().HasFlash && profile.skillPurchases.Count == 0, "reset not persisted");
    Check(!Commit(p => p.TryRefundRank(flash, catalog.skills)), "duplicate refund");
    return new { checks, path };
}
finally { SessionState.SetString(key, prior); }
