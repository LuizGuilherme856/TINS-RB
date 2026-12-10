using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TINS.Campaign
{
    /// <summary>The ground beacon and the ship's tractor beam share one landing point.</summary>
    public sealed class CampaignExtractionBeam : MonoBehaviour
    {
        private static readonly Color BeaconColor = new Color32(140, 245, 231, 255);
        private SpriteRenderer column;
        private LineRenderer footprint;
        private Light2D groundLight;
        private Material material;
        private Sprite beamSprite;
        private Texture2D beamTexture;
        private const float FootprintAspect = .75f;
        internal Vector2 FootprintRadii => new Vector2(radius, radius * FootprintAspect) + Vector2.one * (footprint.widthMultiplier * .5f);
        private float radius;
        private float height;
        private bool lifting;

        internal static CampaignExtractionBeam Create(Vector3 point, float radius)
        {
            var beacon = new GameObject("Ponto de extração").AddComponent<CampaignExtractionBeam>();
            beacon.transform.position = point;
            beacon.radius = radius;
            var camera = Camera.main;
            beacon.height = Mathf.Max(9f, camera != null ? camera.orthographicSize * 2.4f : 0f);
            beacon.Build();
            beacon.SetBeam(.38f, 1f);
            return beacon;
        }

        private void Build()
        {
            material = new Material(Shader.Find("Sprites/Default"));
            var shaft = new GameObject("Feixe da nave");
            shaft.transform.SetParent(transform, false);
            column = shaft.AddComponent<SpriteRenderer>();
            column.sharedMaterial = material;
            column.sortingLayerName = "AbovePlayer";
            column.sortingOrder = 90;

            // A wide, feathered pool of light narrows into two bright rails overhead.
            const int w = 64, h = 128;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (h - 1f);
                float width = Mathf.Lerp(.99f, .44f, v);
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs(2f * x / (w - 1f) - 1f) / width;
                    float edge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.76f, 1f, u));
                    float rail = Mathf.Clamp01(1f - Mathf.Abs(u - .74f) * 18f);
                    float alpha = edge * (.22f + .27f * rail + .12f * (1f - v));
                    pixels[y * w + x] = new Color(.65f + .3f * rail, 1f, .96f, alpha);
                }
            }
            beamTexture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            beamTexture.filterMode = FilterMode.Bilinear;
            beamTexture.wrapMode = TextureWrapMode.Clamp;
            beamTexture.SetPixels32(pixels);
            beamTexture.Apply(false, true);
            beamSprite = Sprite.Create(beamTexture, new Rect(0, 0, w, h), new Vector2(.5f, 0), w,
                0, SpriteMeshType.FullRect);
            column.sprite = beamSprite;

            footprint = gameObject.AddComponent<LineRenderer>();
            footprint.sharedMaterial = material;
            footprint.sortingLayerName = "Player";
            footprint.sortingOrder = -20;
            footprint.useWorldSpace = false;
            footprint.loop = true;
            footprint.positionCount = 64;
            footprint.widthMultiplier = .055f;
            for (int i = 0; i < footprint.positionCount; i++)
            {
                float angle = i * 2f * Mathf.PI / footprint.positionCount;
                footprint.SetPosition(i, radius * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * FootprintAspect));
            }

            groundLight = gameObject.AddComponent<Light2D>();
            groundLight.lightType = Light2D.LightType.Point;
            groundLight.color = BeaconColor;
            groundLight.pointLightInnerRadius = radius * .6f;
            groundLight.pointLightOuterRadius = radius * 2.3f;
        }

        private void Update()
        {
            if (!lifting) SetBeam(.45f + .12f * Mathf.Sin(Time.time * 3f), 1f);
        }

        private void SetBeam(float intensity, float width)
        {
            column.color = new Color(1f, 1f, 1f, intensity);
            column.transform.localScale = new Vector3(2f * radius * width, height / beamSprite.bounds.size.y, 1f);
            Color rim = BeaconColor;
            rim.a = Mathf.Clamp01(intensity * 1.7f);
            footprint.startColor = footprint.endColor = rim;
            groundLight.intensity = intensity * 1.4f;
        }

        internal IEnumerator Lift(Health passenger)
        {
            lifting = true;
            Transform actor = passenger.transform;
            actor.GetComponent<PlayerMovement>()?.StopImmediately();
            if (actor.TryGetComponent(out Rigidbody2D body)) body.simulated = false;
            var camera = Camera.main;
            var rig = camera != null ? camera.GetComponentInParent<CameraController>() : null;
            if (rig != null) rig.SetAutoUpdatePos(false);
            foreach (var trail in actor.GetComponentsInChildren<TrailRenderer>())
            {
                trail.emitting = false;
                trail.Clear();
            }
            Transform shadow = actor.Find("Player Shadow & walk fx");
            if (shadow != null) shadow.gameObject.SetActive(false);

            Vector3 start = actor.position;
            Vector3 center = new Vector3(transform.position.x, transform.position.y, start.z);
            Vector3 originalScale = actor.localScale;
            // Keep the passenger visible over the tree as it rises past the canopy.
            var group = actor.GetComponent<UnityEngine.Rendering.SortingGroup>();
            if (group == null) group = actor.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
            group.sortingLayerName = "AbovePlayer";
            group.sortingOrder = column.sortingOrder - 1;
            var sprites = actor.GetComponentsInChildren<SpriteRenderer>();
            var colors = new Color[sprites.Length];
            for (int i = 0; i < sprites.Length; i++) colors[i] = sprites[i].color;
            float liftHeight = camera != null ? Mathf.Clamp(camera.orthographicSize * .75f, 2.3f, 4.5f) : 3f;
            const float duration = 1.65f;
            for (float elapsed = 0f; ; elapsed += Time.deltaTime)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                float gather = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .32f, t));
                float ascent = Mathf.InverseLerp(.12f, 1f, t);
                float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, 1f, t));
                actor.position = Vector3.Lerp(start, center, gather) + Vector3.up * (ascent * ascent * liftHeight);
                actor.localScale = originalScale * Mathf.Lerp(1f, .42f, fade);
                for (int i = 0; i < sprites.Length; i++)
                {
                    if (sprites[i] == null) continue;
                    Color color = Color.Lerp(colors[i], Color.white, fade);
                    color.a = colors[i].a * (1f - fade);
                    sprites[i].color = color;
                }
                SetBeam(Mathf.Lerp(.5f, 1f, gather), Mathf.Lerp(1f, .82f, ascent));
                if (t >= 1f) break;
                yield return null;
            }
            foreach (var renderer in actor.GetComponentsInChildren<Renderer>())
                renderer.forceRenderingOff = true;
            const float retractDuration = .35f;
            for (float elapsed = 0f; elapsed < retractDuration; elapsed += Time.deltaTime)
            {
                float left = 1f - elapsed / retractDuration;
                SetBeam(left, .82f * left);
                yield return null;
            }
            SetBeam(0f, 0f);
        }

        private void OnDestroy()
        {
            if (beamSprite != null) Destroy(beamSprite);
            if (beamTexture != null) Destroy(beamTexture);
            if (material != null) Destroy(material);
        }
    }
}
