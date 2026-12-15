using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TINS.Campaign
{
    /// <summary>Stores when the flash last reached each patch of ground in world space.</summary>
    internal sealed class CampaignFlashTrail : IDisposable
    {
        private const int SamplesPerUnit = 8;
        public static readonly int BoundsId = Shader.PropertyToID("_FlashTrailBounds");
        private static readonly int TextureId = Shader.PropertyToID("_FlashTrail");

        private readonly Texture2D stamps;
        private readonly Vector2 minimum;
        private readonly float worldSize;
        private readonly float lifetime;
        private readonly float cellSize;
        private readonly ShadowCaster2D[] shadowCasters;
        private readonly List<ShadowEdge> nearbyShadows = new();
        private float lastStamp;
        private bool dirty;

        // Start at 1 so zero can mean that the ground has never been lit.
        private float Clock => 1f + Time.timeSinceLevelLoad / lifetime;

        public CampaignFlashTrail(Vector2 center, float radius, float lifetime, ShadowCaster2D[] mapCasters)
        {
            this.lifetime = lifetime;
            worldSize = 2f * radius;
            minimum = center - Vector2.one * radius;
            int size = Mathf.Min(1024, Mathf.CeilToInt(worldSize * SamplesPerUnit));
            cellSize = worldSize / size;
            stamps = new Texture2D(size, size, TextureFormat.RFloat, false, true)
            {
                name = "Flash terrain trail",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = stamps.GetRawTextureData<float>();
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = 0f;

            // Use the same silhouettes as URP. Map props need no gameplay collider.
            shadowCasters = mapCasters ?? UnityEngine.Object.FindObjectsByType<ShadowCaster2D>(FindObjectsSortMode.None)
                .Where(c => c.GetComponentInParent<EnemyHealth>() == null).ToArray();
        }

        private void CollectShadowEdges(Vector2 origin, Vector2 direction, float radius)
        {
            nearbyShadows.Clear();
            foreach (var caster in shadowCasters)
            {
                if (caster == null || !caster.isActiveAndEnabled || !caster.castsShadows) continue;
                var bounds = caster.boundingSphere;
                Vector2 toCaster = (Vector2)bounds.position - origin;
                float reach = radius + bounds.radius;
                if (toCaster.sqrMagnitude > reach * reach || Vector2.Dot(direction, toCaster) < -bounds.radius)
                    continue;

                var path = caster.shapePath;
                if (path == null || path.Length < 3) continue;
                Matrix4x4 toWorld = caster.transform.localToWorldMatrix;
                Vector2 a = (Vector2)toWorld.MultiplyPoint3x4(path[path.Length - 1]) - origin;
                foreach (var vertex in path)
                {
                    Vector2 b = (Vector2)toWorld.MultiplyPoint3x4(vertex) - origin;
                    // Only the front edges of the clockwise footprints project a shadow.
                    float area = Cross(a, b);
                    if (area > 0f) nearbyShadows.Add(new ShadowEdge(a, b, area));
                    a = b;
                }
            }
        }

        public void Stamp(Vector2 origin, Vector2 direction, float radius, float halfAngle)
        {
            CollectShadowEdges(origin, direction, radius);

            int size = stamps.width;
            Vector2 bottomLeft = (origin - Vector2.one * radius - minimum) / cellSize;
            Vector2 topRight = (origin + Vector2.one * radius - minimum) / cellSize;
            int minX = Mathf.Max(0, Mathf.FloorToInt(bottomLeft.x));
            int minY = Mathf.Max(0, Mathf.FloorToInt(bottomLeft.y));
            int maxX = Mathf.Min(size - 1, Mathf.FloorToInt(topRight.x));
            int maxY = Mathf.Min(size - 1, Mathf.FloorToInt(topRight.y));
            float radiusSquared = radius * radius;
            float minDot = Mathf.Cos(halfAngle * Mathf.Deg2Rad);
            float minDotSquared = minDot * minDot;
            var pixels = stamps.GetRawTextureData<float>();
            lastStamp = Clock;
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 point = minimum + new Vector2(x + 0.5f, y + 0.5f) * cellSize;
                Vector2 offset = point - origin;
                float distanceSquared = offset.sqrMagnitude;
                float forward = Vector2.Dot(offset, direction);
                if (distanceSquared > radiusSquared || forward < 0f || forward * forward < distanceSquared * minDotSquared)
                    continue;

                bool shadowed = false;
                foreach (ShadowEdge shadow in nearbyShadows)
                {
                    if (!shadow.Blocks(offset)) continue;
                    shadowed = true;
                    break;
                }
                if (shadowed) continue;

                pixels[y * size + x] = lastStamp;
                dirty = true;
            }
        }

        public void Apply(MaterialPropertyBlock properties)
        {
            if (dirty)
            {
                stamps.Apply(false);
                dirty = false;
            }

            float now = Clock;
            properties.SetTexture(TextureId, stamps);
            properties.SetVector(BoundsId, new Vector4(minimum.x, minimum.y, 1f / worldSize,
                lastStamp > 0f && now - lastStamp < 1f ? now : 0f));
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(stamps);
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private readonly struct ShadowEdge
        {
            private readonly Vector2 a, b;
            private readonly float area;

            public ShadowEdge(Vector2 a, Vector2 b, float area)
            {
                this.a = a;
                this.b = b;
                this.area = area;
            }

            public bool Blocks(Vector2 offset)
            {
                // Between the two rays and past their connecting edge, in light-relative coordinates.
                float left = Cross(a, offset);
                if (left < 0f) return false;
                float right = Cross(offset, b);
                return right >= 0f && left + right >= area;
            }
        }
    }
}
