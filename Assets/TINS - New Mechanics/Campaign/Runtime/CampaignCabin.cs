using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using static TINS.Campaign.CampaignText;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    public sealed partial class CampaignBaseController
    {
        private void OpenCabin()
        {
            if (CampaignJourneyPopup.Show(profile, "cat-trip", OpenCabin)) return;
            var panel = OpenCabinPanel(Get("ship.expeditions"), 1232, 690);
            if (!panel) return;
            var terminal = panel.gameObject.AddComponent<ExpeditionTerminal>();
            terminal.Build(panel, profile, catalog,
                () => { panel.Close(); OpenCabinPosts(); },
                () => { panel.Close(); OpenCabinFurniture(); },
                Refresh);
        }

        private CampaignPanel OpenCabinPanel(string title, int width, int height)
        {
            var panel = CampaignPanel.Open(title, ReleaseRecords, true, width, height);
            if (!panel) return null;
            SetPlayerPaused(true);
            playerInput?.SetPauseInputBlocked(true);
            return panel;
        }

        private void BackToExpeditions(CampaignPanel panel)
        {
            panel.Close();
            OpenCabin();
        }

        private void OpenCabinPosts()
        {
            var panel = OpenCabinPanel(Get("voyage.posts"), 946, 620);
            if (!panel) return;

            var cats = profile.planetProgress.Where(cat => cat != null && cat.rescued).ToArray();
            panel.Choice(Get("ship.back"), -230, () => BackToExpeditions(panel), -230, 330)
                .GetComponentInParent<Button>().name = "Back button · Posts";

            if (cats.Length == 0)
            {
                panel.Label(Get("ship.noCats"), 15, 25, 150, T.secondary);
                return;
            }

            int catIndex = 0, post = Mathf.Clamp(cats[0].post, 0, Voyage.Roles.Length - 1);
            TMP_Text role = null, effect = null, occupied = null, assign = null;
            Button assignButton = null;
            var name = panel.Label("", 132, 26, 50, T.ink, -215, 376, strong: true);
            name.richText = false;
            var portrait = Layer(panel.Card, "Cat portrait", Color.white);
            Place(portrait.rectTransform, Center, -215, 6, 192, 192);
            portrait.preserveAspect = true;
            var status = panel.Label("", -108, 22, 40, T.light, -215, 374);

            panel.ArrowChoice("Previous cat", false, -392, 6, () => ChangeCat(-1), 64);
            panel.ArrowChoice("Next cat", true, -39, 6, () => ChangeCat(1), 64);

            panel.Label(Get("voyage.post.select"), 132, 22, 38, T.secondary, 209, 388, strong: true);
            role = panel.Choice("", 70, () => ChangePost(1), 209, 264);
            panel.ArrowChoice("Previous post", false, 42, 70, () => ChangePost(-1), 56);
            panel.ArrowChoice("Next post", true, 376, 70, () => ChangePost(1), 56);
            effect = panel.Label("", -4, 23, 74, T.ink, 209, 386);
            occupied = panel.Label("", -90, 19, 58, T.gold, 209, 388);
            assign = panel.Choice("", -230, Commit, 224, 330, true);
            assignButton = assign.GetComponentInParent<Button>();

            void ChangeCat(int delta)
            {
                catIndex = (catIndex + delta + cats.Length) % cats.Length;
                post = Mathf.Clamp(cats[catIndex].post, 0, Voyage.Roles.Length - 1);
                UpdatePosts();
            }

            void ChangePost(int delta)
            {
                post = (post + delta + Voyage.Roles.Length) % Voyage.Roles.Length;
                UpdatePosts();
            }

            bool CanAssign(CampaignPlanetProgress cat) => !cat.away && cat.recovery <= 0 &&
                (post == 0 || !cats.Any(other => other != cat && other.post == post));

            void Commit()
            {
                var cat = cats[catIndex];
                if (!CanAssign(cat)) return;
                int old = cat.post;
                bool followed = cat.accompany;
                cat.accompany = false;
                cat.post = post;
                if (!profile.Save())
                {
                    cat.post = old;
                    cat.accompany = followed;
                    CampaignAudio.Request(CampaignCue.Error);
                }
                UpdatePosts();
            }

            void UpdatePosts()
            {
                var cat = cats[catIndex];
                name.text = cat.catName;
                portrait.sprite = CatPortraits.ForCoat(cat.catCoat);
                portrait.enabled = portrait.sprite;
                status.text = ExpeditionTerminal.Status(cat);
                status.color = CampaignProfile.AvailableForTrip(cat) ? T.light : T.gold;
                role.text = Get("voyage.role." + post);
                effect.text = Get("voyage.role.effect." + post);
                var worker = post == 0 ? null : cats.FirstOrDefault(other => other.post == post);
                occupied.richText = false;
                occupied.text = post == 0 ? "" : worker == null ? Get("voyage.post.free") : worker.catName;
                assign.text = Get(post == 0 ? "voyage.post.rest" : "voyage.post.assign");
                assignButton.interactable = CanAssign(cat);
                panel.RefreshNavigation();
            }

            UpdatePosts();
            panel.StartCoroutine(UpdateClock());
            System.Collections.IEnumerator UpdateClock()
            {
                while (panel)
                {
                    yield return new WaitForSecondsRealtime(1);
                    if (panel) UpdatePosts();
                }
            }
        }

        private void OpenCabinFurniture(bool fromShelter = false)
        {
            var panel = OpenCabinPanel(Get("voyage.furniture"), 1192, 686);
            if (!panel) return;
            var fittings = FindFirstObjectByType<ShipFittings>() ?? panel.gameObject.AddComponent<ShipFittings>();
            int gift = 0;
            var balance = panel.Label("", 278, 24, 44, T.light, 405, 261);
            int count = Voyage.Gifts.Length;
            var prices = new TMP_Text[count];
            var cards = new Button[count];
            var marks = new Image[count];
            Button buyButton = null, back = null;
            TMP_Text current = null, buy = null;
            for (int i = 0; i < count; i++)
            {
                int index = i;
                int row = i / 4;
                float x = (i % 4 - (row == 0 ? 1.5f : 1f)) * 268;
                float y = 124 - row * 205;
                var caption = panel.Choice("", y, () =>
                {
                    gift = index;
                    UpdateFurniture();
                    if (buyButton.interactable)
                        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(buyButton.gameObject);
                }, x, 254, height: 192);
                var card = cards[i] = caption.GetComponentInParent<Button>();
                card.name = Voyage.Gifts[i];
                var doubleClick = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
                doubleClick.callback.AddListener(data =>
                {
                    if (data is PointerEventData pointer && pointer.button == PointerEventData.InputButton.Left &&
                        pointer.clickCount == 2 && gift == index && buyButton.IsInteractable())
                        Purchase();
                });
                card.gameObject.AddComponent<EventTrigger>().triggers.Add(doubleClick);
                caption.enabled = false;
                var icon = Layer(card.transform, "Móvel", Color.white);
                icon.sprite = fittings.Preview(i);
                icon.preserveAspect = true;
                Place(icon.rectTransform, Center, 0, 49, 63, 63);
                var mark = marks[i] = Layer(card.transform, "Selecionado", T.gold);
                mark.sprite = T.diamondFull;
                Place(mark.rectTransform, Center, -91, 60, 22, 22);
                TMP_Text Line(string text, float top, float size, Color tint, float height, bool strong = false)
                {
                    var label = panel.Label(text, top, size, height, tint, 0, 225, strong: strong);
                    label.transform.SetParent(card.transform, false);
                    return label;
                }
                Line(Get("voyage.gift." + i), 2, 23, T.ink, 29, strong: true);
                Line(Get("voyage.gift.effect." + i), -30, 17, T.secondary, 38);
                prices[i] = Line("", -65, 21, T.light, 32);
            }
            back = panel.Choice(Get("ship.back"), -252, () =>
            {
                if (!fromShelter) { BackToExpeditions(panel); return; }
                panel.Close();
                StartCoroutine(ReopenShelter());
            }, -349, 284).GetComponentInParent<Button>();
            System.Collections.IEnumerator ReopenShelter()
            {
                yield return null;
                Visit(BaseStationType.Shelter);
            }
            current = panel.Label("", -252, 24, 57, T.gold, 0, 380);
            void Purchase()
            {
                profile.BuyCabinItem(gift);
                fittings.Decorate(profile);
                UpdateFurniture();
                Refresh();
            }
            buy = panel.Choice("", -252, Purchase, 349, 284, true);
            buyButton = buy.GetComponentInParent<Button>();
            buyButton.name = "Buy furniture";

            void UpdateFurniture()
            {
                balance.text = CampaignCatalog.SoulBalance(profile.souls);
                current.text = Get("voyage.gift." + gift);
                for (int i = 0; i < count; i++)
                {
                    marks[i].enabled = gift == i;
                    prices[i].text = profile.Owns(i) ? Get("voyage.installed") :
                        CampaignCatalog.Price("almas", Voyage.Price[i], profile.souls);
                }
                buy.text = Get(profile.Owns(gift) ? "voyage.installed" : "ship.buy");
                buyButton.interactable = !profile.Owns(gift) && (CampaignOptions.InfiniteResources || profile.souls >= Voyage.Price[gift]);
                panel.RefreshNavigation();
                foreach (var card in cards) card.navigation = new Navigation { mode = Navigation.Mode.Automatic };
                buyButton.navigation = back.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            }
            UpdateFurniture();
        }
    }
}
