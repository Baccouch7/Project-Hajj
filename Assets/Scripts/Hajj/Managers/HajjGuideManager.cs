using System;
using System.Collections;
using Hajj.Scenario;
using Hajj.Tawaf;
using HajjVR.XR;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(10)]
[RequireComponent(typeof(AudioSource))]
public class HajjGuideManager : MonoBehaviour
{
    public enum TutorialState
    {
        Intro,
        Explanation,
        Dialogue,
        Action,
        Completed,
        PracticeWorkshop
    }

    public enum PilgrimCommand
    {
        None,
        Stop,
        RaiseHand,
        Walk
    }

    public enum DialogueSpeaker
    {
        Manager,
        Pilgrim
    }

    [Serializable]
    private class TutorialStep
    {
        [SerializeField] private TutorialState state = TutorialState.Explanation;
        [SerializeField] private DialogueSpeaker speaker;
        [SerializeField, TextArea(2, 4)] private string arabicText;
        [SerializeField, Tooltip("Clip arabe de cette réplique. Laisser vide si le clip est assigné dans la liste de secours.")]
        private AudioClip voiceClip;
        [SerializeField] private PilgrimCommand pilgrimCommand;

        public TutorialState State => state;
        public DialogueSpeaker Speaker => speaker;
        public string ArabicText => arabicText;
        public AudioClip VoiceClip => voiceClip;
        public PilgrimCommand PilgrimCommand => pilgrimCommand;
    }

    [Header("Entrée du Manager")]
    [SerializeField] private Transform managerActor;
    [SerializeField] private Transform entrancePoint;
    [SerializeField] private Transform arrivalPoint;
    [SerializeField, Min(0f)] private float entryDuration = 2f;
    [SerializeField] private InputActionReference xrAdvanceAction;

    [Header("Simulation du Manager au clavier")]
    [SerializeField] private bool controlManagerWithKeyboard = true;
    [SerializeField, Min(0.1f)] private float managerMoveSpeed = 1.5f;
    [SerializeField, Min(1f)] private float managerTurnSpeed = 120f;

    [Header("Modèles humains importés")]
    [SerializeField] private GameObject managerVisualPrefab;
    [SerializeField] private GameObject pilgrimVisualPrefab;

    [Header("Séquence du tutoriel")]
    [SerializeField] private HajjScenarioSO scenarioAsset;
    [SerializeField] private TutorialStep[] steps = Array.Empty<TutorialStep>();
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private Camera desktopCamera;
    [SerializeField] private XRModeManager xrModeManager;
    [Header("Simulation de la scène")]
    [SerializeField, Tooltip("Clips audio de secours, dans l'ordre du scénario. Vous pouvez aussi assigner un clip à chaque étape.")]
    private AudioClip[] demoArabicVoiceClips = Array.Empty<AudioClip>();

    [Header("Dialogue")]
    [SerializeField] private Transform dialoguePilgrim;

    [Header("Animations des pèlerins")]
    [SerializeField] private Animator[] pilgrimAnimators = Array.Empty<Animator>();
    [SerializeField] private string walkParameter = "IsWalking";
    [SerializeField] private string raiseHandTrigger = "RaiseHand";

    [Header("Événements pour l'interface")]
    [SerializeField] private UnityEvent<string> onArabicTextChanged = new UnityEvent<string>();
    [SerializeField] private UnityEvent<string> onStateChanged = new UnityEvent<string>();
    [SerializeField] private UnityEvent onTutorialCompleted = new UnityEvent();

    private InputAction _advanceAction;
    private InputAction _modeAction;
    private InputAction _managerMovementAction;
    private InputAction _managerTurnAction;
    private Coroutine _entryCoroutine;
    private HajjTawafDemo _tawafSimulation;
    private HajjRuntimeNavigation _runtimeNavigation;
    private TawafPath _tawafPath;
    private NavMeshAgent _managerAgent;
    private CharacterController _managerCharacterController;
    private HajarAlAswadTrigger _userLapTrigger;
    private int _stepIndex = -1;
    private bool _isRunning;
    private bool _isEntering;
    private bool _useVrMode;

