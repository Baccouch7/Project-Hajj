using System;
using System.Collections;
using System.Collections.Generic;
using Hajj.Characters;
using Hajj.Tawaf;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(20)]
public class HajjTawafDemo : MonoBehaviour
{
    private sealed class CharacterRig
    {
        public Transform leftArm;
        public Transform rightArm;
        public Transform leftLeg;
        public Transform rightLeg;
        public bool isManager;
        public bool isConversationSpeaker;
        public float phase;
    }

    private sealed class ImportedWalkVisual
    {
        public Transform visual;
        public Vector3 initialLocalPosition;
        public Quaternion initialLocalRotation;
        public bool isManager;
        public bool isConversationSpeaker;
        public float phase;
    }

    [Header("Repères de la scène")]
    [SerializeField] private Transform kaaba;
    [SerializeField] private Transform manager;
    [SerializeField] private Transform[] pilgrims = Array.Empty<Transform>();
    [SerializeField] private AudioSource managerAudioSource;
    [SerializeField] private Transform conversationPilgrim;
    [SerializeField] private Transform conversationPoint;
    [SerializeField] private GameObject managerVisualPrefab;
    [SerializeField] private GameObject pilgrimVisualPrefab;
    [SerializeField] private string walkAnimatorParameter = "IsWalking";
    [SerializeField] private string prayAnimatorParameter = "IsPraying";
    [SerializeField] private string raiseHandAnimatorTrigger = "RaiseHand";

    [Header("Simulation du tawaf")]
    [SerializeField, Min(3)] private int targetPilgrimCount = 65;
    [SerializeField, Min(1)] private int orbitLanes = 5;
    [SerializeField, Min(1)] private int tawafLaps = 1;
    [SerializeField, Min(0.1f)] private float firstOrbitRadius = 7.4f;
    [SerializeField, Min(0.1f)] private float laneSpacing = 1.8f;
    [SerializeField] private bool startCrowdWalkingImmediately = true;
    [SerializeField] private TawafPath tawafPath;
    [SerializeField, Min(0f)] private float conversationReturnDuration = 1.5f;
    [SerializeField, Tooltip("Vitesse négative : rotation anti-horaire vue du dessus.")]
    private float orbitSpeedDegrees = -3f;
    [SerializeField, Min(0.1f)] private float managerWalkAnimationSpeed = 0.85f;
    [SerializeField, Min(0.1f)] private float pilgrimWalkAnimationSpeed = 0.55f;
    [SerializeField, Min(0f)] private float gentleBobHeight = 0.025f;

    [Header("Matériaux")]
    [SerializeField] private Material pilgrimMaterial;
    [SerializeField] private Material managerMaterial;
    [SerializeField] private Material darkMaterial;
    [SerializeField] private bool frameDemoCamera = true;
    [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 5f, -10f);
    [SerializeField, Min(0.1f)] private float cameraFollowSmoothness = 8f;
    [SerializeField, Tooltip("Vue du bureau à hauteur des yeux, sans afficher le personnage contrôlé.")]
    private bool desktopFirstPersonView = true;
    [SerializeField, Range(1f, 2.2f)]
    private float desktopEyeHeight = 1.65f;
    [SerializeField, Tooltip("Décalage de la caméra pendant la prière pour afficher le joueur en arrière.")]
    private Vector3 prayerCameraOffset = new Vector3(0f, 2.1f, -4f);
    [SerializeField] private Camera desktopCamera;
    [SerializeField] private Camera xrCamera;
    [SerializeField] private Transform xrOrigin;
    [SerializeField] private bool startInDesktopMode = false;

    private Text _speechText;
    private Camera _demoCamera;
    private Vector3[] _initialScales;
    private float[] _initialHeights;
    private float _orbitAngleTravelled;
    private int _completedLaps;
    private readonly List<CharacterRig> _characterRigs = new List<CharacterRig>();
    private readonly List<ImportedWalkVisual> _importedWalkVisuals = new List<ImportedWalkVisual>();
    private Material _skinMaterial;
    private Material _managerAccentMaterial;
    private Material _texturedPilgrimMaterial;
    private Material _texturedManagerMaterial;
    private Material[] _texturedPilgrimVariants;
    private Material[] _prayerRugMaterials;
    private Material[] _crowdMaterials;
    private Text _lapCounterText;
    private Vector3 _lastManagerPosition;
    private bool _pilgrimsWalking;
    private bool _pilgrimsRaiseHands;
    private bool _managerSpeaking;
    private bool _pilgrimSpeaking;
    private AudioSource _conversationAudioSource;
    private string _pendingDialogueText;
    private bool _conversationPilgrimReturning;
    private bool _conversationPilgrimReleased;
    private Coroutine _conversationReturnCoroutine;
    private Animator _managerAnimator;
    private readonly List<Animator> _pilgrimAnimators = new List<Animator>();
    private readonly List<Transform> _pilgrimRightArms = new List<Transform>();
    private Animator _conversationAnimator;
    private Transform _managerRightArm;
    private Mesh _sharedSkinnedPilgrimMesh;
    private bool _lastManagerWalkingState;
    private RuntimeAnimatorController _walkingAnimatorController;
    private GameObject _speechCanvasObject;
    private bool _useVrMode;
    private bool _managerPraying;
    private bool _tawafMilestoneNotified;

    public bool IsDialogueAudioPlaying =>
        (managerAudioSource != null && managerAudioSource.isPlaying) ||
        (_conversationAudioSource != null && _conversationAudioSource.isPlaying);

    public int CompletedLaps => _completedLaps;
    public int TotalLaps => tawafLaps;
    public bool IsWalking => _pilgrimsWalking;

    public void SetTotalLaps(int laps)
    {
        tawafLaps = Mathf.Max(1, laps);
        UpdateLapCounter();
    }

    public event Action<string> DialogueLineShown;
    public event Action<int, int> LapChanged;
    public event Action TawafCompleted;

    private bool _hasInitialized;

    private void Awake()
    {
        _useVrMode = !startInDesktopMode;
        if (desktopCamera == null)
        {
            desktopCamera = Camera.main;
        }
    }

    private void Start()
    {
        if (!_hasInitialized)
        {
            InitializeDemo();
        }
    }

