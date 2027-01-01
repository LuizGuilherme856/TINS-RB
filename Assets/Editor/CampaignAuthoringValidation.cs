using System;
using System.Collections.Generic;
using System.Linq;
using TINS.Campaign;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

public static class CampaignAuthoringValidation
{
    private const string CatalogPath = "Assets/TINS - New Mechanics/Campaign/Resources/CampaignCatalog.asset";
    private const string BasePath = "Assets/Scenes/Campaign/CampaignBase.unity";
    private const string MissionPath = "Assets/Scenes/HR Floor one.unity";

    [MenuItem("Tools/TINS/Validate Campaign Content")]
    private static void ValidateFromMenu()
    {
        List<string> issues = CollectIssues();
        if (issues.Count == 0) Debug.Log("Conteúdo da campanha validado.");
        foreach (string issue in issues) Debug.LogError(issue);
    }

    public static List<string> CollectIssues()
    {
        var issues = new List<string>();
        var catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CatalogPath);
        if (catalog == null)
        {
            issues.Add("CampaignCatalog não encontrado.");
            return issues;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            issues.Add("Valide o conteúdo fora do Play Mode.");
            return issues;
        }

        if (!Resources.Load<CampaignBalance>("CampaignBalance"))
            issues.Add("Falta CampaignBalance em Resources.");
        var cards = Resources.Load<MissionUpgradeCatalog>("MissionUpgrades");
        if (!cards || cards.entries == null || cards.offerProgress == null)
            issues.Add("Falta o catálogo de cartas da Fornalha.");
        else
        {
            int available = cards.entries.Where(c => c != null && !c.requiresFlash && !string.IsNullOrEmpty(c.id))
                .Select(c => c.effect).Distinct().Count();
            if (cards.offerProgress.Length > 0 && cards.cardsPerOffer + cards.offerProgress.Length - 1 > available)
                issues.Add("MissionUpgrades não possui cartas suficientes para todas as escolhas sem Flash.");
            float last = 0f;
            foreach (float threshold in cards.offerProgress)
            {
                if (threshold <= last || threshold >= 1f) issues.Add("MissionUpgrades requer progresso crescente entre 0 e 1.");
                last = threshold;
            }
        }

