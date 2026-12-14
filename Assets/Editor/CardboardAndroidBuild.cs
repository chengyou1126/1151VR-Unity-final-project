using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;

public static class CardboardAndroidBuild
{
    const string Loader = "Google.XR.Cardboard.XRLoader";
    const string SettingsPath = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";

    [MenuItem("Tools/D-Day/Build Cardboard APK")]
    public static void BuildFromMenu()
    {
        var path = EditorUtility.SaveFilePanel("Build Cardboard APK", "", "D-Day-Cardboard", "apk");
        if (path.Length != 0) Build(path);
    }

    public static void BuildFromCommandLine()
    {
        var args = Environment.GetCommandLineArgs();
        int pathIndex = Array.IndexOf(args, "-cardboardApk") + 1;
        if (pathIndex == 0 || pathIndex == args.Length)
            throw new ArgumentException("Pass the APK output path with -cardboardApk.");

        Build(args[pathIndex]);
    }

    static void Build(string path)
    {
        ConfigureAndroid();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        EditorUserBuildSettings.buildAppBundle = false;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            target = BuildTarget.Android,
            locationPathName = path,
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray()
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Cardboard APK build finished with " + report.summary.result);

        Debug.Log("Cardboard APK built: " + path);
    }

    static void ConfigureAndroid()
    {
        const BuildTargetGroup group = BuildTargetGroup.Android;
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey,
            out XRGeneralSettingsPerBuildTarget settings))
        {
            if (!AssetDatabase.IsValidFolder("Assets/XR")) AssetDatabase.CreateFolder("Assets", "XR");
            settings = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, settings, true);
        }

        if (!settings.HasManagerSettingsForBuildTarget(group)) settings.CreateDefaultManagerSettingsForBuildTarget(group);
        var general = settings.SettingsForBuildTarget(group);
        general.InitManagerOnStart = true;
        var manager = general.Manager;
        if (!manager.activeLoaders.Any(loader => loader is Google.XR.Cardboard.XRLoader) &&
            !XRPackageMetadataStore.AssignLoader(manager, Loader, group))
            throw new BuildFailedException("Could not assign the Google Cardboard Android XR loader.");

        EditorUtility.SetDirty(general);
        EditorUtility.SetDirty(settings);
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel35;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.forceInternetPermission = true;
        PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
        PlayerSettings.Android.optimizedFramePacing = false;

        var playerSettings = Resources.FindObjectsOfTypeAll<PlayerSettings>().FirstOrDefault();
        if (playerSettings == null)
            throw new BuildFailedException("Unity Player Settings could not be loaded.");

        using var serializedSettings = new SerializedObject(playerSettings);
        serializedSettings.FindProperty("activeInputHandler").intValue = 1; // Input System Package (New)
        serializedSettings.FindProperty("useCustomMainGradleTemplate").boolValue = true;
        serializedSettings.FindProperty("useCustomGradlePropertiesTemplate").boolValue = true;
        serializedSettings.ApplyModifiedPropertiesWithoutUndo();
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.vr1151.dday");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
        AssetDatabase.SaveAssets();
    }
}
