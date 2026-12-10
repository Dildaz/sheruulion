using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CleanRemovedScripts
{
    private static readonly string[] BuildScenePaths =
    {
        "Assets/01.Gangster Env/Character&Garage/Garage.Gangster.unity",
        "Assets/01.Gangster Env/01.Source File/Updated New Env Delta Gangster.unity"
    };

    [MenuItem("SheruBhai/Clean Removed IAP & Ad Components from Scenes", priority = 48)]
    public static void CleanFromMenu()
    {
        CleanAllBuildScenes(saveScenes: true, log: true);
    }

    public static int CleanAllBuildScenes(bool saveScenes, bool log)
    {
        int totalRemoved = 0;
        string prevScene = SceneManager.GetActiveScene().path;

        foreach (string path in BuildScenePaths)
        {
            if (!File.Exists(path)) continue;
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            int removedInScene = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    removedInScene += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                }
            }
            if (removedInScene > 0 && saveScenes)
            {
                EditorSceneManager.SaveScene(scene);
            }
            totalRemoved += removedInScene;
            if (log) Debug.Log($"[CleanRemovedScripts] Removed {removedInScene} orphaned IAP/Ad components from {path}.");
        }

        if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
        {
            EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }
        return totalRemoved;
    }
}
