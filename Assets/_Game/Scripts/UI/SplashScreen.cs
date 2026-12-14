using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Splash shown before the main menu: fades the content in, holds it, fades it out
/// and then loads the menu through GameManager (same transition as every other scene change).
/// Any key, click or touch skips straight to the fade out.
/// </summary>
public class SplashScreen : MonoBehaviour
{
    [SerializeField] private CanvasGroup content;
    [SerializeField] private float initialDelay = 0.3f;
    [SerializeField] private float fadeInDuration = 1.0f;
    [SerializeField] private float holdDuration = 2.0f;
    [SerializeField] private float fadeOutDuration = 0.8f;
    [SerializeField] private bool allowSkip = true;

    private bool _skipRequested;

    private void Start()
    {
        if (content != null) content.alpha = 0f;
        StartCoroutine(Run());
    }

    private void Update()
    {
        if (allowSkip && !_skipRequested && AnyInputPressed())
            _skipRequested = true;
    }

    private IEnumerator Run()
    {
        yield return Wait(initialDelay);
        yield return Fade(0f, 1f, fadeInDuration);
        yield return Wait(holdDuration);
        yield return Fade(content != null ? content.alpha : 1f, 0f, fadeOutDuration, ignoreSkip: true);

        GameManager.Instance.LoadScene(GameManager.Instance.mainMenuSceneName);
    }

    private IEnumerator Wait(float duration)
    {
        for (float t = 0f; t < duration && !_skipRequested; t += Time.unscaledDeltaTime)
            yield return null;
    }

    private IEnumerator Fade(float from, float to, float duration, bool ignoreSkip = false)
    {
        if (content == null) yield break;

        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            if (_skipRequested && !ignoreSkip) yield break;
            content.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }

        content.alpha = to;
    }

    private static bool AnyInputPressed()
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;

        if (Gamepad.current != null)
        {
            foreach (var control in Gamepad.current.allControls)
                if (control is UnityEngine.InputSystem.Controls.ButtonControl button && button.wasPressedThisFrame)
                    return true;
        }

        return false;
    }
}
