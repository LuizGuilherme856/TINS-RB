using UnityEditor;
using UnityEditor.Build;
using UnityEngine.AddressableAssets.Initialization;

// Addressables expands [BuildTarget] and [Addressables.BuildPath] via cached properties.
// Refresh stale expansions before AddressablesPlayerBuildProcessor (order 1) packs the locales.
internal sealed class CampaignBuildPaths : BuildPlayerProcessor
{
    public override int callbackOrder => 0;

    public override void PrepareForBuild(BuildPlayerContext context)
    {
        const string platform = "UnityEditor.EditorUserBuildSettings.activeBuildTarget";
        const string folder = "UnityEngine.AddressableAssets.Addressables.BuildPath";
        if (AddressablesRuntimeProperties.EvaluateProperty(platform) != EditorUserBuildSettings.activeBuildTarget.ToString() ||
            AddressablesRuntimeProperties.EvaluateProperty(folder) != UnityEngine.AddressableAssets.Addressables.BuildPath)
            AddressablesRuntimeProperties.ClearCachedPropertyValues();
    }
}
