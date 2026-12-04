using UnityEngine;
using EzySlice;
using System.Collections;
using System.Collections.Generic;


public class SlideObject : MonoBehaviour
{
    public Transform startSlicePoint;
    public Transform endSlicePoint;
    public LayerMask sliceableLayer;
    public Material crossSectionMaterial;
    public float cutForce = 2000f;


    public AudioClip fruitCutSound;
    public AudioClip bombExplosionSound;


    public string bombTag = "Bomb";
    public string startButtonTag = "StartButton";
    public GameObject gameManager;

    private AudioSource audioSource;
    private AddressableEffects effects;

    // Liste des objets deja coupes recemment
    private HashSet<GameObject> recentlySliced = new HashSet<GameObject>();
    private float sliceCooldown = 0.15f; // 150 ms d'intervalle de securite

    private void Start()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        effects = AddressableEffects.ForScene(gameObject.scene);
        effects.EnsureLoaded();

        if (gameManager == null)
        {
            GameManager gmSearch = GameObject.FindAnyObjectByType<GameManager>();
            if (gmSearch != null)
                gameManager = gmSearch.gameObject;
        }
    }

    void FixedUpdate()
    {
        if (Physics.Linecast(startSlicePoint.position, endSlicePoint.position, out RaycastHit hit,
            sliceableLayer, QueryTriggerInteraction.Collide))
        {
            GameObject target = hit.collider.gameObject;
            if (target.GetComponentInParent<ReusableProjectile>() != null)
            {
                SliceObject(target, hit.point);
                return;
            }
            if (!recentlySliced.Contains(target))
            {
                StartCoroutine(RegisterSliceCooldown(target)); // Marque cet objet comme "deja coupe" pendant un court delai
                SliceObject(target, hit.point);
            }
        }
    }

    private IEnumerator RegisterSliceCooldown(GameObject obj)
    {
        recentlySliced.Add(obj);
        yield return new WaitForSeconds(sliceCooldown);
        recentlySliced.Remove(obj);
    }

    public void SliceObject(GameObject target)
    {
        if (target != null) SliceObject(target, target.transform.position);
    }

    private void SliceObject(GameObject target, Vector3 contactPoint)
    {

        
        if (target == null || !target.activeInHierarchy) return;
        if (effects == null) effects = AddressableEffects.ForScene(gameObject.scene);
        if (!effects.IsReady) { effects.EnsureLoaded(); return; }

        ReusableProjectile projectile = target.GetComponentInParent<ReusableProjectile>();
        if (projectile != null)
        {
            if (!projectile.InUse || projectile.IsResolved) return;
            target = projectile.gameObject;
        }

        PreviewScoreCounter previewScore = target.GetComponentInParent<PreviewScoreCounter>();
        if (previewScore != null && previewScore.TryReset(target)) return;

        VFXPreviewButton previewButton = target.GetComponentInParent<VFXPreviewButton>();
        if (previewButton != null)
        {
            previewButton.Cut(contactPoint, crossSectionMaterial);
            return;
        }

        GameManager gm = gameManager != null ? gameManager.GetComponent<GameManager>() : null;

        DifficultyChoice choice = target.GetComponentInParent<DifficultyChoice>();
        if (choice != null)
        {
            if (choice.IsAnimating) return;

            SlicedHull choiceHull = target.Slice(target.transform.position, Vector3.up, crossSectionMaterial);
            if (choiceHull != null)
            {
                AddPhysicsToSlice(choiceHull.CreateUpperHull(target, crossSectionMaterial),
                    Vector3.zero, Vector3.zero, choice.respawnDelay);
                AddPhysicsToSlice(choiceHull.CreateLowerHull(target, crossSectionMaterial),
                    Vector3.zero, Vector3.zero, choice.respawnDelay);
            }

            PlaySound(fruitCutSound);
            choice.SelectDifficulty();
            return;
        }

        // Fruit de démarrage
        if (target.CompareTag(startButtonTag))
        {
            if (gm != null)
                gm.StartGame();

            effects.PlayExplosion(target.transform.position, Quaternion.identity);

            PlaySound(fruitCutSound);
            Destroy(target);
            return;
        }

        // Bombe
        if (target.CompareTag(bombTag))
        {
            if (projectile != null && !projectile.TryResolve()) return;
            PlaySound(bombExplosionSound);

            effects.PlayExplosion(target.transform.position, Quaternion.identity);

            if (gm != null)
            {
                gm.AddScore(projectile != null ? projectile.ScoreValue : -3);
                gm.ResetFruitsOnBomb();
            }

            ReusableProjectile.ReturnOrDestroy(target);
            return;
        }

        // Fruit normal
        SlicedHull hull = target.Slice(target.transform.position, Vector3.up, crossSectionMaterial);
        if (hull == null) return;
        if (projectile != null && !projectile.TryResolve()) return;

        GameObject upperHull = hull.CreateUpperHull(target, crossSectionMaterial);
        GameObject lowerHull = hull.CreateLowerHull(target, crossSectionMaterial);

        Rigidbody originalRb = target.GetComponent<Rigidbody>();
        Vector3 originalVelocity = originalRb ? originalRb.linearVelocity : Vector3.zero;
        Vector3 originalAngularVelocity = originalRb ? originalRb.angularVelocity : Vector3.zero;

        AddPhysicsToSlice(upperHull, originalVelocity, originalAngularVelocity);
        AddPhysicsToSlice(lowerHull, originalVelocity, originalAngularVelocity);

        PlaySound(fruitCutSound);

        // Effet de jus de fruit
        effects.PlayFruit(contactPoint, Quaternion.identity,
            EffectPool.ReadColor(target.GetComponent<Renderer>()));


        if (gm != null)
            gm.AddScore(projectile != null ? projectile.ScoreValue : 1);

        ReusableProjectile.ReturnOrDestroy(target);
    }


    private void AddPhysicsToSlice(GameObject slicedObject, Vector3 inheritedVelocity, Vector3 inheritedAngularVelocity, float lifetime = 8f)
    {
        if (slicedObject == null) return;
        SliceFragment.Track(slicedObject);

        Rigidbody rb = slicedObject.AddComponent<Rigidbody>();
        SphereCollider sc = slicedObject.AddComponent<SphereCollider>();

        rb.linearVelocity = inheritedVelocity;
        rb.angularVelocity = inheritedAngularVelocity;
        rb.AddExplosionForce(cutForce, slicedObject.transform.position, 5f);
        rb.AddTorque(Random.insideUnitSphere * 3f, ForceMode.Impulse);
        Destroy(slicedObject, lifetime);
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip != null && audioSource != null)
            audioSource.PlayOneShot(clip);
    }
}
