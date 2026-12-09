using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pilha das telas (UIScreen) abertas. A última aberta é o "topo": é nela que fica o foco
/// e é ela que recebe o Voltar (B / Círculo / Esc).
///
/// As telas se registram sozinhas (OnEnable/OnDisable), então a pilha reflete o que está
/// na tela sem nenhum código extra nos menus. Este componente fica no prefab do GameManager
/// (persistente), só para ler o botão de Voltar a cada frame.
///
/// Performance: sem nenhuma tela aberta (gameplay) este componente e o UIFocusKeeper ficam
/// desligados (enabled = false). Eles se ligam sozinhos quando uma tela abre.
/// </summary>
public class UIScreenStack : MonoBehaviour
{
    // Se uma tela abre logo depois de outra fechar, é uma troca entre telas (ex.: fechar
    // Options e voltar para o Pause). Nesse caso a tela que volta lembra o último botão.
    // Abrindo "do zero" (ex.: pausar de novo minutos depois) ela começa do primeiro botão.
    private const float ReturnWindow = 0.5f;

    private static readonly List<UIScreen> Screens = new List<UIScreen>();
    private static float _lastRemovalTime = float.NegativeInfinity;
    private static int _backConsumedFrame = -1;

    /// <summary>Tela do topo (onde está o foco) ou null se nenhuma tela estiver aberta.</summary>
    public static UIScreen Top => Screens.Count > 0 ? Screens[Screens.Count - 1] : null;

    public static int Count => Screens.Count;

    /// <summary>Disparado quando a tela do topo muda (pode ser null).</summary>
    public static event Action<UIScreen> OnTopChanged;

    private static UIScreenStack _instance;

    private void Awake()
    {
        // Só uma instância roda (o GameManager é persistente; cópias duplicadas são destruídas).
        if (_instance != null && _instance != this)
        {
            enabled = false;
            return;
        }

        _instance = this;
        RefreshRunning();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        Screens.Clear();
        _lastRemovalTime = float.NegativeInfinity;
        _backConsumedFrame = -1;
        OnTopChanged = null;
    }

    internal static void Push(UIScreen screen)
    {
        if (Top == screen) return;

        bool returning = Time.unscaledTime - _lastRemovalTime < ReturnWindow;
        if (!returning) screen.ResetMemory();

        Screens.Remove(screen);

        // Entra acima de todas as telas com prioridade menor ou igual, mas abaixo das de prioridade maior.
        int index = Screens.Count;
        while (index > 0 && Screens[index - 1].Priority > screen.Priority) index--;
        Screens.Insert(index, screen);

        RefreshRunning();

        // Ficou embaixo de uma tela mais importante: o foco continua onde está.
        if (Top != screen) return;

        screen.RequestFocus();
        OnTopChanged?.Invoke(screen);
    }

    internal static void Remove(UIScreen screen)
    {
        int index = Screens.IndexOf(screen);
        if (index < 0) return;

        bool wasTop = index == Screens.Count - 1;
        Screens.RemoveAt(index);
        _lastRemovalTime = Time.unscaledTime;
        RefreshRunning();

        if (!wasTop) return;

        Top?.RequestFocus();
        OnTopChanged?.Invoke(Top);
    }

    /// <summary>Liga a pilha e o UIFocusKeeper só enquanto houver alguma tela aberta.</summary>
    private static void RefreshRunning()
    {
        bool running = Screens.Count > 0;

        if (_instance != null && _instance.enabled != running)
            _instance.enabled = running;

        UIFocusKeeper.SetRunning(running);
    }

    /// <summary>
    /// Ignora o Voltar neste frame. Use quando o mesmo botão já foi tratado por outro sistema
    /// (ex.: Esc é "Pause" no gameplay e "Cancel" na UI; o UI_PauseMenu chama isto para o
    /// menu não fechar e reabrir no mesmo frame).
    /// </summary>
    public static void ConsumeBackThisFrame() => _backConsumedFrame = Time.frameCount;

    /// <summary>Executa o Voltar da tela do topo (o mesmo que apertar B / Esc).</summary>
    public static void Back() => Top?.Back();

    private void Update()
    {
        if (Top == null || _backConsumedFrame == Time.frameCount) return;

        var cancel = UINavigationUtility.CancelAction;
        if (cancel == null || !cancel.WasPressedThisFrame()) return;

        // Esc dentro de um campo de texto só sai do campo.
        if (UINavigationUtility.IsEditingText()) return;

        Back();
    }
}
