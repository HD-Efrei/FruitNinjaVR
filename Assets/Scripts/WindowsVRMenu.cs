#if UNITY_STANDALONE_WIN || UNITY_ANDROID
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Management;

public sealed class WindowsVRMenu : MonoBehaviour
{
    private const string ModeArgument = "--fruitninja-vr=";

    private bool menuOpen;
    private bool initializing;
    private bool initializationAttempted;
    private bool sessionRunning;
    private bool shortcutHeld;
#if UNITY_STANDALONE_WIN
    private IntPtr gameWindow;
#endif
    private string currentMode;
    private string message = "Choisissez votre mode de jeu.";
    private float previousTimeScale;
    private bool previousAudioPause;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private XRManagerSettings xrManager;
    private GameObject keyboardSimulator;
    private GUIStyle titleStyle, textStyle, buttonStyle;
    private int fpsFrames;
    private float fpsElapsed;
    private float displayedFps;
    private bool headsetMenuHeld;
    private XRSessionMenu headsetMenu;

#if UNITY_STANDALONE_WIN
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateMenu()
    {
#if !UNITY_EDITOR
        if (VFXBenchmark.Requested || VFXBenchmark.BuildComparisonRequested) return;
        var menu = new GameObject("Menu de lancement VR");
        DontDestroyOnLoad(menu);
        menu.AddComponent<WindowsVRMenu>();
#endif
    }

    private IEnumerator Start()
    {
        Application.runInBackground = true;
#if UNITY_STANDALONE_WIN
        using (Process process = Process.GetCurrentProcess()) gameWindow = process.MainWindowHandle;
#endif
#if UNITY_ANDROID
        using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
        using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
        using (var packages = activity.Call<AndroidJavaObject>("getPackageManager"))
        {
            string mode = intent.Call<string>("getStringExtra", "fruitninja_vr_mode");
            bool headset = packages.Call<bool>("hasSystemFeature", "android.hardware.vr.headtracking");
            xrManager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
            if (headset && xrManager != null && xrManager.activeLoader != null)
            {
                currentMode = "headset";
                sessionRunning = initializationAttempted = true;
                RefreshTrackingOrigin();
                yield break;
            }
            OpenMenu();
            yield return null;
            if (mode == "keyboard" || mode == "headset") SelectMode(mode);
            else if (headset)
                SelectMode("headset");
        }
#else
        OpenMenu();
        yield return null;
        foreach (string argument in Environment.GetCommandLineArgs())
        {
            if (!argument.StartsWith(ModeArgument, StringComparison.Ordinal)) continue;
            string mode = argument.Substring(ModeArgument.Length);
            if (mode == "keyboard" || mode == "headset") SelectMode(mode);
            break;
        }
#endif
    }

