using UnityEngine;

public sealed class SliceFragment : MonoBehaviour
{
    private Mesh generatedMesh;

    public static void Track(GameObject fragment)
    {
        if (fragment == null) return;
        var owner = fragment.AddComponent<SliceFragment>();
        owner.generatedMesh = fragment.GetComponent<MeshFilter>().sharedMesh;
    }

    private void OnDestroy()
    {
        if (generatedMesh != null) Destroy(generatedMesh);
    }
}
