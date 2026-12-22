using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;

public sealed class AddressableEffects : MonoBehaviour
{
    private static readonly Dictionary<SceneHandle, AddressableEffects> scenes = new Dictionary<SceneHandle, AddressableEffects>();
    private Scene origin;
    private EffectPool pool;
    private Coroutine loading;
    private bool releasing;
    private AsyncOperationHandle<GameObject> fruitHandle, explosionHandle;

    public bool IsReady { get; private set; }
    public bool IsLoading { get; private set; }
    public string Variant { get; private set; }
    public string Error { get; private set; }
    public GameObject FruitPrefab { get; private set; }
    public GameObject ExplosionPrefab { get; private set; }

    public static string FruitAddress(bool quest) => "FX/" + (quest ? "Quest" : "PCVR") + "/FruitJuice";
    public static string ExplosionAddress(bool quest) => "FX/" + (quest ? "Quest" : "PCVR") + "/Explosion";

    public static AddressableEffects ForScene(Scene scene)
    {
        if (!scenes.TryGetValue(scene.handle, out AddressableEffects effects) || effects == null)
        {
            var host = new GameObject("Chargement_Effets");
            DontDestroyOnLoad(host);
            effects = host.AddComponent<AddressableEffects>();
            effects.origin = scene;
            effects.pool = EffectPool.ForScene(scene);
            scenes[scene.handle] = effects;
            SceneManager.sceneUnloaded += effects.OnSceneUnloaded;
        }
        return effects;
    }

    public void EnsureLoaded()
    {
        if (IsReady || IsLoading || releasing || !string.IsNullOrEmpty(Error)) return;
        bool quest = Application.platform == RuntimePlatform.Android;
        loading = StartCoroutine(Load(FruitAddress(quest), ExplosionAddress(quest), quest ? "Quest" : "PCVR"));
    }

    public IEnumerator SelectVariant(bool quest)
    {
        while (IsLoading || releasing) yield return null;
        string variant = quest ? "Quest" : "PCVR";
        if (IsReady && Variant == variant) yield break;
        yield return Unload();
        Error = null;
        loading = StartCoroutine(Load(FruitAddress(quest), ExplosionAddress(quest), variant));
        while (IsLoading || releasing) yield return null;
    }

    private IEnumerator Load(string fruitKey, string explosionKey, string variant)
    {
        enabled = true;
        IsLoading = true;
        IsReady = false;
        Variant = variant;
        string failure = null;
        try
        {
            fruitHandle = Addressables.LoadAssetAsync<GameObject>(fruitKey);
            explosionHandle = Addressables.LoadAssetAsync<GameObject>(explosionKey);
        }
        catch (Exception exception) { failure = exception.Message; }
        if (failure == null)
        {
            yield return fruitHandle;
            yield return explosionHandle;
            if (fruitHandle.Status != AsyncOperationStatus.Succeeded || explosionHandle.Status != AsyncOperationStatus.Succeeded)
                failure = fruitHandle.OperationException?.Message ?? explosionHandle.OperationException?.Message ?? "Prefab FX absent.";
            else
            {
                try
                {
                    FruitPrefab = fruitHandle.Result;
                    ExplosionPrefab = explosionHandle.Result;
                    if (FruitPrefab.GetComponentsInChildren<ParticleSystem>(true).Length == 0 ||
                        ExplosionPrefab.GetComponentsInChildren<ParticleSystem>(true).Length == 0)
                        throw new InvalidOperationException("Le prefab FX ne contient aucun Particle System.");
                    pool.Prepare(FruitPrefab, 4);
                    pool.Prepare(ExplosionPrefab, 2);
                }
                catch (Exception exception) { failure = exception.Message; }
            }
        }
        loading = null;
        IsLoading = false;
        if (failure != null)
        {
            Error = failure;
            yield return Unload();
            Debug.LogError("FX_ADDRESSABLES_ERROR variant=" + variant + " : " + failure);
            yield break;
        }
        IsReady = true;
        enabled = false;
        Debug.Log("FX_ADDRESSABLES_READY variant=" + variant + " fruit=" + fruitKey + " explosion=" + explosionKey);
    }

