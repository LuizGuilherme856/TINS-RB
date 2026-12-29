using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    // One modal owns selection until it closes, including the cancel frame.
    internal sealed class CampaignPanel : MonoBehaviour
    {
        private static CampaignPanel active;
        private static int closed = -1;
        internal static bool Blocking => active || closed == Time.frameCount;
        private readonly List<Button> buttons = new();
        private GameObject previous;
        private RectTransform card;
        private int opened;
        private System.Action cancel;
        private float speed;
        private bool restored;
        internal RectTransform Card => card;
        internal TMP_Text Heading { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() { active = null; closed = -1; }

        internal static CampaignPanel Open(string caption, System.Action close = null, bool pause = false,
            int width = 660, int height = 492)
        {
            if (active) return null;
            var root = new GameObject("Campaign • " + caption, typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(Image));
            var view = root.AddComponent<CampaignPanel>();
            active = view;
            view.previous = EventSystem.current?.currentSelectedGameObject;
            view.speed = Time.timeScale;
            if (pause) Time.timeScale = 0;
            else view.restored = true;
            view.opened = Time.frameCount;
            view.cancel = close;
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32650;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1280, 720);
            root.GetComponent<Image>().color = new Color(.024f, .016f, .047f, .87f);
            var frame = Layer(root.transform, "Frame", T.surface);
            Panel(frame);
            view.card = frame.rectTransform;
            Place(view.card, Center, 0, 0, width, height);
            view.Heading = view.Label(caption, height * .5f - 59, 38, 56, T.gold, title: true);
            var rule = Layer(view.card, "Rule", T.muted);
            Place(rule.rectTransform, Center, 0, height * .5f - 98, width - 116, 6);
            Rule(rule);
            return view;
        }

        internal TMP_Text Label(string value, float y, float size, float height, Color? tone = null,
            float x = 0, float width = 0, bool title = false, bool strong = false)
        {
            var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            label.transform.SetParent(card, false);
            Place(label.rectTransform, Center, x, y, width > 0 ? width : card.sizeDelta.x - 96, height);
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Center;
            label.spriteAsset = CampaignControls.Icons;
            label.text = value;
            if (title) Title(label, size, tone);
            else Type(label, size, strong, tone);
            return label;
        }

        internal TMP_Text Choice(string value, float y, UnityEngine.Events.UnityAction click, float x = 0,
            float width = 0, bool primary = false, float height = 52f)
        {
            var image = Layer(card, "Choice", Color.white);
            Place(image.rectTransform, Center, x, y, width > 0 ? width : card.sizeDelta.x - 144, height);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(click);
            var label = Label(value, 0, 23, height - 4);
            label.transform.SetParent(image.transform, false);
            Stretch(label.rectTransform, 7);
            RegisterChoice(button, primary);
            return label;
        }

        internal Button ArrowChoice(string name, bool forward, float x, float y, UnityEngine.Events.UnityAction click,
            float width = 52f, float height = 48f)
        {
            var button = Choice("", y, click, x, width, height: height).GetComponentInParent<Button>();
            button.name = name;
            var icon = Layer(button.transform, "Direction", Color.white);
            Place(icon.rectTransform, Center, 0, 2, 18, 30);
            Icon(icon, forward ? T.selectorNextHighlighted : T.selectorPreviousHighlighted,
                Color.white, height < 44 ? 2 : 3);
            return button;
        }

        // Portrait rows use the same skin and sounds as plain choices.
        internal void RegisterChoice(Button button, bool primary = false)
        {
            CampaignButtonFeedback.Attach(button);
            UIChrome.Action(button, primary);
            buttons.Add(button);
            RefreshNavigation();
            if (buttons.Count == 1) Focus();
        }

        internal Action ConfigureNavigation;

        internal void RefreshNavigation()
        {
            // The laboratory action can disappear from navigation as each research page is read.
            var choices = buttons.FindAll(button => button && button.isActiveAndEnabled && button.IsInteractable());
            for (int i = 0; i < choices.Count; i++)
            {
                var before = choices[(i + choices.Count - 1) % choices.Count];
                var after = choices[(i + 1) % choices.Count];
                choices[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = before,
                    selectOnLeft = before,
                    selectOnDown = after,
                    selectOnRight = after
                };
            }
            if (cancelName == null) ConfigureNavigation?.Invoke();
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected && selected.transform.IsChildOf(card) && selected.TryGetComponent(out Button button) && !button.IsInteractable()) Focus();
        }

        private void Focus()
        {
            var target = buttons.Find(button => button && button.isActiveAndEnabled && button.IsInteractable());
            if (target && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(target.gameObject);
        }

        internal Action RenameCat;
        private Action cancelName;

        // Keep the shelter page alive while the gamepad keyboard owns navigation.
        internal void EditCatName(string value, int limit, Action<string> save)
        {
            if (cancelName != null) return;
            var previousSelection = EventSystem.current.currentSelectedGameObject;
            var hidden = new List<GameObject>();
            foreach (Transform child in card)
            {
                if (!child.gameObject.activeSelf) continue;
                hidden.Add(child.gameObject);
                child.gameObject.SetActive(false);
            }
            int firstKey = buttons.Count;
            var sample = Label(value, 218, 32, 50, T.light);
            sample.richText = false;
            void ReturnToShelter()
            {
                cancelName = null;
                sample.gameObject.SetActive(false);
                Destroy(sample.gameObject);
                for (int i = firstKey; i < buttons.Count; i++)
                {
                    buttons[i].gameObject.SetActive(false);
                    Destroy(buttons[i].gameObject);
                }
                buttons.RemoveRange(firstKey, buttons.Count - firstKey);
                foreach (var item in hidden) item.SetActive(true);
                RefreshNavigation();
                EventSystem.current.SetSelectedGameObject(previousSelection);
            }
            cancelName = ReturnToShelter;
            bool upper = true;
            const string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZÁÀÂÃÉÊÍÓÔÕÚÇÑÜ";
            var captions = new List<TMP_Text>();
            for (int i = 0; i < letters.Length; i++)
            {
                int key = i;
                captions.Add(Choice(letters[i].ToString(), 145 - 62 * (i / 10), () =>
                {
                    if (sample.text.Length < limit) sample.text += captions[key].text;
                }, (i % 10 - 4.5f) * 70, 64));
            }
            Choice("Aa", -105, () =>
            {
                upper = !upper;
                for (int i = 0; i < letters.Length; i++)
                    captions[i].text = (upper ? letters[i] : char.ToLowerInvariant(letters[i])).ToString();
            }, -252, 160);
            Choice("[   ]", -105, () =>
            {
                if (sample.text.Length > 0 && sample.text.Length < limit) sample.text += " ";
            }, 0, 306);
            Choice("<-", -105, () =>
            {
                if (sample.text.Length == 0) return;
                var starts = System.Globalization.StringInfo.ParseCombiningCharacters(sample.text);
                sample.text = sample.text.Substring(0, starts[starts.Length - 1]);
            }, 252, 160);
            Choice(CampaignText.Get("main.menu.cancel"), -185, ReturnToShelter, -164, 300);
            Choice(CampaignText.Get("settings.apply"), -185, () =>
            {
                save(sample.text);
                ReturnToShelter();
            }, 164, 300, true).transform.parent.name = "Apply cat name";
            for (int i = firstKey; i < buttons.Count; i++)
                buttons[i].navigation = new Navigation { mode = Navigation.Mode.Automatic };
            Focus();
        }

        private void Update()
        {
            if (Time.frameCount == opened || active != this) return;
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected && selected.TryGetComponent(out TMP_InputField field) && field.isFocused) return;
            if (cancelName == null && RenameCat != null && UnityEngine.InputSystem.Gamepad.current?.buttonWest.wasPressedThisFrame == true)
            {
                RenameCat();
                return;
            }
            if (CampaignControls.Back) { if (cancelName != null) cancelName(); else Close(); return; }
            if (CampaignControls.UsingPad && (!selected || !selected.transform.IsChildOf(card))) Focus();
        }

        private void Restore()
        {
            if (restored) return;
            restored = true;
            Time.timeScale = speed;
        }

        internal void Close()
        {
            if (active != this) return;
            active = null;
            closed = Time.frameCount;
            Restore();
            gameObject.SetActive(false);
            if (previous && previous.activeInHierarchy && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(previous);
            Destroy(gameObject);
            cancel?.Invoke();
        }

        private void OnDestroy()
        {
            if (active == this) { active = null; Restore(); }
        }
    }
}
