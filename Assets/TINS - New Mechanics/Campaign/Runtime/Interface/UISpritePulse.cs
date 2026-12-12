using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    internal sealed class UISpritePulse : MonoBehaviour
    {
        private Image image;
        private Sprite[] frames;
        private float time;

        internal void Play(Image target, Sprite[] sequence)
        {
            frames = sequence;
            image = target;
            UIChrome.Icon(target, sequence[0], target.color);
            time = Time.unscaledTime;
        }

        private void Update()
        {
            var t = CampaignUITheme.Current;
            int index = (int)((Time.unscaledTime - time) * frames.Length / t.rewardDuration);
            if (index >= frames.Length) Destroy(gameObject);
            else image.sprite = frames[index];
        }
    }
}