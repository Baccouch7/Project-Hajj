using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class HajjSceneInteraction : MonoBehaviour
{
    [SerializeField, Min(5f)] private float raycastDistance = 150f;
    [SerializeField, Min(0.05f)] private float markerDiameter = 0.32f;
    [SerializeField] private Camera desktopCamera;

    private readonly List<GameObject> _markers = new List<GameObject>();
    private InputAction _placeAction;
    private InputAction _removeAction;
    private InputAction _moveModeAction;
    private InputAction _clearAction;
    private InputAction _rotateLeftAction;
    private InputAction _rotateRightAction;
    private InputAction _scaleDownAction;
    private InputAction _scaleUpAction;
    private BoxCollider _floorCollider;
    private Camera _camera;
    private GameObject _markerPrototype;
    private Material _markerMaterial;
    private Material _selectedMarkerMaterial;
    private Text _instructions;
    private GameObject _hudCanvasObject;
    private bool _moveMode;
    private bool _useVrMode;

    private void Awake()
    {
        _placeAction = new InputAction("Placer ou déplacer un repère", InputActionType.Button, "<Mouse>/leftButton");
        _placeAction.performed += OnPlacePerformed;

        _removeAction = new InputAction("Supprimer un repère", InputActionType.Button, "<Mouse>/rightButton");
        _removeAction.performed += OnRemovePerformed;

        _moveModeAction = new InputAction("Mode déplacement du repère", InputActionType.Button, "<Keyboard>/n");
        _moveModeAction.performed += OnMoveModePerformed;

        _clearAction = new InputAction("Supprimer tous les repères", InputActionType.Button, "<Keyboard>/delete");
        _clearAction.performed += OnClearPerformed;

        _rotateLeftAction = new InputAction("Tourner le dernier repère vers la gauche", InputActionType.Button, "<Keyboard>/q");
        _rotateLeftAction.performed += OnRotateLeftPerformed;
        _rotateRightAction = new InputAction("Tourner le dernier repère vers la droite", InputActionType.Button, "<Keyboard>/e");
        _rotateRightAction.performed += OnRotateRightPerformed;
        _scaleDownAction = new InputAction("Réduire le dernier repère", InputActionType.Button, "<Keyboard>/comma");
        _scaleDownAction.performed += OnScaleDownPerformed;
        _scaleUpAction = new InputAction("Agrandir le dernier repère", InputActionType.Button, "<Keyboard>/period");
        _scaleUpAction.performed += OnScaleUpPerformed;
    }

    private void OnEnable()
    {
        SetMode(_useVrMode);
    }

    public void Configure(BoxCollider floorCollider)
    {
        if (floorCollider == null)
        {
            Debug.LogError("HajjSceneInteraction : le collider du sol est requis pour placer des repères.", this);
            enabled = false;
            return;
        }

        _floorCollider = floorCollider;
    }

    public void ConfigureCamera(Camera cameraTransform)
    {
        desktopCamera = cameraTransform;
        _camera = desktopCamera;
    }

    public void SetMode(bool useVrMode)
    {
        _useVrMode = useVrMode;
        if (_hudCanvasObject != null)
        {
            _hudCanvasObject.SetActive(!_useVrMode);
        }

        if (_useVrMode)
        {
            _placeAction?.Disable();
            _removeAction?.Disable();
            _moveModeAction?.Disable();
            _clearAction?.Disable();
            _rotateLeftAction?.Disable();
            _rotateRightAction?.Disable();
            _scaleDownAction?.Disable();
            _scaleUpAction?.Disable();
        }
        else
        {
            _placeAction?.Enable();
            _removeAction?.Enable();
            _moveModeAction?.Enable();
            _clearAction?.Enable();
            _rotateLeftAction?.Enable();
            _rotateRightAction?.Enable();
            _scaleDownAction?.Enable();
            _scaleUpAction?.Enable();
        }
    }

    private void Start()
    {
        _camera = desktopCamera != null ? desktopCamera : Camera.main;
        if (_camera == null)
        {
            Debug.LogWarning("HajjSceneInteraction : aucune caméra bureau trouvée ; interaction souris en veille jusqu'à assignation.", this);
            enabled = false;
            return;
        }

        CreateMarkerPrototype();
        CreateInstructions();
    }

    private void OnPlacePerformed(InputAction.CallbackContext context)
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        if (!TryGetFloorHit(out RaycastHit hit))
        {
            return;
        }

        Vector3 position = hit.point + Vector3.up * (markerDiameter * 0.5f);
        if (_moveMode && _markers.Count > 0)
        {
            Transform markerTransform = _markers[_markers.Count - 1].transform;
            position.y = _floorCollider.bounds.max.y + markerTransform.localScale.y * 0.5f;
            markerTransform.position = position;
            return;
        }

        Vector3 markerScale = new Vector3(markerDiameter, markerDiameter * 0.22f, markerDiameter * 0.62f);
        position.y = _floorCollider.bounds.max.y + markerScale.y * 0.5f;
        GameObject marker = Instantiate(_markerPrototype, position, Quaternion.identity);
        marker.hideFlags = HideFlags.None;
        marker.name = $"Repère de Tawaf {_markers.Count + 1:00}";
        marker.transform.localScale = markerScale;
        marker.SetActive(true);
        _markers.Add(marker);
        RefreshMarkerMaterials();
        RefreshInstructions();
    }

    private void OnRotateLeftPerformed(InputAction.CallbackContext context)
    {
        RotateLastMarker(-90f);
    }

    private void OnRotateRightPerformed(InputAction.CallbackContext context)
    {
        RotateLastMarker(90f);
    }

    private void RotateLastMarker(float degrees)
    {
        if (_markers.Count > 0)
        {
            _markers[_markers.Count - 1].transform.Rotate(Vector3.up, degrees, Space.World);
        }
    }

    private void OnScaleDownPerformed(InputAction.CallbackContext context)
    {
        ScaleLastMarker(0.9f);
    }

    private void OnScaleUpPerformed(InputAction.CallbackContext context)
    {
        ScaleLastMarker(1.1f);
    }

    private void ScaleLastMarker(float factor)
    {
        if (_markers.Count == 0)
        {
            return;
        }

        Transform marker = _markers[_markers.Count - 1].transform;
        marker.localScale = Vector3.Max(
            Vector3.one * markerDiameter * 0.4f,
            Vector3.Min(Vector3.one * markerDiameter * 3f, marker.localScale * factor));
        Vector3 position = marker.position;
        position.y = _floorCollider.bounds.max.y + marker.localScale.y * 0.5f;
        marker.position = position;
    }

    private void OnRemovePerformed(InputAction.CallbackContext context)
    {
        if (_markers.Count == 0)
        {
            return;
        }

        int lastIndex = _markers.Count - 1;
        GameObject marker = _markers[lastIndex];
        _markers.RemoveAt(lastIndex);
        Destroy(marker);
        RefreshMarkerMaterials();
        RefreshInstructions();
    }

    private void OnMoveModePerformed(InputAction.CallbackContext context)
    {
        _moveMode = !_moveMode;
        RefreshMarkerMaterials();
        RefreshInstructions();
    }

    private void OnClearPerformed(InputAction.CallbackContext context)
    {
        foreach (GameObject marker in _markers)
        {
            if (marker != null)
            {
                Destroy(marker);
            }
        }

        _markers.Clear();
        RefreshMarkerMaterials();
        RefreshInstructions();
    }

    private void RefreshMarkerMaterials()
    {
        for (int i = 0; i < _markers.Count; i++)
        {
            GameObject marker = _markers[i];
            if (marker == null)
            {
                continue;
            }

            Renderer markerRenderer = marker.GetComponent<Renderer>();
            if (markerRenderer != null)
            {
                markerRenderer.sharedMaterial =
                    _moveMode && i == _markers.Count - 1 ? _selectedMarkerMaterial : _markerMaterial;
            }
        }
    }

    private bool TryGetFloorHit(out RaycastHit hit)
    {
        hit = default;
        if (_floorCollider == null || _camera == null || Mouse.current == null)
        {
            return false;
        }

        Vector2 pointerPosition = Mouse.current.position.ReadValue();
        Ray ray = _camera.ScreenPointToRay(pointerPosition);
        return _floorCollider.Raycast(ray, out hit, raycastDistance);
    }

    private void CreateMarkerPrototype()
    {
        _markerMaterial = CreateMarkerMaterial("Tawaf Waypoint", new Color(0.18f, 0.76f, 0.55f));
        _selectedMarkerMaterial = CreateMarkerMaterial("Selected Tawaf Waypoint", new Color(0.98f, 0.68f, 0.18f));
        if (_markerMaterial == null || _selectedMarkerMaterial == null)
        {
            Debug.LogError("HajjSceneInteraction : impossible de créer les matériaux des repères.", this);
            enabled = false;
            return;
        }

        _markerPrototype = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _markerPrototype.name = "Prototype de repère";
        _markerPrototype.transform.localScale = Vector3.one * markerDiameter;
        _markerPrototype.GetComponent<Renderer>().sharedMaterial = _markerMaterial;
        Collider markerCollider = _markerPrototype.GetComponent<Collider>();
        markerCollider.isTrigger = true;
        _markerPrototype.SetActive(false);
    }

    private static Material CreateMarkerMaterial(string materialName, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        if (shader == null)
        {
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

    private void CreateInstructions()
    {
        GameObject canvasObject = new GameObject("Hajj Interaction HUD");
        _hudCanvasObject = canvasObject;
        canvasObject.SetActive(!_useVrMode);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject panel = new GameObject("Hajj Interaction Instructions", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvas.transform, false);
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0f, 1f);
        panelRect.anchorMax = new Vector2(0f, 1f);
        panelRect.pivot = new Vector2(0f, 1f);
        panelRect.anchoredPosition = new Vector2(24f, -24f);
        panelRect.sizeDelta = new Vector2(620f, 148f);

        Image panelImage = panel.GetComponent<Image>();
        panelImage.color = new Color(0.035f, 0.045f, 0.05f, 0.82f);
        panelImage.raycastTarget = false;

        GameObject textObject = new GameObject("Interaction Instructions", typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(panel.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(18f, 12f);
        textRect.offsetMax = new Vector2(-18f, -12f);

        _instructions = textObject.GetComponent<Text>();
        _instructions.font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI" }, 24);
        _instructions.fontSize = 23;
        _instructions.resizeTextForBestFit = true;
        _instructions.resizeTextMinSize = 18;
        _instructions.resizeTextMaxSize = 23;
        _instructions.alignment = TextAnchor.MiddleLeft;
        _instructions.color = Color.white;
        _instructions.horizontalOverflow = HorizontalWrapMode.Wrap;
        _instructions.verticalOverflow = VerticalWrapMode.Overflow;
        _instructions.supportRichText = false;
        _instructions.raycastTarget = false;
        RefreshInstructions();
    }

    private void RefreshInstructions()
    {
        if (_instructions == null)
        {
            return;
        }

        string markerAction = _moveMode
            ? "Clic gauche : déplacer le dernier repère"
            : "Clic gauche : ajouter un repère";
        _instructions.text =
            $"WASD : déplacer le Manager | Flèches : tourner | Espace : dialogue\n" +
            $"{markerAction} | N : basculer le mode déplacement | M : bureau/VR\n" +
            $"Q/E : tourner | ,/. : réduire/agrandir | Clic droit : supprimer | Suppr : tout effacer\n" +
            $"Repères : {_markers.Count}";
        _instructions.color = _moveMode ? new Color(1f, 0.82f, 0.42f) : Color.white;
    }

    private void OnDisable()
    {
        _placeAction?.Disable();
        _removeAction?.Disable();
        _moveModeAction?.Disable();
        _clearAction?.Disable();
        _rotateLeftAction?.Disable();
        _rotateRightAction?.Disable();
        _scaleDownAction?.Disable();
        _scaleUpAction?.Disable();
    }

    private void OnDestroy()
    {
        if (_placeAction != null)
        {
            _placeAction.performed -= OnPlacePerformed;
            _placeAction.Dispose();
            _removeAction.performed -= OnRemovePerformed;
            _removeAction.Dispose();
            _moveModeAction.performed -= OnMoveModePerformed;
            _moveModeAction.Dispose();
            _clearAction.performed -= OnClearPerformed;
            _clearAction.Dispose();
            _rotateLeftAction.performed -= OnRotateLeftPerformed;
            _rotateLeftAction.Dispose();
            _rotateRightAction.performed -= OnRotateRightPerformed;
            _rotateRightAction.Dispose();
            _scaleDownAction.performed -= OnScaleDownPerformed;
            _scaleDownAction.Dispose();
            _scaleUpAction.performed -= OnScaleUpPerformed;
            _scaleUpAction.Dispose();
        }

        foreach (GameObject marker in _markers)
        {
            if (marker != null)
            {
                Destroy(marker);
            }
        }

        if (_markerPrototype != null)
        {
            Destroy(_markerPrototype);
        }

        DestroyMaterial(_markerMaterial);
        DestroyMaterial(_selectedMarkerMaterial);
    }

    private static void DestroyMaterial(Material material)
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
}
