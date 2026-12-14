using System;
using NaughtyAttributes;
using Photon.Pun;
using UnityEngine;

namespace _Game.Scripts.Enemies
{
    public abstract class MosquitoBase : MonoBehaviour
    {
        [Header("Settings")]
        public int points;
        [SerializeField] protected MosquitoType type;
        public float positionInterpolationDuration = 0.5f;
        public float positionFromDengueSourceInterpolationDuration = 2f;
        [SerializeField] protected Collider2D defaultCollider2D;
        
        [Header("Zig Zag Movement Settings")]
        [SerializeField] protected MosquitoZigZagMovement zigZagMovement;
        
        [Header("Lissajous Curve Settings")]
        [SerializeField] protected LissajousCurve lissajousCurve;

        [Header("Flying Animation (Flipbook)")]
        [Tooltip("Troca os sprites direto, sem Animator. Vazio = não anima (ex.: Rainha, que usa Animator próprio).")]
        [SerializeField] protected SpriteRenderer spriteRenderer;
        [SerializeField] protected Sprite[] flyingFrames;
        [SerializeField] protected float flyingFramesPerSecond = 40f;

        [Header("Debug")]
        public bool bDebugLogs;
        [ShowIf("bDebugLogs")] public Vector2 debugGoToPosition;
        [ShowIf("bDebugLogs")] public bool moveToHordeCenter = false;
        
        protected Vector2 AnchorPos;
        protected Vector2 MoveStartPos;
        protected Vector2 MoveTargetPos;
        protected double MoveStartTime;
        protected bool IsMoving;
        protected Action MoveArrivedCallback;
        protected int ProjectilesLayer;
        protected int BarrierLayer;
        protected Rigidbody2D Rigidbody2D;
        private float _positionInterpolationDurationCached;
        protected bool _movingFromDengueSource = false;
        private float _flyingFrameTimeOffset;
        private int _currentFlyingFrame = -1;

        public MosquitoType Type => type;
        public MosquitoZigZagMovement MosquitoZigZagMovement => zigZagMovement;
        public LissajousCurve LissajousCurve => lissajousCurve;
        
        public static readonly int MosquitosInstigatorId = 451;

        protected virtual void Awake()
        {
            BarrierLayer = LayerMask.NameToLayer("Barrier");
            ProjectilesLayer = LayerMask.NameToLayer("Projectiles");
            Rigidbody2D = GetComponent<Rigidbody2D>();
        }
        
        protected virtual void Start()
        {
            zigZagMovement.OnStart(this);
            lissajousCurve.OnStart(this);
            
            AnchorPos = transform.localPosition;
            MoveStartPos = AnchorPos;

            // Each mosquito starts at a different point of the cycle, so the horde doesn't flap its wings in sync.
            _flyingFrameTimeOffset = UnityEngine.Random.value;
        }

        protected virtual void Update()
        {
            UpdateFlyingAnimation();

            double now = PhotonHandlers.Now();
            Action arrivedCallback = null;
        
            if (IsMoving)
            {
                float t = Mathf.Clamp01((float)((now - MoveStartTime) / _positionInterpolationDurationCached));
                AnchorPos = Vector2.Lerp(MoveStartPos, MoveTargetPos, Mathf.SmoothStep(0f, 1f, t));
                if (t >= 1f)
                {
                    IsMoving = false;
                    arrivedCallback = MoveArrivedCallback;
                    MoveArrivedCallback = null;
                }
            }

            Vector2 zigZagOffset = zigZagMovement.Movement(now);
            Vector2 lissajousOffset = lissajousCurve.Calculate(transform, now);

            if(moveToHordeCenter)
            {
                transform.localPosition = zigZagOffset + lissajousOffset;
            }
            else
            {
                transform.localPosition = AnchorPos + zigZagOffset + lissajousOffset;
            }

            arrivedCallback?.Invoke();
        }
        
        // Time.time respects Time.timeScale, so the animation freezes along with the paused game (same as the Animator).
        private void UpdateFlyingAnimation()
        {
            if (flyingFrames == null || flyingFrames.Length == 0 || spriteRenderer == null) return;

            int frame = (int)((Time.time + _flyingFrameTimeOffset) * flyingFramesPerSecond) % flyingFrames.Length;
            if (frame == _currentFlyingFrame) return;

            _currentFlyingFrame = frame;
            spriteRenderer.sprite = flyingFrames[frame];
        }

        protected virtual void OnDestroy()
        {
            lissajousCurve.OnDestroy();
        }

        public void GoToNewPosition(Vector2 newPos, Vector2? startPos = null,
            Action onArrived = null, bool bFromDengueSource = false)
        {
            MoveStartPos = startPos ?? AnchorPos;
            MoveTargetPos = newPos;
            MoveStartTime = PhotonHandlers.Now() + 0.1f; // Adding a small delay to ensure smooth transition
            MoveArrivedCallback = onArrived;
            IsMoving = true;
            
            _positionInterpolationDurationCached = bFromDengueSource ? positionFromDengueSourceInterpolationDuration : positionInterpolationDuration;

            if (bFromDengueSource)
            {
                _movingFromDengueSource = true;
                defaultCollider2D.enabled = false;
                MoveArrivedCallback += EnableColliderOnArrive;
            }
            else
            {
                defaultCollider2D.enabled = true;
            }
        }

        private void EnableColliderOnArrive()
        {
            MoveArrivedCallback -= EnableColliderOnArrive;
            defaultCollider2D.enabled = true;
            _movingFromDengueSource = false;
        }
        
#if UNITY_EDITOR
        private void OnValidate()
        {
            zigZagMovement.OnValidate();
            lissajousCurve.SwitchCurveSettings(lissajousCurve.Settings);
        }
#endif
    }
}