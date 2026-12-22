using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Android;
using UnityEditor.XR.Management;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;

[InitializeOnLoad]
internal sealed class WindowsVRBuildSettings : IPreprocessBuildWithReport, IPostprocessBuildWithReport, IPostGenerateGradleAndroidProject
{
    private const string RestoreKey = "FruitNinja.WindowsVR.RestoreAutomaticStartup";
    private const string ValueKey = "FruitNinja.WindowsVR.AutomaticStartup";
    private const string TargetKey = "FruitNinja.VR.BuildTarget";
    public int callbackOrder => -1000;

    static WindowsVRBuildSettings()
    {
        EditorApplication.update += RestoreAfterFailedBuild;
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneWindows64 &&
            !(report.summary.platform == BuildTarget.Android && AndroidSimulationBuild.IsBuilding)) return;
        SessionState.SetInt(TargetKey, (int)BuildPipeline.GetBuildTargetGroup(report.summary.platform));
        var settings = Settings;
        if (settings == null) throw new BuildFailedException("La configuration XR du build est manquante.");
        SessionState.SetBool(ValueKey, settings.InitManagerOnStart);
        SessionState.SetBool(RestoreKey, true);
        settings.InitManagerOnStart = false;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssetIfDirty(settings);
    }

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform == BuildTarget.StandaloneWindows64)
        {
            string bootConfig = Path.Combine(Path.GetDirectoryName(report.summary.outputPath),
                Path.GetFileNameWithoutExtension(report.summary.outputPath) + "_Data", "boot.config");
            StripNativePreinit(bootConfig);
            if (!PlayerSettings.graphicsJobs &&
                PlayerSettings.GetGraphicsAPIs(report.summary.platform).FirstOrDefault() == GraphicsDeviceType.Direct3D11)
            {
                File.WriteAllLines(bootConfig, File.ReadAllLines(bootConfig)
                    .Where(line => !line.StartsWith("gfx-threading-mode=") && !line.StartsWith("gfx-enable-gfx-jobs="))
                    .Append("gfx-threading-mode=2"));
            }
        }
        Restore();
    }

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        if (AndroidSimulationBuild.IsBuilding)
            StripNativePreinit(Path.Combine(path, "src", "main", "assets", "bin", "Data", "boot.config"));
    }

    private static void StripNativePreinit(string path)
    {
        if (!File.Exists(path)) throw new BuildFailedException("boot.config absent : " + path);
        File.WriteAllLines(path, File.ReadAllLines(path).Where(line => !line.StartsWith("xrsdk-pre-init-library=")));
    }

    private static XRGeneralSettings Settings =>
        XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(
            (BuildTargetGroup)SessionState.GetInt(TargetKey, (int)BuildTargetGroup.Standalone));

    private static void RestoreAfterFailedBuild()
    {
        if (!BuildPipeline.isBuildingPlayer) Restore();
    }

    private static void Restore()
    {
        if (!SessionState.GetBool(RestoreKey, false)) return;
        var settings = Settings;
        if (settings == null) return;
        settings.InitManagerOnStart = SessionState.GetBool(ValueKey, true);
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssetIfDirty(settings);
        SessionState.EraseBool(RestoreKey);
    }
}
