using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;
using Choice = EnsureStartingPistol.Choice;

namespace TINS.Campaign
{
    // Compare the same base values in the rack and on the purchase card.
    // Sustained DPS includes reloads but excludes skill effects and critical hits.
    internal readonly struct CampaignWeaponStats
    {
        private readonly float damage, shots, dps, reload;
        private readonly int magazine;
        internal readonly string Type;
        internal string WeaponClass(CampaignSkill unlock) =>
            CampaignText.Find("armory.class." + (unlock ? unlock.id : "starter")) ?? Type;

        internal CampaignWeaponStats(GunData gun)
        {
            damage = gun.damage;
            magazine = Mathf.Max(1, gun.maxAmmoOnClip);
            reload = gun.reloadTime;
            int projectiles = Mathf.Max(1, gun.scatteredBulletsPerShot) * (1 + Mathf.Max(0, gun.linedUpBulletsPerShot));
            int burst = gun.gunType == GunType.burst ? Mathf.Max(1, gun.burstSize) : 1;
            shots = burst / Mathf.Max(.01f, gun.fireRate + (burst - 1) * gun.burstRate);
            int pulls = Mathf.CeilToInt((float)magazine / Mathf.Max(1, gun.ammoConsumedPerShot));
            dps = damage * projectiles * pulls / (pulls / shots + reload);
            Type = projectiles > 1 ? CampaignText.Format("armory.projectiles.per.shot", projectiles) : gun.gunType switch
            {
                GunType.automatic => CampaignText.Get("armory.automatic"),
                GunType.burst => CampaignText.Format("armory.round.burst", burst),
                GunType.laser => CampaignText.Get("armory.energy.beam"),
                GunType.hoveringShot => CampaignText.Get("armory.hovering.shot"),
                _ => CampaignText.Get("armory.semi.automatic")
            };
        }

        private static string Compare(float a, float b, string unit = "", bool lower = false)
        {
            string value = $"{a:0.##}{unit}";
            if (Mathf.Approximately(a,b)) return value;
            string tint = (a > b) != lower ? "#88E6AD" : "#FF858D";
            return $"<color={tint}>{value}</color>";
        }

        internal string Damage(CampaignWeaponStats b) => Compare(damage,b.damage);
        internal string Rate(CampaignWeaponStats b) => Compare(shots,b.shots,"/s");
        internal string Capacity(CampaignWeaponStats b) => Compare(magazine,b.magazine);
        internal string Reload(CampaignWeaponStats b) => Compare(reload,b.reload," s",true);
        internal string Dps(CampaignWeaponStats b) => Compare(dps,b.dps);
        internal string Card(CampaignWeaponStats b) =>
            Stat("armory.damage", Damage(b)) + "\n" + Stat("armory.base.dps", Dps(b)) +
            "\n" + Stat("armory.shots.s", Rate(b)) + "\n" + Stat("armory.mag", Capacity(b)) +
            "\n" + Stat("armory.reload", Reload(b));

        private static string Stat(string key, string value) =>
            $"<color=#D7C5FF>{CampaignText.Get(key)}</color>   {value}";
    }

    internal sealed class CampaignArmory : MonoBehaviour
    {
        private sealed class Row
        {
            public Button button;
            public Image icon, stripe;
            public TMP_Text label, marker;
        }

        private readonly List<Row> rows = new();
        private List<Choice> choices;
        private CampaignProfile profile;
        private Action onEquipped;
        private int selected, equipped;
        private Image preview;
        private TMP_Text title, count, tip, description, damage, capacity, reload, rate, dps, trait, status, equipText;
        private Button equip, back;
        private RectTransform panel;

        internal static CampaignArmory Create(Transform parent, Action close)
        {
            var cover = Layer(parent, "Armaria", new Color(.02f, .015f, .06f, .86f));
            cover.raycastTarget = true;
            var view = cover.gameObject.AddComponent<CampaignArmory>();
            view.Build(close);
            return view;
        }