    private void Update()
    {
#if UNITY_STANDALONE_WIN
        GetWindowThreadProcessId(GetForegroundWindow(), out uint process);
        bool held = process == GetCurrentProcessId() &&
            ((GetAsyncKeyState(0x1B) & 0x8000) != 0 || (GetAsyncKeyState(0x70) & 0x8000) != 0);
#else
        bool held = Keyboard.current != null &&
            (Keyboard.current.escapeKey.isPressed || Keyboard.current.f1Key.isPressed);
#endif
        bool pressed = held && !shortcutHeld;
        shortcutHeld = held;
        if (pressed && !initializing)
        {
            if (menuOpen && sessionRunning) CloseMenu();
            else OpenMenu();
        }
        if (sessionRunning && currentMode == "headset")
        {
            var left = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.LeftHand);
            bool menuPressed = left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.menuButton, out bool value) && value;
            if (menuPressed && !headsetMenuHeld)
            {
                if (menuOpen) CloseMenu(); else OpenMenu();
            }
            headsetMenuHeld = menuPressed;
        }
        if (!menuOpen && sessionRunning)
        {
            fpsFrames++;
            fpsElapsed += Time.unscaledDeltaTime;
            if (fpsElapsed >= 1f)
            {
                displayedFps = fpsFrames / fpsElapsed;
                fpsFrames = 0;
                fpsElapsed = 0f;
            }
        }
    }

    private void OpenMenu()
    {
        if (menuOpen) return;
        if (sessionRunning && currentMode == "keyboard")
        {
            keyboardSimulator.SetActive(false);
        }
        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        menuOpen = true;
        if (sessionRunning && currentMode == "headset")
        {
            if (headsetMenu == null) headsetMenu = gameObject.AddComponent<XRSessionMenu>();
#if UNITY_ANDROID
            headsetMenu.Show(CloseMenu, null, () => Application.Quit());
#else
            headsetMenu.Show(CloseMenu, () => SelectMode("keyboard"), () => Application.Quit());
#endif
        }
#if UNITY_STANDALONE_WIN
        if (gameWindow != IntPtr.Zero) SetForegroundWindow(gameWindow);
#endif
    }

    private void CloseMenu()
    {
        if (!menuOpen) return;
        if (headsetMenu != null) headsetMenu.Hide();
        if (currentMode == "keyboard" && keyboardSimulator != null)
            keyboardSimulator.SetActive(true);
        Time.timeScale = previousTimeScale;
        AudioListener.pause = previousAudioPause;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        menuOpen = false;
        fpsFrames = 0;
        fpsElapsed = 0f;
    }

    private void SelectMode(string mode)
    {
        if (initializing) return;
        if (sessionRunning && mode == currentMode)
        {
            CloseMenu();
            return;
        }

        if (initializationAttempted)
        {
#if UNITY_ANDROID
            StartCoroutine(RestartAndroid(mode));
#else
            Restart(mode);
#endif
        }
        else if (mode == "keyboard") StartKeyboardSimulation();
        else StartCoroutine(StartVR(mode));
    }

    private void StartKeyboardSimulation()
    {
#if UNITY_ANDROID
        Application.targetFrameRate = Mathf.Max(30, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
#endif
        var prefab = Resources.Load<GameObject>("Simulation/XRKeyboardSimulator");
        if (prefab == null)
        {
            message = "Le simulateur clavier/souris est absent du build.";
            return;
        }

#if UNITY_STANDALONE_WIN
        QualitySettings.vSyncCount = 1;
#endif
        ClearRuntimeOverrides();
        foreach (var origin in FindObjectsByType<XROrigin>())
        {
            origin.CameraYOffset = 1.7f;
            var offset = origin.CameraFloorOffsetObject.transform;
            offset.localPosition = new Vector3(offset.localPosition.x, 1.7f, offset.localPosition.z);
        }
        keyboardSimulator = Instantiate(prefab);
        keyboardSimulator.name = "Simulation clavier souris";
        DontDestroyOnLoad(keyboardSimulator);
        currentMode = "keyboard";
        initializationAttempted = true;
        sessionRunning = true;
        message = "Changer de mode relance le jeu et interrompt la partie en cours.";
        UnityEngine.Debug.Log("Mode VR : keyboard (simulateur inclus, sans runtime OpenXR)");
        CloseMenu();
    }

    private static void ClearRuntimeOverrides(ProcessStartInfo process = null)
    {
#if UNITY_STANDALONE_WIN
        foreach (string key in new[] { "XR_RUNTIME_JSON", "XR_SELECTED_RUNTIME_JSON", "OTHER_XR_RUNTIME_JSON", "META_XRSIM_CONFIG_JSON" })
        {
            if (process == null) Environment.SetEnvironmentVariable(key, null);
            else process.EnvironmentVariables.Remove(key);
        }
#endif
    }

    private IEnumerator StartVR(string mode)
    {
        initializing = true;
        message = "Connexion au casque VR…";
        yield return null;
        ClearRuntimeOverrides();
        xrManager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
        if (xrManager == null)
        {
            message = "La configuration XR du jeu est indisponible.";
            initializing = false;
            yield break;
        }

        initializationAttempted = true;
        if (xrManager.activeLoader == null) yield return xrManager.InitializeLoader();
        if (xrManager.activeLoader == null)
        {
            message = "Aucun casque disponible. Connectez-le ou choisissez la simulation clavier/souris.";
            initializing = false;
            yield break;
        }
        xrManager.StartSubsystems();
        RefreshTrackingOrigin();
        yield return new WaitForSecondsRealtime(0.5f);
        currentMode = mode;
        sessionRunning = true;
        initializing = false;
        message = "Changer de mode relance le jeu et interrompt la partie en cours.";
        UnityEngine.Debug.Log("Mode VR : " + mode);
        CloseMenu();
    }

    private static void RefreshTrackingOrigin()
    {
        foreach (var origin in FindObjectsByType<XROrigin>())
        {
            var requestedMode = origin.RequestedTrackingOriginMode;
            origin.RequestedTrackingOriginMode = requestedMode;
        }
    }

#if UNITY_ANDROID
    private IEnumerator RestartAndroid(string mode)
    {
        initializing = true;
        if (keyboardSimulator != null)
        {
            keyboardSimulator.SetActive(false);
            Destroy(keyboardSimulator);
        }
        if (xrManager != null && xrManager.activeLoader != null)
        {
            xrManager.StopSubsystems();
            xrManager.DeinitializeLoader();
        }
        sessionRunning = false;
        initializationAttempted = false;
        currentMode = null;
        xrManager = null;
        yield return null;
        yield return SceneManager.LoadSceneAsync(0);
        initializing = false;
        SelectMode(mode);
    }
#else
    private void Restart(string mode)
    {
        try
        {
            string executable = Application.dataPath.Substring(0, Application.dataPath.Length - "_Data".Length) + ".exe";
            var process = new ProcessStartInfo(executable, ModeArgument + mode + " -screen-fullscreen 0")
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(executable)
            };
            ClearRuntimeOverrides(process);
            Process child = Process.Start(process);
            if (child == null) throw new InvalidOperationException("Le nouveau processus n'a pas démarré.");
            child.Dispose();
            Application.Quit();
        }
        catch (Exception exception)
        {
            message = "Le jeu n'a pas pu se relancer. Fermez-le puis ouvrez-le à nouveau.";
            UnityEngine.Debug.LogWarning("Relance VR impossible : " + exception.Message);
        }
    }
