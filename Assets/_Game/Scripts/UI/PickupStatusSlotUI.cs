using UnityEngine;
using UnityEngine.UI;

// Status slot for a pickup: icon + duration bar underneath.
// Has no lifecycle methods (Update etc.) and stays with enabled = false on the prefab:
// the slot is updated by PlayerCharacter's PickupIconRoutine, calling the methods below.
public class PickupStatusSlotUI : MonoBehaviour
{
    [SerializeField] private Image icon;
    [SerializeField] private GameObject durationBar;
    [SerializeField] private Image durationFill;
    [SerializeField] private Color fullDurationColor = new Color(0.3f, 0.9f, 0.35f, 1f);
    [SerializeField] private Color emptyDurationColor = new Color(0.9f, 0.2f, 0.2f, 1f);

    public void SetSprite(Sprite sprite)
    {
        icon.sprite = sprite;
    }

    // progress: 1 = full duration (green), 0 = finished (red).
    public void SetProgress(float progress)
    {
        progress = Mathf.Clamp01(progress);
        durationFill.fillAmount = progress;
        durationFill.color = Color.Lerp(emptyDurationColor, fullDurationColor, progress);
    }

    public void SetIconAlpha(float alpha)
    {
        Color color = icon.color;
        color.a = alpha;
        icon.color = color;
    }

    public void SetBarVisible(bool visible)
    {
        durationBar.SetActive(visible);
    }
}