        private void Build(Action close)
        {
            var frame = Layer(transform, "Arsenal", T.surface);
            panel = frame.rectTransform;
            Place(panel, Center, 0, 0, 1040, 590);
            Panel(frame);
            Label(panel, CampaignText.Get("armory.armory"), -308, 240, 330, 58, 42, T.ink, TextAlignmentOptions.MidlineLeft, display: true);
            back = ActionButton(CampaignText.Get("armory.back"), 394, 239, 158, 48, false);
            back.onClick.AddListener(() => close());
            var line = Layer(panel, "Divisor", T.muted);
            Place(line.rectTransform, Center, 0, 197, 950, 4);
            Rule(line);

            Label(panel, CampaignText.Get("armory.available.weapons"), -327, 161, 290, 32, 22, T.violet, TextAlignmentOptions.MidlineLeft);
            count = Label(panel, "", -110, 161, 70, 32, 21, T.secondary, TextAlignmentOptions.MidlineRight, role: TextRole.Reward);
            tip = Label(panel, CampaignText.Get("armory.unlock.more.weapons.at.the.ship"),
                -274, -10, 340, 100, 23, T.secondary);
            tip.textWrappingMode = TextWrappingModes.Normal;

            var display = Layer(panel, "Expositor", T.raised);
            Place(display.rectTransform, Center, 222, 82, 500, 180);
            Slice(display, T.inset, Color.white);
            title = Label(panel, "", 222, 137, 452, 44, 33, T.ink, strong: true, role: TextRole.Title);
            preview = Layer(panel, "Arma", Color.white);
            Place(preview.rectTransform, Center, 222, 59, 0, 0);
            description = Label(panel, "", 222, -36, 390, 48, 22, T.ink);
            description.textWrappingMode = TextWrappingModes.Normal;
            trait = Label(panel, "", 222, -74, 490, 24, 18, T.violet);
            damage = Stat(CampaignText.Get("armory.damage"), 18);
            rate = Stat(CampaignText.Get("armory.shots.s"), 120);
            capacity = Stat(CampaignText.Get("armory.mag"), 222);
            reload = Stat(CampaignText.Get("armory.reload"), 324);
            dps = Stat(CampaignText.Get("armory.base.dps"), 426);
            status = Label(panel, "", 222, -174, 508, 30, 20, T.light);
            equip = ActionButton(CampaignText.Get("armory.equip"), 222, -226, 354, 56, true);
            equipText = equip.GetComponentInChildren<TMP_Text>();
            equip.onClick.AddListener(Equip);
        }

        private TMP_Text Stat(string name, int x)
        {
            Label(panel, name, x, -104, 100, 23, 17, T.secondary);
            return Label(panel, "", x, -132, 100, 32, 23, T.gold, role: TextRole.Reward);
        }

        private static TMP_Text Label(Transform parent, string value, float x, float y, float width,
            float height, float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center,
            bool display = false, bool strong = false, TextRole role = TextRole.Auto)
        {
            var label = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            label.transform.SetParent(parent, false);
            Place(label.rectTransform, Center, x, y, width, height);
            label.text = value;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            if (display) Title(label, size, color);
            else Type(label, size, strong, color, role);
            return label;
        }

        private Button MakeButton(string caption, float x, float y, float width, float height)
        {
            var face = Layer(panel, caption, Color.white);
            Place(face.rectTransform, Center, x, y, width, height);
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            CampaignButtonFeedback.Attach(button);
            return button;
        }

        private Button ActionButton(string caption, float x, float y, float width, float height, bool primary)
        {
            var button = MakeButton(caption, x, y, width, height);
            Label(button.transform, caption.ToUpperInvariant(), 0, 0, width - 16, height - 6, 24, T.ink);
            UIChrome.Action(button, primary);
            return button;
        }

        private Row MakeRow(int index)
        {
            var button = MakeButton("Opção", -274, 112 - index * 56, 398, 50);
            button.onClick.AddListener(() => Preview(index));
            var parent = button.transform;
            var stripe = Layer(parent, "Seleção", T.violet);
            Place(stripe.rectTransform, Center, -196, 0, 5, 50);
            var icon = Layer(parent, "Ícone", Color.white);
            Place(icon.rectTransform, Center, -148, 0, 70, 40);
            icon.preserveAspect = true;
            return new Row
            {
                button = button, icon = icon, stripe = stripe,
                label = Label(parent, "", 16, 0, 230, 38, 23, T.ink, TextAlignmentOptions.MidlineLeft),
                marker = Label(parent, CampaignText.Get("armory.in.use"), 157, 0, 75, 30, 17, T.light)
            };
        }

