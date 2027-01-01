using Hajj.Tawaf;
using HajjVR.XR;
using UnityEngine;
using UnityEngine.UI;

namespace Hajj.UI
{
    /// <summary>
    /// Interface World-Space compatible VR (Poke/Ray via TrackedDeviceGraphicRaycaster) et Bureau.
    /// Affiche le dialogue arabe mis en forme, la progression des etapes, l'atelier d'ancrage et les tours de Tawaf.
    /// </summary>
    public sealed class WorldDialogueView : MonoBehaviour
    {
        [Header("References metier")]
        [SerializeField] private HajjGuideManager guideManager;
        [SerializeField] private HajjTawafDemo tawafDemo;
        [SerializeField] private RitualWorkshopCoordinator workshopCoordinator;
        [SerializeField] private HajarAlAswadTrigger userLapTrigger;
        [SerializeField] private XRComfortController comfortController;
        [SerializeField] private HajjPostTawafRitualCoordinator postTawafCoordinator;

        [Header("Composants UI")]
        [SerializeField] private Text arabicDialogueText;
        [SerializeField] private Text statusHeaderText;
        [SerializeField] private Text lapSummaryText;
        [SerializeField] private Button nextStepButton;
        [SerializeField] private Button replayAudioButton;
        [SerializeField] private Button comfortToggleButton;
        [SerializeField] private Text comfortButtonLabel;
        [SerializeField] private Button tawafActionButton;
        [SerializeField] private Button wuduActionButton;
        [SerializeField] private Button prayActionButton;

        [Header("Orientation face au joueur")]
        [SerializeField] private bool faceActiveCamera = true;
        [SerializeField] private float turnSmoothness = 6f;

        private void Awake()
        {
            if (guideManager == null)
            {
                guideManager = FindAnyObjectByType<HajjGuideManager>();
            }

            if (tawafDemo == null)
            {
                tawafDemo = FindAnyObjectByType<HajjTawafDemo>();
            }

            if (workshopCoordinator == null)
            {
                workshopCoordinator = FindAnyObjectByType<RitualWorkshopCoordinator>();
            }

            if (userLapTrigger == null)
            {
                userLapTrigger = FindAnyObjectByType<HajarAlAswadTrigger>();
            }

            if (comfortController == null)
            {
                comfortController = FindAnyObjectByType<XRComfortController>();
            }

            if (postTawafCoordinator == null)
            {
                postTawafCoordinator = FindAnyObjectByType<HajjPostTawafRitualCoordinator>();
            }

            EnsureQuickActionButtons();
        }

        private void OnEnable()
        {
            if (guideManager != null)
            {
                guideManager.DialogueStepChanged += OnDialogueStepChanged;
                guideManager.TutorialStateChanged += OnTutorialStateChanged;
            }

            if (tawafDemo != null)
            {
                tawafDemo.LapChanged += OnCrowdLapChanged;
            }

            if (workshopCoordinator != null)
            {
                workshopCoordinator.ProgressChanged += OnWorkshopProgressChanged;
            }

            if (userLapTrigger != null)
            {
                userLapTrigger.LapCompleted += OnUserLapCompleted;
            }

            if (comfortController != null)
            {
                comfortController.PresetChanged += OnComfortPresetChanged;
            }

            if (postTawafCoordinator != null)
            {
                postTawafCoordinator.StateChanged += RefreshLapSummary;
            }

            if (nextStepButton != null)
            {
                nextStepButton.onClick.AddListener(OnNextClicked);
            }

            if (replayAudioButton != null)
            {
                replayAudioButton.onClick.AddListener(OnReplayClicked);
            }

            if (comfortToggleButton != null)
            {
                comfortToggleButton.onClick.AddListener(OnComfortClicked);
            }

            if (tawafActionButton != null)
            {
                tawafActionButton.onClick.AddListener(OnTawafActionClicked);
            }

            if (wuduActionButton != null)
            {
                wuduActionButton.onClick.AddListener(OnWuduActionClicked);
            }

            if (prayActionButton != null)
            {
                prayActionButton.onClick.AddListener(OnPrayActionClicked);
            }

            RefreshHeader();
            RefreshLapSummary();
            RefreshComfortLabel();
        }

