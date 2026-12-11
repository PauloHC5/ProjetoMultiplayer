using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Organiza o Status Bar UI de acordo com a proporção da tela:
/// - telas "normais" (16:10, 16:9...): Horizontal Layout Group (como está configurado na cena);
/// - telas ultrawide (21:9): Vertical Layout Group, painéis empilhados numa coluna.
///
/// O Unity não deixa ter Horizontal e Vertical Layout Group no mesmo objeto ([DisallowMultipleComponent] no
/// LayoutGroup), então este componente troca um pelo outro em runtime. O vertical copia as configurações do
/// horizontal da cena (padding, alinhamento, controle dos filhos); só o espaçamento é próprio.
/// A posição (RectTransform) não muda: a coluna cresce a partir do mesmo canto da barra horizontal.
/// Se houver um ContentSizeFitter, no modo vertical ele também passa a ajustar a altura.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class StatusBarLayoutSwitcher : MonoBehaviour
{
    [Tooltip("A partir desta proporção (largura / altura) a barra vira vertical. 16:9 = 1.78, 20:9 = 2.22, 21:9 = 2.33.")]
    [SerializeField, Min(1f)] private float verticalAspectThreshold = 2.2f;

    [Tooltip("Espaço entre os painéis no modo vertical.")]
    [SerializeField] private float verticalSpacing = 0f;

    private RectTransform _rectTransform;
    private ContentSizeFitter _sizeFitter;
    private LayoutGroup _currentGroup;

    // Configuração do horizontal, copiada da cena no Awake.
    private RectOffset _padding;
    private TextAnchor _childAlignment;
    private float _horizontalSpacing;
    private bool _controlWidth, _controlHeight, _expandWidth, _expandHeight, _scaleWidth, _scaleHeight, _reverse;
    private ContentSizeFitter.FitMode _fitterVerticalFit;

    private bool? _isVertical;
    private int _lastScreenWidth, _lastScreenHeight;

    public bool IsVertical => _isVertical == true;

    private RectDimensionsChangeNotifier _canvasNotifier;

    // Awake roda mesmo com o componente desabilitado (basta o GameObject estar ativo), e este script não
    // tem Update: pode ficar com o "enabled" desligado sem perder nada.
    private void Awake()
    {
        _rectTransform = (RectTransform)transform;
        _sizeFitter = GetComponent<ContentSizeFitter>();
        if (_sizeFitter != null) _fitterVerticalFit = _sizeFitter.verticalFit;

        CaptureHorizontalSetup();
        Refresh();
        ListenToCanvasResize();
    }

    private void OnDestroy()
    {
        if (_canvasNotifier != null)
            _canvasNotifier.DimensionsChanged -= Refresh;
    }

    /// <summary>
    /// A tela pode mudar de tamanho com o jogo rodando (janela, Game view do editor, troca de monitor).
    /// Em vez de checar todo frame, escuta o Canvas raiz, que só muda de tamanho quando a tela muda.
    /// </summary>
    private void ListenToCanvasResize()
    {
        var canvas = GetComponentInParent<Canvas>(true);
        if (canvas == null) return;

        var root = canvas.rootCanvas.gameObject;
        if (!root.TryGetComponent(out _canvasNotifier))
            _canvasNotifier = root.AddComponent<RectDimensionsChangeNotifier>();

        _canvasNotifier.DimensionsChanged += Refresh;
    }

    private void CaptureHorizontalSetup()
    {
        var horizontal = GetComponent<HorizontalLayoutGroup>();
        if (horizontal == null)
        {
            _padding = new RectOffset();
            _childAlignment = TextAnchor.UpperLeft;
            return;
        }

        _currentGroup = horizontal;
        _padding = new RectOffset(horizontal.padding.left, horizontal.padding.right, horizontal.padding.top, horizontal.padding.bottom);
        _childAlignment = horizontal.childAlignment;
        _horizontalSpacing = horizontal.spacing;
        _controlWidth = horizontal.childControlWidth;
        _controlHeight = horizontal.childControlHeight;
        _expandWidth = horizontal.childForceExpandWidth;
        _expandHeight = horizontal.childForceExpandHeight;
        _scaleWidth = horizontal.childScaleWidth;
        _scaleHeight = horizontal.childScaleHeight;
        _reverse = horizontal.reverseArrangement;
    }

    private void Refresh()
    {
        _lastScreenWidth = Screen.width;
        _lastScreenHeight = Screen.height;
        if (_lastScreenHeight <= 0) return;

        bool vertical = (float)_lastScreenWidth / _lastScreenHeight >= verticalAspectThreshold;
        if (_isVertical == vertical) return;
        _isVertical = vertical;

        if (vertical)
        {
            var group = ReplaceGroup<VerticalLayoutGroup>();
            ApplyCommonSettings(group);
            group.spacing = verticalSpacing;

            // A coluna precisa crescer para baixo conforme entram jogadores.
            if (_sizeFitter != null) _sizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
        else
        {
            var group = ReplaceGroup<HorizontalLayoutGroup>();
            ApplyCommonSettings(group);
            group.spacing = _horizontalSpacing;

            if (_sizeFitter != null) _sizeFitter.verticalFit = _fitterVerticalFit;
        }

        LayoutRebuilder.MarkLayoutForRebuild(_rectTransform);
    }

    private void ApplyCommonSettings(HorizontalOrVerticalLayoutGroup group)
    {
        group.padding = new RectOffset(_padding.left, _padding.right, _padding.top, _padding.bottom);
        group.childAlignment = _childAlignment;
        group.childControlWidth = _controlWidth;
        group.childControlHeight = _controlHeight;
        group.childForceExpandWidth = _expandWidth;
        group.childForceExpandHeight = _expandHeight;
        group.childScaleWidth = _scaleWidth;
        group.childScaleHeight = _scaleHeight;
        group.reverseArrangement = _reverse;
    }

    /// <summary>Remove o layout group atual (se for do outro tipo) e devolve um do tipo pedido.</summary>
    private T ReplaceGroup<T>() where T : LayoutGroup
    {
        if (_currentGroup is T same) return same;

        if (_currentGroup == null) _currentGroup = GetComponent<LayoutGroup>();
        if (_currentGroup != null && !(_currentGroup is T))
        {
            // DestroyImmediate: o Destroy normal só remove no fim do frame e o AddComponent abaixo falharia.
            DestroyImmediate(_currentGroup);
            _currentGroup = null;
        }

        var group = GetComponent<T>();
        if (group == null) group = gameObject.AddComponent<T>();
        _currentGroup = group;
        return group;
    }
}