    public void InitializeDemo()
    {
        if (_hasInitialized)
        {
            return;
        }

        if (kaaba == null || manager == null || pilgrims == null || pilgrims.Length == 0)
        {
            Debug.LogError("HajjTawafDemo : assignez la Kaaba, le Manager et les pèlerins.", this);
            enabled = false;
            return;
        }

        _hasInitialized = true;
        if (desktopCamera == null)
        {
            desktopCamera = Camera.main;
        }

        if (tawafPath == null)
        {
            tawafPath = FindAnyObjectByType<TawafPath>();
        }

        HajjCourtyardEnvironment courtyard = FindAnyObjectByType<HajjCourtyardEnvironment>();
        float minSafeRadius = courtyard != null ? courtyard.KaabaClearanceRadius : 7.4f;
        // 5 couloirs bien espaces et ~65 pelerins pour zero chevauchement et un FPS fluide
        orbitLanes = 5;
        targetPilgrimCount = 65;
        firstOrbitRadius = Mathf.Max(minSafeRadius + 0.35f, 7.4f);
        if (courtyard != null && courtyard.UsingImportedMasjid && courtyard.SuggestedMaxOrbitRadius > firstOrbitRadius + 4f)
        {
            float fitSpacing = (courtyard.SuggestedMaxOrbitRadius - firstOrbitRadius) / Mathf.Max(1, orbitLanes - 1);
            laneSpacing = Mathf.Clamp(fitSpacing, 1.55f, 2.25f);
        }
        else
        {
            laneSpacing = Mathf.Clamp(laneSpacing, 1.65f, 2.25f);
        }

        if (tawafPath != null)
        {
            tawafPath.ConfigureMetrics(firstOrbitRadius, laneSpacing, orbitLanes);
        }

        if (startCrowdWalkingImmediately)
        {
            _pilgrimsWalking = true;
        }

        LoadSceneMaterials();
        PrepareSkinnedPilgrimRig(ref managerVisualPrefab, ref pilgrimVisualPrefab);
        ApplyFloorMaterial();
        _demoCamera = GetActiveModeCamera();
        int initialPilgrimCount = pilgrims.Length;
        BuildCrowd();
        FrameDemoCamera();

        _initialScales = new Vector3[pilgrims.Length];
        _initialHeights = new float[pilgrims.Length];
        for (int i = 0; i < pilgrims.Length; i++)
        {
            if (pilgrims[i] == null)
            {
                Debug.LogError($"HajjTawafDemo : le pèlerin à l'index {i} n'est pas assigné.", this);
                enabled = false;
                return;
            }

            pilgrims[i].localScale = Vector3.one;
            _initialScales[i] = Vector3.one;
            _initialHeights[i] = 0f;
            Renderer existingBody = pilgrims[i].GetComponent<Renderer>();
            if (existingBody != null)
            {
                existingBody.enabled = false;
            }

            // BuildCrowd() a deja ajoute le visuel aux pelerins >= initialPilgrimCount.
            // Ne jamais appeler AddCharacterVisual deux fois (cela creait 2 hommes dans 1 seul !).
            if (i < initialPilgrimCount)
            {
                if (pilgrimVisualPrefab == null)
                {
                    AddBodyParts(pilgrims[i], pilgrimMaterial, 1f, false);
                }
                else
                {
                    AddCharacterVisual(pilgrims[i], pilgrimVisualPrefab, false);
                }
            }

            EnsurePilgrimCollider(pilgrims[i]);

            if (pilgrims[i] != conversationPilgrim)
            {
                GetOrbitPose(i, _orbitAngleTravelled, out Vector3 initialPosition, out Quaternion initialRotation);
                pilgrims[i].SetPositionAndRotation(initialPosition, initialRotation);
            }
        }

        Renderer[] oldManagerRenderers = manager.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer oldRenderer in oldManagerRenderers)
        {
            if (oldRenderer.transform == manager ||
                oldRenderer.name.Contains("Silhouette du Manager"))
            {
                oldRenderer.enabled = false;
            }
        }

        StageConversationPilgrim();
        if (managerVisualPrefab == null)
        {
            AddBodyParts(manager, managerMaterial, 1f, true);
        }
        else
        {
            _managerAnimator = AddCharacterVisual(manager, managerVisualPrefab, true);
        }

        SpawnPrayerWorshippers();

        CreateArabicSpeechBoard();
        if (!string.IsNullOrEmpty(_pendingDialogueText))
        {
            ShowArabicLine(_pendingDialogueText);
        }

        SetManagerVisualVisible(_managerPraying);
        UpdateLapCounter();
        SetPilgrimWalkingAnimation(_pilgrimsWalking);
        _lastManagerPosition = manager.position;

