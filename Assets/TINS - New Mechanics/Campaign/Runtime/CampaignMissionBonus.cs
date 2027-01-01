using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using static TINS.Campaign.FurnaceUpgradeCard;
using TMPro;

namespace TINS.Campaign
{
    // Lives with the mission. Never write ranks, grants, currency or purchases to the profile.
    internal sealed class CampaignMissionBonus
    {
        private readonly List<MissionUpgrade> pool = new();
        private readonly PlayerInputHandler player;
        private readonly Action<MissionUpgradeEffect> apply;
        private readonly Func<UpgradeTarget, Vector3> destination;
        private CanvasGroup backdrop;
        private TMP_Text subtitle;
        private int highlighted = -1;
        private MissionUpgradeFlight flight;
        private double launchAt;
        private bool launched;
        private GameObject overlay, previousSelection;
        private readonly FurnaceUpgradeCard[] cards;
        internal readonly MissionUpgradeCatalog Settings;
        private FurnaceUpgradeCard pointer;
        private GameObject focusedCard;
        private int promptRevision, count, closedFrame = -1;
        private float previousScale, nextChoiceAt, openingAt;
        private double readyAt, closeAt;
        private bool keyboardFocus;
        private readonly bool[] held = new bool[3];
        internal bool Blocking => overlay || closedFrame == Time.frameCount;

        internal CampaignMissionBonus(MissionUpgradeCatalog catalog, bool hasFlash, PlayerInputHandler player,
            Action<MissionUpgradeEffect> apply, Func<UpgradeTarget, Vector3> destination)
        {
            Settings = catalog;
            cards = new FurnaceUpgradeCard[catalog ? Mathf.Clamp(catalog.cardsPerOffer, 1, 3) : 0];
            this.player = player;
            this.apply = apply;
            this.destination = destination;
            var effects = new HashSet<MissionUpgradeEffect>();
            if (!catalog || catalog.entries == null) return;
            foreach (var item in catalog.entries)
            {
                if (item == null || string.IsNullOrEmpty(item.id) || (item.requiresFlash && !hasFlash)) continue;
                if (effects.Add(item.effect)) pool.Add(item);
            }
        }

        private void Deal()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
            using var stream = LabRandom.Cards.Enter();
#endif
            // Shuffle without replacement. When both targets are available offer at least one of each.
            for (int i = 0; i < pool.Count - 1; i++)
            {
                int j = UnityEngine.Random.Range(i, pool.Count);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            if (cards.Length < 2) return;
            for (int i = 1; i < cards.Length; i++)
                if (pool[i].target != pool[0].target) return;
            int other = pool.FindIndex(cards.Length, item => item.target != pool[0].target);
            if (other < 0) return;
            int slot = UnityEngine.Random.Range(0, cards.Length);
            (pool[slot], pool[other]) = (pool[other], pool[slot]);
        }

        private float offerProgress;

        internal static bool ReachedOffer(int index, float target, float progress, int delivered, int firstOfferSouls)
            => progress >= target || (index == 0 && firstOfferSouls > 0 && delivered >= firstOfferSouls);

