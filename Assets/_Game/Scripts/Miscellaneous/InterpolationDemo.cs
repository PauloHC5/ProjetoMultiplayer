using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class InterpolationDemo : MonoBehaviour
{
    public enum InterpolationTarget
    {
        Position,
        Scale,
        Color
    }

    public enum CurveType
    {
        Linear,
        InQuad,
        OutQuad,
        InBack,
        InOutBack,
        InElastic,
        OutElastic,
        OutBounce,
        InOutBounce
    }

    public enum LoopMode
    {
        Once,
        Loop,
        PingPong
    }

    [Header("O que interpolar")]
    [SerializeField] private InterpolationTarget _target = InterpolationTarget.Position;

    [Header("Tipo de curva")]
    [SerializeField] private CurveType _curve = CurveType.Linear;

    [Header("Tempo")]
    [SerializeField, Min(0.01f)] private float _duration = 2f;
    [SerializeField] private LoopMode _loopMode = LoopMode.PingPong;
    [Tooltip("Pausa (em segundos) ao chegar no alvo antes de recomeçar. Só vale no modo Loop.")]
    [SerializeField, Min(0f)] private float _loopDelay = 1f;
    [SerializeField] private bool _playOnStart = true;

    [Header("Posição (local)")]
    [SerializeField] private Vector3 _positionA = new Vector3(-3f, 0f, 0f);
    [SerializeField] private Vector3 _positionB = new Vector3(3f, 0f, 0f);

    [Header("Scale")]
    [SerializeField] private Vector3 _scaleA = Vector3.one;
    [SerializeField] private Vector3 _scaleB = new Vector3(2f, 2f, 1f);

    [Header("Cor")]
    [SerializeField] private Color _colorA = Color.white;
    [SerializeField] private Color _colorB = Color.red;

    [Header("InOutBack (opcional)")]
    [SerializeField] private float _backC1Multiplier = 1f;
    [SerializeField] private float _backC2Multiplier = 1.525f;

    private SpriteRenderer _spriteRenderer;
    private float _elapsed;
    private float _delayTimer;
    private bool _playing;
    private bool _forward = true;

    private void Awake()
    {
        _spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void Start()
    {
        if (_playOnStart) Play();
        else Apply(0f);
    }

    private void Update()
    {
        if (!_playing) return;

        // Espera parado no alvo antes de reiniciar o Loop
        if (_delayTimer > 0f)
        {
            _delayTimer -= Time.deltaTime;
            return;
        }

        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);

        // No PingPong, quando está voltando, inverte o t linear antes de aplicar a curva
        float linearT = _forward ? t : 1f - t;
        Apply(linearT);

        if (_elapsed >= _duration)
        {
            _elapsed = 0f;

            switch (_loopMode)
            {
                case LoopMode.Once:
                    _playing = false;
                    break;
                case LoopMode.Loop:
                    _delayTimer = _loopDelay;
                    break;
                case LoopMode.PingPong:
                    _forward = !_forward;
                    break;
            }
        }
    }

    [ContextMenu("Play")]
    public void Play()
    {
        _elapsed = 0f;
        _delayTimer = 0f;
        _forward = true;
        _playing = true;
    }

    [ContextMenu("Stop")]
    public void Stop()
    {
        _playing = false;
    }

    private void Apply(float linearT)
    {
        float t = Evaluate(linearT);

        switch (_target)
        {
            case InterpolationTarget.Position:
                // LerpUnclamped permite overshoot (Back/Elastic passam de 0..1)
                transform.localPosition = Vector3.LerpUnclamped(_positionA, _positionB, t);
                break;
            case InterpolationTarget.Scale:
                transform.localScale = Vector3.LerpUnclamped(_scaleA, _scaleB, t);
                break;
            case InterpolationTarget.Color:
                // Color.Lerp faz clamp; para cor, clampamos t para evitar valores estranhos
                _spriteRenderer.color = Color.LerpUnclamped(_colorA, _colorB, Mathf.Clamp01(t));
                break;
        }
    }

    private float Evaluate(float t)
    {
        switch (_curve)
        {
            case CurveType.InQuad:       return EasyCurves.InQuad(t);
            case CurveType.OutQuad:      return EasyCurves.OutQuad(t);
            case CurveType.InBack:       return EasyCurves.InBack(t);
            case CurveType.InOutBack:    return EasyCurves.InOutBack(t, _backC1Multiplier, _backC2Multiplier);
            case CurveType.InElastic:    return EasyCurves.InElastic(t);
            case CurveType.OutElastic:   return EasyCurves.OutElastic(t);
            case CurveType.OutBounce:    return EasyCurves.OutBounce(t);
            case CurveType.InOutBounce:  return EasyCurves.InOutBounce(t);
            case CurveType.Linear:
            default:                     return t;
        }
    }

    // Atualiza a pré-visualização no Editor ao mexer nos valores com o jogo parado
    private void OnValidate()
    {
        if (!Application.isPlaying) return;
        if (_spriteRenderer == null) _spriteRenderer = GetComponent<SpriteRenderer>();
    }
}