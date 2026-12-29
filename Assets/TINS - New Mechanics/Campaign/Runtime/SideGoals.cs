using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TMPro;
namespace TINS.Campaign
{
    internal sealed class SideGoals
    {
        private enum Goal
        {
            Clean, Full, Delivery, Fast, All, Perfect, First, Find, Linked, Intact, Rescue, Hidden, Posts, Saved, Clear, Storm, Elites
        }
        private readonly struct Offer
        {
            internal readonly Goal key;
            internal readonly string text;
            internal readonly int percent;
            internal Offer(Goal id, string label, int amount)
            {
                key = id;
                text = label;
                percent = amount;
            }
            internal string Caption => text + "  +" + percent + "%";
        }
        static List<Offer> Pick(CampaignProfile profile, CampaignPlanet p, Contract type, int node)
        {
            var list = new List<Offer>();
            int played = profile.AttemptCount;
            if (played < 2 || p.id == "sun")
                return list;
            int count = p.id is "velaria" or "nivora" ? 1 : 3;
            switch (type)
            {
                case Contract.Rescue:
                    list.Add(new(Goal.Find, "Encontrar em 2 min", 10));
                    list.Add(new(Goal.First, "Acertar de primeira", 10));
                    list.Add(new(Goal.Rescue, "Voltar sem sustos", 15));
                    list.Add(new(Goal.Clear, "Limpar o entorno", 10));
                    break;
                case Contract.Expedition:
                    if (p.id == "nivora" && profile.MissionsOn(p.id) > 0)
                        list.Add(new(Goal.Storm, "Extrair antes da nevasca", 10));
                    list.Add(new(Goal.All, "Abrir todos os depósitos", 20));
                    list.Add(new(Goal.Hidden, "Encontrar a reserva", 15));
                    list.Add(new(Goal.Posts, "Reativar os dois apoios", 20));
                    if (p.resourceCacheCount >= 3)
                        list.Add(new(Goal.Perfect, "3 acertos perfeitos", 15));
                    break;
                case Contract.Network:
                    list.Add(new(Goal.Linked, "Conectar todas as luzes", 15));
                    list.Add(played % 2 == 0 ? new(Goal.Clean, "Sem sofrer dano", 20) : new(Goal.Intact, "Sem reconstruir", 10));
                    if (played % 2 != 0 && profile.Rank("furnace-repair") > 0)
                        list.Add(new(Goal.Saved, "Recuperar com 1 PV", 10));
                    break;
                default:
                    list.Add(played % 2 == 0 ? new(Goal.Clean, "Fornalha intacta", 15) : new(Goal.Full, "Terminar com vida cheia", 5));
                    if (type == Contract.Defense && p.enemySettings && p.enemySettings.eliteWave.Count > 0)
                        list.Add(new(Goal.Elites, "Derrotar todos os elites", 15));
                    list.Add(new(Goal.Delivery, "Entregar 20 de uma vez", 10));
                    break;
            }
            list.Add(new(Goal.Fast, "Vencer em 4 min", 20));
            int offset = (played + Math.Max(0, node)) % list.Count;
            return list.Skip(offset).Concat(list.Take(offset)).Take(count).ToList();
        }
        internal static string Preview(CampaignProfile profile, CampaignPlanet p, Contract type, int node) =>
            string.Join("\n", Pick(profile, p, type, node).Select(o => p.id == "nivora" ? "Objetivo secundário · " + o.Caption : o.Caption));

