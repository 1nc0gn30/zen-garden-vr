using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;

public class QuestAppShaderStripper : IPreprocessShaders
{
    public int callbackOrder { get { return 0; } }
    public void OnProcessShader(UnityEngine.Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
    {
        if (shader == null) return;
        string n = shader.name;
        if (n == "Universal Render Pipeline/Lit"
            || n == "Universal Render Pipeline/Simple Lit"
            || n == "Universal Render Pipeline/Complex Lit"
            || n == "Universal Render Pipeline/Baked Lit"
            || n == "Universal Render Pipeline/Unlit"
            || n.StartsWith("Universal Render Pipeline/Particles/")
            || n.StartsWith("Universal Render Pipeline/2D/")
            || n.StartsWith("Universal Render Pipeline/Terrain/")
            || n.StartsWith("Universal Render Pipeline/Nature/")
            || n.StartsWith("Simulation/"))
            data.Clear();
    }
}

public static class QuestSuiteBuild
{
    const string ProductName = "Zen Garden - Kyoto Pavilion";
    const string PackageId   = "tech.nealfrazier.zengarden";
    const string ApkName     = "ZenGardenVR.apk";

    static void ConfigureXr()
    {
        try
        {
            UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget s;
            EditorBuildSettings.TryGetConfigObject(UnityEngine.XR.Management.XRGeneralSettings.settingsKey, out s);
            if (s == null)
            {
                s = UnityEngine.ScriptableObject.CreateInstance<UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget>();
                Directory.CreateDirectory("Assets/XR");
                AssetDatabase.CreateAsset(s, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(UnityEngine.XR.Management.XRGeneralSettings.settingsKey, s, true);
            }
            if (!s.HasSettingsForBuildTarget(BuildTargetGroup.Android)) s.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
            if (!s.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android)) s.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            var gen = s.SettingsForBuildTarget(BuildTargetGroup.Android);
            if (gen != null)
            {
                UnityEditor.XR.Management.Metadata.XRPackageMetadataStore.AssignLoader(gen.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", BuildTargetGroup.Android);
                gen.InitManagerOnStart = true;
                EditorUtility.SetDirty(gen);
            }
            var xr = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (xr != null)
            {
                xr.renderMode = UnityEngine.XR.OpenXR.OpenXRSettings.RenderMode.SinglePassInstanced;
                Enable<UnityEngine.XR.OpenXR.Features.FoveatedRenderingFeature>(xr);
                Enable<UnityEngine.XR.OpenXR.Features.MetaQuestSupport.MetaQuestFeature>(xr);
                Enable<UnityEngine.XR.OpenXR.Features.Interactions.MetaQuestTouchPlusControllerProfile>(xr);
                Enable<UnityEngine.XR.OpenXR.Features.Interactions.OculusTouchControllerProfile>(xr);
                Enable<UnityEngine.XR.OpenXR.Features.Interactions.MetaQuestTouchProControllerProfile>(xr);
                EditorUtility.SetDirty(xr);
            }
            AssetDatabase.SaveAssets();
        }
        catch (Exception e) { UnityEngine.Debug.LogError("[QuestSuiteBuild] XR err: " + e); }
    }

    static void Enable<T>(UnityEngine.XR.OpenXR.OpenXRSettings xr) where T : UnityEngine.XR.OpenXR.Features.OpenXRFeature
    {
        var f = xr.GetFeature<T>(); if (f != null) f.enabled = true;
    }

    static void ConfigureAssets()
    {
        // 1. Configure PBR Textures & Skyboxes
        string[] texPaths = Directory.Exists("Assets/Resources/Textures")
            ? Directory.GetFiles("Assets/Resources/Textures", "*.*", SearchOption.TopDirectoryOnly)
            : Array.Empty<string>();
        foreach (var p in texPaths)
        {
            if (p.EndsWith(".meta")) continue;
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp == null) continue;
            bool isLinear = p.Contains("_normal") || p.Contains("_orm") || p.Contains("_nor");
            bool isSky = p.Contains("skybox") || p.Contains("sky_milkyway");
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = !isLinear;
            imp.wrapMode = UnityEngine.TextureWrapMode.Repeat;
            imp.mipmapEnabled = !isSky;
            imp.maxTextureSize = isSky ? 2048 : 1024;
            imp.textureCompression = p.Contains("_normal") ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }

        // 2. Configure CC0 3D OBJ Meshes & Model Atlases in Assets/Resources/Models
        if (Directory.Exists("Assets/Resources/Models"))
        {
            foreach (var p in Directory.GetFiles("Assets/Resources/Models", "*.obj", SearchOption.TopDirectoryOnly))
            {
                var imp = AssetImporter.GetAtPath(p) as ModelImporter;
                if (imp == null) continue;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.importNormals = ModelImporterNormals.Import;
                imp.meshCompression = ModelImporterMeshCompression.Medium;
                imp.optimizeMeshPolygons = true;
                imp.optimizeMeshVertices = true;
                imp.importCameras = false;
                imp.importLights = false;
                imp.importAnimation = false;
                imp.SaveAndReimport();
            }
            foreach (var p in Directory.GetFiles("Assets/Resources/Models", "*.jpg", SearchOption.TopDirectoryOnly))
            {
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) continue;
                bool isLinear = p.Contains("_orm") || p.Contains("_nor");
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = !isLinear;
                imp.wrapMode = UnityEngine.TextureWrapMode.Clamp;
                imp.mipmapEnabled = true;
                imp.maxTextureSize = 512;
                imp.textureCompression = p.Contains("_nor") ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
        }

        // 3. Configure Audio Clips (Music + 3D Spatial SFX)
        string[] wavPaths = Directory.Exists("Assets/Resources/Audio")
            ? Directory.GetFiles("Assets/Resources/Audio", "*.wav", SearchOption.TopDirectoryOnly)
            : Array.Empty<string>();
        foreach (var p in wavPaths)
        {
            var imp = AssetImporter.GetAtPath(p) as AudioImporter;
            if (imp == null) continue;
            var ss = imp.defaultSampleSettings;
            ss.compressionFormat = UnityEngine.AudioCompressionFormat.Vorbis;
            ss.quality = 0.74f;
            ss.loadType = UnityEngine.AudioClipLoadType.DecompressOnLoad;
            imp.defaultSampleSettings = ss;
            imp.SaveAndReimport();
        }

        // 3b. Configure High-DPI Designed UI Cards in Assets/Resources/UI (Zero Mipmap Blur!)
        if (Directory.Exists("Assets/Resources/UI"))
        {
            foreach (var p in Directory.GetFiles("Assets/Resources/UI", "*.png", SearchOption.TopDirectoryOnly))
            {
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) continue;
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.alphaIsTransparency = true;
                imp.wrapMode = UnityEngine.TextureWrapMode.Clamp;
                imp.mipmapEnabled = false;
                imp.anisoLevel = 8;
                imp.maxTextureSize = 1024;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
        }

        // 3c. Configure Full-Length Studio OGG Soundtracks (Stereo Streaming, Zero RAM Spike!)
        string[] oggPaths = Directory.Exists("Assets/Resources/Audio")
            ? Directory.GetFiles("Assets/Resources/Audio", "*.ogg", SearchOption.TopDirectoryOnly)
            : Array.Empty<string>();
        foreach (var p in oggPaths)
        {
            var imp = AssetImporter.GetAtPath(p) as AudioImporter;
            if (imp == null) continue;
            imp.forceToMono = false;
            var ss = imp.defaultSampleSettings;
            ss.compressionFormat = UnityEngine.AudioCompressionFormat.Vorbis;
            ss.quality = 0.78f;
            ss.loadType = UnityEngine.AudioClipLoadType.Streaming;
            imp.defaultSampleSettings = ss;
            imp.SetOverrideSampleSettings("Android", ss);
            imp.SaveAndReimport();
        }
    }

