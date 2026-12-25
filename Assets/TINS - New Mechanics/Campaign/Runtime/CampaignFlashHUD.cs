using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    [DefaultExecutionOrder(1000)]
    public sealed class CampaignFlashHUD : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.RawImage[] chargeSlots;
        [SerializeField, Min(0f)] private float headGap = 0.12f;

        private const int SlotsPerRow = 8;
        private float SlotWidth => UIChrome.T.jewel.rect.width * unit;
        private float SlotHeight => UIChrome.T.jewel.rect.height * unit;
        private float SlotStep => SlotWidth + unit;
        private float RowStep => SlotHeight + unit;
        private float unit;
        private Vector2Int screen;
        private float canvasScale;
        private float perfectAt = -10f;
        internal void Perfect() => perfectAt = Time.time;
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
        // A perfect recharge is only offered with zero charges, so slot zero is filling.
        internal RectTransform RechargeTarget => chargeSlots[0].rectTransform;
        private int visibleSlots;
        private int previousRemaining;

        private void Awake()
        {
            root = (RectTransform)transform;
            root.pivot = new Vector2(0.5f, 0f);
            parent = (RectTransform)root.parent;
            canvas = GetComponentInParent<Canvas>();
            if (!TryGetComponent(out visibility)) visibility = gameObject.AddComponent<CanvasGroup>();
            visibility.blocksRaycasts = false;
            visibility.interactable = false;
            visibility.alpha = 0f;
            root.SetAsLastSibling();

            foreach (var slot in chargeSlots) AddSlot(slot);
            chargeRow = (RectTransform)chargeSlots[0].transform.parent;

            panel = (RectTransform)transform.Find("Flash Panel");
            var backdrop = panel.GetComponent<UnityEngine.UI.Image>();
            UIChrome.Slice(backdrop, UIChrome.T.inset, Color.white);
            unit = UIPixelMetric.Unit(root);
            var icon = panel.Find("Flash Icon");
            if (icon) icon.gameObject.SetActive(false);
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
                    Layout(slots[i].rectTransform, row * RowStep, SlotWidth, SlotHeight);
                    slots[i].rectTransform.pivot = new Vector2(.5f, 0f);
                    slots[i].rectTransform.anchoredPosition += Vector2.right * ((i % SlotsPerRow - (countInRow - 1) * 0.5f) * SlotStep);
                }

                int rows = (maximum + SlotsPerRow - 1) / SlotsPerRow;
                Layout(chargeRow, unit * 2, width, 0f);
                float height = (rows - 1) * RowStep + SlotHeight + 4 * unit;
                Layout(panel, 0f, width + 6 * unit, height);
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
            slot.texture = UIChrome.T.jewel.texture;
            slot.uvRect = new Rect(0,0,1,1);
            readyTimes.Add(float.NegativeInfinity);
        }

        private void LateUpdate()
        {
            if (manager == null) return;
            if (screen.x != Screen.width || screen.y != Screen.height || !Mathf.Approximately(canvasScale,canvas.scaleFactor))
            {
                screen = new Vector2Int(Screen.width, Screen.height);
                canvasScale = canvas.scaleFactor;
                unit = UIPixelMetric.Unit(root);
                visibleSlots = -1;
                RefreshCapacity(manager.UsesRemaining,manager.MaxUses);
            }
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
                    slot.uvRect = new Rect(0,0,1,1);
                    slot.rectTransform.sizeDelta = new Vector2(SlotWidth,SlotHeight);
                    float pulse = 1f - Mathf.Clamp01((Time.time - readyTimes[i]) / ReadyPulseDuration);
                    float perfect = Mathf.Clamp01(1f - (Time.time - perfectAt) / .42f);
                    scale = 1f + .25f * pulse + .45f * perfect;
                    slot.color = Color.Lerp(Color.Lerp(UIChrome.T.light, Color.white, pulse), UIChrome.T.gold, perfect);
                }
                else
                {
                    float progress = charging ? manager.RechargeProgress : 0f;
                    scale = 1f;
                    bool timingWindow = charging && manager.IsPerfectRechargeWindow;
                    slot.color = timingWindow ? UIChrome.T.gold : Color.Lerp(new Color32(74,65,97,255),UIChrome.T.violet,progress);
                    // Fill from the bottom, cropping the jewel instead of distorting its pixels.
                    float visible = Mathf.Max(.33f,progress);
                    slot.uvRect = new Rect(0,0,1,visible);
                    slot.rectTransform.sizeDelta = new Vector2(SlotWidth,SlotHeight * visible);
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

    }
}
