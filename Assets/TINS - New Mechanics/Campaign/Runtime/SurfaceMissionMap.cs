using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    // The existing planet zoom owns the artwork. This layer only represents saved mission routes.
    internal sealed class SurfaceMissionMap : MonoBehaviour
    {
        private static readonly Vector2[] Locations =
        {
            new(-.70f, .13f), new(-.29f, .50f), new(-.30f, -.33f),
            new(.34f, .43f), new(.32f, -.43f), new(-.20f, .83f),
            new(-.29f, -.78f), new(-.77f, -.45f), new(.81f, .02f), new(-.67f, .56f)
        };

        private CampaignProfile profile;
        private CampaignPlanet planet;
        private bool city;
        private bool[] done, ready;
        private Vector2[] spots;
        private SurfaceMissionMarker[] markers;
        private RectTransform card, extra;
        private TMP_Text title, mode, reward, status, goal, souls, secondary;
        private Image[] skulls;
        private Button embark, cancel;
        private Action<int> launch;
        private int hovered = -1, focused = -1, pinned = -1, shown = -1;
        private bool pad;

        internal static SurfaceMissionMap Create(RectTransform parent, RectTransform disk, Button back,
            CampaignProfile profile, CampaignPlanet planet, Sprite preview, Action<int> launch)
        {
            var map = new GameObject("Surface missions", typeof(RectTransform)).AddComponent<SurfaceMissionMap>();
            map.transform.SetParent(parent, false);
            Stretch((RectTransform)map.transform);
            map.Build(disk, back, profile, planet, preview, launch);
            return map;
        }

        private void Build(RectTransform disk, Button back, CampaignProfile record, CampaignPlanet world,
            Sprite preview, Action<int> travel)
        {
            profile = record;
            planet = world;
            launch = travel;
            city = planet.id == "velaria";
            int count = city ? planet.missionsToPurify : SurfaceNode.Map.Length;
            int progress = profile.MissionsOn(planet.id);
            int mask = city ? 0 : profile.RouteMask(planet);
            done = new bool[count];
            ready = new bool[count];
            spots = new Vector2[count];
            markers = new SurfaceMissionMarker[count];
            float radius = Mathf.Min(disk.rect.width, disk.rect.height) * .5f;
            Vector2 center = transform.InverseTransformPoint(disk.TransformPoint(disk.rect.center));
            for (int i = 0; i < count; i++)
            {
                done[i] = city ? i < progress : (mask & (1 << i)) != 0;
                ready[i] = city ? i <= progress : SurfaceNode.Open(mask, i) &&
                    (Kind(i) != Contract.Expedition || profile.TrailCat() != null);
                float t = count == 1 ? .5f : i / (float)(count - 1);
                Vector2 point = city ? new Vector2(Mathf.Lerp(-.72f, .72f, t),
                    .42f * Mathf.Cos(t * Mathf.PI * 1.7f)) : Locations[i];
                spots[i] = center + point * radius;
            }

            var chart = new GameObject("Mission routes", typeof(RectTransform), typeof(CanvasRenderer), typeof(SurfaceRouteGraphic))
                .GetComponent<SurfaceRouteGraphic>();
            chart.transform.SetParent(transform, false);
            Stretch(chart.rectTransform);
            chart.raycastTarget = false;
            for (int i = 1; i < count; i++)
            {
                if (city) chart.Add(spots[i - 1], spots[i], done[i - 1]);
                else
                    for (int j = 0; j < count; j++)
                        if ((SurfaceNode.Map[i].Requirement & (1 << j)) != 0)
                            chart.Add(spots[j], spots[i], done[j]);
            }

            Caption(transform, planet.displayName, center.x, center.y + radius + 32, 320, 32, 27, T.ink, true);
            Caption(transform, CampaignText.Format("planet.navigation.purification", progress, planet.missionsToPurify),
                center.x, center.y + radius + 8, 310, 20, 15, T.light);
            for (int i = 0; i < count; i++)
            {
                int id = i;
                var hit = Layer(transform, "Mission node " + i, Color.clear);
                Place(hit.rectTransform, Center, spots[i].x, spots[i].y, 36, 36);
                hit.raycastTarget = true;
                var button = hit.gameObject.AddComponent<Button>();
                button.targetGraphic = hit;
                button.transition = Selectable.Transition.None;
                Color tint = done[i] ? T.light : ready[i] ? T.gold : T.secondary;
                markers[i] = hit.gameObject.AddComponent<SurfaceMissionMarker>();
                markers[i].Bind(this, i, tint, done[i]);
                button.onClick.AddListener(() => Pin(id));
                CampaignButtonFeedback.Attach(button);
            }

            BuildCard(preview);
            if (back.GetComponentInChildren<TMP_Text>() is TMP_Text backLabel)
                backLabel.text = CampaignText.Get("ship.back");
            pad = CampaignControls.UsingPad;
            if (pad)
            {
                int next = Array.FindIndex(ready, (value) => value);
                for (int i = 0; i < count; i++)
                    if (ready[i] && !done[i]) { next = i; break; }
                if (next >= 0) EventSystem.current?.SetSelectedGameObject(markers[next].gameObject);
            }
            else EventSystem.current?.SetSelectedGameObject(back.gameObject);
        }

        private void BuildCard(Sprite preview)
        {
            var panel = Layer(transform, "Mission information", T.surface);
            card = panel.rectTransform;
            Place(card, Center, 222, 0, 350, 132);
            Panel(panel);
            if (preview)
            {
                var thumb = new GameObject("Surface preview", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                thumb.transform.SetParent(card, false);
                Place(thumb.rectTransform, new Vector2(.5f, 1), -113, -66, 98, 98);
                thumb.texture = preview.texture;
                Rect source = preview.rect;
                float side = Mathf.Min(source.width, source.height);
                thumb.uvRect = new Rect((source.center.x - side / 2) / preview.texture.width,
                    (source.center.y - side / 2) / preview.texture.height, side / preview.texture.width, side / preview.texture.height);
                thumb.raycastTarget = false;
            }
            title = TopLabel(card, 65, 31, 202, 34, 21, T.ink, true);
            mode = TopLabel(card, 65, 59, 202, 23, 16, T.light);
            skulls = new Image[5];
            for (int i = 0; i < skulls.Length; i++)
            {
                var icon = Layer(card, "Difficulty " + (i + 1), T.ink);
                Place(icon.rectTransform, new Vector2(.5f, 1), -25 + i * 21, -83, 0, 0);
                Icon(icon, CampaignBaseController.Skull(), T.ink);
                skulls[i] = icon;
            }
            // Keep the compact reward on the same grid as the skulls, independent of TMP sizing.
            var material = Resources.LoadAll<Sprite>("MapResourceIcons").FirstOrDefault(sprite =>
                string.Equals(sprite.name, planet.rewardResourceId, StringComparison.OrdinalIgnoreCase));
            if (material)
            {
                var icon = Layer(card, "Reward material", Color.white);
                Place(icon.rectTransform, new Vector2(.5f, 1), -28, -109, 0, 0);
                Icon(icon, material, Color.white);
            }
            float inset = material ? 22 : 0;
            reward = TopLabel(card, 65 + inset / 2, 109, 202 - inset, 24, 16, T.ink);
            extra = new GameObject("Launch confirmation", typeof(RectTransform)).GetComponent<RectTransform>();
            extra.SetParent(card, false);
            Stretch(extra);
            var rule = Layer(extra, "Divider", T.muted);
            Place(rule.rectTransform, new Vector2(.5f, 1), 0, -135, 310, 3);
            Rule(rule);
            status = TopLabel(extra, 0, 153, 310, 20, 16, T.gold, true);
            goal = TopLabel(extra, 0, 190, 310, 52, 17, T.ink);
            souls = TopLabel(extra, 0, 231, 310, 28, 16, T.ink);
            secondary = TopLabel(extra, 0, 284, 310, 74, 15, T.light);
            cancel = Choice(extra, "Back button - Mission", CampaignText.Get("mission.pause.cancel"), -87, 35, 138, () => Dismiss(), false);
            embark = Choice(extra, "Launch surface mission", CampaignText.Get("planet.navigation.start.mission"), 76, 35, 176,
                () => { if (pinned >= 0 && ready[pinned]) launch(pinned); }, true);
            card.gameObject.SetActive(false);
        }

        private static TMP_Text Caption(Transform parent, string value, float x, float y, float width,
            float height, float size, Color color, bool strong = false)
        {
            var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            label.transform.SetParent(parent, false);
            Place(label.rectTransform, Center, x, y, width, height);
            label.text = value;
            label.spriteAsset = CampaignControls.Icons;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            Type(label, size, strong, color);
            return label;
        }

        private static TMP_Text TopLabel(Transform parent, float x, float top, float width,
            float height, float size, Color color, bool strong = false)
        {
            var label = Caption(parent, "", x, 0, width, height, size, color, strong);
            Place(label.rectTransform, new Vector2(.5f, 1), x, -top, width, height);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            return label;
        }

        private static Button Choice(Transform parent, string name, string text, float x, float y, float width,
            UnityEngine.Events.UnityAction action, bool primary)
        {
            var image = Layer(parent, name, Color.white);
            Place(image.rectTransform, new Vector2(.5f, 0), x, y, width, 42);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);
            var label = Caption(image.transform, text, 0, 0, width, 42, 18, T.ink, true);
            Stretch(label.rectTransform, 5);
            Action(button, primary);
            CampaignButtonFeedback.Attach(button);
            return button;
        }

        private string Name(int id) => "Setor " + (id + 1).ToString("00");
        private Contract Kind(int id) => city ? Contract.Defense : SurfaceNode.Map[id].Kind;
        internal static string Mode(Contract kind) => kind switch
        {
            Contract.Network => "Defesa múltipla",
            Contract.Expedition => "Exploração",
            Contract.Escort => "Escolta",
            Contract.Sacrifice => "Sacrifício",
            Contract.Survival => "Sobrevivência",
            Contract.Weapon => "Teste de arma",
            Contract.Sun => "Sol",
            Contract.Confrontation => "Chefe planetário",
            _ => "Defesa clássica"
        };

        internal void Hover(int id, bool enter)
        {
            if (enter) hovered = id;
            else if (hovered == id) hovered = -1;
            Refresh();
        }

        internal void Focus(int id, bool enter)
        {
            if (enter) focused = id;
            else if (focused == id) focused = -1;
            Refresh();
        }

        private void Pin(int id)
        {
            pinned = id;
            Refresh();
            if (CampaignControls.UsingPad || focused == id)
                EventSystem.current?.SetSelectedGameObject((ready[id] ? embark : cancel).gameObject);
        }

        internal bool Dismiss()
        {
            if (pinned < 0) return false;
            int previous = pinned;
            pinned = -1;
            CampaignAudio.Request(CampaignCue.Back);
            if (CampaignControls.UsingPad)
                EventSystem.current?.SetSelectedGameObject(markers[previous].gameObject);
            Refresh();
            return true;
        }

        private void Update()
        {
            if (pad == CampaignControls.UsingPad) return;
            pad = CampaignControls.UsingPad;
            if (!pad) focused = -1;
            else if (EventSystem.current && EventSystem.current.currentSelectedGameObject &&
                EventSystem.current.currentSelectedGameObject.TryGetComponent(out SurfaceMissionMarker marker))
                focused = marker.Id;
            Refresh();
        }

        private void Refresh()
        {
            if (!card) return;
            int id = pinned >= 0 ? pinned : hovered >= 0 ? hovered : focused;
            for (int i = 0; i < markers.Length; i++) if (markers[i]) markers[i].Highlight(i == id);
            if (id < 0)
            {
                card.gameObject.SetActive(false);
                shown = -1;
                return;
            }
            bool confirmed = pinned >= 0;
            if (shown == id && card.gameObject.activeSelf && extra.gameObject.activeSelf == confirmed) return;
            shown = id;
            var kind = Kind(id);
            title.text = Mode(kind);
            mode.text = $"Setor {id + 1:00}";
            int difficulty = city ? Mathf.Min(id + 1, 5) : SurfaceNode.Map[id].Difficulty;
            for (int i = 0; i < skulls.Length; i++) skulls[i].color = i < difficulty ? T.ink : T.muted;
            reward.text = planet.rewardPerMission.ToString("N0") + " " +
                CampaignExpeditionResultScreen.ResourceName(planet.rewardResourceId, planet.rewardPerMission);
            status.text = done[id] ? "Concluída" : ready[id] ? CampaignText.Get("ship.available") : CampaignText.Get("ship.locked");
            status.color = done[id] ? T.light : ready[id] ? T.gold : T.secondary;
            string requirement = city ? Name(Mathf.Max(0, id - 1)) :
                string.Join(" ou ", Enumerable.Range(0, spots.Length).Where(i => (SurfaceNode.Map[id].Requirement & (1 << i)) != 0).Select(Name));
            bool needsCat = kind == Contract.Expedition && !ready[id] && SurfaceNode.Open(profile.RouteMask(planet), id);
            if (needsCat) status.text = "Gato necessário";
            goal.text = needsCat ? profile.TrailRequirement :
                ready[id] ? SurfaceNode.Goal(kind) : "Conclua " + requirement + " primeiro.";
            souls.text = ready[id] ? CampaignCatalog.Amount("almas", planet.victorySouls) +
                (!city && id == 2 && !profile.HasCat(planet.id) ? "  ·  Gato disponível" :
                    kind == Contract.Expedition ? "  ·  " + profile.TrailCat()?.catName : "") : "";
            secondary.text = ready[id] ? SideGoals.Preview(profile, planet, kind, id) : "";
            embark.interactable = ready[id];
            float height = confirmed ? string.IsNullOrEmpty(secondary.text) ? 310 : 398 : 132;
            Place(card, Center, 222, confirmed ? -5 : Mathf.Clamp(spots[id].y, -175, 175), 350, height);
            extra.gameObject.SetActive(confirmed);
            card.gameObject.SetActive(true);
        }
    }

    internal sealed class SurfaceMissionMarker : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        private SurfaceMissionMap map;
        private Image focus;
        internal int Id { get; private set; }

        internal void Bind(SurfaceMissionMap owner, int index, Color tint, bool done)
        {
            map = owner;
            Id = index;
            Diamond("Shadow", 19, T.space);
            Diamond("Status", 15, tint);
            if (!done) Diamond("Center", 10, T.space);
            focus = Layer(transform, "Focus", Color.white);
            Place(focus.rectTransform, Center, 0, 0, 44, 44);
            focus.sprite = T.selectorLarge;
            focus.preserveAspect = true;
            focus.enabled = false;
        }

        private void Diamond(string name, float size, Color tint)
        {
            var image = Layer(transform, name, tint);
            Place(image.rectTransform, Center, 0, 0, size, size);
            image.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        }

        internal void Highlight(bool show) => focus.enabled = show;
        private void LateUpdate()
        {
            if (focus && focus.enabled)
                focus.rectTransform.localScale = Vector3.one * (1.06f + .06f * Mathf.Sin(Time.unscaledTime * 4f));
        }
        public void OnPointerEnter(PointerEventData data) => map.Hover(Id, true);
        public void OnPointerExit(PointerEventData data) => map.Hover(Id, false);
        public void OnSelect(BaseEventData data)
        {
            if (CampaignControls.UsingPad || data is AxisEventData) map.Focus(Id, true);
        }
        public void OnDeselect(BaseEventData data) => map.Focus(Id, false);
    }
}
