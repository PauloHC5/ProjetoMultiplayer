using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A chat message: frame with the player's icon + bubble with the text.
/// Frame and bubble are white sprites, tinted with the PlayerType's color.
/// Messages from the local player go on the right (reversed layout and mirrored art).
/// </summary>
public class UI_ChatMessage : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private HorizontalLayoutGroup rootLayout;
    [SerializeField] private Image avatarFrame;
    [SerializeField] private Image playerIcon;
    [SerializeField] private VerticalLayoutGroup bubbleLayout;
    [SerializeField] private UI_ChatBubbleSizer bubbleSizer;
    [SerializeField] private Image bubbleBackground;
    [SerializeField] private TextMeshProUGUI nicknameText;
    [SerializeField] private TextMeshProUGUI messageText;

    [Header("Layout")]
    [Tooltip("Largura máxima do balão (o UI_Chat também limita pela largura disponível no chat).")]
    [SerializeField] private float maxBubbleWidth = 300f;
    [Tooltip("Padding do texto no lado da 'ponta' do balão (precisa ser maior por causa da ponta).")]
    [SerializeField] private int tailSidePadding = 14;
    [SerializeField] private int otherSidePadding = 10;

    /// <param name="maxWidth">Maximum width available for the bubble (≤ 0 uses only maxBubbleWidth).</param>
    public void Setup(string nickname, string message, Sprite icon, Color color, bool isLocalPlayer, float maxWidth = -1f)
    {
        avatarFrame.color = color;
        bubbleBackground.color = color;

        playerIcon.sprite = icon;
        playerIcon.enabled = icon != null;

        // Nickname above the message, in the player's color (the bubble background is the same color, just darker).
        bool hasNickname = !string.IsNullOrWhiteSpace(nickname);
        nicknameText.gameObject.SetActive(hasNickname);
        nicknameText.text = nickname;
        nicknameText.color = color;

        messageText.text = message;

        // Local player: avatar on the right and mirrored art (the bubble's tail points right).
        rootLayout.reverseArrangement = isLocalPlayer;
        rootLayout.childAlignment = isLocalPlayer ? TextAnchor.UpperRight : TextAnchor.UpperLeft;

        // Bubble pivot on the avatar side: the "appear" animation (UIPanelScaleAnimator) grows from it.
        var bubbleRect = (RectTransform)bubbleLayout.transform;
        bubbleRect.pivot = new Vector2(isLocalPlayer ? 1f : 0f, 0.5f);

        Vector3 flip = new Vector3(isLocalPlayer ? -1f : 1f, 1f, 1f);
        avatarFrame.rectTransform.localScale = flip;
        bubbleBackground.rectTransform.localScale = flip;

        bubbleLayout.padding.left = isLocalPlayer ? otherSidePadding : tailSidePadding;
        bubbleLayout.padding.right = isLocalPlayer ? tailSidePadding : otherSidePadding;

        // The bubble grows with the text up to the limit (UI_ChatBubbleSizer); beyond that the text wraps.
        bubbleSizer.MaxBubbleWidth = maxWidth > 0f ? Mathf.Min(maxWidth, maxBubbleWidth) : maxBubbleWidth;

        LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
    }
}
