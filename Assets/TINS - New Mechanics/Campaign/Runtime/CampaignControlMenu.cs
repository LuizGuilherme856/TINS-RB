using System;
using System.Collections.Generic;
using Kamgam.UGUIComponentsForSettings;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;
using Device = InputPromptDeviceType;

namespace TINS.Campaign
{
    internal sealed class CampaignControlMenu : MonoBehaviour
    {
        private sealed class Row
        {
            internal string id, original;
            internal bool pad, stick;
            internal Button button;
            internal TMP_Text label;
            internal string Path => CampaignControls.Connection(CampaignControls.Source, id).Get();
        }

        private static CampaignControlMenu active;
        private static int closedFrame = -1;
        internal static bool Blocking => active || closedFrame == Time.frameCount;
        private readonly List<Row> rows = new();
        private readonly List<Button> footer = new();
        private GameObject previous;
        private TMP_Text status, padTitle;
        private Row pending;
        private InputBindingForInputSystem capture;
        private InputActionRebindingExtensions.RebindingOperation operation;
        private int revision, startFrame;
        private float finishAt;
        private bool navigation;
        private Device padType;

        internal static void Open()
        {
            if (Blocking) return;
            var root = new GameObject("Campaign Controls", typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(Image));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32600;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1280, 720);
            root.GetComponent<Image>().color = new Color(.025f, .016f, .06f, .96f);
            active = root.AddComponent<CampaignControlMenu>();
            active.Build();
        }

        private static string Text(string key) => CampaignText.Get("controls." + key);

