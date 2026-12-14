using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Makes the chat bubble as wide as the text (plus padding), between a minimum and a maximum.
/// Above the maximum the text wraps and the bubble grows in height.
/// The calculation runs inside Unity's layout system, so it works even if the message
/// is created with the chat closed, and it's redone whenever the text changes.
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
        // TMP's preferredWidth = width of the text on a single line (no wrapping).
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
    // 0 (not -1) to override the Bubble's VerticalLayoutGroup flexibleWidth, which with
    // "Child Force Expand Width" on becomes 1 and makes the bubble take all the free space on the row.
    public float flexibleWidth => 0f;
    public float minHeight => minBubbleHeight;
    public float preferredHeight => -1f;   // height comes from the VerticalLayoutGroup (text + padding)
    public float flexibleHeight => 0f;
    public int layoutPriority => 2;        // above the VerticalLayoutGroup (0)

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
