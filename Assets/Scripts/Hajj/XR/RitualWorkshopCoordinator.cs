using System;
using UnityEngine;
using UnityEngine.Events;

namespace HajjVR.XR
{
    /// <summary>
    /// Coordonne l'atelier pratique d'ancrage XR (AA3.C3 / AA3.C4).
    /// Suit la progression des jetons places correctement sur leurs socles.
    /// </summary>
    public sealed class RitualWorkshopCoordinator : MonoBehaviour
    {
        [SerializeField] private RitualSocketSlot[] slots = Array.Empty<RitualSocketSlot>();
        [SerializeField] private UnityEvent<int, int> onProgressChanged = new UnityEvent<int, int>();
        [SerializeField] private UnityEvent onWorkshopCompleted = new UnityEvent();

        public int CompletedCount { get; private set; }
        public int TotalCount => slots != null ? slots.Length : 0;
        public bool IsCompleted => TotalCount > 0 && CompletedCount >= TotalCount;

        public event Action<int, int> ProgressChanged;
        public event Action WorkshopCompleted;

        private void Awake()
        {
            if (slots == null || slots.Length == 0)
            {
                slots = GetComponentsInChildren<RitualSocketSlot>(true);
            }
        }

        private void OnEnable()
        {
            if (slots == null)
            {
                return;
            }

            foreach (RitualSocketSlot slot in slots)
            {
                if (slot != null)
                {
                    slot.AnchorStateChanged += OnSlotAnchorStateChanged;
                }
            }

            EvaluateProgress(false);
        }

        private void OnDisable()
        {
            if (slots == null)
            {
                return;
            }

            foreach (RitualSocketSlot slot in slots)
            {
                if (slot != null)
                {
                    slot.AnchorStateChanged -= OnSlotAnchorStateChanged;
                }
            }
        }

        public void SetSlots(RitualSocketSlot[] newSlots)
        {
            slots = newSlots ?? Array.Empty<RitualSocketSlot>();
            EvaluateProgress(false);
        }

        private void OnSlotAnchorStateChanged(RitualSocketSlot slot, bool isCorrect)
        {
            EvaluateProgress(true);
        }

        private void EvaluateProgress(bool emitCompletion)
        {
            int count = 0;
            if (slots != null)
            {
                foreach (RitualSocketSlot slot in slots)
                {
                    if (slot != null && slot.IsCorrectlyAnchored)
                    {
                        count++;
                    }
                }
            }

            bool wasCompleted = IsCompleted;
            CompletedCount = count;
            onProgressChanged.Invoke(CompletedCount, TotalCount);
            ProgressChanged?.Invoke(CompletedCount, TotalCount);

            if (emitCompletion && !wasCompleted && IsCompleted)
            {
                onWorkshopCompleted.Invoke();
                WorkshopCompleted?.Invoke();
            }
        }
    }
}