        internal void Tick(float progress, int delivered = 0, int firstOfferSouls = 0)
        {
            if (overlay)
            {
                Time.timeScale = 0f;
                double now = MissionTime.Now;
                if (closeAt > 0)
                {
                    // Clamp the final confirmation pose even if a slow frame crossed the launch.
                    if (!launched)
                    {
                        foreach (var card in cards) card.Draw(Math.Min(now, launchAt), false);
                        launched = now >= launchAt;
                    }
                    if (launched) flight.Draw(now);
                    if (now >= closeAt)
                    {
                        Close();
                        CampaignMissionRuntime.Active?.ResumeAfterUpgrade();
                    }
                    return;
                }
                if (now >= readyAt && openingAt > 0f)
                {
                    openingAt = 0f;
                    foreach (var card in cards) card.Button.interactable = true;
                    EventSystem.current?.SetSelectedGameObject(cards[1].gameObject);
                }
                UpdateCards(now);
                ReadShortcuts(now >= readyAt);
                return;
            }
            if (!Settings || Settings.offerProgress == null || count >= Settings.offerProgress.Length ||
                pool.Count < cards.Length || !ReachedOffer(count, Settings.offerProgress[count], progress, delivered, firstOfferSouls) ||
                progress >= 1f || Time.time < nextChoiceAt || Time.timeScale < .99f ||
                !player || !player.MovementInputEnabled || player.PauseInputBlocked || CampaignJourneyPopup.IsOpen)
                return;

            if (openingAt <= 0f)
            {
                offerProgress = Mathf.Min(progress, Settings.offerProgress[count]);
                openingAt = Time.time + .36f;
                CampaignMissionRuntime.Active?.DefenseCore?.GetComponent<TowerCrystalDeposit>()?.SignalUpgrade();
                return;
            }
            if (Time.time < openingAt) return;
            Deal();
            previousScale = Time.timeScale;
            previousSelection = EventSystem.current?.currentSelectedGameObject;
            Build();
            player.SetCanMove(false);
            player.SetPauseInputBlocked(true);
            Time.timeScale = 0f;
            CampaignAudio.Play(CampaignSound.Repulsion, .26f, pitch: .82f);
            CampaignAudio.Play(CampaignSound.UpgradeReady, .58f, pitch: 1.12f, replacesClick: true);
        }

#if TINS_AUTOMATED
        internal void VerifyPick()=>Pick(0);
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
        internal IReadOnlyList<MissionUpgrade> Displayed => pool;
        internal int OfferCount => cards.Length;
        internal bool CanDecide => overlay && MissionTime.Now >= readyAt && closeAt <= 0;
        internal bool Accept(int index) => Pick(index);
#endif
        private bool Pick(int index)
        {
            double now = MissionTime.Now;
            if (index < 0 || index >= cards.Length || !overlay || now < readyAt || closeAt > 0) return false;

            // Latch before changing any selectable: focus callbacks can run synchronously.
            var layout = FurnaceCardLayout.Current;
            launchAt = now + layout.clips.escolha.quadros * layout.Step;
            closeAt = launchAt + layout.transferencia.quadros * layout.transferencia.Step;
            for (int i = 0; i < cards.Length; i++) cards[i].Confirm(now, i == index);
            var offer = pool[index];
            flight = new MissionUpgradeFlight(backdrop, cards[index], offer, destination, launchAt);
            pool.RemoveAt(index);
            count++;
            nextChoiceAt = Time.time + Settings.minimumChoiceInterval;
            apply(offer.effect);
            return true;
        }

        internal void Close()
        {
            if (!overlay) return;
            closedFrame = Time.frameCount;
            overlay.SetActive(false);
            UnityEngine.Object.Destroy(overlay);
            overlay = null;
            closeAt = launchAt = 0;
            flight = null;
            launched = false;
            backdrop = null;
            subtitle = null;
            highlighted = -1;
            pointer = null;
            focusedCard = null;
            Array.Clear(cards, 0, cards.Length);
            Time.timeScale = previousScale;
            if (player)
            {
                player.SetCanMove(true);
                player.SetPauseInputBlocked(false);
            }
            EventSystem.current?.SetSelectedGameObject(previousSelection && previousSelection.activeInHierarchy
                ? previousSelection : null);
        }

