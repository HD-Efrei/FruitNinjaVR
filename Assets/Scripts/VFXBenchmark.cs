#if UNITY_EDITOR || UNITY_STANDALONE_WIN || UNITY_ANDROID
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using EzySlice;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

public sealed class VFXBenchmark : MonoBehaviour
{
    public GameObject fruitPCVR, fruitQuest, explosionPCVR, explosionQuest;
    public string assetSignature;
    private const double Warmup = 15, Measurement = 20;
    private const int Seed = 8417;
    private static VFXBenchmark instance;
    public static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "--vfx-benchmark") >= 0;
    public static bool BuildComparisonRequested
    {
        get
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                return intent.Call<bool>("getBooleanExtra", "fruitninja_build_benchmark", false);
#else
            return Array.IndexOf(Environment.GetCommandLineArgs(), "--build-benchmark") >= 0;
#endif
        }
    }
    private readonly List<Projectile> projectiles = new List<Projectile>();
    private readonly List<Piece> pieces = new List<Piece>();
    private readonly List<ParticleSystem[]> effects = new List<ParticleSystem[]>();
    private readonly List<Frame> frames = new List<Frame>();
    private readonly List<Pass> passes = new List<Pass>();
    private Camera view;
    private GameObject[] fruits;
    private GameObject bomb, inactiveEffects;
    private Material cutMaterial;
    private TMPro.TMP_Text scoreText, timerText;
    private bool running, quest, complete;
    private int wave, eventId, score, fruitCuts, bombCuts, passIndex;
    private double passStart, lastFrame;
    private string output, status = "Preparation", failure;
    private GUIStyle label;
    private Report report;
    private bool buildComparison;
    private int PassCount => buildComparison ? 3 : 6;
    private bool Mobile => Application.platform == RuntimePlatform.Android;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
#if !UNITY_EDITOR
        if ((Requested || BuildComparisonRequested) && instance == null && Application.CanStreamedLevelBeLoaded("VFXComparison"))
            SceneManager.LoadSceneAsync("VFXComparison", LoadSceneMode.Additive);