    public ReusableEffect PlayFruit(Vector3 position, Quaternion rotation, Color? color = null, uint? seed = null)
    {
        return IsReady ? pool.Play(FruitPrefab, position, rotation, color, seed) : null;
    }

    public ReusableEffect PlayExplosion(Vector3 position, Quaternion rotation, uint? seed = null)
    {
        return IsReady ? pool.Play(ExplosionPrefab, position, rotation, null, seed) : null;
    }

    public IEnumerator Unload()
    {
        releasing = true;
        IsReady = false;
        StopLoading();
        GameObject[] objects = pool != null ? pool.DestroyInstances() : Array.Empty<GameObject>();
        while (HaveInstances(objects)) yield return null;
        ReleaseHandles(objects);
        releasing = false;
    }

    private void StopLoading()
    {
        if (loading != null) StopCoroutine(loading);
        loading = null;
        IsLoading = false;
    }

    private static bool HaveInstances(GameObject[] objects)
    {
        foreach (var instance in objects) if (instance != null) return true;
        return false;
    }

    private void ReleaseHandles(GameObject[] objects)
    {
        var operation = new PendingRelease(objects, fruitHandle, explosionHandle, Variant);
        fruitHandle = default;
        explosionHandle = default;
        FruitPrefab = ExplosionPrefab = null;
        if (HaveInstances(objects)) Addressables.ResourceManager.AddUpdateReceiver(operation);
        else operation.Update(0);
    }

    private void OnSceneUnloaded(Scene scene)
    {
        if (scene.handle != origin.handle) return;
        IsReady = false;
        StopLoading();
        ReleaseHandles(Array.Empty<GameObject>());
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        if (scenes.TryGetValue(origin.handle, out AddressableEffects effects) && effects == this) scenes.Remove(origin.handle);
        StopLoading();
        if (fruitHandle.IsValid() || explosionHandle.IsValid())
            ReleaseHandles(pool != null ? pool.DestroyInstances() : Array.Empty<GameObject>());
    }

    private IEnumerator Retry()
    {
        yield return Unload();
        Error = null;
        EnsureLoaded();
    }

    private void OnGUI()
    {
        if (!origin.isLoaded || IsReady || (!IsLoading && string.IsNullOrEmpty(Error))) return;
        var area = new Rect(12, Screen.height - 100, Mathf.Min(460, Screen.width - 24), 85);
        GUILayout.BeginArea(area, GUI.skin.box);
        if (IsLoading) GUILayout.Label("Chargement des effets...");
        else
        {
            GUILayout.Label("Les effets n'ont pas pu être chargés.");
            if (!releasing && GUILayout.Button("Réessayer")) StartCoroutine(Retry());
        }
        GUILayout.EndArea();
    }

    private sealed class PendingRelease : IUpdateReceiver
    {
        private readonly GameObject[] instances;
        private readonly AsyncOperationHandle<GameObject> fruit, explosion;
        private readonly string variant;

        public PendingRelease(GameObject[] instances, AsyncOperationHandle<GameObject> fruit,
            AsyncOperationHandle<GameObject> explosion, string variant)
        {
            this.instances = instances;
            this.fruit = fruit;
            this.explosion = explosion;
            this.variant = variant;
        }

        public void Update(float unscaledDeltaTime)
        {
            if (HaveInstances(instances)) return;
            Addressables.ResourceManager.RemoveUpdateReciever(this);
            bool held = fruit.IsValid() || explosion.IsValid();
            if (fruit.IsValid()) Addressables.Release(fruit);
            if (explosion.IsValid()) Addressables.Release(explosion);
            if (held) Debug.Log("FX_ADDRESSABLES_RELEASE variant=" + variant + " clonesRemaining=0");
        }
    }
}
