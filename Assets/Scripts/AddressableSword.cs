using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.AsyncOperations;

public sealed class AddressableSword : MonoBehaviour
{
    private AsyncOperationHandle<GameObject> handle;
    private GameObject instance;
    public bool IsReady => instance != null;
    public string Error { get; private set; }
    public GameObject Instance => instance;

    public static string Address(bool quest) => "Weapons/" + (quest ? "Quest" : "PCVR") + "/Sabre";

    private void Start()
    {
        string address = Address(Application.platform == RuntimePlatform.Android);
        handle = Addressables.LoadAssetAsync<GameObject>(address);
        handle.Completed += OnLoaded;
    }

    private void OnLoaded(AsyncOperationHandle<GameObject> operation)
    {
        if (operation.Status != AsyncOperationStatus.Succeeded)
        {
            Error = operation.OperationException?.Message ?? "Prefab de sabre absent.";
            Debug.LogError("SWORD_ADDRESSABLES_ERROR : " + Error);
            Addressables.Release(handle);
            handle = default;
            return;
        }
        instance = Instantiate(operation.Result, transform, false);
        instance.name = operation.Result.name;
        Debug.Log("SWORD_ADDRESSABLES_READY variant=" +
            (Application.platform == RuntimePlatform.Android ? "Quest" : "PCVR") + " prefab=" + instance.name);
    }

    private void OnDestroy()
    {
        if (!handle.IsValid()) return;
        handle.Completed -= OnLoaded;
        if (instance != null) Destroy(instance);
        var release = new ReleaseAfterDestruction(instance, handle);
        handle = default;
        if (instance == null) release.Update(0);
        else Addressables.ResourceManager.AddUpdateReceiver(release);
    }

    private sealed class ReleaseAfterDestruction : IUpdateReceiver
    {
        private readonly GameObject clone;
        private readonly AsyncOperationHandle<GameObject> asset;
        public ReleaseAfterDestruction(GameObject clone, AsyncOperationHandle<GameObject> asset)
        {
            this.clone = clone;
            this.asset = asset;
        }
        public void Update(float unscaledDeltaTime)
        {
            if (clone != null) return;
            Addressables.ResourceManager.RemoveUpdateReciever(this);
            if (asset.IsValid()) Addressables.Release(asset);
        }
    }
}
