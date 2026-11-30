using UnityEngine;
using UnityEngine.UI;

namespace Railbound.UI.SurvivalHUD
{
    /// <summary>
    /// Drives fluid slosh physics (_Wobble), fill level (_FillAmount), and dynamic liquid
    /// tinting on a Unity UI Image using the "Railbound/UI_LiquidWave" shader.
    /// Handles Unity UI Mask stencil clones cleanly by updating both the base runtime
    /// material and Image.materialForRendering with zero per-frame allocations.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public class LiquidWobbleDriver : MonoBehaviour
    {
        [Header("Spring-Damper Slosh Physics")]
        [Tooltip("Spring stiffness controlling how fast the liquid swings back toward level.")]
        [SerializeField] private float springStiffness = 55f;

        [Tooltip("Damping factor controlling how quickly sloshing settles down.")]
        [SerializeField] private float springDamping = 4.2f;

        [Tooltip("Sensitivity converting horizontal velocity or impact impulse into slosh velocity.")]
        [SerializeField] private float movementSensitivity = 0.22f;

        [Tooltip("Maximum angular surface tilt sent to _Wobble.")]
        [Range(0.05f, 0.35f)]
        [SerializeField] private float maxWobble = 0.28f;

        [Header("Ambient Train Vibration")]
        [Tooltip("Continuous subtle sway intensity from locomotive rail vibration (0 = off).")]
        [Range(0f, 1f)]
        [SerializeField] private float trainRumbleIntensity = 0f;

        [Tooltip("Frequency of ambient train rail rumble oscillation.")]
        [SerializeField] private float trainRumbleFrequency = 2.6f;

        [SerializeField] private float waveAmplitudeBase = 0.032f;

        private Image _image;
        private Material _runtimeMat;
        private bool _usesLiquidShader;

        // Damped harmonic oscillator state
        private float _wobblePosition;
        private float _wobbleVelocity;
        private float _currentFill = 1f;
        private float _rumblePhaseOffset;

        private Color _liquidColor;
        private Color _surfaceColor;
        private Color _backWaveColor;
        private bool _hasColorOverride;

        private static readonly int FillAmountID = Shader.PropertyToID("_FillAmount");
        private static readonly int WobbleID = Shader.PropertyToID("_Wobble");
        private static readonly int WaveAmplitudeID = Shader.PropertyToID("_WaveAmplitude");
        private static readonly int ColorID = Shader.PropertyToID("_Color");
        private static readonly int SurfaceColorID = Shader.PropertyToID("_SurfaceColor");
        private static readonly int BackWaveColorID = Shader.PropertyToID("_BackWaveColor");

        public float CurrentFill => _currentFill;
        public float CurrentWobble => _wobblePosition;

        private void Awake()
        {
            _image = GetComponent<Image>();
            _rumblePhaseOffset = Random.Range(0f, Mathf.PI * 2f);
            InitializeRuntimeMaterial();
        }

        private void InitializeRuntimeMaterial()
        {
            if (_image == null) return;

            Material sourceMat = _image.material;
            if (sourceMat != null && sourceMat.HasProperty(FillAmountID) && sourceMat.HasProperty(WobbleID))
            {
                _runtimeMat = new Material(sourceMat)
                {
                    name = $"{sourceMat.name}_Runtime_{gameObject.name}"
                };
                _image.material = _runtimeMat;
                _usesLiquidShader = true;

                if (_runtimeMat.HasProperty(WaveAmplitudeID))
                    waveAmplitudeBase = _runtimeMat.GetFloat(WaveAmplitudeID);

                if (_runtimeMat.HasProperty(ColorID))
                    _liquidColor = _runtimeMat.GetColor(ColorID);
                if (_runtimeMat.HasProperty(SurfaceColorID))
                    _surfaceColor = _runtimeMat.GetColor(SurfaceColorID);
                if (_runtimeMat.HasProperty(BackWaveColorID))
                    _backWaveColor = _runtimeMat.GetColor(BackWaveColorID);
            }
            else
            {
                _usesLiquidShader = false;
            }
        }

        /// <summary>
        /// Updates the fluid level (0 -> 1). Uses shader _FillAmount when available,
        /// falling back cleanly to Image.fillAmount if a standard UI material is used.
        /// </summary>
        public void SetFill(float normalizedValue)
        {
            _currentFill = Mathf.Clamp01(normalizedValue);

            if (_usesLiquidShader)
            {
                ApplyFloat(FillAmountID, _currentFill);
            }
            else if (_image != null && _image.type == Image.Type.Filled)
            {
                _image.fillAmount = _currentFill;
            }
        }

        /// <summary>
        /// Dynamically updates liquid body, surface foam/meniscus, and back-wave colors.
        /// </summary>
        public void SetLiquidColors(Color bodyColor, Color surfaceColor, Color backWaveColor)
        {
            _liquidColor = bodyColor;
            _surfaceColor = surfaceColor;
            _backWaveColor = backWaveColor;
            _hasColorOverride = true;

            if (_usesLiquidShader)
            {
                ApplyColor(ColorID, _liquidColor);
                ApplyColor(SurfaceColorID, _surfaceColor);
                ApplyColor(BackWaveColorID, _backWaveColor);
            }
            else if (_image != null)
            {
                _image.color = bodyColor;
            }
        }

        /// <summary>
        /// Injects an inertial slosh impulse from player strafing, dodge rolls,
        /// footsteps, damage hits, or sudden locomotive jolts.
        /// </summary>
        public void AddMotionImpulse(float horizontalVelocityOrImpulse)
        {
            _wobbleVelocity += horizontalVelocityOrImpulse * movementSensitivity;
            float maxVel = maxWobble * 12f;
            _wobbleVelocity = Mathf.Clamp(_wobbleVelocity, -maxVel, maxVel);
        }

        /// <summary>
        /// Controls subtle continuous liquid vibration caused by the moving train.
        /// </summary>
        public void SetTrainRumble(float intensity, float frequency = -1f)
        {
            trainRumbleIntensity = Mathf.Clamp01(intensity);
            if (frequency > 0f)
                trainRumbleFrequency = frequency;
        }

        private void Update()
        {
            if (!_usesLiquidShader || _runtimeMat == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            // Ambient locomotive sway torque (dual-frequency rail clatter)
            float externalForce = 0f;
            if (trainRumbleIntensity > 0.001f)
            {
                float t = Time.time * trainRumbleFrequency + _rumblePhaseOffset;
                float sway = Mathf.Sin(t) * 0.65f + Mathf.Sin(t * 2.37f + 1.1f) * 0.35f;
                externalForce = sway * trainRumbleIntensity * 4.5f;
            }

            // Damped harmonic spring integration: a = -k*x - c*v + F_ext
            float accel = (-springStiffness * _wobblePosition) - (springDamping * _wobbleVelocity) + externalForce;
            _wobbleVelocity += accel * dt;
            _wobblePosition += _wobbleVelocity * dt;

            if (Mathf.Abs(_wobblePosition) > maxWobble)
            {
                _wobblePosition = Mathf.Sign(_wobblePosition) * maxWobble;
                _wobbleVelocity *= -0.35f;
            }

            ApplyFloat(WobbleID, _wobblePosition);

            // Slightly boost wave crest amplitude during intense sloshing
            float sloshBoost = Mathf.Clamp01(Mathf.Abs(_wobblePosition) / maxWobble) * 0.022f;
            ApplyFloat(WaveAmplitudeID, waveAmplitudeBase + sloshBoost);

            // Re-sync fill & colors onto materialForRendering in case Unity recreated the Mask stencil material
            Material renderMat = _image != null ? _image.materialForRendering : null;
            if (renderMat != null && renderMat != _runtimeMat && renderMat.HasProperty(FillAmountID))
            {
                renderMat.SetFloat(FillAmountID, _currentFill);
                if (_hasColorOverride)
                {
                    renderMat.SetColor(ColorID, _liquidColor);
                    renderMat.SetColor(SurfaceColorID, _surfaceColor);
                    renderMat.SetColor(BackWaveColorID, _backWaveColor);
                }
            }
        }

        private void ApplyFloat(int propertyId, float value)
        {
            if (_runtimeMat != null && _runtimeMat.HasProperty(propertyId))
                _runtimeMat.SetFloat(propertyId, value);

            if (_image != null)
            {
                Material renderMat = _image.materialForRendering;
                if (renderMat != null && renderMat != _runtimeMat && renderMat.HasProperty(propertyId))
                    renderMat.SetFloat(propertyId, value);
            }
        }

        private void ApplyColor(int propertyId, Color value)
        {
            if (_runtimeMat != null && _runtimeMat.HasProperty(propertyId))
                _runtimeMat.SetColor(propertyId, value);

            if (_image != null)
            {
                Material renderMat = _image.materialForRendering;
                if (renderMat != null && renderMat != _runtimeMat && renderMat.HasProperty(propertyId))
                    renderMat.SetColor(propertyId, value);
            }
        }

        private void OnDestroy()
        {
            if (_runtimeMat != null)
            {
                Destroy(_runtimeMat);
                _runtimeMat = null;
            }
        }
    }
}
