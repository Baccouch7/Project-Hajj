using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HajjVR.XR
{
    public enum RitualMilestoneId
    {
        HajarAlAswad,
        RuknYamani,
        MaqamIbrahim,
        HijrIsmail
    }

    /// <summary>
    /// Jeton pedagogique saisissable en VR (proche ou a distance) representant un repere du Tawaf.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(Collider), typeof(XRGrabInteractable))]
    public sealed class RitualTokenInteractable : MonoBehaviour
    {
        [SerializeField] private RitualMilestoneId milestoneId = RitualMilestoneId.HajarAlAswad;
        [SerializeField] private string arabicLabel = "الحجر الأسود";
        [SerializeField] private string frenchLabel = "Hajar al-Aswad";
        [SerializeField] private float resetBelowY = -0.5f;

        private Vector3 _homePosition;
        private Quaternion _homeRotation;
        private Rigidbody _rigidbody;
        private XRGrabInteractable _grabInteractable;

        public RitualMilestoneId MilestoneId => milestoneId;
        public string ArabicLabel => arabicLabel;
        public string FrenchLabel => frenchLabel;

        private void Awake()
        {
            _homePosition = transform.localPosition;
            _homeRotation = transform.localRotation;
            _rigidbody = GetComponent<Rigidbody>();
            _grabInteractable = GetComponent<XRGrabInteractable>();
        }

        private void OnEnable()
        {
            if (_grabInteractable != null)
            {
                _grabInteractable.selectExited.AddListener(OnSelectExited);
            }
        }

        private void OnDisable()
        {
            if (_grabInteractable != null)
            {
                _grabInteractable.selectExited.RemoveListener(OnSelectExited);
            }
        }

        private void Update()
        {
            if (transform.position.y < resetBelowY && !_grabInteractable.isSelected)
            {
                ResetToHome();
            }
        }

        public void Configure(RitualMilestoneId id, string arabic, string french)
        {
            milestoneId = id;
            arabicLabel = arabic;
            frenchLabel = french;
        }

        public void ResetToHome()
        {
            if (_rigidbody != null)
            {
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
            }

            transform.SetLocalPositionAndRotation(_homePosition, _homeRotation);
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            // Evite une derive infinie si l'utilisateur lache doucement le jeton hors d'un socket
            if (_rigidbody != null && !_rigidbody.isKinematic)
            {
                _rigidbody.linearVelocity = Vector3.ClampMagnitude(_rigidbody.linearVelocity, 4f);
            }
        }
    }
}
