using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TINS.Campaign
{
    /// <summary>Draws pixel-stepped levels: Iluminado, Penumbra and Breu; the Breu edge blocks the player.</summary>
    [DefaultExecutionOrder(1000)]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class CampaignDarknessBands : MonoBehaviour
    {
        [SerializeField] private PurificationReveal lightReveal;
        [SerializeField] private Transform player;
        [SerializeField] private Rigidbody2D playerBody;
        [SerializeField] private Camera targetCamera;
        [SerializeField, Min(0.1f)] private float penumbraWidth = 2.5f;
        [SerializeField, Min(0.01f)] private float pixelStepWorld = 0.0625f;
        [Header("Penumbra da cidade")]
        [SerializeField, Range(1, 4), Tooltip("Faixas entre a luz e o breu. Não altera a área jogável.")]
        private int penumbraSteps = 2;
        [SerializeField, Range(.1f, .9f), Tooltip("Fração ocupada pela primeira faixa. As demais dividem o espaço restante.")]
        private float firstStepWidth = .45f;
        [SerializeField, Range(0f, 1f), Tooltip("Escuridão da primeira faixa. Com uma faixa, vale para toda a penumbra.")]
        private float penumbraOpacity = .62f;
        [SerializeField, Range(0f, 1f), Tooltip("Escuridão da última faixa antes do breu. No mínimo igual à primeira.")]
        private float outerPenumbraOpacity = .92f;

        [Header("Renderização")]
        [SerializeField] private Material darknessMaterial;
        [SerializeField] private Transform legacyFloorRoot;
        [SerializeField] private Renderer[] legacyGroundTilemaps;
        [Header("Cenário montado na cena")]
        [SerializeField] private SpriteRenderer sceneFloor;
        [SerializeField] private Transform sceneScenery;
        internal Transform SceneScenery => sceneScenery;
        public bool HasAuthoredFloor => sceneFloor != null;

        private static readonly int SceneSpriteId = Shader.PropertyToID("_SceneSprite");
        private static readonly int CenterId = Shader.PropertyToID("_Center");
        private static readonly int LightRadiusId = Shader.PropertyToID("_LightRadius");
        private static readonly int PenumbraWidthId = Shader.PropertyToID("_PenumbraWidth");
        private static readonly int BandSizeId = Shader.PropertyToID("_BandSize");
        private static readonly int TerrainTilesId = Shader.PropertyToID("_TerrainTiles");
        private static readonly int TerrainAtlasSizeId = Shader.PropertyToID("_TerrainAtlasSize");
        private static readonly int FloorMapParamsId = Shader.PropertyToID("_FloorMapParams");
        private static readonly int TerrainEnabledId = Shader.PropertyToID("_TerrainEnabled");
        private static readonly int TerrainOnlyId = Shader.PropertyToID("_TerrainOnly");
        private static readonly int PurifiedRadiusId = Shader.PropertyToID("_PurifiedRadius");

        private static readonly int PurificationWaveId = Shader.PropertyToID("_PurificationWave");
        private Vector4 purificationWave;

        public void SetPurificationWave(float radius, float width, float strength)
        {
            purificationWave = new Vector4(radius, width, strength, 0f);
        }

        private SpriteRenderer overlay;
        private SpriteRenderer terrain;
        private readonly List<Renderer> hiddenFloor = new();
        private MaterialPropertyBlock properties;
        private Sprite generatedSprite;
        private bool ownsDarknessMaterial;
        private CampaignFlashTrail flashTrail;
        private SpriteRenderer[] scenerySprites;
        private ShadowCaster2D[] mapCasters;
        private VelariaLighting cityLighting;
        private bool originalTowerShadows;

        private CampaignPlanet configuredPlanet;
        private float CurrentPenumbraWidth => configuredPlanet != null
            ? configuredPlanet.PenumbraWidthAt(lightReveal != null ? lightReveal.Radius : configuredPlanet.initialLightRadius)
            : Mathf.Max(0.1f, penumbraWidth);

        public float BreuRadius => (lightReveal != null ? lightReveal.Radius : 0f) + CurrentPenumbraWidth;

        public void ConfigurePlanet(CampaignPlanet planet)
        {
            flashTrail?.Dispose();
            flashTrail = null;
            ReleaseCityLighting();
            configuredPlanet = planet;
            bool useTerrain = HasAuthoredFloor || planet?.floorTiles != null;
            if (lightReveal != null)
                lightReveal.SetVisualFalloff(useTerrain && planet != null ? planet.PenumbraWidthAt : null, HasAuthoredFloor);

            // In a hand-built scene the renderers, positions and shadow shapes belong to the scene.
            if (HasAuthoredFloor)
            {
                terrain = sceneFloor;
                if (sceneScenery != null)
                {
                    if (CampaignTravel.IsVelariaScene(gameObject.scene.name) && lightReveal && planet != null)
                    {
                        cityLighting = new VelariaLighting(sceneScenery, lightReveal.transform.position,
                            planet.finalPenumbraRadius, terrain.sharedMaterial);
                        // Leave the casters enabled for the flash and its gameplay trail.
                        if (lightReveal.PurificationLight)
                        {
                            originalTowerShadows = lightReveal.PurificationLight.shadowsEnabled;
                            lightReveal.PurificationLight.shadowsEnabled = false;
                        }
                    }
                    else scenerySprites = sceneScenery.GetComponentsInChildren<SpriteRenderer>(true);
                    mapCasters = System.Array.FindAll(sceneScenery.GetComponentsInChildren<ShadowCaster2D>(true), c => c.enabled);
                }
                return;
            }

            if (useTerrain && terrain == null)
            {
                var ground = new GameObject("Mission terrain");
                ground.transform.SetParent(transform, false);
                terrain = ground.AddComponent<SpriteRenderer>();
                terrain.sprite = overlay.sprite;
                terrain.sharedMaterial = darknessMaterial;
                terrain.sortingOrder = -4;
            }
            if (terrain != null) terrain.enabled = useTerrain;

            RestoreLegacyFloor();
            if (useTerrain)
            {
                if (legacyFloorRoot != null)
                    foreach (var renderer in legacyFloorRoot.GetComponentsInChildren<SpriteRenderer>(true))
                        if (renderer.name == "Purified Floor" || renderer.name == "Corrupted Floor")
                            HideLegacyFloor(renderer);
                if (legacyGroundTilemaps != null)
                    foreach (var tilemap in legacyGroundTilemaps) HideLegacyFloor(tilemap);
            }
        }

        public void StampFlashTrail(Vector2 origin, Vector2 direction, float radius, float halfAngle, float fullRange)
        {
            if (!isActiveAndEnabled || terrain == null || !terrain.enabled || lightReveal == null) return;

            // Cover the playable area at its largest plus the reach of the upgraded flash.
            flashTrail ??= new CampaignFlashTrail(lightReveal.transform.position,
                Mathf.Max(BreuRadius, configuredPlanet.finalPenumbraRadius) + Mathf.Max(12f, fullRange),
                FlashData.Shared.trailLifetime, mapCasters);
            flashTrail.Stamp(origin, direction, radius, halfAngle);
        }

        private void HideLegacyFloor(Renderer renderer)
        {
            if (renderer == null || !renderer.enabled) return;
            renderer.enabled = false;
            hiddenFloor.Add(renderer);
        }

        private void RestoreLegacyFloor()
        {
            foreach (var renderer in hiddenFloor)
                if (renderer != null) renderer.enabled = true;
            hiddenFloor.Clear();
        }

        private void Awake()
        {
            overlay = GetComponent<SpriteRenderer>();
            if (HasAuthoredFloor) overlay.enabled = true;
            if (targetCamera == null) targetCamera = Camera.main;
            if (lightReveal == null) lightReveal = FindFirstObjectByType<PurificationReveal>();
            if (player == null)
            {
                PlayerInputHandler input = FindFirstObjectByType<PlayerInputHandler>();
                if (input != null) player = input.transform;
            }
            if (playerBody == null && player != null) playerBody = player.GetComponent<Rigidbody2D>();
            if (properties == null) properties = new MaterialPropertyBlock();
            if (overlay.sprite == null)
            {
                Texture2D texture = Texture2D.whiteTexture;
                generatedSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 1f);
                overlay.sprite = generatedSprite;
            }
            overlay.color = Color.white;
            overlay.sortingLayerName = "EnemyBullet";
            overlay.sortingOrder = short.MaxValue;
            overlay.maskInteraction = SpriteMaskInteraction.None;
            if (darknessMaterial == null)
            {
                Shader shader = Shader.Find("TINS/Campaign/Discrete Darkness Bands");
                if (shader != null)
                {
                    darknessMaterial = new Material(shader);
                    ownsDarknessMaterial = true;
                }
            }
            if (darknessMaterial != null) overlay.sharedMaterial = darknessMaterial;
        }

        private void LateUpdate()
        {
            ResolveReferences();
            FitToCamera();
            ClampPlayerAtBreu();
            UpdateSceneryShadows();
            UpdateMaterialProperties();
        }

        private void ResolveReferences()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (lightReveal == null) lightReveal = FindFirstObjectByType<PurificationReveal>();
            if (player == null)
            {
                PlayerInputHandler input = FindFirstObjectByType<PlayerInputHandler>();
                if (input != null) player = input.transform;
            }
            if (playerBody == null && player != null) playerBody = player.GetComponent<Rigidbody2D>();
        }

        private void FitToCamera()
        {
            if (targetCamera == null || !targetCamera.orthographic) return;
            transform.SetPositionAndRotation(targetCamera.transform.position + targetCamera.transform.forward * (targetCamera.nearClipPlane + 0.02f), targetCamera.transform.rotation);
            transform.localScale = new Vector3(targetCamera.orthographicSize * 2f * targetCamera.aspect, targetCamera.orthographicSize * 2f, 1f);
        }

        private bool boundarySounded;

        private void ClampPlayerAtBreu()
        {
            if (player == null || lightReveal == null) return;
            Vector2 center = lightReveal.transform.position;
            Vector2 offset = (Vector2)player.position - center;
            var mission = CampaignMissionRuntime.Active;
            float limit = mission && mission.AwaitingExtraction
                ? mission.ExtractionBoundary : Mathf.Max(0.1f, BreuRadius - 0.05f);
            if (offset.sqrMagnitude <= limit * limit)
            {
                if (boundarySounded && offset.sqrMagnitude < (limit - .4f) * (limit - .4f))
                {
                    boundarySounded = false;
                    CampaignAudio.Stop(CampaignSound.Boundary);
                }
                return;
            }
            if (!boundarySounded && mission && !mission.IsResolved)
            {
                boundarySounded = true;
                CampaignAudio.Play(CampaignSound.Boundary, .15f, interval: 2.5f);
            }
            Vector2 corrected = center + offset.normalized * limit;
            player.position = new Vector3(corrected.x, corrected.y, player.position.z);
            if (playerBody != null)
            {
                playerBody.position = corrected;
                Vector2 velocity = playerBody.linearVelocity;
                if (Vector2.Dot(velocity, offset.normalized) > 0f)
                    playerBody.linearVelocity = velocity - Vector2.Dot(velocity, offset.normalized) * offset.normalized;
            }
        }

        private void UpdateSceneryShadows()
        {
            if (mapCasters == null || player == null) return;
            // Match the sprite fade around the player so a faded prop cannot swallow the flash.
            Vector2 focus = player.position;
            foreach (var caster in mapCasters)
            {
                if (caster == null) continue;
                bool visible = ((Vector2)caster.transform.position - focus).sqrMagnitude > 1.15f * 1.15f;
                if (caster.enabled != visible) caster.enabled = visible;
            }
        }

        // Shared by the Scene preview and gameplay as the tower grows.
        public void ApplyPenumbraSettings(MaterialPropertyBlock block)
        {
            float opacity = Mathf.Clamp01(penumbraOpacity);
            block.SetFloat("_PenumbraOpacity", opacity);
            block.SetVector("_PenumbraSteps", new Vector4(
                HasAuthoredFloor ? Mathf.Clamp(penumbraSteps, 1, 4) : 1,
                Mathf.Clamp(firstStepWidth, .1f, .9f),
                Mathf.Clamp(outerPenumbraOpacity, opacity, 1f), 0f));
        }

        private void UpdateMaterialProperties()
        {
            if (overlay == null || darknessMaterial == null) return;
            Vector2 center = lightReveal != null ? (Vector2)lightReveal.transform.position : Vector2.zero;
            float radius = lightReveal != null ? lightReveal.Radius : 0f;
            float width = CurrentPenumbraWidth;
            overlay.GetPropertyBlock(properties);
            properties.SetVector(CenterId, center);
            properties.SetFloat(LightRadiusId, radius);
            properties.SetFloat(PenumbraWidthId, width);
            properties.SetFloat(BandSizeId, Mathf.Max(0.01f, pixelStepWorld));
            properties.SetColor("_Color", Color.black);
            ApplyPenumbraSettings(properties);
            properties.SetVector(PurificationWaveId, purificationWave);
            Texture2D tiles = configuredPlanet?.floorTiles;
            bool useTerrain = terrain != null && terrain.enabled && (HasAuthoredFloor || tiles != null);
            properties.SetFloat(TerrainEnabledId, useTerrain ? 1f : 0f);
            properties.SetFloat(TerrainOnlyId, 0f);
            Vector2 focus = player != null ? (Vector2)player.position : center;
            properties.SetVector(FloorMapParamsId, new Vector4(focus.x, focus.y, HasAuthoredFloor ? 1f : 0f, 0f));
            if (useTerrain)
            {
                if (!HasAuthoredFloor)
                {
                    properties.SetTexture(TerrainTilesId, tiles);
                    properties.SetVector(TerrainAtlasSizeId, new Vector4(tiles.width, tiles.height, 0f, 0f));
                }
                properties.SetFloat(PurifiedRadiusId, radius * configuredPlanet.purifiedGrassRadiusRatio);
            }
            if (flashTrail != null)
                flashTrail.Apply(properties);
            else
                properties.SetVector(CampaignFlashTrail.BoundsId, Vector4.zero);

            // Share one material for the whole city so noise and breathing stay in sync.
            properties.SetFloat(SceneSpriteId, 0f);
            overlay.SetPropertyBlock(properties);
            if (useTerrain)
            {
                properties.SetFloat(TerrainOnlyId, 1f);
                properties.SetFloat(SceneSpriteId, HasAuthoredFloor ? 1f : 0f);
                if (cityLighting != null)
                {
                    cityLighting.Apply(properties, terrain, player, center, radius, width);
                    return;
                }
                terrain.SetPropertyBlock(properties);
                if (scenerySprites == null) return;
                properties.SetVector(FloorMapParamsId, new Vector4(focus.x, focus.y, 1f, 1f));
                foreach (var sprite in scenerySprites)
                    if (sprite != null) sprite.SetPropertyBlock(properties);
            }
        }

        private void ReleaseCityLighting()
        {
            if (cityLighting == null) return;
            if (lightReveal && lightReveal.PurificationLight)
                lightReveal.PurificationLight.shadowsEnabled = originalTowerShadows;
            cityLighting.Dispose();
            cityLighting = null;
        }

        private void OnDestroy()
        {
            ReleaseCityLighting();
            flashTrail?.Dispose();
            if (lightReveal != null) lightReveal.SetVisualFalloff(null);
            RestoreLegacyFloor();
            if (generatedSprite != null) Destroy(generatedSprite);
            if (ownsDarknessMaterial && darknessMaterial != null) Destroy(darknessMaterial);
        }
    }
}
