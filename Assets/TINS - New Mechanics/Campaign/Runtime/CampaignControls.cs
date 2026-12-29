using System;
using System.Collections.Generic;
using Kamgam.SettingsGenerator;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using Device = InputPromptDeviceType;

namespace TINS.Campaign
{
    internal static class CampaignControls
    {
        private const string Prefix = "TINS.controls.";
        private static CampaignCatalog catalog;
        private static InputActionAsset source;
        private static IDisposable listener;
        private static Gamepad lastPad;
        private static Device lastFamily;
        private static readonly Dictionary<string, string> session = new();
        internal static Device DeviceType { get; private set; }
        internal static int Revision { get; private set; }
        internal static string SubmitIcon => Display("<Gamepad>/buttonSouth", DeviceType);
        internal static bool UsingPad => DeviceType != Device.KeyboardMouse;
        private static CampaignCatalog Catalog => catalog ? catalog : catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
        internal static TMP_SpriteAsset Icons => Catalog.inputIcons;
        internal static InputActionAsset Source
        {
            get
            {
                if (!source)
                {
                    // Keep the imported asset pristine even when domain reload is disabled.
                    source = UnityEngine.Object.Instantiate(Catalog.inputActions);
                    ApplySaved(source);
                }
                return source;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            listener?.Dispose();
            session.Clear();
            lastPad = null;
            source = null;
            DeviceType = Device.KeyboardMouse;
            Revision = 0;
            InputSystem.onAfterUpdate -= PollPointerAndSticks;
            InputSystem.onAfterUpdate += PollPointerAndSticks;
            InputSystem.onDeviceChange -= DeviceChanged;
            InputSystem.onDeviceChange += DeviceChanged;
            listener = InputSystem.onAnyButtonPress.Call(c =>
            {
                if (Application.isPlaying && c.device is (Gamepad or Keyboard or Mouse))
                    Observe(Detect(c.device));
            });
        }

        // Keep device identification off the hot path while the same stick is held.
        internal static Device Detect(InputDevice device)
        {
            if (device is not Gamepad pad) return Device.KeyboardMouse;
            if (lastPad != pad)
            {
                lastPad = pad;
                lastFamily = InputPromptDeviceDetector_TechBooh.Detect(pad);
            }
            return lastFamily;
        }

        // The Settings scene also has a PlayerInput, but only for its UI action map.
        private static void PollPointerAndSticks()
        {
            if (!Application.isPlaying) return;
            var pad = Gamepad.current;
            if (pad != null && pad.wasUpdatedThisFrame &&
                (pad.leftStick.ReadValue().sqrMagnitude > .09f || pad.rightStick.ReadValue().sqrMagnitude > .09f))
                Observe(Detect(pad));
            else if (UsingPad && Mouse.current != null && Mouse.current.wasUpdatedThisFrame &&
                Mouse.current.delta.ReadValue().sqrMagnitude > 1f)
                Observe(Device.KeyboardMouse);
        }

        private static void DeviceChanged(InputDevice device, InputDeviceChange change)
        {
            if (device != lastPad || change is not (InputDeviceChange.Removed or InputDeviceChange.Disconnected)) return;
            lastPad = null;
            if (UsingPad) Observe(Gamepad.current != null && Gamepad.current != device
                ? Detect(Gamepad.current) : Device.KeyboardMouse);
        }

        internal static void Observe(Device type)
        {
            if (type == DeviceType) return;
            DeviceType = type;
            if (Application.isPlaying) Cursor.visible = !UsingPad;
            Revision++;
        }

        // Bind by GUID, so reordering actions in the editor cannot corrupt a saved layout.
        internal static InputBindingConnection Connection(InputActionAsset asset, string id)
        {
            var connection = new InputBindingConnection();
            connection.SetInputActionAsset(asset);
            connection.SetBindingId(id);
            return connection;
        }

        internal static void ApplySaved(InputActionAsset asset)
        {
            if (!asset || asset.FindActionMap("Player") is not { } map) return;
            foreach (var binding in map.bindings)
            {
                if (binding.isComposite) continue;
                string id = binding.id.ToString();
                if (!session.TryGetValue(id, out string path)) path = PlayerPrefs.GetString(Prefix + id, "");
                if (!string.IsNullOrEmpty(path)) Connection(asset, id).Set(path);
                else if (session.ContainsKey(id) && binding.hasOverrides) Connection(asset, id).ClearOverride();
            }
        }

        internal static void Set(string id, string path)
        {
            void Write(InputActionAsset asset)
            {
                var c = Connection(asset, id);
                if (string.IsNullOrEmpty(path)) c.ClearOverride();
                else c.Set(path);
            }
            Write(Source);
            foreach (var player in PlayerInput.all)
                if (player.actions && player.actions.FindBinding(id, out _)) Write(player.actions);
            session[id] = path;
            if (CampaignText.CanSavePreference)
            {
                if (string.IsNullOrEmpty(path)) PlayerPrefs.DeleteKey(Prefix + id);
                else PlayerPrefs.SetString(Prefix + id, path);
            }
            Revision++;
        }

        internal static string Path(string action, Device device, string part = null)
        {
            bool pad = device != Device.KeyboardMouse;
            // Prefer LT in the recharge tutorial. RB remains a second Flash binding.
            if (pad && action == "Flash")
                foreach (var b in Source["Player/Flash"].bindings)
                    if (b.path == "<Gamepad>/leftTrigger") return b.effectivePath;
            // The shoulder button is a secondary shortcut for Dash.
            if (pad && action == "Dash")
                foreach (var b in Source["Player/Dash"].bindings)
                    if (b.path == "<Gamepad>/buttonEast") return b.effectivePath;
            foreach (var binding in Source["Player/" + action].bindings)
            {
                if (binding.isComposite || (part != null && binding.name != part)) continue;
                if (pad != binding.path.StartsWith("<Gamepad>", StringComparison.Ordinal)) continue;
                if (!pad && !binding.path.StartsWith("<Keyboard>") && !binding.path.StartsWith("<Mouse>")) continue;
                return binding.effectivePath;
            }
            return "";
        }

        internal static string Prompt(string action, Device device, bool sprites = true, string part = null) =>
            Display(Path(action, device, part), device, sprites);

        internal static string Display(string path, Device device, bool sprites = true)
        {
            bool ps = device == Device.PlayStation;
            string key = path.Substring(path.IndexOf('/') + 1);
            string glyph = key switch
            {
                "buttonSouth" => ps ? "CROSS_PS" : "A_XBOX",
                "buttonEast" => ps ? "CIRCLE_PS" : "B_XBOX",
                "buttonNorth" => ps ? "TRIANGLE_PS" : "Y_XBOX",
                "buttonWest" => ps ? "SQUARE_PS" : "X_XBOX",
                "leftShoulder" => ps ? "L1_PS" : "LB_XBOX",
                "rightShoulder" => ps ? "R1_PS" : "RB_XBOX",
                "leftTrigger" => ps ? "L2_PS" : "LT_XBOX",
                "rightTrigger" => ps ? "R2_PS" : "RT_XBOX",
                "leftStick" => "LEFT_ANALOG",
                "rightStick" => "RIGHT_ANALOG",
                "leftStickPress" when ps => "L3_PS",
                "rightStickPress" when ps => "R3_PS",
                "leftButton" => "LMB_KB",
                "rightButton" => "RMB_KB",
                "middleButton" => "MOUSE_WHEEL_CLICK",
                "shift" or "leftShift" or "rightShift" => "SHIFT_KB",
                "space" => "SPACE_KB",
                _ => null
            };
            if (sprites && glyph != null) return $"<sprite name=\"{glyph}\">";
            return key switch
            {
                "buttonSouth" => ps ? "Cross" : "A",
                "buttonWest" => ps ? CampaignText.Get("journey.popup.square") : "X",
                "buttonNorth" => ps ? "Triangle" : "Y",
                "buttonEast" => ps ? "Circle" : "B",
                "leftStick" => "LS", "rightStick" => "RS",
                "leftStickPress" => "L3", "rightStickPress" => "R3",
                "select" => ps ? "Share" : "View", "start" => ps ? "Options" : "Menu",
                "escape" => "Esc", "shift" => "Shift",
                "dpad/up" => "D-Up", "dpad/down" => "D-Down",
                "dpad/left" => "D-Left", "dpad/right" => "D-Right",
                "forwardButton" => "M5", "backButton" => "M4",
                _ when glyph != null => glyph.Split('_')[0],
                _ => InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice)
            };
        }

