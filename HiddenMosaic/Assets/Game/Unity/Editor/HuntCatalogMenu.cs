using System.IO;
using Game.Unity.Circuit;
using UnityEditor;
using UnityEngine;

namespace Game.Unity.Editor
{
    public static class HuntCatalogMenu
    {
        public const string AssetPath = "Assets/Game/Unity/Data/HuntCatalog.asset";
        public const string CircuitLevelsPath = "Assets/Game/Unity/Data/CircuitLevels.asset";
        public const string DriftLevelsPath = "Assets/Game/Unity/Data/DriftLevels.asset";

        [MenuItem("Nixin Studio/Hidden Mosaic/Import Catalog JSON into Asset")]
        public static void ImportCatalogJsonIntoAsset()
        {
            var asset = EnsureAsset();
            var jsonPath = Path.Combine(HuntCatalogLoader.SilhouetteDirectoryEditor, "catalog.json");
            if (!File.Exists(jsonPath))
            {
                EditorUtility.DisplayDialog(
                    "Hunt Catalog",
                    "No catalog.json under Assets/Game/Resources/HiddenMosaic/SilhouetteJson.",
                    "OK");
                return;
            }

            var json = File.ReadAllText(jsonPath);
            asset.ReplaceEntries(HuntCatalogLoader.EntriesFromJson(json));
            var hogs = HuntCatalogLoader.ImageHogsFromJson(json);
            var hogEntries = new HuntImageHogEntry[hogs.Count];
            for (var i = 0; i < hogs.Count; i++)
                hogEntries[i] = HuntImageHogEntry.FromDef(hogs[i]);
            asset.ReplaceImageHogs(hogEntries);
            var data = JsonUtility.FromJson<HuntCatalogLoader.CatalogJson>(json);
            var rows = data?.chapters ?? new HuntCatalogLoader.ChapterJson[0];
            var chapters = new HuntChapterEntry[rows.Length];
            for (var i = 0; i < rows.Length; i++)
                chapters[i] = HuntChapterEntry.FromJson(rows[i]);
            asset.ReplaceChapters(chapters);
            asset.SetModeLevels(
                asset.CircuitLevels != null ? asset.CircuitLevels : AssetDatabase.LoadAssetAtPath<CircuitLevelSet>(CircuitLevelsPath),
                asset.DriftLevels != null ? asset.DriftLevels : AssetDatabase.LoadAssetAtPath<DriftLevelSet>(DriftLevelsPath));
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Selection.activeObject = asset;
            Debug.Log("Imported hunt catalog from " + jsonPath);
        }

        public static HuntCatalogAsset EnsureAsset()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Game/Unity/Data"))
                AssetDatabase.CreateFolder("Assets/Game/Unity", "Data");

            var asset = AssetDatabase.LoadAssetAtPath<HuntCatalogAsset>(AssetPath);
            var created = asset == null;
            if (created)
            {
                asset = ScriptableObject.CreateInstance<HuntCatalogAsset>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }

            if (asset.Count == 0)
            {
                var jsonPath = Path.Combine(HuntCatalogLoader.SilhouetteDirectoryEditor, "catalog.json");
                if (File.Exists(jsonPath))
                    asset.ReplaceEntries(HuntCatalogLoader.EntriesFromJson(File.ReadAllText(jsonPath)));
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssets();
            }

            return asset;
        }
    }
}
