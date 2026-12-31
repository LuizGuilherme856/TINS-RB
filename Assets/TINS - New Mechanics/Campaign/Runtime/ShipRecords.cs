using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using static TINS.Campaign.CampaignText;

namespace TINS.Campaign
{
    public sealed partial class CampaignBaseController
    {
        internal void Visit(BaseStationType type)
        {
            if (CampaignPanel.Blocking || launchingMission) return;
            if(type==BaseStationType.Cabin){OpenCabin();return;}
            if(type==BaseStationType.Cannon) return;
            string id = type == BaseStationType.Archive ? "ship.archive" : type == BaseStationType.Lab ? "ship.lab" : "ship.shelter";
            SetPlayerPaused(true);
            playerInput?.SetPauseInputBlocked(true);
            bool archive = type == BaseStationType.Archive;
            bool shelter = type == BaseStationType.Shelter;
            var cats = shelter ? profile.planetProgress.FindAll(x => x != null && x.rescued) : null;
            int inset = shelter && cats.Count < 2 ? 60 : 0;
            var view = CampaignPanel.Open(Get(id), ReleaseRecords, true, archive ? 1152 : shelter ? 884 : 848,
                archive ? 688 : shelter ? 648 - 2 * inset : 602);
            Button renameButton = null, furniture = null, companion = null;
            var labels = new List<string>();
            var portraits = new List<Sprite>();
            var header = view.Label("", 152, 26, 50, UIChrome.T.light, strong: true);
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
                if (cats.Count > 0)
                {
                    CampaignPlanetProgress selected = null;
                    header.enabled = false;
                    var nameBox = UIChrome.Layer(view.Card, "Nome", Color.clear);
                    UIChrome.Place(nameBox.rectTransform, UIChrome.Center, 43, 157 - inset, 267, 54);
                    nameBox.raycastTarget = true;
                    var field = nameBox.gameObject.AddComponent<TMP_InputField>();
                    var name = view.Label("", 0, 40, 52, UIChrome.T.ink, 0, 265, strong: true);
                    name.alignment = TextAlignmentOptions.Left;
                    name.textWrappingMode = TextWrappingModes.NoWrap;
                    name.fontSizeMin = 15;
                    name.rectTransform.SetParent(nameBox.transform, false);
                    name.richText = false;
                    field.targetGraphic = nameBox;
                    field.textViewport = nameBox.rectTransform;
                    field.textComponent = (TextMeshProUGUI)name;
                    field.characterLimit = 18;
                    field.richText = false;
                    field.onValidateInput = (_, _, ch) => ch == '<' || ch == '>' || char.IsControl(ch) ? '\0' : ch;
                    void SaveName(string value)
                    {
                        if (selected == null) return;
                        string original = selected.catName;
                        value = value.Trim();
                        if (value.Length > 0 && value != original)
                        {
                            selected.catName = value;
                            if (!profile.Save()) selected.catName = original;
                        }
                        field.SetTextWithoutNotify(selected.catName);
                    }
                    field.onEndEdit.AddListener(value => SaveName(field.wasCanceled ? selected.catName : value));
                    var rename = view.Choice(Get("cat.rename"), 157 - inset,
                        () => view.EditCatName(field.text, field.characterLimit, SaveName), 289, 185, height: 42);
                    furniture = view.Choice(Get("voyage.furniture"), -248 + inset, () =>
                    {
                        view.Close();
                        OpenCabinFurniture(true);
                    }, -148, 252, height: 48).GetComponentInParent<Button>();
                    renameButton = rename.GetComponentInParent<Button>();
                    renameButton.GetComponent<UIActionSkin>().ShowSubmitGlyph = false;
                    rename.transform.parent.name = "Rename cat";
                    view.RenameCat = () => view.EditCatName(field.text, field.characterLimit, SaveName);
                    var theme = UIChrome.T;
                    var portrait = UIChrome.Layer(view.Card, "Retrato do gato", theme.raised);
                    UIChrome.Place(portrait.rectTransform, UIChrome.Center, -257, 64 - inset, 240, 240);
                    UIChrome.Panel(portrait);
                    portrait.color = theme.raised;
                    picture.transform.SetParent(portrait.transform, false);
                    UIChrome.Place(picture.rectTransform, UIChrome.Center, 0, 0, 192, 192);

                    var divider = UIChrome.Layer(view.Card, "Divisor", theme.muted);
                    UIChrome.Place(divider.rectTransform, UIChrome.Center, 146, 115 - inset, 472, 4);
                    UIChrome.Rule(divider);
                    var heart = UIChrome.Layer(view.Card, "Personalidade", Color.white);
                    heart.sprite = theme.heart;
                    heart.preserveAspect = true;
                    UIChrome.Place(heart.rectTransform, UIChrome.Center, -75, 78 - inset, 26, 26);
                    content.alignment = TextAlignmentOptions.Left;
                    var marker = UIChrome.Layer(view.Card, "Estado", theme.light);
                    marker.sprite = theme.diamondFull;
                    UIChrome.Place(marker.rectTransform, UIChrome.Center, -75, 34 - inset, 20, 20);
                    var state = view.Label("", 34 - inset, 23, 38, theme.light, 166, 430);
                    state.alignment = TextAlignmentOptions.Left;
                    bool trained = profile.Rank("mastery-cat-courier") > 0;
                    TMP_Text choice = null;
                    void RefreshChoice()
                    {
                        bool available = selected.post == 0 && !selected.away && selected.recovery <= 0;
                        state.text = (available && !selected.accompany ? Get("cat.aboard") + "  ·  " : "") + ExpeditionTerminal.Status(selected);
                        if (selected.away && profile.voyage != null)
                            state.text += "   " + Voyage.Clock(profile.voyage.remaining);
                        rename.text = (CampaignControls.UsingPad ?
                            CampaignControls.Display("<Gamepad>/buttonWest", CampaignControls.DeviceType) + "  " : "") + Get("cat.rename");
                        marker.color = state.color = available ? UIChrome.T.light : UIChrome.T.gold;
                        choice.text = Get(selected.accompany ? "cat.stay" : "cat.take");
                        bool canToggle = available && (trained || selected.accompany);
                        if (companion.interactable != canToggle)
                        {
                            companion.interactable = canToggle;
                            view.RefreshNavigation();
                        }
                    }
                    choice = view.Choice("", -29 - inset, () =>
                    {
                        if (selected.post != 0 || selected.away || selected.recovery > 0)
                        {
                            choice.text = ExpeditionTerminal.Status(selected);
                            return;
                        }
                        selected.accompany = !selected.accompany;
                        if (!profile.Save()) selected.accompany = !selected.accompany;
                        RefreshChoice();
                    }, 146, 472, true, 54);
                    companion = choice.GetComponentInParent<Button>();
                    if (trained && CampaignControls.UsingPad && UnityEngine.EventSystems.EventSystem.current)
                        UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(choice.transform.parent.gameObject);
                    System.Collections.IEnumerator SyncCat()
                    {
                        var wait = new WaitForSecondsRealtime(.5f);
                        while (view)
                        {
                            yield return wait;
                            if (!view || !state || !state.gameObject.activeInHierarchy) continue;
                            RefreshChoice();
                        }
                    }
                    view.StartCoroutine(SyncCat());
                    if (!trained)
                    {
                        var required = System.Array.Find(catalog.skills, skill => skill && skill.id == "mastery-cat-courier");
                        if (required) view.Label(CampaignText.Format("cat.training", required.DisplayName),
                            -76 - inset, 18, 34, Color.white, 146, 466);
                    }
                    foreach (var item in cats)
                    {
                        labels.Add(item.catName);
                        var sprite = CatPortraits.ForCoat(item.catCoat);
                        portraits.Add(sprite);
                        pages.Add(() =>
                        {
                            selected = item;
                            UIChrome.Place(content.rectTransform, UIChrome.Center, 166, 78 - inset, 430, 38);
                            field.SetTextWithoutNotify(item.catName);
                            picture.sprite = sprite;
                            picture.enabled = picture.sprite;
                            string trait = Find("cat.trait." + item.personality);
                            content.text = (string.IsNullOrEmpty(trait) ? "" : trait + "    ·    ") + catalog.GetPlanet(item.planetId)?.displayName;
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
                var list = new GameObject("Estatísticas", typeof(RectTransform)).GetComponent<RectTransform>();
                list.SetParent(view.Card, false);
                UIChrome.Stretch(list);
                void Row(int index, Sprite icon, string key, string value, Color color)
                {
                    float y = 106 - index * 59;
                    var strip = UIChrome.Layer(list, key, UIChrome.T.raised);
                    UIChrome.Place(strip.rectTransform, UIChrome.Center, 0, y, 644, 53);
                    var symbol = UIChrome.Layer(strip.transform, "Ícone", color);
                    symbol.sprite = icon;
                    symbol.preserveAspect = true;
                    UIChrome.Place(symbol.rectTransform, UIChrome.Center, -277, 0, 34, 34);
                    var caption = view.Label(Get(key), 0, 25, 48, UIChrome.T.ink, -85, 308);
                    caption.transform.SetParent(strip.transform, false);
                    caption.alignment = TextAlignmentOptions.Left;
                    var total = view.Label(value, 0, 29, 48, color, 185, 204);
                    total.transform.SetParent(strip.transform, false);
                    total.alignment = TextAlignmentOptions.Right;
                }
                var theme = UIChrome.T;
                labels.Add(Get("achievement.combat"));
                Row(0, theme.crosshairs, "records.kills", journal.kills.ToString("N0"), theme.danger);
                Row(1, theme.ammoLargeSlot, "records.shots", journal.shots.ToString("N0"), theme.violet);
                Row(2, theme.jewel, "records.souls", journal.soulsDelivered.ToString("N0"), theme.light);
                int wins = journal.missions.Sum(m => m.wins), attempts = journal.missions.Sum(m => m.attempts);
                Row(3, theme.crest, "records.wins", $"{wins} / {attempts}", theme.gold);
                var records = BuildPlanetRecords(view);
                pages.Add(() =>
                {
                    records(null);
                    content.enabled = true;
                    header.text = "";
                    list.gameObject.SetActive(true);
                    UIChrome.Place(content.rectTransform, UIChrome.Center, 0, -129, 704, 37);
                    content.text = Get("ship.archive") + "   " + CampaignJournal.Clock(journal.aboard) +
                        "   ·   " + Get("ship.missions") + "   " + CampaignJournal.Clock(journal.missions.Sum(m => m.duration));
                });
                foreach (var worldId in new[] { "velaria", "nivora", "marevia", "asterim", "dorsalia", "varkora" })
                {
                    var planet = catalog.GetPlanet(worldId);
                    if (planet == null || !planet.AvailableInEdition || profile.MissionsOn(worldId) == 0) continue;
                    labels.Add(planet.displayName);
                    pages.Add(() =>
                    {
                        list.gameObject.SetActive(false);
                        content.enabled = false;
                        records(planet);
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
            if (type == BaseStationType.Lab)
            {
                view.Choice("‹", -198, () => Turn(-1), -281, 104);
                view.Choice(Get("ship.back"), -198, view.Close, 0, 408, true);
                view.Choice("›", -198, () => Turn(1), 281, 104);
                action = view.Choice(Get("ship.study"), -127, () => { inspect?.Invoke(); Turn(0); }, 0, 408);
            }
            else
            {
                var tabs = labels.Count > 1
                    ? RecordTabs(view, labels, portraits, index => { Turn(index - page); view.RefreshNavigation(); })
                    : Array.Empty<Button>();
                Button modes = null;
                if (archive && journal.Finished && !CampaignEdition.Demo)
                    modes = view.Choice(Get("ship.modes"), -245, () => { view.Close(); OpenModes(); }, -192, 348).GetComponentInParent<Button>();
                var back = view.Choice(Get("ship.back"), archive ? -245 : -248 + inset, view.Close, modes ? 192 : furniture ? 148 : 0, furniture ? 252 : 348, height: furniture ? 48 : 52)
                    .GetComponentInParent<Button>();
                // Vertical moves return to the current portrait or planet, even when the row has an even number of tabs.
                view.ConfigureNavigation = () =>
                {
                    Button active = tabs.Length == 0 ? null : tabs[page];
                    Button main = companion && companion.interactable ? companion : renameButton;
                    for (int i = 0; i < tabs.Length; i++)
                        Link(tabs[i], main, back, tabs[(i + tabs.Length - 1) % tabs.Length], tabs[(i + 1) % tabs.Length]);
                    Link(back, active ? active : main, null, furniture ? furniture : modes);
                    if (modes) Link(modes, active, null, null, back);
                    if (main)
                    {
                        Link(furniture, active ? active : main, null, null, back);
                        Link(companion, renameButton, active ? active : back);
                        Link(renameButton, null, main == companion ? companion : active ? active : back);
                    }
                };
                view.RefreshNavigation();
            }
            Turn(0);
        }

        private static void Link(Button button, Button up, Button down, Button left = null, Button right = null)
        {
            button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down,
                selectOnLeft = left, selectOnRight = right
            };
        }

        private static Button[] RecordTabs(CampaignPanel view, List<string> labels, List<Sprite> portraits, Action<int> select)
        {
            bool cats = portraits.Count > 0;
            float step = cats ? Mathf.Min(94, 844f / labels.Count) : Mathf.Min(288, 1044f / labels.Count);
            float width = step - 12;
            float y = cats ? -147 : 188;
            float height = cats ? 78 : 48;
            var buttons = new Button[labels.Count];
            var indicators = new Image[labels.Count];
            int active = 0;
            for (int i = 0; i < labels.Count; i++)
            {
                int index = i;
                void Activate()
                {
                    if (active == index) return;
                    indicators[active].enabled = false;
                    active = index;
                    indicators[active].enabled = true;
                    select(index);
                }
                float x = (i - (labels.Count - 1) * .5f) * step;
                var caption = view.Choice(cats ? "" : labels[i], y, Activate, x, width, height: height);
                var tab = buttons[i] = caption.GetComponentInParent<Button>();
                caption.fontSizeMax = 23;
                tab.name = (cats ? "Cat " : "Tab ") + i;
                tab.GetComponent<UIActionSkin>().ShowSubmitGlyph = false;
                var focus = new EventTrigger.Entry { eventID = EventTriggerType.Select };
                focus.callback.AddListener(data => { if (data is AxisEventData) Activate(); });
                tab.gameObject.AddComponent<EventTrigger>().triggers.Add(focus);
                if (cats)
                {
                    var thumb = UIChrome.Layer(tab.transform, "Retrato", Color.white);
                    thumb.sprite = portraits[i];
                    thumb.preserveAspect = true;
                    UIChrome.Place(thumb.rectTransform, UIChrome.Center, 0, 3, 48, 48);
                }
                var marker = indicators[i] = UIChrome.Layer(tab.transform, "Ativo", UIChrome.T.light);
                UIChrome.Place(marker.rectTransform, UIChrome.Center, 0, -height * .5f - 6, width - 10, 4);
                marker.enabled = i == active;
            }
            return buttons;
        }

        private Action<CampaignPlanet> BuildPlanetRecords(CampaignPanel view)
        {
            var theme = UIChrome.T;
            var journal = profile.logbook;
            var page = new GameObject("Registros do planeta", typeof(RectTransform)).GetComponent<RectTransform>();
            page.SetParent(view.Card, false);
            UIChrome.Stretch(page);

            TMP_Text Text(string caption, float x, float y, float width, float height, int size, Color color, bool bold = false)
            {
                var text = view.Label(caption, y, size, height, color, x, width, strong: bold);
                text.rectTransform.SetParent(page, false);
                return text;
            }

            var disk = UIChrome.Layer(page, "Planeta", Color.white);
            UIChrome.Place(disk.rectTransform, UIChrome.Center, -330, 45, 172, 172);
            var name = Text("", -330, -65, 346, 42, 31, theme.gold, true);
            var progress = Text("", -330, -102, 346, 32, 22, theme.light);
            var signal = UIChrome.Layer(page, "Transmissão", theme.raised);
            UIChrome.Place(signal.rectTransform, UIChrome.Center, 0, -164, 1000, 64);
            var message = Text("", 0, -164, 954, 58, 22, theme.ink);
            Text(Get("ship.missions"), -95, 113, 154, 38, 21, theme.secondary, true);
            Text(Get("records.wins"), 68, 113, 146, 38, 21, theme.secondary, true);
            Text(Get("ship.records"), 309, 113, 306, 38, 21, theme.violet, true).alignment = TextAlignmentOptions.Right;
            int count = catalog.planets.Where(p => p != null).Max(p => p.missionsToPurify);
            var rows = new Image[count];
            var marks = new Image[count];
            var attempts = new TMP_Text[count];
            var times = new TMP_Text[count];
            for (int i = 0; i < count; i++)
            {
                var strip = rows[i] = UIChrome.Layer(page, "Etapa " + i, theme.raised);
                UIChrome.Place(strip.rectTransform, UIChrome.Center, 156, 69 - i * 42, 670, 38);
                var mark = marks[i] = UIChrome.Layer(strip.transform, "Marca", theme.light);
                mark.sprite = theme.diamondFull;
                UIChrome.Place(mark.rectTransform, UIChrome.Center, -304, 0, 16, 16);
                TMP_Text Cell(string value, float x, float width, Color ink)
                {
                    var label = Text(value, x, 0, width, 34, 22, ink, true);
                    label.transform.SetParent(strip.transform, false);
                    return label;
                }
                Cell((i + 1).ToString("00"), -252, 66, theme.ink);
                attempts[i] = Cell("", -88, 158, theme.secondary);
                times[i] = Cell("", 226, 158, theme.light);
                times[i].alignment = TextAlignmentOptions.Right;
            }

            CampaignPlanetRotation rotation = null;
            view.destroyCancellationToken.Register(() => rotation?.Release());
            view.StartCoroutine(Rotate());
            System.Collections.IEnumerator Rotate()
            {
                var delay = new WaitForSecondsRealtime(CampaignPlanetRotation.SecondsPerFrame);
                int frame = 0;
                while (disk)
                {
                    if (rotation != null && disk.isActiveAndEnabled)
                        disk.sprite = rotation.Frame(frame++ % CampaignPlanetRotation.FrameCount);
                    yield return delay;
                }
            }

            return planet =>
            {
                rotation?.Release();
                rotation = null;
                disk.sprite = null;
                page.gameObject.SetActive(planet != null);
                if (planet == null) return;
                int completed = profile.MissionsOn(planet.id);
                int goal = planet.missionsToPurify;
                rotation = new CampaignPlanetRotation(planet.id, CampaignPlanetRotation.StageFor(completed, goal));
                disk.sprite = rotation.Frame(0);
                disk.enabled = disk.sprite != null;
                name.text = planet.displayName + (journal.cycles > 0 ? "   +" + journal.cycles : "") +
                    (journal.eclipse ? "   ·   Eclipse" : "");
                progress.text = Format("planet.navigation.purification", completed, goal);
                message.text = Get(profile.IsPurified(planet) ? "story." + planet.id : "ship.signal");
                for (int i = 0; i < rows.Length; i++)
                {
                    rows[i].gameObject.SetActive(i < goal);
                    if (i >= goal) continue;
                    string key = journal.RecordKey(planet.id, i);
                    var run = journal.missions.Find(item => item.key == key);
                    attempts[i].text = run == null ? "—" : run.wins + " / " + run.attempts;
                    bool recorded = run != null && run.wins > 0 && run.best > 0;
                    times[i].text = recorded ? CampaignJournal.Clock(run.best) : "—";
                    marks[i].color = times[i].color = recorded ? theme.light : theme.muted;
                }
            };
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
