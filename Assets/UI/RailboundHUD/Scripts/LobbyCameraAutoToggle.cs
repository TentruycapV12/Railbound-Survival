using UnityEngine;

namespace Railbound.UI.RailboundHUD
{
    /// <summary>
    /// Keeps a fallback Lobby Camera active while no player camera is rendering
    /// (preventing "No cameras rendering" and uncleared UI framebuffer ghosting),
    /// and automatically disables itself as soon as a local Player camera spawns.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public class LobbyCameraAutoToggle : MonoBehaviour
    {
        private Camera _selfCamera;
        private AudioListener _selfListener;
        private Camera[] _cameraBuffer = new Camera[8];
        private float _checkTimer;

        private void Awake()
        {
            _selfCamera = GetComponent<Camera>();
            _selfListener = GetComponent<AudioListener>();
        }

        private void OnEnable()
        {
            EvaluateCameras();
        }

        private void LateUpdate()
        {
            _checkTimer -= Time.unscaledDeltaTime;
            if (_checkTimer > 0f) return;
            _checkTimer = 0.15f;

            EvaluateCameras();
        }

        private void EvaluateCameras()
        {
            if (_selfCamera == null) return;

            int total = Camera.allCamerasCount;
            if (total > _cameraBuffer.Length)
                _cameraBuffer = new Camera[total + 4];

            int count = Camera.GetAllCameras(_cameraBuffer);
            bool hasOtherActiveCamera = false;

            for (int i = 0; i < count; i++)
            {
                Camera cam = _cameraBuffer[i];
                if (cam != null && cam != _selfCamera && cam.enabled && cam.gameObject.activeInHierarchy)
                {
                    hasOtherActiveCamera = true;
                    break;
                }
            }

            bool shouldRender = !hasOtherActiveCamera;
            if (_selfCamera.enabled != shouldRender)
                _selfCamera.enabled = shouldRender;

            if (_selfListener != null && _selfListener.enabled != shouldRender)
                _selfListener.enabled = shouldRender;
        }
    }
}
