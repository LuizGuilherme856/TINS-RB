using UnityEngine;
using System.Collections;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    public sealed partial class CampaignBaseController
    {
        private void OpenCannon()
        {
            var p = catalog.GetPlanet(requestedOrbit);
            if (p == null || p.id != "nivora" || !profile.IsUnlocked(catalog, catalog.IndexOf(p.id))) return;
            var view = CampaignPanel.Open(p.displayName, ReleaseOrbit, true, 820, 430);
            if (!view) return;
            SetPlayerPaused(true);
            playerInput?.SetPauseInputBlocked(true);
            var help = view.Label(CampaignText.Format("orbit.blocked", p.displayName), 58, 24, 120);
            var start = view.Choice(CampaignText.Get("orbit.start"), -42, () =>
            {
                if (!Resources.Load<KeplerDefenseData>("KeplerDefense"))
                {
                    help.text = "Não foi possível carregar a defesa da Couraçada.";
                    return;
                }
                view.Close();
                BeginApproach(p);
            }, width: 420, primary: true);
            view.Choice(CampaignText.Get("mission.pause.back"), -110, view.Close, width: 420);
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(start.transform.parent.gameObject);
        }

        private void ReleaseOrbit()
        {
            if (currentPanel == Panel.None) ReleaseRecords();
            else playerInput?.SetPauseInputBlocked(false);
        }

        private void BeginApproach(CampaignPlanet p)
        {
            void StartDefense()
            {
                SetPlayerPaused(true);
                playerInput?.SetPauseInputBlocked(true);
                OpenKepler(p, Resources.Load<KeplerDefenseData>("KeplerDefense"));
            }
            if (!CampaignJourneyPopup.Show(profile, "orbit-defense", StartDefense)) StartDefense();
        }

        private void OpenKepler(CampaignPlanet p, KeplerDefenseData data)
        {
            KeplerDefenseView defense = null;
            var screen = CampaignPanel.Open(p.displayName + "    /    Órbita", () =>
            {
                ReleaseOrbit();
                if (defense && !defense.Battle.Finished)
                {
                    requestedOrbit = p.id;
                    OpenCannon();
                }
            }, true, 1280, 720);
            if (!screen) { ReleaseOrbit(); return; }
            defense = KeplerDefenseView.Create(screen, data, catalog, p.displayName);
            screen.StartCoroutine(DefendKepler(screen, p, defense));
        }

        private IEnumerator DefendKepler(CampaignPanel screen, CampaignPlanet p, KeplerDefenseView defense)
        {
            var opening = !profile.ClearedOrbit(p) ? screen.gameObject.AddComponent<RouteOpening>() : null;
            yield return defense.Play();
            var battle = defense.Battle;
            yield return FinishApproach(screen, p, opening, battle.Hull > 0, battle.Accuracy, battle.ClawHits == 0,
                screen.Label("", 96, 36, 52, T.light, strong: true), screen.Label("", 30, 23, 54), defense);
        }

        private IEnumerator FinishApproach(CampaignPanel screen, CampaignPlanet p, RouteOpening opening,
            bool won, int accuracy, bool protectedHull, TMPro.TMP_Text hint, TMPro.TMP_Text hud,
            KeplerDefenseView defense = null)
        {
            bool fresh = !profile.ClearedOrbit(p);
            int bonus = 0;
            if (won && fresh && profile.AttemptCount >= 2)
            {
                if (protectedHull)
                    bonus += 20;
                if (accuracy >= 65)
                    bonus += 10;
            }
            int amount = won && fresh ? Mathf.RoundToInt(50 * (1 + bonus * .01f)) : 0;
            if (won && fresh)
            {
                profile.souls += amount;
                if (!profile.ClearOrbit(p.id))
                {
                    profile.souls -= amount;
                    won = false;
                }
            }
            if (won && fresh)
            {
                hint.text = hud.text = "";
                yield return opening.Show(screen, p.displayName);
                if (!screen) yield break;
                screen.Close();
                requestedMode = FlightMode.Campaign;
                if (currentPanel == Panel.None) OpenMissionBoard(true);
                if (planetNavigation) planetNavigation.RevealOrbit(catalog.IndexOf(p.id), amount);
                yield break;
            }
            if (opening) Destroy(opening);
            if (defense) defense.gameObject.SetActive(false);
            hint.text = won ? "Rota aberta  •  " + p.displayName : "Aproximação interrompida";
            hud.text = won ? $"+{amount} almas   •   Bônus {bonus}%    •    Precisão {accuracy}%" : "Tente novamente";
            if (won)
                screen.Choice("Ver missões", -70, () =>
                {
                    screen.Close();
                    requestedMode = FlightMode.Campaign;
                    RouteBoard(catalog.IndexOf(p.id));
                }, 0, 350, true);
            else
                screen.Choice("Tentar novamente", -70, () => { screen.Close(); requestedOrbit = p.id; OpenCannon(); }, 0, 350, true);
            screen.Choice(CampaignText.Get("mission.pause.back"), -136, screen.Close, 0, 350);
        }
    }
}
