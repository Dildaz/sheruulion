using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class SheruBhaiEditorTools
{
    private const string GarageScenePath = "Assets/01.Gangster Env/Character&Garage/Garage.Gangster.unity";
    private const string CityScenePath = "Assets/01.Gangster Env/01.Source File/Updated New Env Delta Gangster.unity";
    private const string SplashScenePath = "Assets/01 GangsterEnv/Splash.unity";
    private const string AutoStartPrefKey = "SheruBhai.AutoStartPlayInGarage";

    static SheruBhaiEditorTools()
    {
        EditorApplication.delayCall += ApplyPlayModeStartScene;
    }

    private static bool AutoStartInGarage
    {
        get => EditorPrefs.GetBool(AutoStartPrefKey, true);
        set => EditorPrefs.SetBool(AutoStartPrefKey, value);
    }

    private static void ApplyPlayModeStartScene()
    {
        if (AutoStartInGarage && File.Exists(GarageScenePath))
        {
            var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(GarageScenePath);
            if (sceneAsset != null)
            {
                EditorSceneManager.playModeStartScene = sceneAsset;
            }
        }
        else
        {
            EditorSceneManager.playModeStartScene = null;
        }
    }

    [MenuItem("SheruBhai/Play Game (Garage -> City)", priority = 1)]
    public static void PlayFromGarage()
    {
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
            return;
        }
        ArrangeBuildScenes();
        if (OpenSceneIfExists(GarageScenePath))
        {
            EditorApplication.isPlaying = true;
        }
    }

    [MenuItem("SheruBhai/Play Open-World City", priority = 2)]
    public static void PlayOpenWorldCity()
    {
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
            return;
        }
        ArrangeBuildScenes();
        EditorSceneManager.playModeStartScene = null;
        if (OpenSceneIfExists(CityScenePath))
        {
            EditorApplication.isPlaying = true;
        }
    }

    [MenuItem("SheruBhai/Open Garage Scene", priority = 20)]
    public static void OpenGarageScene()
    {
        OpenSceneIfExists(GarageScenePath);
    }

    [MenuItem("SheruBhai/Open Open-World City Scene", priority = 21)]
    public static void OpenCityScene()
    {
        OpenSceneIfExists(CityScenePath);
    }

    [MenuItem("SheruBhai/Arrange Build Scenes & Switch to macOS", priority = 40)]
    public static void ArrangeAndSwitchPlatform()
    {
        ArrangeBuildScenes();
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX);
        }
        Debug.Log("[SheruBhai] Scenes arranged (0: Garage, 1: Open-World City) and target set to macOS Standalone.");
    }

    [MenuItem("SheruBhai/Always Start Play Mode in Garage", priority = 60)]
    public static void ToggleAutoStartInGarage()
    {
        AutoStartInGarage = !AutoStartInGarage;
        ApplyPlayModeStartScene();
    }

    [MenuItem("SheruBhai/Always Start Play Mode in Garage", true)]
    public static bool ToggleAutoStartInGarageValidate()
    {
        Menu.SetChecked("SheruBhai/Always Start Play Mode in Garage", AutoStartInGarage);
        return true;
    }

    private static void ArrangeBuildScenes()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(GarageScenePath, true),
            new EditorBuildSettingsScene(CityScenePath, true),
            new EditorBuildSettingsScene(SplashScenePath, false)
        };
    }

    private static bool OpenSceneIfExists(string path)
    {
        if (!File.Exists(path))
        {
            Debug.LogError($"[SheruBhai] Scene not found at: {path}");
            return false;
        }
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            return true;
        }
        return false;
    }
}
