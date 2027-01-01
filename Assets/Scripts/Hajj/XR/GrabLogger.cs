using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HajjVR.XR
{
    /// <summary>
    /// Journalise les evenements de selection/relachement d'un XRGrabInteractable dans la Console
    /// (Chapitre 6, section 2.3 — AA3.4).
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class GrabLogger : MonoBehaviour
    {
        private XRGrabInteractable _grab;

        private void Awake()
        {
            _grab = GetComponent<XRGrabInteractable>();
        }

        private void OnEnable()
        {
            if (_grab == null)
            {
                _grab = GetComponent<XRGrabInteractable>();
            }

            if (_grab != null)
            {
                _grab.selectEntered.AddListener(OnGrab);
                _grab.selectExited.AddListener(OnRelease);
            }
        }

        private void OnDisable()
        {
            if (_grab != null)
            {
                _grab.selectEntered.RemoveListener(OnGrab);
                _grab.selectExited.RemoveListener(OnRelease);
            }
        }

        private void OnGrab(SelectEnterEventArgs args)
        {
            string interactorName = args.interactorObject != null
                ? args.interactorObject.transform.name
                : "inconnu";
            Debug.Log($"{name} sélectionné par {interactorName}");
        }

        private void OnRelease(SelectExitEventArgs args)
        {
            Debug.Log($"{name} : fin de sélection");
        }
    }
}
