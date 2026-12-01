using System;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEngine;
using Unity.XR.CoreUtils;

[InitializeOnLoad]
internal static class XRSimulationMode
{
    private const string KeyboardMenu = "Tools/Simulation VR/Clavier Unity";
    private const string HeadsetMenu = "Tools/Simulation VR/Casque reel";
    private const string SimulatorSettings = "Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset";
    private static string PreferenceKey => "FruitNinja.XRSimulationMode." + Application.dataPath;
    private static string Mode => EditorPrefs.GetString(PreferenceKey, "Keyboard");

    static XRSimulationMode()
    {
        EditorApplication.delayCall += RestoreMode;
    }

    [MenuItem(KeyboardMenu, false, 100)]
    internal static void UseKeyboard() => SelectMode("Keyboard");

    [MenuItem(HeadsetMenu, false, 101)]
    internal static void UseHeadset() => SelectMode("Headset");

    [MenuItem(KeyboardMenu, true)]
    private static bool ValidateKeyboard() => Validate(KeyboardMenu, "Keyboard");

    [MenuItem(HeadsetMenu, true)]
    private static bool ValidateHeadset() => Validate(HeadsetMenu, "Headset");

    private static bool Validate(string menu, string mode)
    {
        Menu.SetChecked(menu, Mode == mode);
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static void SelectMode(string mode)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        ApplyMode(mode);
        EditorPrefs.SetString(PreferenceKey, mode);
        Debug.Log("Simulation VR : " + (mode == "Keyboard" ? "clavier Unity" : "casque reel, runtime du systeme"));
    }

    private static void RestoreMode()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        string mode = Mode;
        if (mode != "Keyboard" && mode != "Headset")
        {
            mode = "Keyboard";
            EditorPrefs.SetString(PreferenceKey, mode);
        }
        ApplyMode(mode);
    }

    private static void ApplyMode(string mode)
    {
        Environment.SetEnvironmentVariable("XR_RUNTIME_JSON", null);
        Environment.SetEnvironmentVariable("XR_SELECTED_RUNTIME_JSON", null);
        Environment.SetEnvironmentVariable("META_XRSIM_CONFIG_JSON", null);
        Environment.SetEnvironmentVariable("OTHER_XR_RUNTIME_JSON", null);

        var xrSettings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if (xrSettings != null && xrSettings.InitManagerOnStart != (mode != "Keyboard"))
        {
            xrSettings.InitManagerOnStart = mode != "Keyboard";
            EditorUtility.SetDirty(xrSettings);
            AssetDatabase.SaveAssetIfDirty(xrSettings);
        }

        var settings = AssetDatabase.LoadMainAssetAtPath(SimulatorSettings);
        if (settings != null)
        {
            var serialized = new SerializedObject(settings);
            var enabled = serialized.FindProperty("m_AutomaticallyInstantiateSimulatorPrefab");
            if (enabled != null && enabled.boolValue != (mode == "Keyboard"))
            {
                enabled.boolValue = mode == "Keyboard";
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(settings);
            }
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void SetKeyboardCameraHeight()
    {
        if (Mode != "Keyboard") return;
        foreach (var origin in UnityEngine.Object.FindObjectsByType<XROrigin>())
        {
            origin.CameraYOffset = 1.7f;
            var offset = origin.CameraFloorOffsetObject.transform;
            offset.localPosition = new Vector3(offset.localPosition.x, 1.7f, offset.localPosition.z);
        }
    }

}
