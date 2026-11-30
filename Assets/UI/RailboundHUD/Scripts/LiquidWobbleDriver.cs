using UnityEngine;
using UnityEngine.UI;

namespace Railbound.UI.RailboundHUD
{
    /// <summary>
    /// Simulates damped spring-harmonic liquid slosh (_Wobble), fill level (_FillAmount),
    /// and dynamic color shifting on Unity UI Images using UI_LiquidWave.shader.
    /// Synchronizes both the runtime material instance and Image.materialForRendering
    /// so masked UI vessels animate cleanly with zero per-frame allocations.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public class LiquidWobbleDriver : MonoBehaviour
    {
        [Header("Spring-Damper Slosh Physics")]
        [SerializeField] private float springStiffness = 55f;
        [SerializeField] private float springDamping = 4.2f;
        [SerializeField] private float movementSensitivity = 0.22f;
        [Range(0.05f, 0.35f)]
        [SerializeField] private float maxWobble = 0.28f;

        [Header("Ambient Train Vibration")]
        [Range(0f, 1f)]
        [SerializeField] private float trainRumbleIntensity = 0f;
        [SerializeField] private float trainRumbleFrequency = 2.6f;
        [SerializeField] private float waveAmplitudeBase = 0.032f;

        private Image _image;
        private Material _runtimeMat;
        private bool _usesLiquidShader;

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

        private void OnEnable()
        {
            if (_image == null) _image = GetComponent<Image>();
            if (_runtimeMat == null) InitializeRuntimeMaterial();

            if (_usesLiquidShader)
            {
                ApplyFloat(FillAmountID, _currentFill);
                ApplyFloat(WobbleID, _wobblePosition);
                if (_hasColorOverride)
                {
                    ApplyColor(ColorID, _liquidColor);
                    ApplyColor(SurfaceColorID, _surfaceColor);
                    ApplyColor(BackWaveColorID, _backWaveColor);
                }
            }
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

        public void SetFill(float normalizedValue)
        {
            _currentFill = Mathf.Clamp01(normalizedValue);

            if (_usesLiquidShader)
                ApplyFloat(FillAmountID, _currentFill);
            else if (_image != null && _image.type == Image.Type.Filled)
                _image.fillAmount = _currentFill;
        }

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

        public void AddMotionImpulse(float horizontalVelocityOrImpulse)
        {
            _wobbleVelocity += horizontalVelocityOrImpulse * movementSensitivity;
            float maxVel = maxWobble * 12f;
            _wobbleVelocity = Mathf.Clamp(_wobbleVelocity, -maxVel, maxVel);
        }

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

            float externalForce = 0f;
            if (trainRumbleIntensity > 0.001f)
            {
                float t = Time.time * trainRumbleFrequency + _rumblePhaseOffset;
                float sway = Mathf.Sin(t) * 0.65f + Mathf.Sin(t * 2.37f + 1.1f) * 0.35f;
                externalForce = sway * trainRumbleIntensity * 4.5f;
            }

            float accel = (-springStiffness * _wobblePosition) - (springDamping * _wobbleVelocity) + externalForce;
            _wobbleVelocity += accel * dt;
            _wobblePosition += _wobbleVelocity * dt;

            if (Mathf.Abs(_wobblePosition) > maxWobble)
            {
                _wobblePosition = Mathf.Sign(_wobblePosition) * maxWobble;
                _wobbleVelocity *= -0.35f;
            }

            ApplyFloat(WobbleID, _wobblePosition);

            float sloshBoost = Mathf.Clamp01(Mathf.Abs(_wobblePosition) / maxWobble) * 0.022f;
            ApplyFloat(WaveAmplitudeID, waveAmplitudeBase + sloshBoost);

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
