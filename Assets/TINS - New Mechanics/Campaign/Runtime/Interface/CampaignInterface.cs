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
                scene.name != CampaignTravel.MissionScene && scene.name != CampaignTravel.BaseScene) return;
            var host = new GameObject("Interface TINS");
            SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<CampaignInterface>();
            host.AddComponent<CampaignPointer>();
        }

        private static CampaignInterface current;

        private void OnDestroy()
        {
            if (current == this) current = null;
        }

        internal static void CloseTransition()
        {
            if (current) current.StartCoroutine(current.FadeToScene());
        }

        private System.Collections.IEnumerator FadeToScene()
        {
            var cover = new GameObject("Retorno",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
            cover.transform.SetParent(transform, false);
            cover.renderMode = RenderMode.ScreenSpaceOverlay;
            cover.sortingOrder = 30000;
            var shade = Layer(cover.transform,"Transição",T.space);
            for (float elapsed = 0; elapsed < T.transition; elapsed += Time.unscaledDeltaTime)
            {
                var color = T.space;
                color.a = Mathf.SmoothStep(.48f,0f,elapsed / T.transition);
                shade.color = color;
                yield return null;
            }
            Destroy(cover.gameObject);
        }

        private void Start()
        {
            current = this;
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

        private static void Ship(Canvas canvas)
        {
            foreach (var text in canvas.GetComponentsInChildren<TMP_Text>(true))
            {
                switch (text.name)
                {
                    case "Campaign Base Instructions":
                        Type(text,21,true,T.gold);
                        break;
                    case "Souls Label": case "Resources Label": Type(text,21,true); break;
                    case "Campaign Status": Type(text,18,false,T.secondary); break;
                }
            }
            var map = canvas.GetComponentInChildren<CampaignPlanetNavigation>(true);
            if (!map) return;
            Enter(map.gameObject);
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
                    case "Purification Meter": Slice(image,T.fill,T.gold); break;
                }
            }
            foreach (var text in map.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.GetComponentInParent<CampaignPlanetMarker>(true)) continue;
                switch (text.name)
                {
                    case "Map Title": case "Planet Name": Type(text, T.titleSize * 2, true); break;
                    case "Description": Type(text,T.copySize * 1.75f,false,T.secondary); break;
                    case "Rewards Title": Type(text,16,true,T.violet); break;
                    case "Resource Drops": Type(text,22,true,T.light); break;
                    case "Map Controls": case "Next Objective": Type(text,17,false,T.secondary); break;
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

        private static void Tree(Canvas canvas)
        {
            Enter(canvas.gameObject);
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
                    case "Campaign Skill Detail Card": Panel(img); break;
                    case "Detail Icon Backing": Slice(img,T.inset,Color.white); break;
                    case "Card Accent": case "Graph Accent": img.enabled = false; break;
                    case "Header Divider": case "Purchase Divider": Rule(img); break;
                }
            }
            foreach (var text in canvas.GetComponentsInChildren<TMP_Text>(true))
            {
                switch (text.name)
                {
                    case "Skill Panel Title": Type(text,T.titleSize * 2,true); break;
                    case "Campaign Tree Wallet": Type(text,21,true,T.light); break;
                    case "Campaign Skill Detail Title": Type(text,28,true); break;
                    case "Campaign Skill Details": Type(text,T.copySize * 1.85f,false,T.secondary); break;
                    case "Campaign Skill Price": Type(text,22,true,T.gold); break;
                    case "Campaign Tree Status": Type(text,T.captionSize * 1.7f,true,T.gold); break;
                    case "Hint": Type(text,18,false,T.secondary); break;
                }
            }
            foreach (var b in canvas.GetComponentsInChildren<Button>(true))
                if (!b.TryGetComponent<CampaignSkillTreeNodeView>(out _)) Action(b,b.name == "Buy Selected Campaign Skill");
        }
    }
}
