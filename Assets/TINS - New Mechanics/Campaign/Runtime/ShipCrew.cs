using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using static TINS.Campaign.UIChrome;
using Object = UnityEngine.Object;

namespace TINS.Campaign
{
    // Only device ids and equipment ids survive a trip. The run, controls and UI belong to one scene.
    internal sealed class ShipCrew : IDisposable
    {
        internal static readonly Color Tint = new(.52f, .94f, 1f);
        internal static string HostWeapon { get; private set; }
        internal static string GuestWeapon { get; private set; }
        private static int first, second;
        internal static Gamepad HostPad => InputSystem.GetDeviceById(first) as Gamepad;
        internal static Gamepad GuestPad => InputSystem.GetDeviceById(second) as Gamepad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Clear()
        {
            first = second = 0;
            HostWeapon = GuestWeapon = null;
        }

        private readonly CampaignBaseController ship;
        private readonly PlayerInputHandler primary;
        private readonly CampaignShipCats cats;
        private readonly BaseStationInteractable[] stations;
        private readonly TMP_Text line, hint;
        private readonly RectTransform bar;
        private AvenueLocalInput host, guest;
        private RunData guestRun;
        private PlayerInputHandler partner;
        private BaseStationInteractable nearest;
        private float leaveTime;
        private bool ready;
        private Gamepad soloPad;
        private InputSystemUIInputModule module;
        private InputActionAsset savedUI, ownerUI;
        private bool guestScreen;
        internal bool Joined => partner;
        internal bool Ready => ready && guest.Connected && host.Connected;
        internal CampaignProfile P1 { get; private set; }
        internal CampaignProfile P2 { get; private set; }

        internal ShipCrew(CampaignBaseController controller, PlayerInputHandler player, CampaignShipCats residents,
            BaseStationInteractable[] points, TMP_Text style)
        {
            ship = controller;
            primary = player;
            // The first Start after a scene change still belongs to the solo player.
            if (CampaignControls.UsingPad && Gamepad.all.Count == 1) soloPad = Gamepad.current;
            cats = residents;
            stations = points;
            bar = Layer(style.canvas.rootCanvas.transform, "Local crew", new Color(.035f,.025f,.085f,.92f)).rectTransform;
            Place(bar,new Vector2(.5f,0),0,58,870,90);
            line = Text(17,22,Tint);
            hint = Text(-17,19,Color.white);
            bar.gameObject.SetActive(false);
            if (GuestPad != null && (first == 0 || HostPad != null)) Join(HostPad, GuestPad);
            else Clear();
        }

