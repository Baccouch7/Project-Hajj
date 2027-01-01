using UnityEngine;

namespace Hajj.Tawaf
{
    /// <summary>
    /// Source unique de verite geometrique pour les couloirs circulaires du Tawaf
    /// et le repere du Hajar al-Aswad.
    /// </summary>
    public sealed class TawafPath : MonoBehaviour
    {
        [Header("Centre du Tawaf")]
        [SerializeField] private Transform kaaba;

        [Header("Trajectoire (degagee du socle 7.5m -> diagonale ~5.3m)")]
        [SerializeField, Min(0.1f)] private float firstRadius = 5.8f;
        [SerializeField, Min(0.1f)] private float laneSpacing = 0.72f;
        [SerializeField, Min(1)] private int laneCount = 12;

        [Header("Hajar al-Aswad")]
        [SerializeField] private Transform hajarAlAswad;
        [SerializeField, Range(-180f, 180f)] private float startAngleDegrees = 135f;

        public Transform Kaaba => kaaba;
        public Transform HajarAlAswad => hajarAlAswad;
        public float FirstRadius => firstRadius;
        public float LaneSpacing => laneSpacing;
        public int LaneCount => laneCount;

        public Vector3 Center =>
            kaaba != null ? new Vector3(kaaba.position.x, 0f, kaaba.position.z) : new Vector3(transform.position.x, 0f, transform.position.z);

        public Vector3 GetWorldPosition(float angleDegrees, int laneIndex, float height = 0f)
        {
            int lane = Mathf.Clamp(laneIndex, 0, laneCount - 1);
            float radius = firstRadius + lane * laneSpacing;
            float radians = angleDegrees * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(
                Mathf.Sin(radians) * radius,
                height,
                Mathf.Cos(radians) * radius);

            return Center + offset;
        }

        public Quaternion GetFacing(float angleDegrees, bool counterClockwise = true)
        {
            float radians = angleDegrees * Mathf.Deg2Rad;
            float dir = counterClockwise ? -1f : 1f;
            Vector3 tangent = new Vector3(
                Mathf.Cos(radians) * dir,
                0f,
                -Mathf.Sin(radians) * dir);

            return tangent.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(tangent, Vector3.up)
                : Quaternion.identity;
        }

        public void GetOrbitPose(
            int pilgrimIndex,
            int totalPilgrims,
            float signedAngleTravelled,
            float height,
            out Vector3 position,
            out Quaternion rotation)
        {
            int peoplePerLane = Mathf.Max(1, Mathf.CeilToInt(totalPilgrims / (float)laneCount));
            int lane = pilgrimIndex % laneCount;
            int positionInLane = pilgrimIndex / laneCount;
            float angleDegrees = positionInLane * 360f / peoplePerLane + signedAngleTravelled;

            position = GetWorldPosition(angleDegrees, lane, height);
            rotation = GetFacing(angleDegrees, signedAngleTravelled <= 0f);
        }

        public float GetStartAngleDegrees()
        {
            if (hajarAlAswad == null)
            {
                return startAngleDegrees;
            }

            Vector3 delta = hajarAlAswad.position - Center;
            if (delta.sqrMagnitude < 0.001f)
            {
                return startAngleDegrees;
            }

            return Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
        }

        public void Configure(Transform kaabaTransform, Transform hajarAlAswadTransform)
        {
            kaaba = kaabaTransform;
            hajarAlAswad = hajarAlAswadTransform;
        }

        public void ConfigureMetrics(float newFirstRadius, float newLaneSpacing, int newLaneCount)
        {
            firstRadius = Mathf.Max(5.5f, newFirstRadius);
            laneSpacing = Mathf.Max(0.25f, newLaneSpacing);
            laneCount = Mathf.Max(1, newLaneCount);
        }

        private void OnValidate()
        {
            laneCount = Mathf.Max(1, laneCount);
            firstRadius = Mathf.Max(5.5f, firstRadius);
            laneSpacing = Mathf.Max(0.25f, laneSpacing);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 center = Center;
            Gizmos.color = new Color(0.2f, 0.75f, 1f, 0.9f);
            float originAngle = GetStartAngleDegrees();

            for (int laneIndex = 0; laneIndex < laneCount; laneIndex++)
            {
                float radius = firstRadius + laneIndex * laneSpacing;
                Vector3 previous = center + new Vector3(
                    Mathf.Sin(originAngle * Mathf.Deg2Rad) * radius,
                    0.05f,
                    Mathf.Cos(originAngle * Mathf.Deg2Rad) * radius);

                for (int segment = 1; segment <= 64; segment++)
                {
                    float angle = originAngle - 360f * segment / 64f;
                    float radians = angle * Mathf.Deg2Rad;
                    Vector3 point = center + new Vector3(
                        Mathf.Sin(radians) * radius,
                        0.05f,
                        Mathf.Cos(radians) * radius);

                    Gizmos.DrawLine(previous, point);
                    previous = point;
                }
            }

            Gizmos.color = Color.red;
            Vector3 hajarPosition = hajarAlAswad != null
                ? hajarAlAswad.position
                : GetWorldPosition(originAngle, 0, 0.25f);
            Gizmos.DrawSphere(hajarPosition, 0.28f);
        }
    }
}