        // URP checks all loaded lights, even those in other preview scenes. Only one
        // preview is open at a time. Restore the editor's lights even on validation failure.
        var lights = UnityEngine.Object.FindObjectsByType<Light2D>(FindObjectsSortMode.None)
            .Where(l => l.isActiveAndEnabled && l.lightType == Light2D.LightType.Global).ToArray();
        Scene hub = default;
        try
        {
            foreach (var light in lights) light.enabled = false;
            var missions = EditorBuildSettings.scenes
                .Where(s => s.enabled && CampaignTravel.IsMissionScene(System.IO.Path.GetFileNameWithoutExtension(s.path)))
                .Select(s => s.path).ToList();
            foreach (var required in new[] { MissionPath, $"Assets/Scenes/Campaign/{CampaignTravel.VelariaScene}.unity" })
                if (!missions.Contains(required)) issues.Add($"Habilite a cena obrigatória {required} na build.");
            foreach (var path in missions) ValidateMission(path, issues);
            hub = EditorSceneManager.OpenPreviewScene(BasePath);
            ValidateScene(hub, typeof(CampaignBaseController), issues);
            var navigation = Components<CampaignPlanetNavigation>(hub).FirstOrDefault();
            var markers = navigation == null
                ? Array.Empty<string>()
                : ReadMarkerIds(navigation, issues);

            ValidatePlanets(catalog, markers, issues);
            ValidateTranslations(catalog, issues);
            var nodes = Components<CampaignSkillTreeNodeView>(hub).ToLookup(n => n.SkillId);
            var ids = new HashSet<string>();
            foreach (var skill in catalog.skills ?? Array.Empty<CampaignSkill>())
            {
                if (!skill || string.IsNullOrWhiteSpace(skill.id) || !ids.Add(skill.id))
                    issues.Add("Habilidade sem definição, sem ID ou duplicada.");
                else if (nodes[skill.id].Count() != 1 || nodes[skill.id].First().SkillAsset != skill)
                    issues.Add($"Nó ausente, duplicado ou incorreto para {skill.id}. Sincronize CampaignBase.");
            }
            foreach (var skill in catalog.skills ?? Array.Empty<CampaignSkill>())
                if (skill && skill.id != null && skill.id.StartsWith("mastery-", StringComparison.Ordinal) &&
                    (skill.prerequisites == null || skill.prerequisites.Length == 0 || skill.prerequisites[0]?.skill == null))
                    issues.Add($"{skill.name} — defina o primeiro pré-requisito da especialização.");
            foreach (CampaignSkill skill in catalog.skills ?? Array.Empty<CampaignSkill>())
                if (skill != null && skill.effectType == CampaignSkillEffectType.WeaponUnlock && skill.GetUnlockedWeapon() == null)
                    issues.Add($"{skill.name} — atribua o GunData desbloqueado.");
        }
        finally
        {
            try { if (hub.IsValid()) EditorSceneManager.ClosePreviewScene(hub); }
            finally { foreach (var light in lights) if (light) light.enabled = true; }
        }
        return issues;
    }

    private static void ValidateMission(string path, List<string> issues)
    {
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
        {
            issues.Add($"Cena de missão ausente: {path}.");
            return;
        }
        Scene scene = EditorSceneManager.OpenPreviewScene(path);
        try
        {
            ValidateScene(scene, typeof(CampaignMissionRuntime), issues);
            if (CampaignTravel.IsVelariaScene(scene.name) && !Components<CampaignDarknessBands>(scene).Any(b => b.HasAuthoredFloor))
                issues.Add($"{scene.name} — atribua o piso da cidade ao Campaign Darkness Overlay.");
            var runtime = Components<CampaignMissionRuntime>(scene).FirstOrDefault();
            if (!runtime) return;
            var fields = new SerializedObject(runtime);
            foreach (string name in new[] { "catalog", "tower", "deposit", "lightReveal", "playerHealth", "soulInventory",
                         "spawner", "darkness", "statsDefinition", "tutorial", "missionTimeline", "flashHud", "towerHealthHud" })
                if (fields.FindProperty(name)?.objectReferenceValue == null)
                    issues.Add($"{scene.name} — campo obrigatório da missão: {name}.");
            var health = fields.FindProperty("playerHealth")?.objectReferenceValue as Health;
            var pistol = health ? health.GetComponent<EnsureStartingPistol>() : null;
            if (!pistol || new SerializedObject(pistol).FindProperty("startingPistol").objectReferenceValue == null)
                issues.Add($"{scene.name} — configure o GunData no EnsureStartingPistol do jogador.");
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    private static void ValidateTranslations(CampaignCatalog catalog, List<string> issues)
    {
        var collection = UnityEditor.Localization.LocalizationEditorSettings.GetStringTableCollection("Campaign");
        if (collection == null || collection.SharedData.Entries.Count == 0)
        {
            issues.Add("Tabela de localização Campaign ausente ou vazia.");
            return;
        }

        var fonts = UnityEditor.Localization.LocalizationEditorSettings.GetAssetTableCollection("CampaignFonts");
        var reference = collection.StringTables.FirstOrDefault(t => t.LocaleIdentifier.Code == "en");
        // Check unique argument indexes, input tokens and markup. Word order and plural forms can vary.
        static string Signature(string value) => string.Join("|", System.Text.RegularExpressions.Regex
            .Matches(value, @"\{(?:\d+|[A-Z_]+)|<[^>]+>").Cast<System.Text.RegularExpressions.Match>()
            .Select(m => m.Value).Distinct().OrderBy(x => x, StringComparer.Ordinal));

        foreach (string code in new[] { "en", "zh-Hans", "pt-BR", "es-ES", "ru", "de", "fr", "ja", "pl", "ko" })
        {
            var table = collection.StringTables.FirstOrDefault(t => t.LocaleIdentifier.Code == code);
            if (!table)
            {
                issues.Add($"Campaign — idioma ausente ({code}).");
                continue;
            }
            var fontTable = fonts?.AssetTables.FirstOrDefault(t => t.LocaleIdentifier.Code == code);
            var guid = fontTable?.GetEntry("UI")?.Guid;
            var font = string.IsNullOrEmpty(guid) ? null :
                AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (!font || !font.sourceFontFile)
                issues.Add($"CampaignFonts — fonte UI ausente ({code}).");
            var characters = new HashSet<char>();
            foreach (var key in collection.SharedData.Entries)
            {
                var value = table.GetEntry(key.Id)?.Value;
                if (string.IsNullOrWhiteSpace(value))
                {
                    issues.Add($"Campaign — tradução ausente para {key.Key} ({code}).");
                    continue;
                }
                if (reference && Signature(reference.GetEntry(key.Id)?.Value ?? "") != Signature(value))
                    issues.Add($"Campaign — confira os marcadores de {key.Key} ({code}).");
                characters.UnionWith(value);
                characters.UnionWith(value.ToUpperInvariant());
            }
            if (font && font.sourceFontFile)
            {
                var missing = characters.Where(ch => !char.IsControl(ch) && !font.sourceFontFile.HasCharacter(ch));
                string glyphs = new string(missing.ToArray());
                if (glyphs.Length > 0) issues.Add($"CampaignFonts — caracteres ausentes ({code}): {glyphs}");
            }
        }

        void RequireKey(string key)
        {
            if (collection.SharedData.GetEntry(key) == null)
                issues.Add($"Campaign — chave ausente: {key}.");
        }
        foreach (var hint in Resources.LoadAll<PopupTutorialData>("Journey"))
            RequireKey("journey." + hint.name);
        foreach (var skill in catalog.skills ?? Array.Empty<CampaignSkill>())
        {
            if (skill == null) continue;
            RequireKey($"skill.{skill.id}.name");
            RequireKey($"skill.{skill.id}.description");
        }
    }

    private static IEnumerable<T> Components<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));

    private static void ValidateScene(Scene scene, Type entryPoint, List<string> issues)
    {
        if (entryPoint == typeof(CampaignMissionRuntime))
        {
            var tutorial = Components<CampaignMissionTutorial>(scene).FirstOrDefault();
            var labels = tutorial ? tutorial.GetComponentsInChildren<TMPro.TMP_Text>(true) : Array.Empty<TMPro.TMP_Text>();
            foreach (string key in new[] { "Instruction Heading", "Instruction Text" })
                if (labels.Count(label => label.name == key) != 1)
                    issues.Add($"{scene.name} — missing or duplicate tutorial label: {key}.");
        }
        if (!EditorBuildSettings.scenes.Any(buildScene => buildScene.enabled && buildScene.path == scene.path))
            issues.Add($"{scene.name} — habilite a cena nas configurações de build.");
        if (scene.GetRootGameObjects().Sum(root => root.GetComponentsInChildren(entryPoint, true).Length) != 1)
            issues.Add($"{scene.name} — a cena deve ter exatamente um {entryPoint.Name}.");
        if (!Components<Camera>(scene).Any(camera => camera.CompareTag("MainCamera")))
            issues.Add($"{scene.name} — falta a câmera com tag MainCamera usada pelo prefab do jogador.");
        var player = Components<PlayerInputHandler>(scene).FirstOrDefault(input => input.CompareTag("Player") && !input.GetIsClone());
        if (player == null || new SerializedObject(player).FindProperty("mainCamera").objectReferenceValue == null)
            issues.Add($"{scene.name} — atribua a câmera no PlayerInputHandler do jogador.");
        if (!Components<HolderScriptableObjects>(scene).Any(holder =>
                holder.CompareTag("ObjectHolder") && holder.globalStats != null && holder.statsCalculator != null &&
                holder.runData != null && holder.runeInventory != null))
            issues.Add($"{scene.name} — ObjectHolder ausente ou incompleto para os componentes compartilhados.");
    }

    private static string[] ReadMarkerIds(CampaignPlanetNavigation navigation, List<string> issues)
    {
        SerializedProperty list = new SerializedObject(navigation).FindProperty("markers");
        var ids = new string[list.arraySize];
        for (int i = 0; i < list.arraySize; i++)
        {
            var marker = list.GetArrayElementAtIndex(i).objectReferenceValue as CampaignPlanetMarker;
            if (marker == null || marker.Button == null || marker.PlanetArt == null)
                issues.Add($"CampaignBase — marcador {i + 1} sem botão ou arte.");
            ids[i] = marker?.PlanetId;
        }
        return ids;
    }

    private static void ValidatePlanets(CampaignCatalog catalog, string[] markers, List<string> issues)
    {
        var planets = (catalog.planets ?? Array.Empty<CampaignPlanet>()).Where(planet => planet != null).ToArray();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var checkedPrefabs = new HashSet<GameObject>();
        var manifest = Resources.Load<TextAsset>("Mission Travel/planetas-estaticos");
        var art = manifest != null ? JsonUtility.FromJson<TravelArt>(manifest.text) : null;

        foreach (CampaignPlanet planet in planets)
        {
            if (string.IsNullOrWhiteSpace(planet.id) || !ids.Add(planet.id))
                issues.Add($"{planet.displayName} — ID vazio ou duplicado: {planet.id}.");
            if (markers.Count(id => id == planet.id) != 1)
                issues.Add($"{planet.displayName} — deve haver um marcador no mapa para {planet.id}.");
            foreach (string stage in new[] { "escuro", "luz-25", "luz-75", "iluminado" })
                if (art?.entries?.Any(entry => entry.planet_id == planet.id && entry.lighting_id == stage) != true)
                    issues.Add($"{planet.displayName} — falta a arte de viagem do estágio {stage}.");
            for (int stage = 0; stage < 5; stage++)
            {
                string path = $"Assets/TINS - New Mechanics/Campaign/Resources/PlanetRotations/{planet.id}/{planet.id}-{stage}.png";
                if (AssetDatabase.GetMainAssetTypeAtPath(path) != typeof(Texture2D))
                    issues.Add($"{planet.displayName} — falta a rotação do mapa no estágio {stage}.");
            }

            if (planet.route)
            {
                var points = planet.route.points;
                if (points == null || points.Length < 1 || points.Length > 31 || planet.route.bossIndex < 0 ||
                    planet.route.bossIndex >= points.Length)
                    issues.Add($"{planet.id} — rota inválida. Use até 31 setores e um chefe válido.");
                else
                {
                    for (int i = 0; i < points.Length; i++)
                    {
                        var point = points[i];
                        if (point == null || point.predecessors == null ||
                            (i > 0 && point.predecessors.Length == 0) || point.predecessors.Any(j => j < 0 || j >= i))
                            issues.Add($"{planet.id} — pré-requisito inválido no setor {i}. Use índices anteriores.");
                        else if (point.kind is not (Contract.Defense or Contract.Network or Contract.Escort or
                            Contract.Sacrifice or Contract.Expedition or Contract.Confrontation))
                            issues.Add($"{planet.id} — contrato inválido no setor {i}.");
                    }
                }
            }
            var roster = planet.enemySettings;
            if (roster == null || roster.enemies == null ||
                !roster.enemies.Any(entry => entry != null && entry.prefab != null &&
                    entry.weight > 0f && entry.minimumLightRadius <= planet.initialLightRadius))
            {
                issues.Add($"{planet.displayName} — o elenco precisa de um inimigo comum disponível no raio inicial.");
            }
            if (roster == null) continue;
            var sectors = new HashSet<int>();
            foreach (var rule in roster.sectors ?? new List<SectorEncounter>())
                if (rule == null || rule.sector < 1 || rule.sector > planet.SectorCount || !sectors.Add(rule.sector))
                    issues.Add($"{roster.name} — ajuste de setor inválido ou duplicado.");
            if (roster.initialActiveEnemyLimit > roster.maximumActiveEnemies ||
                roster.minimumSpawnInterval > roster.initialSpawnInterval)
                issues.Add($"{roster.name} — revise os limites iniciais e finais do spawn.");
            if (roster.expeditionOverride.priorVictories > 0 && roster.expeditionOverride.priorVictories >= planet.missionsToPurify)
                issues.Add($"{roster.name} — o ajuste especial de expedição nunca é atingido em {planet.displayName}.");
            foreach (CampaignEnemyEntry entry in roster.enemies ?? new List<CampaignEnemyEntry>())
                ValidateEnemy(entry?.prefab, roster.name, checkedPrefabs, issues);
            foreach (var group in roster.eliteWave.Concat(roster.finalWave))
                ValidateEnemy(group?.prefab, roster.name, checkedPrefabs, issues);
        }

        foreach (CampaignPlanet planet in planets)
            foreach (string prerequisite in planet.prerequisitePlanetIds ?? Array.Empty<string>())
            {
                CampaignPlanet source = catalog.GetPlanet(prerequisite);
                if (source == null || CampaignPlanetDrawer.DependsOn(catalog, source, planet.id, new HashSet<string>()))
                    issues.Add($"{planet.displayName} — rota inválida ou circular: {prerequisite}.");
            }
    }

    private static void ValidateEnemy(GameObject prefab, string roster, HashSet<GameObject> checkedPrefabs, List<string> issues)
    {
        if (prefab == null)
        {
            issues.Add($"{roster} — há uma entrada sem prefab de inimigo.");
            return;
        }
        if (!checkedPrefabs.Add(prefab)) return;
        if (!prefab.TryGetComponent(out EnemyHealth health) || health.enemyData == null || !prefab.TryGetComponent<PoolCreator>(out _))
            issues.Add($"{prefab.name} — a raiz precisa de EnemyHealth, EnemyData e PoolCreator.");
        if (health != null && health.enemyData != null && health.enemyData.health <= 0f)
            issues.Add($"{prefab.name} — defina vida base positiva no EnemyData.");
        if (health)
            foreach (var movement in prefab.GetComponents<MonoBehaviour>().Where(c => c is EnemyAI || c is MoveTowardsPlayer))
                if (new SerializedObject(movement).FindProperty("enemyData")?.objectReferenceValue != health.enemyData)
                    issues.Add($"{prefab.name} — EnemyData divergente em {movement.GetType().Name} e EnemyHealth.");
        if (!prefab.TryGetComponent(out EnemyTowerAttack attack)) return;
        var settings = new SerializedObject(attack);
        if (!settings.FindProperty("useAnimationEvent").boolValue) return;
        var animator = settings.FindProperty("attackAnimator").objectReferenceValue as Animator ?? prefab.GetComponent<Animator>();
        string trigger = settings.FindProperty("attackTrigger").stringValue;
        var overrideController = animator?.runtimeAnimatorController as AnimatorOverrideController;
        var controller = (overrideController?.runtimeAnimatorController ?? animator?.runtimeAnimatorController) as AnimatorController;
        if (animator == null || animator.gameObject != attack.gameObject || controller == null ||
            !controller.parameters.Any(parameter => parameter.name == trigger && parameter.type == AnimatorControllerParameterType.Trigger))
        {
            issues.Add($"{prefab.name} — o Animator do ataque precisa estar na raiz e ter o trigger {trigger}.");
            return;
        }

        var clips = controller.layers.SelectMany(layer => FindAttackStates(layer.stateMachine, trigger))
            .SelectMany(state => AnimationClips(state.motion)).Distinct().ToArray();
        if (clips.Length == 0) issues.Add($"{prefab.name} — nenhuma transição usa {trigger} para tocar um ataque.");
        foreach (AnimationClip original in clips)
        {
            AnimationClip clip = overrideController?[original] ?? original;
            if (!AnimationUtility.GetAnimationEvents(clip).Any(animationEvent => animationEvent.functionName == nameof(EnemyTowerAttack.AnimationImpact)))
                issues.Add($"{prefab.name} — o clipe {clip.name} precisa do evento AnimationImpact.");
        }
    }

    private static IEnumerable<AnimatorState> FindAttackStates(AnimatorStateMachine machine, string trigger)
    {
        var transitions = machine.anyStateTransitions.Concat(machine.states.SelectMany(state => state.state.transitions));
        foreach (AnimatorStateTransition transition in transitions)
            if (transition.destinationState != null && transition.conditions.Any(condition => condition.parameter == trigger))
                yield return transition.destinationState;
        foreach (ChildAnimatorStateMachine child in machine.stateMachines)
            foreach (AnimatorState target in FindAttackStates(child.stateMachine, trigger))
                yield return target;
    }

    private static IEnumerable<AnimationClip> AnimationClips(Motion motion)
    {
        if (motion is AnimationClip clip) yield return clip;
        if (motion is BlendTree tree)
            foreach (ChildMotion child in tree.children)
                foreach (AnimationClip childClip in AnimationClips(child.motion))
                    yield return childClip;
    }

    [Serializable] private sealed class TravelArt { public TravelEntry[] entries; }
    [Serializable] private sealed class TravelEntry { public string planet_id; public string lighting_id; }
}
