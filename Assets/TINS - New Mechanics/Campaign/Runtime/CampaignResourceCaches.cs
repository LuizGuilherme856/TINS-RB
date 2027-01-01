using System.Collections.Generic;
using GraveyardShift.Gameplay;
using TMPro;
using UnityEngine;

namespace TINS.Campaign
{
    internal sealed class CampaignResourceCaches
    {
        private const float PixelsPerUnit = 16f;
        private const float ResultDuration = 1.25f;
        private readonly List<SpriteRenderer> remaining = new();
        private readonly Dictionary<SpriteRenderer, SpriteRenderer> beacons = new();
        private readonly List<SpriteRenderer> allCaches = new();
        private readonly Vector2 center;
        private readonly Sprite depletedSprite;
        private readonly int resourcePerCache;
        private readonly float interactionRadius;
        private readonly float timingDuration;
        private readonly TextMeshProUGUI prompt;
        private readonly RectTransform hud;
        private readonly Camera camera;
        private readonly MaterialPropertyBlock outline = new();
        private static readonly int OutlineColor = Shader.PropertyToID("_InnerOutlineColor");
        private static readonly int OutlineFade = Shader.PropertyToID("_InnerOutlineFade");
        private readonly string resourceId;
        private readonly SkillCheckBar skillCheck;
        private readonly CacheRewardPopup reward = new();
        private SpriteRenderer nearbyCache;
        private SpriteRenderer activeCache;
        private int startedFrame, stage, stageCount;
        private readonly Dictionary<SpriteRenderer,int> difficulty = new();
        private float hideResultAt;

        public int Collected { get; private set; }
        internal int Perfect { get; private set; }
        internal int Opened { get; private set; }
        internal int Count => allCaches.Count;
        public bool Busy => activeCache != null || hideResultAt > 0f;

