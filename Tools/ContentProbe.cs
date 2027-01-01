using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using TINS.Campaign;
if (EditorApplication.isPlayingOrWillChangePlaymode) return "Run in Edit Mode";
var catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
var first = catalog.GetPlanet("velaria");
var ice = catalog.GetPlanet("nivora");
var map = ice.route;
if (first.SectorCount != 4 || ice.SectorCount != 10 || map.bossIndex != 8 ||
    !map.Open(0, 0) || map.Open(0, 1) || !map.Open(1, 2) || !map.Open(8, 8) || !map.Open(16, 8) ||
    map.Open(1, 8) || !map.Open(1, 9) || !map.points[2].rescueCat || !map.points[4].alternateTrail)
    throw new Exception("Route changed");
if (ice.enemySettings.VariantAt(3,false) != Foe.Sentry || ice.enemySettings.VariantAt(6,false) != Foe.Bomber ||
    first.enemySettings.VariantAt(3,true) != Foe.Common || ice.enemySettings.VariantAt(1,false) != Foe.Common)
    throw new Exception("Variant cadence changed");
var prefab = first.enemySettings.enemies[0].prefab;
var original = prefab.GetComponent<EnemyHealth>().enemyData;
var folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets","TinsProbe" + Guid.NewGuid().ToString("N")));
if (!folder.StartsWith("Assets/TinsProbe")) throw new Exception("Temporary folder");
try
{
    var variant = CampaignEnemyVariant.Create(prefab,folder+"/Probe.prefab");
    var data = variant.GetComponent<EnemyHealth>().enemyData;
    if (!data || data == original || original != prefab.GetComponent<EnemyHealth>().enemyData ||
        PrefabUtility.GetPrefabAssetType(variant) != PrefabAssetType.Variant ||
        !variant.TryGetComponent<PoolCreator>(out _)) throw new Exception("Variant failed");
    var drivers = variant.GetComponents<MonoBehaviour>().Where(c => c is EnemyAI || c is MoveTowardsPlayer).ToArray();
    if (drivers.Length == 0 || drivers.Any(c=>new SerializedObject(c).FindProperty("enemyData").objectReferenceValue != data))
        throw new Exception("EnemyData mismatch");
}
finally { AssetDatabase.DeleteAsset(folder); }
return new { source = prefab.name, skills = catalog.skills.Length, nodes = map.points.Length, issues = CampaignAuthoringValidation.CollectIssues() };