        private readonly CampaignMissionRuntime owner;
        private readonly List<Offer> offers;
        private readonly TMP_Text label;
        private float refresh, revealed;
        private readonly CanvasGroup visibility;
        private readonly Action<string> setText;
        private string previous;
        internal int batch;
        internal SideGoals(CampaignMissionRuntime mission, Contract type, int node, TMP_Text anchor)
        {
            owner = mission;
            offers = Pick(owner.Profile, owner.Planet, type, node);
            if (offers.Count == 0 || !anchor)
                return;
            var group = new GameObject("Objetivos secundários", typeof(RectTransform), typeof(CanvasGroup));
            group.transform.SetParent(anchor.transform.parent, false);
            UIChrome.Place((RectTransform)group.transform, new Vector2(0, 1), 190, -108, 332, 106);
            visibility = group.GetComponent<CanvasGroup>();
            visibility.alpha = 0;
            visibility.blocksRaycasts = false;
            label = Hud(anchor, "Objetivos", UIChrome.Center, 0, 0, 332, 106, 18);
            label.transform.SetParent(group.transform, false);
            label.alignment = TextAlignmentOptions.TopLeft;
            setText = UIChrome.PixelText(label);
        }
        internal static TMP_Text Hud(TMP_Text anchor, string name, Vector2 pivot, float x, float y, float w, float h, int size)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            label.transform.SetParent(anchor.transform.parent, false);
            UIChrome.Place(label.rectTransform, pivot, x, y, w, h);
            UIChrome.Type(label, size, true, UIChrome.T.ink);
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            UIChrome.Shadow(label);
            return label;
        }
        private bool Done(Goal goal) => goal switch
        {
            Goal.Clean => !owner.Hit,
            Goal.Full => owner.FullLife,
            Goal.Delivery => batch >= 20,
            Goal.Fast => owner.Elapsed <= 240,
            Goal.Storm => owner.Weather && !owner.Weather.Started,
            Goal.Elites => owner.IsResolved && !UnityEngine.Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None)
                .Any(e => e.IsCampaignElite && e.currentHealth > 0),
            Goal.All => owner.Caches?.Opened == owner.Caches?.Count,
            Goal.Hidden => owner.Field?.Secret == true,
            Goal.Posts => owner.Field?.Posts == 2,
            Goal.Perfect => owner.Caches?.Perfect >= 3,
            Goal.Find => owner.Rescue?.FoundAt <= 120,
            Goal.First => owner.Rescue?.Befriended == true && owner.Rescue.Attempts == 1,
            Goal.Rescue => owner.Rescue?.Befriended == true && !owner.Field.Scared,
            Goal.Clear => owner.Field?.Cleared == true,
            Goal.Linked => owner.Field?.Linked == true,
            Goal.Intact => owner.Field?.Lost == false,
            Goal.Saved => owner.Field?.Saved == true,
            _ => false
        };
        internal void Tick()
        {
            if (!label || owner.Elapsed < 3.75f) return;
            float now = owner.Elapsed;
            if (now >= refresh)
            {
                refresh = now + .25f;
                string Progress(Goal id) => id switch
                {
                    Goal.All when owner.Caches != null => $"  {owner.Caches.Opened}/{owner.Caches.Count}",
                    Goal.Perfect when owner.Caches != null => $"  {Mathf.Min(3, owner.Caches.Perfect)}/3",
                    Goal.Posts => $"  {owner.Field.Posts}/2",
                    Goal.Delivery => $"  {Mathf.Min(batch, 20)}/20",
                    _ => ""
                };
                string next = string.Join("\n", offers.Select(o =>
                    (Done(o.key) ? "<color=#82FAD4>" : "<color=#FFF7DD>") + o.text + Progress(o.key) + "</color>"));
                if (next != previous)
                {
                    previous = next;
                    revealed = now;
                    setText("<color=#FFD06A>" + CampaignText.Get("mission.secondary") + "</color>\n" + next);
                }
            }
            float t = now - revealed;
            visibility.alpha = Mathf.Clamp01(Mathf.Min(t / .16f, (4f - t) / .35f));
        }
        internal string SingleObjective => offers.Count == 1 ? offers[0].text : null;
        internal int Percent => Mathf.Min(40, offers.Where(o => Done(o.key)).Sum(o => o.percent));
        internal string Settle()
        {
            if (label)
                visibility.alpha = 0;
            return offers.Count == 0 ? "" : string.Join("\n", offers.Select(o => (Done(o.key) ? "<color=#82FAD4>+" : "<color=#A19BB4>–") + " " + o.Caption + "</color>"));
        }
    }

    public sealed partial class CampaignMissionRuntime
    {
        internal bool FullLife => tower.currentLife == tower.maxLife;
        internal bool Hit => furnaceHit;
        internal float Elapsed => defenseTime;
        internal CampaignCatRescue Rescue => rescueCat;
        internal CampaignResourceCaches Caches => resourceCaches;
        internal SideGoals Goals;
        internal SurfaceField Field;
    }
}