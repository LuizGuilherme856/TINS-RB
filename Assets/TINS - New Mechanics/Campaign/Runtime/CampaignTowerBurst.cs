using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

namespace TINS.Campaign
{
    internal static class CampaignTowerBurst
    {
        // FireA/07-Destruicao/destruicao.json. The first eight frames total 440 ms.
        private static readonly int[] DurationsMs = {
            50,50,50,50,60,70,60,50, 40,40,40,40,50,50,50,50,
            50,50,60,60,60,60,60,70, 70,70,80,80,90,90,100,100
        };
        private const int ImpactFrame = 8;

        internal static IEnumerator Play(SpriteRenderer body, int variant, Sprite[] shutdown, Sprite[] explosion, FurnaceAudio sounds)
        {
            var view = Camera.main;
            Vector3 initial = default, focus = body.transform.position + Vector3.up * .5f;
            float size = 0f, finalSize = 0f;
            if (view)
            {
                // The outgoing mission owns this camera. Keep the wreck centered under the summary.
                initial = view.transform.position;
                focus.z = initial.z;
                size = view.orthographicSize;
                finalSize = Mathf.Max(size / 2.5f, Mathf.Max(4f, 5f / view.aspect));
                view.GetComponentInParent<CameraController>()?.SetAutoUpdatePos(false);
                if (view.TryGetComponent<CinemachineBrain>(out var brain)) brain.enabled = false;
            }

            int frame = 0, endMs = DurationsMs[0];
            int offset = variant * ImpactFrame;
            double start = Time.unscaledTimeAsDouble;
            body.sprite = shutdown[offset];
            sounds?.CollapseFrame(0);
            float impactTime = -1f;
            while (true)
            {
                // Defeat slows gameplay. The authored animation and camera run in real time.
                double elapsed = Time.unscaledTimeAsDouble - start;
                while (elapsed * 1000 >= endMs)
                {
                    if (++frame == DurationsMs.Length) yield break; // Keep the final debris sprite.
                    endMs += DurationsMs[frame];
                    body.sprite = frame < ImpactFrame ? shutdown[offset + frame] : explosion[frame - ImpactFrame];
                    sounds?.CollapseFrame(frame);
                    if (frame == ImpactFrame)
                    {
                        impactTime = (float)elapsed;
                        CampaignAudio.TowerCollapsed();
                    }
                }

                if (view)
                {
                    float t = (float)elapsed;
                    float pan = Mathf.SmoothStep(0f, 1f, t / .44f);
                    Vector3 position = Vector3.Lerp(initial, focus, pan);
                    if (impactTime >= 0f)
                    {
                        float age = t - impactTime;
                        float shake = .13f * Mathf.Clamp01(1f - age / .24f);
                        position += new Vector3(Mathf.Sin(81f * age), Mathf.Cos(64f * age)) * shake;
                    }
                    view.transform.position = position;
                    if (view.orthographic) view.orthographicSize = Mathf.SmoothStep(size, finalSize, t / 1.23f);
                }
                yield return null;
            }
        }
    }
}
