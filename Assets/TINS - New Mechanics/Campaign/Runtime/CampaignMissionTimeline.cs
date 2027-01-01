using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    public sealed class CampaignMissionTimeline : MonoBehaviour
    {
        [SerializeField] private Image fill;
        [SerializeField] private Image eliteMarker;
        [SerializeField] private Image regularMarker;
        [SerializeField] private RectTransform cursor;
        [SerializeField] private TMP_Text status;
        [SerializeField, Min(0.01f)] private float fillTweenDuration = 0.36f;

        private readonly List<Image> markers = new();
        private Image preview;
        private CampaignMissionRuntime mission;
        private EnemySpawnManager spawner;
        private float startRadius;
        private float goalRadius;
        private float displayedProgress;
        private float fillTweenStart;
        private float fillTweenElapsed;
        private string previousFormat;
        private int previousValue = -1;
        private string previousBossName;
        private Vector2Int previousDirection;
        private bool previousCountdown;
        private string bossFormat;
        private string waveFormat;
        private TMP_Text stormLabel;
        private Image stormPanel, statusPlate;
        private int stormSecond;
        private EliteWaveBanner eliteBanner;

        private void ShowEliteWave()
        {
            if (!isActiveAndEnabled || !status || mission.IsResolved) return;
            eliteBanner ??= new EliteWaveBanner();
            StartCoroutine(eliteBanner.Show(mission, status.canvas));
        }

        private void OnDestroy()
        {
            if (mission) mission.BossIntroduction.EliteVisible -= ShowEliteWave;
            eliteBanner?.Release();
        }

        private void WarnOfStorm()
        {
            int seconds = !mission.IsResolved && mission.Weather && mission.Weather.WarningActive
                ? mission.Weather.Countdown : 0;
            if (seconds == stormSecond) return;
            stormSecond = seconds;
            if (!stormPanel && seconds > 0)
            {
                stormPanel = UIChrome.Layer(status.canvas.rootCanvas.transform, "Nevasca", new Color32(16,12,35,235));
                stormPanel.raycastTarget = false;
                UIChrome.Place(stormPanel.rectTransform, new Vector2(.5f,.74f), 0, 0, 522, 58);
                stormLabel = Instantiate(status, stormPanel.transform);
                UIChrome.Place(stormLabel.rectTransform, UIChrome.Center, 0, 0, 496, 54);
                UIChrome.Type(stormLabel, 39, true, UIChrome.T.gold, TextRole.Action);
                stormLabel.alignment = TextAlignmentOptions.Center;
                stormLabel.raycastTarget = false;
            }
            if (stormPanel) stormPanel.gameObject.SetActive(seconds > 0);
            if (seconds <= 0) return;
            stormLabel.text = CampaignText.Get("mission.storm.warning") + "   " + seconds;
            if (seconds == 5 || seconds == 2)
                CampaignAudio.Play(CampaignSound.Blizzard, .22f, pitch: seconds == 5 ? 1f : 1.12f);
        }

        public void Bind(CampaignMissionRuntime runtime, CampaignPlanet planet, EnemySpawnManager spawns)
        {
            if (mission) mission.BossIntroduction.EliteVisible -= ShowEliteWave;
            mission = runtime;
            mission.BossIntroduction.EliteVisible += ShowEliteWave;
            spawner = spawns;
            startRadius = planet.initialLightRadius;
            goalRadius = planet.missionTargetRadius;
            displayedProgress = ProgressAt(mission.EnemyPressureRadius);
            var theme = UIChrome.T;
            var frame = fill.transform.parent.parent.GetComponent<Image>();
            if (frame) UIChrome.Slice(frame,theme.track,theme.muted);
            UIChrome.SolidFill(fill, theme.light);
            UIChrome.Type(status,32,true,theme.gold, TextRole.Action);
            status.fontSizeMax = 40;
            status.fontSizeMin = 20;
            status.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 748f);
            status.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 60f);
            status.textWrappingMode = TextWrappingModes.NoWrap;
            status.rectTransform.anchoredPosition += Vector2.down*26f;
            UIChrome.Shadow(status);
            if (mission.Heart)
            {
                // Keep the storm and extraction notices. The heart owns both progress bars.
                if (frame) frame.enabled = false;
                fill.enabled = false;
                cursor.gameObject.SetActive(false);
                status.text = string.Empty;
                return;
            }
            // The diamond separates delivered souls from the projected end of the same solid fill.
            preview = CreateSpan("Carried Souls Preview", new Color32(48, 30, 70, 255));
            preview.rectTransform.SetSiblingIndex(fill.rectTransform.GetSiblingIndex() + 1);

            if (spawner != null)
            {
                for (int i = 0; i < spawner.WaveMilestoneCount; i++)
                {
                    float position = ProgressAt(spawner.WaveMilestoneRadius(i));
                    Image template = spawner.IsEliteWave(i) ? eliteMarker : regularMarker;
                    Image marker = Instantiate(template, template.transform.parent, false);
                    marker.name = $"Onda {i + 1}";
                    marker.rectTransform.anchorMin = marker.rectTransform.anchorMax = new Vector2(position, .5f);
                    // Keep upcoming waves above the track instead of striping the filled area.
                    marker.rectTransform.anchoredPosition = Vector2.up * 10f;
                    marker.rectTransform.sizeDelta = new Vector2(4f, 4f);
                    marker.gameObject.SetActive(true);
                    bool elite = spawner.IsEliteWave(i);
                    UIChrome.SolidFill(marker, theme.muted);
                    if (elite)
                    {
                        var end = ProgressAt(spawner.EliteWaveEndRadius(i));
                        marker.rectTransform.anchorMax = new Vector2(end, .5f);
                        marker.rectTransform.sizeDelta = new Vector2(0, 14);
                        marker.rectTransform.anchoredPosition = Vector2.zero;
                        UIChrome.SolidFill(marker, new Color32(198, 44, 75, 155));
                        var em = UIChrome.Layer(marker.transform,"Elite",theme.danger);
                        UIChrome.Place(em.rectTransform,new Vector2(0, .5f),0,10,10,10);
                        em.sprite = theme.jewel;
                    }
                    markers.Add(marker);
                }
            }
            cursor.SetAsLastSibling();
            UIChrome.Icon(cursor.GetComponent<Image>(),theme.sliderDiamondHandle,Color.white);
            Draw();
        }

        private void LateUpdate()
        {
            if (mission != null) Draw();
        }

        private void Draw()
        {
            if (mission.Heart && !mission.IsResolved)
            {
                WarnOfStorm();
                return;
            }
            if (!mission.Heart) DrawProgress();
            DrawNotices();
        }

        private void DrawProgress()
        {
            displayedProgress = TweenProgress(ProgressAt(mission.EnemyPressureRadius));
            float progress = displayedProgress;
            float projected = ProgressAt(mission.ProjectedPurificationRadius);
            preview.enabled = projected > progress;
            if (preview.enabled)
                SetSpan(preview.rectTransform, progress, projected);
            var rect = fill.rectTransform;
            if (rect.anchorMax.x != progress)
                rect.anchorMax = new Vector2(progress, rect.anchorMax.y);
            if (cursor.anchorMin.x != progress)
            {
                cursor.anchorMin = new Vector2(progress, cursor.anchorMin.y);
                cursor.anchorMax = new Vector2(progress, cursor.anchorMax.y);
            }
        }

        private void DrawNotices()
        {
            bool incomingElite = spawner && spawner.IsEliteWaveAnnounced;
            bool incomingBoss = spawner && spawner.IsBossWaveAnnounced;
            if ((incomingElite || incomingBoss) && !mission.IsResolved)
            {
                eliteBanner ??= new EliteWaveBanner();
                eliteBanner.Warn(status.canvas, spawner.WaveDirection, spawner.IsSurroundWaveAnnounced, incomingBoss);
            }
            // Keep pointing through the gap between spawning in darkness and entering the light.
            eliteBanner?.Pulse(!mission.IsResolved && (incomingElite || incomingBoss || mission.BossIntroduction.WaitingForElite || mission.BossIntroduction.WaitingForBoss));

            string format = string.Empty;
            int value = 0;
            if (mission.Boarding)
                format = CampaignText.Get("mission.timeline.boarding");
            else if (mission.AwaitingExtraction)
            {
                Vector2 offset = mission.OffsetToExtraction;
                if (Mathf.Abs(offset.x) > Mathf.Abs(offset.y))
                    format = offset.x > 0f ? CampaignText.Get("mission.timeline.extraction.east.m") : CampaignText.Get("mission.timeline.extraction.west.m");
                else
                    format = offset.y > 0f ? CampaignText.Get("mission.timeline.extraction.north.m") : CampaignText.Get("mission.timeline.extraction.south.m");
                value = Mathf.CeilToInt(offset.magnitude);
            }
            else if (!incomingBoss && !mission.BossIntroduction.WaitingForBoss &&
                spawner != null && !string.IsNullOrEmpty(spawner.ActiveBossName) &&
                spawner.ActiveBossName != CrawlerIntroduction.EnemyId)
            {
                string bossName = mission && mission.Task?.Kind==Contract.Confrontation
                    ? PlanetFoe.Guardian(mission.Planet.id) : CampaignText.EnemyName(spawner.ActiveBossName);
                if (previousBossName != bossName)
                {
                    previousBossName = bossName;
                    bossFormat = CampaignText.Format("mission.timeline.boss", bossName.ToUpperInvariant());
                }
                format = bossFormat;
            }
            else if (!incomingElite && !incomingBoss && spawner != null && spawner.ActiveBossName != CrawlerIntroduction.EnemyId && spawner.WaveDirection != Vector2Int.zero)
            {
                Vector2Int direction = spawner.WaveDirection;
                value = Mathf.CeilToInt(spawner.WaveWarningRemaining - 0.001f);
                bool countdown = value > 0;
                if (previousDirection != direction || previousCountdown != countdown)
                {
                    previousDirection = direction;
                    previousCountdown = countdown;
                    string side = spawner.IsSurroundWaveAnnounced ? CampaignText.Get("mission.timeline.surrounded") : direction.y > 0 ? CampaignText.Get("mission.timeline.north") : direction.y < 0 ? CampaignText.Get("mission.timeline.south") : direction.x > 0 ? CampaignText.Get("mission.timeline.east") : CampaignText.Get("mission.timeline.west");
                    string wave = CampaignText.Get("mission.timeline.wave");
                    waveFormat = countdown ? $"{wave}  ·  {side}  {{0}} s" : $"{wave}  ·  {side}";
                }
                format = waveFormat;
            }
            WarnOfStorm();
            if (value != previousValue || format != previousFormat)
            {
                previousFormat = format;
                previousValue = value;
                status.fontSizeMax = spawner != null && !string.IsNullOrEmpty(spawner.ActiveBossName) ? 34 : 28;
                status.fontSize = status.fontSizeMax;
                status.SetText(format, value);
                statusPlate = UIChrome.Backplate(status, statusPlate);
            }

            if (spawner == null) return;
            for (int i = 0; i < markers.Count; i++)
            {
                bool pending = spawner.IsWaveMilestonePending(i) && !mission.IsResolved;
                GameObject marker = markers[i].gameObject;
                if (marker.activeSelf != pending)
                    marker.SetActive(pending);
            }
        }

        private float TweenProgress(float target)
        {
            float duration = Mathf.Max(0.01f, fillTweenDuration);
            if (target <= displayedProgress)
            {
                fillTweenElapsed = duration;
                return target;
            }

            if (fillTweenElapsed >= duration)
            {
                fillTweenStart = displayedProgress;
                fillTweenElapsed = 0f;
            }

            // Keep the tween moving as successive souls update the target.
            fillTweenElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(fillTweenElapsed / duration);
            return Mathf.Lerp(fillTweenStart, target, t * t * t);
        }

        private float ProgressAt(float radius) => Mathf.InverseLerp(startRadius, goalRadius, radius);

        private Image CreateSpan(string objectName, Color color)
        {
            var span = new GameObject(objectName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            RectTransform rect = span.rectTransform;
            RectTransform track = fill.rectTransform;
            rect.SetParent(track.parent, false);
            rect.anchorMin = track.anchorMin;
            rect.anchorMax = track.anchorMax;
            rect.anchoredPosition = track.anchoredPosition;
            rect.sizeDelta = track.sizeDelta;
            span.color = color;
            span.raycastTarget = false;
            return span;
        }

        private static void SetSpan(RectTransform rect, float start, float end)
        {
            if (rect.anchorMin.x != start) rect.anchorMin = new Vector2(start, rect.anchorMin.y);
            if (rect.anchorMax.x != end) rect.anchorMax = new Vector2(end, rect.anchorMax.y);
        }
    }
}
