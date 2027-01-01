using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace HajjVR.XR
{
    /// <summary>
    /// Verifie de maniere reversible si tous les sockets de l'atelier sont occupes
    /// et active/desactive l'indicateur visuel AssemblageOK (Chapitre 6, section 3.3 — AA3.5).
    /// Adapte aux 4 sockets de l'atelier Hajj (fonctionne pour tout tableau non vide).
    /// </summary>
    public sealed class AssemblyStatus : MonoBehaviour
    {
        [SerializeField] private XRSocketInteractor[] sockets;
        [SerializeField] private GameObject successIndicator;

        public bool IsComplete { get; private set; }

        public void Configure(XRSocketInteractor[] targetSockets, GameObject indicator)
        {
            sockets = targetSockets;
            successIndicator = indicator;
            if (successIndicator != null)
            {
                successIndicator.SetActive(false);
            }

            IsComplete = false;
        }

        private void Update()
        {
            bool complete = sockets != null && sockets.Length > 0;
            if (complete)
            {
                foreach (XRSocketInteractor socket in sockets)
                {
                    if (socket == null || !socket.hasSelection)
                    {
                        complete = false;
                        break;
                    }
                }
            }

            IsComplete = complete;
            if (successIndicator != null && successIndicator.activeSelf != complete)
            {
                successIndicator.SetActive(complete);
            }
        }
    }
}
