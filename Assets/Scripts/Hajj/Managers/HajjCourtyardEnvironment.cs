using System;
using System.Collections.Generic;
using HajjVR.XR;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Genere l'architecture detaillee de la cour du Masjid al-Haram :
/// - Utilise en priorite le modele importe Assets/Resources/masjid/source/kabah.fbx
///   avec ses textures URP dans Assets/Resources/masjid/textures/
/// - Conserve un repli procedural complet si le modele importe est absent.
/// </summary>
public sealed class HajjCourtyardEnvironment : MonoBehaviour
{
    [SerializeField] private Transform kaaba;
    [SerializeField] private bool useImportedMasjidModel = true;
    [SerializeField, Min(4f)] private float importedKaabaTargetWidth = 10.5f;
    [SerializeField, Min(18f)] private float courtyardHalfSize = 38f;
    [SerializeField, Min(24f)] private float courtyardDepth = 64f;
    [SerializeField] private bool createDistantSkyline = true;
    [SerializeField] private bool rebuildOnAwake = true;
    [SerializeField, HideInInspector] private float serializedKaabaClearance = 7.4f;
    [SerializeField, HideInInspector] private float serializedSuggestedMaxOrbit = 22f;
    [SerializeField, HideInInspector] private Vector3 serializedKaabaObstacleSize = new Vector3(10.8f, 3.0f, 8.8f);
    [SerializeField, HideInInspector] private Vector3 serializedKaabaColliderSize = new Vector3(7.6f, 7.6f, 7.6f);
    [SerializeField, HideInInspector] private Vector3 serializedCoveredGalleryPrayerCenter;
    [SerializeField, HideInInspector] private bool serializedUsingImportedMasjid;

    public Transform HajarAlAswadAnchor { get; private set; }
    public Transform MaqamIbrahimAnchor { get; private set; }
    public float KaabaClearanceRadius { get; private set; } = 7.4f;
    public float SuggestedMaxOrbitRadius { get; private set; } = 22f;
    public Vector3 KaabaObstacleSize { get; private set; } = new Vector3(10.8f, 3.0f, 8.8f);
    public Vector3 KaabaColliderSize { get; private set; } = new Vector3(7.6f, 7.6f, 7.6f);
    public Vector3 CoveredGalleryPrayerCenter { get; private set; }
    public bool UsingImportedMasjid { get; private set; }

    private readonly List<Material> _runtimeMaterials = new List<Material>();
    private readonly List<Texture2D> _runtimeTextures = new List<Texture2D>();

    private Material _marble;
    private Material _marbleAccent;
    private Material _stone;
    private Material _stoneShade;
    private Material _gold;
    private Material _silver;
    private Material _embroideredBand;
    private Material _doorMaterial;
    private Material _kaabaCloth;
    private Material _window;
    private Material _lantern;
    private Material _clockTowerDark;
    private Material _clockFaceGreen;
    private Material _minaretDome;

    private Texture2D _marbleTexture;
    private Texture2D _kiswahTexture;
    private Texture2D _floorAlbedo;
    private Texture2D _whiteMarbleAlbedo;
    private Texture2D _kaabaWallAlbedo;
    private Texture2D _kaabaWallNormal;
    private Texture2D _kaabaOrnamentAlbedo;
    private Texture2D _doorAlbedo;
    private Texture2D _brickAlbedo;

    private Transform _generated;

    private void Awake()
    {
        Transform existing = transform.Find("Courtyard_Generated");
        if (existing != null && !rebuildOnAwake)
        {
            _generated = existing;
            HajarAlAswadAnchor = existing.Find("Hajar al-Aswad Marker");
            MaqamIbrahimAnchor = existing.Find("Info_MaqamIbrahim") ?? existing.Find("Maqam Ibrahim Shrine");
            KaabaClearanceRadius = serializedKaabaClearance;
            SuggestedMaxOrbitRadius = serializedSuggestedMaxOrbit;
            KaabaObstacleSize = serializedKaabaObstacleSize;
            KaabaColliderSize = serializedKaabaColliderSize;
            CoveredGalleryPrayerCenter = serializedCoveredGalleryPrayerCenter;
            UsingImportedMasjid = serializedUsingImportedMasjid;
            return;
        }

        BuildCourtyard();
    }

    [ContextMenu("Construire Cour dans la Scene (Edit Mode)")]
    public void BuildCourtyardInEditor()
    {
        rebuildOnAwake = false;
        BuildCourtyard();
        serializedKaabaClearance = KaabaClearanceRadius;
        serializedSuggestedMaxOrbit = SuggestedMaxOrbitRadius;
        serializedKaabaObstacleSize = KaabaObstacleSize;
        serializedKaabaColliderSize = KaabaColliderSize;
        serializedCoveredGalleryPrayerCenter = CoveredGalleryPrayerCenter;
        serializedUsingImportedMasjid = UsingImportedMasjid;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _runtimeMaterials.Count; i++)
        {
            DestroyUnityObject(_runtimeMaterials[i]);
        }

        _runtimeMaterials.Clear();

        for (int i = 0; i < _runtimeTextures.Count; i++)
        {
            DestroyUnityObject(_runtimeTextures[i]);
        }

