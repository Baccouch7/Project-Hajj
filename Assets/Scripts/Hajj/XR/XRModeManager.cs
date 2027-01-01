using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR;

namespace HajjVR.XR
{
    public sealed class XRModeManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameObject xrOrigin;
        [SerializeField] private Camera desktopCamera;
        [SerializeField] private Camera xrCamera;
        [SerializeField] private bool activateXrOriginIfConfiguredWhenForced = true;

        [Header("Events")]
        [SerializeField] private UnityEvent<bool> onModeChanged = new UnityEvent<bool>();

        private bool _isVrMode;

        public bool IsVrMode => _isVrMode;
        public GameObject XrOrigin => xrOrigin;
        public Camera DesktopCamera => desktopCamera;
        public Camera XrCamera => xrCamera;

        public event Action<bool> ModeChanged;

        private void Awake()
        {
            if (desktopCamera == null)
            {
                desktopCamera = Camera.main;
            }

            if (xrOrigin == null)
            {
                Debug.LogWarning("XRModeManager : XR Origin non assigne (mode bureau actif par defaut).", this);
            }
        }

        private void Start()
        {
            SetMode(DetectVrMode());
        }

        public void Configure(GameObject origin, Camera desktopCam, Camera vrCam)
        {
            xrOrigin = origin;
            desktopCamera = desktopCam;
            xrCamera = vrCam;
        }

        public bool DetectVrMode()
        {
            if (XRSettings.isDeviceActive)
            {
                return true;
            }

            return xrOrigin != null && xrCamera != null &&
                   (activateXrOriginIfConfiguredWhenForced || gameObject.activeInHierarchy);
        }

        public void SetMode(bool useVrMode)
        {
            if (useVrMode && xrCamera == null)
            {
                useVrMode = false;
            }

            _isVrMode = useVrMode;

            if (desktopCamera != null)
            {
                desktopCamera.enabled = !useVrMode;
                SetAudioListener(desktopCamera, !useVrMode);
                desktopCamera.gameObject.tag = useVrMode ? "Untagged" : "MainCamera";
                if (desktopCamera.gameObject != xrOrigin)
                {
                    desktopCamera.gameObject.SetActive(!useVrMode);
                }
            }

            if (xrCamera != null)
            {
                xrCamera.enabled = useVrMode;
                SetAudioListener(xrCamera, useVrMode);
                xrCamera.gameObject.tag = useVrMode ? "MainCamera" : "Untagged";
            }

            if (xrOrigin != null)
            {
                xrOrigin.SetActive(useVrMode);
            }

            onModeChanged.Invoke(useVrMode);
            ModeChanged?.Invoke(useVrMode);
        }

        private static void SetAudioListener(Camera cam, bool active)
        {
            AudioListener listener = cam.GetComponent<AudioListener>();
            if (listener != null)
            {
                listener.enabled = active;
            }
        }

        [ContextMenu("Detecter le mode XR")]
        private void DetectCurrentMode()
        {
            SetMode(DetectVrMode());
        }

        private void OnDrawGizmosSelected()
        {
            if (xrOrigin == null)
            {
                return;
            }

            Gizmos.color = _isVrMode
                ? new Color(0.2f, 0.9f, 1f, 0.8f)
                : new Color(1f, 0.7f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(xrOrigin.transform.position, Vector3.one);
        }
    }
}
