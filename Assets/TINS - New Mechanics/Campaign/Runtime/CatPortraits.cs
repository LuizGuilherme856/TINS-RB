using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TINS.Campaign
{
    // The nine portraits are separate, named sprites imported from the artist's original strip.
    internal static class CatPortraits
    {
        private static Dictionary<string, Sprite> portraits;

        internal static Sprite ForCoat(string coat)
        {
            portraits ??= Resources.LoadAll<Sprite>("CatPortraits/Gatos v3")
                .ToDictionary(sprite => sprite.name, StringComparer.Ordinal);

            string key = coat switch
            {
                "Original" => "White",
                "OrangeTabby" => "Ginger",
                _ => coat ?? "White"
            };
            if (portraits.TryGetValue(key, out var portrait) && portrait)
                return portrait;

            // Old or custom coats still display a matching game sprite.
            string path = string.IsNullOrEmpty(coat) || coat == "Original" ? "RescueCat" : "CatCoats/" + coat;
            return Resources.LoadAll<Sprite>(path).OrderBy(sprite => sprite.name, StringComparer.Ordinal).FirstOrDefault()
                ?? Resources.LoadAll<Sprite>("RescueCat").FirstOrDefault();
        }
    }
}
