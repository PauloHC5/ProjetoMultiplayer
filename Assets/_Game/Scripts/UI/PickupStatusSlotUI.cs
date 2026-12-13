using UnityEngine;
using UnityEngine.UI;

// Slot de status de um pickup: ícone + barra de duração embaixo.
// Não tem métodos de ciclo de vida (Update etc.) e fica com enabled = false no prefab:
// quem atualiza o slot é o PickupIconRoutine do PlayerCharacter, chamando os métodos abaixo.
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

    // progress: 1 = duração cheia (verde), 0 = acabou (vermelho).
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
