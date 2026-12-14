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

    /// <summary>True while the chat window is open (used by the CursorManager to show the cursor).</summary>
    public static bool IsOpen { get; private set; }

    private Vector2 _chatShownPosition;
    private int _unreadCount;

    private RectTransform ChatRect => (RectTransform)roomChat.chatObj.transform;

    private void Awake()
    {
        // The position set in the prefab is the "open" position (center of the screen).
        _chatShownPosition = ChatRect.anchoredPosition;
        _isChatOpen = roomChat.chatObj.activeSelf;
        IsOpen = _isChatOpen;

        // Typed messages are limited here too (the receiver also cuts, see ReceiveChatMessage).
        roomChat.chatInputField.characterLimit = TextSanitizer.MaxChatMessageLength;
    }

    public override void OnEnable()
    {
        base.OnEnable();
        // Select on the gamepad opens/closes the chat (read-only: there's no virtual keyboard on PC).
        PlayerController.OnChatPressed += OnChatPressed;
    }

    public override void OnDisable()
    {
        base.OnDisable();
        PlayerController.OnChatPressed -= OnChatPressed;
    }

    private void OnDestroy()
    {
        IsOpen = false;
    }

    private void OnChatPressed(PlayerController playerController)
    {
        // The C key also toggles the chat: ignore it while the player is typing a message.
        Keyboard keyboard = Keyboard.current;
        if (roomChat.chatInputField.isFocused && keyboard != null && keyboard.cKey.wasPressedThisFrame)
            return;

        ToogleChatUI();
    }

    private void Start()
    {
        if (!PhotonNetwork.InRoom) return;

        InitChatUI();
    }

    private void Update()
    {
        // No keyboard connected (e.g. mobile): Keyboard.current is null.
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
        {
            if (roomChat.chatInputField.isFocused)
                SendChatMessage();
        }
    }

    public void ToogleChatUI()
    {
        SetChatOpen(!_isChatOpen);
    }

    /// <summary>Opens/closes the chat sliding from off-screen to the open position (and vice versa).</summary>
    public void SetChatOpen(bool open)
    {
        if (open == _isChatOpen) return;
        _isChatOpen = open;
        IsOpen = open;

        if (_toggleRoutine != null)
            StopCoroutine(_toggleRoutine);

        if (open)
        {
            // If it was fully closed, start off-screen; if it was in the middle of the closing
            // animation, come back from where it is.
            if (!roomChat.chatObj.activeSelf)
            {
                ChatRect.anchoredPosition = GetHiddenPosition();
                roomChat.chatObj.SetActive(true);
            }

            _toggleRoutine = StartCoroutine(SlideChat(_chatShownPosition, null));
            ScrollToBottom();

            // Opened the chat = saw the messages.
            SetUnreadCount(0);
        }
        else
        {
            // Deactivate at the end so we don't spend rendering/layout on the off-screen chat.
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

        // Half screen + half chat + margin = the whole chat outside the edge.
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
            // unscaled: works even if the game is paused (timeScale = 0).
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

        AddSystemMessage(TextSanitizer.NicknameForDisplay(newPlayer.NickName) + " has joined the room.");
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        RefreshRoomChat();

        AddSystemMessage(TextSanitizer.NicknameForDisplay(otherPlayer.NickName) + " has left the room.");
    }

    private void InitChatUI()
    {
        RefreshRoomChat();
    }

    // Also called by the Send Message Button's OnClick.
    public void SendChatMessage()
    {
        string message = TextSanitizer.Clean(roomChat.chatInputField.text, TextSanitizer.MaxChatMessageLength);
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

        // Don't trust the sender: a modified client could send huge or multi-line messages.
        if (string.IsNullOrWhiteSpace(TextSanitizer.Clean(msg, TextSanitizer.MaxChatMessageLength))) return;

        // Rich text tags are shown literally (they can't change the chat layout).
        AddPlayerMessage(info.Sender, TextSanitizer.ForDisplay(msg, TextSanitizer.MaxChatMessageLength));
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
        chatMessage.Setup(TextSanitizer.NicknameForDisplay(sender.NickName), message, icon, GetPlayerColor(sender), sender.IsLocal, GetMaxBubbleWidth());

        OnMessageAdded();

        // Your own messages don't play a sound or count as unread.
        if (sender.IsLocal) return;

        if (_isChatOpen)
        {
            PlaySfx(messageReceivedSfx);
        }
        else
        {
            // Message arriving with the chat closed = unread.
            // The sound only plays on the first unread one, so it doesn't repeat on every message.
            bool isFirstUnread = _unreadCount == 0;
            SetUnreadCount(_unreadCount + 1);
            if (isFirstUnread) PlaySfx(unreadMessageSfx);
        }
    }

    private static void PlaySfx(AudioClip sfx)
    {
        // While the Sfx aren't assigned in the Inspector, simply play nothing.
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
            unreadBadge.Hide(); // animates to scale 0 and deactivates
            return;
        }

        if (unreadCountText != null)
            unreadCountText.text = _unreadCount > maxUnreadCountDisplayed
                ? maxUnreadCountDisplayed + "+"
                : _unreadCount.ToString();

        // On every new message the badge "pops" again, grabbing attention.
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
        // Keep the history limited, removing the oldest messages.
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
        // Wait for the new messages' layout to be recalculated before scrolling.
        yield return null;

        Canvas.ForceUpdateCanvases();
        roomChat.chatScrollRect.verticalNormalizedPosition = 0f;
        _scrollToBottomRoutine = null;
    }

    private float GetMaxBubbleWidth()
    {
        // Content width minus the layout padding and the avatar (approx.).
        var layout = roomChat.chatContent.GetComponent<VerticalLayoutGroup>();
        float padding = layout != null ? layout.padding.horizontal : 0f;
        float avatarWidth = 48f;

        return roomChat.chatContent.rect.width - padding - avatarWidth;
    }

    private static Color GetPlayerColor(Player player)
    {
        // Outside the GameScene (e.g. the chat test scene) there's no GameMode.
        return FindAnyObjectByType<GameMode>() != null
            ? GameMode.GetPlayerColorBasedOnPlayerType(player)
            : Color.white;
    }

}