        // A legacy shortcut must not also trigger when the player gave its button a new job.
        internal static bool RemappedTo(string path)
        {
            foreach (var b in Source.FindActionMap("Player").bindings)
                if (b.overridePath == path) return true;
            return false;
        }

        internal static bool PadViewport(out Vector2 delta, out float zoom)
        {
            delta = Vector2.zero;
            zoom = 1f;
            var pad = Gamepad.current;
            if (pad == null || !UsingPad || CampaignPanel.Blocking || CampaignJourneyPopup.IsOpen ||
                CampaignInterface.Switching || CampaignControlMenu.Blocking) return false;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            delta = pad.rightStick.ReadValue() * (620f * dt);
            zoom = Mathf.Exp((pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue()) * 1.6f * dt);
            return delta.sqrMagnitude > 0 || !Mathf.Approximately(zoom, 1f);
        }

        internal static bool Submitting => Gamepad.current?.buttonSouth.wasPressedThisFrame == true ||
            Keyboard.current?.enterKey.wasPressedThisFrame == true || Mouse.current?.leftButton.wasPressedThisFrame == true;
        internal static bool Back => Gamepad.current?.buttonEast.wasPressedThisFrame == true ||
            Gamepad.current?.startButton.wasPressedThisFrame == true || Keyboard.current?.escapeKey.wasPressedThisFrame == true;
        internal static string Timing => UsingPad || RemappedTo("<Keyboard>/space") ? Prompt("Interact", DeviceType, false)
            : Prompt("Interact", DeviceType, false) + " / " + Display("<Keyboard>/space", DeviceType, false);
    }
}
