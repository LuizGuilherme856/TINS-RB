using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // Vigília is a loop of 200 original 1536 x 864 frames, tiled without resampling.
    [RequireComponent(typeof(RawImage))]
    public sealed class CampaignTitleFrames : MonoBehaviour
    {
        [SerializeField] private Shader animationShader;
        [SerializeField] private Texture2D frameMap;
        private static readonly int Frame = Shader.PropertyToID("_Frame");
        private Material playback;
        private double startTime;
        private int lastFrame;

        private void Awake()
        {
            playback = new Material(animationShader);
            playback.SetTexture("_FrameMap", frameMap);
            GetComponent<RawImage>().material = playback;
        }

        private void OnEnable()
        {
            startTime = Time.unscaledTimeAsDouble;
            lastFrame = 0;
            playback.SetFloat(Frame, 0);
        }

        private void Update()
        {
            int current = (int)(((Time.unscaledTimeAsDouble - startTime) % 8.0) * 25.0);
            if (current == lastFrame) return;
            playback.SetFloat(Frame, current);
            lastFrame = current;
        }

        private void OnDestroy()
        {
            if (playback) Destroy(playback);
        }
    }
}
