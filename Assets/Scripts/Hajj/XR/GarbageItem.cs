using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HajjVR.XR
{
    /// <summary>
    /// Dechet / sac poubelle (garbage-bag) place autour de la Kaaba.
    /// Saisissable en VR (proche et loin) avec les deux mains via XRGrabInteractable.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(Collider), typeof(XRGrabInteractable))]
    public sealed class GarbageItem : MonoBehaviour
    {
        [SerializeField] private string itemLabel = "Sac poubelle";
        [SerializeField] private float resetBelowY = -0.8f;

        private XRGrabInteractable _grab;
        private Rigidbody _rb;
        private Vector3 _homePosition;
        private Quaternion _homeRotation;

        public string ItemLabel => itemLabel;
        public bool IsPickedUp { get; private set; }
        public bool IsDisposed { get; private set; }

        public event Action<GarbageItem> PickedUp;
        public event Action<GarbageItem> Disposed;

        private void Awake()
        {
            _grab = GetComponent<XRGrabInteractable>();
            _rb = GetComponent<Rigidbody>();
            _homePosition = transform.position;
            _homeRotation = transform.rotation;
        }

        private void OnEnable()
        {
            if (_grab != null)
            {
                _grab.selectEntered.AddListener(OnSelected);
                _grab.selectExited.AddListener(OnReleased);
            }
        }

        private void OnDisable()
        {
            if (_grab != null)
            {
                _grab.selectEntered.RemoveListener(OnSelected);
                _grab.selectExited.RemoveListener(OnReleased);
            }
        }

        private void Update()
        {
            if (IsDisposed)
            {
                return;
            }

            if (transform.position.y < resetBelowY && (_grab == null || !_grab.isSelected))
            {
                ResetToHome();
            }
        }

        public void Configure(string label)
        {
            itemLabel = label;
        }

        public void MarkPickedUp()
        {
            if (IsPickedUp || IsDisposed)
            {
                return;
            }

            IsPickedUp = true;
            Debug.Log($"[Nettoyage] Déchet ramassé : {name}", this);
            PickedUp?.Invoke(this);
        }

        public void MarkDisposed()
        {
            if (IsDisposed)
            {
                return;
            }

            if (!IsPickedUp)
            {
                IsPickedUp = true;
                PickedUp?.Invoke(this);
            }

            IsDisposed = true;
            Debug.Log($"[Nettoyage] Déchet jeté dans la poubelle : {name}", this);
            Disposed?.Invoke(this);
            gameObject.SetActive(false);
        }

        public void ResetToHome()
        {
            IsPickedUp = false;
            IsDisposed = false;
            gameObject.SetActive(true);

            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }

            transform.SetPositionAndRotation(_homePosition, _homeRotation);
        }

        private void OnSelected(SelectEnterEventArgs args)
        {
            MarkPickedUp();
        }

        private void OnReleased(SelectExitEventArgs args)
        {
            if (_rb != null && !_rb.isKinematic)
            {
                _rb.linearVelocity = Vector3.ClampMagnitude(_rb.linearVelocity, 6f);
            }
        }
    }
}