#endif
    }

    private IEnumerator Start()
    {
        buildComparison = BuildComparisonRequested;
        if (!Requested && !buildComparison) { enabled = false; yield break; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = Mobile ? Mathf.Max(30, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value)) : -1;
#if !UNITY_ANDROID || UNITY_EDITOR
        Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
#endif
        string destination = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--vfx-output="));
        output = destination == null
            ? Path.Combine(Path.GetDirectoryName(Application.dataPath), "Resultats", DateTime.Now.ToString("yyyyMMdd-HHmmss"))
            : destination.Substring("--vfx-output=".Length);
#if UNITY_ANDROID && !UNITY_EDITOR
        using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
        using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
        {
            string run = intent.Call<string>("getStringExtra", "fruitninja_benchmark_run");
            if (string.IsNullOrEmpty(run) || run.Any(c => !char.IsLetterOrDigit(c) && c != '-')) run = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
            output = Path.Combine(Application.persistentDataPath, "ComparaisonBuilds", run);
        }
#endif
        Directory.CreateDirectory(output);
        yield return new WaitForSecondsRealtime(2);
        report = new Report {
            dateUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
            cpu = SystemInfo.processorType, gpu = SystemInfo.graphicsDeviceName,
            gpuDriver = SystemInfo.graphicsDeviceVersion, ramMB = SystemInfo.systemMemorySize,
            operatingSystem = SystemInfo.operatingSystem, width = Screen.width, height = Screen.height,
            quality = QualitySettings.names[QualitySettings.GetQualityLevel()],
            renderer = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name,
            warmupSeconds = Warmup, measurementSeconds = Measurement, seed = Seed,
            assetSignature = assetSignature, frameTimingEnabled = FrameTimingManager.IsFeatureEnabled(),
            buildComparison = buildComparison, platform = Application.platform.ToString(),
            graphicsApi = SystemInfo.graphicsDeviceType.ToString(), processorCount = SystemInfo.processorCount,
            targetFrameRate = Application.targetFrameRate, vSyncCount = QualitySettings.vSyncCount
        };
        if (buildComparison)
        {
            report.scope = Mobile ? "Build Android x86-64 dans un emulateur PC. Aucun FPS Quest natif." : "Build Windows natif sur PC.";
            report.protocol = "Camera 1280x720; 3 passages; 15 s echauffement puis 20 s de mesure; 40 fruits et 7 bombes coupes par passage; trajectoires et graines identiques; effets de la plateforme; captures hors mesure; chronometrage des images sans requetes GPU.";
        }
        using (var csv = new StreamWriter(Path.Combine(output, "Images.csv")))
        {
            csv.WriteLine("pass,variant,time_s,frame_ms,cpu_ms,gpu_ms,particles,focused");
            for (passIndex = 0; passIndex < PassCount; passIndex++)
            {
                quest = buildComparison ? Mobile : passIndex == 1 || passIndex == 2 || passIndex == 5;
                status = "Preparation " + Variant;
                yield return SceneManager.LoadSceneAsync(0);
                yield return null;
                PrepareScene();
                if (failure != null) break;
                frames.Clear(); wave = eventId = score = fruitCuts = bombCuts = 0;
                GC.Collect();
                yield return null;
                passStart = lastFrame = Time.realtimeSinceStartupAsDouble;
                running = true;
                while (Time.realtimeSinceStartupAsDouble - passStart < Warmup + Measurement)
                    yield return null;
                running = false;
                var pass = Summarize();
                passes.Add(pass);
                foreach (var frame in frames)
                    csv.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "{0},{1},{2:F6},{3:F6},{4:F6},{5:F6},{6},{7}",
                        passIndex + 1, Variant, frame.time, frame.ms, frame.cpu, frame.gpu, frame.particles, frame.focused ? 1 : 0));
                csv.Flush();
                Debug.Log($"VFX BENCHMARK {passIndex + 1}/{PassCount} {Variant}: {pass.fps:F1} FPS, {pass.meanMs:F3} ms, {pass.fruitCuts} fruits, {pass.bombCuts} bombes");
            }
        }
        report.passes = passes.ToArray();
        report.completed = failure == null && passes.Count == PassCount;
        report.validForComparison = report.completed && Screen.width == 1280 && Screen.height == 720 &&
            passes.All(p => p.fruitCuts == 40 && p.bombCuts == 7 && p.unfocusedFrames == 0);
        report.failure = failure;
        if (report.completed)
        {
            if (!buildComparison || !Mobile) report.pcvr = AggregatePasses(false);
            if (!buildComparison || Mobile) report.quest = AggregatePasses(true);
            for (int variant = 0; variant < (buildComparison ? 1 : 2); variant++)
            {
                quest = buildComparison ? Mobile : variant == 1;
                yield return SceneManager.LoadSceneAsync(0);
                yield return null;
                PrepareScene();
                if (failure != null) break;
                eventId = score = 0;
                status = "Capture " + Variant;
                yield return new WaitForSecondsRealtime(2);
                var fruit = CreateProjectile(fruits[0], -0.55f, false, 0);
                var explosive = CreateProjectile(bomb, 0.55f, true, 0);
                fruit.target.transform.position = view.transform.TransformPoint(new Vector3(-0.55f, -0.1f, 2.7f));
                explosive.target.transform.position = view.transform.TransformPoint(new Vector3(0.55f, -0.1f, 2.7f));
                Cut(fruit); Cut(explosive);
                Time.timeScale = 0;
                foreach (var systems in effects)
                    foreach (var ps in systems)
                        if (ps != null && ps.transform.parent == null) ps.Simulate(0.18f, true, true, true);
                status = "Effets " + Variant + " — meme instant de simulation (0,18 s)";
                yield return new WaitForEndOfFrame();
                string imagePath = Path.Combine(output, (buildComparison ? (Mobile ? "Android" : "Windows") : Variant) + ".png");
#if UNITY_ANDROID && !UNITY_EDITOR
                var image = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(imagePath, image.EncodeToPNG());
                Destroy(image);
#else
                ScreenCapture.CaptureScreenshot(imagePath);
#endif
                yield return new WaitForSecondsRealtime(0.5f);
                Time.timeScale = 1;
            }
        }
        File.WriteAllText(Path.Combine(output, "Resultats.json"), JsonUtility.ToJson(report, true));
        complete = true;
        status = report.completed ? "Comparaison terminee" : "Test interrompu : " + failure;
        Debug.Log("VFX BENCHMARK RESULTS: " + Path.Combine(output, "Resultats.json"));
        if (buildComparison || Array.IndexOf(Environment.GetCommandLineArgs(), "--vfx-autoquit") >= 0) Application.Quit(report.completed ? 0 : 1);
    }

    private string Variant => quest ? "Quest" : "PCVR";

    private void PrepareScene()
    {
        projectiles.Clear(); pieces.Clear(); effects.Clear();
        Time.timeScale = 1;
        var source = FindObjectsByType<FruitSpawnerManager>(FindObjectsInactive.Include)
            .FirstOrDefault(s => s.bombPrefab != null && s.fruitPrefabs.Length > 0);
        var sword = FindAnyObjectByType<SlideObject>(FindObjectsInactive.Include);
        var manager = FindObjectsByType<GameManager>(FindObjectsInactive.Include)
            .FirstOrDefault(m => m.spawner == source);
        view = Camera.main;
        if (source == null || sword == null || view == null || source.bombPrefab == null || source.fruitPrefabs.Length == 0)
        { failure = $"References incompletes : spawner={source != null}, sabre={sword != null}, camera={view != null}"; return; }
        fruits = source.fruitPrefabs.Where(f => f != null).ToArray();
        bomb = source.bombPrefab;
        cutMaterial = sword.crossSectionMaterial;
        scoreText = manager != null ? manager.scoreText : null;
        timerText = manager != null ? manager.timerText : null;
        foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            if (behaviour != this && !(behaviour is TMPro.TMP_Text) && !(behaviour is UniversalAdditionalCameraData))
                behaviour.enabled = false;
        foreach (var animator in FindObjectsByType<Animator>()) animator.enabled = false;
        foreach (var body in FindObjectsByType<Rigidbody>()) body.isKinematic = true;
        foreach (var ps in FindObjectsByType<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        view.transform.SetPositionAndRotation(new Vector3(0, 2.4f, 0.5f), Quaternion.identity);
        view.fieldOfView = 60;
        view.allowDynamicResolution = false;
        inactiveEffects = new GameObject("Preparation des effets");
        inactiveEffects.SetActive(false);
        if (scoreText != null) scoreText.text = "Score : 0";
    }

    private void Update()
    {
        if (!running) return;
        double now = Time.realtimeSinceStartupAsDouble;
        double time = now - passStart;
        if (time >= Warmup + Measurement) return;
        while (wave < Math.Min((int)(Warmup + Measurement), (int)Math.Floor(time) + 1))
        {
            projectiles.Add(CreateProjectile(fruits[(wave * 2) % fruits.Length], -0.55f, false, wave));
            projectiles.Add(CreateProjectile(fruits[(wave * 2 + 1) % fruits.Length], 0.55f, false, wave + 0.12));
            if (wave % 3 == 0) projectiles.Add(CreateProjectile(bomb, 0, true, wave + 0.2));
            wave++;
        }
        for (int i = projectiles.Count - 1; i >= 0; i--)
        {
            var item = projectiles[i];
            double age = time - item.spawn;
            float progress = Mathf.Clamp01((float)(age / 0.7));
            item.target.SetActive(age >= 0);
            item.target.transform.position = view.transform.TransformPoint(new Vector3(item.x, -0.55f + Mathf.Sin(progress * Mathf.PI * 0.65f) * 0.8f, 2.7f));
            if (age < 0.7) continue;
            Cut(item);
            if (time >= Warmup) { if (item.bomb) bombCuts++; else fruitCuts++; }
            projectiles.RemoveAt(i);
        }
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            var piece = pieces[i];
            if (piece.target == null) { pieces.RemoveAt(i); continue; }
            float age = (float)(time - piece.born);
            piece.target.transform.position = piece.position + piece.velocity * age + Vector3.down * (2.5f * age * age);
            piece.target.transform.rotation = Quaternion.Euler(age * 90, age * 40, age * 70);
            if (age > 2) { Destroy(piece.target); pieces.RemoveAt(i); }
        }
        if (timerText != null) timerText.text = "Temps : " + Mathf.CeilToInt((float)(Warmup + Measurement - time));
        status = string.Format(CultureInfo.InvariantCulture, "{0} — passage {1}/{2} — {3} : {4:F0} s", Variant,
            passIndex + 1, PassCount, time < Warmup ? "echauffement" : "mesure", time < Warmup ? Warmup - time : Warmup + Measurement - time);
        if (time >= Warmup && lastFrame - passStart >= Warmup)
        {
            int particles = 0;
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                bool alive = false;
                foreach (var ps in effects[i]) if (ps != null) { particles += ps.particleCount; alive = true; }
                if (!alive) effects.RemoveAt(i);
            }
            frames.Add(new Frame { time = time - Warmup, ms = (now - lastFrame) * 1000,
                cpu = 0, gpu = 0, particles = particles, focused = Application.isFocused });
        }
        lastFrame = now;
    }

    private Projectile CreateProjectile(GameObject prefab, float x, bool explosive, double born)
    {
        var target = Instantiate(prefab);
        foreach (var behaviour in target.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled = false;
        foreach (var collider in target.GetComponentsInChildren<Collider>()) collider.enabled = false;
        foreach (var body in target.GetComponentsInChildren<Rigidbody>()) { body.isKinematic = true; body.useGravity = false; }
        var renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            target.transform.localScale *= 0.42f / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        }
        return new Projectile { target = target, x = x, bomb = explosive, spawn = born };
    }

    private void Cut(Projectile item)
    {
        var target = item.target;
        Vector3 point = target.transform.position;
        if (!item.bomb)
        {
            var hull = target.Slice(point, Vector3.up, cutMaterial);
            if (hull != null)
            {
                AddPiece(hull.CreateUpperHull(target, cutMaterial), point, new Vector3(-0.3f, 0.4f, 0));
                AddPiece(hull.CreateLowerHull(target, cutMaterial), point, new Vector3(0.3f, 0.1f, 0));
            }
        }
        var prefab = item.bomb ? (quest ? explosionQuest : explosionPCVR) : (quest ? fruitQuest : fruitPCVR);
        var effect = Instantiate(prefab, inactiveEffects.transform);
        effect.transform.SetPositionAndRotation(point, Quaternion.identity);
        var systems = effect.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            systems[i].useAutoRandomSeed = false;
            systems[i].randomSeed = (uint)(Seed + eventId * 101 + i);
        }
        if (!item.bomb && systems.Length > 0)
        {
            var material = target.GetComponent<Renderer>()?.sharedMaterial;
            var main = systems[0].main;
            if (material != null && material.HasProperty("_BaseColor")) main.startColor = material.GetColor("_BaseColor");
            else if (material != null && material.HasProperty("_Color")) main.startColor = material.GetColor("_Color");
        }
        effect.transform.SetParent(null, true);
        foreach (var system in systems) if (system.transform == effect.transform) system.Play(true);
        effects.Add(systems);
        if (!item.bomb) Destroy(effect, 2f);
        eventId++;
        score = Math.Max(0, score + (item.bomb ? -3 : 1));
        if (scoreText != null) scoreText.text = "Score : " + score;
        Destroy(target);
    }

    private void AddPiece(GameObject target, Vector3 position, Vector3 velocity)
    {
        if (target != null) pieces.Add(new Piece { target = target, position = target.transform.position,
            velocity = velocity, born = Time.realtimeSinceStartupAsDouble - passStart });
    }

    private Pass Summarize()
    {
        var times = frames.Select(f => f.ms).OrderBy(x => x).ToArray();
        if (times.Length == 0) { failure = "Aucune image mesuree"; return new Pass(); }
        return new Pass { variant = Variant, order = passIndex + 1, frames = times.Length,
            measuredSeconds = times.Sum() / 1000, fps = times.Length * 1000 / times.Sum(), meanMs = times.Average(),
            medianMs = Percentile(times, 0.5), p95Ms = Percentile(times, 0.95), p99Ms = Percentile(times, 0.99),
            meanCpuMs = MeanPositive(frames.Select(f => f.cpu)), meanGpuMs = MeanPositive(frames.Select(f => f.gpu)),
            peakParticles = frames.Max(f => f.particles), meanParticles = frames.Average(f => f.particles),
            unfocusedFrames = frames.Count(f => !f.focused), fruitCuts = fruitCuts, bombCuts = bombCuts };
    }

    private Aggregate AggregatePasses(bool mobile)
    {
        var selected = passes.Where(p => p.variant == (mobile ? "Quest" : "PCVR")).ToArray();
        return new Aggregate { meanMs = selected.Average(p => p.meanMs), fps = 1000 / selected.Average(p => p.meanMs),
            minPassMs = selected.Min(p => p.meanMs), maxPassMs = selected.Max(p => p.meanMs),
            p95Ms = selected.Average(p => p.p95Ms), meanGpuMs = selected.Average(p => p.meanGpuMs),
            meanParticles = selected.Average(p => p.meanParticles), peakParticles = selected.Max(p => p.peakParticles) };
    }

    private static double MeanPositive(IEnumerable<double> values)
    { var valid = values.Where(v => v > 0).ToArray(); return valid.Length == 0 ? 0 : valid.Average(); }
    private static double Percentile(double[] sorted, double percentile) => sorted[Math.Min(sorted.Length - 1, (int)Math.Ceiling(sorted.Length * percentile) - 1)];

    private void OnGUI()
    {
        if (label == null) label = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true };
        GUI.Box(new Rect(10, 10, Screen.width - 20, complete ? 240 : 65), GUIContent.none);
        GUI.Label(new Rect(25, 18, Screen.width - 50, 55), status, label);
        if (!complete) return;
        string results = report.completed
            ? (buildComparison ? $"{report.scope}\n{(Mobile ? report.quest.fps : report.pcvr.fps):F1} FPS\nMesure sur PC, aucun FPS de casque reel."
                : $"PCVR : {report.pcvr.fps:F1} FPS / {report.pcvr.meanMs:F2} ms\nQuest : {report.quest.fps:F1} FPS / {report.quest.meanMs:F2} ms\nMesures Windows mono, pas des performances sur casque.")
            : failure;
        GUI.Label(new Rect(25, 75, Screen.width - 50, 100), results, label);
        if (GUI.Button(new Rect(25, 190, 260, 40), "Ouvrir les resultats")) Application.OpenURL(new Uri(output).AbsoluteUri);
        if (GUI.Button(new Rect(300, 190, 160, 40), "Quitter")) Application.Quit();
    }

    private sealed class Projectile { public GameObject target; public float x; public bool bomb; public double spawn; }
    private sealed class Piece { public GameObject target; public Vector3 position, velocity; public double born; }
    private sealed class Frame { public double time, ms, cpu, gpu; public int particles; public bool focused; }
    [Serializable] public sealed class Pass {
        public string variant; public int order, frames, fruitCuts, bombCuts, unfocusedFrames, peakParticles;
        public double measuredSeconds, fps, meanMs, medianMs, p95Ms, p99Ms, meanCpuMs, meanGpuMs, meanParticles;
    }
    [Serializable] public sealed class Aggregate {
        public double meanMs, fps, minPassMs, maxPassMs, p95Ms, meanGpuMs, meanParticles; public int peakParticles;
    }
    [Serializable] public sealed class Report {
        public string scope = "Comparaison des prefabs PCVR/Quest dans le meme build Windows mono. Aucun FPS Quest natif.";
        public string protocol = "Camera fixe; 2 fruits/s et 1 bombe/3s; coupes et trajectoires scriptes; graines fixes; ordre PCVR,Quest,Quest,PCVR,PCVR,Quest; captures hors mesure. Temps image CPU/GPU 0 = indisponible.";
        public string dateUtc, unity, cpu, gpu, gpuDriver, operatingSystem, renderer, quality, assetSignature, failure;
        public string platform, graphicsApi;
        public int ramMB, width, height, seed, targetFrameRate, vSyncCount, processorCount; public double warmupSeconds, measurementSeconds;
        public bool completed, frameTimingEnabled, buildComparison, validForComparison; public Pass[] passes; public Aggregate pcvr, quest;
    }
}
#endif
