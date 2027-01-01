using UnityEngine;
using UnityEngine.InputSystem;

namespace HajjVR.XR
{
    /// <summary>
    /// Pilote le parametre float "Grip" d'un Animator de main 3D (Blend Tree 1D MainOuverte/MainFermee)
    /// a partir de l'action Select Value du controleur XR (Chapitre 6, section 1.1.C).
    /// Ce montage anime les doigts via le grip sans utiliser de hand tracking.
    /// </summary>
    public sealed class ControllerHandAnimator : MonoBehaviour
    {
        [SerializeField] private Animator handAnimator;
        [SerializeField] private InputActionReference gripValue;

        private static readonly int Grip = Animator.StringToHash("Grip");

        public void Configure(Animator animator, InputActionReference gripAction)
        {
            handAnimator = animator;
            gripValue = gripAction;
        }

        private void Awake()
        {
            if (handAnimator == null)
            {
                handAnimator = GetComponentInChildren<Animator>();
            }
        }

        private void Update()
        {
            if (handAnimator == null || gripValue == null || gripValue.action == null)
            {
                return;
            }

            float value = Mathf.Clamp01(gripValue.action.ReadValue<float>());
            handAnimator.SetFloat(Grip, value, 0.08f, Time.deltaTime);
        }
    }
}
