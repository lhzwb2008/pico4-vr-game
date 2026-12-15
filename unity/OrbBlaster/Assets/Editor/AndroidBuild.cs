// PICO (Android) build entry points, batch mode:
//   Unity -batchmode -quit -projectPath <dir> -buildTarget Android -executeMethod AndroidBuild.BuildApk      (sideload test APK)
//   Unity -batchmode -quit -projectPath <dir> -buildTarget Android -executeMethod AndroidBuild.ExportGradle   (Vibe Lab submission)
// The PICO Integration SDK (com.unity.xr.picoxr) is referenced by reflection so this file compiles without it.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class AndroidBuild
{
    public const string PackageId = "com.kakaluote.abyssalglow";
    const string XrDir = "Assets/XR";

    static Type FindType(string fullName) =>
        AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName, false)).FirstOrDefault(t => t != null);

    public static void Configure()
    {
        BuildScripts.PrepareProject();
        PlayerSettings.companyName = "KakaLuote";
        PlayerSettings.productName = "深海萤光 Abyssal Glow";
        PlayerSettings.bundleVersion = "2.1.1";
        PlayerSettings.Android.bundleVersionCode = 22;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)35;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.Android.useCustomKeystore = false;
        PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity; // required by the PICO SDK
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
        QualitySettings.antiAliasing = 4;
        QualitySettings.vSyncCount = 0;
        QualitySettings.shadows = ShadowQuality.Disable;
        SetInputHandlerBoth();
        ConfigureIcons();
        ConfigureXR();
        AssetDatabase.SaveAssets();
        Debug.Log("[AndroidBuild] Configure OK");
    }

    // App launcher icon. Without this the installed app shows the default Unity logo (Vibe Lab review rejected 2.1.0 for it).
    static void ConfigureIcons()
    {
        const string dir = "Assets/Icons/";
        foreach (var f in new[] { "icon_full.png", "icon_adaptive_bg.png", "icon_adaptive_fg.png" })
            AssetDatabase.ImportAsset(dir + f, ImportAssetOptions.ForceSynchronousImport);
        var full = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "icon_full.png");
        var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "icon_adaptive_bg.png");
        var fg = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "icon_adaptive_fg.png");
        if (full == null || bg == null || fg == null) throw new Exception("App icon textures missing under " + dir);
        var target = NamedBuildTarget.Android;
        foreach (var kind in PlayerSettings.GetSupportedIconKindsForPlatform(BuildTargetGroup.Android))
        {
            string name = kind.ToString();
            if (name.Contains("Monochrome")) continue;
            var icons = PlayerSettings.GetPlatformIcons(target, kind);
            foreach (var icon in icons)
            {
                if (name.Contains("Adaptive") && icon.maxLayerCount >= 2) { icon.SetTexture(bg, 0); icon.SetTexture(fg, 1); }
                else for (int l = 0; l < Mathf.Max(1, icon.maxLayerCount); l++) icon.SetTexture(full, l);
            }
            PlayerSettings.SetPlatformIcons(target, kind, icons);
            var back = PlayerSettings.GetPlatformIcons(target, kind);
            Debug.Log("[AndroidBuild] Icons set: " + name + " x" + icons.Length + " layers=" + back[0].layerCount + " max=" + back[0].maxLayerCount + " tex0=" + (back[0].GetTexture(0) != null) + " size=" + back[0].width);
        }
    }

    public static void IconProbe() { Configure(); }

    // Legacy Input (mouse/touch in browser builds) and the Input System (used by the PICO SDK) both active.
    static void SetInputHandlerBoth()
    {
        var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
        if (ps == null) return;
        var so = new SerializedObject(ps);
        var p = so.FindProperty("activeInputHandler");
        if (p != null && p.intValue != 2) { p.intValue = 2; so.ApplyModifiedProperties(); }
    }

    static void ConfigureXR()
    {
        Directory.CreateDirectory(XrDir);
        var perTargetType = FindType("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget");
        var storeType = FindType("UnityEditor.XR.Management.Metadata.XRPackageMetadataStore");
        var settingsType = FindType("Unity.XR.PXR.PXR_Settings");
        if (perTargetType == null || storeType == null || settingsType == null)
            throw new Exception("XR Management or PICO SDK missing: " + perTargetType + " " + storeType + " " + settingsType);

        const string key = "com.unity.xr.management.loader_settings";
        EditorBuildSettings.TryGetConfigObject(key, out UnityEngine.Object perTarget);
        if (perTarget == null)
        {
            perTarget = ScriptableObject.CreateInstance(perTargetType);
            AssetDatabase.CreateAsset(perTarget, XrDir + "/XRGeneralSettingsPerBuildTarget.asset");
            EditorBuildSettings.AddConfigObject(key, perTarget, true);
        }
        var g = BuildTargetGroup.Android;
        if (!(bool)perTargetType.GetMethod("HasSettingsForBuildTarget").Invoke(perTarget, new object[] { g }))
            perTargetType.GetMethod("CreateDefaultSettingsForBuildTarget").Invoke(perTarget, new object[] { g });
        if (!(bool)perTargetType.GetMethod("HasManagerSettingsForBuildTarget").Invoke(perTarget, new object[] { g }))
            perTargetType.GetMethod("CreateDefaultManagerSettingsForBuildTarget").Invoke(perTarget, new object[] { g });
        var general = perTargetType.GetMethod("SettingsForBuildTarget").Invoke(perTarget, new object[] { g });
        general.GetType().GetProperty("InitManagerOnStart").SetValue(general, true);
        var manager = general.GetType().GetProperty("Manager").GetValue(general);
        var assign = storeType.GetMethods().First(m => m.Name == "AssignLoader" && m.GetParameters().Length == 3);
        bool ok = (bool)assign.Invoke(null, new object[] { manager, "Unity.XR.PXR.PXR_Loader", g });
        Debug.Log("[AndroidBuild] Assign PXR_Loader: " + ok);

        const string pxrKey = "Unity.XR.PXR.Settings";
        EditorBuildSettings.TryGetConfigObject(pxrKey, out UnityEngine.Object pxr);
        if (pxr == null)
        {
            pxr = ScriptableObject.CreateInstance(settingsType);
            AssetDatabase.CreateAsset(pxr, XrDir + "/PXR_Settings.asset");
            EditorBuildSettings.AddConfigObject(pxrKey, pxr, true);
        }
        var so = new SerializedObject(pxr);
        so.FindProperty("stereoRenderingModeAndroid").intValue = 1; // Multiview
        so.FindProperty("systemDisplayFrequency").intValue = 2;     // 90 Hz
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pxr);
        EditorUtility.SetDirty(perTarget);
    }

    static void Fail(string msg) { Debug.LogError(msg); EditorApplication.Exit(1); }

    /// <summary>Sideload-ready APK for testing on a PICO 4 (debug-signed).</summary>
    public static void BuildApk()
    {
        Configure();
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
        EditorUserBuildSettings.buildAppBundle = false;
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "Builds/Android/AbyssalGlow.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None,
        });
        Debug.Log($"[AndroidBuild] APK result={r.summary.result} size={r.summary.totalSize}");
        if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) Fail("APK build failed");
    }

    /// <summary>Android Gradle project for the Vibe Lab cloud packager (see docs: pico-vibelab-requirements).</summary>
    public static void ExportGradle()
    {
        Configure();
        string outDir = Environment.GetEnvironmentVariable("OB_EXPORT_DIR") ?? "/root/unity-work/export/AbyssalGlow-android";
        if (Directory.Exists(outDir) && Directory.EnumerateFileSystemEntries(outDir).Any()) { Fail("export dir not empty: " + outDir); return; }
        EditorUserBuildSettings.exportAsGoogleAndroidProject = true;
        EditorUserBuildSettings.buildAppBundle = false;
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = outDir,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        });
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
        Debug.Log($"[AndroidBuild] Export result={r.summary.result}");
        if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) Fail("Gradle export failed");
    }
}
