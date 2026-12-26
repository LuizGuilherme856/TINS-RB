using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using static TINS.Campaign.CampaignText;

namespace TINS.Campaign
{
    public sealed partial class CampaignBaseController
    {
        internal void Visit(BaseStationType type)
        {
            if (CampaignPanel.Blocking || launchingMission) return;
            string id = type == BaseStationType.Archive ? "ship.archive" : type == BaseStationType.Lab ? "ship.lab" : "ship.shelter";
            SetPlayerPaused(true);
            playerInput?.SetPauseInputBlocked(true);
            var view = CampaignPanel.Open(Get(id), ReleaseRecords, true, 848, 602);
            var header = view.Label("", 152, 26, 50, UIChrome.T.light);
            var content = view.Label("", 22, 23, 204);
            content.enableAutoSizing = true;
            content.fontSizeMax = 24;
            content.fontSizeMin = 15;
            var picture = UIChrome.Layer(view.Card, "Album", Color.white);
            picture.raycastTarget = false;
            picture.preserveAspect = true;
            UIChrome.Place(picture.rectTransform, UIChrome.Center, 0, 67, 166, 118);
            picture.enabled = false;

            var pages = new List<Action>();
            var journal = profile.logbook;
            Action inspect = null;
            TMP_Text action = null;
            if (type == BaseStationType.Shelter)
            {
                var cats = profile.planetProgress.FindAll(x => x != null && x.rescued);
                foreach (var item in cats)
                {
                    pages.Add(() =>
                    {
                        header.text = item.catName + "   ·   " + cats.Count + " / " + catalog.planets.Length;
                        var sprites = Resources.LoadAll<Sprite>(item.catCoat == "Original" ? "RescueCat" : "CatCoats/" + item.catCoat);
                        if (sprites.Length > 0)
                        {
                            picture.sprite = sprites[0];
                            picture.enabled = true;
                        }
                        UIChrome.Place(content.rectTransform, UIChrome.Center, 0, -51, 720, 90);
                        content.text = Get("cat.trait." + item.personality) + "\n" + catalog.GetPlanet(item.planetId)?.displayName;
                    });
                }
            }
            else if (type == BaseStationType.Lab)
            {
                foreach (var sample in journal.specimens)
                    pages.Add(() =>
                    {
                        bool boss = sample.key.StartsWith("boss-", StringComparison.Ordinal);
                        header.text = boss ? PlanetFoe.Guardian(sample.key.Substring(5)) : Get("foe." + sample.key);
                        content.text = Format("ship.kills", sample.kills) + "\n\n" + (sample.analyzed ? Get("study." + (boss ? "boss" : sample.key)) : Get("ship.studyHint"));
                        inspect = () =>
                        {
                            if (sample.kills <= 0 || sample.analyzed) return;
                            sample.analyzed = true;
                            if (!profile.Save()) sample.analyzed = false;
                        };
                        action.text = Get(sample.analyzed ? "ship.known" : "ship.study");
                        action.GetComponentInParent<UnityEngine.UI.Button>().interactable = !sample.analyzed && sample.kills > 0;
                    });
                foreach (var world in catalog.planets)
                {
                    if (!profile.IsUnlocked(catalog, catalog.IndexOf(world.id))) continue;
                    pages.Add(() =>
                    {
                        header.text = world.displayName;
                        picture.sprite = world.resourceCacheSprite;
                        picture.enabled = picture.sprite;
                        UIChrome.Place(content.rectTransform, UIChrome.Center, 0, -55, 720, 100);
                        content.text = CampaignCatalog.Amount(world.rewardResourceId, profile.Resource(world.rewardResourceId)) +
                            "\n" + (Find("planet." + world.id + ".description") ?? world.description);
                        action.text = Get("ship.known");
                        action.GetComponentInParent<UnityEngine.UI.Button>().interactable = false;
                    });
                }
            }
            else
            {
                pages.Add(() =>
                {
                    header.text = Get("ship.stats");
                    content.text = Format("ship.totals", journal.kills, journal.shots, journal.soulsDelivered,
                        journal.missions.Sum(m => m.wins), journal.missions.Sum(m => m.attempts)) +
                        "\n\n" + Get("ship.archive") + "   " + CampaignJournal.Clock(journal.aboard) +
                        "   ·   " + Get("ship.missions") + "   " + CampaignJournal.Clock(journal.missions.Sum(m => m.duration));
                });
                foreach (var worldId in new[] { "velaria", "nivora", "marevia", "asterim", "dorsalia", "varkora" })
                {
                    var planet = catalog.GetPlanet(worldId);
                    if (planet == null || !planet.AvailableInEdition || profile.MissionsOn(worldId) == 0) continue;
                    pages.Add(() =>
                    {
                        int n = profile.MissionsOn(planet.id);
                        header.text = planet.displayName + "   ·   " + n + " / " + planet.missionsToPurify +
                            (journal.cycles > 0 ? "   +" + journal.cycles : "") + (journal.eclipse ? "   ·   Eclipse" : "");
                        string times = "";
                        for (int stage = 0; stage < planet.missionsToPurify; stage++)
                        {
                            string key = journal.RecordKey(planet.id, stage);
                            var best = journal.missions.Find(x => x.key == key);
                            times += (stage + 1) + "   " + (best != null && best.wins > 0 ? CampaignJournal.Clock(best.best) : "—") + "      ";
                        }
                        content.text = (profile.IsPurified(planet) ? Get("story." + planet.id) : Get("ship.signal")) +
                            "\n\n" + Get("ship.records") + "\n" + times.Trim();
                    });
                }
            }
            if (pages.Count == 0) pages.Add(() => { header.text = "0 / " + catalog.planets.Length; content.text = Get("ship.noCats"); });
            int page = 0;
            void Turn(int dir)
            {
                page = (page + dir + pages.Count) % pages.Count;
                UIChrome.Place(content.rectTransform, UIChrome.Center, 0, 22, 738, 204);
                picture.enabled = false;
                inspect = null;
                pages[page]();
                if (action) view.RefreshNavigation();
            }
            view.Choice("‹", -198, () => Turn(-1), -281, 104);
            view.Choice(Get("ship.back"), -198, view.Close, 0, 408, true);
            view.Choice("›", -198, () => Turn(1), 281, 104);
            if (type == BaseStationType.Lab) action = view.Choice(Get("ship.study"), -127, () => { inspect?.Invoke(); Turn(0); }, 0, 408);
            if (type == BaseStationType.Archive && journal.Finished && !CampaignEdition.Demo)
                view.Choice(Get("ship.modes"), -127, () => { view.Close(); OpenModes(); }, 0, 408);
            Turn(0);
        }

        private void ReleaseRecords()
        {
            if (!this || launchingMission) return;
            playerInput?.SetPauseInputBlocked(false);
            SetPlayerPaused(false);
        }

        private void Broadcast(CampaignExpeditionResult result)
        {
            if (result.completed < result.goal || profile.HasJourneyHint("lore-" + result.planetId)) return;
            SetPlayerPaused(true);
            playerInput?.SetPauseInputBlocked(true);
            var view = CampaignPanel.Open(result.planet, ReleaseRecords, true, 752, 410);
            view.Label(Get("story." + result.planetId), 4, 24, 172);
            view.Choice(Get("ship.back"), -126, view.Close, primary: true);
            profile.MarkJourneyHint("lore-" + result.planetId);
            profile.Save();
        }
    }
}
