using System;
using UnityEngine;
using UnityEngine.Events;

namespace Hajj.Tawaf
{
    /// <summary>
    /// Detecte les passages valides de l'utilisateur devant Hajar al-Aswad
    /// en combinant un Trigger physique 3D et le suivi angulaire anti-horaire autour de la Kaaba.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class HajarAlAswadTrigger : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform kaabaCenter;
        [SerializeField] private Transform trackedParticipant;
        [SerializeField, Min(1)] private int targetLaps = 1;

        [Header("Validation angulaire")]
        [SerializeField, Range(180f, 340f)] private float minimumSweepDegrees = 270f;

        [Header("Evenements")]
        [SerializeField] private UnityEvent<int> onLapCompleted = new UnityEvent<int>();
        [SerializeField] private UnityEvent onAllLapsCompleted = new UnityEvent();

        public event Action<int> LapCompleted;
        public event Action AllLapsCompleted;

        public int CompletedLaps { get; private set; }
        public int TargetLaps => targetLaps;
        public float CumulativeAngleDegrees { get; private set; }

        public void SetTargetLaps(int laps)
        {
            targetLaps = Mathf.Max(1, laps);
        }

        public void SetTrackedParticipant(Transform participant)
        {
            if (trackedParticipant == participant)
            {
                return;
            }

            trackedParticipant = participant;
            CumulativeAngleDegrees = 0f;
            _hasLastAngle = false;
            _wasInsideTrigger = false;
        }

        private float _lastAngleDegrees;
        private bool _hasLastAngle;
        private bool _wasInsideTrigger;

        private void Awake()
        {
            BoxCollider trigger = GetComponent<BoxCollider>();
            trigger.isTrigger = true;
        }

        public void Configure(Transform kaaba, Transform participant, int totalLaps = 7)
        {
            kaabaCenter = kaaba;
            trackedParticipant = participant;
            targetLaps = Mathf.Max(1, totalLaps);
            ResetProgress();
        }

        public void ResetProgress()
        {
            CompletedLaps = 0;
            CumulativeAngleDegrees = 0f;
            _hasLastAngle = false;
            _wasInsideTrigger = false;
        }

        private void Update()
        {
            if (kaabaCenter == null || trackedParticipant == null || CompletedLaps >= targetLaps)
            {
                return;
            }

            Vector3 delta = trackedParticipant.position - kaabaCenter.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 1f)
            {
                return;
            }

            float currentAngle = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            if (!_hasLastAngle)
            {
                _lastAngleDegrees = currentAngle;
                _hasLastAngle = true;
                return;
            }

            float deltaAngle = Mathf.DeltaAngle(_lastAngleDegrees, currentAngle);
            _lastAngleDegrees = currentAngle;

            // Sens anti-horaire vu du dessus = deltaAngle negatif dans le repere Unity (X droite, Z avant)
            if (deltaAngle < 0f)
            {
                CumulativeAngleDegrees += -deltaAngle;
            }
            else if (deltaAngle > 2f)
            {
                // Legere penalite si marche arriere prolongee pour eviter les faux positifs
                CumulativeAngleDegrees = Mathf.Max(0f, CumulativeAngleDegrees - deltaAngle * 0.5f);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsTrackedCollider(other) || _wasInsideTrigger || CompletedLaps >= targetLaps)
            {
                return;
            }

            _wasInsideTrigger = true;
            if (CumulativeAngleDegrees < minimumSweepDegrees)
            {
                return;
            }

            CumulativeAngleDegrees = 0f;
            CompletedLaps++;
            onLapCompleted.Invoke(CompletedLaps);
            LapCompleted?.Invoke(CompletedLaps);

            if (CompletedLaps >= targetLaps)
            {
                onAllLapsCompleted.Invoke();
                AllLapsCompleted?.Invoke();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (IsTrackedCollider(other))
            {
                _wasInsideTrigger = false;
            }
        }

        private bool IsTrackedCollider(Collider other)
        {
            if (trackedParticipant == null)
            {
                return other.CompareTag("Player") || other.GetComponentInParent<CharacterController>() != null;
            }

            return other.transform == trackedParticipant || other.transform.IsChildOf(trackedParticipant);
        }
    }
}
