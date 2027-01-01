using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static TINS.Campaign.CampaignText;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    internal sealed class ExpeditionTerminal : MonoBehaviour
    {
        private const int RowsPerPage = 3;
        private const float DestinationX = -310f, CrewX = 262f;

        private sealed class CrewRow
        {
            internal Button button;
            internal Image portrait, checkedIcon, selection;
            internal TMP_Text name, status;
        }

        private CampaignPanel panel;
        private CampaignProfile profile;
        private CampaignCatalog catalog;
        private CampaignPlanet[] worlds;
        private CampaignPlanetProgress[] cats;
        private readonly List<CampaignPlanetProgress> team = new();
        private readonly CrewRow[] rows = new CrewRow[RowsPerPage];
        private int worldIndex, route = 1, page, rotationFrame;
        private string displayedPlanetId, displayedCargo;
        private int displayedAmount = -1;
        private CampaignPlanetRotation rotation;
        private Image planetArt, timeIcon;
        private RawImage rewardIcon;
        private TMP_Text planetName, routeName, rewardTitle, reward, timeTitle, time, footerHint;
        private TMP_Text crewHeading, pageNumber, emptyCrew, details, chance, actionLabel, error;
        private Button worldPrevious, worldNext, routePrevious, routeNext, routeSelect, pagePrevious, pageNext, actionButton, helpButton;
        private bool showHelp;

        private CampaignPlanet Destination => worlds.Length > 0 ? worlds[worldIndex] : null;
        private int PageCount => Mathf.Max(1, (cats.Length + RowsPerPage - 1) / RowsPerPage);
        private static bool Free(CampaignPlanetProgress cat) => CampaignProfile.AvailableForTrip(cat);

        internal void Build(CampaignPanel view, CampaignProfile save, CampaignCatalog definitions,
            Action posts, Action furniture, Action refreshWallet)
        {
            panel = view;
            profile = save;
            catalog = definitions;
            worlds = catalog.planets.Where(planet => planet != null && profile.ClearedOrbit(planet) && profile.IsUnlocked(catalog, catalog.IndexOf(planet.id))).ToArray();
            cats = profile.planetProgress.Where(cat => cat != null && cat.rescued).ToArray();
            worldIndex = Mathf.Max(0, Array.FindIndex(worlds, planet => planet.id == profile.lastVisitedPlanetId));
            SelectFirstAvailable();

            // Use the normal fullscreen modal, with the title and controls aligned like the ship terminal.
            panel.GetComponent<Image>().color = T.space;
            Place(panel.Heading.rectTransform, Center, -252, 286, 632, 56);
            panel.Heading.alignment = TextAlignmentOptions.MidlineLeft;
            Title(panel.Heading, 42, T.ink);
            var close = panel.Choice(Get("ship.close"), 286, panel.Close, 478, 168, height: 46);
            close.GetComponentInParent<Button>().name = "Back button · Terminal";

            panel.Label(Get("voyage.destination"), 211, 32, 42, T.ink, DestinationX, 484, strong: true)
                .alignment = TextAlignmentOptions.MidlineLeft;
            Divider(-62, 3, 450, true);
            Divider(0, -244, 1116, false);

            planetArt = Layer(panel.Card, "Destination planet", Color.white);
            Place(planetArt.rectTransform, Center, DestinationX, 76, 228, 228);
            planetArt.preserveAspect = true;
            planetArt.enabled = false;
            worldPrevious = panel.ArrowChoice("Previous destination", false, -522, 76, () => ChangeWorld(-1));
            worldNext = panel.ArrowChoice("Next destination", true, -98, 76, () => ChangeWorld(1));
            planetName = panel.Label("", -46, 25, 38, T.ink, DestinationX, 474, strong: true);

            routePrevious = panel.ArrowChoice("Previous expedition", false, -522, -94, () => ChangeRoute(-1));
            routeName = panel.Choice("", -94, () => ChangeRoute(1), DestinationX, 350, height: 48);
            routeSelect = routeName.GetComponentInParent<Button>();
            routeSelect.name = "Expedition type";
            routeNext = panel.ArrowChoice("Next expedition", true, -98, -94, () => ChangeRoute(1));

            rewardTitle = panel.Label(Get("voyage.expected"), -141, 20, 30, T.secondary, -382, 340);
            rewardTitle.alignment = TextAlignmentOptions.MidlineLeft;
            timeTitle = panel.Label(Get("voyage.time"), -141, 20, 30, T.secondary, -143, 120);
            rewardIcon = new GameObject("Reward icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            rewardIcon.transform.SetParent(panel.Card, false);
            rewardIcon.raycastTarget = false;
            Place(rewardIcon.rectTransform, Center, -520, -182, 48, 48);
            reward = panel.Label("", -182, 26, 66, T.ink, -356, 268);
            reward.alignment = TextAlignmentOptions.MidlineLeft;
            timeIcon = Layer(panel.Card, "Time icon", Color.white);
            timeIcon.sprite = T.hourglassBusy;
            timeIcon.preserveAspect = true;
            Place(timeIcon.rectTransform, Center, -193, -182, 24, 24);
            time = panel.Label("", -182, 25, 54, T.ink, -129, 100);
            Readout(time);
            footerHint = panel.Label(Get("voyage.clockRule"), -220, 19, 34, T.secondary, DestinationX, 488);

            crewHeading = panel.Label(Get("voyage.chooseCrew"), 211, 30, 42, T.ink, 183, 450, strong: true);
            crewHeading.alignment = TextAlignmentOptions.MidlineLeft;
            pagePrevious = panel.ArrowChoice("Previous crew page", false, 455, 211, () => ChangePage(-1), 42, 38);
            TinsTextStyle.Bind(planetName, TextRole.Title);
            TinsTextStyle.Bind(crewHeading, TextRole.Title);
            TinsTextStyle.Bind(reward, TextRole.Reward);
            pageNumber = panel.Label("", 211, 17, 38, T.secondary, 501, 46);
            pageNext = panel.ArrowChoice("Next crew page", true, 547, 211, () => ChangePage(1), 42, 38);
            for (int i = 0; i < RowsPerPage; i++) rows[i] = MakeRow(i);

            emptyCrew = panel.Label(Get("ship.noCats"), 26, 25, 138, T.secondary, CrewX, 528);
            details = panel.Label("", -163, 18, 48, T.secondary, CrewX, 576);
            chance = panel.Label("", -214, 31, 48, T.light, 238, 504);
            TinsTextStyle.Bind(chance, TextRole.Reward);
            helpButton = panel.Choice("?", -214, () =>
            {
                showHelp = !showHelp;
                Refresh();
            }, 541, 48, height: 38).GetComponentInParent<Button>();
            helpButton.name = "Expedition information";

            panel.Choice(Get("voyage.posts"), -289, posts.Invoke, -478, 165);
            panel.Choice(Get("voyage.furniture"), -289, furniture.Invoke, -299, 165);
            error = panel.Label("", -289, 16, 48, T.danger, -56, 284);
            actionLabel = panel.Choice("", -289, () =>
            {
                Confirm();
                refreshWallet?.Invoke();
            }, 374, 366, true);
            actionLabel.richText = false;
            actionButton = actionLabel.GetComponentInParent<Button>();
            actionButton.name = "Send or collect expedition";
            panel.StartCoroutine(RefreshClock());
            Refresh();
            if (team.Count > 0 && EventSystem.current)
            {
                var index = Array.IndexOf(cats, team[0]) - page * RowsPerPage;
                if ((uint)index < rows.Length && rows[index].button.interactable)
                    EventSystem.current.SetSelectedGameObject(rows[index].button.gameObject);
            }
        }

        private void Divider(float x, float y, float length, bool vertical)
        {
            var line = Layer(panel.Card, "Terminal divider", T.muted);
            Place(line.rectTransform, Center, x, y, vertical ? 2 : length, vertical ? length : 4);
            if (!vertical) Rule(line);
        }

        private static void SetArrowEnabled(Button button, bool enabled)
        {
            button.interactable = enabled;
            var icon = button.transform.Find("Direction").GetComponent<Image>();
            icon.color = enabled ? Color.white : T.muted;
        }

        private CrewRow MakeRow(int slot)
        {
            var face = Layer(panel.Card, "Crew member " + (slot + 1), Color.white);
            Place(face.rectTransform, Center, CrewX, 137 - slot * 110, 596, 103);
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.onClick.AddListener(() => ToggleMember(page * RowsPerPage + slot));
            panel.RegisterChoice(button);

            // The standard UI skin keeps its hover/pressed animations. The data selection has its own check.
            var selection = Layer(face.transform, "Selected crew", new Color(T.raised.r, T.raised.g, T.raised.b, .87f));
            Stretch(selection.rectTransform, 8);

            var portrait = Layer(face.transform, "Cat portrait", Color.white);
            portrait.preserveAspect = true;
            Place(portrait.rectTransform, Center, -231, 0, 96, 96);

            var name = RowLabel(face.rectTransform, "Cat name", 10, 18, 365, 40, 27, T.ink);
            var status = RowLabel(face.rectTransform, "Cat status", 10, -19, 365, 36, 20, T.secondary);
            var check = Layer(face.transform, "Crew checkbox", Color.white);
            check.preserveAspect = true;
            Place(check.rectTransform, Center, 252, 0, 40, 40);

            return new CrewRow { button = button, portrait = portrait, selection = selection, name = name, status = status, checkedIcon = check };
        }

        private TMP_Text RowLabel(RectTransform parent, string name, float x, float y, float width, float height, float size, Color color)
        {
            var label = panel.Label("", 0, size, height, color, width: width);
            label.name = name;
            label.rectTransform.SetParent(parent, false);
            Place(label.rectTransform, Center, x, y, width, height);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = false;
            return label;
        }

        internal static string Status(CampaignPlanetProgress cat)
        {
            if (cat.away) return Get("voyage.away");
            if (cat.recovery > 0) return Format("voyage.resting", Voyage.Clock(cat.recovery));
            if (cat.accompany) return Get("voyage.companion");
            if (cat.post > 0) return Get("voyage.working");
            return Get("ship.available");
        }

        private void SelectFirstAvailable()
        {
            team.Clear();
            if (profile.voyage != null) return;
            var first = cats.FirstOrDefault(Free);
            if (first == null) return;
            team.Add(first);
            page = Array.IndexOf(cats, first) / RowsPerPage;
        }

        private void ChangeWorld(int dir)
        {
            if (profile.voyage != null || worlds.Length <= 1) return;
            worldIndex = (worldIndex + dir + worlds.Length) % worlds.Length;
            error.text = "";
            Refresh();
        }

        private void ChangeRoute(int dir)
        {
            if (profile.voyage != null || Destination == null) return;
            route = (route + dir + Voyage.Routes.Length) % Voyage.Routes.Length;
            error.text = "";
            Refresh();
        }

        private void ChangePage(int dir)
        {
            page = (page + dir + PageCount) % PageCount;
            Refresh();
        }

        private void ToggleMember(int index)
        {
            if (profile.voyage != null || (uint)index >= cats.Length) return;
            var cat = cats[index];
            if (!team.Remove(cat))
            {
                if (!Free(cat) || team.Count >= profile.TripCapacity) return;
                team.Add(cat);
            }
            error.text = "";
            Refresh();
        }

        private void Confirm()
        {
            var travel = profile.voyage;
            if (travel != null && travel.remaining > 0) return;
            bool success = travel != null
                ? profile.CollectTrip()
                : profile.SendTrip(catalog, Destination, route, team);
            if (success)
            {
                error.text = "";
                showHelp = false;
                SelectFirstAvailable();
            }
            else
            {
                error.text = Get("save.error");
                CampaignAudio.Request(CampaignCue.Error);
            }
            Refresh();
        }

        private CampaignPlanet TravelDestination(Voyage travel)
        {
            if (!string.IsNullOrEmpty(travel.destinationId))
                return catalog.GetPlanet(travel.destinationId);
            // Older voyages did not save a destination. Material rewards can identify their planet.
            return travel.cargo == "almas" ? null : catalog.planets.FirstOrDefault(planet =>
                planet != null && planet.rewardResourceId == travel.cargo);
        }

        private static string RouteTitle(int routeIndex, CampaignPlanet planet)
        {
            if (routeIndex == 1 && planet?.id == "nivora") return Get("voyage.ice");
            return Get("voyage.route." + Mathf.Clamp(routeIndex, 0, Voyage.Routes.Length - 1));
        }

        private void Refresh()
        {
            if (!panel || !panel.isActiveAndEnabled) return;

            var travel = profile.voyage;
            bool planning = travel == null;
            bool complete = travel != null && travel.remaining <= 0;
            var destination = planning ? Destination : TravelDestination(travel);
            int shownRoute = planning ? route : travel.route;
            if (planning) team.RemoveAll(cat => !Free(cat));
            SetPlanet(destination);
            planetName.text = destination?.displayName ?? Get(planning ? "planet.navigation.no.routes.available" : "voyage.unknownDestination");
            routeName.text = RouteTitle(shownRoute, destination);
            SetArrowEnabled(worldPrevious, planning && worlds.Length > 1);
            SetArrowEnabled(worldNext, planning && worlds.Length > 1);
            bool canChooseRoute = planning && destination != null;
            SetArrowEnabled(routePrevious, canChooseRoute);
            SetArrowEnabled(routeNext, canChooseRoute);
            routeSelect.interactable = canChooseRoute;

            // The report shows the real payout only after the cats return.
            string cargo = planning ? shownRoute == 0 ? "almas" : destination?.rewardResourceId : travel.cargo;
            int amount = complete ? travel.amount : Voyage.Amounts[Mathf.Clamp(shownRoute, 0, Voyage.Amounts.Length - 1)];
            rewardTitle.text = Get(complete ? "voyage.rewardFound" : "voyage.expected");
            SetReward(cargo, amount);
            timeTitle.text = Get("voyage.time");
            time.text = complete ? Voyage.Clock(0) : Voyage.Clock(planning ? profile.TripSeconds(shownRoute, team) : travel.remaining);

            crewHeading.text = Get(planning ? "voyage.chooseCrew" : "voyage.crew");
            pagePrevious.gameObject.SetActive(PageCount > 1);
            pageNext.gameObject.SetActive(PageCount > 1);
            pageNumber.gameObject.SetActive(PageCount > 1);
            pageNumber.text = $"{page + 1}/{PageCount}";
            emptyCrew.enabled = cats.Length == 0;
            for (int i = 0; i < rows.Length; i++)
            {
                int index = page * RowsPerPage + i;
                var row = rows[i];
                bool visible = index < cats.Length;
                row.button.gameObject.SetActive(visible);
                if (!visible) continue;

                var cat = cats[index];
                bool marked = planning ? team.Contains(cat) :
                    travel.crewPlanetIds is { Length: > 0 } ? travel.crewPlanetIds.Contains(cat.planetId) : cat.away;
                bool available = Free(cat);
                row.button.interactable = planning && available && (marked || team.Count < profile.TripCapacity);
                row.portrait.sprite = CatPortraits.ForCoat(cat.catCoat);
                row.portrait.color = available || marked ? Color.white : new Color(.7f, .7f, .8f, 1);
                if (row.name.text != cat.catName)
                {
                    row.name.text = cat.catName;
                    Type(row.name, 27, true, available || marked ? T.ink : T.secondary);
                }
                row.name.color = available || marked ? T.ink : T.secondary;
                row.status.text = Status(cat);
                row.status.color = available ? T.light : T.gold;
                row.selection.enabled = marked;
                row.checkedIcon.enabled = marked || planning && available;
                row.checkedIcon.sprite = marked ? T.checkedBox : T.checkboxOutline;
                row.checkedIcon.color = marked ? Color.white : T.secondary;
            }

            helpButton.interactable = planning;
            helpButton.gameObject.SetActive(planning);

            if (planning)
            {
                bool ready = destination != null && team.Count > 0;
                chance.text = ready ? Format("voyage.chance", profile.TripChance(destination, route, team)) : "-";
                chance.color = ready ? T.light : T.secondary;
                details.text = showHelp
                    ? Format("voyage.help", Get("voyage.trait." + Voyage.Focus[route]))
                    : Format("voyage.members", team.Count, profile.TripCapacity);
                actionLabel.text = !ready ? Get("voyage.selectCrew") : team.Count == 1
                    ? Format("voyage.sendOne", team[0].catName) : Get("voyage.sendTeam");
                actionButton.interactable = ready;
            }
            else if (complete)
            {
                chance.text = Get("voyage.result." + Mathf.Clamp(travel.outcome, 0, 3));
                chance.color = travel.outcome > 0 ? T.light : T.gold;
                details.text = (string.IsNullOrEmpty(travel.discovery) ? "" : "+" +
                    CampaignCatalog.Amount(travel.discovery, 1) + " " + CampaignExpeditionResultScreen.ResourceName(travel.discovery, 1)) +
                    (travel.route == 3 && travel.outcome > 0 ? "  " + Get("voyage.signalFound") : "");
                actionLabel.text = Get("voyage.collect");
                actionButton.interactable = true;
            }
            else
            {
                chance.text = Get("voyage.inProgress");
                chance.color = T.gold;
                details.text = Format("voyage.chance", travel.chance);
                actionLabel.text = Get("voyage.wait");
                actionButton.interactable = false;
            }

            panel.RefreshNavigation();
        }

        private void SetReward(string cargo, int amount)
        {
            if (displayedCargo == cargo && displayedAmount == amount) return;
            displayedCargo = cargo;
            displayedAmount = amount;
            if (string.IsNullOrEmpty(cargo))
            {
                reward.text = "-";
                rewardIcon.enabled = false;
                return;
            }
            reward.text = $"{amount:N0} {CampaignExpeditionResultScreen.ResourceName(cargo, amount)}";
            var atlas = Resources.Load<TMP_SpriteAsset>(cargo == "almas"
                ? "Sprite Assets/Campaign Soul UI" : "Sprite Assets/Campaign Resource Icons");
            int index = atlas ? atlas.GetSpriteIndexFromName(cargo) : -1;
            rewardIcon.enabled = index >= 0 && atlas.spriteSheet;
            if (rewardIcon.enabled)
            {
                var glyph = atlas.spriteCharacterTable[index].glyph.glyphRect;
                var texture = atlas.spriteSheet;
                rewardIcon.texture = texture;
                rewardIcon.uvRect = new Rect((float)glyph.x / texture.width, (float)glyph.y / texture.height,
                    (float)glyph.width / texture.width, (float)glyph.height / texture.height);
                float scale = 48f / Mathf.Max(glyph.width, glyph.height);
                rewardIcon.rectTransform.sizeDelta = new Vector2(glyph.width * scale, glyph.height * scale);
            }
        }

        private void SetPlanet(CampaignPlanet planet)
        {
            if (planet?.id == displayedPlanetId) return;
            rotation?.Release();
            rotation = null;
            displayedPlanetId = planet?.id;
            rotationFrame = 0;
            planetArt.sprite = null;
            planetArt.enabled = false;
            if (planet == null) return;
            // This is a reference image in the expedition database. The galaxy map displays actual purification.
            int previewStage = CampaignPlanetRotation.StageFor(planet.missionsToPurify, planet.missionsToPurify);
            rotation = new CampaignPlanetRotation(planet.id, previewStage);
            planetArt.sprite = rotation.Frame(0);
            planetArt.enabled = planetArt.sprite;
        }

        private IEnumerator RefreshClock()
        {
            int frames = 0;
            while (panel)
            {
                yield return new WaitForSecondsRealtime(CampaignPlanetRotation.SecondsPerFrame);
                if (rotation != null)
                {
                    rotationFrame = (rotationFrame + 1) % CampaignPlanetRotation.FrameCount;
                    if (rotation.Frame(rotationFrame) is Sprite sprite)
                    {
                        planetArt.sprite = sprite;
                        planetArt.enabled = true;
                    }
                }
                if (++frames >= 5)
                {
                    frames = 0;
                    Refresh();
                }
            }
        }

        private void OnDestroy() => rotation?.Release();
    }
}
