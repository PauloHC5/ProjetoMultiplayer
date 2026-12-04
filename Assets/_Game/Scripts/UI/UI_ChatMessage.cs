using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Uma mensagem do chat: moldura com o ícone do player + balão com o texto.
/// Moldura e balão são sprites brancos, pintados com a cor do PlayerType.
/// Mensagens do player local ficam à direita (layout invertido e arte espelhada).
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

    /// <param name="maxWidth">Largura máxima disponível para o balão (≤ 0 usa só o maxBubbleWidth).</param>
    public void Setup(string nickname, string message, Sprite icon, Color color, bool isLocalPlayer, float maxWidth = -1f)
    {
        avatarFrame.color = color;
        bubbleBackground.color = color;

        playerIcon.sprite = icon;
        playerIcon.enabled = icon != null;

        // Nickname em cima da mensagem, na cor do player (o fundo do balão é a mesma cor, só que escura).
        bool hasNickname = !string.IsNullOrWhiteSpace(nickname);
        nicknameText.gameObject.SetActive(hasNickname);
        nicknameText.text = nickname;
        nicknameText.color = color;

        messageText.text = message;

        // Player local: avatar à direita e arte espelhada (a ponta do balão aponta pra direita).
        rootLayout.reverseArrangement = isLocalPlayer;
        rootLayout.childAlignment = isLocalPlayer ? TextAnchor.UpperRight : TextAnchor.UpperLeft;

        // Pivot do balão no lado do avatar: a animação de "aparecer" (UIPanelScaleAnimator) cresce a partir dele.
        var bubbleRect = (RectTransform)bubbleLayout.transform;
        bubbleRect.pivot = new Vector2(isLocalPlayer ? 1f : 0f, 0.5f);

        Vector3 flip = new Vector3(isLocalPlayer ? -1f : 1f, 1f, 1f);
        avatarFrame.rectTransform.localScale = flip;
        bubbleBackground.rectTransform.localScale = flip;

        bubbleLayout.padding.left = isLocalPlayer ? otherSidePadding : tailSidePadding;
        bubbleLayout.padding.right = isLocalPlayer ? tailSidePadding : otherSidePadding;

        // O balão cresce com o texto até o limite (UI_ChatBubbleSizer); acima disso o texto quebra linha.
        bubbleSizer.MaxBubbleWidth = maxWidth > 0f ? Mathf.Min(maxWidth, maxBubbleWidth) : maxBubbleWidth;

        LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
    }
}
