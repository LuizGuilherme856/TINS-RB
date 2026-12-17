using TINS.Campaign;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Draw the authored city through its gameplay shader, only for lit Scene cameras.
[InitializeOnLoad]
internal static class VelariaLightingPreview
{
    private const string Menu = "Tools/TINS/Prévia da iluminação de Velária";
    private const string FullLightMenu = "Tools/TINS/Velária - Luz máxima na prévia";
    private static bool FullLight => SessionState.GetBool(FullLightMenu, false);
    private static bool Enabled => SessionState.GetBool(Menu, true);
    private static SpriteRenderer veil;
    private static Sprite pixel;
    private static CampaignDarknessBands bands;
    private static CampaignCatalog catalog;
    private static SerializedObject fields;
    private static Light2D lamp;
    private static VelariaLighting cityLighting;
    private static float inner, outer;
    private static bool originalTowerShadows;
    private static readonly MaterialPropertyBlock block = new();
    private static readonly System.Collections.Generic.List<SpriteRenderer> sprites = new();
    private static double nextRefresh;

    static VelariaLightingPreview()
    {
        EditorApplication.update += Tick;
        Undo.undoRedoPerformed += InvalidateLighting;
        Undo.postprocessModifications += changes =>
        {
            if (cityLighting != null) InvalidateLighting();
            return changes;
        };
        EditorApplication.hierarchyChanged += InvalidateLighting;
        AssemblyReloadEvents.beforeAssemblyReload += Clear;
        EditorApplication.playModeStateChanged += _ => Clear();
        EditorSceneManagerHook();
        RenderPipelineManager.beginCameraRendering += Begin;
        RenderPipelineManager.endCameraRendering += End;
    }

    private static void EditorSceneManagerHook()
    {
        UnityEditor.SceneManagement.EditorSceneManager.sceneClosing += (scene, _) =>
        {
            if (bands && bands.gameObject.scene == scene) Clear();
        };
    }

    [MenuItem(Menu)]
    private static void Toggle()
    {
        SessionState.SetBool(Menu, !Enabled);
        Clear();
        SceneView.RepaintAll();
    }

    [MenuItem(Menu, true)]
    private static bool Validate()
    {
        UnityEditor.Menu.SetChecked(Menu, Enabled);
        return true;
    }

    [MenuItem(FullLightMenu)]
    private static void ToggleFullLight()
    {
        SessionState.SetBool(FullLightMenu, !FullLight);
        SceneView.RepaintAll();
    }

    [MenuItem(FullLightMenu, true)]
    private static bool ValidateFullLight()
    {
        UnityEditor.Menu.SetChecked(FullLightMenu, FullLight);
        return Enabled && !EditorApplication.isPlayingOrWillChangePlaymode &&
            CampaignTravel.IsVelariaScene(SceneManager.GetActiveScene().name);
    }

