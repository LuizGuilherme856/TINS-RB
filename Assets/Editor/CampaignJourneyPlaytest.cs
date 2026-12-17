using System;
using System.IO;
using TINS.Campaign;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
internal static class CampaignJourneyPlaytest
{
    private const string Menu = "Tools/TINS/Testar jornada inicial";
    private const string CatsMenu = "Tools/TINS/Testar nave com 5 gatos";
    private const string ActiveKey = "TINS.Journey.PlaytestActive";
    private const string PreviousSceneKey = "TINS.Journey.PreviousStartScene";

    static CampaignJourneyPlaytest()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(ActiveKey, false)) return;
            var path = SessionState.GetString(PreviousSceneKey, "");
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            SessionState.EraseString(CampaignProfile.PlaytestPathKey);
            SessionState.EraseString(PreviousSceneKey);
            SessionState.EraseBool(ActiveKey);
        };
    }

    [MenuItem(Menu, true)]
    [MenuItem(CatsMenu, true)]
    private static bool CanStart() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

    [MenuItem(Menu)]
    private static void Start() => StartPlaytest("CampaignTitle");

    [MenuItem(CatsMenu)]
    private static void StartWithCats()
    {
        var catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
        string[] coats = { "GreyTabby", "Tuxedo", "Calico", "Siamese", "White" };
        if (!catalog || catalog.planets.Length < coats.Length)
            throw new InvalidOperationException("O teste precisa de cinco planetas no catálogo.");

        var profile = new CampaignProfile();
        profile.MarkJourneyHint("ship-board-visited");
        for (int i = 0; i < coats.Length; i++)
            profile.planetProgress.Add(new CampaignPlanetProgress
            {
                planetId = catalog.planets[i].id,
                rescued = true,
                catCoat = coats[i]
            });
        StartPlaytest(CampaignTravel.BaseScene, profile);
    }

    private static void StartPlaytest(string sceneName, CampaignProfile profile = null)
    {
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>($"Assets/Scenes/Campaign/{sceneName}.unity");
        if (!scene) throw new InvalidOperationException($"Cena {sceneName} não encontrada.");
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "JourneyPlaytests"));
        string savePath = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".json");
        if (profile != null)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(savePath, JsonUtility.ToJson(profile));
        }

        SessionState.SetString(PreviousSceneKey, EditorSceneManager.playModeStartScene != null ? AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) : "");
        SessionState.SetString(CampaignProfile.PlaytestPathKey, savePath);
        SessionState.SetBool(ActiveKey, true);
        EditorSceneManager.playModeStartScene = scene;
        EditorApplication.EnterPlaymode();
    }
}
