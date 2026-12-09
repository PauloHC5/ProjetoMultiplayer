using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Keeps a Screen Space - Camera canvas bound to Camera.main.
/// Needed for canvases that live in prefabs (they can't reference a scene camera)
/// or that persist across scene loads.
/// </summary>
[RequireComponent(typeof(Canvas))]
[DisallowMultipleComponent]
public class CanvasCameraBinder : MonoBehaviour
{
    private Canvas _canvas;

    private void Awake()
    {
        _canvas = GetComponent<Canvas>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        Bind();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Bind();

    private void LateUpdate()
    {
        // Covers the camera being destroyed/replaced at any other moment.
        if (_canvas.worldCamera == null) Bind();
    }

    private void Bind()
    {
        if (_canvas.renderMode != RenderMode.ScreenSpaceCamera) return;

        Camera cam = Camera.main;
        if (cam != null && _canvas.worldCamera != cam)
            _canvas.worldCamera = cam;
    }
}