    static void ConfigurePlayer()
    {
        PlayerSettings.companyName = "Neal Frazier Tech";
        PlayerSettings.productName = ProductName;
        PlayerSettings.bundleVersion = "7.0.0";
        PlayerSettings.Android.bundleVersionCode = 700;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;

        string ks = Environment.GetEnvironmentVariable("VR_KEYSTORE_PATH");
        string ksPass = Environment.GetEnvironmentVariable("VR_KEYSTORE_PASS");
        string aliasName = Environment.GetEnvironmentVariable("VR_KEYALIAS_NAME");
        string aliasPass = Environment.GetEnvironmentVariable("VR_KEYALIAS_PASS");
        if (!string.IsNullOrEmpty(ks) && File.Exists(ks) && !string.IsNullOrEmpty(ksPass))
        {
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = ks;
            PlayerSettings.Android.keystorePass = ksPass;
            PlayerSettings.Android.keyaliasName = string.IsNullOrEmpty(aliasName) ? "release" : aliasName;
            PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(aliasPass) ? ksPass : aliasPass;
        }
        var iconTex = AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>("Assets/Icons/app_icon.png");
        if (iconTex != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Any);
        PlayerSettings.colorSpace = UnityEngine.ColorSpace.Linear;
        EditorUserBuildSettings.buildAppBundle = false;
    }

