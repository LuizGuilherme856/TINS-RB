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
        internal readonly string planet, materialId, rescuedCoat;
        internal readonly int souls, resources, collectedSouls, cacheMaterials, completed, goal, kills;

        internal CampaignExpeditionResult(string planet, int souls, int resources, string materialId, int collectedSouls, int cacheMaterials, int completed, int goal, int kills, string rescuedCoat = null)
        {
            this.planet = planet;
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
        private TMP_FontAsset font;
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
            scaler.referenceResolution = new Vector2(960f, 540f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.GetComponent<Image>().color = new Color32(13, 10, 23, 226);
            var screen = root.AddComponent<CampaignExpeditionResultScreen>();
            screen.font = style != null ? style.font : TMP_Settings.defaultFontAsset;
            screen.Build(result, onClose);
            CampaignAudio.Request(CampaignCue.Popup);
        }

        private void Build(CampaignExpeditionResult result, Action onClose)
        {
            bool hasMaterial = result.resources > 0;
            bool hasCat = !string.IsNullOrEmpty(result.rescuedCoat);
            float halfHeight = (hasMaterial ? 213f : 172f) + (hasCat ? 32f : 0f);
            var panel = Box("Resumo", transform, Vector2.zero, new Vector2(642f, halfHeight * 2f), new Color32(39, 28, 48, 255));
            UIChrome.Panel(panel.GetComponent<Image>());
            var divider = Box("Faixa",panel,new Vector2(0,halfHeight - 144f),new Vector2(412,8),Color.white);
            UIChrome.Rule(divider.GetComponent<Image>());
            Label(panel, CampaignText.Get("expedition.result.screen.expedition.complete"), halfHeight - 37f, 31f).color = new Color32(145, 243, 229, 255);
            Label(panel, result.planet, halfHeight - 79f, 26f).color = UIChrome.T.gold;
            Label(panel, CampaignText.Format("expedition.result.screen.purification.enemies.slain", result.completed, result.goal, result.kills), halfHeight - 117f, 19f);
            var souls = Label(panel, "", halfHeight - 180f, 34f);
            souls.color = new Color32(145, 243, 229, 255);
            var soulDetail = Label(panel, "", halfHeight - 214f, 18f);
            var materials = Label(panel, "", halfHeight - 260f, 31f);
            var materialDetail = Label(panel, "", halfHeight - 292f, 18f);
            materials.gameObject.SetActive(hasMaterial);
            materialDetail.gameObject.SetActive(hasMaterial);
            if (hasCat)
            {
                var sheet = Resources.LoadAll<Sprite>(result.rescuedCoat == "Original" ? "RescueCat" : "CatCoats/" + result.rescuedCoat);
                var row = Label(panel, CampaignText.Get("expedition.cat"), -halfHeight + 116f, 23f);
                row.color = UIChrome.T.gold;
                row.rectTransform.anchoredPosition += Vector2.right * 29;
                if (sheet.Length > 0)
                {
                    var portrait = UIChrome.Layer(panel, "Rescue", Color.white);
                    portrait.sprite = sheet[0];
                    portrait.preserveAspect = true;
                    UIChrome.Place(portrait.rectTransform, UIChrome.Center, -row.preferredWidth / 2f - 16f, -halfHeight + 144f, 96, 96);
                }
            }
            var buttonRect = Box(CampaignText.Get("expedition.result.screen.continue"), panel, new Vector2(0f, -halfHeight + 44f), new Vector2(212f, 46f),
                new Color32(109, 72, 110, 255));
            var button = buttonRect.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonRect.GetComponent<Image>();
            var caption = Label(buttonRect, CampaignText.Get("expedition.result.screen.show.total"), 0f, 22f);
            button.onClick.AddListener(() =>
            {
                if (!tallyComplete) { fastForward = true; return; }
                button.interactable = false;
                CampaignAudio.Request(CampaignCue.Back);
                Destroy(gameObject);
                onClose();
            });
            CampaignButtonFeedback.Attach(button);
            UIChrome.Action(button,true);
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
                soulDetail.text = CampaignText.Format("expedition.result.screen.collected.incl.deliveries.bonus", result.collectedSouls, result.souls - result.collectedSouls);
                yield return CountRow("almas", result.souls, souls);
                if (hasMaterial)
                {
                    materialDetail.text = CampaignText.Format("expedition.result.screen.caches.victory", result.cacheMaterials, result.resources - result.cacheMaterials);
                    yield return CountRow(result.materialId, result.resources, materials);
                }
                tallyComplete = true;
                caption.text = CampaignText.Get("expedition.result.screen.continue");
            }
        }

        private IEnumerator CountRow(string id, int total, TMP_Text label)
        {
            string icon = CampaignCatalog.ResourceIcon(id);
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
                    label.text = $"{icon}+{value:N0}";
                    if (value > 0 && elapsed >= nextTick)
                    {
                        CampaignAudio.Play(tick, .18f, pitch: Mathf.Lerp(1f, 1.36f, progress));
                        nextTick = elapsed + .12f;
                    }
                    previous = value;
                }
                yield return null;
            }
            label.text = $"{icon}+{total:N0}";
            CampaignAudio.Stop(tick);
            if (total > 0 && (!fastForward || soulsRow))
                CampaignAudio.Play(soulsRow ? CampaignSound.SoulsTotal : CampaignSound.MaterialsTotal, .28f);
            for (float t = 0; t < .27f && !fastForward; t += Time.unscaledDeltaTime)
            {
                label.rectTransform.localScale = Vector3.one * (1f + .12f * Mathf.Sin(t / .27f * Mathf.PI));
                yield return null;
            }
            label.rectTransform.localScale = Vector3.one;
        }

        private TMP_Text Label(RectTransform parent, string value, float y, float size)
        {
            var label = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            var rect = label.rectTransform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(parent.sizeDelta.x - 20f, size * 1.4f);
            rect.anchoredPosition = new Vector2(0f, y);
            label.font = CampaignText.Face(font);
            UIChrome.Type(label, size * 1.12f, true);
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }

        private static RectTransform Box(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.color = color;
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }
    }
}
