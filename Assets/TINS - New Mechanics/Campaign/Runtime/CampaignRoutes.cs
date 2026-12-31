using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    // The numeric positions are persistent save IDs. Never reorder existing entries.
    internal readonly struct SurfaceNode
    {
        internal readonly string Name;
        internal readonly Contract Kind;
        internal readonly int Requirement, Difficulty;
        internal SurfaceNode(string name, Contract kind, int previous, int difficulty)
        {
            Name = name;
            Kind = kind;
            Requirement = previous;
            Difficulty = difficulty;
        }

        internal static readonly SurfaceNode[] Map = {
            new("Pouso",Contract.Defense,0,1),
            new("Minas",Contract.Expedition,1,2),
            new("Refúgio",Contract.Defense,1,2),
            new("Distrito norte",Contract.Network,2,3),
            new("Lago",Contract.Expedition,4,3),
            new("Travessia",Contract.Escort,2,3),
            new("Linha de defesa",Contract.Network,4,4),
            new("Comboio",Contract.Escort,1,3),
            new("Coração",Contract.Confrontation,8|16,5),
            new("Berço da entidade",Contract.Sacrifice,1,3)
        };
        internal const int Boss = 8;
        internal static int Count(string id) => id switch { "nivora" => 2, "marevia" => 3, "varkora" => 5, _ => 4 };
        internal static bool UsesMap(string id) => id != "velaria" && id != "sun";
        internal static bool Open(int mask, int id) => id >= 0 && id < Map.Length &&
            (id == 0 || (mask & Map[id].Requirement) != 0 || (mask & (1 << id)) != 0);
        internal static string Title(int i, string world) => i switch
        {
            0 => world == "nivora" ? "Pouso congelado" : "Zona de pouso",
            1 => world == "nivora" ? "Minas de gelo" : "Minas abandonadas",
            3 => "Defesa de " + Count(world) + " Fornalhas",
            4 => world == "nivora" ? "Lago congelado" : "Vale profundo",
            8 => "Chefe planetário",
            _ => Map[i].Name
        };
        internal static string Goal(Contract k) => k switch
        {
            Contract.Network => "Abasteça as sobreviventes. Salve todas para ganhar +25%.",
            Contract.Sacrifice => "Intercepte a horda e destrua o coração antes do nascimento.",
            Contract.Escort => "Leve a Fornalha até o fim da rota.",
            Contract.Expedition => "Proteja a mochila do gato e acenda as tochas até a Fornalha.",
            Contract.Confrontation => "Alimente a Fornalha e derrote o chefe.",
            _ => "Defenda a Fornalha e amplie a luz com almas."
        };
    }

    public sealed partial class CampaignProfile
    {
        internal int RouteMask(CampaignPlanet p)
        {
            var data = FindPlanet(p.id, false);
            if (data == null)
                return 0;
            if (data.surfaceNodes != 0)
                return data.surfaceNodes;
            // Legacy campaigns keep access to their reached stage.
            int n = data.missionsCompleted;
            // Legacy purification covered only the original nine nodes.
            return IsPurified(p) ? 511 : n >= 3 ? 7 | 8 | 16 : n == 2 ? 3 : n == 1 ? 1 : 0;
        }
        // Only Kepler has a ship battle. Planet prerequisites are still checked by IsUnlocked.
        internal bool ClearedOrbit(CampaignPlanet p) => p.id != "nivora" ||
            MissionsOn(p.id) > 0 || FindPlanet(p.id, false)?.orbitClear == true;
        internal bool ClearOrbit(string id)
        {
            var record = FindPlanet(id, true);
            bool was = record.orbitClear;
            int previousStage = record.nodoaPreviousStage, order = record.nodoaRecoilOrder;
            bool pending = record.nodoaRecoilPending;
            if (!was) QueueRecoil(record, 0);
            record.orbitClear = true;
            if (Save())
                return true;
            record.orbitClear = was;
            record.nodoaPreviousStage = previousStage;
            record.nodoaRecoilOrder = order;
            record.nodoaRecoilPending = pending;
            return false;
        }
        internal void CompleteRoute(CampaignPlanet p, int node)
        {
            if (node < 0)
            {
                CompleteMission(p);
                return;
            }
            if (p.id == "velaria")
            {
                if (node == MissionsOn(p.id))
                    CompleteMission(p);
                else
                    AddResource(p.rewardResourceId, p.rewardPerMission);
                return;
            }
            var record = FindPlanet(p.id, true);
            bool wasPurified = IsPurified(p);
            int previous = record.missionsCompleted;
            int mask = RouteMask(p);
            bool first = (mask & (1 << node)) == 0;
            record.surfaceNodes = mask | (1 << node);
            if (node == SurfaceNode.Boss)
                record.missionsCompleted = p.missionsToPurify;
            else if (first && !IsPurified(p))
                record.missionsCompleted = Mathf.Min(p.missionsToPurify - 1, record.missionsCompleted + 1);
            if (!wasPurified && IsPurified(p)) MarkNodoaRecoil(p, record, previous);
            AddResource(p.rewardResourceId, p.rewardPerMission);
        }
        internal CampaignPlanetProgress TrailCat()
        {
            // Prefer the companion selected on the ship. Never borrow a cat on duty.
            CampaignPlanetProgress free = null;
            foreach (var cat in planetProgress)
            {
                if (cat == null || !cat.rescued || cat.away || cat.recovery > 0 || cat.post != 0) continue;
                if (cat.accompany) return cat;
                free ??= cat;
            }
            return free;
        }

        internal string TrailRequirement => planetProgress.Any(c => c != null && c.rescued)
            ? "É preciso ter um gato livre. Verifique o Abrigo e as expedições."
            : "Faça amizade com o gato na defesa do setor 03 e vença a missão.";

        internal bool HasCat(string id) => FindPlanet(id, false)?.rescued == true;
        internal int AttemptCount => logbook.missions.Sum(r => r.attempts);
    }

    public sealed partial class CampaignBaseController
    {
        private string requestedOrbit;
        private void RouteBoard(int index)
        {
            var p = catalog.planets[index];
            if (!profile.ClearedOrbit(p))
            {
                requestedOrbit = p.id;
                OpenCannon();
                return;
            }
            if (planetNavigation)
            {
                if (currentPanel == Panel.None) ShowMissionBoard();
                if (currentPanel == Panel.Missions) planetNavigation.OpenSurface(index);
                return;
            }
            CampaignPlanetRotation globe = null;
            bool fromShip = currentPanel == Panel.None;
            var view = CampaignPanel.Open(p.displayName + "   /   Missões", () =>
            {
                globe?.Release();
                if (fromShip)
                    ReleaseRecords();
            }, fromShip, 1232, 690);
            if (!view)
                return;
            if (fromShip)
            {
                SetPlayerPaused(true);
                playerInput?.SetPauseInputBlocked(true);
            }
            int mask = p.id == "velaria" ? (1 << profile.MissionsOn(p.id)) - 1 : profile.RouteMask(p), current = 0;
            globe = new CampaignPlanetRotation(p.id, CampaignPlanetRotation.StageFor(profile.MissionsOn(p.id), p.missionsToPurify));
            var disk = Layer(view.Card, "Planeta", new Color32(147, 134, 203, 125));
            disk.raycastTarget = false;
            Place(disk.rectTransform, Center, -164, 0, 452, 452);
            disk.sprite = globe.Frame(0);
            disk.enabled = disk.sprite;
            view.StartCoroutine(Rotate());
            System.Collections.IEnumerator Rotate()
            {
                while (disk && disk.enabled)
                {
                    disk.sprite = globe.Frame((int)(Time.unscaledTime * 10) % CampaignPlanetRotation.FrameCount);
                    yield return new WaitForSecondsRealtime(.1f);
                }
            }
            var spots = new Vector2[]{new(-467,10),new(-260,119),new(-260,-95),new(-53,119),new(-53,-95),
                new(-260,205),new(-260,-180),new(-260,10),new(155,10),new(-467,119)};
            var paths = new[] { (0, 1), (0, 2), (1, 3), (2, 4), (1, 5), (2, 6), (0, 7), (3, 8), (4, 8), (0, 9) };
            if (p.id == "velaria")
            {
                spots = new[] { new Vector2(-457, 0), new Vector2(-255, 0), new Vector2(-53, 0), new Vector2(149, 0) };
                paths = new[] { (0, 1), (1, 2), (2, 3) };
            }
            foreach (var (a, b) in paths)
            {
                var d = spots[b] - spots[a];
                var edge = Layer(view.Card, "Rota", (mask & (1 << a)) != 0 ? T.light : T.muted);
                edge.raycastTarget = false;
                Place(edge.rectTransform, Center, (spots[b].x + spots[a].x) / 2, (spots[b].y + spots[a].y) / 2, d.magnitude, 3);
                edge.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
            var info = view.Label("", 88, 21, 238, T.ink, 421, 310);
            var challenges = view.Label("", -101, 17, 144, T.light, 420, 322);
            var choices = new TMP_Text[spots.Length];
            bool city = p.id == "velaria";
            int progress = profile.MissionsOn(p.id);
            bool Ready(int i) => city ? i <= progress : SurfaceNode.Open(mask, i) &&
                (SurfaceNode.Map[i].Kind != Contract.Expedition || profile.TrailCat() != null);
            bool Done(int i) => city ? i < progress : (mask & (1 << i)) != 0;
            string Name(int i) => SurfaceMissionMap.Mode(city ? Contract.Defense : SurfaceNode.Map[i].Kind) + " · " + (i + 1);
            Contract Kind(int i) => city ? Contract.Defense : SurfaceNode.Map[i].Kind;
            TMP_Text launch = null;
            var skulls = new Image[5];
            for (int i = 0; i < spots.Length; i++)
            {
                int id = i;
                choices[i] = view.Choice("", spots[i].y, () => Select(id), spots[i].x, 184);
                choices[i].enableAutoSizing = true;
                choices[i].fontSizeMin = 13;
                choices[i].fontSizeMax = 19;
                var icon = Layer(choices[i].transform.parent, "Tipo", T.ink);
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                icon.sprite = Kind(i) switch
                {
                    Contract.Expedition => T.jewel,
                    Contract.Confrontation or Contract.Sacrifice => Skull(),
                    Contract.Escort => T.arrowLarge,
                    Contract.Network => T.moveAll,
                    _ => T.crest
                };
                Place(icon.rectTransform, Center, -70, 0, 20, 20);
                choices[i].rectTransform.offsetMin = new Vector2(39, 4);
            }
            launch = view.Choice("Embarcar", -219, () =>
            {
                if (!Ready(current))
                    return;
                view.Close();
                Fly(index, current);
            }, 417, 285, true);
            view.Choice("Voltar", -258, view.Close, -455, 190);
            view.Label("•  Disponível      +  Concluída      –  Bloqueada", -258, 17, 40, T.muted, -45, 534);
            for (int i = 0; i < 5; i++)
            {
                var skull = Layer(view.Card, "Dificuldade", T.gold);
                Place(skull.rectTransform, Center, 351 + i * 35, 222, 26, 26);
                skull.sprite = Skull();
                skull.raycastTarget = false;
                skulls[i] = skull;
            }
            void Select(int id)
            {
                current = id;
                for (int j = 0; j < choices.Length; j++)
                {
                    choices[j].text = (Done(j) ? "+ " : Ready(j) ? "• " : "– ") + (Kind(j) switch
                    {
                        Contract.Network => "Defesa x" + SurfaceNode.Count(p.id),
                        Contract.Confrontation => "Chefe",
                        Contract.Sacrifice => "Sacrifício",
                        Contract.Defense when !city => "Defesa",
                        Contract.Expedition => "Exploração",
                        _ => Name(j)
                    });
                    choices[j].color = id == j ? T.gold : Done(j) ? T.light : Ready(j) ? T.ink : T.muted;
                }
                int difficulty = city ? id + 1 : SurfaceNode.Map[id].Difficulty;
                for (int j = 0; j < 5; j++)
                    skulls[j].color = j < difficulty ? T.gold : T.muted;
                var kind = Kind(id);
                string prior = city ? Name(Mathf.Max(0, id - 1)) : id == 8 ? Name(3) + " ou " + Name(4) : "";
                if (!city && id != 8)
                for (int j = 0; j < spots.Length; j++)
                if ((SurfaceNode.Map[id].Requirement & (1 << j)) != 0)
                    prior = Name(j);
                info.text = Name(id) + "\n" + (Done(id) ? "Concluída" : Ready(id) ? "Disponível" : "Bloqueada") + "\n" + (Ready(id) ? SurfaceNode.Goal(kind) : kind == Contract.Expedition && SurfaceNode.Open(mask, id) ? profile.TrailRequirement : "Conclua " + prior + " primeiro.") + "\n\n" +
                    (!city && id == 2 && !profile.HasCat(p.id) ? "Gato disponível na defesa" : CampaignCatalog.Amount("almas", p.victorySouls) + "   " + CampaignCatalog.Amount(p.rewardResourceId, p.rewardPerMission));
                challenges.text = Ready(id) ? SideGoals.Preview(profile, p, kind, id) : "";
                launch.GetComponentInParent<Button>().interactable = Ready(id);
                view.RefreshNavigation();
            }
            int next = 0;
            for (int j = 0; j < choices.Length; j++)
            if (Ready(j) && !Done(j))
            {
                next = j;
                break;
            }
            Select(Mathf.Max(0, next));
        }
        private static Sprite skullIcon;
        internal static Sprite Skull()
        {
            if (skullIcon)
                return skullIcon;
            var bits = new[] { "001111100", "011111110", "111111111", "100111001", "100111001", "111101111", "011111110", "001010100", "001010100" };
            var tex = new Texture2D(9, 9, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < 9; y++)
            for (int x = 0; x < 9; x++)
                tex.SetPixel(x, 8 - y, bits[y][x] == '1' ? Color.white : Color.clear);
            tex.Apply(false, true);
            return skullIcon = Sprite.Create(tex, new Rect(0, 0, 9, 9), Vector2.one * .5f, 16);
        }
    }
}