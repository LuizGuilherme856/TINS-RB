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
            if(type==BaseStationType.Cabin){OpenCabin();return;}
            if(type==BaseStationType.Cannon){OpenCannon();return;}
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
                if (cats.Count > 0)
                {
                    CampaignPlanetProgress selected = null;
                    header.enabled = false;
                    var nameBox = UIChrome.Layer(view.Card, "Nome", new Color32(39,30,65,255));
                    UIChrome.Place(nameBox.rectTransform, UIChrome.Center, 120, 99, 428, 58);
                    nameBox.raycastTarget = true;
                    var field = nameBox.gameObject.AddComponent<TMP_InputField>();
                    var name = view.Label("", 0, 28, 48, UIChrome.T.light, 0, 400);
                    name.rectTransform.SetParent(nameBox.transform, false);
                    name.richText = false;
                    field.targetGraphic = nameBox;
                    field.textViewport = nameBox.rectTransform;
                    field.textComponent = (TextMeshProUGUI)name;
                    field.characterLimit = 18;
                    field.richText = false;
                    field.onValidateInput = (_, _, ch) => ch == '<' || ch == '>' || char.IsControl(ch) ? '\0' : ch;
                    field.onEndEdit.AddListener(value =>
                    {
                        if (selected == null) return;
                        string original = selected.catName;
                        value = value.Trim();
                        if (!field.wasCanceled && value.Length > 0 && value != original)
                        {
                            selected.catName = value;
                            if (!profile.Save()) selected.catName = original;
                        }
                        field.SetTextWithoutNotify(selected.catName);
                    });
                    view.Label(Get("cat.rename"), 150, 18, 30, UIChrome.T.secondary, 120, 420);
                    var portrait = UIChrome.Layer(view.Card, "Retrato", Color.white);
                    UIChrome.Place(portrait.rectTransform, UIChrome.Center, -226, 26, 224, 222);
                    UIChrome.Slice(portrait, UIChrome.T.inset, Color.white);
                    picture.transform.SetParent(portrait.transform, false);
                    UIChrome.Place(picture.rectTransform, UIChrome.Center, 0, 0, 192, 192);
                    var number = view.Label("", -113, 22, 44, UIChrome.T.gold, -226, 208);
                    bool trained = profile.Rank("mastery-cat-courier") > 0;
                    TMP_Text choice = null;
                    void RefreshChoice()
                    {
                        choice.text = (selected.accompany ? "[X]  " : "[  ]  ") + Get("cat.follow");
                        choice.color = selected.accompany ? UIChrome.T.light : UIChrome.T.ink;
                    }
                    choice = view.Choice("", -73, () =>
                    {
                        if (selected.post != 0 || selected.away || selected.recovery > 0)
                        {
                            choice.text = ExpeditionTerminal.Status(selected);
                            return;
                        }
                        selected.accompany = !selected.accompany;
                        if (!profile.Save()) selected.accompany = !selected.accompany;
                        RefreshChoice();
                    }, 120, 428);
                    if (!trained) view.Label(Get("cat.training"), -122, 17, 36, UIChrome.T.gold, 120, 454);
                    foreach (var item in cats)
                    {
                        pages.Add(() =>
                        {
                            selected = item;
                            UIChrome.Place(content.rectTransform, UIChrome.Center, 120, 10, 436, 100);
                            field.SetTextWithoutNotify(item.catName);
                            number.text = (cats.IndexOf(item) + 1) + " / " + cats.Count;
                            picture.sprite = CatPortraits.ForCoat(item.catCoat);
                            picture.enabled = picture.sprite;
                            content.text = Get("cat.trait." + item.personality) + "\n" + catalog.GetPlanet(item.planetId)?.displayName;
                            RefreshChoice();
                        });
                    }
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
                    content.richText = true;
                    content.lineSpacing = 14;
                    string Stat(int n) => "<color=#9BFFDC><b>" + n.ToString("N0") + "</b></color>";
                    content.text = Format("ship.totals", Stat(journal.kills), Stat(journal.shots), Stat(journal.soulsDelivered),
                        Stat(journal.missions.Sum(m => m.wins)), Stat(journal.missions.Sum(m => m.attempts))) +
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
            view.Label(Get("ship.newLog"), 76, 21, 36, UIChrome.T.light);
            view.Label(Get("story." + result.planetId), -9, 24, 124);
            view.Choice(Get("ship.back"), -126, view.Close, primary: true);
            profile.MarkJourneyHint("lore-" + result.planetId);
            profile.Save();
        }
    }
}
