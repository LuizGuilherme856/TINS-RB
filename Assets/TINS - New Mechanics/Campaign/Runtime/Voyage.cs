using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TINS.Campaign
{
    [Serializable]
    internal sealed class Voyage
    {
        public string cargo, discovery, destinationId;
        public string[] crewPlanetIds;
        public float remaining;
        public int amount, chance, route, outcome;
        internal static readonly string[] Routes = { "Coleta de almas", "Busca de minerais", "Exploração profunda", "Investigar sinal", "Recuperar carga", "Travessia perigosa" };
        internal static readonly int[] Minutes = { 3, 5, 10, 8, 12, 15 };
        internal static readonly int[] Amounts = { 50, 8, 12, 6, 18, 25 };
        internal static readonly string[] Roles = { "Descanso", "Artilharia", "Radar", "Engenharia", "Exploração", "Enfermaria" };
        internal static readonly string[] Gifts = { "Caminha", "Arranhador", "Brinquedo", "Comedouro", "Caixa de papelão", "Torre de gatos", "Caminha aquecida" };
        internal static readonly int[] Price = { 35, 60, 60, 60, 60, 140, 90 };
        internal static readonly int[,] Scores = { { 2, 4, 4, 2 }, { 5, 1, 3, 3 }, { 3, 5, 2, 2 }, { 3, 3, 3, 3 }, { 2, 2, 3, 5 }, { 3, 3, 4, 2 } };
        internal static readonly int[] Focus = { 2, 1, 1, 2, 3, 0 };
        internal static string Clock(float seconds) => TimeSpan.FromSeconds(Mathf.CeilToInt(seconds)).ToString(@"mm\:ss");
    }

    public sealed partial class CampaignProfile
    {
        [SerializeField] internal Voyage voyage;
        public int cabinFurniture;
        public bool foundSignal;
        [NonSerialized] private float saveClock;
        internal int TripCapacity => Owns(5) ? 3 : 2;

        internal static bool AvailableForTrip(CampaignPlanetProgress cat) =>
            cat != null && cat.rescued && !cat.away && cat.recovery <= 0 && !cat.accompany && cat.post == 0;

        internal int TripChance(CampaignPlanet planet, int route, IReadOnlyList<CampaignPlanetProgress> team)
        {
            int score = team.Sum(cat => Trait(cat, Voyage.Focus[route]));
            return Mathf.Clamp(65 - route * 7 + score * 5 + (Station(4) ? 10 : 0) +
                (planet.id == "nivora" && Owns(6) ? 8 : 0), 15, 100);
        }

        internal int TripSeconds(int route, IReadOnlyList<CampaignPlanetProgress> team) =>
            Mathf.RoundToInt(Voyage.Minutes[route] * 60 * Mathf.Max(.55f, 1 - .025f * team.Sum(cat => Trait(cat, 2))));

        internal bool SendTrip(CampaignCatalog catalog, CampaignPlanet planet, int route, IReadOnlyList<CampaignPlanetProgress> team)
        {
            if (voyage != null || planet == null || !ClearedOrbit(planet) || !IsUnlocked(catalog, catalog.IndexOf(planet.id)) || (uint)route >= Voyage.Routes.Length ||
                team.Count == 0 || team.Count > TripCapacity ||
                team.Distinct().Count() != team.Count ||
                !team.All(cat => AvailableForTrip(cat) && planetProgress.Contains(cat)))
                return false;

            int chance = TripChance(planet, route, team);
            int roll = UnityEngine.Random.Range(0, 100);
            int resistance = team.Sum(cat => Trait(cat, 3));
            int outcome = roll < chance / 8 ? 3 : roll < chance ? 2 : roll < chance + resistance * 2 ? 1 : 0;
            voyage = new Voyage
            {
                cargo = route == 0 ? "almas" : planet.rewardResourceId,
                destinationId = planet.id,
                crewPlanetIds = team.Select(cat => cat.planetId).ToArray(),
                discovery = outcome == 3 && (route == 2 || route == 5)
                    ? route == 2 ? "poeira-solar" : "nucleo-rubro" : null,
                route = route,
                outcome = outcome,
                remaining = TripSeconds(route, team),
                chance = chance,
                amount = Mathf.FloorToInt(Voyage.Amounts[route] * outcome * .5f)
            };
            foreach (var cat in team) cat.away = true;
            if (Save()) return true;
            foreach (var cat in team) cat.away = false;
            voyage = null;
            return false;
        }

        internal bool Owns(int index) => (cabinFurniture & (1 << index)) != 0;
        internal int Trait(CampaignPlanetProgress cat, int i) => Voyage.Scores[Mathf.Clamp(cat.personality - 1, 0, 5), i] +
            (Owns(i switch
            {
                0 => 1,
                1 => 4,
                2 => 2,
                _ => 3
            }) ? 1 : 0);
        internal bool Station(int id)
        {
            foreach (var p in planetProgress)
                if (p != null && p.rescued && p.post == id && !p.away && p.recovery <= 0)
                    return true;
            return false;
        }
        internal bool CabinBusy => voyage != null || planetProgress.Exists(p => p != null && p.recovery > 0);
        internal void CabinTime(float dt)
        {
            if (dt <= 0 || trial)
                return;
            bool dirty = false, ready = false;
            foreach (var p in planetProgress)
            {
                if (p == null || p.recovery <= 0)
                    continue;
                p.recovery = Mathf.Max(0, p.recovery - dt * (Station(5) ? 1.5f : 1f));
                dirty = true;
                ready |= p.recovery == 0;
            }
            if (voyage != null && voyage.remaining > 0)
            {
                dirty = true;
                voyage.remaining = Mathf.Max(0, voyage.remaining - dt);
                if (voyage.remaining == 0)
                {
                    ready = true;
                    CampaignAudio.Play(CampaignSound.CatMeow, .4f);
                    foreach (var p in planetProgress)
                    {
                        if (p == null || !p.away)
                            continue;
                        p.away = false;
                        if (voyage.outcome == 0)
                            p.recovery = 600 * (Owns(0) ? .65f : 1) * (1 - .06f * Trait(p, 3));
                    }
                }
            }
            if (dirty && (ready || (saveClock += dt) > 15))
            {
                saveClock = 0;
                Save();
            }
        }
        internal void BuyCabinItem(int i)
        {
            int price = CampaignOptions.InfiniteResources ? 0 : Voyage.Price[i];
            if (Owns(i) || !TrySpend(null, price)) return;
            cabinFurniture |= 1 << i;
            if (!Save())
            {
                souls += price;
                cabinFurniture &= ~(1 << i);
            }
        }
        internal bool CollectTrip()
        {
            if (voyage == null || voyage.remaining > 0)
                return false;
            var v = voyage;
            bool signal = foundSignal;
            if (v.route == 3 && v.outcome > 0)
                foundSignal = true;
            if (v.cargo == "almas")
                souls += v.amount;
            else
                AddResource(v.cargo, v.amount);
            if (!string.IsNullOrEmpty(v.discovery)) AddResource(v.discovery, 1);
            voyage = null;
            if (Save())
                return true;
            foundSignal = signal;
            if (!string.IsNullOrEmpty(v.discovery)) FindResource(v.discovery, true).amount--;
            voyage = v;
            if (v.cargo == "almas")
                souls -= v.amount;
            else
                FindResource(v.cargo, true).amount -= v.amount;
            return false;
        }
    }
}