    private static void Tick()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
            !Enabled || !CampaignTravel.IsVelariaScene(SceneManager.GetActiveScene().name))
        {
            if (veil) Clear();
            return;
        }
        if (EditorApplication.timeSinceStartup < nextRefresh) return;
        nextRefresh = EditorApplication.timeSinceStartup + .066;
        if (!bands || !veil || bands.gameObject.scene != SceneManager.GetActiveScene())
        {
            Clear();
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                bands = root.GetComponentInChildren<CampaignDarknessBands>();
                if (bands) break;
            }
            if (!bands || !bands.HasAuthoredFloor) return;
            catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
            fields = new SerializedObject(bands);
            var go = new GameObject("Prévia de iluminação") { hideFlags = HideFlags.HideAndDontSave };
            veil = go.AddComponent<SpriteRenderer>();
            pixel = Sprite.Create(Texture2D.whiteTexture, new Rect(0,0,1,1), Vector2.one * .5f, 1);
            pixel.hideFlags = HideFlags.HideAndDontSave;
            veil.sprite = pixel;
            veil.sortingLayerName = "EnemyBullet";
            veil.sortingOrder = short.MaxValue;
            veil.enabled = false;
        }
        if (SceneView.lastActiveSceneView && SceneView.lastActiveSceneView.sceneLighting)
            SceneView.RepaintAll();
    }

    private static void Begin(ScriptableRenderContext context, Camera camera)
    {
        if (!veil || !bands || !catalog || camera.cameraType != CameraType.SceneView ||
            EditorApplication.isPlayingOrWillChangePlaymode || lamp) return;
        var view = SceneView.currentDrawingSceneView;
        if (view && !view.sceneLighting) return;
        fields.Update();
        var floor = fields.FindProperty("sceneFloor").objectReferenceValue as SpriteRenderer;
        var props = fields.FindProperty("sceneScenery").objectReferenceValue as Transform;
        var reveal = fields.FindProperty("lightReveal").objectReferenceValue as PurificationReveal;
        var player = fields.FindProperty("player").objectReferenceValue as Transform;
        var planet = catalog.GetPlanet("velaria");
        if (!floor || !props || !reveal || !reveal.PurificationLight || planet == null) return;
        // TowerCrystalDeposit aligns the light with the tower during Awake.
        var center = reveal.transform.parent ? reveal.transform.parent.position : reveal.transform.position;
        var focus = player ? player.position : center;
        var (radius, width) = CampaignDarknessBands.VisualRadiiAt(planet,
            FullLight ? planet.missionTargetRadius : planet.initialLightRadius);
        lamp = reveal.PurificationLight;
        inner = lamp.pointLightInnerRadius;
        outer = lamp.pointLightOuterRadius;
        originalTowerShadows = lamp.shadowsEnabled;
        lamp.shadowsEnabled = false;
        PurificationReveal.SetLightRadii(lamp, radius, width, true);
        veil.sharedMaterial = fields.FindProperty("darknessMaterial").objectReferenceValue as Material;
        veil.transform.position = center;
        veil.transform.localScale = floor.bounds.size + Vector3.one;
        block.Clear();
        block.SetVector("_Center", center);
        block.SetFloat("_LightRadius", radius);
        block.SetFloat("_PenumbraWidth", width);
        block.SetFloat("_PurifiedRadius", radius * planet.purifiedGrassRadiusRatio);
        block.SetFloat("_BandSize", fields.FindProperty("pixelStepWorld").floatValue);
        bands.ApplyPenumbraSettings(block);
        block.SetColor("_Color", Color.black);
        block.SetFloat("_TerrainEnabled", 1);
        block.SetVector("_FloorMapParams", new Vector4(focus.x, focus.y, 1, 0));
        block.SetFloat("_SceneSprite", 0);
        block.SetFloat("_TerrainOnly", 0);
        veil.SetPropertyBlock(block);
        veil.enabled = true;
        block.SetFloat("_SceneSprite", 1);
        block.SetFloat("_TerrainOnly", 1);
        cityLighting ??= new VelariaLighting(props, center, planet.finalPenumbraRadius, floor.sharedMaterial);
        cityLighting.Apply(block, floor, player, center, radius, width);
        props.GetComponentsInChildren(true, sprites);
        sprites.Add(floor);
    }

    private static void End(ScriptableRenderContext context, Camera camera)
    {
        if (camera.cameraType == CameraType.SceneView) Restore();
    }

    private static void Restore()
    {
        if (veil) veil.enabled = false;
        if (lamp)
        {
            lamp.pointLightInnerRadius = inner;
            lamp.pointLightOuterRadius = outer;
            lamp.shadowsEnabled = originalTowerShadows;
        }
        lamp = null;
        foreach (var sr in sprites) if (sr) sr.SetPropertyBlock(null);
        sprites.Clear();
    }

    private static void InvalidateLighting()
    {
        cityLighting?.Dispose();
        cityLighting = null;
    }

    private static void Clear()
    {
        Restore();
        InvalidateLighting();
        if (veil) Object.DestroyImmediate(veil.gameObject);
        if (pixel) Object.DestroyImmediate(pixel);
        fields?.Dispose();
        fields = null;
        bands = null;
    }
}
