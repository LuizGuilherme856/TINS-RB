using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    internal sealed class CampaignDevMenu
    {
        private const float CheatsX = -366, WorldsX = -30, MissionsX = 329;
        private readonly CampaignCatalog catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
        private readonly List<Button> cheats = new(), worlds = new(), missions = new();
        private readonly List<Action> refreshFlags = new();
        private readonly List<(string title, DevPoint point, int node)> destinations = new();
        private CampaignPanel panel;
        private CampaignPlanet[] planets;
        private TMP_Text heading;
        private Button back, end;
        private int selected;

        internal static void Open()
        {
            if (!CampaignDev.Available || CampaignMissionVignette.IsLoading) return;
            var menu = new CampaignDevMenu();
            if (!menu.catalog) return;
            menu.planets = menu.catalog.planets.Where(p => p != null && p.AvailableInEdition).ToArray();
            if (menu.planets.Length == 0) return;
            string id = CampaignMissionRuntime.Active ? CampaignMissionRuntime.Active.Planet.id : "nivora";
            menu.selected = Mathf.Max(0, Array.FindIndex(menu.planets, p => p.id == id));
            menu.Show();
        }

        private Button Choice(string text, float x, float y, float width, UnityEngine.Events.UnityAction click,
            bool primary = false, float height = 48)
        {
            var label = panel.Choice(text, y, click, x, width, primary, height);
            Type(label, height < 44 ? 20 : 23, true);
            label.fontSizeMin = 14;
            var button = label.GetComponentInParent<Button>();
            button.name = text;
            return button;
        }

        private void Show()
        {
            panel = CampaignPanel.Open("Dev Menu", pause: true, width: 1160, height: 674);
            if (!panel) return;
            cheats.Clear();
            worlds.Clear();
            missions.Clear();
            refreshFlags.Clear();
            bool testing = CampaignDev.TestProfile != null;
            panel.Label("Cheats", 202, 25, 38, T.light, CheatsX, 320, strong: true);
            panel.Label("Destino", 202, 25, 38, T.light, WorldsX, 270, strong: true);
            heading = panel.Label("", 202, 25, 38, T.light, MissionsX, 398, strong: true);
            foreach (float x in new[] { -179f, 121f })
                Place(Layer(panel.Card, "Divisória", T.raised).rectTransform, Center, x, -5, 3, 434);

            Toggle("Recursos infinitos", () => CampaignDev.ResourcesFree, on => CampaignDev.ResourcesFree = on);
            Toggle("Munição infinita", () => CampaignDev.UnlimitedAmmo, on => CampaignDev.UnlimitedAmmo = on);
            Toggle("Flash infinito", () => CampaignDev.UnlimitedFlash, on => CampaignDev.UnlimitedFlash = on);
            Toggle("Fornalha invencível", () => CampaignDev.ProtectFurnace, on => CampaignDev.ProtectFurnace = on);
            Toggle("Casco invencível", () => CampaignDev.ProtectHull, on => CampaignDev.ProtectHull = on);
            cheats.Add(Choice("Desativar todos", CheatsX, -150, 322, () =>
            {
                CampaignDev.DisableCheats();
                foreach (var refresh in refreshFlags) refresh();
            }));
            panel.Label("O Flash precisa estar desbloqueado.", -202, 16, 36, T.secondary, CheatsX, 338);

            for (int i = 0; i < planets.Length; i++)
            {
                int id = i;
                worlds.Add(Choice(planets[i].displayName, WorldsX, 152 - 57 * i, 252, () => Select(id, true)));
            }
            if (!CampaignEdition.Demo)
                worlds.Add(Choice("Final e pós-jogo", WorldsX, 152 - 57 * planets.Length, 252,
                    () => Select(planets.Length, true)));

            int count = Mathf.Max(SurfaceNode.Map.Length + 1, planets.Max(p => p.missionsToPurify));
            for (int i = 0; i < count; i++)
            {
                int row = i;
                missions.Add(Choice("Missão", MissionsX, 158 - 41 * i, 376, () => Confirm(row), height: 38));
            }
            var rule = Layer(panel.Card, "Rodapé", T.muted);
            Place(rule.rectTransform, Center, 0, -241, 1044, 6);
            Rule(rule);
            back = Choice("Voltar", -417, -281, 208, panel.Close, true);
            if (testing) end = Choice("Encerrar teste", 385, -281, 264, () =>
            {
                panel.Close();
                CampaignDev.EndTest();
            });
            panel.Label(testing ? "Teste ativo  ·  Progresso temporário" :
                "Os atalhos usam uma cópia da campanha. Os cheats valem na partida atual.",
                -281, 19, 49, testing ? T.gold : T.secondary, testing ? -30 : 110, testing ? 520 : 796);
            Select(selected, false);
            EventSystem.current?.SetSelectedGameObject(worlds[selected].gameObject);
        }

        private void Toggle(string name, Func<bool> read, Action<bool> write)
        {
            var button = Choice(name, CheatsX, 152 - 57 * cheats.Count, 322, () =>
            {
                write(!read());
                foreach (var refresh in refreshFlags) refresh();
            });
            var label = button.GetComponentInChildren<TMP_Text>();
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.margin = new Vector4(10, 0, 65, 0);
            var state = panel.Label("", 0, 20, 34, strong: true, width: 60);
            state.transform.SetParent(button.transform, false);
            Place(state.rectTransform, Center, 115, 1, 60, 34);
            state.alignment = TextAlignmentOptions.MidlineRight;
            var skin = button.GetComponent<UIActionSkin>();
            void Refresh()
            {
                state.text = read() ? "Sim" : "Não";
                state.color = read() ? T.light : T.secondary;
                skin.Accent(read() ? T.light : null);
            }
            cheats.Add(button);
            refreshFlags.Add(Refresh);
            Refresh();
        }

        private void Select(int id, bool focus)
        {
            selected = id;
            destinations.Clear();
            for (int i = 0; i < worlds.Count; i++)
                worlds[i].GetComponent<UIActionSkin>().Accent(i == id ? T.light : null);
            if (id == planets.Length)
            {
                heading.text = "Final e pós-jogo";
                destinations.Add(("Missão do Sol", DevPoint.Sun, -1));
                destinations.Add(("Epílogo na nave", DevPoint.Reunion, -1));
                destinations.Add(("Nave após os créditos", DevPoint.Postgame, -1));
            }
            else
            {
                var world = planets[id];
                heading.text = "Testar em " + world.displayName;
                if (SurfaceNode.UsesMap(world.id))
                {
                    destinations.Add(("Defesa da nave", DevPoint.Orbit, -1));
                    for (int i = 0; i < SurfaceNode.Map.Length; i++)
                    {
                        string name = SurfaceNode.Title(i, world.id);
                        if (SurfaceNode.Map[i].Kind == Contract.Rescue) name += " · Resgate";
                        destinations.Add(($"{i + 1:00}   {name}", DevPoint.Surface, i));
                    }
                }
                else
                {
                    for (int i = 0; i < world.missionsToPurify; i++)
                    {
                        string name = i == 0 ? "Tutorial" : i == world.missionsToPurify - 1 ? "Defesa final" : "Defesa";
                        destinations.Add(($"{i + 1:00}   {name}", DevPoint.Surface, i));
                    }
                }
            }
            for (int i = 0; i < missions.Count; i++)
            {
                var button = missions[i];
                button.gameObject.SetActive(i < destinations.Count);
                if (!button.gameObject.activeSelf) continue;
                button.name = button.GetComponentInChildren<TMP_Text>().text = destinations[i].title;
                button.GetComponent<UIActionSkin>().Accent(destinations[i].point == DevPoint.Orbit ? T.gold : null);
            }
            Navigate();
            if (focus) EventSystem.current?.SetSelectedGameObject(missions[0].gameObject);
        }

        private void Navigate()
        {
            void Column(List<Button> buttons, int count, Button left, Button right, Button bottom)
            {
                for (int i = 0; i < count; i++)
                    buttons[i].navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit, selectOnLeft = left, selectOnRight = right,
                        selectOnUp = i > 0 ? buttons[i - 1] : bottom,
                        selectOnDown = i + 1 < count ? buttons[i + 1] : bottom
                    };
            }
            Column(cheats, cheats.Count, null, worlds[selected], back);
            Column(worlds, worlds.Count, cheats[0], missions[0], back);
            Column(missions, destinations.Count, worlds[selected], null, end ? end : back);
            back.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnUp = cheats[cheats.Count - 1], selectOnRight = end ? end : missions[destinations.Count - 1],
                selectOnDown = cheats[0] };
            if (end) end.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnLeft = back, selectOnUp = missions[destinations.Count - 1], selectOnDown = missions[0] };
        }

        private void Confirm(int row)
        {
            var entry = destinations[row];
            var planet = selected < planets.Length ? planets[selected] : catalog.GetPlanet("varkora");
            panel.Close();
            bool leaving = false;
            var popup = CampaignPanel.Open("Iniciar teste?", () =>
            {
                if (leaving) return;
                Show();
                EventSystem.current?.SetSelectedGameObject(missions[row].gameObject);
            }, true, 792, 454);
            popup.Label((selected < planets.Length ? planet.displayName + "   /   " : "") + entry.title,
                74, 27, 58, T.light, strong: true);
            var note = popup.Label("A partida atual será encerrada. O teste usa uma cópia temporária e não altera o seu save.",
                -3, 21, 86, T.secondary);
            popup.Choice("Cancelar", -132, popup.Close, -165, 286);
            popup.Choice("Iniciar teste", -132, () =>
            {
                leaving = CampaignDev.Jump(catalog, planet, entry.point, entry.node);
                if (leaving) popup.Close();
                else note.text = "Destino indisponível nesta versão.";
            }, 165, 286, true);
        }
    }
}
