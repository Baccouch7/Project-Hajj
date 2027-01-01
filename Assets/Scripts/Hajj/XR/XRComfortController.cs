using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace HajjVR.XR
{
    public enum ComfortLocomotionPreset
    {
        TeleportAndSnapTurn,
        ContinuousWithVignetteAndSnapTurn
    }

    /// <summary>
    /// Controleur de confort et d'ergonomie VR (AA6.C1) :
    /// gere la bascule Teleportation / Deplacement continu + Vignette anti-cinetose + Snap Turn.
    /// </summary>
    public sealed class XRComfortController : MonoBehaviour
    {
        [Header("Fournisseurs de locomotion XRI")]
        [SerializeField] private TeleportationProvider teleportationProvider;
        [SerializeField] private ContinuousMoveProvider continuousMoveProvider;
        [SerializeField] private SnapTurnProvider snapTurnProvider;
        [SerializeField] private GameObject tunnelingVignetteObject;
        [SerializeField] private ComfortLocomotionPreset defaultPreset = ComfortLocomotionPreset.ContinuousWithVignetteAndSnapTurn;

        public ComfortLocomotionPreset CurrentPreset { get; private set; }

        public event Action<ComfortLocomotionPreset> PresetChanged;

        private void Awake()
        {
            if (teleportationProvider == null)
            {
                teleportationProvider = FindAnyObjectByType<TeleportationProvider>(FindObjectsInactive.Include);
            }

            if (continuousMoveProvider == null)
            {
                continuousMoveProvider = FindAnyObjectByType<ContinuousMoveProvider>(FindObjectsInactive.Include);
            }

            if (snapTurnProvider == null)
            {
                snapTurnProvider = FindAnyObjectByType<SnapTurnProvider>(FindObjectsInactive.Include);
            }

            if (tunnelingVignetteObject == null)
            {
                TunnelingVignetteController vignette = FindAnyObjectByType<TunnelingVignetteController>(FindObjectsInactive.Include);
                if (vignette != null)
                {
                    tunnelingVignetteObject = vignette.gameObject;
                }
            }
        }

        private void Start()
        {
            ApplyPreset(defaultPreset);
        }

        public void ApplyPreset(ComfortLocomotionPreset preset)
        {
            CurrentPreset = preset;

            if (teleportationProvider != null)
            {
                teleportationProvider.enabled = true;
            }

            if (snapTurnProvider != null)
            {
                snapTurnProvider.enabled = true;
            }

            bool enableContinuous = preset == ComfortLocomotionPreset.ContinuousWithVignetteAndSnapTurn;
            if (continuousMoveProvider != null)
            {
                continuousMoveProvider.enabled = enableContinuous;
            }

            if (tunnelingVignetteObject != null)
            {
                tunnelingVignetteObject.SetActive(enableContinuous);
            }

            PresetChanged?.Invoke(preset);
        }

        public void TogglePreset()
        {
            ApplyPreset(CurrentPreset == ComfortLocomotionPreset.TeleportAndSnapTurn
                ? ComfortLocomotionPreset.ContinuousWithVignetteAndSnapTurn
                : ComfortLocomotionPreset.TeleportAndSnapTurn);
        }
    }
}
