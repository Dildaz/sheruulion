using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
#endif

public static class BuildiOS
{
    private const string DefaultOutputPath = "builds/ios";

    [MenuItem("SheruBhai/Build iOS Xcode Project", priority = 50)]
    public static void BuildFromMenu()
    {
        BuildInternal(exitOnFail: false);
    }

    /// <summary>
    /// Entry point invoked by Codemagic CI:
    /// Unity -batchmode -nographics -quit -buildTarget iOS -executeMethod BuildiOS.Build
    /// </summary>
    public static void Build()
    {
        BuildInternal(exitOnFail: true);
    }

    private static void BuildInternal(bool exitOnFail)
    {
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
            Debug.LogError("[BuildiOS] No scenes found to build!");
            if (exitOnFail) EditorApplication.Exit(1);
            return;
        }

        // Identity & optional environment overrides from Codemagic
        string bundleId = Environment.GetEnvironmentVariable("IOS_BUNDLE_ID");
        if (string.IsNullOrWhiteSpace(bundleId)) bundleId = "sheru.sims";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, bundleId.Trim());

        string productName = Environment.GetEnvironmentVariable("IOS_PRODUCT_NAME");
        if (string.IsNullOrWhiteSpace(productName)) productName = "Sheru Bhai Game Real Life Sim";
        PlayerSettings.productName = productName.Trim();
        PlayerSettings.companyName = "Sheru Studios";

        string version = Environment.GetEnvironmentVariable("IOS_VERSION");
        if (!string.IsNullOrWhiteSpace(version))
        {
            PlayerSettings.bundleVersion = version.Trim();
        }

        string buildNumber = Environment.GetEnvironmentVariable("IOS_BUILD_NUMBER")
                             ?? Environment.GetEnvironmentVariable("PROJECT_BUILD_NUMBER")
                             ?? Environment.GetEnvironmentVariable("BUILD_NUMBER");
        if (!string.IsNullOrWhiteSpace(buildNumber))
        {
            PlayerSettings.iOS.buildNumber = buildNumber.Trim();
        }

        // Clean any orphaned missing-script components from removed IAP/Ad assemblies
        CleanRemovedScripts.CleanAllBuildScenes(saveScenes: true, log: true);

        // Ensure 3D Vinyl App Icon is wired into all iOS & App Store slots
        ApplyAppIcon.Apply(log: true);

        // Production iOS settings (ARM64 IL2CPP, iOS 15.0+ for Google Mobile Ads SDK, Landscape, Codemagic-managed signing)
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetArchitecture(BuildTargetGroup.iOS, 1); // ARM64
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.appleEnableAutomaticSigning = false;

        // Lock landscape orientation for optimal 3D driving/open-world play
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.iOS.requiresFullScreen = true;

        string outputPath = Environment.GetEnvironmentVariable("IOS_OUTPUT_PATH");
        if (string.IsNullOrWhiteSpace(outputPath)) outputPath = DefaultOutputPath;

        Directory.CreateDirectory(outputPath);

        var options = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(),
            locationPathName = outputPath,
            target = BuildTarget.iOS,
            options = BuildOptions.None
        };

        Debug.Log($"[BuildiOS] Exporting Xcode project to '{outputPath}' | BundleID: {PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.iOS)} | Version: {PlayerSettings.bundleVersion} ({PlayerSettings.iOS.buildNumber})");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        Debug.Log($"[BuildiOS] Result: {summary.result} | Size: {summary.totalSize / (1024f * 1024f):F1} MB | Time: {summary.totalTime.TotalSeconds:F1}s | Errors: {summary.totalErrors}");
        if (summary.result != BuildResult.Succeeded && exitOnFail)
        {
            EditorApplication.Exit(1);
        }
    }