    static string EnsureCleanScene()
    {
        const string sp = "Assets/Scenes/MainVR.unity";
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Single);
        var orig = new UnityEngine.GameObject("XR Origin");
        var off  = new UnityEngine.GameObject("Camera Offset"); off.transform.SetParent(orig.transform, false);
        var camGo = new UnityEngine.GameObject("Main Camera"); camGo.tag = "MainCamera"; camGo.transform.SetParent(off.transform, false);
        var cam = camGo.AddComponent<UnityEngine.Camera>();
        cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor;
        cam.nearClipPlane = 0.04f; cam.farClipPlane = 450f;
        camGo.AddComponent<UnityEngine.AudioListener>();
        Directory.CreateDirectory("Assets/Scenes");
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, sp);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(sp, true) };
        AssetDatabase.SaveAssets();
        return sp;
    }

    static void EnsureShaders()
    {
        // IMPORTANT: NEVER include "GUI/Text Shader" here (causes m_LockCount == 0 in Unity 6)
        string[] list = { "QuestSuite/StereoPBR", "QuestSuite/Skybox360", "QuestSuite/SoftGlow", "QuestSuite/Vignette", "QuestSuite/Water", "QuestSuite/HoloGlass", "QuestSuite/ShadowBlob", "QuestSuite/CrispUI", "QuestSuite/GodRay", "QuestSuite/PlanetAtmo", "Sprites/Default" };
        var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
        if (gs == null) return;
        var so = new SerializedObject(gs);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null) return;
        foreach (var sname in list)
        {
            var sh = UnityEngine.Shader.Find(sname); if (sh == null) continue;
            bool ex = false;
            for (int j = 0; j < arr.arraySize; j++) if (arr.GetArrayElementAtIndex(j).objectReferenceValue == sh) { ex = true; break; }
            if (!ex) { int idx = arr.arraySize; arr.InsertArrayElementAtIndex(idx); arr.GetArrayElementAtIndex(idx).objectReferenceValue = sh; }
        }
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
    }

    public static void BuildQuestApk()
    {
        EditorUserBuildSettings.development = false;
        EditorUserBuildSettings.allowDebugging = false;
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        ConfigurePlayer();
        ConfigureXr();
        ConfigureAssets();
        EnsureShaders();
        string sp = EnsureCleanScene();
        Directory.CreateDirectory("Build/Quest");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { sp },
            locationPathName = Path.Combine("Build/Quest", ApkName),
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None
        });
        var sum = report.summary;
        UnityEngine.Debug.Log(string.Format("[QuestSuiteBuild:{0}] result={1} size={2} errors={3} warnings={4} time={5}",
            ApkName, sum.result, sum.totalSize, sum.totalErrors, sum.totalWarnings, sum.totalTime));
        EditorApplication.Exit(sum.result == BuildResult.Succeeded ? 0 : 1);
    }
}
