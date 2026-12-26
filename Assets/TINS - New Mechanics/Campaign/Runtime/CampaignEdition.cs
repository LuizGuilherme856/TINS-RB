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
        internal static bool Includes(string id) => id switch
        {
            "velaria" or "nivora" => true,
            "marevia" or "asterim" or "dorsalia" or "varkora" or "sun" => !Demo,
            _ => false
        };
    }
}
