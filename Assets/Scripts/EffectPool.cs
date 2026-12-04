using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class EffectPool : MonoBehaviour
{
    private sealed class Group
    {
        public GameObject prefab;
        public Transform storage;
        public readonly Stack<ReusableEffect> available = new Stack<ReusableEffect>();
        public int created;
    }

    private static readonly Dictionary<SceneHandle, EffectPool> scenes = new Dictionary<SceneHandle, EffectPool>();
    private readonly Dictionary<GameObject, Group> groups = new Dictionary<GameObject, Group>();
    private readonly List<ReusableEffect> active = new List<ReusableEffect>();
    private readonly List<ReusableEffect> instances = new List<ReusableEffect>();
    private SceneHandle sceneHandle;

    public int CreatedCount { get; private set; }
    public int ReusedCount { get; private set; }
    public int ActiveCount => active.Count;
    public IReadOnlyList<ReusableEffect> ActiveEffects => active;

    public static EffectPool ForScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) scene = SceneManager.GetActiveScene();
        if (!scenes.TryGetValue(scene.handle, out EffectPool pool) || pool == null)
        {
            var root = new GameObject("EffectPools");
            SceneManager.MoveGameObjectToScene(root, scene);
            pool = root.AddComponent<EffectPool>();
            pool.sceneHandle = scene.handle;
            scenes[scene.handle] = pool;
        }
        return pool;
    }

    public void Prepare(GameObject prefab, int count = 2)
    {
        if (prefab == null) return;
        Group group = GetGroup(prefab);
        while (group.created < count) group.available.Push(CreateInstance(group));
    }

    public ReusableEffect Play(GameObject prefab, Vector3 position, Quaternion rotation,
        Color? color = null, uint? randomSeed = null)
    {
        if (prefab == null) return null;
        Group group = GetGroup(prefab);
        ReusableEffect effect = null;
        while (group.available.Count > 0 && effect == null) effect = group.available.Pop();
        if (effect == null) effect = CreateInstance(group);
        else ReusedCount++;
        effect.BeginUse(position, rotation, color, randomSeed);
        active.Add(effect);
        return effect;
    }

    public void Release(ReusableEffect effect)
    {
        if (effect == null || effect.Owner != this || !effect.InUse) return;
        effect.EndUse();
        Group group = groups[effect.Prefab];
        effect.transform.SetParent(group.storage, false);
        group.available.Push(effect);
        active.Remove(effect);
    }

    private void LateUpdate()
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            ReusableEffect effect = active[i];
            if (effect == null) active.RemoveAt(i);
            else if (!effect.gameObject.activeInHierarchy || !effect.IsAlive) Release(effect);
        }
    }

    private Group GetGroup(GameObject prefab)
    {
        if (!groups.TryGetValue(prefab, out Group group))
        {
            var storage = new GameObject("Pool_FX_" + prefab.name);
            storage.transform.SetParent(transform, false);
            storage.SetActive(false);
            group = new Group { prefab = prefab, storage = storage.transform };
            groups.Add(prefab, group);
        }
        return group;
    }

    private ReusableEffect CreateInstance(Group group)
    {
        GameObject instance = Instantiate(group.prefab, group.storage);
        instance.SetActive(false);
        var effect = instance.AddComponent<ReusableEffect>();
        effect.Initialize(this, group.prefab);
        instances.Add(effect);
        group.created++;
        CreatedCount++;
        return effect;
    }

    public GameObject[] DestroyInstances()
    {
        var objects = new List<GameObject>();
        foreach (var effect in instances)
        {
            if (effect == null) continue;
            effect.EndUse();
            objects.Add(effect.gameObject);
            Destroy(effect.gameObject);
        }
        foreach (var group in groups.Values)
            if (group.storage != null) Destroy(group.storage.gameObject);
        active.Clear();
        instances.Clear();
        groups.Clear();
        return objects.ToArray();
    }

    public static Color? ReadColor(Renderer renderer)
    {
        Material material = renderer != null ? renderer.sharedMaterial : null;
        if (material == null) return null;
        if (material.HasProperty("_BaseColor")) return material.GetColor("_BaseColor");
        if (material.HasProperty("_Color")) return material.GetColor("_Color");
        return null;
    }

    private void OnDestroy()
    {
        if (scenes.TryGetValue(sceneHandle, out EffectPool pool) && pool == this)
            scenes.Remove(sceneHandle);
        active.Clear();
        instances.Clear();
        groups.Clear();
    }
}
