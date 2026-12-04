using System.Collections.Generic;
using UnityEngine;

public sealed class ReusableEffect : MonoBehaviour
{
    public EffectPool Owner { get; private set; }
    public GameObject Prefab { get; private set; }
    public bool InUse { get; private set; }
    public IReadOnlyList<ParticleSystem> Systems => systems;

    private ParticleSystem[] systems;
    private ParticleSystem[] roots;
    private ParticleSystem.MinMaxGradient[] colors;
    private bool[] autoSeeds;
    private uint[] seeds;
    private Vector3 initialScale;

    public bool IsAlive
    {
        get
        {
            foreach (var system in systems)
                if (system != null && system.gameObject.activeInHierarchy && system.IsAlive(false)) return true;
            return false;
        }
    }

    public void Initialize(EffectPool owner, GameObject prefab)
    {
        Owner = owner;
        Prefab = prefab;
        initialScale = transform.localScale;
        systems = GetComponentsInChildren<ParticleSystem>(true);
        colors = new ParticleSystem.MinMaxGradient[systems.Length];
        autoSeeds = new bool[systems.Length];
        seeds = new uint[systems.Length];
        var topLevel = new List<ParticleSystem>();
        for (int i = 0; i < systems.Length; i++)
        {
            var system = systems[i];
            var main = system.main;
            colors[i] = main.startColor;
            autoSeeds[i] = system.useAutoRandomSeed;
            seeds[i] = system.randomSeed;
            main.playOnAwake = false;
            main.stopAction = ParticleSystemStopAction.None;
            Transform parent = system.transform.parent;
            if (system.transform == transform || parent == null || parent.GetComponentInParent<ParticleSystem>() == null)
                topLevel.Add(system);
        }
        roots = topLevel.ToArray();
        Clear();
    }

    public void BeginUse(Vector3 position, Quaternion rotation, Color? color = null, uint? randomSeed = null)
    {
        Clear();
        transform.SetParent(Owner.transform, false);
        transform.SetPositionAndRotation(position, rotation);
        transform.localScale = initialScale;
        for (int i = 0; i < systems.Length; i++)
        {
            var system = systems[i];
            var main = system.main;
            main.startColor = color.HasValue && system.transform == transform
                ? new ParticleSystem.MinMaxGradient(color.Value) : colors[i];
            main.stopAction = ParticleSystemStopAction.None;
            system.useAutoRandomSeed = randomSeed.HasValue ? false : autoSeeds[i];
            if (randomSeed.HasValue || !autoSeeds[i]) system.randomSeed = randomSeed.HasValue ? randomSeed.Value + (uint)i : seeds[i];
        }
        InUse = true;
        gameObject.SetActive(true);
        foreach (var system in systems) system.Simulate(0, false, true, true);
        foreach (var system in roots) system.Play(true);
    }

    public void Simulate(float seconds)
    {
        foreach (var system in roots) system.Simulate(seconds, true, true, true);
    }

    public void EndUse()
    {
        InUse = false;
        Clear();
        gameObject.SetActive(false);
    }

    private void Clear()
    {
        StopAllCoroutines();
        foreach (var system in systems)
            if (system != null) system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