        public CampaignResourceCaches(Transform parent, Vector2 center, CampaignPlanet planet, Sprite depletedSprite,
            float interactionRadius, float timingDuration, SkillCheckBar timing, Material highlightMaterial, TMP_Text hudLabel, Transform sceneCaches, CampaignCityRoutes routes = null)
        {
            this.center = center;
            this.depletedSprite = depletedSprite;
            resourcePerCache = Mathf.Max(1, planet.resourcePerCache);
            this.interactionRadius = Mathf.Max(.01f, interactionRadius);
            this.timingDuration = Mathf.Max(.1f, timingDuration);

            resourceId = planet.rewardResourceId;
            camera = Camera.main;
            hud = (RectTransform)hudLabel.canvas.rootCanvas.transform;
            var promptObject = new GameObject("Abrir depósito", typeof(RectTransform), typeof(TextMeshProUGUI));
            promptObject.transform.SetParent(hud, false);
            prompt = promptObject.GetComponent<TextMeshProUGUI>();
            prompt.font = CampaignText.Face(TinsTextStyle.Original(hudLabel));
            TinsTextStyle.Bind(prompt, TextRole.Action);
            prompt.fontSize = 21f;
            prompt.raycastTarget = false;
            prompt.alignment = TextAlignmentOptions.Center;
            prompt.color = Color.white;
            prompt.rectTransform.sizeDelta = new Vector2(280f, 38f);
            CampaignPrompt.Cache(prompt);
            prompt.gameObject.SetActive(false);

            skillCheck = timing;
            skillCheck.PrepareManualReward(hudLabel.font);
            skillCheck.ResultResolved += ResolveTiming;
            if (sceneCaches != null)
            {
                foreach (Transform item in sceneCaches)
                {
                    if (!item.gameObject.activeSelf || !item.TryGetComponent(out SpriteRenderer cache)) continue;
                    if (remaining.Count < planet.resourceCacheCount) Register(cache);
                    else item.gameObject.SetActive(false);
                }
                return;
            }

            var group = new GameObject("Depósitos");
            group.transform.SetParent(parent);
            float startAngle = Random.Range(0f, 2f * Mathf.PI);
            float sector = 2f * Mathf.PI / planet.resourceCacheCount;

            for (int i = 0; i < planet.resourceCacheCount; i++)
            {
                // Each cache lies inside the penumbra at a different stage of light growth.
                float progress = .55f * i / Mathf.Max(1, planet.resourceCacheCount - 1);
                float lightRadius = Mathf.Lerp(planet.initialLightRadius, planet.missionTargetRadius, progress);
                float outerRadius = lightRadius + planet.PenumbraWidthAt(lightRadius);
                float innerRadius = lightRadius;
                if (i > 0 && outerRadius > planet.initialPenumbraRadius + .16f)
                    innerRadius = Mathf.Max(innerRadius, planet.initialPenumbraRadius + .08f);
                float radius = Mathf.Lerp(innerRadius, outerRadius, .5f);
                float angle = startAngle + sector * (i + Random.Range(-.15f, .15f));
                Vector2 position = center + radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

                if (routes != null && routes.Bounded)
                {
                    // Keep the reward in the intended band, rotating away from cliffs and scenery.
                    for (int step = 1; step < 72 && !routes.CanSpawn(position); step++)
                    {
                        float offset = (step % 2 == 0 ? -step / 2 : (step + 1) / 2) * 5f * Mathf.Deg2Rad;
                        position = center + radius * new Vector2(Mathf.Cos(angle + offset), Mathf.Sin(angle + offset));
                    }
                }

                var cache = new GameObject($"Depósito {i + 1}");
                cache.transform.SetParent(group.transform);
                cache.transform.position = new Vector3(
                    Mathf.Round(position.x * PixelsPerUnit) / PixelsPerUnit,
                    Mathf.Round(position.y * PixelsPerUnit) / PixelsPerUnit,
                    0f);
                var renderer = cache.AddComponent<SpriteRenderer>();
                renderer.sprite = planet.resourceCacheSprite;
                Register(renderer);
            }

            void Register(SpriteRenderer cache)
            {
                SortOnGround(cache);
                if (highlightMaterial) cache.sharedMaterial = highlightMaterial;
                if (planet.id == "nivora")
                {
                    // Kepler's decorative ice is painted into the map. Mark only working deposits.
                    var beacon = new GameObject("Depósito · Kepler").AddComponent<SpriteRenderer>();
                    beacon.transform.SetParent(cache.transform, false);
                    beacon.transform.position = new Vector3(cache.bounds.center.x, cache.bounds.max.y + .45f, 0);
                    beacon.sprite = UIChrome.T.arrowFrames[0];
                    beacon.transform.rotation = Quaternion.Euler(0, 0, -90);
                    beacon.transform.localScale = Vector3.one * (.62f / Mathf.Max(.01f, beacon.bounds.size.y));
                    beacon.sortingLayerName = "AbovePlayer";
                    beacon.sortingOrder = 5;
                    beacon.color = new Color(1, .78f, .24f);
                    beacon.enabled = false;
                    beacons.Add(cache, beacon);
                }
                remaining.Add(cache);
                allCaches.Add(cache);
                Highlight(cache, false);
            }
        }

        public static SkillCheckBar PrepareTiming(Transform parent)
        {
            var timingObject = new GameObject("Precisão do depósito");
            timingObject.SetActive(false);
            timingObject.transform.SetParent(parent, false);
            var timing = timingObject.AddComponent<SkillCheckBar>();
            timing.ConfigureManualPrompt(CampaignControls.Timing);
            timingObject.SetActive(true);
            return timing;
        }

        private static void SortOnGround(SpriteRenderer cache)
        {
            cache.sortingLayerName = "Player";
            cache.sortingOrder = SpriteLayerByYValue.OrderAt(cache.bounds.min.y);
        }

