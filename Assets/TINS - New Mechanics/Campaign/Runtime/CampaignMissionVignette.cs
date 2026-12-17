using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TINS.Campaign
{
    [DefaultExecutionOrder(10000)]
    internal sealed class CampaignMissionVignette : MonoBehaviour
    {
        private const string ResourceFolder = "Mission Travel/";
        // The engine swell starts at 975 ms (frame 13) and fades over the last 400 ms of the shot.
        private const int FlightSoundFrame = 13;
        private const string LoadingText = "Loading";
        private const string LoadingDots = "...";

        private static CampaignMissionVignette active;
        private Image matte;
        private bool isFlight;
        private float resumeTimeScale;
        private ThreadPriority previousLoadingPriority;
        private AsyncOperation sceneLoad;

        // Each visit to the Hub starts these requests before the player picks a destination.
        internal sealed class FlightAssets
        {
            internal readonly ResourceRequest backdrop = Resources.LoadAsync<Texture2D>(ResourceFolder + "espaco");
            internal readonly ResourceRequest flightAtlas = Resources.LoadAsync<Texture2D>(ResourceFolder + "voo-spritesheet");
            internal readonly ResourceRequest planetAtlas = Resources.LoadAsync<Texture2D>(ResourceFolder + "planetas-estaticos-atlas");
            internal readonly ResourceRequest corruptionAtlas = Resources.LoadAsync<Texture2D>(ResourceFolder + "corrupcao-atlas");
            internal readonly ResourceRequest sequenceFile = Resources.LoadAsync<TextAsset>(ResourceFolder + "viagem");
            internal readonly ResourceRequest planetsFile = Resources.LoadAsync<TextAsset>(ResourceFolder + "planetas-estaticos");

            internal bool IsReady => backdrop.isDone && flightAtlas.isDone && planetAtlas.isDone &&
                                     corruptionAtlas.isDone && sequenceFile.isDone && planetsFile.isDone;
        }

        internal static bool IsLoading => active != null;

        // Non-flight overlays belong to the outgoing scene and leave with it.
        internal static void LoadScene(string destination, string tip = null)
        {
            if (IsLoading || !Application.CanStreamedLevelBeLoaded(destination)) return;
            active = CreateOverlay(CampaignUITheme.Current.body, tip);
            active.StartCoroutine(active.ChangeScene(destination));
        }

        private IEnumerator ChangeScene(string destination)
        {
            var opening = gameObject.scene.name == CampaignMainMenu.TitleScene &&
                          destination == CampaignTravel.BaseScene && !CampaignProfile.HasSavedProfile
                ? CampaignOpening.Create(transform)
                : null;
            yield return FadeOut();
            if (opening)
            {
                yield return opening.Play();
                Destroy(opening.gameObject);
                // Present the loading overlay before scene activation can block the main thread.
                yield return null;
            }
            Time.timeScale = 1f;
            var operation = SceneManager.LoadSceneAsync(destination);
            if (operation == null) Destroy(gameObject);
        }

        private IEnumerator FadeOut()
        {
            var group = GetComponent<CanvasGroup>();
            float seconds = CampaignUITheme.Current.transition;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.SmoothStep(0f, 1f, t / seconds);
                yield return null;
            }
            group.alpha = 1f;
            // Render a fully black frame with the label before initiating any scene work.
            yield return null;
        }

        internal static void LoadMission(FlightAssets assets, string planetId, string destination,
            int purificationStage, TMP_FontAsset font, Action onLoadFailed)
        {
            var transition = CreateOverlay(font, FlightTip());
            transition.isFlight = true;
            transition.resumeTimeScale = Time.timeScale;
            transition.previousLoadingPriority = Application.backgroundLoadingPriority;
            active = transition;
            DontDestroyOnLoad(transition.gameObject);
            Time.timeScale = 0f;
            transition.StartCoroutine(transition.Load(assets, planetId, destination, purificationStage, onLoadFailed));
        }

        private IEnumerator Load(FlightAssets assets, string planetId, string destination,
            int purificationStage, Action onLoadFailed)
        {
            yield return FadeOut();
            while (!assets.IsReady) yield return null;
            Coroutine flight = StartCoroutine(Play(assets, planetId, purificationStage));
            yield return null;

            Application.backgroundLoadingPriority = ThreadPriority.Low;
            try
            {
                sceneLoad = SceneManager.LoadSceneAsync(destination);
                if (sceneLoad != null) sceneLoad.allowSceneActivation = false;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }

            if (sceneLoad == null)
            {
                onLoadFailed();
                Destroy(gameObject);
                yield break;
            }

            yield return flight;
            // Awake/Start and teardown can block the main thread. Keep them behind the final opaque frame.
            Application.backgroundLoadingPriority = previousLoadingPriority;
            sceneLoad.allowSceneActivation = true;
            yield return sceneLoad;
            // Give the destination scene a frame to finish its Start callbacks behind the overlay.
            yield return null;

            if (resumeTimeScale == 0f) resumeTimeScale = 1f;
            Destroy(gameObject);
        }

        private void LateUpdate()
        {
            // A scene's time manager can change the scale during startup.
            if (isFlight && Time.timeScale != 0f) Time.timeScale = 0f;
        }

        private void OnDestroy()
        {
            if (active != this) return;
            active = null;
            if (!isFlight) return;
            if (sceneLoad != null && !sceneLoad.isDone) sceneLoad.allowSceneActivation = true;
            Application.backgroundLoadingPriority = previousLoadingPriority;
            Time.timeScale = resumeTimeScale;
        }

        private IEnumerator Play(FlightAssets assets, string planetId, int purificationStage)
        {
            var backdrop = assets.backdrop.asset as Texture2D;
            var flightAtlas = assets.flightAtlas.asset as Texture2D;
            var planetAtlas = assets.planetAtlas.asset as Texture2D;
            var corruptionAtlas = assets.corruptionAtlas.asset as Texture2D;
            var sequenceFile = assets.sequenceFile.asset as TextAsset;
            var planetsFile = assets.planetsFile.asset as TextAsset;
            if (backdrop == null || flightAtlas == null || planetAtlas == null || corruptionAtlas == null ||
                sequenceFile == null || planetsFile == null)
            {
                Debug.LogWarning("Os arquivos da vinheta de viagem estão incompletos.");
                yield break;
            }

            Sequence sequence = JsonUtility.FromJson<Sequence>(sequenceFile.text);
            PlanetAtlas planets = JsonUtility.FromJson<PlanetAtlas>(planetsFile.text);
            string lightingId = LightingFor(purificationStage);
            PlanetCell cell = Array.Find(planets?.entries ?? Array.Empty<PlanetCell>(),
                entry => entry.planet_id == planetId && entry.lighting_id == lightingId);
            FlightFrame[] frames = sequence?.voo.frames;
            if (planetAtlas.width != corruptionAtlas.width || planetAtlas.height != corruptionAtlas.height ||
                cell.width <= 0 || cell.height <= 0 || cell.x < 0 || cell.y < 0 ||
                cell.x > planetAtlas.width - cell.width || cell.y > planetAtlas.height - cell.height ||
                frames == null || frames.Length == 0 ||
                sequence.camera_size_px?.Length != 2 || sequence.planeta.screen_origin_px?.Length != 2 ||
                sequence.planeta.display_size_px?.Length != 2 || sequence.fade.color_rgb?.Length != 3 ||
                sequence.timeline.frame_duration_ms <= 0 || sequence.fade.alpha_by_frame?.Length != frames.Length)
            {
                Debug.LogWarning($"A vinheta de viagem não tem uma sequência válida para {planetId}.");
                yield break;
            }

            Vector2 size = PixelPair(sequence.camera_size_px);
            int[] fadeRgb = sequence.fade.color_rgb;
            var fadeColor = new Color32((byte)fadeRgb[0], (byte)fadeRgb[1], (byte)fadeRgb[2], 255);
            GetComponent<CanvasScaler>().referenceResolution = size;
            matte.color = fadeColor;

            var shot = new GameObject("Travel Frame", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            shot.SetParent(transform, false);
            shot.SetSiblingIndex(1);
            shot.anchorMin = shot.anchorMax = shot.pivot = Vector2.one * .5f;
            shot.sizeDelta = size;

            RawImage stars = AddLayer<RawImage>(shot, "Space");
            Stretch(stars.rectTransform);
            stars.texture = backdrop;

            RawImage planet = AddLayer<RawImage>(shot, "Destination Planet");
            planet.texture = planetAtlas;
            planet.uvRect = AtlasRegion(planetAtlas, cell.x, cell.y, cell.width, cell.height);
            Vector2 planetOrigin = PixelPair(sequence.planeta.screen_origin_px);
            Vector2 planetSize = PixelPair(sequence.planeta.display_size_px);
            Place(planet.rectTransform, planetOrigin, planetSize);

            RawImage corruption = AddLayer<RawImage>(shot, "Planet Corruption");
            corruption.texture = corruptionAtlas;
            corruption.uvRect = planet.uvRect;
            Place(corruption.rectTransform, planetOrigin, planetSize);

            RawImage flight = AddLayer<RawImage>(shot, "Couracada Flight");
            flight.texture = flightAtlas;
            Image fade = AddLayer<Image>(shot, "Fade");
            Stretch(fade.rectTransform);

            double secondsPerFrame = sequence.timeline.frame_duration_ms / 1000d;
            double duration = frames.Length * secondsPerFrame;
            double elapsed = 0d;
            int displayed = -1;

            while (elapsed < duration)
            {
                int index = Math.Min(frames.Length - 1, (int)(elapsed / secondsPerFrame));
                if (index != displayed) DrawFrame(index);
                yield return null;
                // A long engine frame must not skip the opening fade or any of the ship's poses.
                elapsed += Math.Min(Time.unscaledDeltaTime, secondsPerFrame);
            }

            void DrawFrame(int index)
            {
                if (displayed < FlightSoundFrame && index >= FlightSoundFrame) CampaignAudio.PlayFlight();
                FlightFrame frame = frames[index];
                int[] rect = frame.rect_px;
                flight.uvRect = AtlasRegion(flightAtlas, rect[0], rect[1], rect[2], rect[3]);
                Place(flight.rectTransform, PixelPair(frame.screen_origin_px), new Vector2(rect[2], rect[3]));
                fadeColor.a = (byte)sequence.fade.alpha_by_frame[index];
                fade.color = fadeColor;
                displayed = index;
            }
        }

        private static int nextTip;

        private static string FlightTip()
        {
            var profile = CampaignBaseController.Active?.Profile;
            if (profile == null || !profile.IntroVictoryClaimed)
                return "Leve as almas até o círculo azul para curar a Fornalha Cósmica e expandir a luz.";

            // Cycle between flights, keeping the same line throughout a load.
            int index = nextTip++ % (profile.HasFlash ? 4 : 3);
            return index switch
            {
                0 => "A cada 10 almas entregues, a Fornalha Cósmica recupera um coração.",
                1 => "Explore a penumbra para encontrar depósitos de recursos.",
                2 => "A barra no topo mostra até onde a luz vai crescer com as almas que você carrega.",
                _ => "Use o Flash para atordoar os invasores. Eles recebem o dobro de dano enquanto estão atordoados."
            };
        }

        private static CampaignMissionVignette CreateOverlay(TMP_FontAsset font, string tip)
        {
            var overlay = new GameObject("Mission Travel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(CampaignMissionVignette));
            overlay.AddComponent<CanvasGroup>().alpha = 0f;
            var transition = overlay.GetComponent<CampaignMissionVignette>();
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            canvas.pixelPerfect = true;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1280f, 720f);

            Image matte = AddLayer<Image>(overlay.transform, "Matte");
            Stretch(matte.rectTransform);
            matte.color = Color.black;
            transition.matte = matte;
            matte.raycastTarget = true;

            var label = AddLayer<TextMeshProUGUI>(overlay.transform, "Loading Label");
            if (font != null) label.font = font;
            label.text = LoadingText + LoadingDots;
            label.fontSize = 30f;
            label.fontStyle = FontStyles.Bold;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.MidlineRight;

            RectTransform rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.right;
            rect.anchoredPosition = new Vector2(-32f, 24f);
            rect.sizeDelta = new Vector2(194f, 48f);
            UIChrome.Type(label,28,true);
            label.alignment = TextAlignmentOptions.Center;
            UIChrome.Shadow(label);
            var hourglass = UIChrome.Layer(label.transform,"Aguarde",Color.white);
            UIChrome.Place(hourglass.rectTransform,new Vector2(0,.5f),-12,0,16,26);
            UIChrome.Icon(hourglass,UIChrome.T.hourglassBusy,UIChrome.T.gold);
            if (!string.IsNullOrEmpty(tip))
            {
                var hint = AddLayer<TextMeshProUGUI>(overlay.transform, "Dica de viagem");
                hint.text = "Dica: " + tip;
                UIChrome.Place(hint.rectTransform, Vector2.zero, 488, 48, 900, 62);
                UIChrome.Type(hint, 23, false, UIChrome.T.secondary);
                hint.alignment = TextAlignmentOptions.MidlineLeft;
                UIChrome.Shadow(hint);
            }
            label.StartCoroutine(AnimateLoadingDots(label));
            return transition;
        }

        private static IEnumerator AnimateLoadingDots(TMP_Text label)
        {
            var interval = new WaitForSecondsRealtime(0.3f);
            int dots = 0;
            while (true)
            {
                label.maxVisibleCharacters = LoadingText.Length + dots;
                yield return interval;
                dots = (dots + 1) % (LoadingDots.Length + 1);
            }
        }

        internal static Sprite MapCorruption(string planetId, int stage)
        {
            if (stage >= 4) return null;
            var texture = Resources.Load<Texture2D>(ResourceFolder + "corrupcao-atlas");
            var catalog = Resources.Load<TextAsset>(ResourceFolder + "planetas-estaticos");
            if (!texture || !catalog) return null;
            var cells = JsonUtility.FromJson<PlanetAtlas>(catalog.text).entries;
            string lighting = LightingFor(stage);
            var cell = Array.Find(cells, c => c.planet_id == planetId && c.lighting_id == lighting);
            if (cell.width <= 0 || cell.height <= 0) return null;
            return Sprite.Create(texture, new Rect(cell.x, texture.height - cell.y - cell.height,
                cell.width, cell.height), Vector2.one * .5f, 16f, 0, SpriteMeshType.FullRect);
        }

        private static string LightingFor(int stage) => stage switch
        {
            <= 0 => "escuro",
            <= 2 => "luz-25",
            3 => "luz-75",
            _ => "iluminado"
        };

        private static T AddLayer<T>(Transform parent, string name) where T : Graphic
        {
            var layer = new GameObject(name, typeof(RectTransform), typeof(T)).GetComponent<T>();
            layer.transform.SetParent(parent, false);
            layer.raycastTarget = false;
            return layer;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Place(RectTransform rect, Vector2 topLeft, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(topLeft.x, -topLeft.y);
            rect.sizeDelta = size;
        }

        private static Vector2 PixelPair(int[] values) => new(values[0], values[1]);

        private static Rect AtlasRegion(Texture2D atlas, int x, int y, int width, int height) => new(
            (float)x / atlas.width, (float)(atlas.height - y - height) / atlas.height,
            (float)width / atlas.width, (float)height / atlas.height);

        [Serializable] private sealed class Sequence
        {
            public int[] camera_size_px;
            public PlanetPlacement planeta;
            public Flight voo;
            public Timeline timeline;
            public Fade fade;
        }

        [Serializable] private struct PlanetPlacement
        {
            public int[] screen_origin_px;
            public int[] display_size_px;
        }

        [Serializable] private struct Flight
        {
            public FlightFrame[] frames;
        }

        [Serializable] private struct FlightFrame
        {
            public int[] rect_px;
            public int[] screen_origin_px;
        }

        [Serializable] private struct Timeline
        {
            public int frame_duration_ms;
        }

        [Serializable] private struct Fade
        {
            public int[] color_rgb;
            public int[] alpha_by_frame;
        }

        [Serializable] private sealed class PlanetAtlas
        {
            public PlanetCell[] entries;
        }

        [Serializable] private struct PlanetCell
        {
            public string planet_id;
            public string lighting_id;
            public int x;
            public int y;
            public int width;
            public int height;
        }
    }
}
