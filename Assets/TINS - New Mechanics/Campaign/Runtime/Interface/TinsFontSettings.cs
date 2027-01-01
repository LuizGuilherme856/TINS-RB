using TMPro;
using UnityEngine;

namespace TINS.Campaign
{
    public enum TinsFontVariant { Original, A, B }
    internal enum TextRole { Auto, Title, Reward, Body, Action, NodeLabel, NodeRank }

    public sealed class TinsFontSettings : ScriptableObject
    {
        [System.Serializable]
        public sealed class Family
        {
            public TMP_FontAsset title, reward, body, action;
            public Font legacyBody, legacyAction, legacyReward;
            public Material nodeLabel, nodeRank;

            internal TMP_FontAsset Face(TextRole role) => role switch
            {
                TextRole.Title => title,
                TextRole.Reward or TextRole.NodeRank => reward,
                TextRole.Action => action,
                _ => body
            };

            internal bool Owns(TMP_FontAsset face) =>
                face && (face == title || face == reward || face == body || face == action);

            internal bool Owns(Font face) =>
                face && (face == legacyBody || face == legacyAction || face == legacyReward);
        }

        public TinsFontVariant variant = TinsFontVariant.B;
        public Family a, b;

        private static TinsFontSettings current;
        public static TinsFontSettings Current => current ? current : current = Resources.Load<TinsFontSettings>("TinsFontSettings");
        internal Family Selected => variant == TinsFontVariant.A ? a : variant == TinsFontVariant.B ? b : null;

        public void Select(TinsFontVariant value)
        {
            variant = value;
            if (Application.isPlaying) TinsTextStyle.Refresh();
        }
    }
}
