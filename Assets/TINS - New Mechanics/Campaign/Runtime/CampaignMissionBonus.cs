using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;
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
        private readonly TMP_Text[] shortcuts = new TMP_Text[3];
        private int promptRevision = -1;
        private GameObject focusedCard;
        private int count, closedFrame = -1;
        private float previousScale, readyAt, nextChoiceAt, openingAt;
        private readonly RectTransform[] cards = new RectTransform[3];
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
                RefreshShortcuts();
                float arrival = Mathf.Clamp01(1f - (readyAt - Time.unscaledTime) / .38f);
                for (int i = 0; i < cards.Length; i++)
                    if (cards[i] && arrival < 1f)
                        cards[i].localScale = Vector3.one * Mathf.LerpUnclamped(1.22f, 1f,
                            1f - Mathf.Pow(1f - arrival, 3f) + .06f * Mathf.Sin(arrival * Mathf.PI));
                if (arrival < 1f) return;
                if (openingAt > 0f)
                {
                    foreach (var card in cards) if (card) card.localScale = Vector3.one;
                    openingAt = 0f;
                }
                var keys = Keyboard.current;
                if (keys == null) return;
                if (keys.digit1Key.wasPressedThisFrame) Pick(0);
                else if (keys.digit2Key.wasPressedThisFrame) Pick(1);
                else if (keys.digit3Key.wasPressedThisFrame) Pick(2);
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
            readyAt = Time.unscaledTime + .38f;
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
        private void Pick(int index)
        {
            if (!overlay || Time.unscaledTime < readyAt) return;
            var offer = pool[index];
            pool.RemoveAt(index);
            count++;
            nextChoiceAt = Time.time + 1.5f;
            apply(offer.type, offer.amount);
            Close();
            CampaignMissionRuntime.Active?.ResumeAfterUpgrade();
        }

        internal void Close()
        {
            if (!overlay) return;
            closedFrame = Time.frameCount;
            overlay.SetActive(false);
            UnityEngine.Object.Destroy(overlay);
            overlay = null;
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
            scaler.referenceResolution = new Vector2(1280, 720);
            overlay.GetComponent<Image>().color = new Color(.025f, .016f, .06f, .84f);
            var root = overlay.transform;
            Label(root, "Stage", $"{(count + 1) * 33}%     ·     {count + 1} / 2", 213, 440, 32, 22, T.light);
            Label(root, "Title", CampaignText.Get("mission.bonus.title"), 163, 1024, 64, 46, T.gold);
            Label(root, "Subtitle", CampaignText.Get("mission.bonus.choose"), 108, 1060, 46, 26, T.ink);

            var buttons = new Button[3];
            for (int i = 0; i < buttons.Length; i++)
            {
                int index = i;
                Offer offer = pool[i];
                var card = Layer(root, offer.text ?? offer.skill.id, T.surface);
                Place(card.rectTransform, Center, (i - 1) * 354, -99, 330, 306);
                cards[i] = card.rectTransform;
                var rim = Panel(card);
                card.raycastTarget = true;
                var button = buttons[i] = card.gameObject.AddComponent<Button>();
                button.targetGraphic = rim;
                var colors = button.colors;
                colors.normalColor = T.secondary;
                colors.highlightedColor = colors.selectedColor = T.gold;
                colors.pressedColor = T.light;
                colors.fadeDuration = .06f;
                button.colors = colors;
                button.onClick.AddListener(() => Pick(index));
                CampaignButtonFeedback.Attach(button);
                cards[i].localScale = Vector3.one * 1.22f;
                var icon = Layer(card.transform, "Icon", Color.white);
                Place(icon.rectTransform, Center, 0, 75, 82, 82);
                icon.sprite = offer.skill.icon;
                icon.preserveAspect = true;
                Label(card.transform, "Name", offer.text==null ? offer.skill.DisplayName : CampaignText.Get(offer.text), 3, 298, 56, 26, T.ink);
                Label(card.transform, "Bonus", offer.text==null ? CampaignSkillTreeView.FormatEffectValue(offer.skill, offer.amount, 0) : CampaignText.Get(offer.text+".info"),
                    -52, 288, 62, 23, T.light);
                shortcuts[i] = Label(card.transform, "Key", "", -111, 220, 42, 21, T.gold);
                shortcuts[i].spriteAsset = CampaignControls.Icons;
            }
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnLeft = buttons[(i + 2) % 3], selectOnRight = buttons[(i + 1) % 3] };
            EventSystem.current?.SetSelectedGameObject(buttons[1].gameObject);
            promptRevision = -1;
            RefreshShortcuts();
        }

        private void RefreshShortcuts()
        {
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (CampaignControls.UsingPad && EventSystem.current &&
                (!selected || !selected.activeInHierarchy || !selected.transform.IsChildOf(overlay.transform)))
            {
                selected = shortcuts[1].transform.parent.gameObject;
                EventSystem.current.SetSelectedGameObject(selected);
            }
            if (CampaignControls.UsingPad)
            {
                if (focusedCard && selected && focusedCard != selected) CampaignAudio.Request(CampaignCue.Hover);
                if (Time.unscaledTime >= readyAt)
                    foreach (var card in cards)
                        if (card) card.localScale = Vector3.Lerp(card.localScale,
                            Vector3.one * (card.gameObject == selected ? 1.065f : 1f), 20f * Time.unscaledDeltaTime);
            }
            if (promptRevision == CampaignControls.Revision && focusedCard == selected) return;
            focusedCard = selected;
            promptRevision = CampaignControls.Revision;
            for (int i = 0; i < shortcuts.Length; i++)
                shortcuts[i].text = CampaignControls.UsingPad
                    ? (shortcuts[i].transform.parent.gameObject == selected ? CampaignControls.SubmitIcon : "")
                    : $"[ {i + 1} ]";
        }

        private static TMP_Text Label(Transform parent, string name, string value, float y, float width,
            float height, float size, Color tint)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            label.transform.SetParent(parent, false);
            Place(label.rectTransform, Center, 0, y, width, height);
            label.text = value;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            if (name == "Title") Title(label, size, tint);
            else Type(label, size, name is "Subtitle" or "Name", tint);
            return label;
        }
    }
}
