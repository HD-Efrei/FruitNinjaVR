using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
internal static class VFXBenchmarkBuild
{
    private const string MenuPath = "Tools/Comparaison VFX/Generer le test Windows";
    private const string PendingKey = "FruitNinja.VFXBenchmark.BuildPending";
    private const string TargetKey = "FruitNinja.VFXBenchmark.PreviousTarget";
    private const string ScenePath = "Assets/Scenes/VFXComparison.unity";

    static VFXBenchmarkBuild() => EditorApplication.update += Resume;

    [MenuItem(MenuPath)]
    internal static void Build()
    {
        SessionState.SetInt(TargetKey, (int)EditorUserBuildSettings.activeBuildTarget);
        SessionState.SetBool(PendingKey, true);
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
        {
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                SessionState.EraseBool(PendingKey);
                throw new Exception("Impossible de selectionner Windows pour le test VFX.");
            }
            return;
        }
        Resume();
    }

    [MenuItem(MenuPath, true)]
    private static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !BuildPipeline.isBuildingPlayer;

    private static void Resume()
    {
        if (!SessionState.GetBool(PendingKey, false) || EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer) return;
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64) return;
        SessionState.EraseBool(PendingKey);
        EditorApplication.delayCall += Generate;
    }

    private static void Generate()
    {
        bool previousStats = PlayerSettings.enableFrameTimingStats;
        var previousTarget = (BuildTarget)SessionState.GetInt(TargetKey, (int)BuildTarget.StandaloneWindows64);
        bool previousVariants = PlatformAddressablesBuild.IncludeBothVariants;
        try
        {
            PlatformAddressablesBuild.IncludeBothVariants = true;
            CreateScene();
            PlayerSettings.enableFrameTimingStats = false;
            string output = Path.GetFullPath("Builds/ComparaisonVFX/FruitNinjaVFXComparison.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { "Assets/Scenes/SampleScene.unity", ScenePath },
                target = BuildTarget.StandaloneWindows64, locationPathName = output
            });
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("La generation du test VFX a echoue.");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(output), "LancerComparaison.cmd"),
                "@echo off\r\ncd /d \"%~dp0\"\r\n\"FruitNinjaVFXComparison.exe\" --vfx-benchmark\r\n");
            Debug.Log("VFX BENCHMARK BUILD SUCCESS: " + output);
        }
        finally
        {
            PlatformAddressablesBuild.IncludeBothVariants = previousVariants;
            PlatformAddressablesBuild.Configure(EditorUserBuildSettings.activeBuildTarget);
            PlayerSettings.enableFrameTimingStats = previousStats;
            AssetDatabase.SaveAssets();
            if (previousTarget != BuildTarget.StandaloneWindows64)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(previousTarget), previousTarget);
        }
    }

    internal static void CreateScene()
    {
        if (Application.isBatchMode && string.IsNullOrEmpty(EditorSceneManager.GetActiveScene().path))
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        var original = EditorSceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            var host = new GameObject("Comparaison VFX");
            var benchmark = host.AddComponent<VFXBenchmark>();
            var prefabs = new[] {
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VFX/PCVR/FruitJuiceFX_PCVR.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VFX/Quest/FruitJuiceFX_Quest.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VFX/PCVR/Explosion_PCVR.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VFX/Quest/Explosion_Quest.prefab") };
            if (prefabs.Any(p => p == null)) throw new Exception("Un des quatre prefabs VFX est absent.");
            var paths = AssetDatabase.GetDependencies(prefabs.Select(AssetDatabase.GetAssetPath).ToArray(), true)
                .Where(p => p.StartsWith("Assets/") && File.Exists(p)).OrderBy(p => p).ToArray();
            using (var hash = SHA256.Create())
            {
                foreach (string path in paths)
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    hash.TransformBlock(bytes, 0, bytes.Length, bytes, 0);
                }
                hash.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                benchmark.assetSignature = BitConverter.ToString(hash.Hash).Replace("-", "").ToLowerInvariant();
            }
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            EditorSceneManager.SetActiveScene(original);
        }
    }

}