        private void Highlight(SpriteRenderer cache, bool inReach)
        {
            if (cache == null) return;
            cache.GetPropertyBlock(outline);
            // A quiet rim identifies unopened deposits even before entering interaction range.
            outline.SetColor(OutlineColor, inReach ? new Color(.48f, 1.2f, 1.35f) : new Color(.35f, .84f, 1f));
            outline.SetFloat(OutlineFade, !remaining.Contains(cache) ? 0f : inReach ? 1f : .52f);
            cache.SetPropertyBlock(outline);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
        internal Vector2? VisibleCache(Vector2 here)
        {
            if (nearbyCache) return nearbyCache.transform.position;
            float best=16;
            Vector2? marked=null;
            foreach(var item in beacons)
            {
                if (!item.Value || !item.Value.enabled || !item.Key || !remaining.Contains(item.Key)) continue;
                Vector2 p=item.Key.transform.position;
                if((p-here).sqrMagnitude>=best)continue;
                best=(p-here).sqrMagnitude;
                marked=p;
            }
            return marked;
        }
#endif
        private bool guestTiming;
        public void Update(Vector2 playerPosition, float breuRadius, bool suppressPrompt, Vector2? guest = null)
        {
            foreach (var pair in beacons)
            {
                if (!pair.Key || !pair.Value) continue;
                Vector2 p = pair.Key.transform.position;
                pair.Value.enabled = remaining.Contains(pair.Key) && (p - center).sqrMagnitude < breuRadius * breuRadius &&
                    ((p - playerPosition).sqrMagnitude < 49 || guest.HasValue && (guest.Value - p).sqrMagnitude < 49);
            }
            var previous = nearbyCache;
            nearbyCache = null;
            float reachableRadiusSquared = breuRadius * breuRadius;
            if (activeCache != null)
            {
                if ((guestTiming && !guest.HasValue) ||
                    !InRange(activeCache, guestTiming ? guest.Value : playerPosition, reachableRadiusSquared))
                    Cancel();
                else if (skillCheck.CurrentMarkerPosition >= 1f || (Time.frameCount > startedFrame && !guestTiming && ConfirmWithSpace))
                    skillCheck.ResolveSkillCheck();
                return;
            }

            if (hideResultAt > 0f)
            {
                if (MissionTime.Seconds < hideResultAt) return;
                skillCheck.HideUntilStarted();
                hideResultAt = 0f;
            }

            // Show the lesson before the player reaches the smaller interaction circle.
            float hintRadius = interactionRadius * 3f;
            float hintDistance = hintRadius * hintRadius;
            SpriteRenderer hintTarget = null;
            foreach (SpriteRenderer cache in remaining)
            {
                if (suppressPrompt) break;
                Vector2 position = cache.transform.position;
                if ((position - center).sqrMagnitude >= reachableRadiusSquared) continue;
                float distance = (position - playerPosition).sqrMagnitude;
                if (guest.HasValue) distance = Mathf.Min(distance, (position - guest.Value).sqrMagnitude);
                if (distance > hintDistance) continue;
                hintDistance = distance;
                hintTarget = cache;
            }
            if (hintDistance <= interactionRadius * interactionRadius) nearbyCache = hintTarget;
            if (previous != nearbyCache)
            {
                Highlight(previous, false);
                Highlight(nearbyCache, true);
            }
            if (hintTarget && Time.timeScale > 0f && !CampaignJourneyPopup.IsOpen)
                CampaignJourneyPopup.Show(CampaignMissionRuntime.Active.Profile, "cache-timing", target: hintTarget.transform);
            prompt.gameObject.SetActive(nearbyCache != null);
            if (nearbyCache != null && camera != null)
            {
                // Keep the interaction below both sprites, clear of the flash charges above the player.
                var bounds = nearbyCache.bounds;
                Vector3 anchor = bounds.center;
                anchor.y = Mathf.Min(bounds.min.y, playerPosition.y - 1f);
                Vector3 screen = camera.WorldToScreenPoint(anchor);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(hud, screen, null, out var point))
                {
                    Vector2 half = prompt.rectTransform.rect.size * .5f;
                    prompt.rectTransform.localPosition = new Vector3(
                        Mathf.Clamp(point.x, hud.rect.xMin + half.x, hud.rect.xMax - half.x),
                        Mathf.Clamp(point.y - half.y - 10f, hud.rect.yMin + half.y, hud.rect.yMax - half.y));
                }
            }
        }