        private TMP_Text Text(int y, int size, Color color)
        {
            var label = new GameObject("Crew",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(bar, false);
            Place(label.rectTransform,Center,0,y,832,34);
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.spriteAsset = CampaignControls.Icons;
            Type(label,size,true,color);
            return label;
        }

        private void Join(Gamepad owner, Gamepad joining)
        {
            first = owner?.deviceId ?? 0;
            second = joining.deviceId;
            P1 = CampaignProfile.AvenueTrial(ship.Catalog, HostWeapon ?? ship.Profile.SelectedWeaponSkillId);
            P2 = CampaignProfile.AvenueTrial(ship.Catalog, GuestWeapon ?? "");
            var hero = primary.GetComponent<Health>();
            var actor = AvenueCoop.SpawnGuest(hero, out guestRun);
            partner = actor.GetComponent<PlayerInputHandler>();
            primary.UseSeatInput(owner != null);
            host = new AvenueLocalInput(owner == null, owner);
            guest = new AvenueLocalInput(false, joining);
            primary.SetSeatDevice(host.Device);
            partner.SetSeatDevice(guest.Device);
            actor.ResetHealth();
            actor.GetComponent<SpriteRenderer>().color = Tint;
            Vector3 spawn = new Vector3(1.5f, -2.55f, primary.transform.position.z);
            if (Vector2.Distance(primary.transform.position, spawn) < 1.5f) spawn.x *= -1;
            CampaignMissionTutorial.PlacePlayerAtLanding(actor.transform, spawn);
            if (cats != null) cats.Partner = partner.transform;
            Equip(false);
            Equip(true);
            CampaignAudio.Request(CampaignCue.Forward);
        }

        internal void Equip(bool isGuest)
        {
            var player = isGuest ? partner : primary;
            var profile = isGuest ? P2 : P1;
            player.GetComponent<EnsureStartingPistol>().Equip(ship.Catalog, profile);
            HostWeapon = P1.SelectedWeaponSkillId;
            GuestWeapon = P2.SelectedWeaponSkillId;
            if (isGuest) ready = false;
        }

        private string Weapon(PlayerInputHandler actor)
        {
            var gun = actor.GetComponentInChildren<GunManager>(true);
            return gun ? actor.GetComponent<EnsureStartingPistol>().WeaponName(gun.gunData) : "";
        }

        internal void LockMenu(bool forGuest)
        {
            if (!Joined || !EventSystem.current || ownerUI) return;
            guestScreen = forGuest;
            module = EventSystem.current.GetComponent<InputSystemUIInputModule>();
            if (!module || !module.actionsAsset) return;
            savedUI = module.actionsAsset;
            ownerUI = Object.Instantiate(savedUI);
            var pad = (forGuest ? guest : host).Pad;
            ownerUI.devices = pad == null ? new InputDevice[] { Keyboard.current, Mouse.current } : new InputDevice[] { pad };
            module.actionsAsset = ownerUI;
        }

        internal void UnlockMenu()
        {
            if (module && savedUI) module.actionsAsset = savedUI;
            if (ownerUI) Object.Destroy(ownerUI);
            savedUI = ownerUI = null;
            guestScreen = false;
        }

        internal bool Back
        {
            get
            {
                if (!Joined) return CampaignControls.Back;
                var source = guestScreen ? guest : host;
                if (!source.Connected) return true;
                return source.Pad != null ? source.Pad.buttonEast.wasPressedThisFrame || source.Pad.startButton.wasPressedThisFrame :
                    Keyboard.current?.escapeKey.wasPressedThisFrame == true;
            }
        }

        internal void Tick(bool free, ref bool pause)
        {
            // Remember the controller used on the result screen and in station menus.
            if (!Joined && !free && CampaignControls.UsingPad && Gamepad.all.Count == 1)
                soloPad = Gamepad.current;
            bar.gameObject.SetActive(free && (Joined || Gamepad.all.Count > 0));
            if (!free)
            {
                if (Joined)
                {
                    primary.ApplySeatInput(default);
                    partner.ApplySeatInput(default);
                }
                return;
            }
            if (!Joined)
            {
                if (Gamepad.all.Count == 0) return;
                // Keep Start available for solo pause on the pad already driving P1.
                if (Keyboard.current?.anyKey.wasPressedThisFrame == true) soloPad = null;
                foreach (var pad in Gamepad.all)
                    if (pad.leftStick.ReadValue().sqrMagnitude > .12f || pad.dpad.IsPressed()) soloPad = pad;
                if (soloPad != null && Gamepad.all.Count == 1 && Keyboard.current?.shiftKey.isPressed != true)
                {
                    bar.gameObject.SetActive(false);
                    return;
                }
                line.text = CampaignText.Get("ship.duo.join");
                hint.text = CampaignText.Get("avenue.coop.trial");
                foreach (var pad in Gamepad.all)
                {
                    if (!pad.startButton.wasPressedThisFrame || pad == soloPad) continue;
                    var owner = Gamepad.all.Count > 1 && Keyboard.current?.shiftKey.isPressed != true ?
                        (Gamepad.all[0] == pad ? Gamepad.all[1] : Gamepad.all[0]) : null;
                    Join(owner, pad);
                    pause = false;
                    return;
                }
                return;
            }

            if (!guest.Connected || !host.Connected)
            {
                Leave();
                return;
            }
            leaveTime = guest.Pad.selectButton.isPressed ? leaveTime + Time.unscaledDeltaTime : 0f;
            if (leaveTime >= .8f || Keyboard.current?.f3Key.wasPressedThisFrame == true)
            {
                Leave();
                return;
            }
            var a = host.Read(primary.transform.position);
            var b = guest.Read(partner.transform.position);
            if (a.Tap(AvenueButtons.Pause)) pause = true;
            if (b.Tap(AvenueButtons.Pause)) ready = !ready;
            // The ship only accepts movement, aim and station interactions.
            primary.ApplySeatInput(new AvenueCommands(a.Move, a.Aim, a.Pressed & AvenueButtons.Interact, 0));
            partner.ApplySeatInput(new AvenueCommands(b.Move, b.Aim, 0, 0));
            nearest = null;
            float best = float.PositiveInfinity;
            foreach (var station in stations)
            {
                if (!station || !station.isActiveAndEnabled || !station.BelongsTo(ship)) continue;
                float d = station.DistanceSquaredTo(partner.transform.position);
                if (d <= station.InteractionRadiusSquared && d < best) { nearest = station; best = d; }
            }
            if (b.Tap(AvenueButtons.Interact) && !CampaignInterface.Switching)
            {
                if (!nearest) cats?.TryPet(partner.transform);
                else if (nearest.StationType == BaseStationType.WeaponRack) ship.ShowWeaponRack(true);
                else if (nearest.StationType == BaseStationType.MissionBoard) ready = !ready;
            }
            line.text = $"P1   {Weapon(primary)}      |      P2   {Weapon(partner)}      •      " +
                CampaignText.Get(ready ? "ship.duo.ready" : "ship.duo.prepare");
            hint.text = nearest && nearest.StationType == BaseStationType.WeaponRack ?
                "P2   " + CampaignControls.Prompt("Interact",guest.Device) + "   " + CampaignText.Get("base.controller.armory") :
                CampaignText.Get(ready ? "ship.duo.launch" : "ship.duo.controls");
        }

        internal void Depart() => AvenueCoop.QueueCrew(first != 0);

        private void Leave()
        {
            UnlockMenu();
            if (cats != null) cats.Partner = null;
            primary.ReleaseSeatInput();
            primary.GetComponent<EnsureStartingPistol>().Equip(ship.Catalog, ship.Profile);
            partner.gameObject.SetActive(false);
            Object.Destroy(partner.gameObject);
            partner = null;
            DisposeInputs();
            Clear();
            ready = false;
            leaveTime = 0;
        }

        private void DisposeInputs()
        {
            host?.Dispose();
            guest?.Dispose();
            host = guest = null;
            if (guestRun) Object.Destroy(guestRun);
        }

        public void Dispose()
        {
            UnlockMenu();
            DisposeInputs();
        }
    }
}
