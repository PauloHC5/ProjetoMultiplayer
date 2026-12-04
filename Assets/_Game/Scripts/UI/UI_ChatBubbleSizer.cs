using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Faz o balão do chat ter a largura do texto (mais o padding), entre um mínimo e um máximo.
/// Acima do máximo o texto quebra linha e o balão cresce na altura.
/// O cálculo roda dentro do sistema de layout do Unity, então funciona mesmo se a mensagem
/// for criada com o chat fechado, e é refeito sempre que o texto muda.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UI_ChatBubbleSizer : UIBehaviour, ILayoutElement
{
    [Tooltip("Textos dentro do balão (nickname, mensagem). A largura usa o maior deles.")]
    [SerializeField] private TextMeshProUGUI[] texts;
    [SerializeField] private HorizontalOrVerticalLayoutGroup layoutGroup;
    [SerializeField] private float minBubbleWidth = 44f;
    [SerializeField] private float minBubbleHeight = 44.8f;
    [SerializeField] private float maxBubbleWidth = 300f;

    private float _preferredWidth;

    public float MaxBubbleWidth
    {
        get => maxBubbleWidth;
        set
        {
            if (Mathf.Approximately(maxBubbleWidth, value)) return;
            maxBubbleWidth = value;
            SetDirty();
        }
    }

    public void CalculateLayoutInputHorizontal()
    {
        // preferredWidth do TMP = largura do texto numa linha só (sem quebra).
        float textWidth = 0f;
        if (texts != null)
        {
            foreach (var t in texts)
            {
                if (t != null && t.gameObject.activeSelf)
                    textWidth = Mathf.Max(textWidth, t.preferredWidth);
            }
        }
        float padding = layoutGroup != null ? layoutGroup.padding.horizontal : 0f;
        float max = Mathf.Max(minBubbleWidth, maxBubbleWidth);

        _preferredWidth = Mathf.Clamp(textWidth + padding, minBubbleWidth, max);
    }

    public void CalculateLayoutInputVertical() { }

    public float minWidth => -1f;
    public float preferredWidth => _preferredWidth;
    // 0 (e não -1) para sobrescrever o flexibleWidth do VerticalLayoutGroup do Bubble, que com
    // "Child Force Expand Width" ligado vira 1 e faz o balão ocupar todo o espaço livre da linha.
    public float flexibleWidth => 0f;
    public float minHeight => minBubbleHeight;
    public float preferredHeight => -1f;   // altura vem do VerticalLayoutGroup (texto + padding)
    public float flexibleHeight => 0f;
    public int layoutPriority => 2;        // acima do VerticalLayoutGroup (0)

    public void SetDirty()
    {
        if (!IsActive()) return;
        LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        SetDirty();
    }

    protected override void OnDisable()
    {
        SetDirty();
        base.OnDisable();
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        SetDirty();
    }
#endif
}
