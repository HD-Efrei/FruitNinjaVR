using System.Collections;
using System.Collections.Generic;
using EzySlice;
using UnityEngine;

public class VFXPreviewButton : MonoBehaviour
{
    public Transform spawnPoint;
    public Transform visual;
    [Min(0.1f)] public float respawnDelay = 1f;
    public PreviewScoreCounter scoreCounter;
    public ReusableProjectile.ProjectileKind projectileKind;

    public bool IsCutting { get; private set; }
    private AddressableEffects effects;

    private void Start()
    {
        effects = AddressableEffects.ForScene(gameObject.scene);
        effects.EnsureLoaded();
    }

    public void Cut(Vector3 contactPoint, Material cutMaterial)
    {
        if (IsCutting || visual == null) return;
        if (effects == null) effects = AddressableEffects.ForScene(gameObject.scene);
        if (!effects.IsReady) { effects.EnsureLoaded(); return; }

        MeshFilter[] meshes = visual.GetComponentsInChildren<MeshFilter>();
        if (meshes.Length == 0) return;
        Bounds bounds = meshes[0].GetComponent<Renderer>().bounds;
        foreach (var mesh in meshes)
            bounds.Encapsulate(mesh.GetComponent<Renderer>().bounds);

        var pieces = new List<GameObject>();
        bool meshWasCut = false;
        foreach (var mesh in meshes)
        {
            SlicedHull hull = mesh.gameObject.Slice(bounds.center, Vector3.up, cutMaterial);
            if (hull != null)
            {
                foreach (var piece in new[] {
                    hull.CreateUpperHull(mesh.gameObject, cutMaterial),
                    hull.CreateLowerHull(mesh.gameObject, cutMaterial) })
                {
                    if (piece == null) continue;
                    SliceFragment.Track(piece);
                    piece.transform.SetPositionAndRotation(mesh.transform.position, mesh.transform.rotation);
                    piece.transform.localScale = mesh.transform.lossyScale;
                    pieces.Add(piece);
                }
                meshWasCut = true;
            }
            else
            {
                var part = new GameObject("Morceau VFX");
                part.transform.SetPositionAndRotation(mesh.transform.position, mesh.transform.rotation);
                part.transform.localScale = mesh.transform.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = mesh.GetComponent<Renderer>().sharedMaterials;
                pieces.Add(part);
            }
        }

        if (!meshWasCut)
        {
            foreach (var piece in pieces) Destroy(piece);
            return;
        }

        IsCutting = true;
        if (scoreCounter != null) scoreCounter.RegisterCut(projectileKind);
        visual.gameObject.SetActive(false);
        foreach (var piece in pieces)
        {
            if (piece == null) continue;
            piece.name = "Morceau VFX";
            piece.AddComponent<BoxCollider>();
            Rigidbody body = piece.AddComponent<Rigidbody>();
            body.linearVelocity = (piece.GetComponent<Renderer>().bounds.center - bounds.center).normalized * 0.8f;
            body.angularVelocity = Random.insideUnitSphere * 2f;
            Destroy(piece, respawnDelay);
        }

        Transform point = spawnPoint != null ? spawnPoint : transform;
        Vector3 position = spawnPoint != null ? point.position : contactPoint;
        if (projectileKind == ReusableProjectile.ProjectileKind.Bomb)
            effects.PlayExplosion(position, point.rotation);
        else effects.PlayFruit(position, point.rotation, EffectPool.ReadColor(meshes[0].GetComponent<Renderer>()));
        StartCoroutine(Reappear());
    }

    private IEnumerator Reappear()
    {
        yield return new WaitForSeconds(respawnDelay);
        visual.gameObject.SetActive(true);
        IsCutting = false;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (visual != null) visual.gameObject.SetActive(true);
        IsCutting = false;
    }
}
