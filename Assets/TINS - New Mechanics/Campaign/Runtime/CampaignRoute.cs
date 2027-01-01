using System;
using UnityEngine;

namespace TINS.Campaign
{
    [Serializable]
    public sealed class RoutePoint
    {
        public string title;
        public Contract kind;
        public Vector2 position;
        [Range(1, 5)] public int difficulty = 1;
        [Tooltip("Índices começando em zero. Basta concluir um deles.")]
        public int[] predecessors = Array.Empty<int>();
        public bool rescueCat;
        public bool alternateTrail;
        public int Requirement
        {
            get
            {
                int mask = 0;
                if (predecessors != null)
                    foreach (int index in predecessors)
                        if (index >= 0 && index < 31) mask |= 1 << index;
                return mask;
            }
        }
    }

    [CreateAssetMenu(menuName = "TINS/Campaign/Surface Route")]
    public sealed class CampaignRoute : ScriptableObject
    {
        [Tooltip("Índice do setor cuja vitória purifica o planeta.")]
        [Min(0)] public int bossIndex;
        [Tooltip("Os índices fazem parte do save. Adicione ao final, sem reordenar os setores publicados.")]
        [NonReorderable] public RoutePoint[] points = Array.Empty<RoutePoint>();
        public bool Open(int mask, int index) => index >= 0 && index < points.Length &&
            (index == 0 || (mask & points[index].Requirement) != 0 || (mask & (1 << index)) != 0);
    }
}
