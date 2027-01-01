using System;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TINS.Campaign
{
    public sealed partial class CampaignBaseController : MonoBehaviour
    {
        public static CampaignBaseController Active { get; private set; }
        public event Action<int> SoulsChanged;
        private enum Panel { None, Menu, Missions, Skills, Armory, Results }
        private CampaignArmory armory;

        [SerializeField] private CampaignCatalog catalog;
        [SerializeField] private PlayerInputHandler playerInput;
        [SerializeField] private PlayerMovement playerMovement;
        [SerializeField] private GameObject missionPanel;
        [SerializeField] private CampaignPlanetNavigation planetNavigation;
        [SerializeField] private CampaignPlanetWindow planetWindow;
        [SerializeField] private GameObject skillPanel;
        [SerializeField] private CampaignMainMenu mainMenu;
        [SerializeField] private TMP_Text soulsLabel;
        [SerializeField] private TMP_Text resourceLabel;
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private TMP_SpriteAsset controlGlyphs;
        [SerializeField] private Button[] planetButtons;
        [SerializeField] private TMP_Text[] planetLabels;
        [SerializeField] private CampaignPurificationMapMask[] planetPurificationMasks;
        [SerializeField] private RectTransform planetMap;
        [SerializeField] private Button[] skillButtons;
        [SerializeField] private TMP_Text[] skillLabels;
        [SerializeField] private CampaignSkillTreeView campaignSkillTree;
        [SerializeField] private Button resetSkillsButton;
        [SerializeField] private Button closeButtonsMission;
        [SerializeField] private Button closeButtonsSkill;
        [SerializeField] private ShowSkillTreeManager originalSkillTree;
        [SerializeField] private Button originalSkillTreeButton;
        private BaseStationInteractable[] stations;
        private BaseStationInteractable nearbyStation;
        private BaseStationInteractable lastAudibleStation;
        private Image stationCard;
        private CampaignProfile profile;
        private CampaignMissionVignette.FlightAssets flightAssets;
        private Panel currentPanel;
        private bool pauseRequested;
        private CampaignShipJourney shipJourney;
        private CampaignShipCats shipCats;
        private ShipCrew crew;
        private bool enteringShip;
        private bool showPurchaseHint;
        private bool launchingMission;
        private string statusMessage;
        private TMP_Text campaignSkillsWallet;
        private TMP_Text campaignSkillsFeedback;

        public CampaignProfile Profile => profile;
        internal CampaignProfile ShipLoadout(GameObject actor) => crew?.Joined == true
            ? actor == playerInput.gameObject ? crew.P1 : crew.P2
            : profile;
        public CampaignCatalog Catalog => catalog;
        public bool IsReady => profile != null;

        public bool TrySpendSoulsForTree(int amount, string nodeId)
        {
            if (profile == null || !profile.HasFlash || amount < 0 || profile.souls < amount) return false;
            bool saved = CommitTreeChange(draft =>
            {
                draft.souls -= amount;
                draft.soulsInvested += amount;
                draft.RecordTreeSkillPurchase(nodeId);
                return true;
            });
            if (saved) Refresh();
            return saved;
        }

        public void RefundSoulsForTree(int amount, string nodeId)
        {
            if (profile == null || amount <= 0) return;
            if (CommitTreeChange(draft =>
            {
                if (!draft.RecordTreeSkillRefund(nodeId)) return false;
                draft.souls += CampaignProfile.NetRefund(amount);
                draft.soulsInvested = Mathf.Max(0, draft.soulsInvested - amount);
                return true;
            })) Refresh();
        }

        private bool CommitTreeChange(Func<CampaignProfile, bool> change)
        {
            bool applied = false;
            bool saved = profile.CommitSkillChange(draft => applied = change(draft));
            if (!saved && applied)
            {
                statusMessage = CampaignText.Get("save.error");
                campaignSkillTree?.ReportSaveFailure();
                CampaignAudio.Request(CampaignCue.Error);
            }
            if (!saved) Refresh();
            return saved;
        }

        private void Awake()
        {
            Active = this;
            profile = CampaignProfile.Load();
        }

        private void Start()
        {
            flightAssets = new CampaignMissionVignette.FlightAssets();
            if (catalog == null) catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
            if (catalog == null)
            {
                Debug.LogError("The Base cannot open its stations because the campaign catalog is missing.", this);
                enabled = false;
                return;
            }
            if (profile.EnsurePurchaseLedger(catalog.skills)) profile.Save();
            planetWindow?.Show(catalog, profile);
            if (planetNavigation == null) EnsureMapLayers();
            if (playerInput == null) playerInput = FindFirstObjectByType<PlayerInputHandler>();
            if (playerMovement == null && playerInput != null) playerMovement = playerInput.GetComponent<PlayerMovement>();
            CampaignSoundscape.Bind(playerInput);
            PixelVoidMusic.PlayShip(transform);
            if (campaignSkillTree == null && skillPanel != null)
                campaignSkillTree = skillPanel.GetComponent<CampaignSkillTreeView>();
            var boardAnchor=System.Array.Find(FindObjectsByType<BaseStationInteractable>(FindObjectsSortMode.None),
                s=>s.StationType==BaseStationType.MissionBoard);
            if(boardAnchor)ShipFittings.Install(this,boardAnchor.transform.position);
            stations = FindObjectsByType<BaseStationInteractable>(FindObjectsSortMode.None);
            RefreshStationAccess();
            shipJourney = new CampaignShipJourney(this, stations, playerInput, statusLabel, controlGlyphs);
            if (playerInput && profile.planetProgress.Exists(p => p != null && p.rescued))
            {
                var board = System.Array.Find(stations, s => s.StationType == BaseStationType.MissionBoard);
                Vector2 home = board ? (Vector2)board.transform.position + Vector2.down * 3.4f : playerInput.transform.position;
                shipCats = new CampaignShipCats(profile, playerInput.transform, statusLabel, home);
            }
            if (playerInput && statusLabel) crew = new ShipCrew(this, playerInput, shipCats, stations, statusLabel);
            enteringShip = true;
            if (playerInput != null)
            {
                playerInput.OnInteract += QueueStationInteraction;
                playerInput.OnControllerChange += RefreshStationPrompt;
            }
            if (missionPanel != null) missionPanel.SetActive(false);
            if (planetNavigation != null)
            {
                planetNavigation.Configure(catalog, profile, LaunchMission, ClosePanels, Fly);
                planetNavigation.gameObject.SetActive(false);
            }
            if (skillPanel != null) skillPanel.SetActive(false);
            if (closeButtonsMission != null) closeButtonsMission.onClick.AddListener(ClosePanels);
            if (closeButtonsSkill != null) closeButtonsSkill.onClick.AddListener(ClosePanels);
            ConfigureCampaignSkills();
            if (resetSkillsButton != null && campaignSkillTree == null) resetSkillsButton.onClick.AddListener(ResetSkills);
            for (int i = 0; planetNavigation == null && i < planetButtons.Length; i++)
            {
                int index = i;
                planetButtons[i].onClick.AddListener(() => LaunchMission(index));
            }
            if (campaignSkillTree == null)
                for (int i = 0; i < skillButtons.Length; i++)
                {
                    int index = i;
                    skillButtons[i].onClick.AddListener(() => BuySkill(index));
                }
            Refresh();
            if (mainMenu != null)
                mainMenu.Bind(ClosePanels, () => OpenFromMenu(ShowMissionBoard));
            StartHomecoming(boardAnchor);
            if (CampaignDev.TakeOrbit() is string orbit)
            {
                enteringShip = false;
                requestedOrbit = orbit;
                BeginApproach(catalog.GetPlanet(orbit));
                return;
            }
            if (CampaignTravel.ReturnResult != null)
            {
                var result = CampaignTravel.ReturnResult;
                CampaignTravel.ReturnResult = null;
                currentPanel = Panel.Results;
                SetPlayerPaused(true);
                playerInput?.SetPauseInputBlocked(true);
                CampaignExpeditionResultScreen.Show(result, soulsLabel, () =>
                {
                    playerInput?.SetPauseInputBlocked(false);
                    HidePanels();
                    Broadcast(result);
                    if (!CampaignPanel.Blocking && profile.IsPurified(catalog.GetPlanet("velaria")) && profile.IsPurified(catalog.GetPlanet("nivora")))
                        CampaignJourneyPopup.Show(profile, "choose-route");

                });
            }
        }

        private void ConfigureCampaignSkills()
        {
            if (skillPanel == null) return;
            if (originalSkillTreeButton != null) originalSkillTreeButton.gameObject.SetActive(false);
            if (campaignSkillTree == null) SetButtonLabel(resetSkillsButton, CampaignText.Get("base.controller.reset.tins.upgrades"));

            Transform title = skillPanel.transform.Find("Skill Panel Title");
            if (campaignSkillTree == null && title != null && title.TryGetComponent(out TMP_Text titleText))
            {
                titleText.text = CampaignText.Get("base.controller.tins.upgrades");
                campaignSkillsWallet = Instantiate(titleText, title.parent, false);
                campaignSkillsWallet.name = "Campaign Skills Wallet";
                campaignSkillsWallet.fontSize = 18f;
                campaignSkillsWallet.raycastTarget = false;
                campaignSkillsWallet.rectTransform.anchoredPosition = new Vector2(0f, 275f);
                campaignSkillsWallet.rectTransform.sizeDelta = new Vector2(720f, 42f);
                campaignSkillsFeedback = Instantiate(campaignSkillsWallet, title.parent, false);
                campaignSkillsFeedback.name = "Campaign Skills Feedback";
                campaignSkillsFeedback.rectTransform.anchoredPosition = new Vector2(0f, -272f);
            }
        }

        private static void SetButtonLabel(UnityEngine.UI.Button button, string label)
        {
            if (button == null) return;
            var text = button.GetComponentInChildren<TMP_Text>(true);
            if (text != null) text.text = label;
        }

        private void FitSkillPanelToCanvas()
        {
            if (campaignSkillTree != null || skillPanel == null ||
                !(skillPanel.transform is RectTransform panel) || !(panel.parent is RectTransform parent)) return;
            float width = (parent.rect.width - 32f) / panel.rect.width;
            float height = (parent.rect.height - 32f) / panel.rect.height;
            float scale = Mathf.Clamp(Mathf.Min(width, height), 0.1f, 1f);
            panel.localScale = new Vector3(scale, scale, 1f);
        }

        private void EnsureMapLayers()
        {
            if (planetMap == null || catalog == null) return;
            if (planetPurificationMasks != null && planetPurificationMasks.Length == catalog.planets.Length &&
                System.Array.TrueForAll(planetPurificationMasks, mask => mask != null)) return;

            Sprite ocean = Resources.Load<Sprite>("PlanetMap/Planet map - ocean");
            Sprite corruption = Resources.Load<Sprite>("PlanetMap/Planet map - corrupted");
            Sprite purified = Resources.Load<Sprite>("PlanetMap/Planet map - purified");
            Sprite circle = Resources.Load<Sprite>("PlanetMap/Planet purification circle");
            if (ocean == null || corruption == null || purified == null || circle == null)
            {
                Debug.LogError("The campaign map sprites could not be loaded.", this);
                return;
            }

            planetMap.GetComponent<Image>().color = Color.white;
            CreateMapImage("Map Ocean Background", planetMap, ocean).transform.SetSiblingIndex(0);
            CreateMapImage("Map Corrupted Overlay", planetMap, corruption).transform.SetSiblingIndex(1);
            planetPurificationMasks = new CampaignPurificationMapMask[catalog.planets.Length];
            for (int i = 0; i < catalog.planets.Length; i++)
            {
                CampaignPlanet planet = catalog.planets[i];
                Vector2 anchor = new Vector2(planet.mapX, planet.mapY);
                Image circleImage = CreateMapImage("Purification - " + planet.id, planetMap, circle);
                circleImage.transform.SetSiblingIndex(2 + i);
                RectTransform circleRect = circleImage.rectTransform;
                circleRect.anchorMin = circleRect.anchorMax = anchor;
                circleRect.anchoredPosition = Vector2.zero;
                circleRect.sizeDelta = Vector2.zero;
                circleImage.gameObject.AddComponent<Mask>().showMaskGraphic = false;

                Image greenImage = CreateMapImage("Green Map Texture", circleRect, purified);
                RectTransform greenRect = greenImage.rectTransform;
                Vector2 mapSize = planetMap.rect.size;
                greenRect.anchorMin = greenRect.anchorMax = Vector2.one * 0.5f;
                greenRect.sizeDelta = mapSize;
                greenRect.anchoredPosition = -Vector2.Scale(anchor - Vector2.one * 0.5f, mapSize);

                CampaignPurificationMapMask mask = circleImage.gameObject.AddComponent<CampaignPurificationMapMask>();
                mask.Configure(planetMap, circleRect);
                planetPurificationMasks[i] = mask;
            }
        }

        private static Image CreateMapImage(string name, RectTransform parent, Sprite sprite)
        {
            var layer = new GameObject(name, typeof(RectTransform), typeof(Image));
            layer.transform.SetParent(parent, false);
            var image = layer.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return image;
        }

        internal bool TryRequestPause()
        {
            if (!isActiveAndEnabled || mainMenu == null) return false;
            pauseRequested = true;
            return true;
        }

        private void Update()
        {
            if(!launchingMission && !CampaignMissionVignette.IsLoading)profile?.CabinTime(Time.unscaledDeltaTime);
            GreetOrange();
            if(reunion){pauseRequested=false;return;}
            if (mainMenu && (mainMenu.ShipSettingsActive || mainMenu.ClosedSettingsFrame == Time.frameCount))
            {
                pauseRequested = false;
                return;
            }
            bool pause = pauseRequested;
            pauseRequested = false;
            crew?.Tick(currentPanel == Panel.None && !launchingMission && !CampaignInterface.Switching &&
                !CampaignMissionVignette.IsLoading && !CampaignJourneyPopup.IsOpen &&
                !CampaignPanel.Blocking && !CampaignControlMenu.Blocking && !AchievementMenu.Blocking, ref pause);
            if (profile!=null && !launchingMission && !CampaignMissionVignette.IsLoading)
                profile.logbook.aboard+=Time.unscaledDeltaTime;
            if (CampaignPanel.Blocking || CampaignControlMenu.Blocking || AchievementMenu.Blocking) return;
            shipCats?.Tick(currentPanel == Panel.None && !launchingMission && !CampaignInterface.Switching &&
                !CampaignMissionVignette.IsLoading && !CampaignJourneyPopup.IsOpen, nearbyStation != null);
            if (launchingMission || CampaignInterface.Switching || CampaignMissionVignette.IsLoading || CampaignJourneyPopup.IsOpen || currentPanel == Panel.Results) return;
            if (currentPanel == Panel.None)
            {
                if (crew?.Joined == true && Keyboard.current?.f2Key.wasPressedThisFrame == true)
                {
                    LaunchCrew();
                    return;
                }
                if (crew?.Joined != true && AvenueCoop.TryLaunch())
                {
                    launchingMission = true;
                    SetPlayerPaused(true);
                    return;
                }
                if (enteringShip)
                {
                    enteringShip = false;
                    shipJourney?.Enter();
                    if (CampaignJourneyPopup.IsOpen)
                    {
                        HandleGameOverScreen.HideEntryCurtain(gameObject.scene);
                        return;
                    }
                }
                shipJourney?.CheckFirstStep();
            }
            else if (showPurchaseHint && currentPanel == Panel.Skills && campaignSkillTree?.RevealingFlash != true)
            {
                showPurchaseHint = false;
                if (CampaignJourneyPopup.Show(profile, "flash-purchased", RestoreSkillFocus, campaignSkillTree?.InitialButton?.transform)) return;
            }
            ShowNewStation();
            UpdateNearbyStation();
            if (currentPanel == Panel.None)
            {
                if (pause && mainMenu && !CampaignMissionVignette.IsLoading)
                {
                    SetPlayerPaused(true);
                    CampaignInterface.SwitchPanel(ShowMainMenu);
                }
                return;
            }
            if (currentPanel == Panel.Skills) FitSkillPanelToCanvas();
            if ((pause && !CampaignControls.Submitting) || (crew?.Back ?? CampaignControls.Back))
            {
                if (currentPanel == Panel.Missions && planetNavigation != null && planetNavigation.TryGoBack()) return;
                ClosePanels();
            }
        }

        private readonly System.Collections.Generic.Queue<BaseStationInteractable> newStations = new();
        private BaseStationInteractable showingStation;
        private float stationStarted;

        private void ShowNewStation()
        {
            if (showingStation || newStations.Count == 0 || enteringShip || currentPanel != Panel.None ||
                !Camera.main || !Camera.main.TryGetComponent<CinemachineBrain>(out var brain) || !brain.isActiveAndEnabled) return;
            showingStation = newStations.Dequeue();
            if (!showingStation || !showingStation.isActiveAndEnabled) return;
            stationStarted = Time.unscaledTime;
            CinemachineCore.CameraUpdatedEvent.AddListener(HighlightStation);
        }

        private void HighlightStation(CinemachineBrain brain)
        {
            if (!showingStation || currentPanel != Panel.None || CampaignPanel.Blocking || CampaignJourneyPopup.IsOpen ||
                launchingMission || Time.unscaledTime - stationStarted >= 1.15f)
            {
                CinemachineCore.CameraUpdatedEvent.RemoveListener(HighlightStation);
                if (showingStation && Time.unscaledTime - stationStarted >= .55f)
                {
                    profile.MarkJourneyHint("station-" + showingStation.StationType);
                    profile.Save();
                }
                else if (showingStation) newStations.Enqueue(showingStation);
                showingStation = null;
                return;
            }
            var camera = brain.OutputCamera;
            if (!camera || camera != Camera.main || !camera.orthographic) return;
            float t = Time.unscaledTime - stationStarted;
            float blend = Mathf.SmoothStep(0, 1, Mathf.Min(t, 1.15f - t) / .45f);
            var target = showingStation.transform.position;
            target.z = camera.transform.position.z;
            camera.transform.position = Vector3.Lerp(camera.transform.position, target, .83f * blend);
            camera.orthographicSize /= 1f + .16f * blend;
        }

        private void RefreshStationAccess()
        {
            int cats = profile.planetProgress.FindAll(p => p != null && p.rescued).Count;
            foreach (var station in stations)
            {
                if (!station || !station.BelongsTo(this)) continue;
                bool visible = station.StationType switch
                {
                    BaseStationType.Lab => false,
                    BaseStationType.Shelter => cats > 0,
                    BaseStationType.Cabin => cats >= 1 || profile.voyage != null,
                    BaseStationType.Archive => profile.AttemptCount >= 3,
                    BaseStationType.Cannon => false,
                    BaseStationType.WeaponRack => playerInput && playerInput.TryGetComponent<EnsureStartingPistol>(out var weapons)
                        && weapons.Available(catalog, profile).Count > 1,
                    _ => true
                };
                if (station.gameObject.activeSelf != visible) station.gameObject.SetActive(visible);
                if (visible && station.StationType is not (BaseStationType.MissionBoard or BaseStationType.SkillTree)
                    && !profile.HasJourneyHint("station-" + station.StationType) && station != showingStation && !newStations.Contains(station))
                    newStations.Enqueue(station);
            }
        }

        private void UpdateNearbyStation()
        {
            BaseStationInteractable nearest = null;
            float nearestDistance = float.PositiveInfinity;
            if (playerInput != null && currentPanel == Panel.None &&
                (originalSkillTree == null || !originalSkillTree.IsSkillTreeOpen()))
            {
                foreach (BaseStationInteractable station in stations)
                {
                    if (station == null || !station.isActiveAndEnabled || !station.BelongsTo(this)) continue;
                    //station.ShowPlayerBehind(playerInput.transform.position);
                    float distance = station.DistanceSquaredTo(playerInput.transform.position);
                    if (distance > station.InteractionRadiusSquared || distance >= nearestDistance) continue;
                    nearest = station;
                    nearestDistance = distance;
                }
            }

            if (lastAudibleStation && playerInput &&
                lastAudibleStation.DistanceSquaredTo(playerInput.transform.position) > lastAudibleStation.InteractionRadiusSquared * 1.45f)
                lastAudibleStation = null;
            if (nearbyStation == nearest) return;
            if (nearest && nearest != lastAudibleStation)
            {
                lastAudibleStation = nearest;
                var sound = nearest.StationType switch
                {
                    BaseStationType.MissionBoard => CampaignSound.Expeditions,
                    BaseStationType.WeaponRack => CampaignSound.Rack,
                    _ => CampaignSound.Console
                };
                CampaignAudio.Play(sound, .22f, interval: .8f);
            }
            if (stationCard) Destroy(stationCard.gameObject);
            if (nearbyStation != null) nearbyStation.SetPromptVisible(false);
            nearbyStation = nearest;
            if (nearbyStation != null)
            {
                RefreshStationPrompt();
                nearbyStation.SetPromptVisible(true);
            }
        }

        private void RefreshStationPrompt()
        {
            if (nearbyStation != null)
            {
                var device = playerInput.CurrentPromptDevice;
                nearbyStation.SetPromptDevice(device);
                if (stationCard) Destroy(stationCard.gameObject);
                if (statusLabel)
                    stationCard = CampaignPrompt.Station(statusLabel,
                        nearbyStation.StationType switch
                        {
                            BaseStationType.MissionBoard => CampaignText.Get("base.controller.mission.station"),
                            BaseStationType.WeaponRack => CampaignText.Get("base.controller.armory"),
                            BaseStationType.Cannon => "Artilharia orbital",
                            BaseStationType.Cabin => CampaignText.Get("voyage.crew"),
                            BaseStationType.Archive => CampaignText.Get("ship.archive"),
                            BaseStationType.Lab => CampaignText.Get("ship.lab"),
                            BaseStationType.Shelter => CampaignText.Get("ship.shelter"),
                            _ => CampaignText.Get("base.controller.skills")
                        });
            }
            shipJourney?.UpdateMoveGlyph();
        }

        // Input System dispatches Interact before the EventSystem submits A.
        // Do not expose a newly selected button until that submit has finished.
        private int stationInputFrame = -1;
        private void QueueStationInteraction()
        {
            if (currentPanel == Panel.None && !CampaignPanel.Blocking && !CampaignJourneyPopup.IsOpen &&
                !CampaignInterface.Switching && !CampaignMissionVignette.IsLoading)
                stationInputFrame = Time.frameCount;
        }

        private void LateUpdate()
        {
            if (stationInputFrame == Time.frameCount) InteractWithNearestStation();
            if (!CampaignControls.UsingPad || CampaignPanel.Blocking || CampaignJourneyPopup.IsOpen ||
                CampaignInterface.Switching || CampaignMissionVignette.IsLoading || launchingMission ||
                CampaignControlMenu.Blocking || AchievementMenu.Blocking || !EventSystem.current) return;
            var focused = EventSystem.current.currentSelectedGameObject;
            if (currentPanel == Panel.Missions && planetNavigation && planetNavigation.isActiveAndEnabled)
                planetNavigation.KeepPadFocus(focused);
            else if (currentPanel == Panel.Skills && skillPanel && campaignSkillTree &&
                (!focused || !focused.activeInHierarchy || !focused.transform.IsChildOf(skillPanel.transform)) &&
                !campaignSkillTree.Confirming)
                RestoreSkillFocus();
        }

        private void InteractWithNearestStation()
        {
            if (!isActiveAndEnabled || launchingMission || CampaignPanel.Blocking || CampaignJourneyPopup.IsOpen) return;
            if (PetOrange() || reunion) return;
            UpdateNearbyStation();
            if (currentPanel != Panel.None || CampaignInterface.Switching || CampaignMissionVignette.IsLoading) return;
            if (!nearbyStation)
            {
                shipCats?.TryPet();
                return;
            }
            var station = nearbyStation;
            SetPlayerPaused(true);
            CampaignAudio.Request(CampaignCue.Forward);
            CampaignInterface.SwitchPanel(() =>
            {
                if (station) station.Open();
                if (currentPanel == Panel.None && !launchingMission && !CampaignPanel.Blocking) SetPlayerPaused(false);
            });
        }

        private void OnApplicationQuit(){if(profile!=null && profile.CabinBusy && !launchingMission)profile.Save();}
        // The default UI Navigate composite also reads the right stick. While a map
        // owns it, only the left stick and D-pad should advance the selected button.
        private InputAction viewportNavigation;
        private readonly System.Collections.Generic.List<int> panBindings = new();

        private void ReservePanStick()
        {
            RestoreNavigation();
            if (!EventSystem.current ||
                !EventSystem.current.TryGetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(out var module) ||
                !module.move || module.move.action == null) return;
            viewportNavigation = module.move.action;
            var bindings = viewportNavigation.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                if (bindings[i].overridePath != null ||
                    bindings[i].path?.StartsWith("<Gamepad>/rightStick", StringComparison.OrdinalIgnoreCase) != true) continue;
                panBindings.Add(i);
                viewportNavigation.ApplyBindingOverride(i, "");
            }
        }

        private void RestoreNavigation()
        {
            if (viewportNavigation == null) return;
            foreach (int index in panBindings) viewportNavigation.RemoveBindingOverride(index);
            panBindings.Clear();
            viewportNavigation = null;
        }

        private void OnDestroy()
        {
            RestoreNavigation();
            CinemachineCore.CameraUpdatedEvent.RemoveListener(HighlightStation);
            crew?.Dispose();
            if (Active == this) Active = null;
            if (playerInput != null)
            {
                playerInput.OnInteract -= QueueStationInteraction;
                playerInput.OnControllerChange -= RefreshStationPrompt;
            }
        }

        private void LaunchCrew()
        {
            if (!crew.Ready || !Application.CanStreamedLevelBeLoaded(AvenueCoop.Scene))
            {
                CampaignAudio.Request(CampaignCue.Error);
                return;
            }
            launchingMission = true;
            SetPlayerPaused(true);
            playerInput.SetPauseInputBlocked(true);
            crew.Depart();
            CampaignMissionVignette.LoadMission(flightAssets, "velaria", AvenueCoop.Scene, 0, statusLabel.font, OnMissionLoadFailed);
        }

        public void ShowMissionBoard() => OpenMissionBoard(false);

        private void OpenMissionBoard(bool afterOrbit)
        {
            if (crew?.Joined == true)
            {
                if (launchingMission || currentPanel != Panel.None) return;
                LaunchCrew();
                return;
            }
            if (catalog == null || currentPanel != Panel.None) return;
            if (!afterOrbit && profile.AttemptCount >= 2 && profile.souls >= 300 && !profile.HasJourneyHint("spend-souls") &&
                profile.AffordableUpgrade(catalog.skills) &&
                CampaignJourneyPopup.Show(profile, "spend-souls")) return;
            currentPanel = Panel.Missions;
            ReservePanStick();
            SetPlayerPaused(true);
            shipJourney?.VisitBoard();
            if (planetNavigation != null) planetNavigation.Open();
            else if (missionPanel != null) missionPanel.SetActive(true);
            if (skillPanel != null) skillPanel.SetActive(false);
            Refresh();
            if (planetNavigation == null) SelectFirst(planetButtons);
        }

        public void ShowMainMenu()
        {
            if (mainMenu == null || currentPanel != Panel.None) return;
            crew?.LockMenu(false);
            currentPanel = Panel.Menu;
            CampaignAudio.Play(CampaignSound.Pause, .3f, replacesClick: true);
            shipJourney?.Hide();
            mainMenu.Prepare(false, true);
            SetPlayerPaused(true);
            UpdateNearbyStation();
            Refresh();
            mainMenu.gameObject.SetActive(true);
        }

        private void OpenFromMenu(Action open)
        {
            CampaignInterface.SwitchPanel(() =>
            {
                HidePanels();
                open();
            });
        }

        internal void ShowWeaponRack() => ShowWeaponRack(false);

        internal void ShowWeaponRack(bool forGuest)
        {
            if (currentPanel != Panel.None || !playerInput || !statusLabel ||
                !playerInput.TryGetComponent<EnsureStartingPistol>(out var loadout)) return;
            var owner = crew?.Joined == true ? (forGuest ? crew.P2 : crew.P1) : profile;
            var choices = loadout.Available(catalog, owner);
            if (choices.Count == 0) return;
            crew?.LockMenu(forGuest);
            currentPanel = Panel.Armory;
            shipJourney?.Hide();
            SetPlayerPaused(true);
            UpdateNearbyStation();
            Refresh();
            if (!armory) armory = CampaignArmory.Create(statusLabel.canvas.rootCanvas.transform, ClosePanels);
            armory.Open(choices, owner, () =>
            {
                if (crew?.Joined == true) crew.Equip(forGuest);
                else loadout.Equip(catalog, profile);
            });
        }

        public void ShowSkillTree()
        {
            if (!nearbyStation || nearbyStation.StationType != BaseStationType.SkillTree) return;
            if (catalog == null || skillPanel == null || currentPanel != Panel.None) return;
            crew?.LockMenu(false);
            currentPanel = Panel.Skills;
            ReservePanStick();
            shipJourney?.VisitSkillStation();
            showPurchaseHint |= shipJourney?.HasPendingPurchaseHint == true;
            statusMessage = string.Empty;
            SetPlayerPaused(true);
            skillPanel.SetActive(true);
            FitSkillPanelToCanvas();
            campaignSkillTree?.Bind(catalog, profile, TryBuyTreeSkill, TryRefundTreeSkill, ResetSkills);
            Refresh();
            RestoreSkillFocus();
        }

        private void RestoreSkillFocus()
        {
            if (currentPanel != Panel.Skills) return;
            SetPlayerPaused(true);
            EventSystem.current?.SetSelectedGameObject(campaignSkillTree != null
                ? campaignSkillTree.InitialButton?.gameObject
                : closeButtonsSkill != null ? closeButtonsSkill.gameObject : null);
        }

        public void ClosePanels()
        {
            if (campaignSkillTree && campaignSkillTree.CancelConfirmation()) return;
            if (launchingMission || CampaignJourneyPopup.IsOpen || currentPanel == Panel.None || CampaignInterface.Switching) return;
            if (currentPanel == Panel.Menu) CampaignAudio.Play(CampaignSound.Resume, .3f, replacesClick: true);
            else CampaignAudio.Request(CampaignCue.Back);
            CampaignInterface.SwitchPanel(HidePanels);
        }

        private void HidePanels()
        {
            if (profile != null && stations != null) RefreshStationAccess();
            RestoreNavigation();
            crew?.UnlockMenu();
            currentPanel = Panel.None;
            enteringShip = true;
            if (armory) armory.gameObject.SetActive(false);
            if (mainMenu != null) mainMenu.gameObject.SetActive(false);
            if (planetNavigation != null) planetNavigation.gameObject.SetActive(false);
            if (missionPanel != null) missionPanel.SetActive(false);
            if (skillPanel != null) skillPanel.SetActive(false);
            statusMessage = string.Empty;
            SetPlayerPaused(false);
            EventSystem.current?.SetSelectedGameObject(null);
            Refresh();
        }

        private void LaunchMission(int index)
        {
            if(requestedMode==FlightMode.Campaign && profile.IntroVictoryClaimed && profile.IsUnlocked(catalog,index))
            { RouteBoard(index); return; }
            Fly(index,-1);
        }

        private void Fly(int index,int node)
        {
            if (launchingMission || CampaignInterface.Switching || CampaignMissionVignette.IsLoading) return;
            if (catalog == null || profile == null || index < 0 || index >= catalog.planets.Length || !profile.IsUnlocked(catalog, index))
            {
                CampaignAudio.Request(CampaignCue.Error);
                statusMessage = CampaignText.Get("base.controller.purify.the.required.planets.to.unlock");
                Refresh();
                return;
            }

            CampaignPlanet planet = catalog.planets[index];
            if (node >= 0 && node < planet.SectorCount && planet.route && planet.route.points[node].kind == Contract.Expedition &&
                profile.TrailCat() == null)
            {
                CampaignAudio.Request(CampaignCue.Error);
                statusMessage = profile.TrailRequirement;
                Refresh();
                return;
            }
            string destination = CampaignTravel.ChooseMissionScene(planet.id, profile.lastVelariaScene);
            if (!Application.CanStreamedLevelBeLoaded(destination))
            {
                CampaignAudio.Request(CampaignCue.Error);
                statusMessage = CampaignText.Get("base.controller.this.mission.is.unavailable");
                Refresh();
                return;
            }

            if (!SaveBeforeFlight()) return;
            launchingMission = true;
            CampaignAudio.Request(CampaignCue.MissionStart);
            SetPlayerPaused(true);
            playerInput?.SetPauseInputBlocked(true);
            EventSystem.current?.SetSelectedGameObject(null);
            CampaignTravel.QueueMission(planet.id,requestedMode,node);
            int stage = CampaignPlanetRotation.StageFor(profile.MissionsOn(planet.id), planet.missionsToPurify);
            TMP_FontAsset font = statusLabel != null ? statusLabel.font : null;
            CampaignMissionVignette.LoadMission(flightAssets, planet.id, destination, stage, font, OnMissionLoadFailed);
        }

        private bool SaveBeforeFlight()
        {
            // Persist time aboard and ship purchases before a fresh mission reads the profile.
            if (profile.Save()) return true;
            CampaignAudio.Request(CampaignCue.Error);
            statusMessage = CampaignText.Get("save.error");
            Refresh();
            return false;
        }

        private void OnMissionLoadFailed()
        {
            CampaignTravel.ConsumeMission();
            AvenueCoop.ConsumeLaunch(null);
            launchingMission = false;
            playerInput?.SetPauseInputBlocked(false);
            SetPlayerPaused(currentPanel != Panel.None);
            CampaignAudio.Request(CampaignCue.Error);
            statusMessage = CampaignText.Get("base.controller.could.not.load.the.mission");
            Refresh();
        }

        private void BuySkill(int index)
        {
            if (catalog == null || catalog.skills == null || profile == null || index < 0 || index >= catalog.skills.Length) return;
            CampaignSkill skill = catalog.skills[index];
            if (skill == null) return;
            if (!profile.CanBuy(skill))
            {
                CampaignAudio.Request(CampaignCue.Error);
                statusMessage = CampaignText.Format("base.controller.could.not.buy.check.the.price", skill.DisplayName);
                Refresh();
                return;
            }
            if (CommitTreeChange(draft => draft.TryBuy(skill))) FinishSkillPurchase(skill);
        }

        private bool TryBuyTreeSkill(CampaignSkill skill)
        {
            if (catalog == null || catalog.skills == null || profile == null || skill == null || Array.IndexOf(catalog.skills, skill) < 0) return false;
            if (campaignSkillTree == null || !campaignSkillTree.CanPurchase(skill)) return false;
            if (!CommitTreeChange(draft => draft.TryBuy(skill))) return false;
            FinishSkillPurchase(skill);
            return true;
        }

        private void FinishSkillPurchase(CampaignSkill skill)
        {
            CampaignAudio.Request(skill.effectType == CampaignSkillEffectType.WeaponUnlock
                ? CampaignCue.Equip : CampaignCue.Purchase);
            if (skill.effectType == CampaignSkillEffectType.WeaponUnlock)
                playerInput?.GetComponent<EnsureStartingPistol>()?.Equip(catalog, ShipLoadout(playerInput.gameObject));
            statusMessage = skill.effectType == CampaignSkillEffectType.WeaponUnlock
                ? CampaignText.Format("base.controller.equipped", skill.DisplayName) : CampaignText.Format("base.controller.upgraded", skill.DisplayName);
            if (skill.id == CampaignProfile.FlashSkillId && profile.Rank(skill.id) == 1 &&
                !profile.HasJourneyHint("flash-purchased")) showPurchaseHint = true;
            Refresh();
        }

        private bool TryRefundTreeSkill(CampaignSkill skill)
        {
            if (!CommitTreeChange(draft => draft.TryRefundRank(skill, catalog.skills))) return false;
            if (skill.effectType == CampaignSkillEffectType.WeaponUnlock)
                playerInput?.GetComponent<EnsureStartingPistol>()?.Equip(catalog, ShipLoadout(playerInput.gameObject));
            Refresh();
            return true;
        }

        private void ResetSkills()
        {
            if (profile == null) return;
            if (!CommitTreeChange(draft =>
            {
                draft.ResetCampaignSkills(catalog != null ? catalog.skills : null);
                return true;
            })) return;
            playerInput?.GetComponent<EnsureStartingPistol>()?.Equip(catalog, ShipLoadout(playerInput.gameObject));
            statusMessage = CampaignText.Format("base.controller.skills.reset.a.soul.fee.was", CampaignProfile.RefundFeePercent);
            Refresh();
        }

        private int lastSoulBalance = -1;

        private void Refresh()
        {
            if (profile == null || catalog == null) return;
            if (lastSoulBalance != profile.souls)
            {
                lastSoulBalance = profile.souls;
                SoulsChanged?.Invoke(lastSoulBalance);
            }
            bool hideBaseHud = currentPanel != Panel.None;
            string souls = CampaignCatalog.SoulBalance(profile.souls);
            string resources = CampaignCatalog.MaterialBalances(profile);
            if (soulsLabel != null) soulsLabel.enabled = !hideBaseHud && !resourceLabel;
            if (!resourceLabel && soulsLabel) soulsLabel.text = souls;
            if (resourceLabel != null)
            {
                resourceLabel.enabled = !hideBaseHud;
                resourceLabel.text = string.IsNullOrEmpty(resources) ? souls : souls + "    " + resources;
                resourceLabel.enableAutoSizing = true;
                resourceLabel.fontSizeMin = 16;
                resourceLabel.fontSizeMax = 26;
                resourceLabel.textWrappingMode = TextWrappingModes.NoWrap;
                CampaignResourceTooltip.Attach(resourceLabel, catalog);
            }
            if (statusLabel != null)
            {
                statusLabel.enabled = currentPanel is not (Panel.Skills or Panel.Menu or Panel.Armory);
                statusLabel.text = statusMessage;
            }
            if (campaignSkillsWallet != null)
            {
                campaignSkillsWallet.text = $"{souls}    {resources}";
                CampaignResourceTooltip.Attach(campaignSkillsWallet, catalog);
            }
            if (campaignSkillsFeedback != null) campaignSkillsFeedback.text = statusMessage;

            for (int i = 0; planetNavigation == null && i < planetButtons.Length && catalog.planets != null && i < catalog.planets.Length; i++)
            {
                CampaignPlanet planet = catalog.planets[i];
                bool unlocked = profile.IsUnlocked(catalog, i);
                bool purified = profile.IsPurified(planet);
                int done = profile.MissionsOn(planet.id);
                float purificationProgress = Mathf.Clamp01(done / (float)Mathf.Max(1, planet.missionsToPurify));
                if (planetLabels[i] != null)
                    planetLabels[i].text = $"{planet.displayName}\n{(purified ? CampaignText.Get("base.controller.purified") : unlocked ? CampaignText.Format("base.controller.missions", done, planet.missionsToPurify) : CampaignText.Get("base.controller.locked"))}";
                if (planetPurificationMasks != null && i < planetPurificationMasks.Length && planetPurificationMasks[i] != null)
                    planetPurificationMasks[i].SetProgress(purificationProgress);
                planetButtons[i].interactable = unlocked;
                Image image = planetButtons[i].GetComponent<Image>();
                if (image != null)
                {
                    Color corrupted = unlocked ? new Color(.72f, .37f, .18f) : new Color(.25f, .25f, .3f);
                    Color restored = new Color(.18f, .68f, .45f);
                    image.color = Color.Lerp(corrupted, restored, purificationProgress);
                }
                RectTransform marker = planetButtons[i].GetComponent<RectTransform>();
                if (planetMap != null)
                {
                    marker.anchorMin = marker.anchorMax = new Vector2(planet.mapX, planet.mapY);
                    marker.anchoredPosition = Vector2.zero;
                }
            }

            bool hasCampaignSkill = false;
            for (int i = 0; i < skillButtons.Length && catalog.skills != null && i < catalog.skills.Length; i++)
            {
                if (campaignSkillTree != null) break;
                CampaignSkill skill = catalog.skills[i];
                bool visible = profile.IsSkillVisible(skill);
                skillButtons[i].gameObject.SetActive(visible);
                if (!visible) continue;
                int rank = profile.Rank(skill.id);
                hasCampaignSkill |= rank > 0;
                bool maxed = rank >= skill.maximumRank;
                int resourceCost = skill.ResourceCostForRank(rank);
                string materialText = resourceCost == 0 || string.IsNullOrWhiteSpace(skill.ResourceIdForRank(rank)) ? string.Empty : "  +  " + CampaignCatalog.Price(skill.ResourceIdForRank(rank), resourceCost, profile.Resource(skill.ResourceIdForRank(rank)));
                bool canBuy = profile.CanBuy(skill);
                string costText = maxed ? CampaignText.Get("base.controller.max") : $"{(canBuy ? CampaignText.Get("base.controller.buy") : CampaignText.Get("base.controller.cost"))} · {CampaignCatalog.Price("almas", skill.CostForRank(rank), profile.souls)}{materialText}";
                if (skill.id == CampaignProfile.FlashSkillId && !profile.IntroVictoryClaimed && !profile.HasFlash)
                    costText = CampaignText.FirstLightRequirement;
                else if (skill.requiresFlash && !profile.HasFlash && catalog.FlashSkill != null)
                    costText = CampaignText.Format("base.controller.requires", catalog.FlashSkill.DisplayName);
                if (skillLabels[i] != null)
                    skillLabels[i].text = $"{skill.DisplayName}  {rank}/{skill.maximumRank}\n{skill.Description}\n{costText}";
                skillButtons[i].interactable = canBuy;
            }

            if (resetSkillsButton != null && campaignSkillTree == null) resetSkillsButton.interactable = hasCampaignSkill;
            if (currentPanel == Panel.Skills) campaignSkillTree?.Refresh();
        }

        private void SetPlayerPaused(bool paused)
        {
            if (playerInput != null) playerInput.SetCanMove(!paused);
            if (paused && playerMovement != null) playerMovement.StopImmediately();
        }

        private static void SelectFirst(Button[] buttons)
        {
            if (EventSystem.current == null || buttons == null) return;
            foreach (Button button in buttons)
                if (button != null && button.gameObject.activeInHierarchy && button.interactable)
                {
                    EventSystem.current.SetSelectedGameObject(button.gameObject);
                    return;
                }
        }
    }
}
