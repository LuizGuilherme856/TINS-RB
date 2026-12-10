using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    [DefaultExecutionOrder(1000)]
    public sealed class CampaignFlashHUD : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.RawImage[] chargeSlots;
        [SerializeField] private Sprite chargeStrip;
        [SerializeField, Min(0f)] private float headGap = 0.12f;

        private const int SlotsPerRow = 8;
        private const float SlotWidth = 16f;
        private const float SlotHeight = 16f;
        private const float SlotStep = 21f;
        private const float RowStep = 20f;
        private const float ReadyPulseDuration = .24f;

        private readonly List<UnityEngine.UI.RawImage> slots = new();
        private readonly List<float> readyTimes = new();
        private BeamMeleeUsesManager manager;
        private Camera gameplayCamera;
        private Canvas canvas;
        private CanvasGroup visibility;
        private RectTransform root;
        private RectTransform parent;
        private RectTransform panel;
        private RectTransform chargeRow;
        private SpriteRenderer playerSprite;
        private int visibleSlots;
        private int previousRemaining;

        private void Awake()
        {
            root = (RectTransform)transform;
            root.pivot = new Vector2(0.5f, 0f);
            parent = (RectTransform)root.parent;
            canvas = GetComponentInParent<Canvas>();
            visibility = gameObject.AddComponent<CanvasGroup>();
            visibility.blocksRaycasts = false;
            visibility.interactable = false;
            visibility.alpha = 0f;
            root.SetAsLastSibling();

            foreach (var slot in chargeSlots) AddSlot(slot);
            chargeRow = (RectTransform)chargeSlots[0].transform.parent;

            panel = (RectTransform)transform.Find("Flash Panel");
            var backdrop = panel.GetComponent<UnityEngine.UI.Image>();
            backdrop.sprite = null;
            backdrop.color = new Color32(18, 15, 35, 235);
            panel.Find("Flash Icon").gameObject.SetActive(false);
        }

        public void Bind(BeamMeleeUsesManager source)
        {
            Unbind();
            manager = source;
            playerSprite = source != null ? source.GetComponent<SpriteRenderer>() : null;
            gameObject.SetActive(source != null);
            if (manager == null) return;

            previousRemaining = manager.UsesRemaining;
            manager.OnUsesChanged += RefreshCapacity;
            RefreshCapacity(manager.UsesRemaining, manager.MaxUses);
            Redraw();
        }

        private void OnDestroy() => Unbind();

        private void OnEnable() => Canvas.willRenderCanvases += UpdatePosition;

        private void OnDisable() => Canvas.willRenderCanvases -= UpdatePosition;

        private void Unbind()
        {
            if (manager == null) return;
            manager.OnUsesChanged -= RefreshCapacity;
        }

        private void RefreshCapacity(int remaining, int maximum)
        {
            while (slots.Count < maximum)
                AddSlot(Instantiate(chargeSlots[0], chargeSlots[0].transform.parent, false));

            if (visibleSlots != maximum)
            {
                visibleSlots = maximum;
                float width = (Mathf.Min(maximum, SlotsPerRow) - 1) * SlotStep + SlotWidth;
                for (int i = 0; i < slots.Count; i++)
                {
                    slots[i].gameObject.SetActive(i < maximum);
                    if (i >= maximum) continue;
                    int row = i / SlotsPerRow;
                    int countInRow = Mathf.Min(SlotsPerRow, maximum - row * SlotsPerRow);
                    Layout(slots[i].rectTransform, row * RowStep + SlotHeight * .5f, SlotWidth, SlotHeight);
                    slots[i].rectTransform.pivot = new Vector2(.5f, .5f);
                    slots[i].rectTransform.anchoredPosition += Vector2.right * ((i % SlotsPerRow - (countInRow - 1) * 0.5f) * SlotStep);
                }

                int rows = (maximum + SlotsPerRow - 1) / SlotsPerRow;
                Layout(chargeRow, 3f, width, 0f);
                Layout(panel, 0f, width + 8f, (rows - 1) * RowStep + SlotHeight + 6f);
                root.sizeDelta = panel.sizeDelta;
            }

            for (int i = previousRemaining; i < remaining; i++)
                readyTimes[i] = Time.time;
            previousRemaining = remaining;
        }

        private void AddSlot(UnityEngine.UI.RawImage slot)
        {
            slots.Add(slot);
            slot.raycastTarget = false;
            // Sample the full charge icon from the original pixel-art strip.
            slot.texture = chargeStrip.texture;
            slot.uvRect = FrameUv(chargeStrip, 12, 10);
            readyTimes.Add(float.NegativeInfinity);
        }

        private void LateUpdate()
        {
            if (manager == null) return;
            Redraw();
        }

        private void UpdatePosition()
        {
            if (manager == null) return;
            if (gameplayCamera == null) gameplayCamera = Camera.main;
            if (gameplayCamera == null || !manager.isActiveAndEnabled)
            {
                visibility.alpha = 0f;
                return;
            }
            Vector3 head = manager.transform.position;
            head.y = playerSprite != null ? playerSprite.bounds.max.y + headGap : head.y + 1f + headGap;
            // The Game view and pixel-perfect camera can change pixel size before rendering.
            Vector3 viewport = gameplayCamera.WorldToViewportPoint(head);
            if (viewport.z <= 0f || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f ||
                !TryGetCanvasPosition(head, viewport, out Vector2 local))
            {
                visibility.alpha = 0f;
                return;
            }
            visibility.alpha = 1f;
            float halfWidth = root.rect.width * root.localScale.x * 0.5f;
            float height = root.rect.height * root.localScale.y;
            local.x = Mathf.Clamp(local.x, parent.rect.xMin + halfWidth, parent.rect.xMax - halfWidth);
            local.y = Mathf.Clamp(local.y, parent.rect.yMin, parent.rect.yMax - height);
            root.localPosition = new Vector3(local.x, local.y, root.localPosition.z);
        }

        private bool TryGetCanvasPosition(Vector3 head, Vector3 viewport, out Vector2 local)
        {
            if (canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                return RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,
                    gameplayCamera.WorldToScreenPoint(head), canvas.worldCamera, out local);

            var canvasRect = (RectTransform)canvas.rootCanvas.transform;
            Rect view = gameplayCamera.rect;
            Vector2 normalized = view.position + Vector2.Scale(view.size, viewport);
            Vector2 point = canvasRect.rect.min + Vector2.Scale(canvasRect.rect.size, normalized);
            local = parent.InverseTransformPoint(canvasRect.TransformPoint(point));
            return true;
        }

        private void Redraw()
        {
            int remaining = manager.UsesRemaining;
            for (int i = 0; i < visibleSlots; i++)
            {
                bool available = i < remaining;
                bool charging = i == remaining && manager.IsRecharging;

                var slot = slots[i];
                float scale;
                if (available)
                {
                    float pulse = 1f - Mathf.Clamp01((Time.time - readyTimes[i]) / ReadyPulseDuration);
                    scale = 1f + .25f * pulse;
                    slot.color = Color.Lerp(new Color32(177, 244, 230, 255), Color.white, pulse);
                }
                else
                {
                    float progress = charging ? manager.RechargeProgress : 0f;
                    scale = Mathf.Lerp(.4f, 1f, progress);
                    bool timingWindow = charging && manager.IsSkillCheckAvailable &&
                        Mathf.Abs(progress - manager.SkillCheckTarget) <= manager.SkillCheckWidth * .5f;
                    slot.color = timingWindow ? new Color32(121, 105, 151, 255) : new Color32(89, 93, 115, 255);
                }
                slot.rectTransform.localScale = Vector3.one * scale;
            }
        }

        private static void Layout(RectTransform rect, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static Rect FrameUv(Sprite sprite, int x, int height)
        {
            Rect rect = sprite.rect;
            Texture texture = sprite.texture;
            return new Rect((rect.x + x) / texture.width, rect.y / texture.height,
                4f / texture.width, (float)height / texture.height);
        }
    }
}