#if UNITY_IOS
    private static readonly string[] AdMobSkAdNetworkIds =
    {
        "cstr6suwn9.skadnetwork", // Google / AdMob
        "4fzdc2evr5.skadnetwork",
        "4pfyvq9l8r.skadnetwork",
        "2fnua5tdw4.skadnetwork",
        "ydx93a7ass.skadnetwork",
        "p78axxw29g.skadnetwork",
        "v72qych5uu.skadnetwork",
        "ludvb6z3bs.skadnetwork",
        "cp8zw746q7.skadnetwork",
        "3sh42y64q3.skadnetwork",
        "c6k4g5qg8m.skadnetwork",
        "s39g8k73mm.skadnetwork",
        "3qy4746246.skadnetwork",
        "f38h382jlk.skadnetwork",
        "hs6bdukanm.skadnetwork",
        "v4nxqhlyqp.skadnetwork",
        "wzmmz9fp6w.skadnetwork",
        "su67r6k2v3.skadnetwork",
        "yclnxrl5pm.skadnetwork",
        "7ug5zh24hu.skadnetwork",
        "gta9lk7p23.skadnetwork",
        "vutu7akeur.skadnetwork",
        "y5ghdn5j9k.skadnetwork",
        "v9wttpbfk9.skadnetwork",
        "n38lu8286q.skadnetwork",
        "4dzt52r2t5.skadnetwork",
        "4468km3ulz.skadnetwork",
        "k674qkevps.skadnetwork",
        "kbd757ywx3.skadnetwork",
        "22mmun2rn5.skadnetwork",
        "5lm9lj6jb7.skadnetwork"
    };

    [PostProcessBuild(100)]
    public static void OnPostProcessBuild(BuildTarget target, string pathToBuiltProject)
    {
        if (target != BuildTarget.iOS) return;

        string plistPath = Path.Combine(pathToBuiltProject, "Info.plist");
        if (File.Exists(plistPath))
        {
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            // Set display name, Fullscreen iPad lock (required for landscape-only games), Export Compliance, ATT Tracking description
            plist.root.SetString("CFBundleDisplayName", PlayerSettings.productName);
            plist.root.SetBoolean("UIRequiresFullScreen", true);
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            plist.root.SetString("NSUserTrackingUsageDescription",
                "This identifier will be used to deliver more relevant ads and support free gameplay updates.");

            // Google AdMob App ID (production)
            string gadAppId = Environment.GetEnvironmentVariable("ADMOB_APP_ID");
            if (string.IsNullOrWhiteSpace(gadAppId))
            {
                gadAppId = "ca-app-pub-6687779687898901~6874260334";
            }
            plist.root.SetString("GADApplicationIdentifier", gadAppId.Trim());

            var skArray = plist.root.CreateArray("SKAdNetworkItems");
            var seen = new HashSet<string>();
            foreach (string skId in AdMobSkAdNetworkIds)
            {
                if (!seen.Add(skId)) continue;
                var dict = skArray.AddDict();
                dict.SetString("SKAdNetworkIdentifier", skId);
            }

            // Adopt UIScene lifecycle (required on iPadOS/iOS 26+ to prevent SIGTRAP at launch)
            var sceneManifest = plist.root.CreateDict("UIApplicationSceneManifest");
            sceneManifest.SetBoolean("UIApplicationSupportsMultipleScenes", false);
            var sceneConfigs = sceneManifest.CreateDict("UISceneConfigurations");
            var appRoleArray = sceneConfigs.CreateArray("UIWindowSceneSessionRoleApplication");
            var defaultScene = appRoleArray.AddDict();
            defaultScene.SetString("UISceneConfigurationName", "Default Configuration");
            defaultScene.SetString("UISceneDelegateClassName", "SheruSceneDelegate");

            plist.WriteToFile(plistPath);
        }

        // Write Apple Privacy Manifest (PrivacyInfo.xcprivacy) declaring PlayerPrefs/UserDefaults (third-party ad SDKs declare their own tracking manifests)
        string privacyManifestPath = Path.Combine(pathToBuiltProject, "PrivacyInfo.xcprivacy");
        string privacyManifestXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
            "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
            "<plist version=\"1.0\">\n" +
            "<dict>\n" +
            "  <key>NSPrivacyTracking</key>\n" +
            "  <false/>\n" +
            "  <key>NSPrivacyCollectedDataTypes</key>\n" +
            "  <array/>\n" +
            "  <key>NSPrivacyAccessedAPITypes</key>\n" +
            "  <array>\n" +
            "    <dict>\n" +
            "      <key>NSPrivacyAccessedAPIType</key>\n" +
            "      <string>NSPrivacyAccessedAPICategoryUserDefaults</string>\n" +
            "      <key>NSPrivacyAccessedAPITypeReasons</key>\n" +
            "      <array>\n" +
            "        <string>CA92.1</string>\n" +
            "      </array>\n" +
            "    </dict>\n" +
            "  </array>\n" +
            "</dict>\n" +
            "</plist>\n";
        File.WriteAllText(privacyManifestPath, privacyManifestXml);

        // Configure Xcode project: disable bitcode, enable Swift 5 for AdMob bridge, link StoreKit (SKStoreReviewController) & ATT, include PrivacyInfo.xcprivacy
        string pbxPath = PBXProject.GetPBXProjectPath(pathToBuiltProject);
        if (File.Exists(pbxPath))
        {
            var pbx = new PBXProject();
            pbx.ReadFromFile(pbxPath);
            string mainTarget = pbx.GetUnityMainTargetGuid();
            string frameworkTarget = pbx.GetUnityFrameworkTargetGuid();
            string manifestGuid = pbx.AddFile("PrivacyInfo.xcprivacy", "PrivacyInfo.xcprivacy", PBXSourceTree.Source);
            pbx.AddFileToBuild(mainTarget, manifestGuid);
            pbx.SetBuildProperty(mainTarget, "ENABLE_BITCODE", "NO");
            pbx.SetBuildProperty(frameworkTarget, "ENABLE_BITCODE", "NO");
            pbx.SetBuildProperty(mainTarget, "SWIFT_VERSION", "5.0");
            pbx.SetBuildProperty(frameworkTarget, "SWIFT_VERSION", "5.0");
            pbx.SetBuildProperty(mainTarget, "ALWAYS_EMBED_SWIFT_STANDARD_LIBRARIES", "YES");
            pbx.SetBuildProperty(frameworkTarget, "ALWAYS_EMBED_SWIFT_STANDARD_LIBRARIES", "NO");
            pbx.AddFrameworkToProject(frameworkTarget, "StoreKit.framework", false);
            pbx.AddFrameworkToProject(frameworkTarget, "AppTrackingTransparency.framework", true);
            pbx.WriteToFile(pbxPath);
        }

        // Write CocoaPods Podfile for Google-Mobile-Ads-SDK (pinned to 11.x + UMP 2.7 for Xcode 15/16 compatibility)
        string podfilePath = Path.Combine(pathToBuiltProject, "Podfile");
        string podfileContent =
            "source 'https://cdn.cocoapods.org/'\n" +
            "platform :ios, '15.0'\n\n" +
            "target 'UnityFramework' do\n" +
            "  use_frameworks!\n" +
            "  pod 'Google-Mobile-Ads-SDK', '~> 11.13'\n" +
            "  pod 'GoogleUserMessagingPlatform', '~> 2.7'\n" +
            "end\n\n" +
            "target 'Unity-iPhone' do\n" +
            "  use_frameworks!\n" +
            "  inherit! :search_paths\n" +
            "end\n\n" +
            "post_install do |installer|\n" +
            "  installer.pods_project.targets.each do |t|\n" +
            "    t.build_configurations.each do |config|\n" +
            "      config.build_settings['IPHONEOS_DEPLOYMENT_TARGET'] = '15.0'\n" +
            "      config.build_settings['ENABLE_BITCODE'] = 'NO'\n" +
            "      if t.respond_to?(:product_type) && t.product_type == 'com.apple.product-type.bundle'\n" +
            "        config.build_settings['CODE_SIGNING_ALLOWED'] = 'NO'\n" +
            "      end\n" +
            "    end\n" +
            "  end\n" +
            "end\n";
        File.WriteAllText(podfilePath, podfileContent);
        Debug.Log($"[BuildiOS] Wrote Google-Mobile-Ads-SDK Podfile to {podfilePath}");
    }
#endif
}
