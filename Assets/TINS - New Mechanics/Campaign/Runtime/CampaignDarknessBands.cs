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
        private const float FinalCoreFraction = .51f;
        private const float FirstBandFraction = .45f;
        [Header("Penumbra")]
        [SerializeField, Range(0f, 1f), Tooltip("Escuridão da primeira faixa.")]
        private float penumbraOpacity = .62f;
        [SerializeField, Range(0f, 1f), Tooltip("Escuridão da última faixa antes do breu. No mínimo igual à primeira.")]
        private float outerPenumbraOpacity = .92f;

        [Header("Renderização")]
        [SerializeField] private Material darknessMaterial;
        [SerializeField] private Transform legacyFloorRoot;
        [SerializeField] private Renderer[] legacyGroundTilemaps;
        [SerializeField] private Transform[] legacyScenery = System.Array.Empty<Transform>();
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
        private static readonly int FurnaceHitId = Shader.PropertyToID("_FurnaceHit");
        private float lastFurnaceHit = float.NegativeInfinity;
        internal void PulseFurnaceHit() => lastFurnaceHit = Time.time;

        // A short dip and a weaker echo are visible even on floors with custom lighting.
        private float FurnaceFlicker()
        {
            float elapsed = Time.time - lastFurnaceHit;
            if (elapsed >= .28f || PurificationProgress > 0f) return 0f;
            float dip = Mathf.Clamp01(1f - elapsed / .12f);
            float echo = Mathf.Clamp01(1f - Mathf.Abs(elapsed - .19f) / .09f);
            return (.55f * dip + .26f * echo) * CampaignAccess.Flash;
        }

        private Vector4 purificationWave;
        internal float PurificationProgress { get; set; }

        public void SetPurificationWave(float radius, float width, float strength)
        {
            purificationWave = new Vector4(radius, width, strength * CampaignAccess.Flash, 0f);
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
        private VelariaActorShadows iceShadows;
        private Vector4 iceShadowMap;
        private bool originalTowerShadows;

        private CampaignPlanet configuredPlanet;
        private float CurrentPenumbraWidth => configuredPlanet != null
            ? configuredPlanet.PenumbraWidthAt(lightReveal != null ? lightReveal.Radius : configuredPlanet.initialLightRadius)
            : Mathf.Max(0.1f, penumbraWidth);

        public float BreuRadius => (lightReveal != null ? lightReveal.Radius : 0f) + CurrentPenumbraWidth;

        // Only redistribute the visible light inside BreuRadius. Combat and spawns use the original radii.
        public static (float core, float width) VisualRadiiAt(CampaignPlanet planet, float radius)
        {
            float width = planet.PenumbraWidthAt(radius);
            if (radius <= planet.initialLightRadius) return (radius, width);

            float t = Mathf.InverseLerp(planet.initialLightRadius, planet.missionTargetRadius, radius);
            float finalCore = planet.finalPenumbraRadius * FinalCoreFraction;
            // The preview uses t^1.5. Use linear growth on tight maps (Dumont) where
            // its final slope would otherwise make the bands shrink near the goal.
            if (1.5f * (finalCore - planet.initialLightRadius) <= planet.finalPenumbraRadius - planet.initialPenumbraRadius)
                t *= Mathf.Sqrt(t);

            float core = Mathf.Lerp(planet.initialLightRadius, finalCore, t);
            core += Mathf.Max(0f, radius - planet.missionTargetRadius);
            return (core, radius + width - core);
        }

        private (float core, float width) MissionRadii(float radius)
        {
            if (configuredPlanet == null) return (radius, CurrentPenumbraWidth);
            var (core, width) = VisualRadiiAt(configuredPlanet, radius);
            // The victory burst clears the penumbra together with the projected shadows.
            float cleared = (radius - core) * PurificationProgress;
            return (core + cleared, width - cleared);
        }

        internal string Location { get; private set; }

        public void ConfigurePlanet(CampaignPlanet planet, int victories = 0)
        {
            flashTrail?.Dispose();
            flashTrail = null;
            ReleaseCityLighting();
            configuredPlanet = planet;
            if (!sceneFloor && lightReveal)
            {
                if (planet?.id == "nivora")
                {
                    iceTerrain = KeplerTerrain.Create(victories, lightReveal.transform, darknessMaterial);
                    if (iceTerrain)
                    {
                        sceneFloor = iceTerrain.Floor;
                        sceneScenery = iceTerrain.transform;
                        Location = iceTerrain.Location;
                    }
                }
                else if (FrontierTerrain.Supports(planet?.id))
                {
                    frontier = FrontierTerrain.Create(planet, lightReveal.transform, victories, darknessMaterial);
                    sceneFloor = frontier.Floor;
                    sceneScenery = frontier.transform;
                    Location = frontier.Location;
                }
                if (sceneFloor)
                {
                    var origin = lightReveal.transform.position;
                    const float width = 64f;
                    iceShadowMap = new Vector4(origin.x - width / 2, origin.y - width / 2, 1f / width, 1f / width);
                    iceShadows = new VelariaActorShadows(gameObject.scene, darknessMaterial, iceShadowMap, 1024);
                    foreach (var group in legacyScenery)
                        if (group) group.gameObject.SetActive(false);
                    HideLegacyTerrain();
                }
            }
            bool useTerrain = HasAuthoredFloor || planet?.floorTiles != null;
            if (lightReveal != null)
                lightReveal.SetVisualRadii(planet != null ? MissionRadii : null);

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
            if (useTerrain) HideLegacyTerrain();
        }

        private void HideLegacyTerrain()
        {
            if (legacyFloorRoot != null)
                foreach (var renderer in legacyFloorRoot.GetComponentsInChildren<SpriteRenderer>(true))
                    if (renderer.name == "Purified Floor" || renderer.name == "Corrupted Floor")
                        HideLegacyFloor(renderer);
            if (legacyGroundTilemaps != null)
                foreach (var tilemap in legacyGroundTilemaps) HideLegacyFloor(tilemap);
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
            var mission = CampaignMissionRuntime.Active;
            if (!AvenueLink.Viewer && (!mission || !mission.Duo || !mission.Boarding))
            {
                ClampPlayerAtBreu(player, playerBody, ref boundarySounded);
                if (mission && mission.Duo)
                {
                    var duo = mission.Duo;
                    ClampPlayerAtBreu(duo.Guest.transform, duo.GuestBody, ref guestBoundarySounded);
                    duo.KeepInFrame(targetCamera);
                }
            }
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

        private KeplerTerrain iceTerrain;
        private FrontierTerrain frontier;

        private void FitToCamera()
        {
            if (targetCamera == null || !targetCamera.orthographic) return;
            if (iceTerrain) iceTerrain.ConfineView(targetCamera);
            else if (frontier) KeplerTerrain.ConfineView(targetCamera, sceneFloor, sceneFloor.sprite.pixelsPerUnit);
            transform.SetPositionAndRotation(targetCamera.transform.position + targetCamera.transform.forward * (targetCamera.nearClipPlane + 0.02f), targetCamera.transform.rotation);
            transform.localScale = new Vector3(targetCamera.orthographicSize * 2f * targetCamera.aspect, targetCamera.orthographicSize * 2f, 1f);
        }

        private bool boundarySounded, guestBoundarySounded;

        private void ClampPlayerAtBreu(Transform player, Rigidbody2D playerBody, ref bool boundarySounded)
        {
            if (player == null || lightReveal == null) return;
            Vector2 center = lightReveal.transform.position;
            Vector2 offset = (Vector2)player.position - center;
            var mission = CampaignMissionRuntime.Active;
            float limit = mission && mission.AwaitingExtraction
                ? mission.ExtractionBoundary : Mathf.Max(0.1f, (mission?.Field?.Reach ?? BreuRadius) - 0.05f);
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


        // Shared by the Scene preview and gameplay as the tower grows.
        public void ApplyPenumbraSettings(MaterialPropertyBlock block)
        {
            float opacity = Mathf.Clamp01(penumbraOpacity);
            block.SetFloat("_PenumbraOpacity", opacity);
            block.SetVector("_PenumbraSteps", new Vector4(2f, FirstBandFraction,
                Mathf.Clamp(outerPenumbraOpacity, opacity, 1f), 0f));
        }

        private void UpdateMaterialProperties()
        {
            if (overlay == null || darknessMaterial == null) return;
            Vector2 center = lightReveal != null ? (Vector2)lightReveal.transform.position : Vector2.zero;
            var (radius, width) = MissionRadii(lightReveal != null ? lightReveal.Radius : 0f);
            overlay.GetPropertyBlock(properties);
            var field=CampaignMissionRuntime.Active?.Field;
            properties.SetInt("_FieldCount",field?.LightCount??0);
            if(field!=null)
            {
                properties.SetVectorArray("_FieldLights",field.Lights);
                field.Shape(ref radius,ref width);
            }
            properties.SetVector(CenterId, center);
            properties.SetFloat(LightRadiusId, radius);
            properties.SetFloat(PenumbraWidthId, width);
            properties.SetFloat(BandSizeId, Mathf.Max(0.01f, pixelStepWorld));
            properties.SetColor("_Color", Color.black);
            ApplyPenumbraSettings(properties);
            properties.SetVector(PurificationWaveId, purificationWave);
            properties.SetFloat(FurnaceHitId, FurnaceFlicker());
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
                    cityLighting.Apply(properties, terrain, player, center, radius, width, 1f - PurificationProgress);
                    return;
                }
                if (iceShadows != null)
                {
                    properties.SetVector("_IceShadowMap", iceShadowMap);
                    iceShadows.Render(properties, player, center, radius, width);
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
            iceShadows?.Dispose();
            iceShadows = null;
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
            if (lightReveal != null) lightReveal.SetVisualRadii(null);
            RestoreLegacyFloor();
            if (generatedSprite != null) Destroy(generatedSprite);
            if (ownsDarknessMaterial && darknessMaterial != null) Destroy(darknessMaterial);
        }
    }
}
