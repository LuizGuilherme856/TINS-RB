using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    // Install once per campaign scene, including inactive sections. Dynamic windows call
    // UIChrome in their builders, after wiring the original controls and UnityEvents.
    [DefaultExecutionOrder(650)]
    internal sealed class CampaignInterface : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        private static void Install(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != CampaignMainMenu.TitleScene && scene.name != "Settings Menu" &&
                !CampaignTravel.IsMissionScene(scene.name) && scene.name != CampaignTravel.BaseScene) return;
            var host = new GameObject("Interface TINS");
            SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<CampaignInterface>();
            host.AddComponent<CampaignPointer>();
        }

        internal static bool Switching { get; private set; }

        internal static void SwitchPanel(System.Action show)
        {
            if (Switching || CampaignMissionVignette.IsLoading) return;
            Switching = true;
            try
            {
                UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
                show();
            }
            finally
            {
                Switching = false;
            }
        }

        private void Start()
        {
            // The inherited canvas includes transparent buttons with persistent calls to the old hub.
            if (gameObject.scene.name == CampaignTravel.BaseScene || CampaignTravel.IsMissionScene(gameObject.scene.name))
                foreach (var button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                        if (button.onClick.GetPersistentTarget(i) is HandleGameStart or HandleStartNewRun ||
                            button.onClick.GetPersistentTarget(i) is SceneLoader &&
                            button.onClick.GetPersistentMethodName(i).Contains("LoadSpecificScene"))
                        {
                            button.interactable = false;
                            button.navigation = new Navigation { mode = Navigation.Mode.None };
                            button.gameObject.SetActive(false);
                            break;
                        }
            foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
            {
                if (!canvas.isRootCanvas) continue;
                if (canvas.name is "Campaign Screen Canvas" or "Campaign Skill Tree" &&
                    canvas.TryGetComponent<CanvasScaler>(out var scaler))
                    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                switch (canvas.name)
                {
                    case "Options Menu canvas":
                        canvas.gameObject.AddComponent<CampaignSettingsStyle>();
                        break;
                    case "Campaign Screen Canvas":
                        if (gameObject.scene.name == CampaignTravel.BaseScene) Ship(canvas);
                        break;
                    case "Campaign Skill Tree":
                        Tree(canvas);
                        break;
                }
            }
        }

        private TMP_Text mapControls, treeControls;
        private Transform dragHint, zoomHint;
        private int inputRevision = -1;

        private void LateUpdate()
        {
            if (inputRevision == CampaignControls.Revision || (!mapControls && !treeControls)) return;
            inputRevision = CampaignControls.Revision;
            bool pad = CampaignControls.UsingPad;
            string Icon(string name) => CampaignControls.Display("<Gamepad>/" + name, CampaignControls.DeviceType);
            string controls = pad ? Icon("rightStick") + "  " + CampaignText.Get("ship.drag") + "     " +
                Icon("leftTrigger") + " " + Icon("rightTrigger") + "  " + CampaignText.Get("ship.zoom") : "";
            if (mapControls)
            {
                mapControls.spriteAsset = CampaignControls.Icons;
                mapControls.text = pad ? controls : CampaignText.Get("ship.drag.to.move.scroll.to.zoom");
            }
            if (!treeControls) return;
            dragHint.gameObject.SetActive(!pad);
            zoomHint.gameObject.SetActive(!pad);
            treeControls.gameObject.SetActive(pad);
            treeControls.text = controls;
        }

        private void Ship(Canvas canvas)
        {
            var bar = canvas.transform.Find("Campaign Base Profile Bar") as RectTransform;
            if (bar)
            {
                Stretch(bar);
                bar.GetComponent<Image>().enabled = false;
            }
            foreach (var text in canvas.GetComponentsInChildren<TMP_Text>(true))
            {
                switch (text.name)
                {
                    case "Campaign Base Instructions":
                        // The journey tips and nearby station already show the relevant action.
                        text.gameObject.SetActive(false);
                        break;
                    case "Souls Label":
                        Place(text.rectTransform, Vector2.up, 104, -40, 152, 34);
                        text.alignment = TextAlignmentOptions.Center;
                        Type(text, 23, true);
                        break;
                    case "Resources Label":
                        Place(text.rectTransform, Vector2.one, -248, -40, 440, 34);
                        text.alignment = TextAlignmentOptions.MidlineRight;
                        Type(text, 23, true);
                        Shadow(text);
                        break;
                    case "Campaign Status":
                        Place(text.rectTransform, new Vector2(.5f,0), 0, 114, 700, 32);
                        Type(text,20,false,T.secondary);
                        Shadow(text);
                        break;
                }
            }
            var map = canvas.GetComponentInChildren<CampaignPlanetNavigation>(true);
            if (!map) return;
            foreach (var image in map.GetComponentsInChildren<Image>(true))
            {
                switch (image.name)
                {
                    case "Starfield":
                        var rim = Layer(image.transform,"Moldura estelar",Color.white);
                        Stretch(rim.rectTransform, 2);
                        Slice(rim,T.frame,new Color(.8f,.78f,1f));
                        break;
                    case "Header Rule": case "Footer Rule": case "Divider": Rule(image); break;
                    case "Header Accent": case "Card Accent": image.enabled = false; break;
                    case "Information Card": Panel(image); break;
                    case "Card Background": case "Preview Background": image.color = Color.clear; break;
                    case "Preview Frame": Slice(image,T.inset,Color.white); break;
                    case "Purification Meter Track": Slice(image,T.plate,Color.white); break;
                    case "Purification Meter": SolidFill(image, T.gold); break;
                }
            }
            foreach (var text in map.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.GetComponentInParent<CampaignPlanetMarker>(true)) continue;
                text.text = CampaignText.SceneCaption(text.text);
                switch (text.name)
                {
                    case "Map Title": Title(text, T.titleSize * 2); break;
                    case "Planet Name": Type(text, T.titleSize * 2, true); break;
                    case "Description": Type(text,T.copySize * 1.75f,false,T.secondary); break;
                    case "Rewards Title": Type(text,16,true,T.violet); break;
                    case "Resource Drops": Type(text,22,true,T.light); break;
                    case "Map Controls":
                        mapControls = text;
                        Type(text,17,false,T.secondary);
                        break;
                    case "Next Objective": Type(text,17,false,T.secondary); break;
                    default: Type(text,Mathf.Max(16,text.fontSize * 1.12f),true,text.color); break;
                }
            }
            foreach (var b in map.GetComponentsInChildren<Button>(true))
            {
                if (b.TryGetComponent<CampaignPlanetMarker>(out _)) continue;
                if (b.name is "Zoom In" or "Zoom Out" or "Focus Destination")
                    ((RectTransform)b.transform).anchoredPosition += Vector2.up * 5f;
                Action(b, b.name == "Launch Mission");
            }
        }

        private void Tree(Canvas canvas)
        {
            foreach (var img in canvas.GetComponentsInChildren<Image>(true))
            {
                switch (img.name)
                {
                    case "Campaign Skill Tree": img.color = T.space; break;
                    case "Campaign Skill Tree Viewport":
                        img.color = T.surface;
                        var rim = Layer(img.transform,"Borda do grafo",Color.white);
                        Slice(rim,T.frame,new Color(.65f,.6f,.9f));
                        break;
                    case "Campaign Skill Detail Card": img.enabled = false; break;
                    case "Detail Icon Backing": img.enabled = false; break;
                    case "Card Accent": case "Graph Accent": img.enabled = false; break;
                    case "Header Divider": case "Purchase Divider": Rule(img); break;
                }
            }
            foreach (var text in canvas.GetComponentsInChildren<TMP_Text>(true))
            {
                text.text = CampaignText.SceneCaption(text.text);
                switch (text.name)
                {
                    case "Skill Panel Title": Title(text, T.titleSize * 2); break;
                    case "Campaign Tree Wallet": Type(text,21,true,T.light); break;
                    case "Campaign Skill Detail Title": Type(text,28,true); break;
                    case "Campaign Skill Price": Type(text,22,true,T.gold); break;
                    case "Campaign Tree Status": Type(text,T.captionSize * 1.7f,true,T.gold); break;
                    case "Hint": Type(text,18,false,T.secondary); break;
                }
            }
            dragHint = canvas.transform.Find("Drag Hint");
            zoomHint = canvas.transform.Find("Zoom Hint");
            if (dragHint && zoomHint)
            {
                treeControls = new GameObject("Gamepad viewport controls", typeof(RectTransform),
                    typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
                treeControls.transform.SetParent(canvas.transform, false);
                Place(treeControls.rectTransform, Vector2.zero, 440, 44, 356, 32);
                treeControls.raycastTarget = false;
                treeControls.alignment = TextAlignmentOptions.MidlineLeft;
                treeControls.spriteAsset = CampaignControls.Icons;
                Type(treeControls, 19, false, T.secondary);
            }
            foreach (var b in canvas.GetComponentsInChildren<Button>(true))
                if (!b.TryGetComponent<CampaignSkillTreeNodeView>(out _) &&
                    b.name is not ("Buy Selected Campaign Skill" or "Refund Selected Campaign Skill")) Action(b);
        }
    }
}
