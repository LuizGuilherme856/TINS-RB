using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TINS.Campaign
{
    // One mission owns the simulation, objectives and transitions for both seats.
    [DefaultExecutionOrder(-50)]
    internal sealed class AvenueCoop : MonoBehaviour
    {
        internal const string Scene = "Velaria - Avenida";
        private static bool queued, twoPads;
        private CampaignMissionRuntime mission;
        private RunData guestRun;
        private CampaignFlashHUD guestFlash;
        private AvenueHud hud;
        private AvenueLink link;
        private Seat host, guest;
        private bool waiting;
        private float resumeScale;
        private const float RescueDistance = 2.6f, RescueSeconds = 1.25f;
        internal Health Guest => guest.Health;
        internal bool WaitingForHost => link == null || !link.Connected || link.Paused;
        internal Rigidbody2D GuestBody => guest.Body;
        internal BlueCrystalInventory GuestInventory => guest.Bag;
        internal Vector3 Focus => (host.Body.transform.position + guest.Body.transform.position) * .5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetQueue() => queued = twoPads = false;

        internal static bool TryLaunch()
        {
            var keys = Keyboard.current;
            bool shortcut = keys?.f2Key.wasPressedThisFrame == true;
            if (!shortcut && Gamepad.all.Count >= 2)
                foreach (var pad in Gamepad.all)
                    if (pad.leftStickButton.isPressed && pad.rightStickButton.isPressed &&
                        (pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame))
                        shortcut = true;
            if (!shortcut || CampaignMissionVignette.IsLoading || CampaignInterface.Switching ||
                !Application.CanStreamedLevelBeLoaded(Scene)) return false;
            twoPads = keys?.shiftKey.isPressed != true && Gamepad.all.Count >= 2;
            queued = true;
            CampaignTravel.QueueMission("velaria");
            CampaignMissionVignette.LoadScene(Scene);
            return true;
        }

        internal static void QueueCrew(bool controllers)
        {
            twoPads = controllers;
            queued = true;
            CampaignTravel.QueueMission("velaria");
        }

        internal static bool ConsumeLaunch(string scene)
        {
            bool start = queued && scene == Scene;
            queued = false;
            return start;
        }

        internal void QueueRetry() => queued = true;

        private sealed class Seat
        {
            internal readonly Health Health;
            internal readonly PlayerInputHandler Input;
            internal readonly BlueCrystalInventory Bag;
            internal readonly Rigidbody2D Body;
            internal readonly GunManager Weapon;
            internal readonly IAvenueInput Source;
            internal readonly SpriteRenderer Sprite;
            internal readonly Color Tint;
            internal bool Down, Suppress = true;
            internal float Rescue;
            internal bool Alive => Health.IsAlive();

            internal Seat(Health actor, IAvenueInput source, Color tint)
            {
                Health = actor;
                Source = source;
                Input = actor.GetComponent<PlayerInputHandler>();
                Bag = actor.GetComponent<BlueCrystalInventory>();
                Body = actor.GetComponent<Rigidbody2D>();
                Weapon = actor.GetComponentInChildren<GunManager>(true);
                Sprite = actor.GetComponent<SpriteRenderer>();
                Sprite.color = Tint = tint;
                if (source is AvenueLocalInput local) Input.SetSeatDevice(local.Device);
            }

            internal void CheckDown()
            {
                if (Alive || Down) return;
                Down = true;
                Input.ApplySeatInput(default);
                Weapon.StopShooting();
                Health.GetComponent<PlayerMovement>().StopImmediately();
                Body.simulated = false;
                Sprite.color = Tint * new Color(.55f, .55f, .65f, 1);
            }

            internal void Revive()
            {
                Down = false;
                Rescue = 0;
                Health.invulnerable = false;
                Health.ResetHealth();
                Health.SetCurrentHealth(Mathf.Max(1, Mathf.Ceil(Health.GetCurrentHealth() * .5f)));
                Health.SetInvulnerableTime(2f);
                Health.UpdateHealth();
                Sprite.color = Tint;
                Body.simulated = true;
            }
        }

        internal static Health SpawnGuest(Health primary, out RunData guestRun)
        {
            // Copy the authored hierarchy while inactive. Isolate the run and replace the
            // two automatic device listeners before enabling any guest behaviour.
            var staging = new GameObject("Avenue P2 staging");
            staging.SetActive(false);
            var actor = Instantiate(primary, staging.transform, false);
            actor.name = "Isaac P2";
            foreach (var listener in actor.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            guestRun = actor.GetComponent<RunDataManager>().CreateGuestRun();
            actor.GetComponent<PlayerInputHandler>().UseSeatInput(true);
            actor.transform.SetParent(primary.transform.parent, false);
            Destroy(staging);
            foreach (var first in primary.GetComponentsInChildren<Collider2D>())
                foreach (var second in actor.GetComponentsInChildren<Collider2D>())
                    Physics2D.IgnoreCollision(first, second);
            return actor;
        }

        internal void Initialize(CampaignMissionRuntime owner, Health primary, TMP_Text style)
        {
            mission = owner;
            var actor = SpawnGuest(primary, out guestRun);
            primary.GetComponent<PlayerInputHandler>().UseSeatInput(twoPads);
            var pads = Gamepad.all;
            var first = ShipCrew.HostPad ?? (twoPads && pads.Count > 0 ? pads[0] : null);
            var second = ShipCrew.GuestPad;
            foreach (var pad in pads)
                if (second == null && pad != first) second = pad;
            host = new Seat(primary, new AvenueLocalInput(!twoPads, first), Color.white);
            if (AvenueLink.Enabled) link = new AvenueLink(owner, primary, actor);
            guest = new Seat(actor, link != null ? (IAvenueInput)link : new AvenueLocalInput(false, second), ShipCrew.Tint);
            hud = AvenueHud.Create(style);
            guest.Input.OnInteract += GuestInteract;
        }

        private void GuestInteract() => mission.InteractAsGuest(Guest.transform.position);

        internal void BindFlash(CampaignFlashHUD original)
        {
            if (!original) return;
            guestFlash = Instantiate(original, original.transform.parent);
            guestFlash.Bind(Guest.GetComponent<BeamMeleeUsesManager>());
        }

        internal void Land(CampaignCatalog catalog, CampaignProfile profile)
        {
            CampaignMissionTutorial.PlacePlayerAtLanding(Guest.transform, host.Health.transform.position + Vector3.right * 1.65f);
            var loadout = ShipCrew.GuestWeapon == null ? profile : CampaignProfile.AvenueTrial(catalog, ShipCrew.GuestWeapon);
            Guest.GetComponent<EnsureStartingPistol>().Equip(catalog, loadout);
            Guest.ResetHealth();
            Guest.GetComponent<PlayerMovement>().StopImmediately();
        }

        internal void UpdateBonus(CampaignSkillEffectType type, float total)
        {
            if (type == CampaignSkillEffectType.MovementSpeed)
                Guest.GetComponent<PlayerMovement>().SetCampaignSpeedMultiplier(1f + total);
            if (type == CampaignSkillEffectType.FlashDuration)
                Guest.GetComponent<BeamMeleeAttack>().SetCampaignDurationMultiplier(1f + total);
        }

        internal BlueCrystalInventory NearestCollector(Vector2 position)
        {
            if (!host.Alive) return guest.Alive ? guest.Bag : null;
            return guest.Alive && (guest.Body.position - position).sqrMagnitude <
                (host.Body.position - position).sqrMagnitude ? guest.Bag : host.Bag;
        }

        private bool guestNext;
        internal BlueCrystalInventory NextDelivery(Vector2 point, float radius)
        {
            bool CanDeliver(Seat seat) => seat.Alive && seat.Bag.Count > 0 && (seat.Body.position - point).sqrMagnitude <= radius * radius;
            bool first = CanDeliver(host), second = CanDeliver(guest);
            if (!first && !second) return null;
            bool useGuest = second && (!first || guestNext);
            guestNext = !useGuest;
            return useGuest ? guest.Bag : host.Bag;
        }

        // Only stop the player moving away. Dragging a stationary partner can pull them through buildings.
        internal void KeepInFrame(Camera camera)
        {
            if (!camera || !camera.orthographic || !host.Body || !guest.Body) return;
            Vector2 half = new Vector2(camera.aspect, 1f) * camera.orthographicSize;
            Vector2 separation = guest.Body.position - host.Body.position;
            Limit(Vector2.right, separation.x, half.x * 1.55f);
            Limit(Vector2.up, separation.y, half.y * 1.45f);
        }

        private void Limit(Vector2 axis, float separation, float span)
        {
            float excess = Mathf.Abs(separation) - span;
            if (excess <= 0) return;
            axis *= Mathf.Sign(separation);
            float a = host.Alive ? Mathf.Max(0f, -Vector2.Dot(host.Body.linearVelocity, axis)) : 0f;
            float b = guest.Alive ? Mathf.Max(0f, Vector2.Dot(guest.Body.linearVelocity, axis)) : 0f;
            float share = a + b > .001f ? a / (a + b) : !host.Alive ? 0f : !guest.Alive ? 1f : .5f;
            if (host.Alive && share > 0f) Correct(host.Body, axis, a, excess * share);
            if (guest.Alive && share < 1f) Correct(guest.Body, -axis, b, excess * (1f - share));
        }

        private static void Correct(Rigidbody2D body, Vector2 toward, float outward, float excess)
        {
            Vector2 position = body.position + toward * excess;
            // The pixel camera reads transforms before the next physics step.
            body.transform.position = new Vector3(position.x, position.y, body.transform.position.z);
            body.position = position;
            body.linearVelocity += toward * outward;
        }

        internal bool AtBeacon(Vector2 point, float radius) => (guest.Body.position - point).sqrMagnitude <= radius * radius;

        internal void Resolve(bool success)
        {
            if (success && !host.Alive) host.Revive();
            if (success && !guest.Alive) guest.Revive();
            guest.Input.SetCanMove(false);
            Guest.SetInvulnerableTime(float.PositiveInfinity);
            Guest.GetComponent<BeamMeleeUsesManager>().enabled = false;
            foreach (var reload in Guest.GetComponentsInChildren<HandleReload>(true)) reload.StopReloadAudio();
        }

        internal void Board()
        {
            guest.Input.SetCanMove(false);
            if (guestFlash) guestFlash.gameObject.SetActive(false);
            hud.Hide();
        }

        private static void Recover(Seat seat, Seat partner)
        {
            if (seat.Source is not AvenueLocalInput local) return;
            if (local.Connected) return;
            var reserved = (partner.Source as AvenueLocalInput)?.Pad;
            foreach (var pad in Gamepad.all)
                if (pad.enabled && pad != reserved)
                {
                    local.Pair(pad);
                    seat.Input.SetSeatDevice(local.Device);
                    return;
                }
        }

        private void Update()
        {
            link?.Poll();
            if (AvenueLink.Viewer || !mission || mission.Boarding || CampaignMissionVignette.IsLoading) return;
            if (mission.IsResolved && !mission.AwaitingExtraction) { hud.Hide(); return; }
            host.CheckDown();
            guest.CheckDown();
            Recover(host, guest);
            Recover(guest, host);
            bool connected = (AvenueLink.Probe || host.Source.Connected) && guest.Source.Connected;
            if (!connected && !waiting && Time.timeScale > 0f)
            {
                resumeScale = Time.timeScale;
                waiting = true;
                Time.timeScale = 0f;
            }
            if (waiting)
            {
                if (connected || Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                {
                    EndWait();
                    if (!connected) mission.ExitPause(CampaignMissionRuntime.PauseExit.Base);
                }
                else Time.timeScale = 0f;
                StopInput();
                return;
            }

            var a = AvenueLink.Probe ? default : host.Source.Read(host.Body.position);
            var b = guest.Source.Read(guest.Body.position);
            if (Time.timeScale > 0f && (a.Tap(AvenueButtons.Pause) || b.Tap(AvenueButtons.Pause)))
                mission.TryRequestPause(host.Input);
            if (Time.timeScale <= 0f || mission.ChoosingBonus || CampaignJourneyPopup.IsOpen || !host.Input.MovementInputEnabled)
            {
                StopInput();
                return;
            }
            if (mission.AwaitingExtraction)
            {
                guest.Input.SetCanMove(true);
                a = new AvenueCommands(a.Move, a.Aim, 0, 0);
                b = new AvenueCommands(b.Move, b.Aim, 0, 0);
            }
            Apply(host, guest, a);
            Apply(guest, host, b);
        }

        private void StopInput()
        {
            host.Suppress = guest.Suppress = true;
            host.Input.ApplySeatInput(default);
            guest.Input.ApplySeatInput(default);
        }

        internal float RescueProgress => Mathf.Max(host.Rescue, guest.Rescue);
        private bool InReach => (host.Body.position - guest.Body.position).sqrMagnitude <= RescueDistance * RescueDistance;

        private void Apply(Seat seat, Seat other, AvenueCommands command)
        {
            if (!seat.Alive) return;
            if (seat.Suppress)
            {
                seat.Suppress = command.Held != 0;
                command = new AvenueCommands(command.Move, command.Aim, 0, 0);
            }
            if (!other.Alive)
            {
                if (InReach && command.Hold(AvenueButtons.Interact))
                {
                    seat.Input.ApplySeatInput(default);
                    other.Rescue += Time.deltaTime / RescueSeconds;
                    if (other.Rescue >= 1f) other.Revive();
                    return;
                }
                other.Rescue = 0;
            }
            seat.Input.ApplySeatInput(command);
        }

        private void LateUpdate()
        {
            link?.Tick();
            if (!mission || mission.Boarding || (mission.IsResolved && !mission.AwaitingExtraction)) return;
            if (AvenueLink.Viewer)
            {
                hud.Show(host.Health, guest.Health, host.Weapon, guest.Weapon, link.State.FirstBag, link.State.SecondBag,
                    InReach, link.State.Rescue, !link.Connected, link.State.Extracting);
                return;
            }
            hud.Show(host.Health, guest.Health, host.Weapon, guest.Weapon, host.Bag.Count, guest.Bag.Count,
                InReach, Mathf.Max(host.Rescue, guest.Rescue), waiting, mission.AwaitingExtraction);
        }

        private void EndWait()
        {
            if (waiting && !CampaignMissionVignette.IsLoading) Time.timeScale = resumeScale;
            waiting = false;
        }

        private void OnDestroy()
        {
            EndWait();
            host?.Source.Dispose();
            if (guest != null && guest.Input) guest.Input.OnInteract -= GuestInteract;
            guest?.Source.Dispose();
            if (guestRun) Destroy(guestRun);
        }
    }
}
