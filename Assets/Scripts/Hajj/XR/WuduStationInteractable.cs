using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HajjVR.XR
{
    /// <summary>
    /// Station d'ablutions (Wudu) a accomplir avant la priere des 2 Raka'at.
    /// Validation par rayon VR (XRSimpleInteractable), proximite (~1.5s) ou touche F en mode bureau.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class WuduStationInteractable : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Renderer statusRingRenderer;
        [SerializeField, Min(1f)] private float interactRadius = 3.0f;
        [SerializeField, Min(0.5f)] private float holdDurationSeconds = 1.5f;

        [Header("Couleurs")]
        [SerializeField] private Color readyColor = new Color(0.16f, 0.78f, 0.96f, 1f);
        [SerializeField] private Color completedColor = new Color(0.18f, 0.85f, 0.44f, 1f);

        [Header("Evenements")]
        [SerializeField] private UnityEvent onWuduCompleted = new UnityEvent();

        private XRSimpleInteractable _interactable;
        private Material _ringMaterial;
        private float _stayTimer;
        private Text _labelText;
        private Transform _labelTransform;
        private HajjGuideManager _guideManager;

        public bool IsWuduCompleted { get; private set; }

        public event Action WuduCompleted;

        private void Awake()
        {
            _guideManager = FindAnyObjectByType<HajjGuideManager>();
            _interactable = GetComponent<XRSimpleInteractable>();
            if (_interactable == null)
            {
                _interactable = gameObject.AddComponent<XRSimpleInteractable>();
            }

            if (statusRingRenderer != null)
            {
                _ringMaterial = statusRingRenderer.material;
            }

            BuildFloatingLabel();
            RefreshVisuals();
        }

        private void OnEnable()
        {
            if (_interactable != null)
            {
                _interactable.selectEntered.AddListener(OnRaySelected);
            }
        }

        private void OnDisable()
        {
            if (_interactable != null)
            {
                _interactable.selectEntered.RemoveListener(OnRaySelected);
            }
        }

        private void OnDestroy()
        {
            if (_ringMaterial != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_ringMaterial);
                }
                else
                {
                    DestroyImmediate(_ringMaterial);
                }
            }
        }

        public void Configure(Renderer ringRenderer)
        {
            statusRingRenderer = ringRenderer;
            if (statusRingRenderer != null && _ringMaterial == null)
            {
                _ringMaterial = statusRingRenderer.material;
            }

            RefreshVisuals();
        }

        private void Update()
        {
            if (_labelTransform != null && Camera.main != null)
            {
                Vector3 toCam = _labelTransform.position - Camera.main.transform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.01f)
                {
                    _labelTransform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                }
            }

            if (IsWuduCompleted)
            {
                return;
            }

            Transform viewer = ResolveViewer();
            if (viewer == null)
            {
                return;
            }

            Vector3 delta = viewer.position - transform.position;
            delta.y = 0f;
            bool inRange = delta.sqrMagnitude <= interactRadius * interactRadius;

            if (inRange)
            {
                if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
                {
                    CompleteWudu();
                    return;
                }

                _stayTimer += Time.deltaTime;
                if (_stayTimer >= holdDurationSeconds)
                {
                    CompleteWudu();
                }
            }
            else
            {
                _stayTimer = 0f;
            }
        }

        private void OnRaySelected(SelectEnterEventArgs args)
        {
            CompleteWudu();
        }

        public void CompleteWudu()
        {
            if (IsWuduCompleted)
            {
                return;
            }

            IsWuduCompleted = true;
            RefreshVisuals();
            onWuduCompleted.Invoke();
            WuduCompleted?.Invoke();
        }

        private void BuildFloatingLabel()
        {
            GameObject labelGo = new GameObject("Wudu_Label");
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            labelGo.transform.localScale = Vector3.one * 0.0022f;
            _labelTransform = labelGo.transform;

            Canvas canvas = labelGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform rect = labelGo.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(680f, 180f);

            Image bg = labelGo.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.06f, 0.08f, 0.88f);
            bg.raycastTarget = false;

            GameObject textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(labelGo.transform, false);
            RectTransform textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(18f, 10f);
            textRect.offsetMax = new Vector2(-18f, -10f);

            _labelText = textGo.GetComponent<Text>();
            _labelText.font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI" }, 30);
            _labelText.fontSize = 28;
            _labelText.alignment = TextAnchor.MiddleCenter;
            _labelText.color = Color.white;
            _labelText.supportRichText = false;
            _labelText.raycastTarget = false;
        }

        private void RefreshVisuals()
        {
            if (_ringMaterial != null)
            {
                Color target = IsWuduCompleted ? completedColor : readyColor;
                if (_ringMaterial.HasProperty("_BaseColor"))
                {
                    _ringMaterial.SetColor("_BaseColor", target);
                }
                else
                {
                    _ringMaterial.color = target;
                }
            }

            if (_labelText != null)
            {
                string ar = HajjArabicText.ShapeForDisplay(IsWuduCompleted ? "تم الوضوء" : "محطة الوضوء", 30);
                string fr = IsWuduCompleted ? "Wudu accompli ✓" : "Faire Wudu avant la prière";
                _labelText.text = $"{ar}\n{fr}";
            }
        }

        private Transform ResolveViewer()
        {
            if (Camera.main != null && Camera.main.isActiveAndEnabled)
            {
                return Camera.main.transform;
            }

            return _guideManager != null ? _guideManager.transform : null;
        }
    }
}