        private void OnDisable()
        {
            if (guideManager != null)
            {
                guideManager.DialogueStepChanged -= OnDialogueStepChanged;
                guideManager.TutorialStateChanged -= OnTutorialStateChanged;
            }

            if (tawafDemo != null)
            {
                tawafDemo.LapChanged -= OnCrowdLapChanged;
            }

            if (workshopCoordinator != null)
            {
                workshopCoordinator.ProgressChanged -= OnWorkshopProgressChanged;
            }

            if (userLapTrigger != null)
            {
                userLapTrigger.LapCompleted -= OnUserLapCompleted;
            }

            if (comfortController != null)
            {
                comfortController.PresetChanged -= OnComfortPresetChanged;
            }

            if (postTawafCoordinator != null)
            {
                postTawafCoordinator.StateChanged -= RefreshLapSummary;
            }

            if (nextStepButton != null)
            {
                nextStepButton.onClick.RemoveListener(OnNextClicked);
            }

            if (replayAudioButton != null)
            {
                replayAudioButton.onClick.RemoveListener(OnReplayClicked);
            }

            if (comfortToggleButton != null)
            {
                comfortToggleButton.onClick.RemoveListener(OnComfortClicked);
            }

            if (tawafActionButton != null)
            {
                tawafActionButton.onClick.RemoveListener(OnTawafActionClicked);
            }

            if (wuduActionButton != null)
            {
                wuduActionButton.onClick.RemoveListener(OnWuduActionClicked);
            }

            if (prayActionButton != null)
            {
                prayActionButton.onClick.RemoveListener(OnPrayActionClicked);
            }
        }

        private void LateUpdate()
        {
            if (!faceActiveCamera)
            {
                return;
            }

            Camera activeCam = Camera.main;
            if (activeCam == null)
            {
                return;
            }

            Vector3 toCamera = transform.position - activeCam.transform.position;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude < 0.01f)
            {
                return;
            }

            Quaternion targetRotation = Quaternion.LookRotation(toCamera.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                1f - Mathf.Exp(-turnSmoothness * Time.deltaTime));
        }

        public void ConfigureReferences(
            Text dialogueText,
            Text headerText,
            Text lapText,
            Button nextBtn,
            Button replayBtn,
            Button comfortBtn,
            Text comfortLabel)
        {
            arabicDialogueText = dialogueText;
            statusHeaderText = headerText;
            lapSummaryText = lapText;
            nextStepButton = nextBtn;
            replayAudioButton = replayBtn;
            comfortToggleButton = comfortBtn;
            comfortButtonLabel = comfortLabel;
        }

        private void OnDialogueStepChanged(string line, bool pilgrimSpeaking)
        {
            if (arabicDialogueText != null)
            {
                arabicDialogueText.text = HajjArabicText.ShapeForDisplay(line, 44);
            }

            RefreshHeader();
        }

        private void OnTutorialStateChanged(HajjGuideManager.TutorialState state)
        {
            RefreshHeader();
        }

        private void OnCrowdLapChanged(int completed, int total)
        {
            RefreshLapSummary();
        }

        private void OnUserLapCompleted(int userLaps)
        {
            RefreshLapSummary();
        }

        private void OnWorkshopProgressChanged(int completed, int total)
        {
            RefreshHeader();
        }

        private void OnComfortPresetChanged(ComfortLocomotionPreset preset)
        {
            RefreshComfortLabel();
        }

        private void OnNextClicked()
        {
            guideManager?.AdvanceTutorialFromUI();
        }

        private void OnReplayClicked()
        {
            guideManager?.ReplayCurrentStepAudio();
        }

        private void OnComfortClicked()
        {
            comfortController?.TogglePreset();
        }

        public void TriggerTawafAction() => OnTawafActionClicked();
        public void TriggerWuduAction() => OnWuduActionClicked();
        public void TriggerPrayAction() => OnPrayActionClicked();

        private void OnTawafActionClicked()
        {
            tawafDemo?.SetManagerPraying(false);
            Transform target = GameObject.Find("HajarAlAswad_LapTrigger")?.transform;
            Vector3 dest = target != null ? target.position : new Vector3(8.5f, 0f, 3.0f);
            dest.y = 0f;
            MoveActivePlayerTo(dest, GameObject.Find("Kaaba (bloc de demonstration)")?.transform);
            tawafDemo?.ApplyPilgrimCommand(HajjGuideManager.PilgrimCommand.Walk);
            tawafDemo?.ShowDialogueLine("ابدأوا الطواف حول الكعبة عكس عقارب الساعة.");
        }

        private void OnWuduActionClicked()
        {
            tawafDemo?.SetManagerPraying(false);
            WuduStationInteractable wudu = FindAnyObjectByType<WuduStationInteractable>();
            if (wudu != null)
            {
                Vector3 dest = wudu.transform.position + Vector3.right * 2.2f;
                dest.y = 0f;
                MoveActivePlayerTo(dest, wudu.transform);
                wudu.CompleteWudu();
            }
        }

        private void OnPrayActionClicked()
        {
            WuduStationInteractable wudu = FindAnyObjectByType<WuduStationInteractable>();
            if (wudu != null && !wudu.IsWuduCompleted)
            {
                tawafDemo?.ShowDialogueLine("لا يمكن الصلاة قبل الوضوء! توضّأ أولاً عند محطة الوضوء.");
                return;
            }

            GameObject prayerZone = GameObject.Find("Maqam_PrayerZone");
            if (prayerZone != null)
            {
                Vector3 dest = prayerZone.transform.position;
                dest.y = 0f;
                MoveActivePlayerTo(dest, GameObject.Find("Kaaba (bloc de demonstration)")?.transform);
            }

            if (postTawafCoordinator == null)
            {
                postTawafCoordinator = FindAnyObjectByType<HajjPostTawafRitualCoordinator>();
            }

            if (postTawafCoordinator != null && !postTawafCoordinator.TryCompletePrayerFromButton())
            {
                return;
            }

            tawafDemo?.SetManagerPraying(true);
        }

