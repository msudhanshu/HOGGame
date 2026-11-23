using Game.Unity.Circuit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Unity.Editor
{
    /// <summary>Generates the circuit repair lab scene and its level set (6 default boards on a difficulty curve).</summary>
    public static class CircuitSceneBuilder
    {
        public const string LevelSetPath = "Assets/Game/Unity/Data/CircuitLevels.asset";

        [MenuItem("Nixin Studio/Hidden Mosaic/Circuit/Rebuild Circuit Scene (lab)")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.09f, 0.08f);
            camera.orthographic = true;
            camera.orthographicSize = 3f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 40f;
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);
            cameraGo.AddComponent<AudioListener>();

            var eventGo = new GameObject("EventSystem");
            HuntUiInputEditor.WireEventSystem(eventGo);

            var hostGo = new GameObject("CircuitHost");
            var host = hostGo.AddComponent<CircuitHost>();
            var glass = hostGo.AddComponent<MosaicGlass>();

            var so = new SerializedObject(host);
            so.FindProperty("glass").objectReferenceValue = glass;
            so.FindProperty("levelSet").objectReferenceValue = EnsureLevelSet();
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, HuntBuildScenes.CircuitScenePath);
            HuntBuildScenes.EnsureSceneInBuild(HuntBuildScenes.CircuitScenePath);
            EditorSceneManager.OpenScene(HuntBuildScenes.CircuitScenePath);
            Debug.Log("Hidden Mosaic circuit scene built at " + HuntBuildScenes.CircuitScenePath);
        }

        public static void BuildAndQuit()
        {
            Build();
            EditorApplication.Exit(0);
        }

        [MenuItem("Nixin Studio/Hidden Mosaic/Circuit/Reset Circuit Levels To Defaults")]
        public static void ResetLevels()
        {
            var set = EnsureLevelSet();
            set.ResetToDefaults();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Selection.activeObject = set;
        }

        public static void ResetLevelsAndQuit()
        {
            ResetLevels();
            EditorApplication.Exit(0);
        }

        public static CircuitLevelSet EnsureLevelSet()
        {
            var set = AssetDatabase.LoadAssetAtPath<CircuitLevelSet>(LevelSetPath);
            if (set != null)
                return set;
            set = ScriptableObject.CreateInstance<CircuitLevelSet>();
            set.ResetToDefaults();
            AssetDatabase.CreateAsset(set, LevelSetPath);
            AssetDatabase.SaveAssets();
            return set;
        }
    }
}
