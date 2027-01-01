using System;
using System.Collections.Generic;
using System.Linq;
using Hajj.Tawaf;
using HajjVR.XR;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace Hajj.Editor
{
    /// <summary>
    /// Menu Editor organise dans Tools > Hajj Tawaf (modele modulaire identique a Tools > Sa'i)
    /// permettant de travailler dans une scene XR dediee (HajjTawaf_XR.unity) plutot que
    /// dans SampleScene ou les scenes de demo AR/VR de Unity.
    /// </summary>
    public static class HajjTawafMenuTools
    {
        public const string SourceScenePath = "Assets/Scenes/SampleScene.unity";
        public const string XrScenePath = "Assets/Scenes/HajjTawaf_XR.unity";

        [MenuItem("Tools/Hajj Tawaf/Open XR Scene (HajjTawaf_XR)", false, 1)]
        public static void OpenOrCreateXrScene()
        {
            if (GuardPlayMode())
            {
                return;
            }

            if (!System.IO.File.Exists(XrScenePath))
            {
                CreateXrSceneFromSample();
                return;
            }

            EditorSceneManager.OpenScene(XrScenePath, OpenSceneMode.Single);
            RegisterXrSceneFirstInBuildSettings();
            Debug.Log($"[Hajj Tawaf] Scene XR ouverte : {XrScenePath}");
        }

        [MenuItem("Tools/Hajj Tawaf/Build Realistic Masjid Courtyard", false, 10)]
        public static void BuildRealisticMasjidCourtyard()
        {
            if (GuardPlayMode())
            {
                return;
            }

            HajjCourtyardEnvironment courtyard = UnityEngine.Object.FindAnyObjectByType<HajjCourtyardEnvironment>(FindObjectsInactive.Include);
            if (courtyard == null)
            {
                Debug.LogWarning("[Hajj Tawaf] HajjCourtyardEnvironment introuvable dans la scene active. Ouvrez d'abord HajjTawaf_XR.");
                return;
            }

            courtyard.BuildCourtyardInEditor();
            EditorUtility.SetDirty(courtyard);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("[Hajj Tawaf] Cour du Masjid al-Haram, station Wudu, zone de priere et reperes construits.");
        }

        [MenuItem("Tools/Hajj Tawaf/Set Up Player and Lap Counter", false, 20)]
        public static void SetUpPlayerAndLapCounter()
        {
            if (GuardPlayMode())
            {
                return;
            }

            HajarAlAswadTrigger trigger = UnityEngine.Object.FindAnyObjectByType<HajarAlAswadTrigger>(FindObjectsInactive.Include);
            if (trigger != null)
            {
                trigger.SetTargetLaps(1);
                EditorUtility.SetDirty(trigger);
            }

            HajjTawafDemo demo = UnityEngine.Object.FindAnyObjectByType<HajjTawafDemo>(FindObjectsInactive.Include);
            if (demo != null)
            {
                SerializedObject so = new SerializedObject(demo);
                SerializedProperty lapsProp = so.FindProperty("tawafLaps");
                if (lapsProp != null)
                {
                    lapsProp.intValue = 1;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                EditorUtility.SetDirty(demo);
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("[Hajj Tawaf] Joueur et compteur de tours configures (1 tour).");
        }

        [MenuItem("Tools/Hajj Tawaf/Set Up VR", false, 30)]
        public static void SetUpVrMode()
        {
            if (GuardPlayMode())
            {
                return;
            }

            HajjXRProjectSetup.BuildCompleteProjectStructure();
            CreateXrSceneFromSample();
            ApplyModeInActiveScene(useVrMode: true);
            Debug.Log("[Hajj Tawaf] Mode VR configure et enregistre dans Assets/Scenes/HajjTawaf_XR.unity.");
        }

        [MenuItem("Tools/Hajj Tawaf/Use Desktop Player (no VR)", false, 40)]
        public static void UseDesktopPlayerNoVr()
        {
            if (GuardPlayMode())
            {
                return;
            }

            ApplyModeInActiveScene(useVrMode: false);
            Debug.Log("[Hajj Tawaf] Mode Bureau (sans VR) active dans la scene courante.");
        }

        [MenuItem("Tools/Hajj Tawaf/Validate XR Setup", false, 60)]
        public static void ValidateXrSetup()
        {
            Scene active = SceneManager.GetActiveScene();
            List<string> checks = new List<string>();

            XROrigin origin = UnityEngine.Object.FindAnyObjectByType<XROrigin>(FindObjectsInactive.Include);
            checks.Add(origin != null
                ? $"OK - XR Origin : {origin.name} (Scale={origin.transform.localScale}, Mode={origin.RequestedTrackingOriginMode})"
                : "MANQUANT - XR Origin (XR Rig)");

            Camera[] activeCams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude)
                .Where(c => c.enabled && c.gameObject.activeInHierarchy).ToArray();
            checks.Add($"Cameras actives : {activeCams.Length} (attendu : 1)");

            AudioListener[] activeListeners = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude)
                .Where(l => l.enabled && l.gameObject.activeInHierarchy).ToArray();
            checks.Add($"AudioListeners actifs : {activeListeners.Length} (attendu : 1)");

            ControllerHandAnimator[] hands = UnityEngine.Object.FindObjectsByType<ControllerHandAnimator>(FindObjectsInactive.Include);
            checks.Add($"Mains 3D animees (ControllerHandAnimator) : {hands.Length} (attendu : 2)");

            RitualSocketSlot[] sockets = UnityEngine.Object.FindObjectsByType<RitualSocketSlot>(FindObjectsInactive.Include);
            checks.Add($"Sockets (RitualSocketSlot) : {sockets.Length} (attendu : 4)");

            GrabLogger[] loggers = UnityEngine.Object.FindObjectsByType<GrabLogger>(FindObjectsInactive.Include);
            checks.Add($"GrabLogger : {loggers.Length} (attendu : 13 : 4 jetons + DuaBook + 8 sacs poubelle)");

            GarbageCleanupManager cleanupMgr = UnityEngine.Object.FindAnyObjectByType<GarbageCleanupManager>(FindObjectsInactive.Include);
            checks.Add(cleanupMgr != null ? "OK - GarbageCleanupManager (compteur de dechets) present" : "MANQUANT - GarbageCleanupManager");

            GarbageBinReceiver bin = UnityEngine.Object.FindAnyObjectByType<GarbageBinReceiver>(FindObjectsInactive.Include);
            checks.Add(bin != null ? "OK - GarbageCan / GarbageBinReceiver (poubelle) presente" : "MANQUANT - GarbageBinReceiver");

            GarbageItem[] items = UnityEngine.Object.FindObjectsByType<GarbageItem>(FindObjectsInactive.Include);
            checks.Add($"Dechets (GarbageItem) : {items.Length} (attendu : 8)");

            AssemblyStatus status = UnityEngine.Object.FindAnyObjectByType<AssemblyStatus>(FindObjectsInactive.Include);
            checks.Add(status != null ? "OK - AssemblyStatus / ValidationAssemblage present" : "MANQUANT - AssemblyStatus");

            TeleportationArea tpArea = UnityEngine.Object.FindAnyObjectByType<TeleportationArea>(FindObjectsInactive.Include);
            checks.Add(tpArea != null
                ? $"OK - TeleportationArea (Mask={tpArea.interactionLayers.value}, Trigger={tpArea.teleportTrigger})"
                : "MANQUANT - TeleportationArea");

            DynamicMoveProvider dynMove = UnityEngine.Object.FindAnyObjectByType<DynamicMoveProvider>(FindObjectsInactive.Include);
            checks.Add(dynMove != null
                ? $"OK - DynamicMoveProvider (Speed={dynMove.moveSpeed}, Strafe={dynMove.enableStrafe}, Fly={dynMove.enableFly})"
                : "MANQUANT - DynamicMoveProvider");

            SnapTurnProvider snap = UnityEngine.Object.FindAnyObjectByType<SnapTurnProvider>(FindObjectsInactive.Include);
            checks.Add(snap != null
                ? $"OK - SnapTurnProvider (Enabled={snap.enabled}, Angle={snap.turnAmount}, Debounce={snap.debounceTime}, TurnAround={snap.enableTurnAround})"
                : "MANQUANT - SnapTurnProvider");

            UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRInteractionSimulator simComp =
                UnityEngine.Object.FindAnyObjectByType<UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRInteractionSimulator>(FindObjectsInactive.Include);
            checks.Add(simComp != null
                ? $"OK - XRInteractionSimulator actif sur '{simComp.gameObject.name}'"
                : "MANQUANT - Composant XRInteractionSimulator (le prefab UI seul ne suffit pas !)");

            Debug.Log($"[Hajj Tawaf - Audit XR ({active.name})]\n" + string.Join("\n", checks));
        }

        private static void CreateXrSceneFromSample()
        {
            if (!System.IO.File.Exists(SourceScenePath))
            {
                Debug.LogError($"[Hajj Tawaf] Scene source introuvable : {SourceScenePath}");
                return;
            }

            if (System.IO.File.Exists(XrScenePath))
            {
                AssetDatabase.DeleteAsset(XrScenePath);
            }

            bool copied = AssetDatabase.CopyAsset(SourceScenePath, XrScenePath);
            if (!copied)
            {
                Debug.LogError($"[Hajj Tawaf] Impossible de copier {SourceScenePath} vers {XrScenePath}.");
                return;
            }

            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(XrScenePath, OpenSceneMode.Single);
            RegisterXrSceneFirstInBuildSettings();
            Debug.Log($"[Hajj Tawaf] Scene XR creee et ouverte : {XrScenePath}");
        }

        private static void RegisterXrSceneFirstInBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes
                .Where(s => s.path != XrScenePath)
                .ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(XrScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void ApplyModeInActiveScene(bool useVrMode)
        {
            XRModeManager modeManager = UnityEngine.Object.FindAnyObjectByType<XRModeManager>(FindObjectsInactive.Include);
            if (modeManager != null)
            {
                SerializedObject modeSo = new SerializedObject(modeManager);
                SerializedProperty forceProp = modeSo.FindProperty("activateXrOriginIfConfiguredWhenForced");
                if (forceProp != null)
                {
                    forceProp.boolValue = useVrMode;
                    modeSo.ApplyModifiedPropertiesWithoutUndo();
                }

                modeManager.SetMode(useVrMode);
                EditorUtility.SetDirty(modeManager);
            }

            HajjTawafDemo demo = UnityEngine.Object.FindAnyObjectByType<HajjTawafDemo>(FindObjectsInactive.Include);
            if (demo != null)
            {
                SerializedObject demoSo = new SerializedObject(demo);
                SerializedProperty desktopProp = demoSo.FindProperty("startInDesktopMode");
                if (desktopProp != null)
                {
                    desktopProp.boolValue = !useVrMode;
                    demoSo.ApplyModifiedPropertiesWithoutUndo();
                }

                EditorUtility.SetDirty(demo);
            }

            Scene active = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
        }

        private static bool GuardPlayMode()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog(
                    "Hajj Tawaf XR",
                    "Quittez d'abord le mode Play (bouton Stop) avant de lancer cet outil.",
                    "OK");
                return true;
            }

            return false;
        }
    }
}