        _runtimeTextures.Clear();
    }

    public void BuildCourtyard()
    {
        if (kaaba == null)
        {
            GameObject kaabaObject = GameObject.Find("Kaaba (bloc de demonstration)");
            if (kaabaObject == null)
            {
                Debug.LogError("HajjCourtyardEnvironment : Kaaba introuvable dans la scene.", this);
                enabled = false;
                return;
            }

            kaaba = kaabaObject.transform;
        }

        CreateMaterials();

        Transform existing = transform.Find("Courtyard_Generated");
        if (existing != null)
        {
            DestroyUnityObject(existing.gameObject);
        }

        _generated = new GameObject("Courtyard_Generated").transform;
        _generated.SetParent(transform, false);

        GameObject importedMasjid = useImportedMasjidModel
            ? Resources.Load<GameObject>("masjid/source/kabah")
            : null;

        if (importedMasjid != null)
        {
            UsingImportedMasjid = true;
            BuildImportedMasjidCourtyard(importedMasjid);
            ConfigureWarmLighting();
            return;
        }

        UsingImportedMasjid = false;
        BuildMarbleCourtyard();
        DressKaaba();
        BuildHijrIsmailAndMaqam();
        BuildMainEntrance();
        BuildArcades();
        BuildCourtyardDetails();
        BuildMinarets();
        BuildLanterns();

        if (createDistantSkyline)
        {
            BuildSkylineAndClockTower();
        }

        ConfigureWarmLighting();
    }

    private void BuildImportedMasjidCourtyard(GameObject masjidPrefab)
    {
        kaaba.position = new Vector3(0f, 3.8f, 12f);
        kaaba.localScale = Vector3.one;
        kaaba.rotation = Quaternion.identity;

        Renderer placeholderRenderer = kaaba.GetComponent<Renderer>();
        if (placeholderRenderer != null)
        {
            placeholderRenderer.sharedMaterial = _kaabaCloth;
            placeholderRenderer.enabled = false;
        }

        GameObject masjidInstance = Instantiate(masjidPrefab, _generated, false);
        masjidInstance.name = "Masjid_Haram_Imported";
        masjidInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        masjidInstance.transform.localScale = Vector3.one;

        StripEmbeddedCamerasLightsAndColliders(masjidInstance);
        ApplyMasjidTexturesAndMaterials(masjidInstance);
        AddArchitectureColliders(masjidInstance);

        Renderer[] renderers = masjidInstance.GetComponentsInChildren<Renderer>(true);
        Bounds rawKaabaBounds = MeasureKaabaSubmeshBounds(renderers);
        Bounds rawTotalBounds = MeasureCombinedRendererBounds(renderers);

        float rawKaabaHoriz = Mathf.Max(rawKaabaBounds.size.x, rawKaabaBounds.size.z);
        if (rawKaabaHoriz < 0.01f)
        {
            rawKaabaHoriz = Mathf.Max(1f, rawTotalBounds.size.x * 0.14f);
        }

        float scaleFactor = importedKaabaTargetWidth / rawKaabaHoriz;
        float rawMinHalfCourtyard = Mathf.Min(rawTotalBounds.extents.x, rawTotalBounds.extents.z);
        if (rawMinHalfCourtyard > 0.01f && rawMinHalfCourtyard * scaleFactor < 24f)
        {
            float courtyardDrivenScale = 24f / rawMinHalfCourtyard;
            scaleFactor = Mathf.Clamp(courtyardDrivenScale, scaleFactor, scaleFactor * 1.45f);
        }

        masjidInstance.transform.localScale = Vector3.one * scaleFactor;
        Physics.SyncTransforms();

        Bounds scaledKaabaBounds = MeasureKaabaSubmeshBounds(renderers);
        float rawWalkableY = MeasureWalkableTileY(renderers, scaledKaabaBounds);

        Vector3 targetKaabaXZ = new Vector3(0f, 0f, 12f);
        Vector3 positionShift = new Vector3(
            targetKaabaXZ.x - scaledKaabaBounds.center.x,
            -rawWalkableY,
            targetKaabaXZ.z - scaledKaabaBounds.center.z);
        masjidInstance.transform.position += positionShift;
        Physics.SyncTransforms();

        Bounds finalKaabaBounds = MeasureKaabaSubmeshBounds(renderers);
        Bounds finalTotalBounds = MeasureCombinedRendererBounds(renderers);

        float halfHeight = Mathf.Max(2.5f, finalKaabaBounds.extents.y);
        kaaba.position = new Vector3(finalKaabaBounds.center.x, halfHeight, finalKaabaBounds.center.z);

        float halfDiag = new Vector2(finalKaabaBounds.extents.x, finalKaabaBounds.extents.z).magnitude;
        KaabaClearanceRadius = Mathf.Clamp(halfDiag + 1.8f, 6.8f, 10.2f);
        KaabaColliderSize = new Vector3(
            Mathf.Max(6.4f, finalKaabaBounds.size.x + 0.6f),
            Mathf.Max(7.0f, finalKaabaBounds.size.y),
            Mathf.Max(6.4f, finalKaabaBounds.size.z + 0.6f));
        KaabaObstacleSize = new Vector3(
            Mathf.Max(7.6f, finalKaabaBounds.size.x + 2.6f),
            3.0f,
            Mathf.Max(7.6f, finalKaabaBounds.size.z + 2.4f));

        float courtyardSpanX = Mathf.Max(95f, finalTotalBounds.size.x + 12f);
        float courtyardSpanZ = Mathf.Max(95f, finalTotalBounds.size.z + 12f);
        GameObject floor = GameObject.Find("Place du Haram (sol de demonstration)");
        if (floor != null)
        {
            floor.transform.position = new Vector3(finalKaabaBounds.center.x, -0.175f, finalKaabaBounds.center.z - 4f);
            floor.transform.localScale = new Vector3(courtyardSpanX, 0.3f, courtyardSpanZ);
            Renderer floorRenderer = floor.GetComponent<Renderer>();
            if (floorRenderer != null)
            {
                floorRenderer.sharedMaterial = _marble;
                floorRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        GameObject anchorGo = new GameObject("Hajar al-Aswad Marker");
        anchorGo.transform.SetParent(_generated, false);
        anchorGo.transform.position = new Vector3(
            finalKaabaBounds.max.x + 0.08f,
            1.45f,
            finalKaabaBounds.min.z - 0.08f);
        HajarAlAswadAnchor = anchorGo.transform;

        float minCourtyardHalfSpan = Mathf.Min(finalTotalBounds.extents.x, finalTotalBounds.extents.z);
        SuggestedMaxOrbitRadius = minCourtyardHalfSpan > 12f
            ? Mathf.Clamp(minCourtyardHalfSpan * 0.72f, 16.5f, 21f)
            : 20f;

        float centerPlazaZ = AlignEntryPointsInsideCourtyard(finalKaabaBounds, masjidInstance, out float innerSouthWallZ);
        BuildSolidKaabaAndPerimeterWalls(finalKaabaBounds, masjidInstance, innerSouthWallZ);
        BuildInteractiveCourtyardStations(finalKaabaBounds, centerPlazaZ, innerSouthWallZ);

        Debug.Log(
            $"[HajjCourtyardEnvironment] Masjid kabah.fbx charge (scale={scaleFactor:F3}, " +
            $"KaabaSize={finalKaabaBounds.size}, Clearance={KaabaClearanceRadius:F2}m, MaxOrbit={SuggestedMaxOrbitRadius:F2}m).",
            this);
    }

    private void BuildSolidKaabaAndPerimeterWalls(Bounds finalKaabaBounds, GameObject masjidInstance, float fallbackSouthWallZ)
    {
        // 1. BoxCollider solide directement sur la Kaaba (actif aussi en Edit Mode et sans NavMesh)
        if (kaaba != null)
        {
            BoxCollider kaabaCol = kaaba.GetComponent<BoxCollider>();
            if (kaabaCol == null)
            {
                kaabaCol = kaaba.gameObject.AddComponent<BoxCollider>();
            }

            float targetCenterY = KaabaColliderSize.y * 0.5f;
            kaabaCol.center = new Vector3(0f, targetCenterY - kaaba.position.y, 0f);
            kaabaCol.size = KaabaColliderSize;
            kaabaCol.isTrigger = false;
        }

        // 2. Mesure des 4 murs interieurs de la cour via raycasts depuis la Kaaba
        float minX = MeasureInnerWallCoord(finalKaabaBounds, masjidInstance, Vector3.left, finalKaabaBounds.center.x - Mathf.Max(SuggestedMaxOrbitRadius + 10f, 30f));
        float maxX = MeasureInnerWallCoord(finalKaabaBounds, masjidInstance, Vector3.right, finalKaabaBounds.center.x + Mathf.Max(SuggestedMaxOrbitRadius + 10f, 30f));
        float minZ = MeasureInnerWallCoord(finalKaabaBounds, masjidInstance, Vector3.back, fallbackSouthWallZ);
        float maxZ = MeasureInnerWallCoord(finalKaabaBounds, masjidInstance, Vector3.forward, finalKaabaBounds.center.z + Mathf.Max(SuggestedMaxOrbitRadius + 10f, 30f));

        // Garde un espace minimal sur pour la circulation, la priere et le Wudu
        float centerX = (minX + maxX) * 0.5f;
        float centerZ = (minZ + maxZ) * 0.5f;
        float spanX = Mathf.Max(30f, maxX - minX);
        float spanZ = Mathf.Max(30f, maxZ - minZ);

        const float wallThickness = 1.6f;
        const float wallHeight = 14f;
        const float wallInset = 0.25f;

        Transform wallsRoot = new GameObject("Courtyard_BoundaryWalls").transform;
        wallsRoot.SetParent(_generated, false);

        CreateInvisibleWall(wallsRoot, "CourtyardWall_North", new Vector3(centerX, wallHeight * 0.5f, maxZ - wallInset + wallThickness * 0.5f), new Vector3(spanX + wallThickness * 2f, wallHeight, wallThickness));
        CreateInvisibleWall(wallsRoot, "CourtyardWall_South", new Vector3(centerX, wallHeight * 0.5f, minZ + wallInset - wallThickness * 0.5f), new Vector3(spanX + wallThickness * 2f, wallHeight, wallThickness));
        CreateInvisibleWall(wallsRoot, "CourtyardWall_East", new Vector3(maxX - wallInset + wallThickness * 0.5f, wallHeight * 0.5f, centerZ), new Vector3(wallThickness, wallHeight, spanZ + wallThickness * 2f));
        CreateInvisibleWall(wallsRoot, "CourtyardWall_West", new Vector3(minX + wallInset - wallThickness * 0.5f, wallHeight * 0.5f, centerZ), new Vector3(wallThickness, wallHeight, spanZ + wallThickness * 2f));

        Physics.SyncTransforms();
        Debug.Log($"[HajjCourtyardEnvironment] Murs solides de la cour crees : X=[{minX:F2}, {maxX:F2}], Z=[{minZ:F2}, {maxZ:F2}].", this);
    }

    private static float MeasureInnerWallCoord(Bounds kaabaBounds, GameObject masjidInstance, Vector3 dir, float fallbackCoord)
    {
        float startOffset = Mathf.Max(kaabaBounds.extents.x, kaabaBounds.extents.z) + 2.5f;
        float[] perpOffsets = { -4f, 0f, 4f };
        float[] probeYs = { 1.3f, 2.5f };
        Vector3 perp = new Vector3(-dir.z, 0f, dir.x);

        float nearestDist = float.MaxValue;
        bool found = false;

        for (int ip = 0; ip < perpOffsets.Length; ip++)
        {
            for (int iy = 0; iy < probeYs.Length; iy++)
            {
                Vector3 origin = new Vector3(kaabaBounds.center.x, probeYs[iy], kaabaBounds.center.z)
                                 + dir * startOffset
                                 + perp * perpOffsets[ip];

                if (Physics.Raycast(origin, dir, out RaycastHit hit, 75f) &&
                    hit.collider != null &&
                    masjidInstance != null &&
                    hit.collider.transform.IsChildOf(masjidInstance.transform))
                {
                    float totalDist = startOffset + hit.distance;
                    if (totalDist >= 12f && totalDist < nearestDist)
                    {
                        nearestDist = totalDist;
                        found = true;
                    }
                }
            }
        }

        if (!found)
        {
            return fallbackCoord;
        }

        Vector3 wallPoint = kaabaBounds.center + dir * nearestDist;
        return Mathf.Abs(dir.x) > 0.5f ? wallPoint.x : wallPoint.z;
    }

    private static void CreateInvisibleWall(Transform parent, string name, Vector3 position, Vector3 size)
    {
        GameObject wall = new GameObject(name);
        wall.transform.SetParent(parent, false);
        wall.transform.position = position;
        wall.layer = 0;

        BoxCollider box = wall.AddComponent<BoxCollider>();
        box.size = size;
        box.isTrigger = false;
    }

    private void AddArchitectureColliders(GameObject masjidInstance)
    {
        MeshFilter[] filters = masjidInstance.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            if (mf == null || mf.sharedMesh == null)
            {
                continue;
            }

            string goName = mf.gameObject.name;
            // Le sol plat est deja gere par Place du Haram (BoxCollider + TeleportationArea)
            if (goName.IndexOf("alas", StringComparison.OrdinalIgnoreCase) >= 0 ||
                goName.Equals("Plane", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Renderer r = mf.GetComponent<Renderer>();
            if (r != null)
            {
                bool allKaaba = true;
                bool allTileFloor = true;
                int nonNullMats = 0;
                Material[] mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null)
                    {
                        continue;
                    }

                    nonNullMats++;
                    string matName = mats[m].name;
                    if (matName.IndexOf("kabah", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        allKaaba = false;
                    }

                    if (matName.IndexOf("tile", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        allTileFloor = false;
                    }
                }

                // Ne sauter le maillage que s'il s'agit UNIQUEMENT de la Kaaba ou UNIQUEMENT du sol carrele
                // (si un mur/arcade partage un materiau avec la Kaaba ou le sol, il garde son MeshCollider!)
                if (nonNullMats > 0 && (allKaaba || allTileFloor))
                {
                    continue;
                }
            }

            MeshCollider col = mf.gameObject.GetComponent<MeshCollider>();
            if (col == null)
            {
                col = mf.gameObject.AddComponent<MeshCollider>();
            }

            col.sharedMesh = mf.sharedMesh;
            col.convex = false;
        }

        Physics.SyncTransforms();
    }

    private float AlignEntryPointsInsideCourtyard(Bounds finalKaabaBounds, GameObject masjidInstance, out float innerWallZ)
    {
        float minRayDist = Mathf.Max(finalKaabaBounds.extents.x, finalKaabaBounds.extents.z) + 2f;
        float nearestSouthWallDist = 30f;
        bool foundSouthWall = false;

        float[] probeXs = { -2.2f, 0f, 2.2f };
        float[] probeYs = { 1.3f, 2.6f };
        for (int ix = 0; ix < probeXs.Length; ix++)
        {
            for (int iy = 0; iy < probeYs.Length; iy++)
            {
                Vector3 origin = new Vector3(
                    finalKaabaBounds.center.x + probeXs[ix],
                    probeYs[iy],
                    finalKaabaBounds.center.z - minRayDist);

                if (Physics.Raycast(origin, Vector3.back, out RaycastHit hit, 55f))
                {
                    if (hit.collider != null && hit.collider.transform.IsChildOf(masjidInstance.transform))
                    {
                        float totalDist = minRayDist + hit.distance;
                        if (!foundSouthWall || totalDist < nearestSouthWallDist)
                        {
                            nearestSouthWallDist = totalDist;
                            foundSouthWall = true;
                        }
                    }
                }
            }
        }

        if (foundSouthWall)
        {
            // Garde une bande de circulation degagee entre le dernier couloir de pelerins et les arcades
            SuggestedMaxOrbitRadius = Mathf.Clamp(nearestSouthWallDist - 8.2f, KaabaClearanceRadius + 5.5f, 20.5f);
        }

        float outerRingZ = finalKaabaBounds.center.z - SuggestedMaxOrbitRadius;
        innerWallZ = finalKaabaBounds.center.z - nearestSouthWallDist;
        float safeWallZ = innerWallZ + 2.0f;
        float centerPlazaZ = Mathf.Clamp((outerRingZ + safeWallZ) * 0.5f, safeWallZ + 1.5f, outerRingZ - 1.8f);

        MoveSceneObject("RitualOrientationWorkshop", new Vector3(0f, 0f, centerPlazaZ));
        MoveSceneObject("WorldDialogueBoard", new Vector3(0f, 2.25f, centerPlazaZ + 1.5f));
        MoveSceneObject("ManagerArrival", new Vector3(0f, 0f, centerPlazaZ + 1.6f));
        MoveSceneObject("ManagerEntrance", new Vector3(0f, 0f, Mathf.Max(safeWallZ + 0.6f, centerPlazaZ - 1.2f)));
        MoveSceneObject("XR Origin (XR Rig)", new Vector3(0f, 0f, Mathf.Max(safeWallZ + 0.4f, centerPlazaZ - 2.0f)));
        MoveSceneObject("XR Origin (Hajj Rig)", new Vector3(0f, 0f, Mathf.Max(safeWallZ + 0.4f, centerPlazaZ - 2.0f)));

        GameObject lapTrigger = GameObject.Find("HajarAlAswad_LapTrigger");
        if (lapTrigger != null)
        {
            lapTrigger.transform.position = new Vector3(
                finalKaabaBounds.max.x + 1.8f,
                1.2f,
                finalKaabaBounds.min.z - 1.8f);
        }

        return centerPlazaZ;
    }

    private void BuildInteractiveCourtyardStations(Bounds kaabaBounds, float centerPlazaZ, float innerSouthWallZ)
    {
        Vector3 center = new Vector3(kaabaBounds.center.x, 0f, kaabaBounds.center.z);

        CreateMonumentInfoBeacon(
            "Info_HajarAlAswad",
            new Vector3(kaabaBounds.max.x + 0.55f, 1.35f, kaabaBounds.min.z - 0.55f),
            new Vector3(1.1f, 2.5f, 1.1f),
            "الحجر الأسود",
            "Hajar al-Aswad (Pierre Noire)",
            "Point de départ et d'arrivée de chaque tour de Tawaf.",
            "Règle : Gardez la Kaaba à gauche et dites « الله أكبر » à chaque passage.");

        CreateMonumentInfoBeacon(
            "Info_RuknYamani",
            new Vector3(kaabaBounds.min.x - 0.55f, 1.35f, kaabaBounds.min.z - 0.55f),
            new Vector3(1.1f, 2.5f, 1.1f),
            "الركن اليماني",
            "Rukn Yamani (Angle Yéménite)",
            "Angle sud-ouest de la Kaaba précédant la fin du tour.",
            "Règle : Entre cet angle et Hajar al-Aswad, récitez : « ربنا آتنا في الدنيا حسنة… ».");

        CreateMonumentInfoBeacon(
            "Info_HijrIsmail",
            new Vector3(kaabaBounds.min.x - 2.3f, 1.1f, center.z),
            new Vector3(1.6f, 2.0f, 3.2f),
            "حجر إسماعيل",
            "Hijr Ismail (Al-Hatim)",
            "Enceinte semi-circulaire faisant historiquement partie de la Kaaba.",
            "Règle : Il est obligatoire de contourner le muret par l'extérieur pendant le Tawaf.");

        Vector3 maqamPos = new Vector3(center.x + 2.4f, 0f, kaabaBounds.min.z - 2.2f);
        GameObject maqamBeacon = CreateMonumentInfoBeacon(
            "Info_MaqamIbrahim",
            maqamPos + Vector3.up * 1.1f,
            new Vector3(1.4f, 2.2f, 1.4f),
            "مقام إبراهيم",
            "Maqam Ibrahim",
            "Pierre sur laquelle Ibrahim (AS) s'est tenu pour élever la Kaaba.",
            "Règle : Après le tour de Tawaf, priez 2 Raka'at derrière ce lieu.");
        MaqamIbrahimAnchor = maqamBeacon.transform;

        // Zone ouverte a cote du grand mur blanc (-X, a gauche des arcades en briques, bien a l'interieur de la cour)
        float probeZ = kaabaBounds.center.z - 8f;
        float wallMinX = kaabaBounds.center.x - Mathf.Max(SuggestedMaxOrbitRadius + 8f, 28f);
        Vector3 leftProbeOrigin = new Vector3(kaabaBounds.center.x - SuggestedMaxOrbitRadius - 1.5f, 2.5f, probeZ);
        if (Physics.Raycast(leftProbeOrigin, Vector3.left, out RaycastHit wallHit, 60f))
        {
            wallMinX = leftProbeOrigin.x - wallHit.distance;
        }

        // 3.8m a l'interieur par rapport au mur (jamais dans le mur)
        float nearWallX = Mathf.Min(kaabaBounds.center.x - SuggestedMaxOrbitRadius - 3.2f, wallMinX + 3.8f);
        CoveredGalleryPrayerCenter = new Vector3(nearWallX + 2.4f, 0f, kaabaBounds.center.z - 1.5f);

        // Zone de priere (2 Raka'at) a cote du mur blanc, face a la Kaaba
        GameObject prayerZone = GameObject.CreatePrimitive(PrimitiveType.Cube);
        prayerZone.name = "Maqam_PrayerZone";
        prayerZone.transform.SetParent(_generated, false);
        prayerZone.transform.position = new Vector3(nearWallX + 1.2f, 0.025f, kaabaBounds.center.z - 7.5f);
        prayerZone.transform.localScale = new Vector3(2.2f, 0.04f, 2.4f);
        Renderer prayerRenderer = prayerZone.GetComponent<Renderer>();
        Collider prayerCol = prayerZone.GetComponent<Collider>();
        if (prayerCol != null)
        {
            prayerCol.isTrigger = true;
        }

        // Station Wudu (Assets/Resources/wudu/source/Wuduk/wudu.fbx) juste a cote du mur blanc
        WuduStationInteractable wuduStation = BuildWuduStation(new Vector3(nearWallX + 0.8f, 0f, kaabaBounds.center.z - 12.5f));

        HajjPostTawafRitualCoordinator postTawaf = _generated.gameObject.AddComponent<HajjPostTawafRitualCoordinator>();
        postTawaf.Configure(prayerZone.transform, prayerRenderer, wuduStation);
    }

    private WuduStationInteractable BuildWuduStation(Vector3 worldPos)
    {
        GameObject stationGo = new GameObject("Wudu_Station");
        stationGo.transform.SetParent(_generated, false);
        stationGo.transform.position = worldPos;

        BoxCollider interactionTrigger = stationGo.AddComponent<BoxCollider>();
        interactionTrigger.isTrigger = true;
        interactionTrigger.center = new Vector3(0f, 1.2f, 0f);
        interactionTrigger.size = new Vector3(3.4f, 2.4f, 3.4f);

        GameObject indicator = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        indicator.name = "WuduStatusRing";
        indicator.transform.SetParent(stationGo.transform, false);
        indicator.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        indicator.transform.localScale = new Vector3(2.8f, 0.02f, 2.8f);
        RemoveCollider(indicator);

        GameObject wuduPrefab = Resources.Load<GameObject>("wudu/source/Wuduk/wudu");
        if (wuduPrefab != null)
        {
            GameObject wuduInstance = Instantiate(wuduPrefab, stationGo.transform, false);
            wuduInstance.name = "Wudu_ImportedModel";
            StripEmbeddedCamerasLightsAndColliders(wuduInstance);
            ApplyWuduTexturesIfNeeded(wuduInstance);

            Renderer[] wuduRenderers = wuduInstance.GetComponentsInChildren<Renderer>(true);
            Bounds rawBounds = MeasureCombinedRendererBounds(wuduRenderers);
            float maxDim = Mathf.Max(rawBounds.size.x, rawBounds.size.y, rawBounds.size.z);
            float scale = maxDim > 0.01f ? 3.0f / maxDim : 1f;
            wuduInstance.transform.localScale = Vector3.one * scale;
            Physics.SyncTransforms();

            Bounds scaledBounds = MeasureCombinedRendererBounds(wuduRenderers);
            wuduInstance.transform.position += new Vector3(
                worldPos.x - scaledBounds.center.x,
                -scaledBounds.min.y,
                worldPos.z - scaledBounds.center.z);
        }
        else
        {
            GameObject bench = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bench.name = "WuduFountainFallback";
            bench.transform.SetParent(stationGo.transform, false);
            bench.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            bench.transform.localScale = new Vector3(1.8f, 1.1f, 0.9f);
            SetMaterial(bench, _marbleAccent);
        }

        WuduStationInteractable wudu = stationGo.AddComponent<WuduStationInteractable>();
        wudu.Configure(indicator.GetComponent<Renderer>());
        return wudu;
    }

    private void ApplyWuduTexturesIfNeeded(GameObject wuduInstance)
    {
        Texture2D wuduTex = Resources.Load<Texture2D>("wudu/textures/wudu");
        Texture2D waterTex = Resources.Load<Texture2D>("wudu/textures/51245446-blue-pool-water-texture-background");
        Texture2D landDiffuse = Resources.Load<Texture2D>("wudu/textures/LandLord_diffuse");
        Texture2D landNormal = Resources.Load<Texture2D>("wudu/source/Wuduk/LandLord_normal");

        Material waterMat = CreateTexturedUrpMaterial("Wudu_Water", new Color(0.85f, 0.95f, 1f), waterTex, null, 0.85f, 0.05f);
        Material wallMat = CreateTexturedUrpMaterial("Wudu_Structure", Color.white, wuduTex != null ? wuduTex : landDiffuse, landNormal, 0.35f, 0.05f);

        Renderer[] renderers = wuduInstance.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
            {
                continue;
            }

            Material[] shared = r.sharedMaterials;
            bool changed = false;
            Material[] updated = new Material[shared.Length];
            for (int m = 0; m < shared.Length; m++)
            {
                Material src = shared[m];
                bool hasTex = src != null && ((src.HasProperty("_BaseMap") && src.GetTexture("_BaseMap") != null) ||
                                              (src.HasProperty("_MainTex") && src.GetTexture("_MainTex") != null));
                if (hasTex)
                {
                    updated[m] = src;
                    continue;
                }

                string mName = src != null ? src.name : string.Empty;
                updated[m] = mName.IndexOf("water", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             mName.IndexOf("pool", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             mName.IndexOf("air", StringComparison.OrdinalIgnoreCase) >= 0
                    ? waterMat
                    : wallMat;
                changed = true;
            }

            if (changed)
            {
                r.sharedMaterials = updated;
            }
        }
    }

    private GameObject CreateMonumentInfoBeacon(
        string objectName,
        Vector3 worldPos,
        Vector3 triggerSize,
        string titleAr,
        string titleFr,
        string role,
        string rule)
    {
        GameObject beacon = new GameObject(objectName);
        beacon.transform.SetParent(_generated, false);
        beacon.transform.position = worldPos;

        BoxCollider col = beacon.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = triggerSize;

        // Discret socle lumineux dore au sol pour signaler la zone cliquable/approchable
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "MonumentMarkerRing";
        ring.transform.SetParent(beacon.transform, false);
        ring.transform.position = new Vector3(worldPos.x, 0.03f, worldPos.z);
        ring.transform.localScale = new Vector3(0.75f, 0.025f, 0.75f);
        SetMaterial(ring, _gold);
        RemoveCollider(ring);

        MonumentInfoPoint info = beacon.AddComponent<MonumentInfoPoint>();
        info.Configure(titleAr, titleFr, role, rule, 3.8f);
        return beacon;
    }

    private static void MoveSceneObject(string objectName, Vector3 worldPosition)
    {
        GameObject obj = GameObject.Find(objectName);
        if (obj != null)
        {
            obj.transform.position = worldPosition;
        }
    }

    private static void StripEmbeddedCamerasLightsAndColliders(GameObject root)
    {
        foreach (Camera cam in root.GetComponentsInChildren<Camera>(true))
        {
            cam.enabled = false;
            DestroyUnityObject(cam);
        }

        foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true))
        {
            listener.enabled = false;
            DestroyUnityObject(listener);
        }

        foreach (Light embeddedLight in root.GetComponentsInChildren<Light>(true))
        {
            embeddedLight.enabled = false;
            DestroyUnityObject(embeddedLight);
        }

        foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
        {
            DestroyUnityObject(col);
        }
    }

    private void ApplyMasjidTexturesAndMaterials(GameObject masjidInstance)
    {
        Texture2D kabahTex = Resources.Load<Texture2D>("masjid/textures/kabahTexture");
        Texture2D tileAlbedo = Resources.Load<Texture2D>("masjid/textures/rectangle-polished-tile_albedo");
        Texture2D tileNormal = Resources.Load<Texture2D>("masjid/textures/rectangle-polished-tile_normal-ogl");
        Texture2D hiasanAlbedo = Resources.Load<Texture2D>("masjid/textures/HiasanBiru_diffuseOriginal");
        Texture2D hiasanNormal = Resources.Load<Texture2D>("masjid/textures/HiasanBiru_normal");
        Texture2D brickAlbedo = Resources.Load<Texture2D>("masjid/textures/brick-wall_albedo");
        Texture2D brickNormal = Resources.Load<Texture2D>("masjid/textures/brick-wall_normal-ogl");

        Material kabahMat = CreateTexturedUrpMaterial("Masjid_Kabah_Kiswah", Color.white, kabahTex, null, 0.18f, 0.05f);
        Material tileMat = CreateTexturedUrpMaterial("Masjid_Floor_Tile", new Color(0.95f, 0.95f, 0.93f), tileAlbedo, tileNormal, 0.42f, 0.02f);
        Material hiasanMat = CreateTexturedUrpMaterial("Masjid_Hiasan_Biru", Color.white, hiasanAlbedo, hiasanNormal, 0.35f, 0.08f);
        Material brickMat = CreateTexturedUrpMaterial("Masjid_Brick_Wall", Color.white, brickAlbedo, brickNormal, 0.20f, 0f);
        Material putihMat = CreateMaterial("Masjid_Putih_Stone", new Color(0.93f, 0.91f, 0.87f), 0.26f);
        Material hitamMat = CreateMaterial("Masjid_Hitam_Dark", new Color(0.15f, 0.15f, 0.16f), 0.32f);
        Material coklatMat = CreateMaterial("Masjid_Coklat_Bronze", new Color(0.45f, 0.29f, 0.18f), 0.36f);
        Material abuMat = CreateMaterial("Masjid_Abu_Grey", new Color(0.64f, 0.65f, 0.67f), 0.25f);
        Material atapMat = CreateMaterial("Masjid_Atap_Roof", new Color(0.76f, 0.68f, 0.58f), 0.22f);

        Renderer[] renderers = masjidInstance.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
            {
                continue;
            }

            Material[] shared = r.sharedMaterials;
            bool changed = false;
            Material[] mapped = new Material[shared.Length];

            for (int m = 0; m < shared.Length; m++)
            {
                Material src = shared[m];
                string matName = src != null ? src.name : string.Empty;
                Material target = ResolveMasjidMaterial(
                    matName,
                    kabahMat,
                    tileMat,
                    hiasanMat,
                    brickMat,
                    putihMat,
                    hitamMat,
                    coklatMat,
                    abuMat,
                    atapMat);

                if (target != null)
                {
                    mapped[m] = target;
                    changed = true;
                }
                else
                {
                    mapped[m] = src;
                }
            }

            if (changed)
            {
                r.sharedMaterials = mapped;
            }
        }
    }

    private Material ResolveMasjidMaterial(
        string matName,
        Material kabahMat,
        Material tileMat,
        Material hiasanMat,
        Material brickMat,
        Material putihMat,
        Material hitamMat,
        Material coklatMat,
        Material abuMat,
        Material atapMat)
    {
        if (string.IsNullOrEmpty(matName))
        {
            return putihMat;
        }

        if (matName.IndexOf("kabah", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return kabahMat;
        }

        if (matName.IndexOf("tile", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return tileMat;
        }

        if (matName.IndexOf("hiasan", StringComparison.OrdinalIgnoreCase) >= 0 ||
            matName.IndexOf("biru", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return hiasanMat;
        }

        if (matName.IndexOf("brick", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return brickMat;
        }

        if (matName.IndexOf("lampu", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return _lantern;
        }

        if (matName.IndexOf("emas", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return _gold;
        }

        if (matName.IndexOf("hitam", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return hitamMat;
        }

        if (matName.IndexOf("coklat", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return coklatMat;
        }

        if (matName.IndexOf("abu", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return abuMat;
        }

        if (matName.IndexOf("atap", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return atapMat;
        }

        if (matName.IndexOf("putih", StringComparison.OrdinalIgnoreCase) >= 0 ||
            matName.IndexOf("material", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return putihMat;
        }

        return null;
    }

    private Material CreateTexturedUrpMaterial(
        string label,
        Color baseColor,
        Texture2D albedo,
        Texture2D normalMap,
        float smoothness,
        float metallic)
    {
        Material mat = CreateMaterial(label, baseColor, smoothness);
        if (mat == null)
        {
            return null;
        }

        if (albedo != null)
        {
            SetMaterialTexture(mat, albedo, Vector2.one);
        }

        if (normalMap != null && mat.HasProperty("_BumpMap"))
        {
            mat.SetTexture("_BumpMap", normalMap);
            mat.EnableKeyword("_NORMALMAP");
        }

        SetMetallic(mat, metallic);
        return mat;
    }

    private static Bounds MeasureKaabaSubmeshBounds(Renderer[] renderers)
    {
        bool hasBounds = false;
        Bounds kaabaBounds = default;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
            {
                continue;
            }

            Material[] mats = r.sharedMaterials;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;

            for (int m = 0; m < mats.Length; m++)
            {
                Material mat = mats[m];
                if (mat == null || mat.name.IndexOf("kabah", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                if (mesh != null && mesh.isReadable && m < mesh.subMeshCount)
                {
                    Vector3[] verts = mesh.vertices;
                    int[] tris = mesh.GetTriangles(m);
                    for (int t = 0; t < tris.Length; t++)
                    {
                        Vector3 wp = r.transform.TransformPoint(verts[tris[t]]);
                        if (!hasBounds)
                        {
                            kaabaBounds = new Bounds(wp, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            kaabaBounds.Encapsulate(wp);
                        }
                    }
                }
                else
                {
                    if (!hasBounds)
                    {
                        kaabaBounds = r.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        kaabaBounds.Encapsulate(r.bounds);
                    }
                }
            }
        }

        if (hasBounds)
        {
            return kaabaBounds;
        }

        return MeasureCombinedRendererBounds(renderers);
    }

    private static float MeasureWalkableTileY(Renderer[] renderers, Bounds kaabaBounds)
    {
        float innerMinDist = Mathf.Max(kaabaBounds.extents.x, kaabaBounds.extents.z) * 1.15f;
        float outerMaxDist = innerMinDist * 3.0f;
        Vector2 kaabaXZ = new Vector2(kaabaBounds.center.x, kaabaBounds.center.z);

        double ySum = 0d;
        int yCount = 0;
        bool hasAlasFallback = false;
        float alasMaxY = kaabaBounds.min.y;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
            {
                continue;
            }

            Material[] mats = r.sharedMaterials;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;

            for (int m = 0; m < mats.Length; m++)
            {
                Material mat = mats[m];
                if (mat == null || mat.name.IndexOf("tile", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                if (!hasAlasFallback && r.gameObject.name.IndexOf("alas", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    hasAlasFallback = true;
                    alasMaxY = r.bounds.max.y;
                }

                if (mesh != null && mesh.isReadable && m < mesh.subMeshCount)
                {
                    Vector3[] verts = mesh.vertices;
                    int[] tris = mesh.GetTriangles(m);
                    int step = Mathf.Max(1, tris.Length / 1500);
                    for (int t = 0; t < tris.Length; t += step)
                    {
                        Vector3 wp = r.transform.TransformPoint(verts[tris[t]]);
                        float dist = Vector2.Distance(new Vector2(wp.x, wp.z), kaabaXZ);
                        if (dist >= innerMinDist && dist <= outerMaxDist &&
                            Mathf.Abs(wp.y - kaabaBounds.min.y) < 1.5f)
                        {
                            ySum += wp.y;
                            yCount++;
                        }
                    }
                }
            }
        }

        if (yCount > 0)
        {
            return (float)(ySum / yCount);
        }

        if (hasAlasFallback && Mathf.Abs(alasMaxY - kaabaBounds.min.y) < 1.5f)
        {
            return alasMaxY;
        }

        return kaabaBounds.min.y;
    }

    private static Bounds MeasureCombinedRendererBounds(Renderer[] renderers)
    {
        bool hasBounds = false;
        Bounds total = default;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
            {
                continue;
            }

            if (!hasBounds)
            {
                total = renderers[i].bounds;
                hasBounds = true;
            }
            else
            {
                total.Encapsulate(renderers[i].bounds);
            }
        }

        return total;
    }

    private void CreateMaterials()
    {
        _floorAlbedo = Resources.Load<Texture2D>("KaabaTextures/floor");
        _whiteMarbleAlbedo = Resources.Load<Texture2D>("KaabaTextures/White-Marble-Texture-Copy");
        _kaabaWallAlbedo = Resources.Load<Texture2D>("KaabaTextures/Kaaba_wall");
        _kaabaWallNormal = Resources.Load<Texture2D>("KaabaTextures/NormalMap");
        _kaabaOrnamentAlbedo = Resources.Load<Texture2D>("KaabaTextures/Kaaba_Ornament_top");
        _doorAlbedo = Resources.Load<Texture2D>("KaabaTextures/Kaaba_Door");
        _brickAlbedo = Resources.Load<Texture2D>("KaabaTextures/seamless-brick-texture-png-1");

        _marbleTexture = CreateMarbleTexture();
        _kiswahTexture = CreateKiswahTexture();

        _marble = CreateMaterial("Hajj White Marble", new Color(0.92f, 0.92f, 0.91f), 0.30f);
        SetMaterialTexture(_marble, _floorAlbedo != null ? _floorAlbedo : (_whiteMarbleAlbedo != null ? _whiteMarbleAlbedo : _marbleTexture), new Vector2(24f, 30f));

        _marbleAccent = CreateMaterial("Marble Inlay", new Color(0.80f, 0.82f, 0.84f), 0.35f);
        SetMaterialTexture(_marbleAccent, _whiteMarbleAlbedo, new Vector2(4f, 4f));

        _stone = CreateMaterial("Ivory Haram Stone", new Color(0.86f, 0.81f, 0.72f), 0.24f);
        _stoneShade = CreateMaterial("Warm Carved Stone", new Color(0.64f, 0.56f, 0.46f), 0.24f);
        if (_brickAlbedo != null)
        {
            SetMaterialTexture(_stoneShade, _brickAlbedo, new Vector2(3f, 2f));
        }

        _gold = CreateMaterial("Kaaba Gold Ornament", new Color(0.88f, 0.63f, 0.17f), 0.76f);
        SetMetallic(_gold, 0.76f);

        _silver = CreateMaterial("Hajar Silver Frame", new Color(0.86f, 0.89f, 0.92f), 0.85f);
        SetMetallic(_silver, 0.88f);

        // Kiswah noire texturee avec motif calligraphique et relief subtil
        _kaabaCloth = CreateMaterial("Kaaba Kiswah", new Color(0.14f, 0.15f, 0.14f), 0.16f);
        SetMaterialTexture(_kaabaCloth, _kaabaWallAlbedo != null ? _kaabaWallAlbedo : _kiswahTexture, new Vector2(4f, 4f));
        if (_kaabaWallNormal != null && _kaabaCloth.HasProperty("_BumpMap"))
        {
            _kaabaCloth.SetTexture("_BumpMap", _kaabaWallNormal);
            _kaabaCloth.EnableKeyword("_NORMALMAP");
        }

        _embroideredBand = CreateMaterial("Kaaba Embroidered Kiswah Band", Color.white, 0.5f);
        SetMaterialTexture(_embroideredBand, _kaabaOrnamentAlbedo, Vector2.one);
        SetMetallic(_embroideredBand, 0.6f);
        EnableAlphaClip(_embroideredBand, 0.3f);

        _doorMaterial = CreateMaterial("Kaaba Door Texture", Color.white, 0.55f);
        SetMaterialTexture(_doorMaterial, _doorAlbedo, Vector2.one);
        SetMetallic(_doorMaterial, 0.72f);

        _window = CreateMaterial("Illuminated Arch Windows", new Color(0.98f, 0.78f, 0.44f), 0.1f);
        SetEmission(_window, new Color(1f, 0.52f, 0.16f), 1.35f);

        _lantern = CreateMaterial("Warm Haram Lanterns", new Color(1f, 0.72f, 0.32f), 0.12f);
        SetEmission(_lantern, new Color(1f, 0.44f, 0.10f), 1.9f);

        _clockTowerDark = CreateMaterial("Abraj Al-Bait Stone", new Color(0.24f, 0.23f, 0.22f), 0.35f);
        _clockFaceGreen = CreateMaterial("Makkah Clock Face", new Color(0.18f, 0.90f, 0.46f), 0.2f);
        SetEmission(_clockFaceGreen, new Color(0.20f, 0.95f, 0.50f), 2.2f);

        _minaretDome = CreateMaterial("Minaret Emerald Dome", new Color(0.15f, 0.29f, 0.24f), 0.35f);
    }

    private void BuildMarbleCourtyard()
    {
        GameObject floor = GameObject.Find("Place du Haram (sol de demonstration)");
        if (floor != null)
        {
            floor.transform.position = new Vector3(0f, -0.15f, 6f);
            floor.transform.localScale = new Vector3(courtyardHalfSize * 2.3f, 0.3f, courtyardDepth * 1.9f);

            Renderer floorRenderer = floor.GetComponent<Renderer>();
            if (floorRenderer != null)
            {
                floorRenderer.sharedMaterial = _marble;
            }
        }

        for (float x = -courtyardHalfSize; x <= courtyardHalfSize; x += 8f)
        {
            AddCube(
                "Marble floor inlay X",
                new Vector3(x, 0.002f, 6f),
                new Vector3(0.045f, 0.01f, courtyardDepth * 1.6f),
                _marbleAccent);
        }

        for (float z = -courtyardDepth * 0.55f; z <= courtyardDepth * 0.85f; z += 8f)
        {
            AddCube(
                "Marble floor inlay Z",
                new Vector3(0f, 0.003f, z),
                new Vector3(courtyardHalfSize * 2.0f, 0.01f, 0.045f),
                _marbleAccent);
        }

        // Socle en marbre (Shadherwan) autour de la Kaaba
        AddCube(
            "Kaaba marble plinth",
            new Vector3(kaaba.position.x, 0.13f, kaaba.position.z),
            new Vector3(7.6f, 0.26f, 7.6f),
            _marbleAccent);

        AddCube(
            "Kaaba carved stone base",
            new Vector3(kaaba.position.x, 0.46f, kaaba.position.z),
            new Vector3(6.8f, 0.46f, 6.8f),
            _stoneShade);
    }

    private void DressKaaba()
    {
        kaaba.position = new Vector3(0f, 3.8f, 12f);
        kaaba.localScale = Vector3.one;
        kaaba.rotation = Quaternion.identity;

        Renderer renderer = kaaba.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = _kaabaCloth;
            renderer.enabled = false;
        }

        // Corps principal ferme de la Kaaba habille de la Kiswah calligraphiee
        AddCube(
            "Kaaba complete closed kiswah body",
            kaaba.position,
            new Vector3(6.2f, 7.3f, 6.2f),
            _kaabaCloth);

        // Toit en marbre clair avec parapet et gouttiere doree (Mizab al-Rahma)
        AddCube("Kaaba roof slab", new Vector3(0f, 7.46f, kaaba.position.z), new Vector3(5.9f, 0.08f, 5.9f), _marbleAccent);
        AddCube("Kaaba roof parapet front", new Vector3(0f, 7.56f, kaaba.position.z - 2.95f), new Vector3(6.2f, 0.22f, 0.3f), _stone);
        AddCube("Kaaba roof parapet rear", new Vector3(0f, 7.56f, kaaba.position.z + 2.95f), new Vector3(6.2f, 0.22f, 0.3f), _stone);
        AddCube("Kaaba roof parapet left", new Vector3(-2.95f, 7.56f, kaaba.position.z), new Vector3(0.3f, 0.22f, 6.2f), _stone);
        AddCube("Kaaba roof parapet right", new Vector3(2.95f, 7.56f, kaaba.position.z), new Vector3(0.3f, 0.22f, 6.2f), _stone);
        AddCube("Mizab al-Rahma gold spout", new Vector3(-3.35f, 7.36f, kaaba.position.z), new Vector3(1.1f, 0.18f, 0.36f), _gold);

        // Bandeau brode d'or (Hizam) sur les 4 faces avec Kaaba_Ornament_top.png
        float front = kaaba.position.z - 3.12f;
        float rear = kaaba.position.z + 3.12f;
        float right = kaaba.position.x + 3.12f;
        float left = kaaba.position.x - 3.12f;
        float goldBandY = 5.65f;

        AddBandQuad("Kiswah Hizam front", new Vector3(0f, goldBandY, front), Quaternion.identity, new Vector3(6.16f, 1.85f, 1f));
        AddBandQuad("Kiswah Hizam rear", new Vector3(0f, goldBandY, rear), Quaternion.Euler(0f, 180f, 0f), new Vector3(6.16f, 1.85f, 1f));
        AddBandQuad("Kiswah Hizam right", new Vector3(right, goldBandY, kaaba.position.z), Quaternion.Euler(0f, -90f, 0f), new Vector3(6.16f, 1.85f, 1f));
        AddBandQuad("Kiswah Hizam left", new Vector3(left, goldBandY, kaaba.position.z), Quaternion.Euler(0f, 90f, 0f), new Vector3(6.16f, 1.85f, 1f));

        // Filets d'angle dores verticaux
        float cornerOffset = 3.10f;
        AddCube("Kiswah gold corner FL", new Vector3(-cornerOffset, 3.8f, kaaba.position.z - cornerOffset), new Vector3(0.12f, 7.2f, 0.12f), _gold);
        AddCube("Kiswah gold corner FR", new Vector3(cornerOffset, 3.8f, kaaba.position.z - cornerOffset), new Vector3(0.12f, 7.2f, 0.12f), _gold);
        AddCube("Kiswah gold corner RL", new Vector3(-cornerOffset, 3.8f, kaaba.position.z + cornerOffset), new Vector3(0.12f, 7.2f, 0.12f), _gold);
        AddCube("Kiswah gold corner RR", new Vector3(cornerOffset, 3.8f, kaaba.position.z + cornerOffset), new Vector3(0.12f, 7.2f, 0.12f), _gold);

        // Porte doree de la Kaaba (Bab al-Kaaba) sur la face avant
        float doorX = 1.65f;
        AddCube("Kaaba door gold frame", new Vector3(doorX, 2.05f, front - 0.05f), new Vector3(1.54f, 3.15f, 0.14f), _gold);
        if (_doorAlbedo != null)
        {
            AddTexturedQuad("Imported Kaaba door texture", new Vector3(doorX, 2.05f, front - 0.13f), Quaternion.identity, new Vector3(1.36f, 2.95f, 1f), _doorMaterial);
        }
        else
        {
            AddCube("Kaaba gold door fallback", new Vector3(doorX, 2.05f, front - 0.12f), new Vector3(1.32f, 2.9f, 0.06f), _gold);
        }

        // Hajar al-Aswad (Pierre Noire dans son cadre en argent) au coin avant-droit (sud-est)
        Vector3 hajarPos = new Vector3(3.15f, 1.45f, kaaba.position.z - 3.15f);
        GameObject hajarFrame = AddShape("Hajar al-Aswad Silver Frame", PrimitiveType.Sphere, hajarPos, new Vector3(0.42f, 0.56f, 0.42f), _silver);
        HajarAlAswadAnchor = AddShape("Hajar al-Aswad Marker", PrimitiveType.Sphere, hajarPos + new Vector3(0.08f, 0f, -0.08f), new Vector3(0.28f, 0.40f, 0.28f), _clockTowerDark).transform;
        HajarAlAswadAnchor.SetParent(hajarFrame.transform, true);
    }

    private void BuildHijrIsmailAndMaqam()
    {
        Vector3 center = new Vector3(0f, 0f, 12f);

        // Hijr Ismail (Hatim) : muret semi-circulaire en marbre blanc cote gauche (-X) sous la gouttiere d'or
        float hatimRadius = 4.6f;
        int segments = 14;
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            // Arc de -75 deg a +75 deg vers -X (angle centré sur -X = -90 deg)
            float angleDeg = -90f + Mathf.Lerp(-74f, 74f, t);
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(
                center.x - 1.5f + Mathf.Sin(rad) * hatimRadius,
                0.65f,
                center.z + Mathf.Cos(rad) * hatimRadius);
            Quaternion rot = Quaternion.Euler(0f, angleDeg, 0f);
            AddCube("Hijr Ismail marble wall", pos, new Vector3(0.95f, 1.3f, 0.55f), _marbleAccent, rot);
            AddCube("Hijr Ismail gold cap", pos + Vector3.up * 0.68f, new Vector3(0.98f, 0.08f, 0.58f), _gold, rot);
        }

        // Deux lanternes dorees sur le muret de Hijr Ismail (comme Photo 1)
        AddLantern(new Vector3(center.x - 4.7f, 1.85f, center.z - 2.3f));
        AddLantern(new Vector3(center.x - 4.7f, 1.85f, center.z + 2.3f));

        // Maqam Ibrahim face a la porte (cote -Z, juste devant le socle, avant la voie 0)
        Vector3 maqamPos = new Vector3(center.x + 2.2f, 0f, center.z - 5.2f);
        GameObject maqamBase = AddCylinder("Maqam Ibrahim Shrine", maqamPos + Vector3.up * 0.55f, 0.72f, 1.1f, _marbleAccent);
        AddCylinder("Maqam Ibrahim Gold Cage", maqamPos + Vector3.up * 1.45f, 0.58f, 0.85f, _gold);
        AddShape("Maqam Ibrahim Dome", PrimitiveType.Sphere, maqamPos + Vector3.up * 1.98f, new Vector3(0.62f, 0.7f, 0.62f), _gold);
        MaqamIbrahimAnchor = maqamBase.transform;

        // Rayon de securite englobant Kaaba + Hijr Ismail + Maqam Ibrahim pour les pelerins
        KaabaClearanceRadius = 7.4f;
    }

    private void AddBandQuad(string label, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        if (_kaabaOrnamentAlbedo == null)
        {
            AddCube(label, position, new Vector3(scale.x, 0.34f, 0.08f), _gold, rotation);
            return;
        }

        AddTexturedQuad(label, position, rotation, scale, _embroideredBand);
    }

    private void AddTexturedQuad(string label, Vector3 position, Quaternion rotation, Vector3 scale, Material material)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = label;
        quad.transform.SetParent(_generated, false);
        quad.transform.SetPositionAndRotation(position, rotation);
        quad.transform.localScale = scale;
        SetMaterial(quad, material);
        RemoveCollider(quad);
    }

    private void BuildMainEntrance()
    {
        const float gateZ = -20f;
        const float gateRadius = 6.2f;
        const float gateBaseY = 5.3f;

        AddCube("Main entrance left pier", new Vector3(-gateRadius, 4.3f, gateZ), new Vector3(1.35f, 8.6f, 1.3f), _stone);
        AddCube("Main entrance right pier", new Vector3(gateRadius, 4.3f, gateZ), new Vector3(1.35f, 8.6f, 1.3f), _stone);
        AddArch("Grand Haram gate arch", 0f, gateZ, gateBaseY, gateRadius, 16, _stone);
        AddCube("Entrance cornice", new Vector3(0f, 9.65f, gateZ), new Vector3(15f, 0.48f, 1.8f), _stoneShade);
        AddCube("Entrance gold cornice line", new Vector3(0f, 9.92f, gateZ), new Vector3(14f, 0.12f, 1.6f), _gold);
        AddCube("Entrance upper stone lintel", new Vector3(0f, 10.55f, gateZ), new Vector3(13.4f, 0.82f, 1.35f), _stone);
        AddCube("Entrance upper gold moulding", new Vector3(0f, 10.98f, gateZ), new Vector3(14.1f, 0.12f, 1.55f), _gold);
        AddCube("Entrance upper gallery infill", new Vector3(0f, 13.55f, gateZ), new Vector3(14.2f, 5.2f, 1.35f), _stone);
        AddCube("Entrance upper gallery cornice", new Vector3(0f, 16.18f, gateZ), new Vector3(15f, 0.22f, 1.7f), _stoneShade);
        AddCube("Entrance upper gallery gold course", new Vector3(0f, 16.32f, gateZ - 0.87f), new Vector3(14.7f, 0.08f, 0.08f), _gold);

        for (int side = -1; side <= 1; side += 2)
        {
            float windowX = side * 3.65f;
            AddCube("Entrance upper window stone frame", new Vector3(windowX, 13.7f, gateZ - 0.71f), new Vector3(2.45f, 3.3f, 0.12f), _stoneShade);
            AddCube("Entrance upper illuminated window", new Vector3(windowX, 13.7f, gateZ - 0.79f), new Vector3(1.95f, 2.82f, 0.055f), _window);
            AddCube("Entrance upper window sill", new Vector3(windowX, 12.02f, gateZ - 0.83f), new Vector3(2.8f, 0.16f, 0.35f), _gold);
            AddArch("Entrance upper window arch", windowX, gateZ - 0.72f, 15.1f, 1.3f, 8, _stoneShade);
            AddCube("Entrance upper gold medallion", new Vector3(side * 6.05f, 13.7f, gateZ - 0.72f), new Vector3(0.48f, 0.48f, 0.08f), _gold, Quaternion.Euler(0f, 0f, 45f));
            AddLantern(new Vector3(side * 8.5f, 7.5f, gateZ - 0.3f));
        }

        AddCube("Gate left carved panel", new Vector3(-6.2f, 2.35f, gateZ - 0.72f), new Vector3(0.78f, 3.15f, 0.13f), _stoneShade);
        AddCube("Gate right carved panel", new Vector3(6.2f, 2.35f, gateZ - 0.72f), new Vector3(0.78f, 3.15f, 0.13f), _stoneShade);
        AddCube("Gate left illuminated niche", new Vector3(-6.2f, 2.38f, gateZ - 0.81f), new Vector3(0.44f, 2.6f, 0.035f), _lantern);
        AddCube("Gate right illuminated niche", new Vector3(6.2f, 2.38f, gateZ - 0.81f), new Vector3(0.44f, 2.6f, 0.035f), _lantern);

        for (int side = -1; side <= 1; side += 2)
        {
            AddColumn("Main entrance carved border column", new Vector3(side * 7.15f, 0f, gateZ), 0.46f, 8.1f, _stoneShade);
            AddCube("Main entrance gold side moulding", new Vector3(side * 7.15f, 8.2f, gateZ), new Vector3(0.82f, 0.12f, 1.4f), _gold);
        }
    }

    private void BuildArcades()
    {
        float side = courtyardHalfSize - 2f;
        float rear = courtyardDepth * 0.64f;
        float front = -20f;
        float archRadius = 3.25f;
        float baseY = 5.25f;

        BuildHorizontalArcade("Front left arcade", -side, -8f, front, archRadius, baseY);
        BuildHorizontalArcade("Front right arcade", 8f, side, front, archRadius, baseY);
        BuildHorizontalArcade("Rear arcade", -side, side, rear, archRadius, baseY);
        BuildDepthArcade("Left arcade", -side, front, rear, archRadius, baseY);
        BuildDepthArcade("Right arcade", side, front, rear, archRadius, baseY);

        BuildUpperHorizontalGallery("Front upper gallery", -side, -8f, front, 1f, archRadius);
        BuildUpperHorizontalGallery("Front upper gallery", 8f, side, front, 1f, archRadius);
        BuildUpperHorizontalGallery("Rear upper gallery", -side, side, rear, -1f, archRadius);
        BuildUpperDepthGallery("Left upper gallery", -side, front, rear, 1f, archRadius);
        BuildUpperDepthGallery("Right upper gallery", side, front, rear, -1f, archRadius);
    }

    private void BuildHorizontalArcade(string label, float minX, float maxX, float z, float radius, float baseY)
    {
        float width = radius * 2f;
        int spans = Mathf.Max(1, Mathf.FloorToInt((maxX - minX) / width));
        float spacing = (maxX - minX) / spans;

        for (int i = 0; i <= spans; i++)
        {
            float x = minX + i * spacing;
            AddColumn(label + " column", new Vector3(x, 0f, z), 0.52f, 7.8f, _stone);
            AddCube(label + " capital", new Vector3(x, 7.55f, z), new Vector3(1.35f, 0.36f, 1.35f), _stoneShade);
        }

        for (int i = 0; i < spans; i++)
        {
            float centerX = minX + (i + 0.5f) * spacing;
            AddArch(label + " arch", centerX, z, baseY, spacing * 0.5f, 10, _stone);
            AddCube(label + " upper gallery", new Vector3(centerX, 8.55f, z), new Vector3(spacing, 1.1f, 1.15f), _stone);
            AddCube(label + " balcony rail", new Vector3(centerX, 9.18f, z - 0.72f), new Vector3(spacing, 0.18f, 0.16f), _gold);
            AddCube(label + " upper window", new Vector3(centerX, 8.52f, z - 0.6f), new Vector3(0.82f, 0.58f, 0.06f), _window);
            AddArch(label + " upper arch", centerX, z - 0.68f, 8.22f, spacing * 0.25f, 8, _stoneShade);
        }

        AddCube(label + " roof edge", new Vector3((minX + maxX) * 0.5f, 9.4f, z), new Vector3(maxX - minX + 1f, 0.3f, 1.75f), _stone);
        AddCube(label + " gold cornice", new Vector3((minX + maxX) * 0.5f, 9.58f, z), new Vector3(maxX - minX + 1.1f, 0.09f, 1.86f), _gold);
    }

    private void BuildDepthArcade(string label, float x, float minZ, float maxZ, float radius, float baseY)
    {
        float spanWidth = radius * 2f;
        int spans = Mathf.Max(1, Mathf.FloorToInt((maxZ - minZ) / spanWidth));
        float spacing = (maxZ - minZ) / spans;

        for (int i = 0; i <= spans; i++)
        {
            float z = minZ + i * spacing;
            AddColumn(label + " column", new Vector3(x, 0f, z), 0.52f, 7.8f, _stone);
            AddCube(label + " capital", new Vector3(x, 7.55f, z), new Vector3(1.35f, 0.36f, 1.35f), _stoneShade);
        }

        for (int i = 0; i < spans; i++)
        {
            float centerZ = minZ + (i + 0.5f) * spacing;
            AddArch(label + " arch", centerZ, x, baseY, spacing * 0.5f, 10, _stone, true);
            AddCube(label + " upper gallery", new Vector3(x, 8.55f, centerZ), new Vector3(1.15f, 1.1f, spacing), _stone);
            AddCube(label + " balcony rail", new Vector3(x - Mathf.Sign(x) * 0.72f, 9.18f, centerZ), new Vector3(0.16f, 0.18f, spacing), _gold);
            AddCube(label + " upper window", new Vector3(x - Mathf.Sign(x) * 0.6f, 8.52f, centerZ), new Vector3(0.06f, 0.58f, 0.82f), _window);
        }

        AddCube(label + " roof edge", new Vector3(x, 9.4f, (minZ + maxZ) * 0.5f), new Vector3(1.75f, 0.3f, maxZ - minZ + 1f), _stone);
        AddCube(label + " gold cornice", new Vector3(x, 9.58f, (minZ + maxZ) * 0.5f), new Vector3(1.86f, 0.09f, maxZ - minZ + 1.1f), _gold);
    }

    private void BuildUpperHorizontalGallery(
        string label,
        float minX,
        float maxX,
        float z,
        float inwardDirection,
        float archRadius)
    {
        const float baseY = 9.75f;
        const float tierHeight = 6.4f;
        float spanWidth = archRadius * 2f;
        int spans = Mathf.Max(1, Mathf.FloorToInt((maxX - minX) / spanWidth));
        float spacing = (maxX - minX) / spans;
        float wallZ = z - inwardDirection * 0.62f;
        float windowZ = wallZ + inwardDirection * 0.2f;

        AddCube(label + " continuous upper wall", new Vector3((minX + maxX) * 0.5f, baseY + tierHeight * 0.5f, wallZ), new Vector3(maxX - minX + 0.8f, tierHeight, 0.42f), _stone);
        AddCube(label + " lower balcony fascia", new Vector3((minX + maxX) * 0.5f, baseY + 0.25f, z), new Vector3(maxX - minX + 0.8f, 0.45f, 1.55f), _stoneShade);
        AddCube(label + " balcony gold rule", new Vector3((minX + maxX) * 0.5f, baseY + 0.51f, z + inwardDirection * 0.76f), new Vector3(maxX - minX + 0.95f, 0.085f, 0.09f), _gold);

        for (int i = 0; i <= spans; i++)
        {
            float x = minX + i * spacing;
            AddColumn(label + " marble pier", new Vector3(x, baseY + 0.48f, z), 0.62f, tierHeight - 0.35f, _stone);
            AddCube(label + " pier capital", new Vector3(x, baseY + tierHeight - 0.04f, z), new Vector3(1.42f, 0.34f, 1.35f), _stoneShade);
        }

        for (int i = 0; i < spans; i++)
        {
            float centerX = minX + (i + 0.5f) * spacing;
            float windowWidth = Mathf.Max(0.8f, spacing - 1.6f);
            float windowHeight = 3.7f;
            float windowY = baseY + 2.65f;

            AddArch(label + " upper stone arch", centerX, z, baseY + 4.15f, Mathf.Min(archRadius * 0.78f, spacing * 0.38f), 10, _stoneShade);
            AddCube(label + " deep-set window frame", new Vector3(centerX, windowY, windowZ), new Vector3(windowWidth + 0.34f, windowHeight + 0.3f, 0.12f), _stoneShade);
            AddCube(label + " warm upper window", new Vector3(centerX, windowY, windowZ + inwardDirection * 0.08f), new Vector3(windowWidth, windowHeight, 0.055f), _window);
            AddCube(label + " window sill", new Vector3(centerX, windowY - windowHeight * 0.5f - 0.12f, z + inwardDirection * 0.72f), new Vector3(windowWidth + 0.5f, 0.16f, 0.45f), _gold);
            AddCube(label + " spandrel ornament", new Vector3(centerX, baseY + tierHeight - 0.52f, z + inwardDirection * 0.68f), new Vector3(0.44f, 0.44f, 0.12f), _gold, Quaternion.Euler(0f, 0f, 45f));
        }

        float topY = baseY + tierHeight;
        AddCube(label + " upper roof cornice", new Vector3((minX + maxX) * 0.5f, topY + 0.2f, z), new Vector3(maxX - minX + 1.3f, 0.38f, 1.9f), _stoneShade);
        AddCube(label + " upper gold cornice", new Vector3((minX + maxX) * 0.5f, topY + 0.42f, z), new Vector3(maxX - minX + 1.45f, 0.1f, 2f), _gold);
        AddCube(label + " parapet wall", new Vector3((minX + maxX) * 0.5f, topY + 1.1f, z), new Vector3(maxX - minX + 0.8f, 1f, 1.25f), _stone);
        AddCube(label + " parapet capstone", new Vector3((minX + maxX) * 0.5f, topY + 1.62f, z), new Vector3(maxX - minX + 1f, 0.12f, 1.45f), _stoneShade);
    }

    private void BuildUpperDepthGallery(
        string label,
        float x,
        float minZ,
        float maxZ,
        float inwardDirection,
        float archRadius)
    {
        const float baseY = 9.75f;
        const float tierHeight = 6.4f;
        float spanWidth = archRadius * 2f;
        int spans = Mathf.Max(1, Mathf.FloorToInt((maxZ - minZ) / spanWidth));
        float spacing = (maxZ - minZ) / spans;
        float wallX = x - inwardDirection * 0.62f;
        float windowX = wallX + inwardDirection * 0.2f;

        AddCube(label + " continuous upper wall", new Vector3(wallX, baseY + tierHeight * 0.5f, (minZ + maxZ) * 0.5f), new Vector3(0.42f, tierHeight, maxZ - minZ + 0.8f), _stone);
        AddCube(label + " lower balcony fascia", new Vector3(x, baseY + 0.25f, (minZ + maxZ) * 0.5f), new Vector3(1.55f, 0.45f, maxZ - minZ + 0.8f), _stoneShade);
        AddCube(label + " balcony gold rule", new Vector3(x + inwardDirection * 0.76f, baseY + 0.51f, (minZ + maxZ) * 0.5f), new Vector3(0.09f, 0.085f, maxZ - minZ + 0.95f), _gold);

        for (int i = 0; i <= spans; i++)
        {
            float z = minZ + i * spacing;
            AddColumn(label + " marble pier", new Vector3(x, baseY + 0.48f, z), 0.62f, tierHeight - 0.35f, _stone);
            AddCube(label + " pier capital", new Vector3(x, baseY + tierHeight - 0.04f, z), new Vector3(1.35f, 0.34f, 1.42f), _stoneShade);
        }

        for (int i = 0; i < spans; i++)
        {
            float centerZ = minZ + (i + 0.5f) * spacing;
            float windowWidth = Mathf.Max(0.8f, spacing - 1.6f);
            float windowHeight = 3.7f;
            float windowY = baseY + 2.65f;

            AddArch(label + " upper stone arch", centerZ, x, baseY + 4.15f, Mathf.Min(archRadius * 0.78f, spacing * 0.38f), 10, _stone, true);
            AddCube(label + " deep-set window frame", new Vector3(windowX, windowY, centerZ), new Vector3(0.12f, windowHeight + 0.3f, windowWidth + 0.34f), _stoneShade);
            AddCube(label + " warm upper window", new Vector3(windowX + inwardDirection * 0.08f, windowY, centerZ), new Vector3(0.055f, windowHeight, windowWidth), _window);
            AddCube(label + " window sill", new Vector3(x + inwardDirection * 0.72f, windowY - windowHeight * 0.5f - 0.12f, centerZ), new Vector3(0.45f, 0.16f, windowWidth + 0.5f), _gold);
            AddCube(label + " spandrel ornament", new Vector3(x + inwardDirection * 0.68f, baseY + tierHeight - 0.52f, centerZ), new Vector3(0.12f, 0.44f, 0.44f), _gold, Quaternion.Euler(0f, 45f, 0f));
        }

        float topY = baseY + tierHeight;
        AddCube(label + " upper roof cornice", new Vector3(x, topY + 0.2f, (minZ + maxZ) * 0.5f), new Vector3(1.9f, 0.38f, maxZ - minZ + 1.3f), _stoneShade);
        AddCube(label + " upper gold cornice", new Vector3(x, topY + 0.42f, (minZ + maxZ) * 0.5f), new Vector3(2f, 0.1f, maxZ - minZ + 1.45f), _gold);
        AddCube(label + " parapet wall", new Vector3(x, topY + 1.1f, (minZ + maxZ) * 0.5f), new Vector3(1.25f, 1f, maxZ - minZ + 0.8f), _stone);
        AddCube(label + " parapet capstone", new Vector3(x, topY + 1.62f, (minZ + maxZ) * 0.5f), new Vector3(1.45f, 0.12f, maxZ - minZ + 1f), _stoneShade);
    }

    private void BuildCourtyardDetails()
    {
        float front = -20f;
        float rear = courtyardDepth * 0.64f;
        float side = courtyardHalfSize - 2f;

        for (int i = -2; i <= 2; i++)
        {
            float x = i * 5.2f;
            if (Mathf.Abs(x) < 7f)
            {
                continue;
            }

            AddCube("Front arcade lower carved panel", new Vector3(x, 3.35f, front - 0.34f), new Vector3(2.5f, 3.1f, 0.12f), _stoneShade);
            AddCube("Front arcade carved inset", new Vector3(x, 3.35f, front - 0.42f), new Vector3(2.08f, 2.64f, 0.055f), _stone);
            AddCube("Front arcade gold medallion", new Vector3(x, 3.35f, front - 0.48f), new Vector3(0.56f, 0.56f, 0.055f), _gold, Quaternion.Euler(0f, 0f, 45f));
        }

        AddCube("Rear arcade lower dado", new Vector3(0f, 1.8f, rear + 0.38f), new Vector3(side * 2f, 3.6f, 0.32f), _stoneShade);
        AddCube("Rear arcade dado gold course", new Vector3(0f, 3.66f, rear + 0.39f), new Vector3(side * 2f + 0.3f, 0.12f, 0.42f), _gold);

        for (int sign = -1; sign <= 1; sign += 2)
        {
            float x = sign * side;
            AddCube("Side arcade lower dado", new Vector3(x + sign * 0.38f, 1.8f, (front + rear) * 0.5f), new Vector3(0.32f, 3.6f, rear - front), _stoneShade);
            AddCube("Side arcade dado gold course", new Vector3(x + sign * 0.39f, 3.66f, (front + rear) * 0.5f), new Vector3(0.42f, 0.12f, rear - front + 0.3f), _gold);
        }

        AddCube("Entrance courtyard threshold", new Vector3(0f, 0.08f, front - 1.7f), new Vector3(16f, 0.16f, 2.5f), _stone);
        AddCube("Entrance threshold gold inlay", new Vector3(0f, 0.17f, front - 1.7f), new Vector3(13.5f, 0.045f, 0.11f), _gold);
    }

    private void BuildMinarets()
    {
        float[] xPositions = { -courtyardHalfSize + 1.5f, courtyardHalfSize - 1.5f };
        float[] zPositions = { -15f, courtyardDepth * 0.64f };

        for (int i = 0; i < xPositions.Length; i++)
        {
            for (int j = 0; j < zPositions.Length; j++)
            {
                BuildMinaret(new Vector3(xPositions[i], 0f, zPositions[j]), i * 2 + j);
            }
        }
    }

    private void BuildMinaret(Vector3 position, int index)
    {
        string prefix = "Illuminated minaret " + index;
        AddCylinder(prefix + " lower base", position + Vector3.up * 1.5f, 2.2f, 3f, _stoneShade);
        AddCylinder(prefix + " tower", position + Vector3.up * 12f, 1.35f, 20f, _stone);
        AddCylinder(prefix + " upper gallery", position + Vector3.up * 20.5f, 1.9f, 0.55f, _gold);
        AddCylinder(prefix + " lantern level", position + Vector3.up * 22.4f, 1.25f, 3.0f, _window);
        AddCylinder(prefix + " upper balcony", position + Vector3.up * 24.1f, 2.0f, 0.45f, _gold);
        AddShape(prefix + " dome", PrimitiveType.Sphere, position + Vector3.up * 25.4f, new Vector3(1.55f, 2.2f, 1.55f), _minaretDome);
        AddCylinder(prefix + " spire", position + Vector3.up * 28.0f, 0.35f, 4.2f, _gold);
        AddShape(prefix + " crescent finial", PrimitiveType.Sphere, position + Vector3.up * 30.3f, Vector3.one * 0.52f, _gold);
    }

    private void BuildLanterns()
    {
        float side = courtyardHalfSize - 2f;

        for (float x = -side + 4f; x < side; x += 8f)
        {
            if (Mathf.Abs(x) < 8f)
            {
                continue;
            }

            AddLantern(new Vector3(x, 7.4f, -19f));
            AddLantern(new Vector3(x, 7.4f, courtyardDepth * 0.64f));
        }

        for (float z = -12f; z < courtyardDepth * 0.64f; z += 9f)
        {
            AddLantern(new Vector3(-side, 7.4f, z));
            AddLantern(new Vector3(side, 7.4f, z));
        }
    }

    private void AddLantern(Vector3 position)
    {
        AddShape("Warm Haram hanging lantern", PrimitiveType.Sphere, position, Vector3.one * 0.36f, _lantern);
        AddCylinder("Lantern short chain", position + Vector3.up * 0.36f, 0.045f, 0.6f, _gold);
    }

    private void BuildSkylineAndClockTower()
    {
        // Abraj Al-Bait (Tour de l'Horloge de La Mecque) a l'arriere-plan comme Photo 4
        Vector3 towerBase = new Vector3(0f, 0f, courtyardDepth * 0.85f + 16f);
        AddCube("Abraj Podium", towerBase + Vector3.up * 12f, new Vector3(54f, 24f, 18f), _stoneShade);

        float[] wingOffsets = { -20f, -10f, 10f, 20f };
        float[] wingHeights = { 42f, 52f, 52f, 42f };
        for (int i = 0; i < wingOffsets.Length; i++)
        {
            float h = wingHeights[i];
            Vector3 pos = towerBase + new Vector3(wingOffsets[i], h * 0.5f, 2f);
            AddCube("Abraj Wing Tower " + i, pos, new Vector3(8.5f, h, 9f), _clockTowerDark);
            for (float y = 14f; y < h - 4f; y += 5f)
            {
                AddCube("Abraj Wing Window", new Vector3(pos.x, y, pos.z - 4.55f), new Vector3(6.6f, 0.95f, 0.08f), _window);
            }
        }

        AddCube("Clock Tower Shaft", towerBase + Vector3.up * 38f, new Vector3(12f, 76f, 12f), _clockTowerDark);
        AddCube("Clock Tower Crown", towerBase + Vector3.up * 79f, new Vector3(13.2f, 6f, 13.2f), _stoneShade);
        AddCube("Clock Face South", towerBase + new Vector3(0f, 68f, -6.15f), new Vector3(8.4f, 8.4f, 0.2f), _clockFaceGreen);
        AddCube("Clock Allah Banner", towerBase + new Vector3(0f, 73.6f, -6.18f), new Vector3(9.0f, 1.5f, 0.2f), _clockFaceGreen);
        AddCylinder("Clock Tower Spire Base", towerBase + Vector3.up * 86f, 5.2f, 8f, _clockTowerDark);
        AddCylinder("Clock Tower Gold Spire", towerBase + Vector3.up * 95f, 1.2f, 12f, _gold);
        AddShape("Clock Tower Crescent", PrimitiveType.Sphere, towerBase + Vector3.up * 102f, Vector3.one * 1.9f, _gold);
    }

    private static void ConfigureWarmLighting()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.95f, 0.80f, 0.62f);
        RenderSettings.ambientEquatorColor = new Color(0.78f, 0.68f, 0.58f);
        RenderSettings.ambientGroundColor = new Color(0.42f, 0.38f, 0.34f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.90f, 0.74f, 0.55f);
        RenderSettings.fogDensity = 0.0022f;

        Light sun = RenderSettings.sun;
        if (sun == null)
        {
            Light[] lights = FindObjectsByType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional)
                {
                    sun = lights[i];
                    break;
                }
            }
        }

        if (sun != null)
        {
            sun.color = new Color(1f, 0.92f, 0.78f);
            sun.intensity = 1.55f;
        }
    }

    private Texture2D CreateMarbleTexture()
    {
        const int resolution = 128;
        Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.RGB24, false)
        {
            name = "Procedural Haram marble veins",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 4
        };
        Color[] pixels = new Color[resolution * resolution];

        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float u = x / (float)resolution;
                float v = y / (float)resolution;
                float grain = Mathf.PerlinNoise(u * 7f, v * 7f);
                float distortion = Mathf.PerlinNoise(u * 4f, v * 4f) * 0.08f;
                float vein = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin((u * 0.75f + v * 0.24f + distortion) * 70f)), 14f);
                float brightness = Mathf.Clamp01(0.90f + grain * 0.09f - vein * 0.20f);
                pixels[y * resolution + x] = new Color(brightness, brightness, brightness, 1f);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, false);
        _runtimeTextures.Add(texture);
        return texture;
    }

    private Texture2D CreateKiswahTexture()
    {
        const int resolution = 64;
        Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.RGB24, false)
        {
            name = "Procedural Kiswah woven fabric",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 4
        };
        Color[] pixels = new Color[resolution * resolution];

        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float weave = ((x % 8 == 0) ? 0.045f : 0f) + ((y % 8 == 0) ? 0.035f : 0f);
                float grain = Mathf.PerlinNoise(x * 0.12f, y * 0.12f) * 0.035f;
                float brightness = Mathf.Clamp(0.8f + grain - weave, 0.68f, 0.86f);
                pixels[y * resolution + x] = new Color(brightness, brightness, brightness, 1f);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, false);
        _runtimeTextures.Add(texture);
        return texture;
    }

    private void AddArch(
        string label,
        float horizontalCenter,
        float depth,
        float baseY,
        float radius,
        int segments,
        Material material,
        bool alongDepth = false)
    {
        float segmentAngle = Mathf.PI / segments;

        for (int i = 0; i < segments; i++)
        {
            float startAngle = i * segmentAngle;
            float angle = startAngle + segmentAngle * 0.5f;
            Vector3 position;

            if (alongDepth)
            {
                position = new Vector3(
                    depth,
                    baseY + Mathf.Sin(angle) * radius,
                    horizontalCenter + Mathf.Cos(angle) * radius);
            }
            else
            {
                position = new Vector3(
                    horizontalCenter + Mathf.Cos(angle) * radius,
                    baseY + Mathf.Sin(angle) * radius,
                    depth);
            }

            float length = radius * segmentAngle * 1.12f;
            float angleDegrees = 90f + angle * Mathf.Rad2Deg;
            Quaternion rotation = Quaternion.Euler(0f, alongDepth ? 90f : 0f, angleDegrees);
            AddCube(label, position, new Vector3(length, 0.38f, 0.52f), material, rotation);
        }
    }

    private void AddColumn(string label, Vector3 basePosition, float radius, float height, Material material)
    {
        AddCylinder(label, basePosition + Vector3.up * (height * 0.5f), radius, height, material);
        AddCylinder(label + " gold collar", basePosition + Vector3.up * (height - 0.15f), radius * 1.18f, 0.18f, _gold);
        AddCube(label + " square base", basePosition + Vector3.up * 0.22f, Vector3.one * (radius * 2.35f), _stoneShade);
    }

    private GameObject AddCube(string label, Vector3 position, Vector3 scale, Material material, Quaternion rotation = default)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = label;
        part.transform.SetParent(_generated, false);
        part.transform.SetPositionAndRotation(position, rotation == default ? Quaternion.identity : rotation);
        part.transform.localScale = scale;
        SetMaterial(part, material);
        RemoveCollider(part);
        return part;
    }

    private GameObject AddCylinder(string label, Vector3 position, float diameter, float height, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        part.name = label;
        part.transform.SetParent(_generated, false);
        part.transform.position = position;
        part.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
        SetMaterial(part, material);
        RemoveCollider(part);
        return part;
    }

    private GameObject AddShape(string label, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = label;
        part.transform.SetParent(_generated, false);
        part.transform.position = position;
        part.transform.localScale = scale;
        SetMaterial(part, material);
        RemoveCollider(part);
        return part;
    }

    private Material CreateMaterial(string label, Color color, float smoothness)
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
            name = label,
            enableInstancing = true,
            color = color
        };

        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        if (material.HasProperty("_Smoothness"))
        {
            material.SetFloat("_Smoothness", smoothness);
        }

        _runtimeMaterials.Add(material);
        return material;
    }

    private static void SetMaterialTexture(Material material, Texture2D texture, Vector2 tiling)
    {
        if (material == null || texture == null)
        {
            return;
        }

        string prop = material.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
        if (material.HasProperty(prop))
        {
            material.SetTexture(prop, texture);
            material.SetTextureScale(prop, tiling);
        }
    }

    private static void SetMetallic(Material material, float metallic)
    {
        if (material != null && material.HasProperty("_Metallic"))
        {
            material.SetFloat("_Metallic", metallic);
        }
    }

    private static void EnableAlphaClip(Material material, float cutoff)
    {
        if (material == null)
        {
            return;
        }

        if (material.HasProperty("_AlphaClip"))
        {
            material.SetFloat("_AlphaClip", 1f);
            material.EnableKeyword("_ALPHATEST_ON");
        }

        if (material.HasProperty("_Cutoff"))
        {
            material.SetFloat("_Cutoff", cutoff);
        }
    }

    private static void SetEmission(Material material, Color color, float intensity)
    {
        if (material == null || !material.HasProperty("_EmissionColor"))
        {
            return;
        }

        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", color * intensity);
    }

    private static void SetMaterial(GameObject part, Material material)
    {
        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer != null && material != null)
        {
            renderer.sharedMaterial = material;
        }
    }

    private static void RemoveCollider(GameObject part)
    {
        Collider col = part.GetComponent<Collider>();
        if (col != null)
        {
            DestroyUnityObject(col);
        }
    }

    private static void DestroyUnityObject(UnityEngine.Object obj)
    {
        if (obj == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(obj);
        }
        else
        {
            DestroyImmediate(obj);
        }
    }
}
