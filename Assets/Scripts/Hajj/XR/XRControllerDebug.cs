using UnityEngine;

namespace HajjVR.XR
{
    /// <summary>
    /// Diagnostic de transformation d'un controleur XR : position, rotation et direction avant
    /// (Cours "XR Origin et Camera", sections 4.3 et 4.4).
    /// Desactive par defaut pour ne pas saturer la Console ; cocher Log Every Frame pour tester.
    /// </summary>
    public sealed class XRControllerDebug : MonoBehaviour
    {
        [SerializeField] private bool logEveryFrame = false;

        private void Update()
        {
            if (!logEveryFrame)
            {
                return;
            }

            LogTransform();
        }

        [ContextMenu("Afficher position, rotation et forward")]
        public void LogTransform()
        {
            Vector3 position = transform.position;
            Vector3 rotation = transform.eulerAngles;
            Vector3 direction = transform.forward;
            Debug.Log($"[{name}] Position : {position} | Rotation : {rotation} | Forward : {direction}");
        }
    }
}
