/// <summary>
/// This script calculates the position of this gameobject based on a Lissajous Curve formula.
/// You can change the values for the various parameters of the formula to customize the curve.
/// The gameobject should have a Trail Renderer attached to it, so that the trail shows the curve.
/// Read up on Lissajous Curve on Wikipedia to understand the formula, and to also understand 
/// the various ways you can control the curve.
/// NOTE: Each time you wanna change values, exit Play Mode. If you change the values during
/// Play Mode, the design of whatever pattern is currently being drawn will get messed up.
/// </summary>

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace _Game.Scripts
{
    public enum CurveTransitionMode
    {
        Blend,          // blends the positions of both curves
        ZeroAmplitude   // old amplitude -> 0, then 0 -> new amplitude
    }

    
    [Serializable]
    public class LissajousCurve
    {
        [Header("Lissajous Curve Settings")]
        [SerializeField] private LissajouCurveSettings settings;
        public LissajouCurveSettings Settings => settings;
        public bool HasMovementSettings => settings != null;
        
        public bool interpolateToNewSettings = true;
        public float interpolationDuration = 3.0f;
        public float timeOffset;
        [HideInInspector] public TrailRenderer debugTrailRenderer;

        [Header("Debug")]
        public bool bDebugCurve = false;
        public bool bDebugTime = false;
        public bool bClearTrailOnNewSettings = true;
        public double debugTime = 0;

        struct Params
        {
            public float A, B, C, D, delta, tMul, mult, xo, yo;

            // just the oscillation (no offset)
            public Vector2 Osc(double time, float deltaAdd, float aScale, float bScale)
            {
                double t = time * tMul;
                return new Vector2(
                    A  * aScale * (float)Math.Sin(C * t + delta + deltaAdd) * mult,
                    B * bScale * (float)Math.Sin(D * t) * mult);
            }

            public Vector2 Offset => new Vector2(xo, yo);
        }

        MonoBehaviour _owner;
        private CurveTransitionMode _transitionMode = CurveTransitionMode.Blend;
        Coroutine _transitionCoroutine;
        Params _from, _to;
        float _progress = 1f;

        // Subscription to the settings' OnChange (only used in the Editor, when the asset is edited in the Inspector).
        // The delegate is stored in a field so that "-=" removes exactly the same one that was added.
#if UNITY_EDITOR
        LissajouCurveSettings _subscribedSettings;
        Action _onSettingsChanged;
#endif

        static Params Resolve(LissajouCurveSettings s)
        {
            if(s == null) return new Params { A = 0, B = 0, C = 0, D = 0, delta = 0, tMul = 1f, mult = 1f, xo = 0f, yo = 0f };
            
            return new Params
            {
                A = s.A,
                B = s.B,
                C = s.C_Random ? Random.Range(0f, 10f) : s.C,
                D = s.D_Random ? Random.Range(0f, 10f) : s.D,
                delta = s.delta_Random ? Random.Range(0f, 5f) : s.delta,
            tMul = s.t_multipler, mult = s.multiplier, xo = s.xOffset, yo = s.yOffset
            };
        }
        
        static float Pulse(double t, Vector2 range, float freq, float phaseCycles)
        {
            float s = 0.5f + 0.5f * (float)Math.Sin(2.0 * Math.PI * (freq * t + phaseCycles));
            return Mathf.Lerp(range.x, range.y, s);
        }
        
        public void OnStart(MonoBehaviour ownerObject)
        {
            _owner = ownerObject;
            UpdateDebugTrail();
            
            _to = _from = Resolve(settings);
            _progress = 1f;
        }

        public void SwitchCurveSettings(LissajouCurveSettings newSettings)
        {
            if (_transitionCoroutine != null && _owner != null)
            {
                _owner.StopCoroutine(_transitionCoroutine);
                _transitionCoroutine = null;
            }

            _from = _to;
            
            _to = Resolve(newSettings);
            
            settings = newSettings;
            if(settings != null)
                _transitionMode = settings.transitionMode;

            SubscribeToSettingsChanges(settings);

            if (interpolateToNewSettings && _owner != null && _owner.gameObject.activeInHierarchy)
                _transitionCoroutine = _owner.StartCoroutine(Transition());
            else
                _progress = 1f;
            
            // Also applies bDebugCurve when it's toggled in the Inspector (via the owner's OnValidate).
            UpdateDebugTrail();

            if(bClearTrailOnNewSettings && debugTrailRenderer != null)
                debugTrailRenderer.Clear();
        }

        /// <summary>Call in the owner's OnDestroy, so the settings asset doesn't hold a reference to this curve.</summary>
        public void OnDestroy()
        {
            SubscribeToSettingsChanges(null);
        }

        private void SubscribeToSettingsChanges(LissajouCurveSettings newSettings)
        {
#if UNITY_EDITOR
            // OnChange only fires through the asset's OnValidate, which only exists in the Editor.
            if (newSettings == _subscribedSettings) return;

            _onSettingsChanged ??= OnSettingsChanged;

            if (_subscribedSettings != null)
                _subscribedSettings.OnChange -= _onSettingsChanged;

            _subscribedSettings = newSettings;

            if (_subscribedSettings != null)
                _subscribedSettings.OnChange += _onSettingsChanged;
#endif
        }

#if UNITY_EDITOR
        private void OnSettingsChanged()
        {
            SwitchCurveSettings(settings);
        }
#endif

        IEnumerator Transition()
        {
            float dur = Mathf.Max(0.0001f, interpolationDuration);
            _progress = 0f;
            for (float e = 0f; e < dur; e += Time.deltaTime)
            {
                _progress = e / dur;
                yield return null;
            }
            _progress = 1f;
            _transitionCoroutine = null;
        }

        private float DeltaAnim(double t)
        {
            if (settings.deltaMode == AnimMode.PingPong)
            {
                float s = 0.5f + 0.5f * (float)Math.Sin(2.0 * Math.PI * settings.deltaFrequency * t);
                return Mathf.Lerp(settings.deltaMin, settings.deltaMax, s);
            }
            // Continuous: sine is periodic, so the modulo doesn't cause a jump
            return (float)((2.0 * Math.PI * settings.deltaFrequency * t) % (2.0 * Math.PI));
        }

        // time = PhotonNetwork.Time (or Time.timeAsDouble offline)
        public Vector2 Calculate(Transform transform, double time)
        {
            // With no settings and no transition in progress the curve is null: nothing to compute.
            if (settings == null && _progress >= 1f)
                return Vector2.zero;

            double rawTime = time;
            time += timeOffset;

            // Without settings there's no delta/A/B animation (equivalent to the LissajouCurveSettings defaults).
            float dAdd = 0f, aS = 1f, bS = 1f;
            if (settings != null)
            {
                if (settings.animateDelta) dAdd = DeltaAnim(rawTime);
                if (settings.animateA) aS = Pulse(rawTime, settings.aScaleRange, settings.aFrequency, 0f);
                if (settings.animateB) bS = Pulse(rawTime, settings.bScaleRange, settings.bFrequency, settings.bPhase);
            }

            Vector2 osc;
            Vector2 offset;

            if (_progress >= 1f)
            {
                osc = _to.Osc(time, dAdd, aS, bS);
                offset = _to.Offset;
            }
            else
            {
                offset = Vector2.Lerp(_from.Offset, _to.Offset, Mathf.SmoothStep(0f, 1f, _progress));

                if (_transitionMode == CurveTransitionMode.Blend)
                {
                    float k = Mathf.SmoothStep(0f, 1f, _progress);
                    osc = Vector2.Lerp(_from.Osc(time, dAdd, aS, bS), _to.Osc(time, dAdd, aS, bS), k);
                }
                else
                {
                    if (_progress < 0.5f)
                        osc = _from.Osc(time, dAdd, aS, bS) * Mathf.SmoothStep(1f, 0f, _progress * 2f);
                    else
                        osc = _to.Osc(time, dAdd, aS, bS) * Mathf.SmoothStep(0f, 1f, (_progress - 0.5f) * 2f);
                }
            }

            return osc + offset;
        }

        // Material shared by all debug trails, created only the first time it's needed.
        static Material s_debugTrailMaterial;

        /// <summary>
        /// Turns the debug trail on/off according to bDebugCurve.
        /// Only creates the TrailRenderer when debug is on, so it doesn't weigh on the horde spawn.
        /// </summary>
        private void UpdateDebugTrail()
        {
            if (!bDebugCurve)
            {
                if (debugTrailRenderer != null)
                    debugTrailRenderer.enabled = false;
                return;
            }

            if (_owner == null) return;

            if (debugTrailRenderer == null)
                debugTrailRenderer = _owner.GetComponent<TrailRenderer>();

            if (debugTrailRenderer == null)
            {
                if (s_debugTrailMaterial == null)
                    s_debugTrailMaterial = new Material(Shader.Find("Sprites/Default"));

                debugTrailRenderer = _owner.gameObject.AddComponent<TrailRenderer>();
                debugTrailRenderer.time = 10f;
                debugTrailRenderer.startWidth = 0.1f;
                debugTrailRenderer.endWidth = 0.1f;
                debugTrailRenderer.sharedMaterial = s_debugTrailMaterial;
                debugTrailRenderer.startColor = Color.blue;
                debugTrailRenderer.endColor = Color.deepSkyBlue;
            }

            debugTrailRenderer.enabled = true;
        }
    }
}