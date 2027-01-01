using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public sealed class HajjRuntimeNavigation : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float agentRadius = 0.32f;
    [SerializeField, Min(0.5f)] private float agentHeight = 1.8f;
    [SerializeField, Min(0f)] private float agentClimb = 0.35f;
    [SerializeField, Min(0.1f)] private float sampleDistance = 3f;

    private NavMeshDataInstance _navMeshInstance;
    private NavMeshObstacle _kaabaObstacle;
    private int _agentTypeId;
    private bool _hasNavigation;

    public bool HasNavigation => _hasNavigation;

    public bool BuildCourtyardNavigation(Transform floor, Transform kaaba)
    {
        if (floor == null || kaaba == null)
        {
            Debug.LogError("HajjRuntimeNavigation : assignez le sol et la Kaaba.", this);
            return false;
        }

        Renderer floorRenderer = floor.GetComponent<Renderer>();
        if (floorRenderer == null)
        {
            Debug.LogError("HajjRuntimeNavigation : le sol doit avoir un Renderer.", floor);
            return false;
        }

        BoxCollider floorCollider = floor.GetComponent<BoxCollider>();
        if (floorCollider == null)
        {
            floorCollider = floor.gameObject.AddComponent<BoxCollider>();
        }

        floorCollider.center = Vector3.zero;
        floorCollider.size = Vector3.one;
        floorCollider.isTrigger = false;

        NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
        if (settings.agentTypeID < 0)
        {
            Debug.LogError("HajjRuntimeNavigation : aucun type d'agent NavMesh par defaut n'est disponible.", this);
            return false;
        }

        settings.agentRadius = agentRadius;
        settings.agentHeight = agentHeight;
        settings.agentClimb = agentClimb;

        Bounds floorBounds = floorRenderer.bounds;
        NavMeshBuildSource floorSource = new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.Box,
            transform = Matrix4x4.TRS(floorBounds.center, Quaternion.identity, Vector3.one),
            size = floorBounds.size,
            area = 0
        };
        Bounds buildBounds = new Bounds(
            floorBounds.center,
            new Vector3(floorBounds.size.x, agentHeight + agentClimb + 4f, floorBounds.size.z));

        NavMeshData data = NavMeshBuilder.BuildNavMeshData(
            settings,
            new List<NavMeshBuildSource> { floorSource },
            buildBounds,
            Vector3.zero,
            Quaternion.identity);
        if (data == null)
        {
            Debug.LogError("HajjRuntimeNavigation : Unity n'a pas pu construire le NavMesh de la cour.", this);
            return false;
        }

        if (_navMeshInstance.valid)
        {
            _navMeshInstance.Remove();
        }

        _navMeshInstance = NavMesh.AddNavMeshData(data);
        if (!_navMeshInstance.valid)
        {
            Debug.LogError("HajjRuntimeNavigation : impossible d'enregistrer le NavMesh de la cour.", this);
            return false;
        }

        _agentTypeId = settings.agentTypeID;
        _hasNavigation = true;
        ConfigureKaabaObstacle(kaaba);
        return true;
    }

    public bool ConfigureManager(Transform manager, out NavMeshAgent agent, out CharacterController characterController)
    {
        agent = null;
        characterController = null;
        if (!_hasNavigation || manager == null)
        {
            Debug.LogError("HajjRuntimeNavigation : construisez le NavMesh et assignez le Manager avant de le configurer.", this);
            return false;
        }

        agent = manager.GetComponent<NavMeshAgent>();
        if (agent == null)
        {
            agent = manager.gameObject.AddComponent<NavMeshAgent>();
        }

        if (agent.enabled)
        {
            agent.enabled = false;
        }

        agent.agentTypeID = _agentTypeId;
        agent.radius = agentRadius;
        agent.height = agentHeight;
        agent.speed = 3f;
        agent.angularSpeed = 180f;
        agent.acceleration = 12f;
        agent.stoppingDistance = 0.12f;
        agent.autoBraking = true;
        agent.updatePosition = false;
        agent.updateRotation = false;

        characterController = manager.GetComponent<CharacterController>();
        if (characterController == null)
        {
            characterController = manager.gameObject.AddComponent<CharacterController>();
        }

        characterController.height = agentHeight;
        characterController.radius = agentRadius;
        characterController.center = Vector3.up * (agentHeight * 0.5f);
        characterController.slopeLimit = 45f;
        characterController.stepOffset = agentClimb;
        characterController.skinWidth = 0.04f;

        if (!NavMesh.SamplePosition(manager.position, out NavMeshHit hit, sampleDistance, agent.areaMask))
        {
            Debug.LogError("HajjRuntimeNavigation : le Manager commence hors du NavMesh.", manager);
            return false;
        }

        manager.position = hit.position;
        if (!agent.enabled)
        {
            agent.enabled = true;
        }

        if (!agent.Warp(hit.position))
        {
            Debug.LogError("HajjRuntimeNavigation : impossible de placer le Manager sur le NavMesh.", manager);
            return false;
        }

        agent.isStopped = false;
        agent.nextPosition = hit.position;
        return true;
    }

    private void ConfigureKaabaObstacle(Transform kaaba)
    {
        HajjCourtyardEnvironment courtyard = FindAnyObjectByType<HajjCourtyardEnvironment>();
        bool hasImportedMasjid = courtyard != null && courtyard.UsingImportedMasjid;
        bool isDressedKaaba =
            hasImportedMasjid ||
            kaaba.localScale == Vector3.one ||
            GameObject.Find("Kaaba complete closed kiswah body") != null;

        Vector3 colliderSize = hasImportedMasjid
            ? courtyard.KaabaColliderSize
            : isDressedKaaba ? new Vector3(7.6f, 7.6f, 7.6f) : Vector3.one;
        float targetCenterY = hasImportedMasjid ? colliderSize.y * 0.5f : 3.8f;
        float floorRelativeCenterY = isDressedKaaba ? (targetCenterY - kaaba.position.y) : 0f;

        BoxCollider kaabaCollider = kaaba.GetComponent<BoxCollider>();
        if (kaabaCollider == null)
        {
            kaabaCollider = kaaba.gameObject.AddComponent<BoxCollider>();
        }

        kaabaCollider.center = new Vector3(0f, floorRelativeCenterY, 0f);
        kaabaCollider.size = colliderSize;
        kaabaCollider.isTrigger = false;

        _kaabaObstacle = kaaba.GetComponent<NavMeshObstacle>();
        if (_kaabaObstacle == null)
        {
            _kaabaObstacle = kaaba.gameObject.AddComponent<NavMeshObstacle>();
        }

        _kaabaObstacle.shape = NavMeshObstacleShape.Box;
        // Centre au niveau du sol (y = 0..3m) pour decouper le NavMesh autour du socle et de Hijr Ismail
        _kaabaObstacle.center = hasImportedMasjid
            ? new Vector3(0f, 1.5f - kaaba.position.y, 0f)
            : isDressedKaaba ? new Vector3(-0.8f, 1.5f - kaaba.position.y, 0f) : Vector3.zero;
        _kaabaObstacle.size = hasImportedMasjid
            ? courtyard.KaabaObstacleSize
            : isDressedKaaba ? new Vector3(10.8f, 3.0f, 8.8f) : Vector3.one * 1.08f;
        _kaabaObstacle.carving = true;
        _kaabaObstacle.carveOnlyStationary = true;
    }

    private void OnDestroy()
    {
        if (_navMeshInstance.valid)
        {
            _navMeshInstance.Remove();
        }
    }
}
