using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TINS.Campaign
{
    public sealed class CampaignPlanetNavigation : MonoBehaviour
    {
        [SerializeField] private RectTransform layout;
        [SerializeField] private GameObject overview;
        [SerializeField] private GameObject details;
        [SerializeField] private CampaignPlanetMarker[] markers;
        [SerializeField] private UnityEngine.UI.Image focusedPlanet;
        [SerializeField] private UnityEngine.UI.Image detailImage;
        [SerializeField] private TMP_Text planetName;
        [SerializeField] private TMP_Text description;
        [SerializeField] private TMP_Text rewards;
        [SerializeField] private TMP_Text progress;
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] private UnityEngine.UI.Button backButton;
        [SerializeField] private UnityEngine.UI.Button launchButton;
        [SerializeField] private CampaignPlanetMapGraphic routeChart;
        [SerializeField] private CampaignPlanetMapViewport mapViewport;
        [SerializeField] private TMP_Text campaignProgress;
        [SerializeField] private TMP_Text mapHint;
        [SerializeField] private TMP_Text detailStatus;
        [SerializeField] private UnityEngine.UI.Image detailMeter;
        [SerializeField] private CanvasGroup detailCard;
        [SerializeField, Min(0)] private float zoomDuration = .32f;

        private CampaignCatalog catalog;
        private CampaignProfile profile;
        private Action<int> launch;
        private CampaignPlanetMarker selected;
        private int selectedIndex = -1;
        private Vector2 focusPosition;
        private Vector2 focusSize;
        private readonly Dictionary<CampaignPlanetMarker, CampaignPlanetRotation> rotations = new();
        private readonly Dictionary<CampaignPlanetMarker, Sprite> placeholderSprites = new();
        private CampaignPlanetMarker[] campaignOrder;
        private Coroutine routeReveal;
        private CampaignPlanetMarker pulsingMarker;
        private Vector3 pulseBaseScale;
        private float rotationTime;
        private int displayedFrame;

        private void OnEnable() => FitLayout();

        private void OnRectTransformDimensionsChange() => FitLayout();

        private void FitLayout()
        {
            if (layout == null) return;
            Vector2 available = ((RectTransform)transform).rect.size;
            Vector2 design = layout.rect.size;
            if (available.x <= 0f || available.y <= 0f || design.x <= 0f || design.y <= 0f) return;

            // Use one continuous factor so all authored dimensions retain their proportions.
            float scale = Mathf.Min(available.x / design.x, available.y / design.y);
            layout.localScale = new Vector3(scale, scale, 1f);
        }

        public void Configure(CampaignCatalog campaignCatalog, CampaignProfile campaignProfile,
            Action<int> launchMission, Action close)
        {
            catalog = campaignCatalog;
            profile = campaignProfile;
            launch = launchMission;
            focusPosition = focusedPlanet.rectTransform.anchoredPosition;
            focusSize = focusedPlanet.rectTransform.sizeDelta;
            campaignOrder = new CampaignPlanetMarker[catalog.planets.Length];

            foreach (CampaignPlanetMarker marker in markers)
            {
                placeholderSprites.TryAdd(marker, marker.PlanetArt.sprite);
                int index = catalog.IndexOf(marker.PlanetId);
                marker.Button.interactable = index >= 0;
                if (index >= 0)
                {
                    campaignOrder[index] = marker;
                    var planet = catalog.planets[index];
                    var rect = (RectTransform)marker.transform;
                    rect.anchorMin = rect.anchorMax = new Vector2(planet.mapX, planet.mapY);
                    rect.anchoredPosition = Vector2.zero;
                }
                marker.Button.onClick.AddListener(() => ShowPlanet(marker));
                marker.DirectionalFocus += KeepDestinationVisible;
            }
            routeChart?.Bind(catalog, campaignOrder);
            closeButton.onClick.AddListener(() => close());
            backButton.onClick.AddListener(() => TryGoBack());
            launchButton.onClick.AddListener(() =>
            {
                if (selectedIndex >= 0 && profile.IsUnlocked(catalog, selectedIndex))
                    launch(selectedIndex);
            });
        }

        public void Open()
        {
            selected = null;
            gameObject.SetActive(true);
            LoadPlanetRotations();
            ShowOverview(true);
            var first = catalog.GetPlanet("velaria");
            if (!profile.IntroVictoryClaimed || first == null || profile.IsPurified(first)) return;
            CampaignPlanetMarker velaria = Array.Find(markers, marker => marker != null && marker.PlanetId == "velaria");
            Transform target = velaria != null ? velaria.Button.transform : null;
            Func<Vector3> meter = velaria != null && routeChart != null ? () => routeChart.ProgressWorldPosition(velaria) : null;
            if (profile.MissionsOn(first.id) == first.missionsToPurify - 1 &&
                CampaignJourneyPopup.Show(profile, "velaria-pressure", target: target, belowTarget: true, targetPoint: meter))
                return;
            CampaignJourneyPopup.Show(profile, "map-purification", target: target, belowTarget: true, targetPoint: meter);
        }

        public bool TryGoBack()
        {
            if (selectedIndex < 0) return false;
            CampaignAudio.Request(CampaignCue.Back);
            CampaignInterface.SwitchPanel(() => ShowOverview());
            return true;
        }

        private void ShowOverview(bool resetView = false)
        {
            StopAllCoroutines();
            ClearRouteEffect();
            selectedIndex = -1;
            details.SetActive(false);
            overview.SetActive(true);
            RefreshMap();
            ApplyPlanetFrame();

            CampaignPlanetMarker destination = selected != null && selected.Button.interactable
                ? selected : DefaultDestination();
            if (resetView)
            {
                if (!profile.IntroVictoryClaimed && destination != null) mapViewport?.Focus(destination.PlanetArt.rectTransform);
                else mapViewport?.FitOverview();
            }
            Select(destination != null ? destination.Button : closeButton);
            routeReveal = StartCoroutine(RevealNewRoutes());

        }

        private bool PendingRoute(int index)
        {
            var planet = catalog.planets[index];
            return planet.prerequisitePlanetIds is { Length: > 0 } && profile.MissionsOn(planet.id) == 0 &&
                profile.IsUnlocked(catalog, index) && !profile.HasJourneyHint("route-revealed-" + planet.id);
        }

        private IEnumerator RevealNewRoutes()
        {
            yield return null;
            while (CampaignJourneyPopup.IsOpen) yield return null;
            int routeNumber = 0;
            for (int i = 0; i < campaignOrder.Length; i++)
            {
                var marker = campaignOrder[i];
                if (marker == null || !PendingRoute(i)) continue;
                var planet = catalog.planets[i];
                var requirements = planet.prerequisitePlanetIds;
                string origin = Array.IndexOf(requirements, profile.lastVisitedPlanetId) >= 0
                    ? profile.lastVisitedPlanetId : requirements[0];
                int index = catalog.IndexOf(origin);
                if (index < 0 || campaignOrder[index] == null) continue;
                mapViewport?.FitOverview();
                const float travel = .78f, pulse = .58f;
                bool sounded = false;
                float routePitch = routeNumber++ % 2 == 0 ? 1f : 1.26f;
                for (float elapsed = 0; elapsed < travel; elapsed += Time.unscaledDeltaTime)
                {
                    if (!sounded && elapsed >= travel - .39f / routePitch)
                    {
                        sounded = true;
                        CampaignAudio.Play(CampaignSound.Route, .3f, pitch: routePitch);
                    }
                    routeChart?.ShowRouteSignal(campaignOrder[index], marker, elapsed / travel, 0f);
                    yield return null;
                }
                marker.ShowProgress(planet.displayName, CampaignDestinationState.Available,
                    DestinationColor(CampaignDestinationState.Available), 0, planet.missionsToPurify);
                pulsingMarker = marker;
                pulseBaseScale = marker.PlanetArt.rectTransform.localScale;
                if (!sounded) CampaignAudio.Play(CampaignSound.Route, .3f, pitch: routePitch);
                for (float elapsed = 0; elapsed < pulse; elapsed += Time.unscaledDeltaTime)
                {
                    float t = elapsed / pulse;
                    marker.PlanetArt.rectTransform.localScale = pulseBaseScale * (1f + .18f * Mathf.Sin(t * Mathf.PI));
                    routeChart?.ShowRouteSignal(campaignOrder[index], marker, 1f, t);
                    yield return null;
                }
                ClearRouteEffect();
                profile.MarkJourneyHint("route-revealed-" + planet.id);
                profile.Save();
            }
            routeReveal = null;
            if (!selected && profile.IsPurified(catalog.GetPlanet("velaria")) && profile.IsPurified(catalog.GetPlanet("nivora")))
                CampaignJourneyPopup.Show(profile, "choose-route");
        }

        private void ClearRouteEffect()
        {
            if (pulsingMarker != null) pulsingMarker.PlanetArt.rectTransform.localScale = pulseBaseScale;
            pulsingMarker = null;
            routeChart?.ShowRouteSignal(null, null, 0f, 0f);
        }

        private void OnDisable()
        {
            if (routeReveal != null) StopCoroutine(routeReveal);
            routeReveal = null;
            ClearRouteEffect();
        }

        private CampaignPlanetMarker DefaultDestination()
        {
            CampaignPlanetMarker first = null;
            foreach (CampaignPlanetMarker marker in campaignOrder)
            {
                if (marker == null || !marker.Button.interactable) continue;
                if (marker.State == CampaignDestinationState.Available) return marker;
                if (first == null) first = marker;
            }
            return first;
        }

        public void FocusDestination() => mapViewport?.Focus(DefaultDestination()?.PlanetArt.rectTransform);

        private void KeepDestinationVisible(CampaignPlanetMarker marker)
            => mapViewport?.KeepVisible((RectTransform)marker.transform);

        private void RefreshMap()
        {
            int purifiedCount = 0;
            int playableCount = 0;
            int availableCount = 0;
            CampaignPlanet firstAvailable = null;
            for (int i = 0; i < campaignOrder.Length; i++)
            {
                CampaignPlanet planet = catalog.planets[i];
                if (planet == null) continue;
                bool isPurified = profile.IsPurified(planet);
                if (planet.AvailableInDemo)
                {
                    playableCount++;
                    if (isPurified) purifiedCount++;
                }
                var state = !profile.IsUnlocked(catalog, i) ? CampaignDestinationState.Locked
                    : isPurified ? CampaignDestinationState.Purified : CampaignDestinationState.Available;
                if (state == CampaignDestinationState.Available)
                {
                    availableCount++;
                    firstAvailable ??= planet;
                }

                var marker = campaignOrder[i];
                if (PendingRoute(i)) state = CampaignDestinationState.Locked;
                if (marker != null)
                    marker.ShowProgress(planet.displayName, state, DestinationColor(state),
                        profile.MissionsOn(planet.id), planet.missionsToPurify);
            }

            if (campaignProgress != null)
                campaignProgress.text = (CampaignText.English ? $"{purifiedCount}/{playableCount} planets purified" : $"{purifiedCount}/{playableCount} planetas purificados");
            // The demo completes after Kepler. Restoring the sun still requires the full campaign.
            bool allPurified = Array.TrueForAll(catalog.planets, p => p != null && profile.IsPurified(p));
            if (mapHint != null)
                mapHint.text = !profile.IntroVictoryClaimed && firstAvailable != null ? (CampaignText.English ? $"{firstAvailable.displayName} · First light" : $"{firstAvailable.displayName} · Primeira luz")
                    : purifiedCount == playableCount ? CampaignText.Pick("Demo concluída. Obrigado por jogar!", "Demo complete. Thank you for playing!")
                    : availableCount > 1 ? (CampaignText.English ? $"{availableCount} routes open. Choose a mission." : $"{availableCount} rotas abertas. Escolha a próxima expedição.")
                    : firstAvailable != null ? (CampaignText.English ? $"Route open to {firstAvailable.displayName}." : $"Rota aberta para {firstAvailable.displayName}.")
                    : CampaignText.Pick("Nenhuma rota de expedição disponível.", "No routes available.");
            routeChart?.ShowSun(allPurified);
        }

        private Color DestinationColor(CampaignDestinationState state)
            => routeChart != null ? routeChart.Tint(state) : Color.white;

        private void ShowPlanet(CampaignPlanetMarker marker)
        {
            int index = catalog.IndexOf(marker.PlanetId);
            if (index < 0 || selectedIndex >= 0) return;

            CampaignPlanet planet = catalog.planets[index];
            if (!planet.AvailableInDemo)
            {
                CampaignAudio.Request(CampaignCue.Error);
                if (mapHint) mapHint.text = CampaignText.Pick($"{planet.displayName} não está disponível na demo.",
                    $"{planet.displayName} is not available in the demo.");
                return;
            }
            if (PendingRoute(index)) return;
            if (!profile.IsUnlocked(catalog, index))
            {
                CampaignAudio.Request(CampaignCue.Error);
                CampaignPlanet required = profile.FirstUnpurifiedPrerequisite(catalog, index);
                if (mapHint != null)
                    mapHint.text = required != null
                        ? (CampaignText.English ? $"Route locked. Purify {required.displayName} ({profile.MissionsOn(required.id)}/{required.missionsToPurify})." : $"Rota bloqueada. Purifique {required.displayName} ({profile.MissionsOn(required.id)}/{required.missionsToPurify}).")
                        : CampaignText.Pick("Rota bloqueada.", "Route locked.");
                return;
            }
            if (!profile.IntroVictoryClaimed && index == 0)
            {
                CampaignAudio.Request(CampaignCue.Forward);
                launch(index);
                return;
            }

            if (routeReveal != null) StopCoroutine(routeReveal);
            routeReveal = null;
            ClearRouteEffect();
            CampaignAudio.Request(CampaignCue.Forward);
            CampaignInterface.SwitchPanel(() => OpenDetails(marker, index, planet));
        }

        private Sprite icePreview;

        private void OpenDetails(CampaignPlanetMarker marker, int index, CampaignPlanet planet)
        {
            selected = marker;
            selectedIndex = index;
            focusedPlanet.sprite = marker.PlanetArt.sprite;
            focusedPlanet.color = marker.PlanetArt.color;
            if (icePreview) Destroy(icePreview);
            var size = detailImage.rectTransform.rect.size;
            icePreview = planet.id == "nivora"
                ? KeplerTerrain.Preview(profile.MissionsOn(planet.id), size.y > 0f ? size.x / size.y : 3.2f)
                : null;
            detailImage.sprite = icePreview ? icePreview : marker.DetailImage;
            planetName.text = planet.displayName;
            bool intro = !profile.IntroVictoryClaimed && planet.id == "velaria";
            description.text = intro ? CampaignText.Pick("Tutorial  ·  Proteja a Fornalha Cósmica e entregue nove almas para obter o Flash.", "Tutorial  ·  Protect the Cosmic Furnace and deliver nine souls to unlock Flash.") : CampaignText.Pick(planet.description,
                planet.id == "velaria" ? "Easy  ·  An abandoned city with few invaders. Learn to defend the Cosmic Furnace."
                : "Hard  ·  Glaciers and dense hordes. Use Flash to clear a path.");
            int minimum = intro ? CampaignProfile.IntroVictoryBonus + CampaignMissionTutorial.SoulGoal : planet.victorySouls;
            rewards.text = CampaignCatalog.Amount("almas", minimum) + "     " +
                (intro ? "" : CampaignCatalog.Amount(planet.rewardResourceId, planet.rewardPerMission));
            progress.text = (CampaignText.English ? $"Purification  {profile.MissionsOn(planet.id)}/{planet.missionsToPurify}" : $"Purificação  {profile.MissionsOn(planet.id)}/{planet.missionsToPurify}");
            launchButton.interactable = true;
            if (detailMeter != null)
            {
                float fraction = Mathf.Clamp01((float)profile.MissionsOn(planet.id) / Mathf.Max(1, planet.missionsToPurify));
                var fill = detailMeter.rectTransform;
                fill.anchorMax = new Vector2(fraction, fill.anchorMax.y);
                detailMeter.color = DestinationColor(marker.State);
            }
            if (detailStatus != null)
            {
                detailStatus.color = DestinationColor(marker.State);
                detailStatus.text = marker.State switch
                {
                    CampaignDestinationState.Locked => CampaignText.Pick("ROTA BLOQUEADA", "ROUTE LOCKED"),
                    CampaignDestinationState.Purified => CampaignText.Pick("PLANETA PURIFICADO", "PLANET PURIFIED"),
                    _ => CampaignText.Pick("EXPEDIÇÃO DISPONÍVEL", "MISSION AVAILABLE")
                };
            }
            if (launchButton.GetComponentInChildren<TMP_Text>() is TMP_Text launchLabel)
            {
                launchLabel.text = marker.State == CampaignDestinationState.Purified
                    ? CampaignText.Pick("Iniciar missão de defesa", "Start Defense Mission")
                    : CampaignText.Pick("Iniciar missão", "Start mission");
                launchLabel.enableAutoSizing = true;
                launchLabel.fontSizeMin = 18f;
            }

            RectTransform art = marker.PlanetArt.rectTransform;
            RectTransform focus = focusedPlanet.rectTransform;
            Vector2 start = focus.parent.InverseTransformPoint(art.TransformPoint(art.rect.center));
            Vector2 startSize = focus.parent.InverseTransformVector(art.TransformVector(art.rect.size));

            overview.SetActive(false);
            focus.anchoredPosition = start;
            focus.sizeDelta = startSize;
            if (detailCard != null) detailCard.alpha = 1f;
            details.SetActive(true);
            ApplyPlanetFrame();
            StartCoroutine(Zoom(focus, start, startSize));
            Select(launchButton.interactable ? launchButton : backButton);
        }

        private void LoadPlanetRotations()
        {
            foreach (CampaignPlanetMarker marker in markers)
            {
                int index = catalog.IndexOf(marker.PlanetId);
                if (index < 0) continue;
                CampaignPlanet planet = catalog.planets[index];
                int stage = CampaignPlanetRotation.StageFor(profile.MissionsOn(planet.id), planet.missionsToPurify);
                if (rotations.TryGetValue(marker, out CampaignPlanetRotation current))
                {
                    if (current.Stage == stage) continue;
                    current.Release();
                    marker.PlanetArt.sprite = placeholderSprites[marker];
                }
                rotations[marker] = new CampaignPlanetRotation(planet.id, stage);
            }
        }

        private void Update()
        {
            float period = CampaignPlanetRotation.FrameCount * CampaignPlanetRotation.SecondsPerFrame;
            rotationTime = Mathf.Repeat(rotationTime + Time.unscaledDeltaTime, period);
            int frame = Mathf.Min(CampaignPlanetRotation.FrameCount - 1,
                Mathf.FloorToInt(rotationTime / CampaignPlanetRotation.SecondsPerFrame));
            if (frame == displayedFrame) return;
            displayedFrame = frame;
            ApplyPlanetFrame();
        }

        private void ApplyPlanetFrame()
        {
            if (selectedIndex >= 0)
            {
                if (rotations.TryGetValue(selected, out CampaignPlanetRotation rotation) &&
                    rotation.Frame(displayedFrame) is Sprite frame)
                {
                    focusedPlanet.sprite = frame;
                    if (!icePreview && selected.UsesPlanetArtInDetails) detailImage.sprite = frame;
                }
                return;
            }

            foreach (var pair in rotations)
                if (pair.Value.Frame(displayedFrame) is Sprite frame)
                    pair.Key.PlanetArt.sprite = frame;
        }

        private void OnDestroy()
        {
            if (icePreview) Destroy(icePreview);
            foreach (CampaignPlanetRotation rotation in rotations.Values) rotation.Release();
        }

        private IEnumerator Zoom(RectTransform target, Vector2 start, Vector2 startSize)
        {
            for (float elapsed = 0; elapsed < zoomDuration; elapsed += Time.unscaledDeltaTime)
            {
                float blend = Mathf.SmoothStep(0, 1, elapsed / zoomDuration);
                target.anchoredPosition = Vector2.LerpUnclamped(start, focusPosition, blend);
                target.sizeDelta = Vector2.LerpUnclamped(startSize, focusSize, blend);
                yield return null;
            }
            target.anchoredPosition = focusPosition;
            target.sizeDelta = focusSize;
        }


        private static void Select(UnityEngine.UI.Button button)
            => EventSystem.current?.SetSelectedGameObject(button.gameObject);
    }
}
