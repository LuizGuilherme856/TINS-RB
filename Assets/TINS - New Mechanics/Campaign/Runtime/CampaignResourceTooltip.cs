using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace TINS.Campaign
{
    internal sealed class CampaignResourceTooltip : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
    {
        private TMP_Text source;
        private CampaignCatalog catalog;
        private TMP_Text tooltip;
        private RectTransform box;
        private TMP_Text hint;
        private CampaignSkillTreeView tree;
        private bool price;
        private int revision = -1, current = -1;
        private float hideAt;
        private string shownText;

        internal static void Attach(TMP_Text label, CampaignCatalog data, bool price = false)
        {
            if (!label) return;
            if (label.TryGetComponent<CampaignResourceTooltip>(out _)) return;
            var component = label.gameObject.AddComponent<CampaignResourceTooltip>();
            component.price = price;
            component.tree = label.GetComponentInParent<CampaignSkillTreeView>(true);
            component.source = label;
            component.catalog = data;
            label.raycastTarget = true;
        }

        private void LateUpdate()
        {
            var pad = Gamepad.current;
            bool blocked = !source.isActiveAndEnabled || CampaignPanel.Blocking || CampaignJourneyPopup.IsOpen ||
                CampaignControlMenu.Blocking || AchievementMenu.Blocking || CampaignMissionVignette.IsLoading ||
                (tree && (tree.Confirming || tree.RevealingFlash));
            if (revision != CampaignControls.Revision)
            {
                if (revision >= 0) Hide();
                revision = CampaignControls.Revision;
                if (hint) hint.text = Glyph();
            }
            if (!blocked && CampaignControls.UsingPad && source.havePropertiesChanged) source.ForceMeshUpdate();
            if (!CampaignControls.UsingPad || pad == null || blocked || source.textInfo.linkCount == 0)
            {
                if (hint) hint.enabled = false;
                if (blocked || current >= 0) Hide();
                return;
            }

            var info = source.textInfo;
            if (!hint)
            {
                hint = new GameObject("Resource shortcut", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
                hint.transform.SetParent(source.transform, false);
                hint.raycastTarget = false;
                hint.alignment = TextAlignmentOptions.Center;
                UIChrome.Type(hint, 24);
                hint.spriteAsset = CampaignControls.Icons;
                hint.text = Glyph();
                UIChrome.Place(hint.rectTransform, UIChrome.Center, 0, 0, 36, 30);
            }
            hint.enabled = true;
            var first = info.characterInfo[info.linkInfo[0].linkTextfirstCharacterIndex];
            float x = price ? source.rectTransform.rect.xMax - 19f : first.origin - 20f;
            hint.rectTransform.localPosition = new Vector2(x, (first.ascender + first.descender) * .5f - 3f);

            // The wallet and the skill price share the screen, but only one hint should be open.
            var other = price ? pad.buttonNorth : pad.rightShoulder;
            if (current >= 0 && (other.wasPressedThisFrame || shownText != source.text ||
                Time.unscaledTime >= hideAt)) Hide();
            if (price && other.wasPressedThisFrame) return;
            var button = price ? pad.rightShoulder : pad.buttonNorth;
            if (!button.wasPressedThisFrame) return;
            current = (current + 1) % info.linkCount;
            shownText = source.text;
            hideAt = Time.unscaledTime + 3f;
            var link = info.linkInfo[current];
            var icon = info.characterInfo[link.linkTextfirstCharacterIndex];
            var root = source.canvas.rootCanvas.transform;
            Vector2 anchor = root.InverseTransformPoint(source.transform.TransformPoint(
                new Vector2((icon.origin + icon.xAdvance) * .5f, price ? icon.ascender : icon.descender)));
            Show(link.GetLinkID(), anchor, true);
        }

        private string Glyph() => CampaignControls.Display(price ? "<Gamepad>/rightShoulder" : "<Gamepad>/buttonNorth",
            CampaignControls.DeviceType);

        public void OnPointerEnter(PointerEventData data) => OnPointerMove(data);

        public void OnPointerExit(PointerEventData data) { if (current < 0) Hide(); }

        private void OnDisable() => Hide();

        private void OnDestroy()
        {
            if (box != null) Destroy(box.gameObject);
        }

        public void OnPointerMove(PointerEventData data)
        {
            if (CampaignControls.UsingPad) return;
            if (!source.isActiveAndEnabled)
            {
                Hide();
                return;
            }
            Vector2 cursor = data.position;
            Camera eventCamera = data.enterEventCamera;
            int index = TMP_TextUtilities.FindIntersectingLink(source, cursor, eventCamera);
            if (index < 0)
            {
                if (box != null) box.gameObject.SetActive(false);
                return;
            }

            RectTransform canvas = (RectTransform)source.canvas.rootCanvas.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, cursor, eventCamera, out Vector2 position);
            Show(source.textInfo.linkInfo[index].GetLinkID(), position, false);
        }

        private void Show(string id, Vector2 position, bool pad)
        {
            string name = id == "almas" ? "Almas" :
                Array.Find(catalog?.planets ?? Array.Empty<CampaignPlanet>(), planet => planet != null && planet.rewardResourceId == id)?.rewardResourceName ?? id;
            if (box == null) Build();
            tooltip.text = CampaignText.Find("resource." + id) ?? name;
            box.sizeDelta = new Vector2(Mathf.Max(136f, tooltip.GetPreferredValues(tooltip.text).x + 28f), 34f);
            RectTransform root = (RectTransform)box.parent;
            box.SetAsLastSibling();
            float gap = UIChrome.T.margin;
            if (pad)
                position += new Vector2(-box.rect.width * .5f, price ? 7f : -box.rect.height - 7f);
            else position += new Vector2(12f, 18f);
            if (position.y + box.rect.height > root.rect.yMax - gap)
                position.y -= box.rect.height + 36f;
            box.localPosition = new Vector2(Mathf.Clamp(position.x, root.rect.xMin + gap, root.rect.xMax - box.rect.width - gap),
                Mathf.Clamp(position.y, root.rect.yMin + gap, root.rect.yMax - box.rect.height - gap));
            box.gameObject.SetActive(true);
        }

        private void Hide()
        {
            current = -1;
            if (box && box.gameObject.activeSelf) box.gameObject.SetActive(false);
        }

        private void Build()
        {
            var background = new GameObject("Nome do recurso", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            background.color = new Color32(24, 17, 36, 246);
            background.raycastTarget = false;
            box = background.rectTransform;
            box.SetParent(source.canvas.rootCanvas.transform, false);
            box.pivot = Vector2.zero;
            box.sizeDelta = new Vector2(162f, 34f);
            tooltip = new GameObject("Nome", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            tooltip.rectTransform.SetParent(box, false);
            tooltip.rectTransform.anchorMin = Vector2.zero;
            tooltip.rectTransform.anchorMax = Vector2.one;
            tooltip.rectTransform.offsetMin = Vector2.zero;
            tooltip.rectTransform.offsetMax = Vector2.zero;
            tooltip.font = CampaignText.Face(source.font);
            tooltip.fontSize = 19f;
            tooltip.alignment = TextAlignmentOptions.Center;
            tooltip.raycastTarget = false;
            UIChrome.Slice(background,UIChrome.T.inset,Color.white);
            UIChrome.Type(tooltip,20);
            UIChrome.Enter(box.gameObject);
        }
    }
}
