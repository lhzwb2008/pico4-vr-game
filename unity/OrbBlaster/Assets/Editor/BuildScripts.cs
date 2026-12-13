// Batch-mode entry points, called with:
//   Unity -batchmode -nographics -quit -projectPath <dir> -executeMethod BuildScripts.<Method> [-buildTarget WebGL]
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildScripts
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string ResDir = "Assets/Resources";

    // ---------- shared preparation ----------
    public static void PrepareProject()
    {
        EnsureMaterials();
        EnsureScene();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[BuildScripts] PrepareProject OK");
    }

    static Material SaveMat(string name, Shader shader, System.Action<Material> setup)
    {
        string path = $"{ResDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        setup(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Shader Sh(string n)
    {
        var s = Shader.Find(n);
        if (s == null) throw new System.Exception("Shader not found: " + n);
        return s;
    }

    static void EnsureMaterials()
    {
        Directory.CreateDirectory(ResDir);
        foreach (var old in new[] { "OB_Orb_Normal", "OB_Orb_Bomb", "OB_Orb_Murk", "OB_Orb_Gold", "OB_Orb_Jelly", "OB_Orb_Shield", "OB_Orb_Split", "OB_Floor" })
            AssetDatabase.DeleteAsset($"{ResDir}/{old}.mat");

        // enableInstancing keeps the instancing variants in the build (fish schools use DrawMeshInstanced)
        SaveMat("OB_Toon", Sh("OB/Toon"), m => { m.enableInstancing = true; });
        SaveMat("OB_ToonOutline", Sh("OB/ToonOutline"), m => { m.enableInstancing = true; });
        SaveMat("OB_Sky", Sh("OB/Sky"), m => { });
        SaveMat("OB_Seabed", Sh("OB/Seabed"), m => { });
        SaveMat("OB_Bubble", Sh("OB/Bubble"), m => { m.enableInstancing = true; });
        SaveMat("OB_Orb_Locked", Sh("OB/ToonOutline"), m => { m.SetColor("_Color", new Color(0.45f, 0.5f, 0.6f)); m.SetFloat("_Face", 4f); });
        SaveMat("OB_BossBody", Sh("OB/ToonOutline"), m =>
        {
            m.SetColor("_Color", new Color(0.22f, 0.27f, 0.52f));
            m.SetColor("_ShadeColor", new Color(0.45f, 0.5f, 0.85f));
            m.SetColor("_RimColor", new Color(0.55f, 1f, 0.95f, 0.6f));
            m.SetFloat("_OutlineWidth", 0.035f);
            m.SetColor("_OutlineColor", new Color(0.03f, 0.04f, 0.12f));
            m.SetFloat("_Mottle", 0.25f);
        });
        SaveMat("OB_Lure", Sh("OB/ToonOutline"), m =>
        {
            m.SetColor("_Color", new Color(1f, 0.85f, 0.45f));
            m.SetFloat("_Emission", 1f);
            m.SetFloat("_OutlineWidth", 0.015f);
            m.SetColor("_OutlineColor", new Color(0.2f, 0.12f, 0.05f));
        });
        SaveMat("OB_Sprite", Sh("Sprites/Default"), m => { m.color = Color.white; });
        SaveMat("OB_Particle", Sh("Legacy Shaders/Particles/Additive"), m => { m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f)); });
    }

    static void EnsureScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        camGo.AddComponent<AudioListener>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(5, 6, 15, 255);
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 100f;
        cam.fieldOfView = 70f;
        camGo.transform.position = new Vector3(0f, 1.6f, 0f);

        var lightGo = new GameObject("Key Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.5f;
        light.shadows = LightShadows.None;
        lightGo.transform.rotation = Quaternion.LookRotation(new Vector3(-2f, -4f, 1f));

        // Scene-level settings must be baked here so shader variant stripping keeps fog.
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = (Color)new Color32(136, 153, 255, 255) * 0.8f;
        RenderSettings.ambientEquatorColor = (Color)new Color32(72, 82, 140, 255) * 0.8f;
        RenderSettings.ambientGroundColor = new Color32(16, 16, 32, 255);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 8f;
        RenderSettings.fogEndDistance = 26f;
        RenderSettings.fogColor = new Color32(5, 6, 15, 255);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    static void CommonSettings()
    {
        PlayerSettings.companyName = "KakaLuote";
        PlayerSettings.productName = "Orb Blaster";
        PlayerSettings.colorSpace = ColorSpace.Linear;
    }

    static void Build(BuildTarget target, string outPath, BuildOptions opts)
    {
        PrepareProject();
        CommonSettings();
        var bo = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outPath,
            target = target,
            options = opts,
        };
        var report = BuildPipeline.BuildPlayer(bo);
        Debug.Log($"[BuildScripts] Build {target} result={report.summary.result} size={report.summary.totalSize} time={report.summary.totalTime}");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    // ---------- WebGL (phone / desktop test page) ----------
    public static void BuildWebGL()
    {
        // Gzip with the JS decompression fallback: smaller downloads, and plain static hosting still works.
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.template = "APPLICATION:Minimal";
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
        PlayerSettings.WebGL.dataCaching = false;
        PlayerSettings.WebGL.nameFilesAsHashes = false;
        EditorUserBuildSettings.development = false;
        Build(BuildTarget.WebGL, "Builds/WebGL", BuildOptions.None);
    }
}
