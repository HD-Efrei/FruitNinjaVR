using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class FruitSpawnerManager : MonoBehaviour
{
    [Header("Spawners")]
    public Transform[] spawners;

    [Header("Objets a lancer")]
    public GameObject[] fruitPrefabs;
    public GameObject bombPrefab;
    public GameObject goldenFruitPrefab;

    [Header("Stock initial")]
    [Min(1)] public int initialFruitStock = 3;
    [Min(1)] public int initialBombStock = 5;

    [Header("Score")]
    [Min(2)] public int bonusFruitPoints = 5;


    [Header("Parametres de spawn")]
    [Range(0f, 1f)]
    public float bombSpawnChance = 0.15f;
    public float spawnInterval = 1.5f;
    public float launchForce = 4f;
    public float minRandomDelay = 0.3f;
    [Min(0.1f)] public float spawnDensity = 2f;
    [Min(0.1f)] public float projectileLifetime = 1.5f;

    [Header("Zone de jeu")]
    public Vector3 playAreaSize = new Vector3(5f, 4f, 4f);

    [Header("Trajectoires")]
    [Min(0f)] public float minimumSpacing = 0.4f;
    [Range(0.1f, 1f)] public float verticalSpeedScale = 0.75f;
    [Min(0f)] public float sidewaysSpeed = 0.6f;
    [Range(1f, 2f)] public float horizontalSpread = 1.2f;

    private bool spawningActive = false;
    private float spawningStartedAt;
    private float spawningDuration = 60f;
    private int lastSpawnerIndex = -1;
    private float lastSpawnTime;
    private GameObject pendingPrefab;
    private ReusableProjectile.ProjectileKind pendingKind;
    private readonly Dictionary<GameObject, ProjectilePool> pools = new Dictionary<GameObject, ProjectilePool>();

    public float SpawnMultiplier
    {
        get
        {
            if (!spawningActive) return 1f;

            float elapsed = Time.time - spawningStartedAt;
            if (elapsed >= spawningDuration * 2f / 3f) return 2f;
            if (elapsed >= spawningDuration / 3f) return 1.5f;
            return 1f;
        }
    }

    private float SpawnRate => SpawnMultiplier * Mathf.Max(0.1f, spawnDensity);

    private void Awake()
    {
        PreparePools();
    }

    private void PreparePools()
    {
        if (fruitPrefabs != null)
            foreach (GameObject prefab in fruitPrefabs)
                if (prefab != null) GetPool(prefab).Prewarm(Mathf.Max(1, initialFruitStock));
        if (goldenFruitPrefab != null)
            GetPool(goldenFruitPrefab).Prewarm(Mathf.Max(1, initialFruitStock));
        if (bombPrefab != null)
            GetPool(bombPrefab).Prewarm(Mathf.Max(1, initialBombStock));
    }

    private IEnumerator SpawnRoutine()
    {
        while (spawningActive)
        {
            yield return new WaitForSeconds(
                (spawnInterval + Random.Range(-minRandomDelay, minRandomDelay)) / SpawnRate);

            // Choisit combien d’objets spawnent cette fois (1 à 3)
            int objectsToSpawn = Random.Range(1, 4); // 1, 2 ou 3
            for (int i = 0; i < objectsToSpawn; i++)
            {
                while (spawningActive && !SpawnRandomObject())
                    yield return new WaitForSeconds(0.05f);
                yield return new WaitForSeconds(0.2f / SpawnRate);
            }
        }
    }

    private bool SpawnRandomObject()
    {
        if (spawners.Length == 0) return true;

        if (pendingPrefab == null)
            pendingPrefab = ChoosePrefab(out pendingKind);
        if (pendingPrefab == null) return true;

        ProjectilePool pool = GetPool(pendingPrefab);
        if (!TryFindLaunch(pool.SpawnRadius, out Vector3 position, out Vector3 velocity, out int index))
            return false;

        ReusableProjectile projectile = pool.Spawn(position, Quaternion.identity, pendingKind,
            projectileLifetime, bonusFruitPoints,
            new Bounds(GetSpawnCenter() + Vector3.up, Vector3.Max(playAreaSize, Vector3.one * 0.1f)), false);
        if (projectile == null) return false;
        Rigidbody rb = projectile.Body;
        if (rb != null)
        {
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.linearVelocity = velocity;
            rb.angularVelocity = Random.onUnitSphere * Random.Range(2f, 4f);
        }
        lastSpawnerIndex = index;
        lastSpawnTime = Time.time;
        pendingPrefab = null;
        return true;
    }

    private GameObject ChoosePrefab(out ReusableProjectile.ProjectileKind kind)
    {
        kind = ReusableProjectile.ProjectileKind.Fruit;
        if (bombPrefab != null && Random.value < bombSpawnChance)
        {
            kind = ReusableProjectile.ProjectileKind.Bomb;
            return bombPrefab;
        }
        if (Random.value < 0.10f && goldenFruitPrefab != null)
        {
            kind = ReusableProjectile.ProjectileKind.BonusFruit;
            return goldenFruitPrefab;
        }
        return fruitPrefabs.Length > 0 ? fruitPrefabs[Random.Range(0, fruitPrefabs.Length)] : null;
    }

    private Vector3 GetSpawnCenter()
    {
        Vector3 center = Vector3.zero;
        int count = 0;
        foreach (Transform point in spawners)
        {
            if (point == null) continue;
            center += point.position;
            count++;
        }
        return count > 0 ? center / count : transform.position;
    }

    private bool TryFindLaunch(float radius, out Vector3 position, out Vector3 velocity, out int index)
    {
        Vector3 center = GetSpawnCenter();
        int first = Random.Range(0, spawners.Length);
        for (int attempt = 0; attempt < spawners.Length * 3; attempt++)
        {
            index = (first + attempt) % spawners.Length;
            Transform point = spawners[index];
            if (point == null || (index == lastSpawnerIndex && Time.time - lastSpawnTime < 0.25f))
                continue;

            Vector3 right = Vector3.ProjectOnPlane(point.right, Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            float side = Vector3.Dot(point.position - center, right);
            position = point.position + Vector3.up * 0.5f
                + right * (side * (horizontalSpread - 1f) + Random.Range(-0.04f, 0.04f));
            float direction = Mathf.Abs(side) > 0.05f ? Mathf.Sign(side) : (Random.value < 0.5f ? -1f : 1f);
            velocity = Vector3.up * (launchForce * verticalSpeedScale * Random.Range(0.95f, 1.05f))
                + right * (direction * sidewaysSpeed * Random.Range(0.5f, 1f))
                + forward * Random.Range(-0.08f, 0.08f);

            if (HasClearTrajectory(position, velocity, radius))
                return true;
        }

        position = velocity = Vector3.zero;
        index = -1;
        return false;
    }

    private bool HasClearTrajectory(Vector3 position, Vector3 velocity, float radius)
    {
        foreach (ProjectilePool pool in pools.Values)
        {
            var active = pool.ActiveProjectiles;
            for (int i = 0; i < active.Count; i++)
            {
                ReusableProjectile other = active[i];
                if (other == null || !other.InUse || other.Body == null) continue;

                Vector3 relativePosition = position - other.Body.position;
                Vector3 relativeVelocity = velocity - other.Body.linearVelocity;
                float horizon = Mathf.Min(projectileLifetime, other.RemainingLifetime);
                // Sous la meme gravite, le mouvement relatif reste lineaire.
                float closestTime = relativeVelocity.sqrMagnitude > 0.0001f
                    ? Mathf.Clamp(-Vector3.Dot(relativePosition, relativeVelocity) / relativeVelocity.sqrMagnitude, 0f, horizon)
                    : 0f;
                float spacing = Mathf.Max(minimumSpacing, radius + pool.SpawnRadius + 0.04f);
                if ((relativePosition + relativeVelocity * closestTime).sqrMagnitude < spacing * spacing)
                    return false;
            }
        }
        return true;
    }

    private ProjectilePool GetPool(GameObject prefab)
    {
        if (!pools.TryGetValue(prefab, out ProjectilePool pool))
        {
            var container = new GameObject("Pool_" + prefab.name);
            container.transform.SetParent(transform, false);
            pool = container.AddComponent<ProjectilePool>();
            pool.Initialize(prefab);
            pools.Add(prefab, pool);
        }
        return pool;
    }

    public void StartSpawning(float duration = 60f)
    {
        if (!spawningActive)
        {
            PreparePools();
            spawningStartedAt = Time.time;
            spawningDuration = Mathf.Max(0.1f, duration);
            lastSpawnerIndex = -1;
            pendingPrefab = null;
            spawningActive = true;
            StartCoroutine(SpawnRoutine());
        }
    }

    public void StopSpawning()
    {
        spawningActive = false;
        pendingPrefab = null;
        StopAllCoroutines();
    }
}
