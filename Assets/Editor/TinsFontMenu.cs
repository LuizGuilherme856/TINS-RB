using TINS.Campaign;
using UnityEditor;
using UnityEngine;

internal static class TinsFontMenu
{
    private const string Path = "Tools/TINS/Tipografia/";
    private const string A = Path + "A - 3 px";
    private const string B = Path + "B - 2 px";
    private const string Original = Path + "Original";

    [MenuItem(A, false, 1)] private static void SelectA() => Apply(TinsFontVariant.A);
    [MenuItem(B, false, 2)] private static void SelectB() => Apply(TinsFontVariant.B);
    [MenuItem(Original, false, 14)] private static void Restore() => Apply(TinsFontVariant.Original);
    [MenuItem(A, true)] private static bool CheckA() => Check(A, TinsFontVariant.A);
    [MenuItem(B, true)] private static bool CheckB() => Check(B, TinsFontVariant.B);
    [MenuItem(Original, true)] private static bool CheckOriginal() => Check(Original, TinsFontVariant.Original);

    private static bool Check(string path, TinsFontVariant variant)
    {
        var settings = TinsFontSettings.Current;
        Menu.SetChecked(path, settings && settings.variant == variant);
        return settings && !EditorApplication.isCompiling;
    }

    private static void Apply(TinsFontVariant variant)
    {
        var settings = TinsFontSettings.Current;
        if (!settings || settings.variant == variant) return;
        Undo.RecordObject(settings, "Tipografia TINS");
        settings.Select(variant);
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssetIfDirty(settings);
        EditorApplication.QueuePlayerLoopUpdate();
    }
}
