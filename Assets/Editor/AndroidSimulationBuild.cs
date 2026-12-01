using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

internal static class AndroidSimulationBuild
{
    private const string SessionKey = "FruitNinja.AndroidSimulationBuild";
    internal static bool IsBuilding => SessionState.GetBool(SessionKey, false);

    internal static void BuildForDistribution(string output)
    {
        output = Path.GetFullPath(output);
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var previousArchitecture = PlayerSettings.Android.targetArchitectures;
        var previousGraphics = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
        bool previousAutomaticGraphics = PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
        bool previousStats = PlayerSettings.enableFrameTimingStats;
        var quest = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android)?.GetFeature<MetaQuestFeature>();
        bool previousQuest = quest != null && quest.enabled;
        SessionState.SetBool(SessionKey, true);
        try
        {
            VFXBenchmarkBuild.CreateScene();
            PlayerSettings.enableFrameTimingStats = false;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.X86_64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            if (quest != null)
            {
                quest.enabled = false;
                EditorUtility.SetDirty(quest);
            }
            AssetDatabase.SaveAssets();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity", "Assets/Scenes/VFXComparison.unity" },
                target = BuildTarget.Android,
                locationPathName = output
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("La generation de l'APK de simulation a echoue.");
            Debug.Log($"APK de simulation genere : {output} ({report.summary.totalTime.TotalSeconds:F1} s)");
        }
        finally
        {
            PlayerSettings.enableFrameTimingStats = previousStats;
            PlayerSettings.Android.targetArchitectures = previousArchitecture;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, previousGraphics);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, previousAutomaticGraphics);
            if (quest != null)
            {
                quest.enabled = previousQuest;
                EditorUtility.SetDirty(quest);
            }
            AssetDatabase.SaveAssets();
            SessionState.EraseBool(SessionKey);
        }
    }
}
