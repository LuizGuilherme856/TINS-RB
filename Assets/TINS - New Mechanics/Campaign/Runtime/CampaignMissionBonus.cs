using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using static TINS.Campaign.FurnaceUpgradeCard;
using Effect = TINS.Campaign.CampaignSkillEffectType;

namespace TINS.Campaign
{
    // Lives with the mission. Never write ranks, grants, currency or purchases to the profile.
    internal sealed class CampaignMissionBonus
    {
        private readonly struct Offer
        {
            internal readonly CampaignSkill skill;
            internal readonly float amount;
            internal readonly Effect type;
            internal readonly string text;

            internal Offer(CampaignSkill skill, float amount, Effect? effect=null, string key=null)
            {
                type = effect ?? skill.effectType;
                text = key;
                this.skill = skill;
                this.amount = amount;
            }
        }

        private readonly List<Offer> pool = new();
        private readonly PlayerInputHandler player;
        private readonly Action<Effect, float> apply;
        private GameObject overlay, previousSelection;
        private readonly FurnaceUpgradeCard[] cards = new FurnaceUpgradeCard[3];
        private FurnaceUpgradeCard pointer;
        private GameObject focusedCard;
        private int promptRevision, count, closedFrame = -1;
        private float previousScale, nextChoiceAt, openingAt;
        private double readyAt, closeAt;
        private bool keyboardFocus;
        private readonly bool[] held = new bool[3];
        internal bool Blocking => overlay || closedFrame == Time.frameCount;

        internal CampaignMissionBonus(CampaignCatalog catalog, bool hasFlash, PlayerInputHandler player,
            Action<Effect, float> apply)
        {
            this.player = player;
            this.apply = apply;
            Add(Effect.GunDamage, .35f);
            Add(Effect.DoubleTap, .35f);
            Add(Effect.MovementSpeed, .20f);
            Add(Effect.CrystalMagnet, 2f);
            Extra(Effect.Ricochet,1,Effect.DoubleTap,"ricochet");
            Extra(Effect.Overdrive,.4f,Effect.GunDamage,"overdrive");
            if (hasFlash)
            {
                Add(Effect.FlashDuration, .50f);
                Add(Effect.FlashConePush, 8f);
                Extra(Effect.Supernova,1,Effect.FlashArea,"supernova");
            }

            void Extra(Effect effect, float amount, Effect image, string key)
            {
                var icon = Array.Find(catalog.skills,s=>s && s.effectType==image);
                if(icon)pool.Add(new Offer(icon,amount,effect,"bonus."+key));
            }

            void Add(Effect effect, float amount)
            {
                var skill = Array.Find(catalog.skills, s => s && s.effectType == effect);
                if (skill) pool.Add(new Offer(skill, amount));
            }
        }

        internal void Tick(float progress)
        {
            if (overlay)
            {
                Time.timeScale = 0f;
                double now = Time.unscaledTimeAsDouble;
                if (closeAt > 0)
                {
                    foreach (var card in cards) card.Draw(now, false);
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
            if (count >= 2 || pool.Count < 3 || progress < (count + 1) * .33f ||
                progress >= 1f || Time.time < nextChoiceAt || Time.timeScale < .99f ||
                !player || !player.MovementInputEnabled || player.PauseInputBlocked || CampaignJourneyPopup.IsOpen)
                return;

            if (openingAt <= 0f)
            {
                openingAt = Time.time + .36f;
                CampaignMissionRuntime.Active?.DefenseCore?.GetComponent<TowerCrystalDeposit>()?.SignalUpgrade();
                return;
            }
            if (Time.time < openingAt) return;
            // Sample without replacement. Only the chosen card leaves the pool.
            for (int i = 0; i < 3; i++)
            {
                int j = UnityEngine.Random.Range(i, pool.Count);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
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
        private bool Pick(int index)
        {
            double now = Time.unscaledTimeAsDouble;
            if (!overlay || now < readyAt || closeAt > 0) return false;

            // Latch before changing any selectable: focus callbacks can run synchronously.
            var layout = FurnaceCardLayout.Current;
            closeAt = now + layout.clips.escolha.quadros * layout.Step;
            for (int i = 0; i < cards.Length; i++) cards[i].Confirm(now, i == index);
            var offer = pool[index];
            pool.RemoveAt(index);
            count++;
            nextChoiceAt = Time.time + 1.5f;
            apply(offer.type, offer.amount);
            return true;
        }

        internal void Close()
        {
            if (!overlay) return;
            closedFrame = Time.frameCount;
            overlay.SetActive(false);
            UnityEngine.Object.Destroy(overlay);
            overlay = null;
            closeAt = 0;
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
            overlay.GetComponent<Image>().color = new Color(.025f, .016f, .08f, .84f);
            var root = overlay.transform;
            Picture(root, "Stars", 0, 0, 640, 360).texture = Resources.Load<Texture2D>(FurnaceCardLayout.Path + "particulas");
            var ornament = Resources.Load<Texture2D>(FurnaceCardLayout.Path + "cabecalho");
            Picture(root, "Crown", .5f, 150.5f, ornament.width, ornament.height).texture = ornament;
            Label(root, "Progress", $"{(count + 1) * 33}%", -41, 151, 34, 18, 16, Mint);
            Label(root, "Stage", $"{count + 1} / 2", 41, 151, 34, 18, 16, Mint);
            var title = Label(root, "Title", CampaignText.Get("mission.bonus.title"), 0, 120, 572, 36, 32, Color.white);
            title.enableVertexGradient = true;
            title.colorGradient = new TMPro.VertexGradient(new Color32(255,242,176,255), new Color32(255,242,176,255),
                new Color32(255,177,80,255), new Color32(255,177,80,255));
            Label(root, "Subtitle", CampaignText.Get("mission.bonus.choose"), 0, 96, 568, 21, 16,
                new Color32(232,228,255,255));

            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                Offer offer = pool[i];
                var name = offer.text == null ? offer.skill.DisplayName : CampaignText.Get(offer.text);
                var effect = offer.text == null ? CampaignSkillTreeView.FormatEffectValue(offer.skill, offer.amount, 0)
                    : CampaignText.Get(offer.text + ".info");
                cards[i] = Create(root, i, offer.text ?? offer.skill.id, name, effect, offer.skill.icon, Point);
                cards[i].Button.onClick.AddListener(() =>
                {
                    if (Pick(index)) CampaignAudio.Request(CampaignCue.Forward);
                });
            }

            double now = Time.unscaledTimeAsDouble;
            readyAt = now + layout.Arrival;
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].Button.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnLeft = cards[(i + 2) % 3].Button, selectOnRight = cards[(i + 1) % 3].Button };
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
                selected = cards[1].gameObject;
                events.SetSelectedGameObject(selected);
            }
            bool refresh = promptRevision != CampaignControls.Revision || focusedCard != selected;
            focusedCard = selected;
            promptRevision = CampaignControls.Revision;
            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                bool active = card.gameObject == selected;
                bool focused = pad || keyboardFocus ? active : card == pointer && card.UnderPointer;
                card.Draw(now, ready && focused);
                if (refresh)
                    card.SetShortcut(pad ? (active ? CampaignControls.SubmitIcon : "") : (i + 1).ToString());
            }
        }
    }
}
