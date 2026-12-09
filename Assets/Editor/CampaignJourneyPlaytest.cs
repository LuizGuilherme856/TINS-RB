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
    private static bool CanStart() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

    [MenuItem(Menu)]
    private static void Start()
    {
        var title = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Campaign/CampaignTitle.unity");
        if (title == null) throw new InvalidOperationException("Cena inicial da campanha não encontrada.");
        SessionState.SetString(PreviousSceneKey, EditorSceneManager.playModeStartScene != null ? AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) : "");
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "JourneyPlaytests"));
        SessionState.SetString(CampaignProfile.PlaytestPathKey, Path.Combine(folder, Guid.NewGuid().ToString("N") + ".json"));
        SessionState.SetBool(ActiveKey, true);
        EditorSceneManager.playModeStartScene = title;
        EditorApplication.EnterPlaymode();
    }
}