        private void MoveActivePlayerTo(Vector3 worldPos, Transform lookTarget)
        {
            XRModeManager mode = FindAnyObjectByType<XRModeManager>();
            Transform actor = mode != null && mode.IsVrMode && mode.XrOrigin != null
                ? mode.XrOrigin.transform
                : guideManager != null
                    ? guideManager.transform
                    : null;

            if (actor == null)
            {
                return;
            }

            CharacterController cc = actor.GetComponent<CharacterController>();
            if (cc != null)
            {
                cc.enabled = false;
            }

            actor.position = worldPos;
            if (lookTarget != null)
            {
                Vector3 dir = lookTarget.position - worldPos;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    actor.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
            }

            if (cc != null)
            {
                cc.enabled = true;
            }
        }

        private void EnsureQuickActionButtons()
        {
            if (tawafActionButton != null && wuduActionButton != null && prayActionButton != null)
            {
                return;
            }

            RectTransform boardRect = GetComponent<RectTransform>();
            if (boardRect != null && boardRect.sizeDelta.y < 600f)
            {
                boardRect.sizeDelta = new Vector2(boardRect.sizeDelta.x, 620f);
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (tawafActionButton == null)
            {
                tawafActionButton = CreateRuntimeButton("TawafActionButton", "Faire Tawaf", font, new Vector2(-310f, -265f), new Color(0.14f, 0.45f, 0.34f, 1f));
            }

            if (wuduActionButton == null)
            {
                wuduActionButton = CreateRuntimeButton("WuduActionButton", "Faire Wudu", font, new Vector2(0f, -265f), new Color(0.12f, 0.46f, 0.66f, 1f));
            }

            if (prayActionButton == null)
            {
                prayActionButton = CreateRuntimeButton("PrayActionButton", "Prier 2 Raka'at", font, new Vector2(310f, -265f), new Color(0.62f, 0.45f, 0.14f, 1f));
            }
        }

        private Button CreateRuntimeButton(string btnName, string labelText, Font font, Vector2 anchoredPos, Color bgColor)
        {
            Transform existing = transform.Find(btnName);
            if (existing != null)
            {
                return existing.GetComponent<Button>();
            }

            GameObject go = new GameObject(btnName, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(transform, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = new Vector2(280f, 64f);

            Image img = go.GetComponent<Image>();
            img.color = bgColor;

            GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(go.transform, false);
            RectTransform txtRect = txtGo.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;

            Text txt = txtGo.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 24;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.text = labelText;

            return go.GetComponent<Button>();
        }

        private void RefreshHeader()
        {
            if (statusHeaderText == null)
            {
                return;
            }

            int stepIdx = guideManager != null ? Mathf.Max(0, guideManager.CurrentStepIndex + 1) : 0;
            int totalSteps = guideManager != null ? guideManager.TotalStepCount : 0;
            string stateLabel = guideManager != null ? guideManager.CurrentState.ToString() : "Intro";
            string workshopText = workshopCoordinator != null
                ? $" | Atelier repères : {workshopCoordinator.CompletedCount}/{workshopCoordinator.TotalCount}"
                : string.Empty;

            statusHeaderText.text = $"Étape {stepIdx}/{totalSteps} ({stateLabel}){workshopText}";
        }

        private void RefreshLapSummary()
        {
            if (lapSummaryText == null)
            {
                return;
            }

            int crowdLaps = tawafDemo != null ? tawafDemo.CompletedLaps : 0;
            int totalLaps = tawafDemo != null ? tawafDemo.TotalLaps : 1;
            int userLaps = userLapTrigger != null ? userLapTrigger.CompletedLaps : 0;
            int userTargetLaps = userLapTrigger != null ? userLapTrigger.TargetLaps : totalLaps;
            string postStatus = string.Empty;
            if (postTawafCoordinator != null && postTawafCoordinator.IsPostTawafUnlocked)
            {
                string wuduState = postTawafCoordinator.IsWuduCompleted ? "OK" : "À faire";
                string prayerState = postTawafCoordinator.IsPrayerCompleted ? "OK" : "À faire";
                postStatus = $"  |  Wudu : {wuduState}  |  2 Raka'at : {prayerState}";
            }

            lapSummaryText.text = $"Tawaf joueur : {userLaps}/{userTargetLaps}  |  Foule : {crowdLaps}/{totalLaps}{postStatus}";
        }

        private void RefreshComfortLabel()
        {
            if (comfortButtonLabel == null || comfortController == null)
            {
                return;
            }

            comfortButtonLabel.text = comfortController.CurrentPreset == ComfortLocomotionPreset.TeleportAndSnapTurn
                ? "Confort : Téléportation"
                : "Confort : Continu + Vignette";
        }
    }
}
