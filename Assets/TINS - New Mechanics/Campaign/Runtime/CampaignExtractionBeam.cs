using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TINS.Campaign
{
    /// <summary>The ground beacon and the ship's tractor beam share one landing point.</summary>
    public sealed class CampaignExtractionBeam : MonoBehaviour
    {
        private static readonly Color BeaconColor = new Color32(140, 245, 231, 255);
        private SpriteRenderer column, ship;
        private float dockingHeight, departure;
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
        private const float DescentDuration = 2f;
        private float descent;
        internal bool IsReady => descent >= DescentDuration;

        internal static CampaignExtractionBeam Create(Vector3 point, float radius)
        {
            var beacon = new GameObject("Ponto de extração").AddComponent<CampaignExtractionBeam>();
            beacon.transform.position = point;
            beacon.radius = radius;
            var camera = Camera.main;
            beacon.height = Mathf.Max(9f, camera != null ? camera.orthographicSize * 2.4f : 0f);
            beacon.Build();
            beacon.SetBeam(.38f, 1f, 0f);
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
            var hull = Resources.Load<Sprite>("Mission Travel/Couracada");
            if (hull)
            {
                ship = new GameObject("Couraçada").AddComponent<SpriteRenderer>();
                ship.transform.SetParent(transform, false);
                ship.sharedMaterial = material;
                ship.sprite = hull;
                ship.sortingLayerID = column.sortingLayerID;
                ship.sortingOrder = column.sortingOrder + 1;
                dockingHeight = Mathf.Clamp(height * .32f, 3.6f, 5.4f);
            }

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
            if (lifting) return;
            descent = Mathf.Min(DescentDuration, descent + Time.deltaTime);
            float reveal = Mathf.SmoothStep(0f, 1f, descent / DescentDuration);
            SetBeam(.45f + .12f * Mathf.Sin(Time.time * 3f), 1f, reveal);
        }

        private void SetBeam(float intensity, float width, float reveal = 1f)
        {
            column.color = new Color(1f, 1f, 1f, intensity);
            float top = height;
            if (ship)
            {
                float hover = lifting ? 0f : Mathf.Sin(Time.time * 2f) * .07f;
                top = Mathf.Lerp(height, dockingHeight + hover, Mathf.SmoothStep(0f, 1f, reveal)) + departure;
                ship.transform.localPosition = Vector3.up * top;
            }
            column.transform.localPosition = Vector3.up * (top * (1f - reveal));
            column.transform.localScale = new Vector3(2f * radius * width, top * reveal / beamSprite.bounds.size.y, 1f);
            float contact = Mathf.InverseLerp(.85f, 1f, reveal);
            Color rim = BeaconColor;
            rim.a = Mathf.Clamp01(intensity * 1.7f) * contact;
            footprint.startColor = footprint.endColor = rim;
            groundLight.intensity = intensity * 1.4f * contact;
        }

        internal IEnumerator Lift(Health passenger, Transform companion = null, bool emergency = false, Health partner = null)
        {
            lifting = true;
            CampaignAudio.Extract();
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

            Vector3 partnerStart = default;
            if (partner)
            {
                partnerStart = partner.transform.position;
                partner.GetComponent<PlayerMovement>().StopImmediately();
                partner.GetComponent<Rigidbody2D>().simulated = false;
                var ground = partner.transform.Find("Player Shadow & walk fx");
                if (ground) ground.gameObject.SetActive(false);
                foreach (var trail in partner.GetComponentsInChildren<TrailRenderer>()) { trail.emitting = false; trail.Clear(); }
                if (!partner.TryGetComponent<UnityEngine.Rendering.SortingGroup>(out var pairGroup))
                    pairGroup = partner.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
                pairGroup.sortingLayerName = "AbovePlayer";
                pairGroup.sortingOrder = column.sortingOrder - 1;
            }
            Vector3 start = actor.position;
            Vector3 companionStart = companion ? companion.position : Vector3.zero;
            Vector3 center = new Vector3(transform.position.x, transform.position.y, start.z);
            // Keep the passenger visible over the tree as it rises past the canopy.
            var group = actor.GetComponent<UnityEngine.Rendering.SortingGroup>();
            if (group == null) group = actor.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
            group.sortingLayerName = "AbovePlayer";
            group.sortingOrder = column.sortingOrder - 1;
            float liftHeight = 5f;
            if (camera != null)
            {
                float depth = camera.WorldToViewportPoint(center).z;
                Vector3 above = camera.ViewportToWorldPoint(new Vector3(.5f, 1.18f, depth));
                liftHeight = Mathf.Max(3f, above.y - center.y);
            }
            if (emergency)
            {
                const float arrival = .32f;
                for (float elapsed = 0f; elapsed < arrival; elapsed += Time.unscaledDeltaTime)
                {
                    SetBeam(.8f, 1f, Mathf.SmoothStep(0f, 1f, elapsed / arrival));
                    yield return null;
                }
            }
            float duration = emergency ? .65f : 1.65f;
            for (float elapsed = 0f; ; elapsed += emergency ? Time.unscaledDeltaTime : Time.deltaTime)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                float gather = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .32f, t));
                float ascent = Mathf.InverseLerp(.12f, 1f, t);
                Vector3 rise = Vector3.up * (ascent * ascent * (ship ? dockingHeight : liftHeight));
                Vector3 spacing = partner ? Vector3.right * .75f : Vector3.zero;
                actor.position = Vector3.Lerp(start, center - spacing, gather) + rise;
                if (partner) partner.transform.position = Vector3.Lerp(partnerStart, center + spacing, gather) + rise;
                if (companion)
                    companion.position = Vector3.Lerp(companionStart, actor.position + Vector3.right * .8f, gather);
                SetBeam(Mathf.Lerp(.5f, 1f, gather), Mathf.Lerp(1f, .82f, ascent));
                if (t >= 1f) break;
                yield return null;
            }
            // Once hidden under the hull, move the passengers beyond the camera as in the original lift.
            if (ship)
            {
                var boarded = Vector3.up * (height + 3f);
                actor.position = center + boarded;
                if (partner) partner.transform.position = center + boarded;
                if (companion) companion.position = center + boarded;
            }
            float retractDuration = emergency ? .16f : .35f;
            for (float elapsed = 0f; elapsed < retractDuration; elapsed += emergency ? Time.unscaledDeltaTime : Time.deltaTime)
            {
                float left = 1f - elapsed / retractDuration;
                departure = height * (1f - left) * (1f - left);
                SetBeam(left, .82f * left);
                yield return null;
            }
            SetBeam(0f, 0f);
            if (ship) ship.enabled = false;
        }

        private void OnDestroy()
        {
            if (beamSprite != null) Destroy(beamSprite);
            if (beamTexture != null) Destroy(beamTexture);
            if (material != null) Destroy(material);
        }
    }
}