        private void Build()
        {
            previous = EventSystem.current?.currentSelectedGameObject;
            var panel = Layer(transform, "Bindings", T.surface);
            Place(panel.rectTransform, Center, 0, 0, 1090, 692);
            Panel(panel);
            Label(Text("title"), 0, 291, 940, 41, T.gold, title: true);
            Label(Text("keyboard"), -252, 237, 460, 26, T.light, strong: true);
            padTitle = Label("", 252, 237, 460, 26, T.light, strong: true);
            padType = InputPromptDeviceDetector_TechBooh.DetectCurrentGamepad();

            void Add(string action, string path, string key)
            {
                bool pad = path.StartsWith("<Gamepad>");
                var input = CampaignControls.Source["Player/" + action];
                var binding = System.Linq.Enumerable.First(input.bindings, x => x.path == path);
                var row = new Row { id = binding.id.ToString(), original = path, pad = pad,
                    stick = pad && (action == "Move" || action == "Aim") };
                int x = pad ? 252 : -252;
                int y = 188 - rows.FindAll(r => r.pad == pad).Count * 42;
                Label(Text(key), x - 98, y, 262, 22, T.ink).alignment = TextAlignmentOptions.MidlineLeft;
                row.button = ButtonAt(key + (pad ? " Pad" : " KB"), x + 131, y, 202, 40, () => Listen(row));
                row.label = row.button.GetComponentInChildren<TMP_Text>();
                rows.Add(row);
            }

            Add("Move", "<Keyboard>/w", "up");
            Add("Move", "<Keyboard>/s", "down");
            Add("Move", "<Keyboard>/a", "left");
            Add("Move", "<Keyboard>/d", "right");
            Add("Fire", "<Mouse>/leftButton", "fire");
            Add("Flash", "<Mouse>/rightButton", "flash");
            Add("Reload", "<Keyboard>/r", "reload");
            Add("Interact", "<Keyboard>/e", "interact");
            Add("Dash", "<Keyboard>/shift", "dash");
            Add("Pause", "<Keyboard>/escape", "pause");
            Add("Move", "<Gamepad>/leftStick", "move");
            Add("Aim", "<Gamepad>/rightStick", "aim");
            Add("Fire", "<Gamepad>/rightTrigger", "fire");
            Add("Flash", "<Gamepad>/leftTrigger", "flash");
            Add("Flash", "<Gamepad>/rightShoulder", "flash2");
            Add("Reload", "<Gamepad>/buttonWest", "reload");
            Add("Interact", "<Gamepad>/buttonSouth", "interact");
            Add("Dash", "<Gamepad>/buttonEast", "dash");
            Add("Dash", "<Gamepad>/leftShoulder", "dash2");
            Add("Pause", "<Gamepad>/start", "pause");
            status = Label("", 0, -233, 990, 21, T.secondary);
            footer.Add(ButtonAt("Reset", -198, -284, 354, 54, ResetBindings, Text("reset")));
            footer.Add(ButtonAt("Close Controls", 198, -284, 354, 54, Close, CampaignText.Get("options.back")));
            for (int i = 0; i < rows.Count; i++)
            {
                int column = i / 10;
                var other = rows[(i + 10) % 20].button;
                rows[i].button.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnLeft = other, selectOnRight = other,
                    selectOnUp = i % 10 == 0 ? footer[column] : rows[i - 1].button,
                    selectOnDown = i % 10 == 9 ? footer[column] : rows[i + 1].button };
            }
            for (int i = 0; i < 2; i++)
                footer[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnLeft = footer[1-i], selectOnRight = footer[1-i],
                    selectOnUp = rows[9 + i * 10].button, selectOnDown = rows[i * 10].button };
            Refresh();
            EventSystem.current?.SetSelectedGameObject(rows[CampaignControls.UsingPad ? 10 : 0].button.gameObject);
        }

        private TMP_Text Label(string caption, int x, int y, int width, int size, Color color, bool title = false, bool strong = false)
        {
            var text = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            text.transform.SetParent(transform, false);
            Place(text.rectTransform, Center, x, y, width, size + 17);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.text = caption;
            text.raycastTarget = false;
            text.spriteAsset = CampaignControls.Icons;
            if (title) Title(text, size, color);
            else Type(text, size, strong, color);
            return text;
        }

        private Button ButtonAt(string id, int x, int y, int w, int h, UnityEngine.Events.UnityAction click, string value = "")
        {
            var image = Layer(transform, id, Color.white);
            Place(image.rectTransform, Center, x, y, w, h);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var text = Label(value, 0, 0, w - 20, 22, T.ink);
            text.transform.SetParent(image.transform, false);
            button.onClick.AddListener(click);
            Action(button);
            Type(text, h > 40 ? 24 : 21, true);
            return button;
        }

        private void Refresh()
        {
            revision = CampaignControls.Revision;
            if (CampaignControls.UsingPad) padType = CampaignControls.DeviceType;
            padTitle.text = padType == Device.PlayStation ? "PlayStation" :
                padType == Device.Xbox ? "Xbox" : "Xbox / PlayStation";
            foreach (var r in rows)
            {
                var device = r.pad ? padType : Device.KeyboardMouse;
                string path = r.Path;
                string glyph = CampaignControls.Display(path, device);
                string name = CampaignControls.Display(path, device, false);
                r.label.text = r == pending ? "..." : glyph == name ? name : glyph + "  " + name;
            }
            status.text = pending != null ? Text(pending.pad ? "listen.pad" : "listen.key") : Text("help");
            if (pending != null && padType == Device.PlayStation)
                status.text = status.text.Replace("Start", "Options");
            footer[1].GetComponentInChildren<TMP_Text>().text = (CampaignControls.UsingPad
                ? CampaignControls.Display("<Gamepad>/buttonEast", padType) + "  " : "") + CampaignText.Get("options.back");
        }

        private void Listen(Row row)
        {
            if (pending != null || Time.unscaledTime < finishAt) return;
            EventSystem.current.SetSelectedGameObject(row.button.gameObject);
            pending = row;
            startFrame = Time.frameCount;
            navigation = EventSystem.current.sendNavigationEvents;
            EventSystem.current.sendNavigationEvents = false;
            Refresh();
        }

        private void StartCapture()
        {
            // Kamgam's default filter excludes the primary mouse button. Use a local filter
            // so changing Fire is possible and other Settings Generator controls stay intact.
            capture = new InputBindingForInputSystem
            {
                LocalConfigBehaviour = InputBindingForInputSystem.LocalConfigBehaviours.OverrideGlobalIfLocalExists,
                IgnoreControlPaths = new[] { "<Pointer>/position", "<Pointer>/delta", "<Mouse>/clickCount",
                    "<Mouse>/scroll", "<Gamepad>/leftStick/*", "<Gamepad>/rightStick/*", "<Keyboard>/anyKey", "<Keyboard>/shift", "<Keyboard>/ctrl", "<Keyboard>/alt" },
                MatchControlPaths = pending.pad ? new[] { "<Gamepad>/*" } : new[] { "<Keyboard>/*", "<Mouse>/*" }
            };
            capture.OnBeforeRebindStart = op =>
            {
                operation = op;
                op.OnGeneratePath(c => (c.device is Gamepad ? "<Gamepad>" : c.device is Mouse ? "<Mouse>" : "<Keyboard>") +
                    c.path.Substring(c.device.path.Length));
                op.WithTimeout(10f).WithMagnitudeHavingToBeGreaterThan(.6f);
                if (pending.stick) op.WithExpectedControlType<StickControl>();
                else op.WithExpectedControlType<ButtonControl>();
                return null;
            };
            capture.OnComplete += Complete;
            capture.OnCanceled += EndCapture;
            capture.StartListening();
        }

        private void Complete()
        {
            string path = capture.GetBindingPath();
            if (path == "<Keyboard>/leftShift" || path == "<Keyboard>/rightShift") path = "<Keyboard>/shift";
            // Exchange occupied buttons. Never strand a command or bind two actions to one press.
            var other = rows.Find(r => r != pending && r.pad == pending.pad && r.Path == path);
            if (other != null) Assign(other, pending.Path);
            Assign(pending, path);
            if (CampaignText.CanSavePreference) PlayerPrefs.Save();
            EndCapture();
        }

        private static void Assign(Row row, string path)
        {
            string value = path == row.original ? "" : path;
            CampaignControls.Set(row.id, value);
            // The input asset also carries an explicit DualShock alias for Start.
            if (row.original == "<Gamepad>/start")
                foreach (var binding in CampaignControls.Source["Player/Pause"].bindings)
                    if (binding.path == "<DualShockGamepad>/start") CampaignControls.Set(binding.id.ToString(), value);
        }

        private void ResetBindings()
        {
            if (pending != null || Time.unscaledTime < finishAt || CampaignPanel.Blocking) return;
            var dialog=CampaignPanel.Open(Text("reset"),width:760,height:430);
            dialog.Label(CampaignText.Get("access.reset"),31,24,104);
            dialog.Choice(CampaignText.Get("main.menu.cancel"),-61,dialog.Close,primary:true);
            dialog.Choice(Text("reset"),-126,()=>
            {
                foreach (var row in rows) Assign(row, row.original);
                if (CampaignText.CanSavePreference) PlayerPrefs.Save();
                dialog.Close();
                Refresh();
            });
        }

        private void EndCapture()
        {
            operation = null;
            capture = null;
            if (EventSystem.current)
            {
                EventSystem.current.sendNavigationEvents = navigation;
                if (pending != null) EventSystem.current.SetSelectedGameObject(pending.button.gameObject);
            }
            pending = null;
            finishAt = Time.unscaledTime + .2f;
            if (isActiveAndEnabled) Refresh();
        }

        private void Update()
        {
            if (CampaignPanel.Blocking) return;
            if (CampaignControls.Revision != revision) Refresh();
            var pad = Gamepad.current;
            bool escape = Keyboard.current?.escapeKey.wasPressedThisFrame == true;
            if (pending != null)
            {
                if (escape || pad?.startButton.wasPressedThisFrame == true)
                {
                    if (operation != null) operation.Cancel(); else EndCapture();
                }
                else if (capture == null && Time.frameCount > startFrame) StartCapture();
                return;
            }
            if (escape || pad?.buttonEast.wasPressedThisFrame == true) Close();
            else if (EventSystem.current && !EventSystem.current.currentSelectedGameObject && pad != null &&
                (pad.dpad.IsPressed() || pad.leftStick.IsPressed()))
                EventSystem.current.SetSelectedGameObject(rows[10].button.gameObject);
        }

        private void Close()
        {
            if (pending != null || Time.unscaledTime < finishAt) return;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDisable()
        {
            if (active != this) return;
            if (operation != null) operation.Cancel();
            else if (pending != null) EndCapture();
            active = null;
            closedFrame = Time.frameCount;
            if (EventSystem.current && previous && previous.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(previous);
        }
    }
}