        public void Interact(Vector2 playerPosition, float breuRadius, bool guest = false)
        {
            float reachableRadiusSquared = breuRadius * breuRadius;
            if (activeCache != null)
            {
                if (guest != guestTiming || Time.frameCount <= startedFrame) return;
                if (InRange(activeCache, playerPosition, reachableRadiusSquared))
                    skillCheck.ResolveSkillCheck();
                else
                    Cancel();
                return;
            }
            if (nearbyCache == null || !InRange(nearbyCache, playerPosition, reachableRadiusSquared)) return;

            guestTiming = guest;
            activeCache = nearbyCache;
            if (!difficulty.TryGetValue(activeCache, out stageCount))
                difficulty[activeCache] = stageCount = Opened == 0 ? 1 : Random.Range(1, 4);
            stage = 1;
            startedFrame = Time.frameCount;
            nearbyCache = null;
            prompt.gameObject.SetActive(false);
            CampaignAudio.Play(CampaignSound.Timing, .12f, .02f, pitch: 1.12f);
            BeginStage();
        }

        private void BeginStage()
        {
            startedFrame = Time.frameCount;
            skillCheck.BeginSkillCheckAt(Random.Range(.35f, .82f), timingDuration);
            if (stageCount > 1) skillCheck.ShowCacheStep(stage, stageCount);
        }

        internal static bool ConfirmWithSpace => Time.timeScale > 0f && !CampaignJourneyPopup.IsOpen &&
            UnityEngine.InputSystem.Keyboard.current?.spaceKey.wasPressedThisFrame == true &&
            !CampaignControls.RemappedTo("<Keyboard>/space");

        public void Finish(bool success)
        {
            Cancel();
            skillCheck.ResultResolved -= ResolveTiming;
            if (!success) return;
            // Depleted heaps are no longer in remaining, but should leave with the rest.
            foreach (var cache in allCaches)
                if (cache) cache.gameObject.SetActive(false);
            remaining.Clear();
        }

        private void Cancel()
        {
            if (activeCache) CampaignAudio.Stop(CampaignSound.Timing);
            Highlight(nearbyCache, false);
            Highlight(activeCache, false);
            activeCache = null;
            nearbyCache = null;
            hideResultAt = 0f;
            prompt.gameObject.SetActive(false);
            skillCheck.HideUntilStarted();
        }

        private bool InRange(SpriteRenderer cache, Vector2 playerPosition, float reachableRadiusSquared)
        {
            Vector2 position = cache.transform.position;
            return (position - center).sqrMagnitude < reachableRadiusSquared &&
                (position - playerPosition).sqrMagnitude <= interactionRadius * interactionRadius;
        }

#if TINS_AUTOMATED
        internal void VerifyLoot()
        {
            if(remaining.Count==0 || Opened>=2)return;
            activeCache=remaining[0];stage=stageCount=1;
            ResolveTiming(new SkillCheckBar.SkillCheckResult{hitTarget=true,accuracy=1});
        }
#endif
        private void ResolveTiming(SkillCheckBar.SkillCheckResult result)
        {
            if (!activeCache) return; // The rescue can also own the shared timing bar.
            CampaignAudio.Stop(CampaignSound.Timing);
            if (result.hitTarget && result.accuracy>=.9f) Perfect++;
            if (result.hitTarget && stage < stageCount)
            {
                ++stage;
                CampaignAudio.Play(CampaignSound.Timing, .14f, .02f, pitch: 1.24f);
                BeginStage();
                return;
            }
            if (result.hitTarget && remaining.Remove(activeCache))
            {
                if (beacons.TryGetValue(activeCache, out var beacon)) beacon.enabled = false;
                Opened++;
                Collected += resourcePerCache;
                if (reward.TryShow(hud, resourceId, resourcePerCache))
                    skillCheck.HideUntilStarted();
                else
                    skillCheck.ShowManualResult($"{CampaignCatalog.ResourceIcon(resourceId)}+{resourcePerCache}", resourcePerCache);
                activeCache.sprite = depletedSprite;
                Object.FindFirstObjectByType<ControlCameraShake>()?.TriggerCameraShake(90f, .16f);
                TowerAudioFeedbacks.Instance?.PlayResourceCachePickup();
            }
            Highlight(activeCache, false);
            activeCache = null;
            hideResultAt = MissionTime.Seconds + ResultDuration;
        }
    }
}