    public TutorialState CurrentState { get; private set; } = TutorialState.Intro;
    public int CurrentStepIndex => _stepIndex;
    public int TotalStepCount => HasScenarioAssetSteps() ? scenarioAsset.Steps.Count : (steps != null ? steps.Length : 0);
    public event Action<string, bool> DialogueStepChanged;
    public event Action<TutorialState> TutorialStateChanged;

    private void Awake()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        _advanceAction = new InputAction("Avancer le tutoriel", InputActionType.Button);
        _advanceAction.AddBinding("<Keyboard>/space");
        _advanceAction.performed += OnAdvancePerformed;

        _modeAction = new InputAction(
            "Basculer le mode bureau VR",
            InputActionType.Button,
            "<Keyboard>/m");
        _modeAction.performed += OnModePerformed;

        _managerMovementAction = new InputAction("Marcher avec le Manager", InputActionType.Value);
        _managerMovementAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");

        _managerTurnAction = new InputAction("Tourner avec le Manager", InputActionType.Value);
        _managerTurnAction.AddCompositeBinding("1DAxis")
            .With("Negative", "<Keyboard>/leftArrow")
            .With("Positive", "<Keyboard>/rightArrow");
    }

    private void OnEnable()
    {
        _advanceAction?.Enable();
        _modeAction?.Enable();
        if (!_useVrMode)
        {
            _managerMovementAction?.Enable();
            _managerTurnAction?.Enable();
        }

        InputAction xrAction = xrAdvanceAction != null ? xrAdvanceAction.action : null;
        if (xrAction != null)
        {
            xrAction.Enable();
            xrAction.performed += OnAdvancePerformed;
        }
    }

    private void Start()
    {
        if (desktopCamera == null)
        {
            desktopCamera = Camera.main;
        }

        if (xrModeManager == null)
        {
            xrModeManager = FindAnyObjectByType<XRModeManager>();
        }

        _useVrMode = xrModeManager != null && (xrModeManager.IsVrMode || xrModeManager.DetectVrMode());

        AttachCourtyardEnvironment();
        AttachTawafSimulation();
        SetMode(_useVrMode);
        StartGuide();
    }

    private void Update()
    {
        if (_useVrMode)
        {
            UpdateVrKeyboardFallback();
            return;
        }

        if (!controlManagerWithKeyboard || managerActor == null)
        {
            return;
        }

        float turn = _managerTurnAction.ReadValue<float>();
        Vector2 movement = _managerMovementAction.ReadValue<Vector2>();
        if (movement.sqrMagnitude > 1f)
        {
            movement.Normalize();
        }

        if (_isEntering)
        {
            if (movement.sqrMagnitude <= 0.01f && Mathf.Abs(turn) <= 0.01f)
            {
                return;
            }

            if (_entryCoroutine != null)
            {
                StopCoroutine(_entryCoroutine);
                _entryCoroutine = null;
            }

            _isEntering = false;
            SyncManagerToNavigation();
            if (!_isRunning)
            {
                BeginTutorial();
            }
        }

        if (Mathf.Abs(turn) > 0.01f)
        {
            managerActor.Rotate(Vector3.up, turn * managerTurnSpeed * Time.deltaTime, Space.World);
        }

        if (_managerAgent != null && _managerAgent.enabled && _managerAgent.isOnNavMesh)
        {
            _managerAgent.isStopped = true;
        }

        if (movement.sqrMagnitude > 0.01f)
        {
            Vector3 localMovement = new Vector3(movement.x, 0f, movement.y);
            Vector3 displacement = managerActor.TransformDirection(localMovement) * managerMoveSpeed * Time.deltaTime;
            if (_managerCharacterController != null && _managerCharacterController.enabled)
            {
                _managerCharacterController.Move(displacement);
            }
            else
            {
                managerActor.position += displacement;
            }
        }
    }

    private void OnDisable()
    {
        _advanceAction?.Disable();
        _modeAction?.Disable();
        _managerMovementAction?.Disable();
        _managerTurnAction?.Disable();

        InputAction xrAction = xrAdvanceAction != null ? xrAdvanceAction.action : null;
        if (xrAction != null)
        {
            xrAction.performed -= OnAdvancePerformed;
            xrAction.Disable();
        }

        if (_entryCoroutine != null)
        {
            StopCoroutine(_entryCoroutine);
            _entryCoroutine = null;
        }

        _isEntering = false;
    }

    private void OnDestroy()
    {
        if (_modeAction != null)
        {
            _modeAction.performed -= OnModePerformed;
            _modeAction.Dispose();
            _modeAction = null;
        }

        if (_advanceAction == null)
        {
            DisposeMovementActions();
            return;
        }

        _advanceAction.performed -= OnAdvancePerformed;
        _advanceAction.Dispose();
        DisposeMovementActions();
    }

    private void DisposeMovementActions()
    {
        _managerMovementAction?.Dispose();
        _managerTurnAction?.Dispose();
    }

    public void SetMode(bool useVrMode)
    {
        _useVrMode = useVrMode;
        if (xrModeManager != null && xrModeManager.IsVrMode != useVrMode)
        {
            xrModeManager.SetMode(useVrMode);
        }

        _tawafSimulation?.SetMode(useVrMode);
        HajjSceneInteraction sceneInteraction = GetComponent<HajjSceneInteraction>();
        sceneInteraction?.SetMode(useVrMode);
        ConfigureLapTrackingParticipant();

        // Garde WASD et Fleches actifs dans les deux modes (Bureau et test PC en VR)
        _managerMovementAction?.Enable();
        _managerTurnAction?.Enable();
    }

    private void UpdateVrKeyboardFallback()
    {
        if (xrModeManager == null || xrModeManager.XrOrigin == null)
        {
            return;
        }

        float turn = _managerTurnAction != null ? _managerTurnAction.ReadValue<float>() : 0f;
        Vector2 movement = _managerMovementAction != null ? _managerMovementAction.ReadValue<Vector2>() : Vector2.zero;
        if (movement.sqrMagnitude > 1f)
        {
            movement.Normalize();
        }

        Transform rig = xrModeManager.XrOrigin.transform;
        if (Mathf.Abs(turn) > 0.01f)
        {
            Vector3 pivot = xrModeManager.XrCamera != null ? xrModeManager.XrCamera.transform.position : rig.position;
            rig.RotateAround(pivot, Vector3.up, turn * managerTurnSpeed * Time.deltaTime);
        }

        if (movement.sqrMagnitude > 0.01f)
        {
            Transform basis = xrModeManager.XrCamera != null ? xrModeManager.XrCamera.transform : rig;
            Vector3 fwd = basis.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f)
            {
                fwd = rig.forward;
                fwd.y = 0f;
            }

            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 displacement = (fwd * movement.y + right * movement.x) * (managerMoveSpeed * 1.6f * Time.deltaTime);

            CharacterController rigCc = rig.GetComponent<CharacterController>();
            if (rigCc != null && rigCc.enabled)
            {
                if (xrModeManager.XrCamera != null)
                {
                    Vector3 headLocal = rig.InverseTransformPoint(xrModeManager.XrCamera.transform.position);
                    rigCc.center = new Vector3(headLocal.x, rigCc.height * 0.5f, headLocal.z);
                }

                rigCc.Move(displacement);
            }
            else
            {
                rig.position += displacement;
            }
        }
    }

    public void AdvanceTutorialFromUI()
    {
        if (_isEntering)
        {
            if (_entryCoroutine != null)
            {
                StopCoroutine(_entryCoroutine);
                _entryCoroutine = null;
            }

            _isEntering = false;
            SyncManagerToNavigation();
            BeginTutorial();
            return;
        }

        if (!_isRunning)
        {
            StartGuide();
            return;
        }

        AdvanceToNextStep();
    }

    public void ReplayCurrentStepAudio()
    {
        if (_stepIndex < 0 || _stepIndex >= TotalStepCount)
        {
            return;
        }

        GetStepAt(_stepIndex, out _, out DialogueSpeaker speaker, out _, out AudioClip clip, out _);
        if (clip == null && demoArabicVoiceClips != null && _stepIndex < demoArabicVoiceClips.Length)
        {
            clip = demoArabicVoiceClips[_stepIndex];
        }

        if (clip != null)
        {
            bool pilgrimSpeaking = speaker == DialogueSpeaker.Pilgrim;
            if (_tawafSimulation != null)
            {
                _tawafSimulation.PlayDialogueClip(clip, pilgrimSpeaking);
            }
            else if (audioSource != null)
            {
                audioSource.clip = clip;
                audioSource.Play();
            }
        }
    }

    private void OnModePerformed(InputAction.CallbackContext context)
    {
        SetMode(!_useVrMode);
    }

    /// <summary>Démarre ou redémarre la séquence du guide.</summary>
    public void StartGuide()
    {
        if (_entryCoroutine != null)
        {
            StopCoroutine(_entryCoroutine);
        }

        if (audioSource != null)
        {
            audioSource.Stop();
        }

        _tawafSimulation?.StopDialogueAudio();
        _tawafSimulation?.ResetConversationPilgrim();
        _stepIndex = -1;
        _isRunning = false;
        _isEntering = false;
        SetState(TutorialState.Intro);

        if (TotalStepCount == 0)
        {
            Debug.LogError("HajjGuideManager : ajoutez au moins une étape dans la séquence.", this);
            SetState(TutorialState.Completed);
            onTutorialCompleted.Invoke();
            return;
        }

        if (managerActor != null && entrancePoint != null && arrivalPoint != null)
        {
            _entryCoroutine = StartCoroutine(EnterSceneAndBegin());
            return;
        }

        if (managerActor != null && entrancePoint != null)
        {
            managerActor.SetPositionAndRotation(entrancePoint.position, entrancePoint.rotation);
            SyncManagerToNavigation();
        }

        BeginTutorial();
    }

    private IEnumerator EnterSceneAndBegin()
    {
        if (managerActor != null && entrancePoint != null && arrivalPoint != null)
        {
            _isEntering = true;
            if (_managerAgent != null && _managerAgent.enabled)
            {
                _managerAgent.isStopped = true;
            }

            Vector3 startPosition = new Vector3(
                entrancePoint.position.x,
                managerActor.position.y,
                entrancePoint.position.z);
            Vector3 targetPosition = new Vector3(
                arrivalPoint.position.x,
                startPosition.y,
                arrivalPoint.position.z);
            Quaternion startRotation = entrancePoint.rotation;
            Quaternion targetRotation = arrivalPoint.rotation;
            managerActor.SetPositionAndRotation(startPosition, startRotation);

            float elapsed = 0f;

            while (elapsed < entryDuration)
            {
                elapsed += Time.deltaTime;
                float progress = entryDuration <= 0f ? 1f : Mathf.Clamp01(elapsed / entryDuration);
                float easedProgress = Mathf.SmoothStep(0f, 1f, progress);

                managerActor.SetPositionAndRotation(
                    Vector3.Lerp(startPosition, targetPosition, easedProgress),
                    Quaternion.Slerp(startRotation, targetRotation, easedProgress));

                yield return null;
            }

            managerActor.SetPositionAndRotation(targetPosition, targetRotation);
            SyncManagerToNavigation();
        }

        _entryCoroutine = null;
        _isEntering = false;
        BeginTutorial();
    }

    private void BeginTutorial()
    {
        _isRunning = true;
        AdvanceToNextStep();
    }

    private void OnAdvancePerformed(InputAction.CallbackContext context)
    {
        if (!_isRunning ||
            (audioSource != null && audioSource.isPlaying) ||
            (_tawafSimulation != null && _tawafSimulation.IsDialogueAudioPlaying))
        {
            return;
        }

        AdvanceToNextStep();
    }

    private void AttachTawafSimulation()
    {
        Transform kaaba = FindSceneTransform("Kaaba (bloc de demonstration)");
        Transform[] pilgrims =
        {
            FindSceneTransform("Pelerin_01 (capsule de demonstration)"),
            FindSceneTransform("Pelerin_02 (capsule de demonstration)"),
            FindSceneTransform("Pelerin_03 (capsule de demonstration)")
        };

        if (kaaba == null)
        {
            Debug.LogError("HajjGuideManager : objet Kaaba introuvable dans la scène.", this);
            return;
        }

        for (int i = 0; i < pilgrims.Length; i++)
        {
            if (pilgrims[i] == null)
            {
                Debug.LogError($"HajjGuideManager : pèlerin numéro {i + 1} introuvable dans la scène.", this);
                return;
            }
        }

        HajjTawafDemo simulation = GetComponent<HajjTawafDemo>();
        if (simulation == null)
        {
            simulation = gameObject.AddComponent<HajjTawafDemo>();
        }

        GameObject staticModel = Resources.Load<GameObject>("PilgrimModels/Pilgrim");
        GameObject walkingModel = Resources.Load<GameObject>("PilgrimModels/Walking");
        GameObject defaultModel = staticModel != null ? staticModel : walkingModel;
        if (managerVisualPrefab == null)
        {
            managerVisualPrefab = defaultModel;
        }

        if (pilgrimVisualPrefab == null)
        {
            pilgrimVisualPrefab = defaultModel;
            if (pilgrimVisualPrefab == null)
            {
                Debug.LogError(
                    "HajjGuideManager : modèle introuvable dans Assets/Resources/PilgrimModels/.",
                    this);
            }
        }

        dialoguePilgrim = pilgrims[2];
        simulation.ConfigureDemo(
            kaaba,
            transform,
            pilgrims,
            audioSource,
            dialoguePilgrim,
            arrivalPoint,
            managerVisualPrefab,
            pilgrimVisualPrefab);
        simulation.ConfigureCameras(
            desktopCamera != null ? desktopCamera : Camera.main,
            xrModeManager != null ? xrModeManager.XrCamera : null,
            xrModeManager != null && xrModeManager.XrOrigin != null ? xrModeManager.XrOrigin.transform : null);
        simulation.SetTotalLaps(1);
        _userLapTrigger = FindAnyObjectByType<HajarAlAswadTrigger>();
        if (_userLapTrigger != null)
        {
            _userLapTrigger.SetTargetLaps(1);
            ConfigureLapTrackingParticipant();
        }

        simulation.InitializeDemo();
        _tawafSimulation = simulation;
    }

    private void ConfigureLapTrackingParticipant()
    {
        if (_userLapTrigger == null)
        {
            return;
        }

        Transform participant = _useVrMode && xrModeManager != null && xrModeManager.XrOrigin != null
            ? xrModeManager.XrOrigin.transform
            : managerActor != null ? managerActor : transform;
        _userLapTrigger.SetTrackedParticipant(participant);
    }

    private void AttachCourtyardEnvironment()
    {
        Transform environmentRoot = FindSceneTransform("_Environment");
        if (environmentRoot == null)
        {
            Debug.LogError("HajjGuideManager : objet _Environment introuvable dans la scène.", this);
            return;
        }

        HajjCourtyardEnvironment courtyard = environmentRoot.GetComponent<HajjCourtyardEnvironment>();
        if (courtyard == null)
        {
            courtyard = environmentRoot.gameObject.AddComponent<HajjCourtyardEnvironment>();
        }

        _runtimeNavigation = environmentRoot.GetComponent<HajjRuntimeNavigation>();
        if (_runtimeNavigation == null)
        {
            _runtimeNavigation = environmentRoot.gameObject.AddComponent<HajjRuntimeNavigation>();
        }

        Transform floor = FindSceneTransform("Place du Haram (sol de demonstration)");
        Transform kaaba = FindSceneTransform("Kaaba (bloc de demonstration)");
        _tawafPath = environmentRoot.GetComponent<TawafPath>();
        if (_tawafPath == null && kaaba != null)
        {
            _tawafPath = environmentRoot.gameObject.AddComponent<TawafPath>();
            _tawafPath.Configure(kaaba, courtyard.HajarAlAswadAnchor);
        }

        bool navigationReady = _runtimeNavigation.BuildCourtyardNavigation(floor, kaaba);
        if (navigationReady && managerActor != null)
        {
            _runtimeNavigation.ConfigureManager(
                managerActor,
                out _managerAgent,
                out _managerCharacterController);
        }

        if (floor != null)
        {
            BoxCollider floorCollider = floor.GetComponent<BoxCollider>();
            if (floorCollider == null)
            {
                floorCollider = floor.gameObject.AddComponent<BoxCollider>();
                floorCollider.center = Vector3.zero;
                floorCollider.size = Vector3.one;
            }

            HajjSceneInteraction sceneInteraction = GetComponent<HajjSceneInteraction>();
            if (sceneInteraction == null)
            {
                sceneInteraction = gameObject.AddComponent<HajjSceneInteraction>();
            }

            sceneInteraction.Configure(floorCollider);
            sceneInteraction.ConfigureCamera(desktopCamera != null ? desktopCamera : Camera.main);
        }
    }

    private void SyncManagerToNavigation()
    {
        if (_runtimeNavigation != null && managerActor != null)
        {
            _runtimeNavigation.ConfigureManager(
                managerActor,
                out _managerAgent,
                out _managerCharacterController);
        }
    }

    private static Transform FindSceneTransform(string objectName)
    {
        GameObject sceneObject = GameObject.Find(objectName);
        return sceneObject != null ? sceneObject.transform : null;
    }

    private void AdvanceToNextStep()
    {
        _stepIndex++;

        int totalSteps = TotalStepCount;
        if (_stepIndex >= totalSteps)
        {
            CompleteGuide();
            return;
        }

        GetStepAt(
            _stepIndex,
            out TutorialState stepState,
            out DialogueSpeaker speaker,
            out string arabicText,
            out AudioClip voiceClip,
            out PilgrimCommand command);

        SetState(stepState);
        bool pilgrimSpeaking = speaker == DialogueSpeaker.Pilgrim;
        string speakerName = pilgrimSpeaking ? "الحاج" : "المرشد";
        string dialogueLine = $"{speakerName}\n{arabicText ?? string.Empty}";
        onArabicTextChanged.Invoke(dialogueLine);
        DialogueStepChanged?.Invoke(dialogueLine, pilgrimSpeaking);
        _tawafSimulation?.ShowDialogueLine(dialogueLine);
        _tawafSimulation?.SetDialogueSpeakerSpeaking(pilgrimSpeaking);
        ApplyPilgrimCommand(command);

        if (voiceClip == null &&
            demoArabicVoiceClips != null &&
            _stepIndex < demoArabicVoiceClips.Length)
        {
            voiceClip = demoArabicVoiceClips[_stepIndex];
        }

        if (voiceClip != null)
        {
            if (_tawafSimulation != null)
            {
                _tawafSimulation.PlayDialogueClip(voiceClip, pilgrimSpeaking);
            }
            else if (audioSource != null)
            {
                audioSource.clip = voiceClip;
                audioSource.Play();
            }
        }
    }

    private bool HasScenarioAssetSteps()
    {
        return scenarioAsset != null && scenarioAsset.Steps != null && scenarioAsset.Steps.Count > 0;
    }

    private void GetStepAt(
        int index,
        out TutorialState stepState,
        out DialogueSpeaker speaker,
        out string arabicText,
        out AudioClip voiceClip,
        out PilgrimCommand command)
    {
        if (HasScenarioAssetSteps())
        {
            HajjDialogueStep soStep = scenarioAsset.Steps[index];
            stepState = (TutorialState)(int)soStep.State;
            // Hajj.Scenario.TutorialState a PracticeWorkshop en index 3, Action en 4, Completed en 5
            if (soStep.State == Hajj.Scenario.TutorialState.Action)
            {
                stepState = TutorialState.Action;
            }
            else if (soStep.State == Hajj.Scenario.TutorialState.Completed)
            {
                stepState = TutorialState.Completed;
            }
            else if (soStep.State == Hajj.Scenario.TutorialState.PracticeWorkshop)
            {
                stepState = TutorialState.PracticeWorkshop;
            }

            speaker = soStep.Speaker == Hajj.Scenario.DialogueSpeaker.Pilgrim
                ? DialogueSpeaker.Pilgrim
                : DialogueSpeaker.Manager;
            arabicText = soStep.ArabicText;
            voiceClip = soStep.VoiceClip;
            command = (PilgrimCommand)(int)soStep.PilgrimCommand;
            return;
        }

        TutorialStep step = steps[index];
        stepState = step.State;
        speaker = step.Speaker;
        arabicText = step.ArabicText;
        voiceClip = step.VoiceClip;
        command = step.PilgrimCommand;
    }

    private void ApplyPilgrimCommand(PilgrimCommand command)
    {
        _tawafSimulation?.ApplyPilgrimCommand(command);

        foreach (Animator animator in pilgrimAnimators)
        {
            if (animator == null)
            {
                continue;
            }

            switch (command)
            {
                case PilgrimCommand.Stop:
                    SetAnimatorBool(animator, walkParameter, false);
                    break;
                case PilgrimCommand.RaiseHand:
                    if (HasParameter(animator, raiseHandTrigger, AnimatorControllerParameterType.Trigger))
                    {
                        animator.SetTrigger(raiseHandTrigger);
                    }
                    break;
                case PilgrimCommand.Walk:
                    SetAnimatorBool(animator, walkParameter, true);
                    break;
            }
        }
    }

    private void SetAnimatorBool(Animator animator, string parameterName, bool value)
    {
        if (HasParameter(animator, parameterName, AnimatorControllerParameterType.Bool))
        {
            animator.SetBool(parameterName, value);
        }

        animator.speed = value ? 1f : 0f;
    }

    private static bool HasParameter(
        Animator animator,
        string parameterName,
        AnimatorControllerParameterType expectedType)
    {
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name == parameterName && parameter.type == expectedType)
            {
                return true;
            }
        }

        Debug.LogWarning(
            $"L'Animator « {animator.name} » n'a pas le paramètre {expectedType} « {parameterName} ».",
            animator);
        return false;
    }

    private void CompleteGuide()
    {
        _isRunning = false;
        PilgrimCommand lastCommand = PilgrimCommand.Stop;
        int totalSteps = TotalStepCount;
        if (_stepIndex >= 0 && _stepIndex < totalSteps)
        {
            GetStepAt(_stepIndex, out _, out _, out _, out _, out lastCommand);
        }

        if (lastCommand != PilgrimCommand.Walk)
        {
            ApplyPilgrimCommand(PilgrimCommand.Stop);
        }

        SetState(TutorialState.Completed);
        onTutorialCompleted.Invoke();
    }

    private void SetState(TutorialState state)
    {
        CurrentState = state;
        onStateChanged.Invoke(state.ToString());
        TutorialStateChanged?.Invoke(state);
    }
}
