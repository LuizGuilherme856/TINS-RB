using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TINS.Campaign
{
    internal sealed class CampaignExpeditionResult
    {
        internal string objectives, singleObjective, network;
        internal int extra, bonusSouls, bonusMaterials;
        internal readonly string planetId, planet, materialId, rescuedCoat;
        internal readonly int souls, resources, collectedSouls, cacheMaterials, completed, goal, kills;

        internal CampaignExpeditionResult(CampaignPlanet planet, int souls, int resources, string materialId, int collectedSouls, int cacheMaterials, int completed, int goal, int kills, string rescuedCoat = null)
        {
            planetId = planet.id;
            this.planet = planet.displayName;
            this.souls = souls;
            this.resources = resources;
            this.materialId = materialId;
            this.collectedSouls = collectedSouls;
            this.cacheMaterials = cacheMaterials;
            this.completed = completed;
            this.goal = goal;
            this.kills = kills;
            this.rescuedCoat = rescuedCoat;
        }
    }

    public sealed class CampaignExpeditionResultScreen : MonoBehaviour
    {
        private Image globe;
        private CampaignPlanetRotation rotation;
        private static readonly Color32 Gold = new(255, 208, 100, 255);
        private bool fastForward;
        private bool tallyComplete;

        internal static void Show(CampaignExpeditionResult result, TMP_Text style, Action onClose)
        {
            var root = new GameObject("Resultado da expedição", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.GetComponent<Image>().color = new Color32(7, 6, 17, 255);
            var screen = root.AddComponent<CampaignExpeditionResultScreen>();
            screen.Build(result, onClose);
            CampaignAudio.Request(CampaignCue.Popup);
        }

        private void Build(CampaignExpeditionResult result, Action onClose)
        {
            bool hasMaterial = result.resources > 0;
            bool hasCat = !string.IsNullOrEmpty(result.rescuedCoat);
            var frame = new GameObject("Resumo", typeof(RectTransform), typeof(CampaignTelemetryFrame))
                .GetComponent<CampaignTelemetryFrame>();
            var panel = frame.rectTransform;
            panel.SetParent(transform, false);
            UIChrome.Place(panel, UIChrome.Center, 0, 0, 1600, 1188);
            panel.localScale = Vector3.one * .66f;
            frame.Bind(result);
            Label(panel, CampaignText.Get("mission.runtime.mission.complete"), -295, 514, 800, 90, 76,
                TextAlignmentOptions.Left, title: true);
            Label(panel, CampaignText.Format(result.kills == 1 ? "expedition.telemetry.kill" : "expedition.telemetry.kills", result.kills), 519, 514, 380, 76, 48,
                TextAlignmentOptions.Right, detail: true, role: TextRole.Reward).color = CampaignTelemetryFrame.Mint;

            rotation = new CampaignPlanetRotation(result.planetId, CampaignPlanetRotation.StageFor(result.completed, result.goal));
            globe = UIChrome.Layer(panel, result.planet, Color.white);
            UIChrome.Place(globe.rectTransform, UIChrome.Center, -490, 184, 380, 380);
            globe.sprite = rotation.Frame(0);
            globe.enabled = globe.sprite != null;
            Label(panel, result.planet, -490, -117, 485, 68, 57, role: TextRole.Title).color = Gold;
            Label(panel, CampaignText.Format("planet.navigation.purification", result.completed, result.goal),
                -490, -198, 460, 48, 38);

            var souls = Reward(panel, hasMaterial ? 244 : 44, "almas", result.souls,
                "collection", result.collectedSouls, result.extra > 0 ? "victory" : "bonus", result.bonusSouls);
            var materials = hasMaterial ? Reward(panel, -136, result.materialId, result.resources,
                "caches", result.cacheMaterials, "victory", result.bonusMaterials) : null;
            TMP_Text bonus = null;
            if (!string.IsNullOrEmpty(result.objectives))
            {
                float y = hasMaterial ? 244 : 44;
                string summary = result.extra > 0
                    ? CampaignText.Get("expedition.telemetry.bonus") + $"   +{result.bonusSouls:N0}   (+{result.extra}%)"
                    : CampaignText.Get("expedition.telemetry.bonus") + "   +0";
                bonus = Label(panel, summary, 393, y - 102, 652, 45, 31, TextAlignmentOptions.Left, detail: true);
                bonus.color = result.extra > 0 ? Gold : UIChrome.T.muted;
                if (!string.IsNullOrEmpty(result.singleObjective) && result.extra > 0)
                    bonus.text = result.singleObjective + $"   +{result.bonusSouls:N0}   (+{result.extra}%)";
                else
                {
                    var goals = Label(panel, result.objectives, 271, hasMaterial ? -306 : -172, 893, 99, 25, detail: true);
                    goals.color = Color.white;
                }
                if (result.bonusMaterials > 0)
                    Label(panel, CampaignText.Get("expedition.telemetry.bonus") + $"   +{result.bonusMaterials:N0}   (+{result.extra}%)",
                        393, -233, 652, 41, 28, TextAlignmentOptions.Left, detail: true).color = Gold;
            }
            if (!string.IsNullOrEmpty(result.network))
                Label(panel, result.network, -290, -482, 820, 66, 31, TextAlignmentOptions.Center, detail: true).color = Gold;
            if (hasCat)
            {
                var rescued = CatPortraits.ForCoat(result.rescuedCoat);
                if (rescued)
                {
                    var badge = UIChrome.Medallion(panel, -557, -476, 148);
                    var portrait = UIChrome.Layer(badge, "Resgate", Color.white);
                    portrait.sprite = rescued;
                    portrait.preserveAspect = true;
                    UIChrome.Place(portrait.rectTransform, UIChrome.Center, 0, -1, 98, 98);
                }
                var heart = UIChrome.Layer(panel, "Coração", Color.white);
                heart.sprite = UIChrome.T.heart;
                heart.preserveAspect = true;
                UIChrome.Place(heart.rectTransform, UIChrome.Center, -448, -476, 41, 41);
                Label(panel, CampaignText.Get("expedition.cat"), -139, -475, 535, 70, 49, TextAlignmentOptions.Left, role: TextRole.Action).color = Gold;
            }

            var face = UIChrome.Layer(panel, "Continuar", Color.white);
            face.raycastTarget = true;
            UIChrome.Place(face.rectTransform, UIChrome.Center, hasCat ? 440 : 0, -476, 480, 96);
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var caption = Label(face.rectTransform, CampaignText.Get("expedition.result.screen.show.total"),
                0, 2, 434, 78, 51);
            button.onClick.AddListener(() =>
            {
                if (!tallyComplete) { fastForward = true; return; }
                button.interactable = false;
                CampaignAudio.Request(CampaignCue.Back);
                Destroy(gameObject);
                onClose();
            });
            CampaignButtonFeedback.Attach(button);
            UIChrome.Action(button, true);
            Style(caption, UIChrome.T.heading, 51, Color.white);
            TinsTextStyle.Bind(caption, TextRole.Action);
            EventSystem.current?.SetSelectedGameObject(button.gameObject);
            StartCoroutine(Present());

            IEnumerator Present()
            {
                var group = panel.TryGetComponent<CanvasGroup>(out var existing) ? existing : panel.gameObject.AddComponent<CanvasGroup>();
                for (float t = 0; t < .30f && !fastForward; t += Time.unscaledDeltaTime)
                {
                    float ease = Mathf.SmoothStep(0, 1, t / .30f);
                    group.alpha = ease;
                    panel.anchoredPosition = Vector2.down * Mathf.Lerp(18,0,ease);
                    yield return null;
                }
                group.alpha = 1f;
                panel.anchoredPosition = Vector2.zero;
                if (bonus)
                {
                    for (float t = 0; t < .24f && !fastForward; t += Time.unscaledDeltaTime)
                    {
                        bonus.alpha = Mathf.Clamp01(t * 8f);
                        bonus.transform.localScale = Vector3.one * (1 + .04f * Mathf.Sin(t / .24f * Mathf.PI));
                        yield return null;
                    }
                    bonus.alpha = 1;
                    bonus.transform.localScale = Vector3.one;
                }
                yield return CountRow("almas", result.souls, souls);
                if (hasMaterial)
                    yield return CountRow(result.materialId, result.resources, materials);
                tallyComplete = true;
                caption.text = CampaignText.Get("expedition.result.screen.continue");
            }
        }

        private IEnumerator CountRow(string id, int total, TMP_Text label)
        {
            string name = ResourceName(id, total);
            float duration = Mathf.Clamp(.8f + total * .018f, 1.05f, 2.2f);
            int previous = -1;
            float nextTick = 0f;
            bool soulsRow = id == "almas";
            var tick = soulsRow ? CampaignSound.SoulsTick : CampaignSound.MaterialsTick;
            for (float elapsed = 0; elapsed < duration && !fastForward; elapsed += Time.unscaledDeltaTime)
            {
                float progress = elapsed / duration;
                int value = Mathf.FloorToInt(total * Mathf.SmoothStep(0f, 1f, progress));
                if (value != previous)
                {
                    label.text = $"+{value:N0} {name}";
                    if (value > 0 && elapsed >= nextTick)
                    {
                        CampaignAudio.Play(tick, .18f, pitch: Mathf.Lerp(.88f, 1.64f, progress * progress));
                        nextTick = elapsed + Mathf.Lerp(.16f, .034f, progress);
                    }
                    previous = value;
                }
                yield return null;
            }
            label.text = $"+{total:N0} {name}";
            CampaignAudio.Stop(tick);
            if (total > 0 && (!fastForward || soulsRow))
                CampaignAudio.Play(soulsRow ? CampaignSound.SoulsTotal : CampaignSound.MaterialsTotal, .28f);
            for (float t = 0; t < .27f && !fastForward; t += Time.unscaledDeltaTime)
            {
                label.rectTransform.localScale = Vector3.one * (1f + .045f * Mathf.Sin(t / .27f * Mathf.PI));
                yield return null;
            }
            label.rectTransform.localScale = Vector3.one;
        }

        internal static string ResourceName(string id, int amount) =>
            CampaignText.Get(id switch
            {
                "almas" when amount == 1 => "expedition.telemetry.soul",
                "cristal-frio" when amount != 1 => "expedition.telemetry.crystals",
                "fragmento-umbral" when amount != 1 => "expedition.telemetry.shards",
                "nucleo-rubro" when amount != 1 => "expedition.telemetry.cores",
                _ => "resource." + id
            });

        private TMP_Text Reward(RectTransform panel, float y, string id, int total, string source, int collected, string bonus, int objectiveBonus)
        {
            var atlas = Resources.Load<TMP_SpriteAsset>(id == "almas"
                ? "Sprite Assets/Campaign Soul UI" : "Sprite Assets/Campaign Resource Icons");
            int index = atlas != null ? atlas.GetSpriteIndexFromName(id) : -1;
            if (index >= 0)
            {
                var glyph = atlas.spriteCharacterTable[index].glyph.glyphRect;
                var texture = atlas.spriteSheet;
                var icon = new GameObject(id, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                icon.transform.SetParent(panel, false);
                icon.raycastTarget = false;
                icon.texture = texture;
                icon.uvRect = new Rect((float)glyph.x / texture.width, (float)glyph.y / texture.height,
                    (float)glyph.width / texture.width, (float)glyph.height / texture.height);
                UIChrome.Place(icon.rectTransform, UIChrome.Center, -88, y, 156, 156);
            }
            Label(panel, CampaignText.Get("expedition.telemetry." + source) + $" +{collected:N0}",
                216, y - 43, 300, 53, 34, detail: true);
            Label(panel, CampaignText.Get("expedition.telemetry." + bonus) + $" +{total - collected - objectiveBonus:N0}",
                567, y - 43, 316, 53, 34, detail: true);
            return Label(panel, "+0 " + ResourceName(id, total), 395, y + 31, 640, 93, 70, TextAlignmentOptions.Left);
        }

        private TMP_Text Label(RectTransform parent, string value, float x, float y, float width, float height,
            float size, TextAlignmentOptions alignment = TextAlignmentOptions.Center, bool title = false, bool detail = false, TextRole role = TextRole.Auto)
        {
            var label = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(parent, false);
            UIChrome.Place(label.rectTransform, UIChrome.Center, x, y, width, height);
            var theme = UIChrome.T;
            Style(label, title ? theme.display : detail ? theme.body : theme.heading, size,
                detail ? Color.white : CampaignTelemetryFrame.Mint);
            label.alignment = alignment;
            label.raycastTarget = false;
            label.text = value;
            TinsTextStyle.Bind(label, role != TextRole.Auto ? role :
                title ? TextRole.Title : detail ? TextRole.Body : TextRole.Reward);
            return label;
        }

        private static void Style(TMP_Text label, TMP_FontAsset font, float size, Color color)
        {
            label.font = CampaignText.Face(font);
            label.fontSharedMaterial = label.font.material;
            label.fontStyle = FontStyles.Normal;
            label.color = color;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = 14;
        }

        private void Update()
        {
            if (globe != null && globe.enabled)
            {
                int frame = Mathf.FloorToInt(Time.unscaledTime / CampaignPlanetRotation.SecondsPerFrame);
                globe.sprite = rotation.Frame(frame % CampaignPlanetRotation.FrameCount);
            }
        }

        private void OnDestroy() => rotation?.Release();
    }
}
