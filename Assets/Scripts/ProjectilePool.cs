using System.Collections.Generic;
using UnityEngine;

public sealed class ProjectilePool : MonoBehaviour
{
    private readonly Stack<ReusableProjectile> available = new Stack<ReusableProjectile>();
    private readonly List<ReusableProjectile> active = new List<ReusableProjectile>();
    private GameObject prefab;
    private Transform storage;

    public int CreatedCount { get; private set; }
    public int ReusedCount { get; private set; }
    public int ActiveCount => active.Count;
    public int InactiveCount => available.Count;
    public float SpawnRadius { get; private set; }
    public IReadOnlyList<ReusableProjectile> ActiveProjectiles => active;

    public void Initialize(GameObject source)
    {
        prefab = source;
        SpawnRadius = 0.1f;
        foreach (var sphere in source.GetComponentsInChildren<SphereCollider>(true))
        {
            Vector3 scale = sphere.transform.lossyScale;
            float radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            float offset = Vector3.Distance(source.transform.position, sphere.transform.TransformPoint(sphere.center));
            SpawnRadius = Mathf.Max(SpawnRadius, radius + offset);
        }
        var inactiveObjects = new GameObject("Inactive");
        inactiveObjects.transform.SetParent(transform, false);
        inactiveObjects.SetActive(false);
        storage = inactiveObjects.transform;
    }

    public ReusableProjectile Spawn(Vector3 position, Quaternion rotation,
        ReusableProjectile.ProjectileKind kind, float lifetime, int bonusPoints = 5,
        Bounds? playArea = null, bool allowCreate = true)
    {
        ReusableProjectile projectile = null;
        while (available.Count > 0 && projectile == null)
            projectile = available.Pop();

        if (projectile == null)
        {
            if (!allowCreate) return null;
            projectile = CreateInstance();
        }
        else
        {
            ReusedCount++;
        }

        projectile.BeginUse(position, rotation, kind, lifetime, bonusPoints, playArea);
        active.Add(projectile);
        return projectile;
    }

    public void Prewarm(int count)
    {
        while (CreatedCount < count)
            available.Push(CreateInstance());
    }

    private ReusableProjectile CreateInstance()
    {
        GameObject instance = Instantiate(prefab, storage);
        instance.SetActive(false);
        ReusableProjectile projectile = instance.AddComponent<ReusableProjectile>();
        projectile.Initialize(this);
        CreatedCount++;
        return projectile;
    }

    public void Release(ReusableProjectile projectile)
    {
        if (projectile == null || projectile.Owner != this || !projectile.InUse)
            return;

        projectile.EndUse();
        projectile.transform.SetParent(storage, false);
        available.Push(projectile);
        active.Remove(projectile);
    }
}
