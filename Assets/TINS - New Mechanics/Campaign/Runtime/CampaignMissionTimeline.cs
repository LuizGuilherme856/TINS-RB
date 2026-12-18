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
        private bool previousFinalWave;
        private bool previousCountdown;
        private string bossFormat;
        private string waveFormat;

        public void Bind(CampaignMissionRuntime runtime, CampaignPlanet planet, EnemySpawnManager spawns)
        {
            mission = runtime;
            spawner = spawns;
            startRadius = planet.initialLightRadius;
            goalRadius = planet.missionTargetRadius;
            displayedProgress = ProgressAt(mission.EnemyPressureRadius);
            var theme = UIChrome.T;
            var frame = fill.transform.parent.parent.GetComponent<Image>();
            if (frame) UIChrome.Slice(frame,theme.track,theme.muted);
            UIChrome.SolidFill(fill, theme.light);
            UIChrome.Type(status,20,true,theme.gold);
            status.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,28f);
            status.rectTransform.anchoredPosition += Vector2.down*8f;
            UIChrome.Shadow(status);
            // The diamond separates delivered souls from the projected end of the same solid fill.
            preview = CreateSpan("Carried Souls Preview", theme.light);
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
                        marker.enabled = false;
                        var em = UIChrome.Layer(marker.transform,"Elite",theme.danger);
                        UIChrome.Place(em.rectTransform,UIChrome.Center,0,0,10,10);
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

            string format = string.Empty;
            int value = 0;
            if (mission.Boarding)
                format = CampaignText.Pick("EMBARCANDO", "BOARDING");
            else if (mission.AwaitingExtraction)
            {
                Vector2 offset = mission.OffsetToExtraction;
                if (Mathf.Abs(offset.x) > Mathf.Abs(offset.y))
                    format = offset.x > 0f ? CampaignText.Pick("EXTRAÇÃO A LESTE  ·  {0} m", "EXTRACTION EAST  ·  {0} m") : CampaignText.Pick("EXTRAÇÃO A OESTE  ·  {0} m", "EXTRACTION WEST  ·  {0} m");
                else
                    format = offset.y > 0f ? CampaignText.Pick("EXTRAÇÃO AO NORTE  ·  {0} m", "EXTRACTION NORTH  ·  {0} m") : CampaignText.Pick("EXTRAÇÃO AO SUL  ·  {0} m", "EXTRACTION SOUTH  ·  {0} m");
                value = Mathf.CeilToInt(offset.magnitude);
            }
            else if (spawner != null && !string.IsNullOrEmpty(spawner.ActiveBossName))
            {
                string bossName = CampaignText.EnemyName(spawner.ActiveBossName);
                if (previousBossName != bossName)
                {
                    previousBossName = bossName;
                    bossFormat = (CampaignText.English ? $"BOSS  ·  {bossName.ToUpperInvariant()}" : $"CHEFE  ·  {bossName.ToUpperInvariant()}");
                }
                format = bossFormat;
            }
            else if (spawner != null && spawner.WaveDirection != Vector2Int.zero)
            {
                Vector2Int direction = spawner.WaveDirection;
                value = Mathf.CeilToInt(spawner.WaveWarningRemaining - 0.001f);
                bool finalWave = spawner.IsBossWaveAnnounced;
                bool countdown = value > 0;
                if (previousDirection != direction || previousFinalWave != finalWave || previousCountdown != countdown)
                {
                    previousDirection = direction;
                    previousFinalWave = finalWave;
                    previousCountdown = countdown;
                    string side = spawner.IsSurroundWaveAnnounced ? CampaignText.Pick("CERCO", "SURROUNDED") : direction.y > 0 ? CampaignText.Pick("NORTE", "NORTH") : direction.y < 0 ? CampaignText.Pick("SUL", "SOUTH") : direction.x > 0 ? CampaignText.Pick("LESTE", "EAST") : CampaignText.Pick("OESTE", "WEST");
                    string wave = finalWave ? CampaignText.Pick("ONDA FINAL", "FINAL WAVE") : CampaignText.Pick("ONDA", "WAVE");
                    waveFormat = countdown ? $"{wave}  ·  {side}  {{0}} s" : $"{wave}  ·  {side}";
                }
                format = waveFormat;
            }
            if (value != previousValue || format != previousFormat)
            {
                previousFormat = format;
                previousValue = value;
                status.SetText(format, value);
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