#endif

    private void OnApplicationQuit()
    {
        if (xrManager == null || xrManager.activeLoader == null) return;
        xrManager.StopSubsystems();
        xrManager.DeinitializeLoader();
    }

    private void OnGUI()
    {
        if (menuOpen && sessionRunning && currentMode == "headset") return;
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 22 };
        }

        float scale = Mathf.Min(Screen.width / 900f, Screen.height / 680f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale, height = Screen.height / scale;
        if (!menuOpen)
        {
            if (sessionRunning && currentMode == "keyboard")
            {
                GUI.Label(new Rect(width - 230, 12, 220, 34), $"FPS : {displayedFps:F0}", textStyle);
#if UNITY_ANDROID
                if (GUI.Button(new Rect(width - 230, 50, 220, 44), "Paramètres", buttonStyle)) OpenMenu();
#endif
            }
            GUI.matrix = Matrix4x4.identity;
            return;
        }
        GUI.color = new Color(0.04f, 0.06f, 0.08f, 0.94f);
        GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        float x = (width - 560f) / 2f, y = (height - 510f) / 2f;
        GUI.Label(new Rect(x, y, 560, 52), "Fruit Ninja VR", titleStyle);
        GUI.Label(new Rect(x, y + 58, 560, 36), "Paramètres de lancement", textStyle);
        GUI.Label(new Rect(x, y + 102, 560, 36), sessionRunning
            ? "Mode actif : " + (currentMode == "keyboard" ? "Clavier / souris" : "Casque VR")
            : "Casque VR ou simulation sans casque", textStyle);
        GUI.Label(new Rect(x, y + 147, 560, 72), message, textStyle);

        GUI.enabled = !initializing;
        if (GUI.Button(new Rect(x + 30, y + 220, 500, 48), "Clavier / souris — sans casque", buttonStyle)) SelectMode("keyboard");
        if (GUI.Button(new Rect(x + 30, y + 280, 500, 48), "Casque VR", buttonStyle)) SelectMode("headset");
        if (sessionRunning && GUI.Button(new Rect(x + 30, y + 340, 500, 48), "Reprendre", buttonStyle)) CloseMenu();
        GUI.enabled = true;
        if (GUI.Button(new Rect(x + 30, y + 400, 500, 48), "Quitter le jeu", buttonStyle)) Application.Quit();
        GUI.Label(new Rect(x, y + 462, 560, 40), "Échap ou F1 : ouvrir / fermer ce menu", textStyle);
        GUI.matrix = Matrix4x4.identity;
    }
}
#endif
