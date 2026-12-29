using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // Renders the existing selection rings and progress markers above the arms.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class CampaignNodoaSelectionGraphic : MaskableGraphic
    {
        private CampaignPlanetMapGraphic map;

        internal void Bind(CampaignPlanetMapGraphic value)
        {
            map = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (map) map.PopulateSelections(mesh);
        }
    }
}
