using System;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.Build;
using UnityEngine;

public sealed class PlatformAddressablesBuild : BuildPlayerProcessor, IActiveBuildTargetChanged
{
    internal static bool IncludeBothVariants;
    public override int callbackOrder => -2000;

    public override void PrepareForBuild(BuildPlayerContext context)
    {
        Configure(context.BuildPlayerOptions.target);
        AddressableAssetSettings.CleanPlayerContent();
    }

    public void OnActiveBuildTargetChanged(BuildTarget previousTarget, BuildTarget newTarget)
    {
        EditorApplication.delayCall += () => Configure(newTarget);
    }

    [MenuItem("Tools/Addressables/Configurer les variantes")]
    public static void ConfigureActive() => Configure(EditorUserBuildSettings.activeBuildTarget);

    public static void Configure(BuildTarget target)
    {
        var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
        var pcvr = ConfigureGroup(settings, "FX_PCVR", false);
        var quest = ConfigureGroup(settings, "FX_Quest", true);
        var swordPCVR = ConfigureSwords(settings, false);
        var swordQuest = ConfigureSwords(settings, true);
        var oldDefault = settings.DefaultGroup;
        settings.DefaultGroup = target == BuildTarget.Android ? quest : pcvr;
        if (oldDefault != null && oldDefault.Name == "Default Local Group" && oldDefault.entries.Count == 0)
            settings.RemoveGroup(oldDefault);
        pcvr.IncludeInBuild = target != BuildTarget.Android || IncludeBothVariants;
        quest.IncludeInBuild = target == BuildTarget.Android || IncludeBothVariants;
        swordPCVR.IncludeInBuild = target != BuildTarget.Android;
        swordQuest.IncludeInBuild = target == BuildTarget.Android;
        settings.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
        EditorUtility.SetDirty(settings);
        EditorUtility.SetDirty(pcvr);
        EditorUtility.SetDirty(quest);
        EditorUtility.SetDirty(swordPCVR);
        EditorUtility.SetDirty(swordQuest);
        AssetDatabase.SaveAssets();
    }

    private static AddressableAssetGroup ConfigureGroup(AddressableAssetSettings settings, string name, bool quest)
    {
        var group = settings.FindGroup(name) ?? settings.CreateGroup(name, false, false, true, null,
            typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
        var schema = group.GetSchema<BundledAssetGroupSchema>();
        schema.BuildPath.SetVariableByName(settings, AddressableAssetSettings.kLocalBuildPath);
        schema.LoadPath.SetVariableByName(settings, AddressableAssetSettings.kLocalLoadPath);
        schema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogether;
        AddEntry(settings, group, quest ? "Assets/VFX/Quest/FruitJuiceFX_Quest.prefab" : "Assets/VFX/PCVR/FruitJuiceFX_PCVR.prefab",
            AddressableEffects.FruitAddress(quest), "FruitJuice");
        AddEntry(settings, group, quest ? "Assets/VFX/Quest/Explosion_Quest.prefab" : "Assets/VFX/PCVR/Explosion_PCVR.prefab",
            AddressableEffects.ExplosionAddress(quest), "Explosion");
        EditorUtility.SetDirty(schema);
        return group;
    }

    private static AddressableAssetGroup ConfigureSwords(AddressableAssetSettings settings, bool quest)
    {
        string variant = quest ? "Quest" : "PCVR";
        string name = "Weapons_" + variant;
        var group = settings.FindGroup(name) ?? settings.CreateGroup(name, false, false, true, null,
            typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
        var schema = group.GetSchema<BundledAssetGroupSchema>();
        schema.BuildPath.SetVariableByName(settings, AddressableAssetSettings.kLocalBuildPath);
        schema.LoadPath.SetVariableByName(settings, AddressableAssetSettings.kLocalLoadPath);
        schema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogether;
        AddEntry(settings, group, "Assets/Prefab/Weapons/" + variant + "/Sabre_" + variant + ".prefab",
            AddressableSword.Address(quest), "Sabre");
        EditorUtility.SetDirty(schema);
        return group;
    }

    private static void AddEntry(AddressableAssetSettings settings, AddressableAssetGroup group,
        string path, string address, string type)
    {
        string guid = AssetDatabase.AssetPathToGUID(path);
        if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("Prefab Addressable absent : " + path);
        var entry = settings.CreateOrMoveEntry(guid, group);
        entry.SetAddress(address);
        entry.SetLabel(group.Name, true, true);
        entry.SetLabel(type, true, true);
    }

    [MenuItem("Tools/Addressables/Generer le contenu de la plateforme active")]
    public static void BuildContent()
    {
        ConfigureActive();
        AddressableAssetSettings.CleanPlayerContent();
        AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult result);
        if (!string.IsNullOrEmpty(result.Error)) throw new BuildFailedException(result.Error);
        Debug.Log("ADDRESSABLES_BUILD target=" + EditorUserBuildSettings.activeBuildTarget + " output=" + result.OutputPath);
    }
}
