using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TINS.Campaign
{
    // The simulation consumes one frame per seat. A future network source can replay
    // ordered button edges without exposing devices, Unity objects or client positions.
    [Flags]
    internal enum AvenueButtons : byte { Fire = 1, Flash = 2, Dash = 4, Reload = 8, Interact = 16, Pause = 32 }

    internal readonly struct AvenueCommands
    {
        internal readonly Vector2 Move, Aim;
        internal readonly AvenueButtons Pressed, Held;
        internal AvenueCommands(Vector2 move, Vector2 aim, AvenueButtons pressed, AvenueButtons held)
        {
            Move = Vector2.ClampMagnitude(move, 1f);
            Aim = aim.normalized;
            Pressed = pressed;
            Held = held;
        }
        internal bool Tap(AvenueButtons button) => (Pressed & button) != 0;
        internal bool Hold(AvenueButtons button) => (Held & button) != 0;
    }

    internal interface IAvenueInput : IDisposable
    {
        bool Connected { get; }
        AvenueCommands Read(Vector2 origin);
    }

    internal sealed class AvenueLocalInput : IAvenueInput
    {
        private readonly InputActionAsset asset;
        private readonly InputActionMap map;
        private readonly InputAction move, aim, fire, flash, dash, reload, interact, pause;
        private readonly bool desktop;
        internal Gamepad Pad { get; private set; }
        internal InputPromptDeviceType Device => desktop ? InputPromptDeviceType.KeyboardMouse :
            Pad == null ? InputPromptDeviceType.GenericGamepad : CampaignControls.Detect(Pad);
        public bool Connected => desktop ? Keyboard.current != null && Mouse.current != null :
            Pad != null && Pad.added && Pad.enabled;

        internal AvenueLocalInput(bool keyboard, Gamepad pad)
        {
            desktop = keyboard;
            asset = UnityEngine.Object.Instantiate(CampaignControls.Source);
            CampaignControls.ApplySaved(asset);
            map = asset.FindActionMap("Player", true);
            move = map["Move"];
            aim = map["Aim"];
            fire = map["Fire"];
            flash = map["Flash"];
            dash = map["Dash"];
            reload = map["Reload"];
            interact = map["Interact"];
            pause = map["Pause"];
            Pair(pad);
        }

        internal void Pair(Gamepad pad)
        {
            map.Disable();
            Pad = pad;
            if (!Connected) return;
            map.devices = desktop ? new InputDevice[] { Keyboard.current, Mouse.current } : new InputDevice[] { pad };
            map.Enable();
        }

        public AvenueCommands Read(Vector2 origin)
        {
            if (!Connected) return default;
            AvenueButtons taps = 0, holds = 0;
            if (fire.WasPressedThisFrame()) taps |= AvenueButtons.Fire;
            if (fire.IsPressed()) holds |= AvenueButtons.Fire;
            if (flash.WasPressedThisFrame()) taps |= AvenueButtons.Flash;
            if (dash.WasPressedThisFrame()) taps |= AvenueButtons.Dash;
            if (reload.WasPressedThisFrame()) taps |= AvenueButtons.Reload;
            if (interact.WasPressedThisFrame()) taps |= AvenueButtons.Interact;
            if (interact.IsPressed()) holds |= AvenueButtons.Interact;
            if (pause.WasPressedThisFrame()) taps |= AvenueButtons.Pause;
            Vector2 direction = aim.ReadValue<Vector2>();
            if (desktop && Camera.main)
                direction = Mouse.current.position.ReadValue() - (Vector2)Camera.main.WorldToScreenPoint(origin);
            return new AvenueCommands(move.ReadValue<Vector2>(), direction.sqrMagnitude > .04f ? direction : Vector2.zero, taps, holds);
        }

        public void Dispose()
        {
            map.Disable();
            UnityEngine.Object.Destroy(asset);
        }
    }
}