        private void Build()
        {
            overlay = new GameObject("Furnace upgrades", typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(Image));
            overlay.transform.SetParent(player.transform.root, false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32400;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var layout = FurnaceCardLayout.Current;
            scaler.referenceResolution = new Vector2(layout.tela[0], layout.tela[1]);
            overlay.GetComponent<Image>().color = Color.clear;
            var shade = UIChrome.Layer(overlay.transform, "Backdrop", new Color(.025f, .016f, .08f, .84f));
            backdrop = shade.gameObject.AddComponent<CanvasGroup>();
            var root = shade.transform;
            Picture(root, "Stars", 0, 0, 640, 360).texture = Resources.Load<Texture2D>(FurnaceCardLayout.Path + "particulas");
            var ornament = Resources.Load<Texture2D>(FurnaceCardLayout.Path + "cabecalho");
            Picture(root, "Crown", .5f, 150.5f, ornament.width, ornament.height).texture = ornament;
            Label(root, "Progress", $"{Mathf.RoundToInt(100f * offerProgress)}%", -41, 151, 34, 18, 16, Mint);
            Label(root, "Stage", $"{count + 1} / 2", 41, 151, 34, 18, 16, Mint);
            var title = Label(root, "Title", CampaignText.Get("upgrade.title"), 0, 120, 572, 36, 32, Color.white);
            title.enableVertexGradient = true;
            title.colorGradient = new TMPro.VertexGradient(new Color32(255,242,176,255), new Color32(255,242,176,255),
                new Color32(255,177,80,255), new Color32(255,177,80,255));
            subtitle = Label(root, "Subtitle", CampaignText.Get("upgrade.duration"), 0, 96, 568, 21, 16,
                new Color32(232,228,255,255));

            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                MissionUpgrade offer = pool[i];
                cards[i] = Create(overlay.transform, i, cards.Length, offer.id, offer.Title, offer.Description(Settings), Point);
                cards[i].Button.onClick.AddListener(() =>
                {
                    if (Pick(index)) CampaignAudio.Request(CampaignCue.Forward);
                });
            }

            double now = MissionTime.Now;
            readyAt = now + layout.Arrival;
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].Button.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnLeft = cards[(i + cards.Length - 1) % cards.Length].Button, selectOnRight = cards[(i + 1) % cards.Length].Button };
                cards[i].Begin(now + layout.Step * layout.atrasoFrames * i);
            }
            EventSystem.current?.SetSelectedGameObject(null);
            keyboardFocus = false;
            promptRevision = -1;
            UpdateCards(now);
            ReadShortcuts(false);
        }

        private void ReadShortcuts(bool ready)
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            // Sample during the entrance too. A held key must not buy a card at unlock.
            if (Pressed(keys.digit1Key, 0)) Pick(0);
            else if (Pressed(keys.digit2Key, 1)) Pick(1);
            else if (Pressed(keys.digit3Key, 2)) Pick(2);

            bool Pressed(KeyControl key, int index)
            {
                bool down = key.isPressed;
                bool edge = key.wasPressedThisFrame || (down && !held[index]);
                held[index] = down;
                return ready && edge;
            }
        }

        private void Point(FurnaceUpgradeCard card)
        {
            keyboardFocus = !card;
            pointer = card;
        }

        private void UpdateCards(double now)
        {
            bool ready = now >= readyAt;
            bool pad = CampaignControls.UsingPad;
            var events = EventSystem.current;
            var selected = events?.currentSelectedGameObject;
            if (ready && !pad && !keyboardFocus && pointer && pointer.UnderPointer && events &&
                selected != pointer.gameObject)
            {
                selected = pointer.gameObject;
                events.SetSelectedGameObject(selected);
            }
            if (ready && pad && events && (!selected || !selected.activeInHierarchy ||
                !selected.transform.IsChildOf(overlay.transform)))
            {
                selected = cards[cards.Length / 2].gameObject;
                events.SetSelectedGameObject(selected);
            }
            bool refresh = promptRevision != CampaignControls.Revision || focusedCard != selected;
            focusedCard = selected;
            promptRevision = CampaignControls.Revision;
            int hover = -1;
            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                bool active = card.gameObject == selected;
                bool focused = pad || keyboardFocus ? active : card == pointer && card.UnderPointer;
                if (ready && focused) hover = i;
                card.Draw(now, ready && focused);
                if (refresh)
                    card.SetShortcut(pad ? (active ? CampaignControls.SubmitIcon : "") : (i + 1).ToString());
            }
            if (highlighted == hover) return;
            highlighted = hover;
            subtitle.text = CampaignText.Get(hover < 0 ? "upgrade.duration" :
                pool[hover].target == UpgradeTarget.Player ? "upgrade.player" : "upgrade.furnace");
        }
    }
}
