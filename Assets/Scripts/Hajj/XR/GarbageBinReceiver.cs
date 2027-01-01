using UnityEngine;

namespace HajjVR.XR
{
    /// <summary>
    /// Poubelle (garbage-can) recevant les dechets ramasses autour de la Kaaba.
    /// Detecte automatiquement tout GarbageItem depose ou lance dans sa zone de depot.
    /// </summary>
    public sealed class GarbageBinReceiver : MonoBehaviour
    {
        [Header("Parametres")]
        [SerializeField] private GarbageCleanupManager cleanupManager;
        [SerializeField] private Renderer highlightRingRenderer;
        [SerializeField] private Color readyColor = new Color(0.18f, 0.72f, 0.36f, 1f);
        [SerializeField] private Color flashColor = new Color(0.32f, 0.96f, 0.52f, 1f);

        private Material _ringMat;
        private float _flashTimer;

        public void Configure(GarbageCleanupManager manager, Renderer ringRenderer)
        {
            cleanupManager = manager;
            highlightRingRenderer = ringRenderer;
        }

        private void Awake()
        {
            if (cleanupManager == null)
            {
                cleanupManager = FindAnyObjectByType<GarbageCleanupManager>();
            }

            if (highlightRingRenderer != null && Application.isPlaying)
            {
                _ringMat = highlightRingRenderer.material;
                SetRingColor(readyColor);
            }
        }

        private void OnDestroy()
        {
            if (_ringMat != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_ringMat);
                }
                else
                {
                    DestroyImmediate(_ringMat);
                }
            }
        }

        private void Update()
        {
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                if (_flashTimer <= 0f)
                {
                    SetRingColor(readyColor);
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            TryDispose(other);
        }

        private void OnTriggerStay(Collider other)
        {
            TryDispose(other);
        }

        private void TryDispose(Collider other)
        {
            if (other == null)
            {
                return;
            }

            GarbageItem item = other.GetComponentInParent<GarbageItem>();
            if (item == null || item.IsDisposed)
            {
                return;
            }

            item.MarkDisposed();
            _flashTimer = 0.45f;
            SetRingColor(flashColor);

            if (cleanupManager != null)
            {
                cleanupManager.NotifyItemDisposed(item);
            }
        }

        private void SetRingColor(Color color)
        {
            if (_ringMat == null)
            {
                return;
            }

            if (_ringMat.HasProperty("_BaseColor"))
            {
                _ringMat.SetColor("_BaseColor", color);
            }
            else
            {
                _ringMat.color = color;
            }
        }
    }
}
