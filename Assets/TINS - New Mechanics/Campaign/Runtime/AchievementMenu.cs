using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;
using Goal = TINS.Campaign.CampaignAchievements.Goal;

namespace TINS.Campaign
{
    internal sealed class AchievementMenu : MonoBehaviour
    {
        private static readonly string[] Groups = { "voyage", "combat", "furnace", "crew" };
        private const int Rows = 5;
        private static AchievementMenu active;
        private static int closedFrame = -1;
        internal static bool Blocking => active || closedFrame == Time.frameCount;

        private CampaignAchievements book;
        private GameObject previous;
        private readonly Button[] tabs = new Button[Groups.Length];
        private readonly TMP_Text[] titles = new TMP_Text[Rows], descriptions = new TMP_Text[Rows],
            values = new TMP_Text[Rows];
        private readonly Image[] icons = new Image[Rows], stamps = new Image[Rows], bars = new Image[Rows],
            backgrounds = new Image[Rows];
        private int page;

        internal static string Caption(string key) => CampaignText.Get("achievement." + key);

        internal static Canvas ScreenCanvas(string name, int order)
        {
            var root = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1280, 720);
            return canvas;
        }

        internal static TMP_Text Label(Transform parent, string value, int x, int y, int width, int height,
            int size, Color color, bool heading = false, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var text = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            text.transform.SetParent(parent, false);
            Place(text.rectTransform, Center, x, y, width, height);
            text.text = value;
            Type(text, size, heading, color);
            text.alignment = align;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        internal static Sprite Badge(Goal goal)
        {
            if (goal.icon == "heart") return T.heart;
            if (goal.icon == "claws") return T.heartEmpty;
            var catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
            if (catalog)
                foreach (var skill in catalog.skills)
                    if (skill && skill.id == goal.icon && skill.icon) return skill.icon;
            return T.jewel;
        }

        internal static void Open()
        {
            if (Blocking) return;
            var canvas = ScreenCanvas("Achievements", 32610);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var shade = Layer(canvas.transform, "Shade", new Color(.025f, .016f, .06f, .94f));
            shade.raycastTarget = true;
            active = canvas.gameObject.AddComponent<AchievementMenu>();
            var profile = CampaignMissionRuntime.Active?.Profile ?? CampaignBaseController.Active?.Profile ?? CampaignProfile.Load();
            active.Build(profile.achievements);
        }

        private void Build(CampaignAchievements achievements)
        {
            book = achievements;
            previous = EventSystem.current?.currentSelectedGameObject;
            var panel = Layer(transform, "Journal", T.surface);
            Place(panel.rectTransform, Center, 0, 0, 1040, 692);
            Panel(panel);
            int count = System.Array.FindAll(CampaignAchievements.All, book.Earned).Length;
            Label(transform, Caption("title"), -112, 291, 700, 53, 41, T.gold, true, TextAlignmentOptions.MidlineLeft);
            Label(transform, $"{count} / {CampaignAchievements.All.Length}", 365, 296, 190, 36, 29, T.light, true,
                TextAlignmentOptions.MidlineRight);
            Bar(transform, 365, 270, 190).rectTransform.anchorMax = new Vector2((float)count / CampaignAchievements.All.Length, 1);
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                tabs[i] = MakeButton(Groups[i], Caption(Groups[i]), -360 + i * 240, 226, 200, () => Show(index));
            }
            for (int i = 0; i < Rows; i++)
            {
                var row = backgrounds[i] = Layer(transform, "Milestone", T.space);
                Place(row.rectTransform, Center, 0, 148 - i * 92, 942, 82);
                icons[i] = Layer(row.transform, "Badge", Color.white);
                Place(icons[i].rectTransform, Center, -422, 0, 52, 52);
                titles[i] = Label(row.transform, "", -93, 16, 574, 34, 26, T.gold, true, TextAlignmentOptions.MidlineLeft);
                descriptions[i] = Label(row.transform, "", -93, -15, 574, 32, 22, T.ink, false, TextAlignmentOptions.MidlineLeft);
                values[i] = Label(row.transform, "", 295, 10, 154, 33, 22, T.light, true);
                bars[i] = Bar(row.transform, 295, -15, 148);
                stamps[i] = Layer(row.transform, "Status", Color.white);
                Place(stamps[i].rectTransform, Center, 415, 0, 40, 40);
            }
            var back = MakeButton("Dismiss achievements", CampaignText.Get("options.back"), 0, -290, 260, Close);
            for (int i = 0; i < tabs.Length; i++)
                tabs[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = tabs[(i + tabs.Length - 1) % tabs.Length],
                    selectOnRight = tabs[(i + 1) % tabs.Length], selectOnDown = back
                };
            Show(0);
            EventSystem.current?.SetSelectedGameObject(tabs[0].gameObject);
        }

        private Button MakeButton(string name, string value, int x, int y, int width, UnityEngine.Events.UnityAction click)
        {
            var image = Layer(transform, name, Color.white);
            Place(image.rectTransform, Center, x, y, width, 52);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var text = Label(image.transform, value, 0, 0, width - 18, 42, 24, T.ink, true);
            button.onClick.AddListener(click);
            CampaignButtonFeedback.Attach(button);
            Action(button);
            Type(text, 24, true);
            return button;
        }

        private static Image Bar(Transform parent, int x, int y, int width)
        {
            var track = Layer(parent, "Track", T.muted * new Color(.56f, .56f, .56f, 1));
            Place(track.rectTransform, Center, x, y, width, 6);
            return Layer(track.transform, "Progress", T.light);
        }

        private void Show(int index)
        {
            page = index;
            foreach (var tab in tabs)
                tab.GetComponent<UIActionSkin>().Accent(tab == tabs[index] ? T.gold : (Color?)null);
            var back = tabs[index].navigation.selectOnDown;
            back.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = tabs[index] };
            for (int i = 0; i < Rows; i++)
            {
                var goal = CampaignAchievements.All[page * Rows + i];
                int value = book.Progress(goal);
                bool earned = book.Earned(goal);
                titles[i].text = Caption(goal.id);
                titles[i].color = earned ? T.gold : T.ink;
                descriptions[i].text = Caption(goal.id + ".desc");
                descriptions[i].color = earned ? T.ink : T.secondary;
                backgrounds[i].color = earned ? T.forecast : T.space;
                Icon(icons[i], Badge(goal), earned ? Color.white : T.muted);
                Icon(stamps[i], earned ? T.checkedBox : T.locked, earned ? T.light : T.muted);
                values[i].text = earned ? Caption("earned") : $"{value} / {goal.target}";
                values[i].color = earned ? T.light : T.secondary;
                bars[i].rectTransform.anchorMax = new Vector2((float)value / goal.target, 1);
            }
        }

        private void Update()
        {
            if (CampaignControls.Back) Close();
            else if (EventSystem.current && !EventSystem.current.currentSelectedGameObject && CampaignControls.UsingPad)
                EventSystem.current.SetSelectedGameObject(tabs[page].gameObject);
        }

        private void Close()
        {
            CampaignAudio.Request(CampaignCue.Back);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDisable()
        {
            if (active != this) return;
            active = null;
            closedFrame = Time.frameCount;
            if (EventSystem.current && previous && previous.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(previous);
        }
    }
}