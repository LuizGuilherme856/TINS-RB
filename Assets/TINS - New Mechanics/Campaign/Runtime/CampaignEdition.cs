namespace TINS.Campaign
{
    // Select TINS_DEMO in a demo build profile only. Campaign data always keeps all six IDs.
    internal static class CampaignEdition
    {
#if TINS_DEMO
        internal static bool Demo => true;
#else
        internal static bool Demo => false;
#endif
        private static CampaignCatalog catalog;
        internal static bool Includes(string id)
        {
            if (id == "sun") return !Demo;
            if (string.IsNullOrEmpty(id)) return false;
            if (!catalog) catalog = UnityEngine.Resources.Load<CampaignCatalog>("CampaignCatalog");
            return catalog && catalog.GetPlanet(id)?.AvailableInEdition == true;
        }
    }
}
