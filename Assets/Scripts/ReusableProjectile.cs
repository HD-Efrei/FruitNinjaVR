using UnityEngine;

public sealed class ReusableProjectile : MonoBehaviour
{
    public enum ProjectileKind { Fruit, BonusFruit, Bomb }

    public ProjectilePool Owner { get; private set; }
    public ProjectileKind Kind { get; private set; }
    public int ScoreValue { get; private set; }
    public bool InUse { get; private set; }
    public bool IsResolved { get; private set; }
    public Rigidbody Body { get; private set; }
    public float RemainingLifetime => Mathf.Max(0f, expiresAt - Time.time);

    private float expiresAt;
    private Bounds? playArea;
    private Vector3 initialScale;
    private string initialTag;
    private int initialLayer;
    private Collider[] colliders;
    private bool[] colliderStates;
    private Renderer[] renderers;
    private bool[] rendererStates;
    private Material[][] materials;
    private bool initialKinematic, initialGravity, initialCollisions;

    public void Initialize(ProjectilePool owner)
    {
        Owner = owner;
        initialScale = transform.localScale;
        initialTag = gameObject.tag;
        initialLayer = gameObject.layer;
        Body = GetComponent<Rigidbody>();
        if (Body != null)
        {
            initialKinematic = Body.isKinematic;
            initialGravity = Body.useGravity;
            initialCollisions = Body.detectCollisions;
        }

        colliders = GetComponentsInChildren<Collider>(true);
        colliderStates = new bool[colliders.Length];
        for (int i = 0; i < colliders.Length; i++)
            colliderStates[i] = colliders[i].enabled;

        renderers = GetComponentsInChildren<Renderer>(true);
        rendererStates = new bool[renderers.Length];
        materials = new Material[renderers.Length][];
        for (int i = 0; i < renderers.Length; i++)
        {
            rendererStates[i] = renderers[i].enabled;
            materials[i] = renderers[i].sharedMaterials;
        }
    }

    public void BeginUse(Vector3 position, Quaternion rotation, ProjectileKind kind, float lifetime,
        int bonusPoints = 5, Bounds? area = null)
    {
        transform.SetParent(Owner.transform, false);
        transform.SetPositionAndRotation(position, rotation);
        transform.localScale = initialScale;
        gameObject.tag = initialTag;
        gameObject.layer = initialLayer;

        for (int i = 0; i < colliders.Length; i++)
        {
            colliders[i].enabled = colliderStates[i];
            // Detectables par les sabres, sans pousser les autres objets.
            colliders[i].isTrigger = true;
        }
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = rendererStates[i];
            renderers[i].sharedMaterials = materials[i];
            renderers[i].SetPropertyBlock(null);
        }

        if (Body != null)
        {
            Body.isKinematic = initialKinematic;
            Body.useGravity = initialGravity;
            Body.detectCollisions = initialCollisions;
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.position = position;
            Body.rotation = rotation;
        }

        Kind = kind;
        ScoreValue = GetScoreValue(kind, bonusPoints);
        IsResolved = false;
        expiresAt = Time.time + lifetime;
        playArea = area;
        InUse = true;
        gameObject.SetActive(true);
        if (Body != null && !Body.isKinematic)
            Body.WakeUp();
    }

    private void Update()
    {
        Vector3 position = Body != null ? Body.position : transform.position;
        if (InUse && (Time.time >= expiresAt || (playArea.HasValue && !playArea.Value.Contains(position))))
            ReturnToPool();
    }

    public static int GetScoreValue(ProjectileKind kind, int bonusPoints = 5)
    {
        return kind == ProjectileKind.Bomb ? -3
            : kind == ProjectileKind.BonusFruit ? Mathf.Max(2, bonusPoints) : 1;
    }

    public bool TryResolve()
    {
        if (!InUse || IsResolved)
            return false;
        IsResolved = true;
        return true;
    }

    public void ReturnToPool()
    {
        if (Owner != null)
            Owner.Release(this);
    }

    public void EndUse()
    {
        InUse = false;
        IsResolved = true;
        if (Body != null && !Body.isKinematic)
        {
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Body.Sleep();
        }
        gameObject.SetActive(false);
    }

    public static void ReturnOrDestroy(GameObject target)
    {
        ReusableProjectile projectile = target.GetComponentInParent<ReusableProjectile>();
        if (projectile != null)
            projectile.ReturnToPool();
        else
            Destroy(target);
    }
}
