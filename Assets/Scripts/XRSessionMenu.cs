using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

public sealed class XRSessionMenu : MonoBehaviour
{
    private GameObject panel;

    public void Show(Action resume, Action keyboard, Action quit)
    {
        Hide();
        Camera camera = Camera.main;
        if (camera == null) return;
        var system = EventSystem.current;
        if (system == null) system = new GameObject("EventSystem VR", typeof(EventSystem)).GetComponent<EventSystem>();
        if (system.GetComponent<XRUIInputModule>() == null)
        {
            foreach (var module in system.GetComponents<BaseInputModule>()) module.enabled = false;
            system.gameObject.AddComponent<XRUIInputModule>();
        }
        panel = new GameObject("Parametres VR", typeof(RectTransform), typeof(Canvas), typeof(TrackedDeviceGraphicRaycaster));
        panel.transform.SetParent(transform, false);
        panel.transform.SetPositionAndRotation(camera.transform.position + camera.transform.forward * 1.25f, camera.transform.rotation);
        panel.transform.localScale = Vector3.one * 0.0016f;
        var canvas = panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        panel.GetComponent<RectTransform>().sizeDelta = new Vector2(700, 460);
        var background = panel.AddComponent<Image>();
        background.color = new Color(0.025f, 0.04f, 0.06f, 0.97f);
        AddText(panel.transform, "Fruit Ninja VR", 155, 42);
        AddText(panel.transform, "Parametres", 95, 30);
        AddButton("Reprendre", 20, resume);
        if (keyboard != null) AddButton("Clavier / souris", -70, keyboard);
        AddButton("Quitter le jeu", keyboard != null ? -160 : -80, quit);
    }

    public void Hide()
    {
        if (panel != null) { panel.SetActive(false); Destroy(panel); panel = null; }
    }

    private void AddButton(string caption, float y, Action action)
    {
        var button = new GameObject(caption, typeof(RectTransform), typeof(Image), typeof(Button));
        button.transform.SetParent(panel.transform, false);
        var rect = button.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(590, 72);
        rect.anchoredPosition = new Vector2(0, y);
        button.GetComponent<Image>().color = new Color(0.12f, 0.32f, 0.48f);
        button.GetComponent<Button>().onClick.AddListener(() => action());
        var text = AddText(button.transform, caption, 0, 30);
        text.rectTransform.sizeDelta = rect.sizeDelta;
    }

    private static Text AddText(Transform parent, string value, float y, int size)
    {
        var go = new GameObject(value, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = value;
        text.fontSize = size;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        text.rectTransform.sizeDelta = new Vector2(650, 60);
        text.rectTransform.anchoredPosition = new Vector2(0, y);
        return text;
    }

    private void OnDestroy() => Hide();
}