        internal void Open(List<Choice> available, CampaignProfile owner, Action apply)
        {
            profile = owner;
            choices = available;
            onEquipped = apply;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            equipped = Mathf.Max(0, choices.FindIndex(c => c.Id == profile.SelectedWeaponSkillId));
            count.text = choices.Count.ToString("00");
            tip.gameObject.SetActive(choices.Count == 1);
            while (rows.Count < choices.Count) rows.Add(MakeRow(rows.Count));
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                row.button.gameObject.SetActive(i < choices.Count);
                if (i >= choices.Count) continue;
                row.button.name = row.label.text = choices[i].Name;
                row.icon.sprite = choices[i].Icon;
                row.icon.enabled = row.icon.sprite != null;
            }
            Preview(equipped);
            EventSystem.current?.SetSelectedGameObject(rows[selected].button.gameObject);
        }

        private void Preview(int index)
        {
            selected = index;
            var choice = choices[index];
            var gun = choice.Gun;
            title.text = choice.Name;
            description.text = choice.Description;
            Icon(preview, choice.Icon, Color.white);
            preview.enabled = preview.sprite != null;
            var stats = new CampaignWeaponStats(gun);
            var baseline = new CampaignWeaponStats(choices[equipped].Gun);
            damage.text = stats.Damage(baseline);
            rate.text = stats.Rate(baseline);
            capacity.text = stats.Capacity(baseline);
            reload.text = stats.Reload(baseline);
            dps.text = stats.Dps(baseline);
            string category = stats.WeaponClass(choice.Unlock);
            trait.text = category == stats.Type ? category : category + "  •  " + stats.Type;
            status.color = T.light;
            status.text = selected == equipped ? CampaignText.Get("armory.equipped.for.the.next.mission")
                : CampaignText.Format("armory.compared.to", choices[equipped].Name);
            equipText.text = selected == equipped ? CampaignText.Get("armory.equipped") : CampaignText.Get("armory.equip.caps");
            equip.interactable = selected != equipped;
            var action = equip.interactable ? equip : back;
            for (int i = 0; i < choices.Count; i++)
            {
                var row = rows[i];
                row.stripe.enabled = i == selected;
                row.marker.enabled = i == equipped;
                row.button.image.color = i == selected ? T.raised : T.space;
                row.label.color = i == selected ? T.ink : T.secondary;
                row.button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i == 0 ? back : rows[i - 1].button,
                    selectOnDown = i + 1 < choices.Count ? rows[i + 1].button : action,
                    selectOnRight = action
                };
            }
            var current = rows[selected].button;
            back.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = current,
                selectOnDown = equip.interactable ? equip : current };
            equip.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = current, selectOnUp = back };
        }

        private void Update()
        {
            var events = EventSystem.current;
            if (!events) return;
            var focus = events.currentSelectedGameObject;
            if (!focus)
            {
                if (Gamepad.current != null || Keyboard.current?.anyKey.wasPressedThisFrame == true)
                    events.SetSelectedGameObject(rows[selected].button.gameObject);
                return;
            }
            for (int i = 0; i < choices.Count; i++)
                if (i != selected && focus == rows[i].button.gameObject) Preview(i);
        }

        private void Equip()
        {
            if (selected == equipped) return;
            if (!profile.TrySelectWeapon(choices[selected].Unlock))
            {
                CampaignAudio.Request(CampaignCue.Error);
                status.color = T.danger;
                status.text = CampaignText.Get("armory.could.not.save.your.selection");
                return;
            }
            CampaignAudio.Request(CampaignCue.Equip);
            equipped = selected;
            onEquipped();
            Preview(equipped);
            EventSystem.current?.SetSelectedGameObject(rows[selected].button.gameObject);
            Burst(preview.rectTransform, true);
        }
    }
}
