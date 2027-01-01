using UnityEngine;

namespace HajjVR.XR
{
    /// <summary>
    /// Representation humanoide VR de l'utilisateur en Ihram (AA3.C5) :
    /// suit la tete (HMD) et les deux controleurs/mains sans obstruer la camera.
    /// </summary>
    public sealed class HajjVRAvatar : MonoBehaviour
    {
        [Header("Cibles de suivi XR")]
        [SerializeField] private Transform headTarget;
        [SerializeField] private Transform leftHandTarget;
        [SerializeField] private Transform rightHandTarget;

        [Header("Segments de l'avatar")]
        [SerializeField] private Transform torsoTransform;
        [SerializeField] private Transform leftHandVisual;
        [SerializeField] private Transform rightHandVisual;
        [SerializeField] private float torsoHeadOffsetY = -0.45f;
        [SerializeField] private float torsoBackOffset = -0.06f;
        [SerializeField] private float turnSmoothness = 12f;

        public void Configure(
            Transform head,
            Transform leftHand,
            Transform rightHand,
            Transform torso,
            Transform leftVisual,
            Transform rightVisual)
        {
            headTarget = head;
            leftHandTarget = leftHand;
            rightHandTarget = rightHand;
            torsoTransform = torso;
            leftHandVisual = leftVisual;
            rightHandVisual = rightVisual;

            SetVisualVisible(torsoTransform, false);
            SetVisualVisible(leftHandVisual, true);
            SetVisualVisible(rightHandVisual, true);
        }

        private static void SetVisualVisible(Transform visual, bool visible)
        {
            if (visual == null)
            {
                return;
            }

            foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = visible;
            }
        }

        private void LateUpdate()
        {
            UpdateTorso();
            SyncHand(leftHandTarget, leftHandVisual);
            SyncHand(rightHandTarget, rightHandVisual);
        }

        private void UpdateTorso()
        {
            if (headTarget == null || torsoTransform == null)
            {
                return;
            }

            Vector3 flatForward = headTarget.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f)
            {
                flatForward = Vector3.forward;
            }
            else
            {
                flatForward.Normalize();
            }

            Quaternion targetYaw = Quaternion.LookRotation(flatForward, Vector3.up);
            torsoTransform.rotation = Quaternion.Slerp(
                torsoTransform.rotation,
                targetYaw,
                1f - Mathf.Exp(-turnSmoothness * Time.deltaTime));

            Vector3 desiredPosition = headTarget.position +
                Vector3.up * torsoHeadOffsetY +
                flatForward * torsoBackOffset;
            desiredPosition.y = Mathf.Max(0.7f, desiredPosition.y);
            torsoTransform.position = desiredPosition;
        }

        private static void SyncHand(Transform target, Transform visual)
        {
            if (target == null || visual == null)
            {
                return;
            }

            visual.SetPositionAndRotation(target.position, target.rotation);
        }
    }
}
