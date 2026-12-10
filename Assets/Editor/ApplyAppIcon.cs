using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

[InitializeOnLoad]
public static class ApplyAppIcon
{
    public const string IconAssetPath = "Assets/Icons/AppIcon_Vinyl3D.png";
    private const string AppliedPrefKey = "SheruBhai.Vinyl3DIconApplied.v1";

    static ApplyAppIcon()
    {
        EditorApplication.delayCall += () =>
        {
            if (!EditorPrefs.GetBool(AppliedPrefKey, false) && File.Exists(IconAssetPath))
            {
                if (Apply(log: true))
                {
                    EditorPrefs.SetBool(AppliedPrefKey, true);
                }
            }
        };
    }

    [MenuItem("SheruBhai/Apply 3D Vinyl App Icon", priority = 45)]
    public static void ApplyFromMenu()
    {
        Apply(log: true);
    }

    public static bool Apply(bool log = false)
    {
        if (!File.Exists(IconAssetPath))
        {
            if (log) Debug.LogWarning($"[ApplyAppIcon] Icon file not found at {IconAssetPath}");
            return false;
        }

        // Configure TextureImporter for crisp App Store quality (opaque RGB, uncompressed, no mipmaps)
        var importer = AssetImporter.GetAtPath(IconAssetPath) as TextureImporter;
        if (importer != null)
        {
            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.alphaSource != TextureImporterAlphaSource.None) { importer.alphaSource = TextureImporterAlphaSource.None; changed = true; }
            if (importer.maxTextureSize < 1024) { importer.maxTextureSize = 1024; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconAssetPath);
        if (icon == null)
        {
            if (log) Debug.LogWarning($"[ApplyAppIcon] Could not load Texture2D at {IconAssetPath}");
            return false;
        }

        // 1. Default Project Icon (used as fallback across all platforms)
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

        // 2. Standalone (macOS / Windows / Linux) Icon slots
        SetAllSlots(NamedBuildTarget.Standalone, IconKind.Any, icon);

        // 3. iOS Icons (Application, Settings, Notification, Spotlight, App Store 1024x1024)
        SetAllSlots(NamedBuildTarget.iOS, IconKind.Application, icon);
        SetAllSlots(NamedBuildTarget.iOS, IconKind.Settings, icon);
        SetAllSlots(NamedBuildTarget.iOS, IconKind.Notification, icon);
        SetAllSlots(NamedBuildTarget.iOS, IconKind.Spotlight, icon);
        SetAllSlots(NamedBuildTarget.iOS, IconKind.Store, icon);

        AssetDatabase.SaveAssets();
        if (log) Debug.Log($"[ApplyAppIcon] Wired {IconAssetPath} (1024x1024 RGB) to Default, macOS Standalone, and all iOS/App Store icon slots.");
        return true;
    }

    private static void SetAllSlots(NamedBuildTarget target, IconKind kind, Texture2D icon)
    {
        int[] sizes = PlayerSettings.GetIconSizes(target, kind);
        if (sizes == null || sizes.Length == 0)
        {
            PlayerSettings.SetIcons(target, new[] { icon }, kind);
            return;
        }
        var icons = new Texture2D[sizes.Length];
        for (int i = 0; i < icons.Length; i++)
        {
            icons[i] = icon;
        }
        PlayerSettings.SetIcons(target, icons, kind);
    }
}
