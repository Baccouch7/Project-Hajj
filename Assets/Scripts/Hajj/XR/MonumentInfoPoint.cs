using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HajjVR.XR
{
    /// <summary>
    /// Point d'information interactif pour les monuments autour de la Kaaba
    /// (Maqam Ibrahim, Hijr Ismail, Rukn Yamani, Hajar al-Aswad).
    /// Affiche une fiche pedagogique (role + regle) a l'approche ou au pointage par rayon VR.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class MonumentInfoPoint : MonoBehaviour
    {
        [Header("Contenu pedagogique")]
        [SerializeField] private string arabicTitle = "مقام إبراهيم";
        [SerializeField] private string frenchTitle = "Maqam Ibrahim";
        [SerializeField, TextArea(2, 4)] private string roleDescription = "Station ou Ibrahim (AS) s'est tenu lors de la construction de la Kaaba.";
        [SerializeField, TextArea(2, 4)] private string ruleDescription = "Regle : Prier 2 Raka'at derriere ce lieu apres le tour de Tawaf.";

        [Header("Detection")]
        [SerializeField, Min(1f)] private float proximityRadius = 3.8f;
        [SerializeField] private float cardHeightOffset = 2.4f;

        private XRSimpleInteractable _interactable;
        private GameObject _infoCardRoot;
        private Text _cardText;
        private bool _isRayHovered;
        private bool _isProximityActive;
        private bool _hasBeenInspected;
        private HajjGuideManager _guideManager;

        public string FrenchTitle => frenchTitle;
        public bool HasBeenInspected => _hasBeenInspected;

        public event Action<MonumentInfoPoint> Inspected;

        private void Awake()
        {
            _guideManager = FindAnyObjectByType<HajjGuideManager>();
            EnsureXrInteractable();
            BuildFloatingCard();
            SetCardVisible(false);
        }

        private void OnEnable()
        {
            if (_interactable != null)
            {
                _interactable.hoverEntered.AddListener(OnRayHoverEntered);
                _interactable.hoverExited.AddListener(OnRayHoverExited);
                _interactable.selectEntered.AddListener(OnRaySelected);
            }
        }

        private void OnDisable()
        {
            if (_interactable != null)
            {
                _interactable.hoverEntered.RemoveListener(OnRayHoverEntered);
                _interactable.hoverExited.RemoveListener(OnRayHoverExited);
                _interactable.selectEntered.RemoveListener(OnRaySelected);
            }
        }

        public void Configure(string titleAr, string titleFr, string role, string rule, float radius = 3.8f)
        {
            arabicTitle = titleAr;
            frenchTitle = titleFr;
            roleDescription = role;
            ruleDescription = rule;
            proximityRadius = Mathf.Max(1.5f, radius);
            RefreshCardText();
        }

        private void Update()
        {
            Transform viewer = ResolveActiveViewer();
            if (viewer != null)
            {
                Vector3 delta = viewer.position - transform.position;
                delta.y = 0f;
                bool near = delta.sqrMagnitude <= proximityRadius * proximityRadius;
                if (near != _isProximityActive)
                {
                    _isProximityActive = near;
                    UpdateCardVisibility();
                }
            }

            if (_infoCardRoot != null && _infoCardRoot.activeSelf && Camera.main != null)
            {
                Vector3 toCam = _infoCardRoot.transform.position - Camera.main.transform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.01f)
                {
                    _infoCardRoot.transform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                }
            }
        }

        private void EnsureXrInteractable()
        {
            _interactable = GetComponent<XRSimpleInteractable>();
            if (_interactable == null)
            {
                _interactable = gameObject.AddComponent<XRSimpleInteractable>();
            }
        }

        private void BuildFloatingCard()
        {
            _infoCardRoot = new GameObject($"{name}_InfoCard");
            _infoCardRoot.transform.SetParent(transform, false);
            _infoCardRoot.transform.localPosition = new Vector3(0f, cardHeightOffset, 0f);
            _infoCardRoot.transform.localScale = Vector3.one * 0.0024f;

            Canvas canvas = _infoCardRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform rect = _infoCardRoot.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(920f, 380f);

            Image bg = _infoCardRoot.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.07f, 0.09f, 0.92f);
            bg.raycastTarget = false;

            GameObject borderGo = new GameObject("GoldAccent", typeof(RectTransform), typeof(Image));
            borderGo.transform.SetParent(_infoCardRoot.transform, false);
            RectTransform borderRect = borderGo.GetComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0f, 1f);
            borderRect.anchorMax = new Vector2(1f, 1f);
            borderRect.pivot = new Vector2(0.5f, 1f);
            borderRect.sizeDelta = new Vector2(0f, 10f);
            borderGo.GetComponent<Image>().color = new Color(0.88f, 0.65f, 0.22f, 1f);

            GameObject textGo = new GameObject("InfoText", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(_infoCardRoot.transform, false);
            RectTransform textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(28f, 20f);
            textRect.offsetMax = new Vector2(-28f, -24f);

            _cardText = textGo.GetComponent<Text>();
            _cardText.font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI" }, 34);
            _cardText.fontSize = 30;
            _cardText.resizeTextForBestFit = true;
            _cardText.resizeTextMinSize = 20;
            _cardText.resizeTextMaxSize = 32;
            _cardText.alignment = TextAnchor.MiddleCenter;
            _cardText.color = Color.white;
            _cardText.supportRichText = false;
            _cardText.raycastTarget = false;

            RefreshCardText();
        }

        private void RefreshCardText()
        {
            if (_cardText == null)
            {
                return;
            }

            string shapedAr = HajjArabicText.ShapeForDisplay(arabicTitle, 36);
            _cardText.text = $"{shapedAr}\n{frenchTitle}\n\n{roleDescription}\n{ruleDescription}";
        }

        private void OnRayHoverEntered(HoverEnterEventArgs args)
        {
            _isRayHovered = true;
            UpdateCardVisibility();
        }

        private void OnRayHoverExited(HoverExitEventArgs args)
        {
            _isRayHovered = false;
            UpdateCardVisibility();
        }

        private void OnRaySelected(SelectEnterEventArgs args)
        {
            _isRayHovered = true;
            UpdateCardVisibility();
        }

        private void UpdateCardVisibility()
        {
            bool visible = _isRayHovered || _isProximityActive;
            SetCardVisible(visible);

            if (visible && !_hasBeenInspected)
            {
                _hasBeenInspected = true;
                Inspected?.Invoke(this);
            }
        }

        private void SetCardVisible(bool visible)
        {
            if (_infoCardRoot != null && _infoCardRoot.activeSelf != visible)
            {
                _infoCardRoot.SetActive(visible);
            }
        }

        private Transform ResolveActiveViewer()
        {
            if (Camera.main != null && Camera.main.isActiveAndEnabled)
            {
                return Camera.main.transform;
            }

            return _guideManager != null ? _guideManager.transform : null;
        }
    }
}
