using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEngine;

public static class DistributionBuild
{
    public static void BuildWindows()
    {
        RequireTarget(BuildTarget.StandaloneWindows64);
        VFXBenchmarkBuild.CreateScene();
        bool stats = PlayerSettings.enableFrameTimingStats;
        try
        {
            PlayerSettings.enableFrameTimingStats = false;
            Build("Builds/Distribution/Windows/FruitNinjaVR.exe", BuildTarget.StandaloneWindows64, true);
        }
        finally { PlayerSettings.enableFrameTimingStats = stats; AssetDatabase.SaveAssets(); }
    }

    public static void BuildAndroidSimulation()
    {
        RequireTarget(BuildTarget.Android);
        AndroidSimulationBuild.BuildForDistribution("Builds/Distribution/Android/FruitNinjaVR_Simulation.apk");
    }

    public static void BuildAndroid()
    {
        RequireTarget(BuildTarget.Android);
        var architecture = PlayerSettings.Android.targetArchitectures;
        var apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
        bool automatic = PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
        bool split = PlayerSettings.Android.buildApkPerCpuArchitecture;
        bool bundle = EditorUserBuildSettings.buildAppBundle;
        var xr = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
        bool startup = xr != null && xr.InitManagerOnStart;
        try
        {
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.buildApkPerCpuArchitecture = false;
            EditorUserBuildSettings.buildAppBundle = false;
            if (xr != null) { xr.InitManagerOnStart = true; EditorUtility.SetDirty(xr); }
            AssetDatabase.SaveAssets();
            Build("Builds/Distribution/Android/FruitNinjaVR_Quest.apk", BuildTarget.Android);
            AndroidSimulationBuild.BuildForDistribution("Builds/Distribution/Android/FruitNinjaVR_Simulation.apk");
        }
        finally
        {
            PlayerSettings.Android.targetArchitectures = architecture;
            PlayerSettings.Android.buildApkPerCpuArchitecture = split;
            EditorUserBuildSettings.buildAppBundle = bundle;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, apis);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, automatic);
            if (xr != null) { xr.InitManagerOnStart = startup; EditorUtility.SetDirty(xr); }
            AssetDatabase.SaveAssets();
        }
    }

    [MenuItem("Tools/Livrables/Generer Windows")]
    private static void WindowsMenu() => BuildWindows();
    [MenuItem("Tools/Livrables/Generer Windows", true)]
    private static bool CanWindows() => EditorUserBuildSettings.activeBuildTarget == BuildTarget.StandaloneWindows64 && !BuildPipeline.isBuildingPlayer;
    [MenuItem("Tools/Livrables/Generer Android casque et simulation")]
    private static void AndroidMenu() => BuildAndroid();
    [MenuItem("Tools/Livrables/Generer Android casque et simulation", true)]
    private static bool CanAndroid() => EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android && !BuildPipeline.isBuildingPlayer;

    private static void RequireTarget(BuildTarget target)
    {
        if (EditorUserBuildSettings.activeBuildTarget != target)
            throw new InvalidOperationException("Selectionnez d'abord la plateforme " + target + " dans File > Build Profiles.");
    }

    private static void Build(string path, BuildTarget target, bool comparison = false)
    {
        string output = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = comparison ? new[] { "Assets/Scenes/SampleScene.unity", "Assets/Scenes/VFXComparison.unity" } : new[] { "Assets/Scenes/SampleScene.unity" },
            target = target, locationPathName = output
        });
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Build " + target + " : " + report.summary.result);
        Debug.Log("DISTRIBUTION BUILD SUCCESS " + target + " : " + output);
    }
}
