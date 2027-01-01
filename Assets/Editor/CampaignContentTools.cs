using System;
using System.IO;
using System.Linq;
using TINS.Campaign;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CampaignEnemyVariant
{
    private const string Menu = "Assets/TINS/Create Enemy Variant";
    [MenuItem(Menu, true)]
    private static bool CanCreate() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        Selection.activeObject is GameObject root && PrefabUtility.IsPartOfPrefabAsset(root) &&
        root.TryGetComponent<EnemyHealth>(out _);

    [MenuItem(Menu)]
    private static void CreateSelected()
    {
        var root = (GameObject)Selection.activeObject;
        var path = EditorUtility.SaveFilePanelInProject("Criar variante", root.name + " Variant", "prefab",
            "Escolha o destino do prefab e do EnemyData.", Path.GetDirectoryName(AssetDatabase.GetAssetPath(root)));
        if (!string.IsNullOrEmpty(path)) Selection.activeObject = Create(root, path);
    }

    public static GameObject Create(GameObject source, string path)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !source || source.transform.parent ||
            !PrefabUtility.IsPartOfPrefabAsset(source) || !source.TryGetComponent<EnemyHealth>(out var health) ||
            !health.enemyData || !source.TryGetComponent<PoolCreator>(out _))
            throw new InvalidOperationException("Escolha um prefab de inimigo com EnemyData e PoolCreator.");
        if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !path.EndsWith(".prefab") || File.Exists(path))
            throw new ArgumentException("Escolha um novo caminho dentro de Assets.", nameof(path));
        string dataPath = AssetDatabase.GenerateUniqueAssetPath(path.Substring(0, path.Length - 7) + " Data.asset");
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
            instance.name = Path.GetFileNameWithoutExtension(path);
            var definition = Object.Instantiate(health.enemyData);
            AssetDatabase.CreateAsset(definition, dataPath);
            foreach (var component in instance.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!component) continue;
                var so = new SerializedObject(component);
                var field = component is EnemyHealth ? so.FindProperty("<enemyData>k__BackingField") : so.FindProperty("enemyData");
                if (field == null || field.propertyType != SerializedPropertyType.ObjectReference) continue;
                if ((component.gameObject != instance || component is not (EnemyAI or MoveTowardsPlayer or EnemyHealth)) &&
                    field.objectReferenceValue != health.enemyData) continue;
                field.objectReferenceValue = definition;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var saved = PrefabUtility.SaveAsPrefabAsset(instance, path);
            if (!saved || saved.GetComponent<EnemyHealth>().enemyData != definition)
                throw new InvalidOperationException("Falha ao criar a variante.");
            return saved;
        }
        catch
        {
            if (AssetDatabase.LoadMainAssetAtPath(path)) AssetDatabase.DeleteAsset(path);
            if (AssetDatabase.LoadMainAssetAtPath(dataPath)) AssetDatabase.DeleteAsset(dataPath);
            throw;
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
}

public sealed class CampaignCombatPreview : EditorWindow
{
    private GunData gun;
    private int planetIndex, victories, enemyIndex, rank;
    private float radius, flightTime;
    private bool stunned, scatter, firstBullet;
    [MenuItem("Tools/TINS/Combat Preview")]
    public static void Open() => GetWindow<CampaignCombatPreview>("TINS • Combate");

    private void OnGUI()
    {
        var catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
        if (!catalog || catalog.planets.Length == 0) return;
        var worlds = catalog.planets;
        planetIndex = EditorGUILayout.Popup("Planeta", Mathf.Clamp(planetIndex, 0, worlds.Length-1),
            worlds.Select(p => p.displayName).ToArray());
        var world = worlds[planetIndex];
        var roster = world.enemySettings;
        if (!roster || roster.enemies.Count == 0) return;
        victories = EditorGUILayout.IntSlider("Vitórias anteriores", victories, 0, world.missionsToPurify-1);
        radius = EditorGUILayout.Slider("Raio de pressão", radius, world.initialLightRadius, world.missionTargetRadius);
        enemyIndex = EditorGUILayout.Popup("Inimigo", Mathf.Clamp(enemyIndex, 0, roster.enemies.Count-1),
            roster.enemies.Select(e => e?.prefab ? e.prefab.name : "—").ToArray());
        gun = (GunData)EditorGUILayout.ObjectField("Arma", gun, typeof(GunData), false);
        var bonus = catalog.skills.FirstOrDefault(s => s && s.effectType == CampaignSkillEffectType.GunDamage);
        if (bonus) rank = EditorGUILayout.IntSlider("Nível de dano", rank, 0, bonus.maximumRank);
        flightTime = EditorGUILayout.FloatField("Tempo de voo (s)", Mathf.Max(0f, flightTime));
        stunned = EditorGUILayout.Toggle("Alvo atordoado", stunned);
        scatter = EditorGUILayout.Toggle("Dispersão", scatter);
        firstBullet = EditorGUILayout.Toggle("Primeira bala reforçada", firstBullet);
        EditorGUILayout.HelpBox("Campanha solo, ciclo inicial. Sem crítico, resistência, efeitos de variantes ou modificadores legados. Valores por projétil.", MessageType.Info);
        var enemy = roster.enemies[enemyIndex]?.prefab;
        if (!enemy || !enemy.TryGetComponent<EnemyHealth>(out var health) || !health.enemyData || !gun) return;
        if (GUILayout.Button("Calcular confronto"))
        {
            var scaled = roster.BuildEncounter(world, victories, victories);
            try
            {
                int steps = CampaignMissionEnemies.HealthStep(radius, scaled) -
                            CampaignMissionEnemies.HealthStep(world.initialLightRadius, scaled);
                float life = health.enemyData.health * (1 + steps * scaled.extraHealthPerWave) * scaled.healthMultiplier;
                if (world.id == "nivora" && !health.enemyData.bossOrElite && health is not BossHealth &&
                    enemy.TryGetComponent<Rigidbody2D>(out var body) && body.mass >= 5f) life *= .8f;
                life = Mathf.Max(1, life);
                float damage = gun.damage * (1 + (bonus ? bonus.EffectAtRank(rank).x : 0f));
                if (scatter) damage *= CampaignBalance.Current.scatterDamage;
                if (firstBullet) damage *= 2f;
                damage = Mathf.Max(gun.minDamageFalloff, damage * (1 - Mathf.Max(0, flightTime) * gun.damageFalloffMultiplier));
                if (stunned) damage *= FlashData.Shared.stunnedDamageMultiplier;
                string shots = damage > 0 ? Mathf.CeilToInt(life / damage).ToString() : "∞";
                result = $"Vida {life:0.##}     Dano {damage:0.##}     Tiros {shots}";
            }
            finally { DestroyImmediate(scaled); }
        }
        else if (GUI.changed) result = null;
        if (!string.IsNullOrEmpty(result)) EditorGUILayout.LabelField(result, EditorStyles.boldLabel);
    }

    private string result;
}
