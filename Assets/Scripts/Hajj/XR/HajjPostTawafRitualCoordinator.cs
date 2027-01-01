using System;
using Hajj.Tawaf;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HajjVR.XR
{
    /// <summary>
    /// Coordonne le rituel post-Tawaf (apres le tour autour de la Kaaba) :
    /// Priere de 2 Raka'at derriere Maqam Ibrahim.
    /// </summary>
    public sealed class HajjPostTawafRitualCoordinator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private HajjTawafDemo tawafDemo;
        [SerializeField] private HajarAlAswadTrigger userLapTrigger;
        [SerializeField] private Transform prayerZoneTransform;
        [SerializeField] private Renderer prayerZoneRenderer;
        [SerializeField] private WuduStationInteractable wuduStation;

        [Header("Couleurs de la zone de priere")]
        [SerializeField] private Color lockedColor = new Color(0.45f, 0.45f, 0.48f, 0.7f);
        [SerializeField] private Color unlockedColor = new Color(0.22f, 0.72f, 0.96f, 0.9f);
        [SerializeField] private Color completedColor = new Color(0.18f, 0.85f, 0.44f, 0.95f);

        [Header("Validation priere")]
        [SerializeField, Min(0.5f)] private float prayerZoneRadius = 2.2f;
        [SerializeField, Min(0.5f)] private float prayerHoldSeconds = 1.5f;

        [Header("Evenements")]
        [SerializeField] private UnityEvent onPostTawafUnlocked = new UnityEvent();
        [SerializeField] private UnityEvent onPrayerCompleted = new UnityEvent();

        private XRSimpleInteractable _prayerInteractable;
        private Material _prayerMaterialInstance;
        private float _prayerStayTimer;

        public bool IsPostTawafUnlocked { get; private set; }
        public bool IsWuduCompleted => wuduStation != null && wuduStation.IsWuduCompleted;
        public bool IsPrayerUnlocked => IsPostTawafUnlocked && IsWuduCompleted;
        public bool IsPrayerCompleted { get; private set; }

        public event Action StateChanged;

        private void Awake()
        {
            if (tawafDemo == null)
            {
                tawafDemo = FindAnyObjectByType<HajjTawafDemo>();
            }

            if (userLapTrigger == null)
            {
                userLapTrigger = FindAnyObjectByType<HajarAlAswadTrigger>();
            }

            if (wuduStation == null)
            {
                wuduStation = FindAnyObjectByType<WuduStationInteractable>();
            }

            if (prayerZoneRenderer != null && _prayerMaterialInstance == null && Application.isPlaying)
            {
                _prayerMaterialInstance = prayerZoneRenderer.material;
            }
        }

        private void OnEnable()
        {
            if (tawafDemo != null)
            {
                tawafDemo.TawafCompleted += HandleTawafDone;
            }

            if (userLapTrigger != null)
            {
                userLapTrigger.AllLapsCompleted += HandleTawafDone;
            }

            if (_prayerInteractable != null)
            {
                _prayerInteractable.selectEntered.AddListener(OnPrayerZoneSelected);
            }

            if (wuduStation != null)
            {
                wuduStation.WuduCompleted += HandleWuduCompleted;
            }

            RefreshVisuals();
        }

        private void OnDisable()
        {
            if (tawafDemo != null)
            {
                tawafDemo.TawafCompleted -= HandleTawafDone;
            }

            if (userLapTrigger != null)
            {
                userLapTrigger.AllLapsCompleted -= HandleTawafDone;
            }

            if (_prayerInteractable != null)
            {
                _prayerInteractable.selectEntered.RemoveListener(OnPrayerZoneSelected);
            }

            if (wuduStation != null)
            {
                wuduStation.WuduCompleted -= HandleWuduCompleted;
            }
        }

        private void OnDestroy()
        {
            if (_prayerMaterialInstance != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_prayerMaterialInstance);
                }
                else
                {
                    DestroyImmediate(_prayerMaterialInstance);
                }
            }
        }

        public void Configure(Transform prayerZone, Renderer zoneRenderer, WuduStationInteractable wudu = null)
        {
            prayerZoneTransform = prayerZone;
            prayerZoneRenderer = zoneRenderer;
            if (wudu != null)
            {
                wuduStation = wudu;
            }

            if (prayerZoneRenderer != null && _prayerMaterialInstance == null && Application.isPlaying)
            {
                _prayerMaterialInstance = prayerZoneRenderer.material;
            }

            if (prayerZoneTransform != null)
            {
                _prayerInteractable = prayerZoneTransform.GetComponent<XRSimpleInteractable>();
                if (_prayerInteractable == null)
                {
                    _prayerInteractable = prayerZoneTransform.gameObject.AddComponent<XRSimpleInteractable>();
                }

                if (isActiveAndEnabled)
                {
                    _prayerInteractable.selectEntered.RemoveListener(OnPrayerZoneSelected);
                    _prayerInteractable.selectEntered.AddListener(OnPrayerZoneSelected);
                }
            }

            if (wuduStation != null && isActiveAndEnabled)
            {
                wuduStation.WuduCompleted -= HandleWuduCompleted;
                wuduStation.WuduCompleted += HandleWuduCompleted;
            }

            RefreshVisuals();
        }

        private void Update()
        {
            if (!IsPostTawafUnlocked)
            {
                bool userDone = userLapTrigger != null && userLapTrigger.CompletedLaps >= userLapTrigger.TargetLaps;
                bool crowdDone = tawafDemo != null && tawafDemo.CompletedLaps >= tawafDemo.TotalLaps;
                if (userDone || crowdDone)
                {
                    UnlockPostTawaf();
                }

                return;
            }

            if (!IsPrayerCompleted && IsPrayerUnlocked && prayerZoneTransform != null && Camera.main != null)
            {
                Vector3 delta = Camera.main.transform.position - prayerZoneTransform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude <= prayerZoneRadius * prayerZoneRadius)
                {
                    _prayerStayTimer += Time.deltaTime;
                    if (_prayerStayTimer >= prayerHoldSeconds)
                    {
                        CompletePrayer();
                    }
                }
                else
                {
                    _prayerStayTimer = 0f;
                }
            }
        }

        private void HandleTawafDone()
        {
            UnlockPostTawaf();
        }

        private void HandleWuduCompleted()
        {
            RefreshVisuals();
            StateChanged?.Invoke();

            if (IsPostTawafUnlocked && !IsPrayerCompleted)
            {
                tawafDemo?.ShowDialogueLine("تم الوضوء! صلّوا الآن ركعتين خلف مقام إبراهيم.");
            }
        }

        private void UnlockPostTawaf()
        {
            if (IsPostTawafUnlocked)
            {
                return;
            }

            IsPostTawafUnlocked = true;
            RefreshVisuals();
            onPostTawafUnlocked.Invoke();
            StateChanged?.Invoke();

            tawafDemo?.ShowDialogueLine(IsWuduCompleted
                ? "أحسنتم! صلّوا ركعتين خلف مقام إبراهيم."
                : "توضّأ أولاً عند محطة الوضوء ثم صلِّ ركعتين خلف مقام إبراهيم.");
        }

        private void OnPrayerZoneSelected(SelectEnterEventArgs args)
        {
            if (IsPostTawafUnlocked && !IsWuduCompleted)
            {
                tawafDemo?.ShowDialogueLine("يجب الوضوء أولاً عند محطة الوضوء قبل الصلاة.");
                return;
            }

            if (IsPrayerUnlocked && !IsPrayerCompleted)
            {
                CompletePrayer();
            }
        }

        public void CompletePrayer()
        {
            if (!IsPrayerUnlocked || IsPrayerCompleted)
            {
                return;
            }

            IsPrayerCompleted = true;
            RefreshVisuals();
            onPrayerCompleted.Invoke();
            StateChanged?.Invoke();

            tawafDemo?.ShowDialogueLine("تقبل الله طوافكم وصلاتكم. اكتملت المناسك بنجاح!");
        }

        public bool TryCompletePrayerFromButton()
        {
            if (wuduStation != null && !wuduStation.IsWuduCompleted)
            {
                tawafDemo?.ShowDialogueLine("لا يمكن الصلاة قبل الوضوء! توضّأ أولاً عند محطة الوضوء.");
                return false;
            }

            if (!IsPostTawafUnlocked)
            {
                IsPostTawafUnlocked = true;
                onPostTawafUnlocked.Invoke();
            }

            if (!IsPrayerCompleted)
            {
                IsPrayerCompleted = true;
                onPrayerCompleted.Invoke();
            }

            RefreshVisuals();
            StateChanged?.Invoke();
            tawafDemo?.ShowDialogueLine("تقبل الله طوافكم وصلاتكم. اكتملت المناسك بنجاح!");
            return true;
        }

        private void RefreshVisuals()
        {
            if (_prayerMaterialInstance == null)
            {
                return;
            }

            Color target = !IsPrayerUnlocked
                ? lockedColor
                : IsPrayerCompleted
                    ? completedColor
                    : unlockedColor;

            if (_prayerMaterialInstance.HasProperty("_BaseColor"))
            {
                _prayerMaterialInstance.SetColor("_BaseColor", target);
            }
            else
            {
                _prayerMaterialInstance.color = target;
            }
        }
    }
}
