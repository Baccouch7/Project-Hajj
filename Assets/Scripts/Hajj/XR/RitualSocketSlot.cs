using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace HajjVR.XR
{
    /// <summary>
    /// Emplacement d'ancrage XR (XRSocketInteractor) verifiant que l'utilisateur place
    /// le bon repere du Tawaf au bon endroit sur la maquette d'orientation.
    /// </summary>
    public sealed class RitualSocketSlot : XRSocketInteractor
    {
        [Header("Validation du repere")]
        [SerializeField] private RitualMilestoneId expectedMilestone = RitualMilestoneId.HajarAlAswad;
        [SerializeField] private bool rejectWrongTokenOnHover = false;
        [SerializeField] private Renderer indicatorRenderer;
        [SerializeField] private Color idleColor = new Color(0.35f, 0.55f, 0.72f, 1f);
        [SerializeField] private Color validColor = new Color(0.18f, 0.82f, 0.45f, 1f);
        [SerializeField] private Color invalidColor = new Color(0.88f, 0.28f, 0.22f, 1f);

        private Material _indicatorInstance;

        public RitualMilestoneId ExpectedMilestone => expectedMilestone;
        public bool IsCorrectlyAnchored { get; private set; }

        public event Action<RitualSocketSlot, bool> AnchorStateChanged;

        protected override void Awake()
        {
            base.Awake();
            if (indicatorRenderer != null)
            {
                _indicatorInstance = indicatorRenderer.material;
                SetIndicatorColor(idleColor);
            }
        }

        protected override void OnDestroy()
        {
            if (_indicatorInstance != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_indicatorInstance);
                }
                else
                {
                    DestroyImmediate(_indicatorInstance);
                }
            }

            base.OnDestroy();
        }

        public void Configure(RitualMilestoneId milestone, Renderer indicator)
        {
            expectedMilestone = milestone;
            indicatorRenderer = indicator;
            if (indicatorRenderer != null && Application.isPlaying && _indicatorInstance == null)
            {
                _indicatorInstance = indicatorRenderer.material;
                SetIndicatorColor(idleColor);
            }
        }

        public override bool CanHover(IXRHoverInteractable interactable)
        {
            if (!base.CanHover(interactable))
            {
                return false;
            }

            return !rejectWrongTokenOnHover || MatchesExpectedToken(interactable as Component);
        }

        public override bool CanSelect(IXRSelectInteractable interactable)
        {
            return base.CanSelect(interactable) && interactable is Component comp && comp.GetComponent<RitualTokenInteractable>() != null;
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            bool valid = MatchesExpectedToken(args.interactableObject as Component);
            IsCorrectlyAnchored = valid;
            SetIndicatorColor(valid ? validColor : invalidColor);
            AnchorStateChanged?.Invoke(this, valid);
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            IsCorrectlyAnchored = false;
            SetIndicatorColor(idleColor);
            AnchorStateChanged?.Invoke(this, false);
        }

        private bool MatchesExpectedToken(Component interactableComponent)
        {
            if (interactableComponent == null)
            {
                return false;
            }

            RitualTokenInteractable token = interactableComponent.GetComponent<RitualTokenInteractable>();
            return token != null && token.MilestoneId == expectedMilestone;
        }

        private void SetIndicatorColor(Color color)
        {
            if (_indicatorInstance == null)
            {
                return;
            }

            if (_indicatorInstance.HasProperty("_BaseColor"))
            {
                _indicatorInstance.SetColor("_BaseColor", color);
            }
            else
            {
                _indicatorInstance.color = color;
            }
        }
    }
}
