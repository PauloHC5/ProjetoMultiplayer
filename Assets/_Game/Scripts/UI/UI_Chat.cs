using System;
using System.Collections;
using _Game.Scripts;
using AYellowpaper.SerializedCollections;
using Photon.Pun;
using Photon.Realtime;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class UI_Chat : MonoBehaviourPunCallbacks
{
    [Serializable]
    private struct RoomChat
    {
        public GameObject chatObj;
        public ScrollRect chatScrollRect;
        public RectTransform chatContent;
        public TMP_InputField chatInputField;
        public TextMeshProUGUI roomNameText;
        public TextMeshProUGUI playersCountText;

    }

    [Header("Room Chat UI Elements")]
    [SerializeField] private RoomChat roomChat;

    [Header("Chat Messages")]
    [SerializeField] private UI_ChatMessage chatMessagePrefab;
    [SerializeField] private TextMeshProUGUI chatSystemMessagePrefab;
    [SerializeField] private SerializedDictionary<PlayerType, Sprite> playerIconSprites;
    [Tooltip("Quantidade máxima de mensagens mantidas no histórico (as mais antigas são removidas).")]
    [SerializeField] private int maxMessages = 50;

    [Header("Unread Messages Badge")]
    [Tooltip("Bolinha em cima do botão de abrir o chat. Aparece com o número de mensagens não lidas.")]
    [SerializeField] private UIPanelScaleAnimator unreadBadge;
    [SerializeField] private TextMeshProUGUI unreadCountText;
    [SerializeField] private int maxUnreadCountDisplayed = 99;

    [Header("Sfx")]
    [Tooltip("Toca quando chega mensagem de outro player com o chat aberto.")]
    [SerializeField] private AudioClip messageReceivedSfx;
    [Tooltip("Toca quando chega mensagem de outro player com o chat fechado (mensagem não lida).")]
    [SerializeField] private AudioClip unreadMessageSfx;

    [Header("Chat Toggle Animation")]
    [SerializeField] private float toggleDuration = 0.35f;
    [SerializeField] private AnimationCurve toggleCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("De que lado da tela o chat entra/sai. Ex.: (1, 0) = direita, (-1, 0) = esquerda, (0, -1) = baixo.")]
    [SerializeField] private Vector2 offscreenDirection = Vector2.right;
    [Tooltip("Distância extra além da borda da tela, pra garantir que o chat saia totalmente.")]
    [SerializeField] private float offscreenMargin = 50f;

    private Coroutine _scrollToBottomRoutine;
    private Coroutine _toggleRoutine;
    private bool _isChatOpen;
    private Vector2 _chatShownPosition;
    private int _unreadCount;

    private RectTransform ChatRect => (RectTransform)roomChat.chatObj.transform;

    private void Awake()
    {
        // A posição definida no prefab é a posição "aberta" (centro da tela).
        _chatShownPosition = ChatRect.anchoredPosition;
        _isChatOpen = roomChat.chatObj.activeSelf;
    }

    public override void OnEnable()
    {
        base.OnEnable();
        // Select no gamepad abre/fecha o chat (só leitura: não há teclado virtual no PC).
        _Game.Scripts.SpaceInvaders.PlayerController.OnChatPressed += OnChatPressed;
    }

    public override void OnDisable()
    {
        base.OnDisable();
        _Game.Scripts.SpaceInvaders.PlayerController.OnChatPressed -= OnChatPressed;
    }

    private void OnChatPressed(_Game.Scripts.SpaceInvaders.PlayerController playerController)
    {
        ToogleChatUI();
    }

    private void Start()
    {
        if (!PhotonNetwork.InRoom) return;

        InitChatUI();
    }

    private void Update()
    {
        if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
        {
            if (roomChat.chatInputField.isFocused)
            {
                SendChatMessage();
                return;
            }

        }
    }

    public void ToogleChatUI()
    {
        SetChatOpen(!_isChatOpen);
    }

    /// <summary>Abre/fecha o chat deslizando de fora da tela até a posição aberta (e vice-versa).</summary>
    public void SetChatOpen(bool open)
    {
        if (open == _isChatOpen) return;
        _isChatOpen = open;

        if (_toggleRoutine != null)
            StopCoroutine(_toggleRoutine);

        if (open)
        {
            // Se estava totalmente fechado, começa fora da tela; se estava no meio da animação de
            // fechar, volta a partir de onde está.
            if (!roomChat.chatObj.activeSelf)
            {
                ChatRect.anchoredPosition = GetHiddenPosition();
                roomChat.chatObj.SetActive(true);
            }

            _toggleRoutine = StartCoroutine(SlideChat(_chatShownPosition, null));
            ScrollToBottom();

            // Abriu o chat = viu as mensagens.
            SetUnreadCount(0);
        }
        else
        {
            // Desativa no fim pra não gastar renderização/layout com o chat fora da tela.
            _toggleRoutine = StartCoroutine(SlideChat(GetHiddenPosition(),
                () => roomChat.chatObj.SetActive(false)));
        }
    }

    private Vector2 GetHiddenPosition()
    {
        RectTransform chatRect = ChatRect;
        Vector2 screenSize = ((RectTransform)chatRect.parent).rect.size;
        Vector2 chatSize = Vector2.Scale(chatRect.rect.size, chatRect.localScale);
        Vector2 dir = offscreenDirection.sqrMagnitude > 0f ? offscreenDirection.normalized : Vector2.right;

        // Meia tela + meio chat + margem = chat inteiro do lado de fora da borda.
        Vector2 offset = new Vector2(
            dir.x * ((screenSize.x + chatSize.x) * 0.5f + offscreenMargin),
            dir.y * ((screenSize.y + chatSize.y) * 0.5f + offscreenMargin));

        return _chatShownPosition + offset;
    }

    private IEnumerator SlideChat(Vector2 target, Action onComplete)
    {
        RectTransform chatRect = ChatRect;
        Vector2 start = chatRect.anchoredPosition;
        float t = 0f;

        while (t < 1f)
        {
            // unscaled: funciona mesmo se o jogo estiver pausado (timeScale = 0).
            t += toggleDuration > 0f ? Time.unscaledDeltaTime / toggleDuration : 1f;
            chatRect.anchoredPosition = Vector2.LerpUnclamped(start, target, toggleCurve.Evaluate(Mathf.Clamp01(t)));
            yield return null;
        }

        chatRect.anchoredPosition = target;
        _toggleRoutine = null;
        onComplete?.Invoke();
    }

    public override void OnJoinedRoom()
    {
        InitChatUI();
    }

    private void RefreshRoomChat()
    {
        roomChat.roomNameText.text = "Room: " + PhotonNetwork.CurrentRoom.Name;
        roomChat.playersCountText.text = "Players: " + PhotonNetwork.CurrentRoom.PlayerCount + "/" + PhotonNetwork.CurrentRoom.MaxPlayers;
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        RefreshRoomChat();

        AddSystemMessage(newPlayer.NickName + " has joined the room.");
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        RefreshRoomChat();

        AddSystemMessage(otherPlayer.NickName + " has left the room.");
    }

    private void InitChatUI()
    {
        RefreshRoomChat();
    }

    // Chamado também pelo OnClick do Send Message Button.
    public void SendChatMessage()
    {
        string message = roomChat.chatInputField.text.Trim();
        if (!string.IsNullOrEmpty(message))
        {
            photonView.RPC(nameof(ReceiveChatMessage), RpcTarget.All, message);
            roomChat.chatInputField.text = string.Empty;
            PlaySfx(messageReceivedSfx);
        }
    }

    [PunRPC]
    public void ReceiveChatMessage(string msg, PhotonMessageInfo info)
    {
        if (info.Sender == null) return;

        string message = msg.Trim();

        if (string.IsNullOrEmpty(message)) return;

        AddPlayerMessage(info.Sender, message);
    }

    private void AddPlayerMessage(Player sender, string message)
    {
        if (chatMessagePrefab == null)
        {
            Debug.LogError("UI_Chat: chatMessagePrefab is not assigned.");
            return;
        }

        PlayerType playerType = GameMode.GetPlayerType(sender);
        playerIconSprites.TryGetValue(playerType, out Sprite icon);

        UI_ChatMessage chatMessage = Instantiate(chatMessagePrefab, roomChat.chatContent);
        chatMessage.Setup(sender.NickName, message, icon, GetPlayerColor(sender), sender.IsLocal, GetMaxBubbleWidth());

        OnMessageAdded();

        // As próprias mensagens não tocam som nem contam como não lidas.
        if (sender.IsLocal) return;

        if (_isChatOpen)
        {
            PlaySfx(messageReceivedSfx);
        }
        else
        {
            // Mensagem chegando com o chat fechado = não lida.
            // O som só toca na primeira não lida, pra não repetir a cada mensagem.
            bool isFirstUnread = _unreadCount == 0;
            SetUnreadCount(_unreadCount + 1);
            if (isFirstUnread) PlaySfx(unreadMessageSfx);
        }
    }

    private static void PlaySfx(AudioClip sfx)
    {
        // Enquanto os Sfx não forem atribuídos no Inspector, simplesmente não toca nada.
        if (sfx == null || GameManager.Instance == null) return;
        
        GameManager.Instance.AudioManager.PlaySfx(sfx);
    }

    private void SetUnreadCount(int count)
    {
        int previous = _unreadCount;
        _unreadCount = Mathf.Max(0, count);

        if (unreadBadge == null) return;

        if (_unreadCount == 0)
        {
            unreadBadge.Hide(); // anima pra escala 0 e desativa
            return;
        }

        if (unreadCountText != null)
            unreadCountText.text = _unreadCount > maxUnreadCountDisplayed
                ? maxUnreadCountDisplayed + "+"
                : _unreadCount.ToString();

        // A cada mensagem nova o badge "pipoca" de novo, chamando atenção.
        if (_unreadCount > previous)
            unreadBadge.Show();
    }

    private void AddSystemMessage(string message)
    {
        if (chatSystemMessagePrefab == null)
        {
            Debug.LogError("UI_Chat: chatSystemMessagePrefab is not assigned.");
            return;
        }

        TextMeshProUGUI systemMessage = Instantiate(chatSystemMessagePrefab, roomChat.chatContent);
        systemMessage.text = message;

        OnMessageAdded();
    }

    private void OnMessageAdded()
    {
        // Mantém o histórico limitado, removendo as mensagens mais antigas.
        int excess = roomChat.chatContent.childCount - maxMessages;
        for (int i = 0; i < excess; i++)
            Destroy(roomChat.chatContent.GetChild(i).gameObject);

        ScrollToBottom();
    }

    private void ScrollToBottom()
    {
        if (_scrollToBottomRoutine != null)
            StopCoroutine(_scrollToBottomRoutine);

        _scrollToBottomRoutine = StartCoroutine(ScrollToBottomNextFrame());
    }

    private IEnumerator ScrollToBottomNextFrame()
    {
        // Espera o layout das mensagens novas ser recalculado antes de rolar.
        yield return null;

        Canvas.ForceUpdateCanvases();
        roomChat.chatScrollRect.verticalNormalizedPosition = 0f;
        _scrollToBottomRoutine = null;
    }

    private float GetMaxBubbleWidth()
    {
        // Largura do content menos o padding do layout e o avatar (aprox.).
        var layout = roomChat.chatContent.GetComponent<VerticalLayoutGroup>();
        float padding = layout != null ? layout.padding.horizontal : 0f;
        float avatarWidth = 48f;

        return roomChat.chatContent.rect.width - padding - avatarWidth;
    }

    private static Color GetPlayerColor(Player player)
    {
        // Fora da GameScene (ex.: cena de teste do chat) não existe GameMode.
        return FindAnyObjectByType<GameMode>() != null
            ? GameMode.GetPlayerColorBasedOnPlayerType(player)
            : Color.white;
    }

}