        if (managerAudioSource != null)
        {
            managerAudioSource.spatialBlend = _useVrMode ? 0.9f : 0f;
            managerAudioSource.minDistance = 2f;
            managerAudioSource.maxDistance = 30f;
        }

    }

    public void ConfigureDemo(
        Transform kaabaTransform,
        Transform managerTransform,
        Transform[] pilgrimTransforms,
        AudioSource audioSource,
        Transform dialoguePilgrimTransform,
        Transform dialoguePoint,
        GameObject managerPrefab,
        GameObject pilgrimPrefab)
    {
        kaaba = kaabaTransform;
        manager = managerTransform;
        List<Transform> configuredPilgrims = new List<Transform>(pilgrimTransforms);
        foreach (Transform pilgrim in pilgrims)
        {
            if (pilgrim != null &&
                pilgrim.name.StartsWith("Tawaf Pilgrim", StringComparison.Ordinal) &&
                !configuredPilgrims.Contains(pilgrim))
            {
                configuredPilgrims.Add(pilgrim);
            }
        }

        pilgrims = configuredPilgrims.ToArray();
        managerAudioSource = audioSource;
        conversationPilgrim = dialoguePilgrimTransform;
        conversationPoint = dialoguePoint;
        GameObject staticPilgrimModel = Resources.Load<GameObject>("PilgrimModels/Pilgrim");
        GameObject walkingModel = Resources.Load<GameObject>("PilgrimModels/Walking");
        GameObject defaultModel = staticPilgrimModel != null ? staticPilgrimModel : walkingModel;
        if (managerPrefab == null)
        {
            managerPrefab = defaultModel;
        }

        if (pilgrimPrefab == null)
        {
            pilgrimPrefab = defaultModel;
        }

        _walkingAnimatorController =
            Resources.Load<RuntimeAnimatorController>("PilgrimModels/Walking");

        managerVisualPrefab = managerPrefab;
        pilgrimVisualPrefab = pilgrimPrefab;

        EnsureConversationAudioSource();

        if (_initialScales != null && _initialScales.Length != pilgrims.Length)
        {
            _initialScales = new Vector3[pilgrims.Length];
            _initialHeights = new float[pilgrims.Length];
            for (int i = 0; i < pilgrims.Length; i++)
            {
                _initialScales[i] = Vector3.one;
                _initialHeights[i] = 0f;
            }
        }
    }

    public void ConfigureCameras(Camera desktopCameraTransform, Camera xrRigCamera, Transform xrRigOrigin)
    {
        desktopCamera = desktopCameraTransform;
        xrCamera = xrRigCamera;
        xrOrigin = xrRigOrigin;
        SetMode(_useVrMode);
    }

    public void SetMode(bool useVrMode)
    {
        _useVrMode = useVrMode;
        _demoCamera = GetActiveModeCamera();
        SetManagerVisualVisible(_managerPraying);
        if (_speechCanvasObject != null)
        {
            _speechCanvasObject.SetActive(!_useVrMode);
        }

        if (managerAudioSource != null)
        {
            managerAudioSource.spatialBlend = _useVrMode ? 0.9f : 0f;
        }

        if (_conversationAudioSource != null)
        {
            _conversationAudioSource.spatialBlend = _useVrMode ? 0.9f : 0f;
        }

        if (!_useVrMode)
        {
            FrameDemoCamera();
        }
    }

    private Camera GetActiveModeCamera()
    {
        return _useVrMode ? xrCamera : desktopCamera;
    }

    private void Update()
    {
        if (kaaba == null || pilgrims == null || _initialScales == null)
        {
            return;
        }

        if (_pilgrimsWalking)
        {
            _orbitAngleTravelled += Mathf.Abs(orbitSpeedDegrees) * Time.deltaTime;

            int currentLap = Mathf.Min(tawafLaps, Mathf.FloorToInt(_orbitAngleTravelled / 360f));
            if (currentLap != _completedLaps)
            {
                _completedLaps = currentLap;
                UpdateLapCounter();
            }

            if (!_tawafMilestoneNotified && _completedLaps >= tawafLaps)
            {
                _tawafMilestoneNotified = true;
                TawafCompleted?.Invoke();
                Debug.Log("HajjTawafDemo : 1er tour de Tawaf accompli ; la foule continue le Tawaf.", this);
            }
        }

        float elapsedOrbit = Mathf.Sign(orbitSpeedDegrees) * _orbitAngleTravelled;

        for (int i = 0; i < pilgrims.Length; i++)
        {
            Transform pilgrim = pilgrims[i];
            if (pilgrim == null ||
                (pilgrim == conversationPilgrim && !_conversationPilgrimReleased))
            {
                continue;
            }

            Vector3 targetPosition = pilgrim.position;
            Quaternion targetRotation = pilgrim.rotation;
            if (_pilgrimsWalking)
            {
                ComputeStaggeredOrbitPose(i, elapsedOrbit, out targetPosition, out targetRotation);
            }

            targetPosition.y = _initialHeights[i];
            SetPilgrimPose(pilgrim, targetPosition, targetRotation);
        }

        float managerSpeed = Vector3.Distance(manager.position, _lastManagerPosition) / Mathf.Max(Time.deltaTime, 0.001f);
        _lastManagerPosition = manager.position;
        AnimateCharacterRigs(managerSpeed);
        AnimateImportedWalkVisuals(managerSpeed);
        SetManagerWalkingAnimation(managerSpeed > 0.12f);
    }

    private void LateUpdate()
    {
        if (_pilgrimsRaiseHands)
        {
            for (int i = 0; i < _pilgrimRightArms.Count; i++)
            {
                if (_pilgrimRightArms[i] != null)
                {
                    _pilgrimRightArms[i].localRotation *= Quaternion.Euler(0f, 0f, -95f);
                }
            }
        }

        if (_useVrMode)
        {
            return;
        }

        if (manager != null && _demoCamera != null)
        {
            Vector3 desiredPosition;
            Quaternion desiredRotation;

            if (desktopFirstPersonView && !_managerPraying)
            {
                desiredPosition = manager.position + Vector3.up * desktopEyeHeight;
                desiredRotation = manager.rotation;
            }
            else if (_managerPraying)
            {
                desiredPosition = manager.TransformPoint(prayerCameraOffset);
                Vector3 lookTarget = manager.position + Vector3.up * 0.9f;
                desiredRotation = Quaternion.LookRotation(lookTarget - desiredPosition, Vector3.up);
            }
            else
            {
                desiredPosition = manager.TransformPoint(cameraOffset);
                Vector3 lookTarget = manager.position + Vector3.up * 1.55f + manager.forward * 7f;
                desiredRotation = Quaternion.LookRotation(lookTarget - desiredPosition, Vector3.up);
            }

            float followBlend = 1f - Mathf.Exp(-cameraFollowSmoothness * Time.deltaTime);
            _demoCamera.transform.position = Vector3.Lerp(
                _demoCamera.transform.position,
                desiredPosition,
                followBlend);
            _demoCamera.transform.rotation = Quaternion.Slerp(
                _demoCamera.transform.rotation,
                desiredRotation,
                followBlend);
        }

    }

    private void OnDisable()
    {
        StopDialogueAudio();
    }

    private void OnDestroy()
    {
        if (_sharedSkinnedPilgrimMesh != null)
        {
            Destroy(_sharedSkinnedPilgrimMesh);
            _sharedSkinnedPilgrimMesh = null;
        }

        DestroyRuntimeMaterial(_texturedPilgrimMaterial);
        DestroyRuntimeMaterial(_texturedManagerMaterial);
        if (_texturedPilgrimVariants != null)
        {
            foreach (Material variant in _texturedPilgrimVariants)
            {
                DestroyRuntimeMaterial(variant);
            }
        }
        if (_prayerRugMaterials != null)
        {
            foreach (Material rugMat in _prayerRugMaterials)
            {
                DestroyRuntimeMaterial(rugMat);
            }
        }
        DestroyRuntimeMaterial(managerMaterial);
        DestroyRuntimeMaterial(pilgrimMaterial);
        DestroyRuntimeMaterial(_skinMaterial);
        DestroyRuntimeMaterial(_managerAccentMaterial);

        if (_crowdMaterials == null)
        {
            return;
        }

        foreach (Material crowdMaterial in _crowdMaterials)
        {
            DestroyRuntimeMaterial(crowdMaterial);
        }
    }

    private void SpawnPrayerWorshippers()
    {
        if (pilgrimVisualPrefab == null || pilgrims == null || pilgrims.Length == 0)
        {
            return;
        }

        Transform root = new GameObject("Prayer_Worshippers").transform;
        root.SetParent(pilgrims[0].parent, false);

        HajjCourtyardEnvironment courtyard = FindAnyObjectByType<HajjCourtyardEnvironment>();
        Vector3 galleryCenter = courtyard != null && courtyard.CoveredGalleryPrayerCenter != Vector3.zero
            ? courtyard.CoveredGalleryPrayerCenter
            : new Vector3(-2.0f, 0f, kaaba.position.z + 27.5f);

        const int rows = 3;
        const int cols = 8;
        const float spacingX = 1.28f;
        const float spacingZ = 0.98f;

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                int idx = r * cols + c + 1;
                Vector3 pos = new Vector3(
                    galleryCenter.x + (r - 1) * spacingX,
                    0f,
                    galleryCenter.z + (c - (cols - 1) * 0.5f) * spacingZ);
                Vector3 toKaaba = new Vector3(kaaba.position.x - pos.x, 0f, kaaba.position.z - pos.z);
                Quaternion rot = toKaaba.sqrMagnitude > 0.01f
                    ? Quaternion.LookRotation(toKaaba.normalized, Vector3.up)
                    : Quaternion.identity;

                // Tapis de priere (Sajjada) discret sous chaque fidele
                CreatePrayerRug(root, pos, rot, (r + c) % 2);

                GameObject worshipper = new GameObject($"Prayer Worshipper {idx:00}");
                worshipper.transform.SetParent(root, false);
                worshipper.transform.SetPositionAndRotation(pos, rot);
                worshipper.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.94f, 1.05f);

                Animator anim = AddCharacterVisual(worshipper.transform, pilgrimVisualPrefab, false);
                if (anim != null && HasAnimatorParameter(anim, prayAnimatorParameter, AnimatorControllerParameterType.Bool))
                {
                    anim.SetBool(walkAnimatorParameter, false);
                    anim.SetBool(prayAnimatorParameter, true);
                    anim.speed = UnityEngine.Random.Range(0.83f, 0.87f);
                    // Priere en Jama'ah : meme posture avec un leger decalage humain naturel
                    if (anim.HasState(0, Animator.StringToHash("Praying")))
                    {
                        anim.Play("Praying", 0, UnityEngine.Random.Range(0f, 0.06f));
                    }
                    else
                    {
                        anim.Update(UnityEngine.Random.Range(0f, 0.12f));
                    }
                }
            }
        }
    }

    private void CreatePrayerRug(Transform parent, Vector3 position, Quaternion rotation, int colorIndex)
    {
        GameObject rug = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rug.name = "Sajjada";
        rug.transform.SetParent(parent, false);
        rug.transform.SetPositionAndRotation(new Vector3(position.x, 0.008f, position.z), rotation);
        rug.transform.localScale = new Vector3(0.68f, 0.012f, 1.12f);

        Collider col = rug.GetComponent<Collider>();
        if (col != null)
        {
            Destroy(col);
        }

        Renderer r = rug.GetComponent<Renderer>();
        if (r != null && _prayerRugMaterials != null && _prayerRugMaterials.Length > 0)
        {
            r.sharedMaterial = _prayerRugMaterials[colorIndex % _prayerRugMaterials.Length];
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private void StageConversationPilgrim()
    {
        if (conversationPilgrim == null || manager == null)
        {
            Debug.LogError("HajjTawafDemo : assignez le pèlerin du dialogue et le Manager.", this);
            return;
        }

        Transform anchor = conversationPoint != null ? conversationPoint : manager;
        Vector3 position = anchor.position + anchor.right * 1.8f;
        position.y = 0f;
        SetPilgrimPose(
            conversationPilgrim,
            position,
            Quaternion.LookRotation(manager.position - position, Vector3.up));

        EnsureConversationAudioSource();
    }

    private void EnsureConversationAudioSource()
    {
        if (conversationPilgrim == null)
        {
            return;
        }

        _conversationAudioSource = conversationPilgrim.GetComponent<AudioSource>();
        if (_conversationAudioSource == null)
        {
            _conversationAudioSource = conversationPilgrim.gameObject.AddComponent<AudioSource>();
        }

        _conversationAudioSource.playOnAwake = false;
        _conversationAudioSource.loop = false;
        _conversationAudioSource.spatialBlend = 0f;
    }

    public void ShowDialogueLine(string text)
    {
        _pendingDialogueText = text;
        ShowArabicLine(text);
    }

    public void SetDialogueSpeakerSpeaking(bool pilgrimSpeaking)
    {
        _pilgrimSpeaking = pilgrimSpeaking;
        _managerSpeaking = !pilgrimSpeaking;
    }

    public void PlayDialogueClip(AudioClip clip, bool pilgrimSpeaking)
    {
        if (clip == null)
        {
            return;
        }

        AudioSource source = pilgrimSpeaking ? _conversationAudioSource : managerAudioSource;
        if (source == null)
        {
            Debug.LogError(
                pilgrimSpeaking
                    ? "HajjTawafDemo : source audio du pèlerin introuvable."
                    : "HajjTawafDemo : source audio du Manager introuvable.",
                this);
            return;
        }

        StopDialogueAudio();
        source.clip = clip;
        source.Play();
    }

    public void StopDialogueAudio()
    {
        if (managerAudioSource != null)
        {
            managerAudioSource.Stop();
        }

        if (_conversationAudioSource != null)
        {
            _conversationAudioSource.Stop();
        }
    }

    public void ResetConversationPilgrim()
    {
        if (_conversationReturnCoroutine != null)
        {
            StopCoroutine(_conversationReturnCoroutine);
            _conversationReturnCoroutine = null;
        }

        _conversationPilgrimReleased = false;
        _conversationPilgrimReturning = false;
        _pilgrimSpeaking = false;
        _tawafMilestoneNotified = false;
        _pilgrimsWalking = startCrowdWalkingImmediately;
        SetPilgrimWalkingAnimation(_pilgrimsWalking);
        SetAnimatorBoolIfPresent(_conversationAnimator, walkAnimatorParameter, false, pilgrimWalkAnimationSpeed);
        StageConversationPilgrim();
    }

    public void ApplyPilgrimCommand(HajjGuideManager.PilgrimCommand command)
    {
        switch (command)
        {
            case HajjGuideManager.PilgrimCommand.Stop:
                if (!startCrowdWalkingImmediately)
                {
                    _pilgrimsWalking = false;
                    SetPilgrimWalkingAnimation(false);
                }
                _pilgrimsRaiseHands = false;
                CancelConversationReturn();
                break;
            case HajjGuideManager.PilgrimCommand.RaiseHand:
                if (!startCrowdWalkingImmediately)
                {
                    _pilgrimsWalking = false;
                    SetPilgrimWalkingAnimation(false);
                }
                _pilgrimsRaiseHands = true;
                TriggerPilgrimAnimation(raiseHandAnimatorTrigger);
                CancelConversationReturn();
                break;
            case HajjGuideManager.PilgrimCommand.Walk:
                _pilgrimsRaiseHands = false;
                SetPilgrimWalkingAnimation(true);
                if (_completedLaps >= tawafLaps)
                {
                    _pilgrimsWalking = false;
                }
                else if (conversationPilgrim != null && !_conversationPilgrimReleased)
                {
                    if (!_conversationPilgrimReturning)
                    {
                        _conversationReturnCoroutine = StartCoroutine(ReturnConversationPilgrimToTawaf());
                    }
                }
                else
                {
                    _pilgrimsWalking = true;
                }
                break;
        }
    }

    private void CancelConversationReturn()
    {
        if (_conversationReturnCoroutine == null)
        {
            return;
        }

        StopCoroutine(_conversationReturnCoroutine);
        _conversationReturnCoroutine = null;
        _conversationPilgrimReturning = false;
    }

    private IEnumerator ReturnConversationPilgrimToTawaf()
    {
        if (conversationPilgrim == null)
        {
            Debug.LogError("HajjTawafDemo : impossible de réintégrer un pèlerin de dialogue non assigné.", this);
            _conversationReturnCoroutine = null;
            yield break;
        }

        _conversationPilgrimReturning = true;
        SetAnimatorBoolIfPresent(_conversationAnimator, walkAnimatorParameter, true, pilgrimWalkAnimationSpeed);
        Vector3 startPosition = conversationPilgrim.position;
        Quaternion startRotation = conversationPilgrim.rotation;
        int pilgrimIndex = Array.IndexOf(pilgrims, conversationPilgrim);
        float elapsed = 0f;
        float duration = Mathf.Max(0f, conversationReturnDuration);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
            float easedProgress = Mathf.SmoothStep(0f, 1f, progress);
            GetOrbitPose(pilgrimIndex, _orbitAngleTravelled, out Vector3 targetPosition, out Quaternion targetRotation);
            SetPilgrimPose(
                conversationPilgrim,
                Vector3.Lerp(startPosition, targetPosition, easedProgress),
                Quaternion.Slerp(startRotation, targetRotation, easedProgress));
            yield return null;
        }

        GetOrbitPose(pilgrimIndex, _orbitAngleTravelled, out Vector3 finalPosition, out Quaternion finalRotation);
        SetPilgrimPose(conversationPilgrim, finalPosition, finalRotation);
        _conversationPilgrimReleased = true;
        _conversationPilgrimReturning = false;
        _pilgrimsWalking = _completedLaps < tawafLaps;
        SetPilgrimWalkingAnimation(_pilgrimsWalking);
        SetAnimatorBoolIfPresent(_conversationAnimator, walkAnimatorParameter, _pilgrimsWalking, pilgrimWalkAnimationSpeed);
        _conversationReturnCoroutine = null;
    }

    private void GetOrbitPose(int index, float angleTravelled, out Vector3 position, out Quaternion rotation)
    {
        float elapsedOrbit = Mathf.Sign(orbitSpeedDegrees) * angleTravelled;
        ComputeStaggeredOrbitPose(index, elapsedOrbit, out position, out rotation);
    }

    private void ComputeStaggeredOrbitPose(int index, float elapsedOrbitDeg, out Vector3 position, out Quaternion rotation)
    {
        int total = Mathf.Max(1, pilgrims.Length);
        int lanes = Mathf.Max(1, orbitLanes);
        int basePerLane = total / lanes;
        int remainder = total % lanes;

        // Repartit les pelerins de facon equilibree : couloirs interieurs legerement moins denses,
        // couloirs exterieurs plus grands => espacement naturel sans aucun chevauchement
        int lane = 0;
        int positionInLane = 0;
        int countInLane = 1;
        int cursor = 0;
        for (int l = 0; l < lanes; l++)
        {
            int n = basePerLane + (l >= lanes - remainder ? 1 : 0);
            if (index < cursor + n || l == lanes - 1)
            {
                lane = l;
                positionInLane = Mathf.Max(0, index - cursor);
                countInLane = Mathf.Max(1, n);
                break;
            }

            cursor += n;
        }

        // Decale les couloirs impairs d'un demi-pas pour que deux pelerins ne marchent jamais cote a cote
        float staggerDeg = (lane % 2 == 1) ? (180f / countInLane) : 0f;
        float angularJitter = Mathf.Sin(index * 2.17f) * 1.1f;
        float radialJitter = Mathf.Sin(index * 1.73f) * 0.05f;
        float angleDeg = positionInLane * (360f / countInLane) + staggerDeg + angularJitter + elapsedOrbitDeg;
        float angle = angleDeg * Mathf.Deg2Rad;
        float radius = firstOrbitRadius + lane * laneSpacing + radialJitter;

        Vector3 center = kaaba.position;
        Vector3 offset = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        Vector3 tangent = new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle)) * Mathf.Sign(orbitSpeedDegrees);

        float y = (_initialHeights != null && index < _initialHeights.Length) ? _initialHeights[index] : 0f;
        position = new Vector3(
            center.x + offset.x * radius,
            y,
            center.z + offset.z * radius);
        rotation = Quaternion.LookRotation(tangent, Vector3.up);
    }

    private static void SetPilgrimPose(Transform pilgrim, Vector3 position, Quaternion rotation)
    {
        Rigidbody body = pilgrim.GetComponent<Rigidbody>();
        if (body != null && body.isKinematic)
        {
            body.MovePosition(position);
            body.MoveRotation(rotation);
            return;
        }

        pilgrim.SetPositionAndRotation(position, rotation);
    }

    private void AnimateCharacterRigs(float managerSpeed)
    {
        foreach (CharacterRig rig in _characterRigs)
        {
            bool walking = rig.isManager
                ? managerSpeed > 0.12f
                : rig.isConversationSpeaker
                    ? _conversationPilgrimReturning || (_conversationPilgrimReleased && _pilgrimsWalking)
                    : _pilgrimsWalking;
            float amplitude = walking ? 1f : 0f;
            float animationSpeed = rig.isManager
                ? managerWalkAnimationSpeed
                : pilgrimWalkAnimationSpeed;
            float stride = Mathf.Sin(Time.time * 7f * animationSpeed + rig.phase) * 24f * amplitude;

            rig.leftLeg.localRotation = Quaternion.Euler(stride, 0f, 0f);
            rig.rightLeg.localRotation = Quaternion.Euler(-stride, 0f, 0f);

            if ((rig.isManager && _managerSpeaking) ||
                (rig.isConversationSpeaker && _pilgrimSpeaking))
            {
                rig.leftArm.localRotation = Quaternion.Euler(0f, 0f, 22f);
                rig.rightArm.localRotation = Quaternion.Euler(0f, 0f, -42f);
            }
            else if (_pilgrimsRaiseHands)
            {
                rig.leftArm.localRotation = Quaternion.Euler(0f, 0f, 68f);
                rig.rightArm.localRotation = Quaternion.Euler(0f, 0f, -68f);
            }
            else
            {
                rig.leftArm.localRotation = Quaternion.Euler(0f, 0f, 10f - stride * 0.32f);
                rig.rightArm.localRotation = Quaternion.Euler(0f, 0f, -10f + stride * 0.32f);
            }
        }
    }

    private void BuildCrowd()
    {
        List<Transform> people = new List<Transform>(pilgrims);
        Transform parent = pilgrims[0].parent;

        while (people.Count < targetPilgrimCount)
        {
            int index = people.Count - pilgrims.Length + 1;
            GameObject person = new GameObject($"Tawaf Pilgrim {index:000}");
            person.transform.SetParent(parent, false);
            person.transform.position = kaaba.position;
            person.transform.localScale = Vector3.one;

            if (pilgrimVisualPrefab == null)
            {
                Material clothes = _crowdMaterials[index % _crowdMaterials.Length];
                AddBodyParts(person.transform, clothes, 1f, false);
            }
            else
            {
                AddCharacterVisual(person.transform, pilgrimVisualPrefab, false);
            }

            EnsurePilgrimCollider(person.transform);
            people.Add(person.transform);
        }

        pilgrims = people.ToArray();
    }

    private void AnimateImportedWalkVisuals(float managerSpeed)
    {
        foreach (ImportedWalkVisual walkVisual in _importedWalkVisuals)
        {
            if (walkVisual.visual == null)
            {
                continue;
            }

            bool walking = walkVisual.isManager
                ? managerSpeed > 0.12f
                : walkVisual.isConversationSpeaker
                    ? _conversationPilgrimReturning ||
                      (_conversationPilgrimReleased && _pilgrimsWalking)
                    : _pilgrimsWalking;
            if (!walking)
            {
                walkVisual.visual.localPosition = walkVisual.initialLocalPosition;
                walkVisual.visual.localRotation = walkVisual.initialLocalRotation;
                continue;
            }

            float animationSpeed = walkVisual.isManager
                ? managerWalkAnimationSpeed
                : pilgrimWalkAnimationSpeed;
            float stride = Time.time * 8f * animationSpeed + walkVisual.phase;
            walkVisual.visual.localPosition = walkVisual.initialLocalPosition +
                Vector3.up * (Mathf.Abs(Mathf.Sin(stride)) * 0.035f);
            walkVisual.visual.localRotation = walkVisual.initialLocalRotation *
                Quaternion.Euler(2f, Mathf.Sin(stride) * 2f, Mathf.Sin(stride) * 1.5f);
        }
    }

    private Animator AddCharacterVisual(Transform characterRoot, GameObject visualPrefab, bool isManager)
    {
        GameObject visual = Instantiate(visualPrefab, characterRoot, false);
        visual.name = $"{characterRoot.name} Visual";
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;

        Renderer[] visualRenderers = visual.GetComponentsInChildren<Renderer>(true);
        if (visualRenderers.Length == 0)
        {
            Debug.LogError($"HajjTawafDemo : le modèle « {visualPrefab.name} » ne contient aucun Renderer.", visualPrefab);
            Destroy(visual);
            return null;
        }

        Bounds visualBounds = GetCombinedBounds(visualRenderers);
        if (visualBounds.size.y <= 0.001f)
        {
            Debug.LogError($"HajjTawafDemo : hauteur invalide dans le modèle « {visualPrefab.name} ».", visualPrefab);
            Destroy(visual);
            return null;
        }

        visual.transform.localScale = Vector3.one * (1.72f / visualBounds.size.y);
        visualBounds = GetCombinedBounds(visualRenderers);
        visual.transform.position += new Vector3(
            characterRoot.position.x - visualBounds.center.x,
            characterRoot.position.y - visualBounds.min.y,
            characterRoot.position.z - visualBounds.center.z);

        Animator animator = visual.GetComponentInChildren<Animator>(true);
        if (_walkingAnimatorController != null && animator != null &&
            HasHumanoidAnimator(visual))
        {
            if (_sharedSkinnedPilgrimMesh != null)
            {
                ApplySkinnedPilgrimMesh(visual, isManager);
            }
            else
            {
                ApplyIhramAppearance(visualRenderers, isManager);
            }

            animator.runtimeAnimatorController = _walkingAnimatorController;
            animator.applyRootMotion = false;
            animator.Update(UnityEngine.Random.Range(0.03f, 0.85f));
            bool shouldWalk = !isManager && characterRoot != conversationPilgrim && _pilgrimsWalking;
            float variedWalkSpeed = isManager
                ? managerWalkAnimationSpeed
                : pilgrimWalkAnimationSpeed * UnityEngine.Random.Range(0.88f, 1.14f);
            SetAnimatorBoolIfPresent(
                animator,
                walkAnimatorParameter,
                shouldWalk,
                variedWalkSpeed);
            if (characterRoot == conversationPilgrim)
            {
                _conversationAnimator = animator;
            }
            else if (!isManager)
            {
                _pilgrimAnimators.Add(animator);
            }

            Transform rightArm = FindBoneBySuffix(visual.transform, "RightArm");
            if (rightArm != null)
            {
                if (isManager)
                {
                    _managerRightArm = rightArm;
                }
                else
                {
                    _pilgrimRightArms.Add(rightArm);
                }
            }

            return animator;
        }

        if (animator != null && animator.avatar != null && animator.avatar.isHuman)
        {
            Debug.LogWarning(
                $"HajjTawafDemo : contrôleur Walk introuvable pour « {visualPrefab.name} » ; le modèle est conservé.",
                visualPrefab);
        }
        else
        {
            ApplyTexturedPilgrimMaterial(visualRenderers, isManager);
        }

        _importedWalkVisuals.Add(new ImportedWalkVisual
        {
            visual = visual.transform,
            initialLocalPosition = visual.transform.localPosition,
            initialLocalRotation = visual.transform.localRotation,
            isManager = isManager,
            isConversationSpeaker = characterRoot == conversationPilgrim,
            phase = UnityEngine.Random.value * Mathf.PI * 2f
        });

        return null;
    }

    private static Bounds GetCombinedBounds(Renderer[] renderers)
    {
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }

    public void SetManagerPraying(bool praying)
    {
        _managerPraying = praying;
        SetManagerVisualVisible(praying);

        if (_managerAnimator != null && HasAnimatorParameter(_managerAnimator, prayAnimatorParameter, AnimatorControllerParameterType.Bool))
        {
            if (praying)
            {
                _managerAnimator.SetBool(walkAnimatorParameter, false);
                _managerAnimator.SetBool(prayAnimatorParameter, true);
                _managerAnimator.speed = 0.85f;
            }
            else
            {
                _managerAnimator.SetBool(prayAnimatorParameter, false);
            }
        }
    }

    private void SetManagerWalkingAnimation(bool walking)
    {
        if (_managerAnimator == null)
        {
            return;
        }

        if (walking && HasAnimatorParameter(_managerAnimator, prayAnimatorParameter, AnimatorControllerParameterType.Bool))
        {
            _managerAnimator.SetBool(prayAnimatorParameter, false);
        }

        if (walking == _lastManagerWalkingState)
        {
            return;
        }

        SetAnimatorBoolIfPresent(
            _managerAnimator,
            walkAnimatorParameter,
            walking,
            managerWalkAnimationSpeed);
        _lastManagerWalkingState = walking;
    }

    private void SetPilgrimWalkingAnimation(bool walking)
    {
        foreach (Animator animator in _pilgrimAnimators)
        {
            if (animator == null)
            {
                continue;
            }

            if (HasAnimatorParameter(animator, prayAnimatorParameter, AnimatorControllerParameterType.Bool) &&
                animator.GetBool(prayAnimatorParameter))
            {
                continue;
            }

            SetAnimatorBoolIfPresent(
                animator,
                walkAnimatorParameter,
                walking,
                pilgrimWalkAnimationSpeed);
        }
    }

    private void TriggerPilgrimAnimation(string triggerName)
    {
        foreach (Animator animator in _pilgrimAnimators)
        {
            if (HasAnimatorParameter(animator, triggerName, AnimatorControllerParameterType.Trigger))
            {
                animator.SetTrigger(triggerName);
            }
        }
    }

    private static void SetAnimatorBoolIfPresent(
        Animator animator,
        string parameterName,
        bool value,
        float animationSpeed)
    {
        if (animator == null)
        {
            return;
        }

        if (HasAnimatorParameter(animator, parameterName, AnimatorControllerParameterType.Bool))
        {
            animator.SetBool(parameterName, value);
        }

        animator.speed = value ? animationSpeed : 0f;
    }

    private static bool HasHumanoidAnimator(GameObject prefab)
    {
        if (prefab == null)
        {
            return false;
        }

        Animator animator = prefab.GetComponentInChildren<Animator>(true);
        return animator != null && animator.avatar != null && animator.avatar.isHuman &&
               prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
    }

    private static bool HasAnimatorParameter(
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

        return false;
    }

    private static void EnsurePilgrimCollider(Transform pilgrim)
    {
        CapsuleCollider bodyCollider = pilgrim.GetComponent<CapsuleCollider>();
        if (bodyCollider == null)
        {
            bodyCollider = pilgrim.gameObject.AddComponent<CapsuleCollider>();
        }

        bodyCollider.direction = 1;
        bodyCollider.center = new Vector3(0f, 0.85f, 0f);
        bodyCollider.radius = 0.26f;
        bodyCollider.height = 1.7f;
        bodyCollider.isTrigger = false;

        Rigidbody body = pilgrim.GetComponent<Rigidbody>();
        if (body == null)
        {
            body = pilgrim.gameObject.AddComponent<Rigidbody>();
        }

        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
    }

    private void AddBodyParts(Transform character, Material material, float size, bool isManager)
    {
        Transform torso = CreatePrimitivePart(
            character,
            PrimitiveType.Capsule,
            "Ihram tunic",
            new Vector3(0f, size * 0.96f, 0f),
            new Vector3(0.31f, 0.49f, 0.22f) * size,
            material);
        torso.localRotation = Quaternion.Euler(0f, 0f, 0f);

        CreatePrimitivePart(
            character,
            PrimitiveType.Sphere,
            "Face",
            new Vector3(0f, size * 1.62f, 0.015f),
            new Vector3(0.3f, 0.36f, 0.29f) * size,
            _skinMaterial);

        CreatePrimitivePart(
            character,
            PrimitiveType.Capsule,
            "Neck",
            new Vector3(0f, size * 1.48f, 0f),
            new Vector3(0.13f, 0.16f, 0.13f) * size,
            _skinMaterial);

        Transform leftSleeve = CreatePrimitivePart(
            character,
            PrimitiveType.Capsule,
            "Left ihram sleeve",
            new Vector3(-size * 0.4f, size * 1.12f, 0f),
            new Vector3(0.15f, 0.34f, 0.15f) * size,
            material);
        leftSleeve.localRotation = Quaternion.Euler(0f, 0f, 10f);

        Transform rightSleeve = CreatePrimitivePart(
            character,
            PrimitiveType.Capsule,
            "Right ihram sleeve",
            new Vector3(size * 0.4f, size * 1.12f, 0f),
            new Vector3(0.15f, 0.34f, 0.15f) * size,
            material);
        rightSleeve.localRotation = Quaternion.Euler(0f, 0f, -10f);

        CreatePrimitivePart(
            character,
            PrimitiveType.Sphere,
            "Left hand",
            new Vector3(-size * 0.42f, size * 0.75f, 0.025f),
            new Vector3(0.12f, 0.13f, 0.11f) * size,
            _skinMaterial);

        CreatePrimitivePart(
            character,
            PrimitiveType.Sphere,
            "Right hand",
            new Vector3(size * 0.42f, size * 0.75f, 0.025f),
            new Vector3(0.12f, 0.13f, 0.11f) * size,
            _skinMaterial);

        Transform leftLeg = CreatePrimitivePart(
            character,
            PrimitiveType.Capsule,
            "Left leg",
            new Vector3(-size * 0.17f, size * 0.3f, 0f),
            new Vector3(0.13f, 0.3f, 0.13f) * size,
            material);

        Transform rightLeg = CreatePrimitivePart(
            character,
            PrimitiveType.Capsule,
            "Right leg",
            new Vector3(size * 0.17f, size * 0.3f, 0f),
            new Vector3(0.13f, 0.3f, 0.13f) * size,
            material);

        CreatePrimitivePart(
            character,
            PrimitiveType.Cylinder,
            "Ihram waist fold",
            new Vector3(0f, size * 0.74f, 0f),
            new Vector3(0.34f, 0.09f, 0.24f) * size,
            material);

        if (isManager)
        {
            CreatePrimitivePart(
                character,
                PrimitiveType.Cylinder,
                "Guide gold belt",
                new Vector3(0f, size * 0.72f, -0.01f),
                new Vector3(0.35f, 0.055f, 0.25f) * size,
                _managerAccentMaterial);
        }

        _characterRigs.Add(new CharacterRig
        {
            leftArm = leftSleeve,
            rightArm = rightSleeve,
            leftLeg = leftLeg,
            rightLeg = rightLeg,
            isManager = isManager,
            isConversationSpeaker = character == conversationPilgrim,
            phase = UnityEngine.Random.value * Mathf.PI * 2f
        });
    }

    private Transform CreatePrimitivePart(
        Transform parent,
        PrimitiveType shape,
        string objectName,
        Vector3 localPosition,
        Vector3 localScale,
        Material material)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        part.name = objectName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;

        Collider partCollider = part.GetComponent<Collider>();
        if (partCollider != null)
        {
            Destroy(partCollider);
        }

        if (material != null)
        {
            SetRenderMaterial(part.transform, material);
        }

        return part.transform;
    }

    private void CreateArabicSpeechBoard()
    {
        GameObject canvasObject = new GameObject("Hajj Arabic subtitle canvas");
        _speechCanvasObject = canvasObject;
        canvasObject.SetActive(!_useVrMode);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        canvasObject.AddComponent<GraphicRaycaster>();

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject panel = new GameObject("Arabic subtitle panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvas.transform, false);
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0f);
        panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = new Vector2(0f, 46f);
        panelRect.sizeDelta = new Vector2(1120f, 108f);

        Image panelImage = panel.GetComponent<Image>();
        panelImage.color = new Color(0.035f, 0.045f, 0.05f, 0.88f);
        panelImage.raycastTarget = false;

        GameObject accent = new GameObject("Subtitle gold accent", typeof(RectTransform), typeof(Image));
        accent.transform.SetParent(panel.transform, false);
        RectTransform accentRect = accent.GetComponent<RectTransform>();
        accentRect.anchorMin = new Vector2(0f, 0f);
        accentRect.anchorMax = new Vector2(1f, 0f);
        accentRect.pivot = new Vector2(0.5f, 0f);
        accentRect.sizeDelta = new Vector2(0f, 3f);
        accent.GetComponent<Image>().color = new Color(0.82f, 0.56f, 0.2f, 1f);

        GameObject textObject = new GameObject("Arabic Speech Text", typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(panel.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(28f, 10f);
        textRect.offsetMax = new Vector2(-28f, -10f);

        _speechText = textObject.GetComponent<Text>();
        _speechText.font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI" }, 48);
        _speechText.fontSize = 42;
        _speechText.resizeTextForBestFit = true;
        _speechText.resizeTextMinSize = 28;
        _speechText.resizeTextMaxSize = 42;
        _speechText.alignment = TextAnchor.MiddleCenter;
        _speechText.color = new Color(1f, 0.97f, 0.88f, 1f);
        _speechText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _speechText.verticalOverflow = VerticalWrapMode.Overflow;
        _speechText.supportRichText = false;
        _speechText.raycastTarget = false;

        GameObject lapCounterObject = new GameObject("Tawaf lap counter", typeof(RectTransform), typeof(Text));
        lapCounterObject.transform.SetParent(canvas.transform, false);
        RectTransform lapCounterRect = lapCounterObject.GetComponent<RectTransform>();
        lapCounterRect.anchorMin = new Vector2(0.5f, 1f);
        lapCounterRect.anchorMax = new Vector2(0.5f, 1f);
        lapCounterRect.pivot = new Vector2(0.5f, 1f);
        lapCounterRect.anchoredPosition = new Vector2(0f, -35f);
        lapCounterRect.sizeDelta = new Vector2(540f, 72f);

        _lapCounterText = lapCounterObject.GetComponent<Text>();
        _lapCounterText.font = _speechText.font;
        _lapCounterText.fontSize = 34;
        _lapCounterText.alignment = TextAnchor.MiddleCenter;
        _lapCounterText.color = new Color(1f, 0.91f, 0.66f, 1f);
        _lapCounterText.supportRichText = false;
        _lapCounterText.raycastTarget = false;

        CreateDesktopActionPanel(canvas.transform, _speechText.font);
    }

    private void CreateDesktopActionPanel(Transform canvasTransform, Font font)
    {
        GameObject panel = new GameObject("Desktop Action Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasTransform, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(-24f, 0f);
        rect.sizeDelta = new Vector2(230f, 356f);
        panel.GetComponent<Image>().color = new Color(0.035f, 0.045f, 0.055f, 0.85f);

        CreateDesktopButton(panel.transform, "Btn_Next", "Suivant / التالي", font, new Vector2(0f, 136f), new Color(0.22f, 0.28f, 0.36f, 1f), () =>
        {
            FindAnyObjectByType<HajjGuideManager>()?.AdvanceTutorialFromUI();
        });
        CreateDesktopButton(panel.transform, "Btn_Tawaf", "Faire Tawaf", font, new Vector2(0f, 68f), new Color(0.14f, 0.45f, 0.34f, 1f), () =>
        {
            FindAnyObjectByType<Hajj.UI.WorldDialogueView>()?.TriggerTawafAction();
        });
        CreateDesktopButton(panel.transform, "Btn_Wudu", "Faire Wudu", font, new Vector2(0f, 0f), new Color(0.12f, 0.46f, 0.66f, 1f), () =>
        {
            FindAnyObjectByType<Hajj.UI.WorldDialogueView>()?.TriggerWuduAction();
        });
        CreateDesktopButton(panel.transform, "Btn_Pray", "Prier 2 Raka'at", font, new Vector2(0f, -68f), new Color(0.62f, 0.45f, 0.14f, 1f), () =>
        {
            FindAnyObjectByType<Hajj.UI.WorldDialogueView>()?.TriggerPrayAction();
        });
        CreateDesktopButton(panel.transform, "Btn_VRMode", "Mode VR (M)", font, new Vector2(0f, -136f), new Color(0.42f, 0.24f, 0.56f, 1f), () =>
        {
            FindAnyObjectByType<HajjGuideManager>()?.SetMode(true);
        });
    }

    private static void CreateDesktopButton(
        Transform parent,
        string name,
        string label,
        Font font,
        Vector2 pos,
        Color color,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(parent, false);
        RectTransform rect = btnGo.GetComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(204f, 52f);
        btnGo.GetComponent<Image>().color = color;

        Button btn = btnGo.GetComponent<Button>();
        btn.onClick.AddListener(onClick);

        GameObject txtGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
        txtGo.transform.SetParent(btnGo.transform, false);
        RectTransform txtRect = txtGo.GetComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = Vector2.zero;
        txtRect.offsetMax = Vector2.zero;

        Text txt = txtGo.GetComponent<Text>();
        txt.font = font;
        txt.fontSize = 22;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = Color.white;
        txt.text = label;
    }

    private void PrepareSkinnedPilgrimRig(ref GameObject managerPrefab, ref GameObject pilgrimPrefab)
    {
        GameObject walkingRig = Resources.Load<GameObject>("PilgrimModels/Walking");
        GameObject pilgrimObj = Resources.Load<GameObject>("PilgrimModels/Pilgrim");
        if (walkingRig == null || pilgrimObj == null || _walkingAnimatorController == null)
        {
            return;
        }

        MeshFilter objMeshFilter = pilgrimObj.GetComponentInChildren<MeshFilter>(true);
        SkinnedMeshRenderer templateSkinned = FindPrimarySkinnedRenderer(walkingRig);
        if (objMeshFilter == null || objMeshFilter.sharedMesh == null || templateSkinned == null)
        {
            return;
        }

        _sharedSkinnedPilgrimMesh = PilgrimSkinnedMeshBuilder.BuildSkinnedPilgrimMesh(
            objMeshFilter.sharedMesh,
            templateSkinned);
        if (_sharedSkinnedPilgrimMesh != null)
        {
            managerPrefab = walkingRig;
            pilgrimPrefab = walkingRig;
        }
    }

    private void ApplySkinnedPilgrimMesh(GameObject visual, bool isManager)
    {
        SkinnedMeshRenderer[] skinnedRenderers = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        SkinnedMeshRenderer primary = null;
        for (int i = 0; i < skinnedRenderers.Length; i++)
        {
            SkinnedMeshRenderer smr = skinnedRenderers[i];
            if (smr == null)
            {
                continue;
            }

            if (primary == null && smr.name.Contains("Surface", StringComparison.OrdinalIgnoreCase))
            {
                primary = smr;
            }
            else if (smr.name.Contains("Joint", StringComparison.OrdinalIgnoreCase))
            {
                smr.enabled = false;
            }
        }

        if (primary == null && skinnedRenderers.Length > 0)
        {
            primary = skinnedRenderers[0];
        }

        if (primary != null)
        {
            primary.sharedMesh = _sharedSkinnedPilgrimMesh;
            Material mat = _texturedPilgrimMaterial;
            if (isManager)
            {
                mat = _texturedManagerMaterial;
            }
            else if (_texturedPilgrimVariants != null && _texturedPilgrimVariants.Length > 0)
            {
                mat = _texturedPilgrimVariants[UnityEngine.Random.Range(0, _texturedPilgrimVariants.Length)];
            }

            primary.sharedMaterial = mat;
            primary.updateWhenOffscreen = true;
        }
    }

    private static SkinnedMeshRenderer FindPrimarySkinnedRenderer(GameObject rigRoot)
    {
        SkinnedMeshRenderer[] renderers = rigRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].name.Contains("Surface", StringComparison.OrdinalIgnoreCase))
            {
                return renderers[i];
            }
        }

        return renderers.Length > 0 ? renderers[0] : null;
    }

    private static Transform FindBoneBySuffix(Transform root, string suffix)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }
        }

        return null;
    }

    private void ApplyTexturedPilgrimMaterial(Renderer[] renderers, bool isManager)
    {
        Material targetMat = isManager ? _texturedManagerMaterial : _texturedPilgrimMaterial;
        if (targetMat == null || renderers == null)
        {
            return;
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].sharedMaterial = targetMat;
            }
        }
    }

    private void ApplyIhramAppearance(Renderer[] renderers, bool isManager)
    {
        if (renderers == null || renderers.Length == 0)
        {
            return;
        }

        Material robeMat = isManager
            ? _managerAccentMaterial
            : (_crowdMaterials != null && _crowdMaterials.Length > 0
                ? _crowdMaterials[UnityEngine.Random.Range(0, _crowdMaterials.Length)]
                : pilgrimMaterial);
        Material skinMat = _skinMaterial;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
            {
                continue;
            }

            if (r.name.Contains("Joint", StringComparison.OrdinalIgnoreCase))
            {
                if (skinMat != null)
                {
                    r.sharedMaterial = skinMat;
                }
            }
            else if (robeMat != null)
            {
                r.sharedMaterial = robeMat;
            }
        }
    }

    private void UpdateLapCounter()
    {
        if (_lapCounterText != null)
        {
            _lapCounterText.text = HajjArabicText.ShapeForDisplay(
                $"الأشواط المكتملة {_completedLaps} / {tawafLaps}");
        }

        LapChanged?.Invoke(_completedLaps, tawafLaps);
    }

    private void ShowArabicLine(string text)
    {
        _pendingDialogueText = text;
        if (_speechText != null)
        {
            _speechText.text = HajjArabicText.ShapeForDisplay(text);
        }

        DialogueLineShown?.Invoke(text);
    }

    private void LoadSceneMaterials()
    {
        Texture2D pilgrimTexture = Resources.Load<Texture2D>("PilgrimModels/model");
        _texturedPilgrimMaterial = CreateMaterial("Hajj Textured Pilgrim", Color.white);
        _texturedManagerMaterial = CreateMaterial("Hajj Textured Manager", new Color(1f, 0.94f, 0.78f));
        ApplyTexture(_texturedPilgrimMaterial, pilgrimTexture);
        ApplyTexture(_texturedManagerMaterial, pilgrimTexture);

        // Variantes subtiles d'Ihram pour une foule plus naturelle et moins uniforme
        Color[] ihramTints =
        {
            new Color(1.00f, 0.99f, 0.97f),
            new Color(0.95f, 0.94f, 0.90f),
            new Color(0.91f, 0.90f, 0.86f),
            new Color(0.97f, 0.95f, 0.90f),
            new Color(0.88f, 0.87f, 0.83f)
        };
        _texturedPilgrimVariants = new Material[ihramTints.Length];
        for (int i = 0; i < ihramTints.Length; i++)
        {
            _texturedPilgrimVariants[i] = CreateMaterial($"Hajj Textured Pilgrim Var {i + 1}", ihramTints[i]);
            ApplyTexture(_texturedPilgrimVariants[i], pilgrimTexture);
            EnableInstancing(_texturedPilgrimVariants[i]);
        }

        // Tapis de priere (vert emeraude et bordeaux)
        _prayerRugMaterials = new[]
        {
            CreateMaterial("Hajj Prayer Rug Emerald", new Color(0.08f, 0.34f, 0.22f)),
            CreateMaterial("Hajj Prayer Rug Burgundy", new Color(0.42f, 0.11f, 0.13f))
        };
        for (int i = 0; i < _prayerRugMaterials.Length; i++)
        {
            EnableInstancing(_prayerRugMaterials[i]);
        }

        pilgrimMaterial = CreateMaterial("Hajj Pilgrim Ihram", new Color(0.97f, 0.96f, 0.92f));
        managerMaterial = CreateMaterial("Hajj Guide Ihram", new Color(0.94f, 0.93f, 0.88f));
        darkMaterial = Resources.Load<Material>("HajjKaaba");
        _skinMaterial = CreateMaterial("Hajj Character Skin", new Color(0.56f, 0.36f, 0.25f));
        _managerAccentMaterial = CreateMaterial("Hajj Guide Gold Sash", new Color(0.76f, 0.52f, 0.19f));
        _crowdMaterials = new[]
        {
            CreateMaterial("Pilgrim Ihram White", new Color(0.97f, 0.96f, 0.92f)),
            CreateMaterial("Pilgrim Ihram Ivory", new Color(0.92f, 0.91f, 0.87f)),
            CreateMaterial("Pilgrim Ihram Warm White", new Color(0.82f, 0.82f, 0.77f))
        };

        EnableInstancing(_texturedPilgrimMaterial);
        EnableInstancing(_texturedManagerMaterial);

        EnableInstancing(pilgrimMaterial);
        EnableInstancing(managerMaterial);
        EnableInstancing(_skinMaterial);
        EnableInstancing(_managerAccentMaterial);
        foreach (Material crowdMaterial in _crowdMaterials)
        {
            EnableInstancing(crowdMaterial);
        }

        if (pilgrimMaterial == null || managerMaterial == null || darkMaterial == null)
        {
            Debug.LogError(
                "HajjTawafDemo : matériaux de tenue ou de Kaaba indisponibles.",
                this);
        }
    }

    private void ApplyFloorMaterial()
    {
        if (GameObject.Find("Courtyard_Generated") != null)
        {
            return;
        }

        Material floorMaterial = Resources.Load<Material>("HajjFloor");
        GameObject floor = GameObject.Find("Place du Haram (sol de demonstration)");

        if (floorMaterial == null || floor == null)
        {
            Debug.LogError(
                "HajjTawafDemo : matériau du sol ou objet « Place du Haram » introuvable.",
                this);
            return;
        }

        Renderer floorRenderer = floor.GetComponent<Renderer>();
        if (floorRenderer == null)
        {
            Debug.LogError("HajjTawafDemo : le sol doit avoir un Renderer.", floor);
            return;
        }

        floorRenderer.sharedMaterial = floorMaterial;
    }

    private void FrameDemoCamera()
    {
        if (_useVrMode || !frameDemoCamera || desktopCamera == null)
        {
            return;
        }

        if (desktopFirstPersonView && manager != null && !_managerPraying)
        {
            desktopCamera.transform.SetPositionAndRotation(
                manager.position + Vector3.up * desktopEyeHeight,
                manager.rotation);
        }
        else if (_managerPraying && manager != null)
        {
            Vector3 desiredPosition = manager.TransformPoint(prayerCameraOffset);
            Vector3 lookTarget = manager.position + Vector3.up * 0.9f;
            desktopCamera.transform.SetPositionAndRotation(
                desiredPosition,
                Quaternion.LookRotation(lookTarget - desiredPosition, Vector3.up));
        }
        else
        {
            desktopCamera.transform.SetPositionAndRotation(
                new Vector3(0f, 8f, -36f),
                Quaternion.LookRotation(new Vector3(0f, 4f, 12f) - new Vector3(0f, 8f, -36f), Vector3.up));
        }
        desktopCamera.fieldOfView = 62f;
    }

    private void SetManagerVisualVisible(bool visible)
    {
        if (manager == null)
        {
            return;
        }

        foreach (Renderer renderer in manager.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer != null &&
                renderer.transform != manager &&
                !renderer.name.Contains("Silhouette du Manager", StringComparison.OrdinalIgnoreCase))
            {
                renderer.enabled = visible;
            }
        }
    }

    private static void SetRenderMaterial(Transform root, Material material)
    {
        if (material == null)
        {
            return;
        }

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer characterRenderer in renderers)
        {
            characterRenderer.sharedMaterial = material;
        }
    }

    private static Material CreateMaterial(string materialName, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        if (shader == null)
        {
            Debug.LogError($"HajjTawafDemo : aucun shader disponible pour le matériau « {materialName} ».");
            return null;
        }

        Material material = new Material(shader)
        {
            name = materialName,
            color = color
        };

        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        return material;
    }

    private static void DestroyRuntimeMaterial(Material material)
    {
        if (material == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(material);
        }
        else
        {
            DestroyImmediate(material);
        }
    }

    private static void ApplyTexture(Material material, Texture2D texture)
    {
        if (material == null || texture == null)
        {
            return;
        }

        string prop = material.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
        if (material.HasProperty(prop))
        {
            material.SetTexture(prop, texture);
        }
    }

    private static void EnableInstancing(Material material)
    {
        if (material != null)
        {
            material.enableInstancing = true;
        }
    }
}
