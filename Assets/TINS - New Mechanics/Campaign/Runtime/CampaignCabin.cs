using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static TINS.Campaign.CampaignText;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    public sealed partial class CampaignBaseController
    {
        private void OpenCabin()
        {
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
            var name = panel.Label("", 132, 26, 50, T.ink, -215, 376);
            name.richText = false;
            var portrait = Layer(panel.Card, "Cat portrait", Color.white);
            Place(portrait.rectTransform, Center, -215, 6, 192, 192);
            portrait.preserveAspect = true;
            var status = panel.Label("", -108, 22, 40, T.light, -215, 374);

            panel.ArrowChoice("Previous cat", false, -392, 6, () => ChangeCat(-1), 64);
            panel.ArrowChoice("Next cat", true, -39, 6, () => ChangeCat(1), 64);

            panel.Label(Get("voyage.post.select"), 132, 22, 38, T.secondary, 209, 388);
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

        private void OpenCabinFurniture()
        {
            var panel = OpenCabinPanel(Get("voyage.furniture"), 860, 540);
            if (!panel) return;

            int gift = 0;
            TMP_Text item = null, effect = null, price = null, buy = null;
            Button buyButton = null;
            var balance = panel.Label("", 131, 23, 42, T.light);
            panel.ArrowChoice("Previous item", false, -295, 52, () => ChangeGift(-1), 60);
            item = panel.Choice("", 52, () => ChangeGift(1), 0, 500);
            panel.ArrowChoice("Next item", true, 295, 52, () => ChangeGift(1), 60);
            effect = panel.Label("", -23, 25, 67, T.ink);
            price = panel.Label("", -91, 22, 48, T.gold);
            panel.Choice(Get("ship.back"), -185, () => BackToExpeditions(panel), -190, 300)
                .GetComponentInParent<Button>().name = "Back button · Furniture";
            buy = panel.Choice("", -185, () =>
            {
                profile.BuyCabinItem(gift);
                FindFirstObjectByType<ShipFittings>()?.Decorate(profile);
                UpdateFurniture();
                Refresh();
            }, 190, 316, true);
            buyButton = buy.GetComponentInParent<Button>();

            void ChangeGift(int delta)
            {
                gift = (gift + delta + Voyage.Gifts.Length) % Voyage.Gifts.Length;
                UpdateFurniture();
            }

            void UpdateFurniture()
            {
                balance.text = CampaignCatalog.SoulBalance(profile.souls);
                item.text = Get("voyage.gift." + gift);
                effect.text = Get("voyage.gift.effect." + gift);
                bool installed = profile.Owns(gift);
                price.text = installed ? Get("voyage.installed") : CampaignCatalog.Price("almas", Voyage.Price[gift], profile.souls);
                buy.text = installed ? Get("voyage.installed") : Get("ship.buy");
                buyButton.interactable = !installed && profile.souls >= Voyage.Price[gift];
                panel.RefreshNavigation();
            }

            UpdateFurniture();
        }
    }
}
