using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildMacOSDesktop
{
    [MenuItem("SheruBhai/Build macOS Desktop App")]
    public static void BuildFromMenu()
    {
        BuildInternal(exitOnFail: false, openAfterBuild: true);
    }

    public static void Build()
    {
        BuildInternal(exitOnFail: true, openAfterBuild: false);
    }

    private static void BuildInternal(bool exitOnFail, bool openAfterBuild)
    {
        // Launch directly into Garage Showroom (index 0) -> Open-World City (index 1)
        var orderedCandidates = new[]
        {
            "Assets/01.Gangster Env/Character&Garage/Garage.Gangster.unity",
            "Assets/01.Gangster Env/01.Source File/Updated New Env Delta Gangster.unity"
        };

        var scenes = new List<string>();
        foreach (var s in orderedCandidates)
        {
            if (File.Exists(s)) scenes.Add(s);
        }

        if (scenes.Count == 0)
        {
            Debug.LogError("[BuildMacOSDesktop] No scenes found to build!");
            EditorApplication.Exit(1);
            return;
        }

        // Update EditorBuildSettings too so Play Mode in the Editor matches the desktop build
        var buildScenes = new EditorBuildSettingsScene[scenes.Count];
        for (int i = 0; i < scenes.Count; i++)
        {
            buildScenes[i] = new EditorBuildSettingsScene(scenes[i], true);
        }
        EditorBuildSettings.scenes = buildScenes;

        // Ensure 3D Vinyl App Icon & branding are wired before building
        ApplyAppIcon.Apply(log: true);
        PlayerSettings.companyName = "Sheru Studios";
        PlayerSettings.productName = "Sheru Bhai Game Real Life Sim";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Standalone, "sheru.sims");

        // Configure comfortable macOS desktop windowed defaults
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultIsNativeResolution = false;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);

        string buildDir = "/Users/macbookpro/Documents/shiru1/Builds";
        Directory.CreateDirectory(buildDir);
        string outputPath = Path.Combine(buildDir, "IAmSheruBhai.app");

        var options = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(),
            locationPathName = outputPath,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None
        };

        Debug.Log($"[BuildMacOSDesktop] Building {scenes.Count} scenes ({string.Join(", ", scenes)}) to {outputPath}...");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        Debug.Log($"[BuildMacOSDesktop] Result: {summary.result} | Size: {summary.totalSize / (1024f * 1024f):F1} MB | Time: {summary.totalTime.TotalSeconds:F1}s | Errors: {summary.totalErrors}");
        if (summary.result != BuildResult.Succeeded)
        {
            if (exitOnFail) EditorApplication.Exit(1);
            return;
        }

        if (openAfterBuild)
        {
            System.Diagnostics.Process.Start("open", $"\"{outputPath}\"");
        }
    }
}
