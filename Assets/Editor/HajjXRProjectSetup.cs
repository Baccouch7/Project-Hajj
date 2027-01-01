using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hajj.Scenario;
using Hajj.Tawaf;
using Hajj.UI;
using HajjVR.XR;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.PackageManager.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Hajj.Editor
{
    /// <summary>
    /// Assistant Editeur complet pour configurer les packages OpenXR, les samples XRI,
    /// les calques d'interaction dedies, les mains 3D animees (Blend Tree Grip),
    /// les Prefabs Grab/Socket, le Scenario ScriptableObject, l'Animator Humanoid
    /// et la scene SampleScene conforme au cours XR.
    /// </summary>
    public static class HajjXRProjectSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string ScenarioAssetPath = "Assets/ScriptableObjects/HajjScenario_Tawaf.asset";
        private const string AnimatorPath = "Assets/Animations/PilgrimAnimator.controller";
        private const string HandAnimationsDir = "Assets/Animations/Hands";
        private const string WalkingFbxPath = "Assets/Resources/PilgrimModels/Walking.fbx";
        private const string DefaultInputActionsPath = "Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/XRI Default Input Actions.inputactions";
        private const string InteractionLayersAssetPath = "Assets/XRI/Settings/Resources/InteractionLayerSettings.asset";
        private const string OpenXrSettingsAssetPath = "Assets/XR/Settings/OpenXR Package Settings.asset";
        private const int TeleportLayerIndex = 31;

        private static readonly (RitualMilestoneId id, string layerName, int slotIndex, string ar, string fr, float xOffset)[] WorkshopMilestones =
        {
            (RitualMilestoneId.HajarAlAswad, "TokenHajarAlAswad", 1, "الحجر الأسود", "Hajar al-Aswad", -0.8f),
            (RitualMilestoneId.RuknYamani, "TokenRuknYamani", 2, "الركن اليماني", "Rukn Yamani", -0.27f),
            (RitualMilestoneId.MaqamIbrahim, "TokenMaqamIbrahim", 3, "مقام إبراهيم", "Maqam Ibrahim", 0.27f),
            (RitualMilestoneId.HijrIsmail, "TokenHijrIsmail", 4, "حجر إسماعيل", "Hijr Ismail", 0.8f)
        };

        private static readonly Queue<string> PendingPackages = new Queue<string>();
        private static AddRequest _currentAddRequest;

        [InitializeOnLoadMethod]
        private static void EnsureSimulatorConfiguredOnLoad()
        {
            EditorApplication.delayCall += EnableXrInteractionSimulator;
        }

        [MenuItem("Tools/Hajj XR/1. Installer Packages XR (XR Management + OpenXR)", false, 10)]
        public static void InstallXrPackages()
        {
            PendingPackages.Clear();
            PendingPackages.Enqueue("com.unity.xr.management");
            PendingPackages.Enqueue("com.unity.xr.openxr");
            StartNextPackageInstall();
        }

        [MenuItem("Tools/Hajj XR/2. Importer Samples XRI (Starter Assets + Simulator)", false, 20)]
        public static void ImportXriSamples()
        {
            IEnumerable<Sample> samples = Sample.FindByPackage("com.unity.xr.interaction.toolkit", "");
            int imported = 0;

            foreach (Sample sample in samples)
            {
                if (sample.displayName == "Starter Assets" || sample.displayName == "XR Interaction Simulator")
                {
                    if (!sample.isImported)
                    {
                        sample.Import(Sample.ImportOptions.None);
                        imported++;
                        Debug.Log($"[Hajj XR] Sample importe : {sample.displayName}");
                    }
                    else
                    {
                        Debug.Log($"[Hajj XR] Sample deja present : {sample.displayName}");
                    }
                }
            }

            if (imported > 0)
            {
                AssetDatabase.Refresh();
            }

            EnableXrInteractionSimulator();
        }

        private static void EnableXrInteractionSimulator()
        {
            UnityEngine.Object simSettings = AssetDatabase.LoadMainAssetAtPath(
                "Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset");
            if (simSettings == null)
            {
                return;
            }

            GameObject simPrefab = FindSimulatorPrefab();

            SerializedObject so = new SerializedObject(simSettings);
            SerializedProperty autoProp = so.FindProperty("m_AutomaticallyInstantiateSimulatorPrefab");
            SerializedProperty editorOnlyProp = so.FindProperty("m_AutomaticallyInstantiateInEditorOnly");
            SerializedProperty useClassicProp = so.FindProperty("m_UseClassic");
            SerializedProperty prefabProp = so.FindProperty("m_SimulatorPrefab");

            if (autoProp != null)
            {
                autoProp.boolValue = simPrefab != null;
            }

            if (editorOnlyProp != null)
            {
                editorOnlyProp.boolValue = true;
            }

            if (useClassicProp != null)
            {
                useClassicProp.boolValue = false;
            }

            if (prefabProp != null && simPrefab != null)
            {
                prefabProp.objectReferenceValue = simPrefab;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(simSettings);
            AssetDatabase.SaveAssets();
            Debug.Log(simPrefab != null
                ? "[Hajj XR] XR Interaction Simulator active pour le Play Mode Editeur."
                : "[Hajj XR] Prefab XR Interaction Simulator non trouve (relancez l'etape 2 apres rechargement).");
        }

        [MenuItem("Tools/Hajj XR/3. Construire Prefabs, Scenario, Animator et Scene XR", false, 30)]
        public static void BuildCompleteProjectStructure()
        {
            EnsureDirectories();
            EnableXrInteractionSimulator();
            EnsureOpenXrProfilesEnabled();
            Dictionary<RitualMilestoneId, int> tokenLayerBits = EnsureCourseInteractionLayers(out int teleportLayerBit, out int allTokensMask);
            PlayerSettings.runInBackground = true;

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            BuildPilgrimAnimator();
            HajjScenarioSO scenario = BuildOrUpdateScenarioAsset(scene);
            TeleportationArea floorTeleportArea = ConfigureCourtyardAndPath(scene, teleportLayerBit);
            GameObject xrOrigin = ConfigureXrRig(scene, allTokensMask, teleportLayerBit, out XRInteractionManager interactionManager, out TeleportationProvider teleportProvider);

            if (floorTeleportArea != null && teleportProvider != null)
            {
                floorTeleportArea.teleportationProvider = teleportProvider;
                floorTeleportArea.interactionManager = interactionManager;
                EditorUtility.SetDirty(floorTeleportArea);
            }

            RitualWorkshopCoordinator workshop = BuildRitualWorkshopAndPrefabs(scene, interactionManager, tokenLayerBits);
            HajarAlAswadTrigger lapTrigger = BuildHajarAlAswadTrigger(scene, xrOrigin);
            WorldDialogueView dialogueView = BuildWorldDialogueBoardPrefab(scene);
            WireManagers(scene, scenario, xrOrigin, workshop, lapTrigger, dialogueView);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Hajj XR] Construction terminee : Calques XRI dedies, mains 3D animees, Grab/Socket, Locomotion, OpenXR et Scene XR configures.");
        }

        [MenuItem("Tools/Hajj XR/4. Activer profils OpenXR (Oculus Touch / Quest Plus)", false, 40)]
        public static void EnsureOpenXrProfilesEnabled()
        {
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(OpenXrSettingsAssetPath);
            if (subAssets == null || subAssets.Length == 0)
            {
                Debug.LogWarning("[Hajj XR] OpenXR Package Settings.asset introuvable.");
                return;
            }

            int enabledCount = 0;
            foreach (UnityEngine.Object obj in subAssets)
            {
                if (obj == null)
                {
                    continue;
                }

                string n = obj.name;
                if (n.Contains("OculusTouchControllerProfile", StringComparison.Ordinal) ||
                    n.Contains("MetaQuestTouchPlusControllerProfile", StringComparison.Ordinal))
                {
                    SerializedObject so = new SerializedObject(obj);
                    SerializedProperty enabledProp = so.FindProperty("m_enabled");
                    if (enabledProp != null && !enabledProp.boolValue)
                    {
                        enabledProp.boolValue = true;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(obj);
                        enabledCount++;
                    }
                }
            }

            if (enabledCount > 0)
            {
                AssetDatabase.SaveAssets();
                Debug.Log($"[Hajj XR] {enabledCount} profil(s) OpenXR active(s) (Oculus Touch / Meta Quest Touch Plus).");
            }
        }

        private static Dictionary<RitualMilestoneId, int> EnsureCourseInteractionLayers(out int teleportLayerBit, out int allTokensMask)
        {
            Dictionary<RitualMilestoneId, int> tokenBits = new Dictionary<RitualMilestoneId, int>();
            allTokensMask = 0;
            teleportLayerBit = 1 << TeleportLayerIndex;

            UnityEngine.Object settingsAsset = AssetDatabase.LoadMainAssetAtPath(InteractionLayersAssetPath);
            if (settingsAsset == null)
            {
                Debug.LogWarning("[Hajj XR] InteractionLayerSettings.asset introuvable.");
                foreach (var m in WorkshopMilestones)
                {
                    int bit = 1 << m.slotIndex;
                    tokenBits[m.id] = bit;
                    allTokensMask |= bit;
                }

                return tokenBits;
            }

            SerializedObject so = new SerializedObject(settingsAsset);
            SerializedProperty layersProp = so.FindProperty("m_LayerNames");
            if (layersProp == null || !layersProp.isArray || layersProp.arraySize <= TeleportLayerIndex)
            {
                Debug.LogWarning("[Hajj XR] Format inattendu de InteractionLayerSettings.asset.");
                return tokenBits;
            }

            bool dirty = false;
            foreach (var m in WorkshopMilestones)
            {
                int foundIndex = FindLayerIndex(layersProp, m.layerName);
                if (foundIndex < 0)
                {
                    SerializedProperty slot = layersProp.GetArrayElementAtIndex(m.slotIndex);
                    if (string.IsNullOrEmpty(slot.stringValue))
                    {
                        slot.stringValue = m.layerName;
                        foundIndex = m.slotIndex;
                        dirty = true;
                    }
                    else
                    {
                        foundIndex = FindFirstEmptyLayerIndex(layersProp);
                        if (foundIndex >= 0)
                        {
                            layersProp.GetArrayElementAtIndex(foundIndex).stringValue = m.layerName;
                            dirty = true;
                        }
                    }
                }

                if (foundIndex >= 0)
                {
                    int bit = 1 << foundIndex;
                    tokenBits[m.id] = bit;
                    allTokensMask |= bit;
                }
            }

            int foundTeleport = FindLayerIndex(layersProp, "Teleport");
            if (foundTeleport < 0)
            {
                layersProp.GetArrayElementAtIndex(TeleportLayerIndex).stringValue = "Teleport";
                foundTeleport = TeleportLayerIndex;
                dirty = true;
            }

            teleportLayerBit = 1 << foundTeleport;

            if (dirty)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(settingsAsset);
                AssetDatabase.SaveAssets();
                Debug.Log("[Hajj XR] Interaction Layers XRI crees : TokenHajarAlAswad, TokenRuknYamani, TokenMaqamIbrahim, TokenHijrIsmail, Teleport.");
            }

            return tokenBits;
        }

        private static int FindLayerIndex(SerializedProperty layersProp, string layerName)
        {
            for (int i = 0; i < layersProp.arraySize; i++)
            {
                if (string.Equals(layersProp.GetArrayElementAtIndex(i).stringValue, layerName, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        private static int FindFirstEmptyLayerIndex(SerializedProperty layersProp)
        {
            for (int i = 1; i < TeleportLayerIndex; i++)
            {
                if (string.IsNullOrEmpty(layersProp.GetArrayElementAtIndex(i).stringValue))
                {
                    return i;
                }
            }

            return -1;
        }

        private static void StartNextPackageInstall()
        {
            if (PendingPackages.Count == 0)
            {
                Debug.Log("[Hajj XR] Installation des packages XR terminee.");
                return;
            }

            string packageId = PendingPackages.Dequeue();
            Debug.Log($"[Hajj XR] Installation du package : {packageId}...");
            _currentAddRequest = Client.Add(packageId);
            EditorApplication.update += PollPackageInstall;
        }

        private static void PollPackageInstall()
        {
            if (_currentAddRequest == null || !_currentAddRequest.IsCompleted)
            {
                return;
            }

            EditorApplication.update -= PollPackageInstall;
            if (_currentAddRequest.Status == StatusCode.Success)
            {
                Debug.Log($"[Hajj XR] Package installe : {_currentAddRequest.Result.packageId}");
            }
            else if (_currentAddRequest.Status >= StatusCode.Failure)
            {
                Debug.LogError($"[Hajj XR] Echec installation package : {_currentAddRequest.Error?.message}");
            }

            _currentAddRequest = null;
            StartNextPackageInstall();
        }

        private static void EnsureDirectories()
        {
            string[] folders =
            {
                "Assets/Prefabs",
                "Assets/Prefabs/Environment",
                "Assets/Prefabs/Characters",
                "Assets/Prefabs/Interactables",
                "Assets/Prefabs/UI",
                "Assets/Prefabs/XR",
                "Assets/ScriptableObjects",
                "Assets/Animations",
                "Assets/Animations/Hands",
                "Assets/Materials",
                "Assets/Materials/XR"
            };

            foreach (string folder in folders)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
                    string child = Path.GetFileName(folder);
                    if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(child) && AssetDatabase.IsValidFolder(parent))
                    {
                        AssetDatabase.CreateFolder(parent, child);
                    }
                }
            }
        }

        private static AnimatorController BuildPilgrimAnimator()
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimatorPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(AnimatorPath);
            }

            AnimationClip walkingClip = AssetDatabase.LoadAllAssetsAtPath(WalkingFbxPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => c.length > 0.1f && !c.name.StartsWith("__", StringComparison.Ordinal));

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            if (!controller.parameters.Any(p => p.name == "IsWalking"))
            {
                controller.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);
            }

            if (!controller.parameters.Any(p => p.name == "RaiseHand"))
            {
                controller.AddParameter("RaiseHand", AnimatorControllerParameterType.Trigger);
            }

            AnimatorState idleState = FindOrAddState(sm, "Idle");
            AnimatorState walkState = FindOrAddState(sm, "Walking");
            AnimatorState raiseHandState = FindOrAddState(sm, "RaiseHand");

            if (walkingClip != null)
            {
                walkState.motion = walkingClip;
                if (idleState.motion == null)
                {
                    idleState.motion = walkingClip;
                    idleState.speed = 0f;
                }
            }

            sm.defaultState = idleState;

            EnsureBoolTransition(idleState, walkState, "IsWalking", true);
            EnsureBoolTransition(walkState, idleState, "IsWalking", false);
            EnsureTriggerTransition(sm, raiseHandState, "RaiseHand");
            EnsureExitTransition(raiseHandState, idleState);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorState FindOrAddState(AnimatorStateMachine sm, string stateName)
        {
            foreach (ChildAnimatorState child in sm.states)
            {
                if (child.state != null && child.state.name == stateName)
                {
                    return child.state;
                }
            }

            return sm.AddState(stateName);
        }

        private static void EnsureBoolTransition(AnimatorState from, AnimatorState to, string param, bool expected)
        {
            foreach (AnimatorStateTransition t in from.transitions)
            {
                if (t.destinationState == to &&
                    t.conditions.Any(c => c.parameter == param))
                {
                    return;
                }
            }

            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = 0.15f;
            transition.AddCondition(expected ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, param);
        }

        private static void EnsureTriggerTransition(AnimatorStateMachine sm, AnimatorState target, string trigger)
        {
            foreach (AnimatorStateTransition t in sm.anyStateTransitions)
            {
                if (t.destinationState == target)
                {
                    return;
                }
            }

            AnimatorStateTransition transition = sm.AddAnyStateTransition(target);
            transition.hasExitTime = false;
            transition.duration = 0.1f;
            transition.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        }

        private static void EnsureExitTransition(AnimatorState from, AnimatorState to)
        {
            if (from.transitions.Any(t => t.destinationState == to))
            {
                return;
            }

            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = 0.9f;
            transition.duration = 0.2f;
        }

        private static HajjScenarioSO BuildOrUpdateScenarioAsset(Scene scene)
        {
            HajjScenarioSO asset = AssetDatabase.LoadAssetAtPath<HajjScenarioSO>(ScenarioAssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<HajjScenarioSO>();
                AssetDatabase.CreateAsset(asset, ScenarioAssetPath);
            }

            if (asset.Steps == null || asset.Steps.Count == 0)
            {
                List<HajjDialogueStep> defaultSteps = new List<HajjDialogueStep>();
                HajjGuideManager sceneGuide = FindInScene<HajjGuideManager>(scene);
                if (sceneGuide != null)
                {
                    SerializedObject so = new SerializedObject(sceneGuide);
                    SerializedProperty stepsProp = so.FindProperty("steps");
                    if (stepsProp != null && stepsProp.isArray && stepsProp.arraySize > 0)
                    {
                        for (int i = 0; i < stepsProp.arraySize; i++)
                        {
                            SerializedProperty elem = stepsProp.GetArrayElementAtIndex(i);
                            int rawState = elem.FindPropertyRelative("state").enumValueIndex;
                            TutorialState st = rawState switch
                            {
                                0 => TutorialState.Intro,
                                1 => TutorialState.Explanation,
                                2 => TutorialState.Dialogue,
                                3 => TutorialState.Action,
                                4 => TutorialState.Completed,
                                _ => TutorialState.PracticeWorkshop
                            };
                            DialogueSpeaker sp = (DialogueSpeaker)elem.FindPropertyRelative("speaker").enumValueIndex;
                            string ar = elem.FindPropertyRelative("arabicText").stringValue;
                            AudioClip clip = elem.FindPropertyRelative("voiceClip").objectReferenceValue as AudioClip;
                            PilgrimCommand cmd = (PilgrimCommand)elem.FindPropertyRelative("pilgrimCommand").enumValueIndex;
                            defaultSteps.Add(new HajjDialogueStep(st, sp, ar, string.Empty, cmd, clip));
                        }
                    }
                }

                if (defaultSteps.Count == 0)
                {
                    defaultSteps.Add(new HajjDialogueStep(
                        TutorialState.Intro,
                        DialogueSpeaker.Manager,
                        "السلام عليكم ورحمة الله وبركاته. أهلاً بكم في رحلة الحج.",
                        "Bienvenue dans l'experience Hajj Tawaf VR.",
                        PilgrimCommand.Stop));
                    defaultSteps.Add(new HajjDialogueStep(
                        TutorialState.PracticeWorkshop,
                        DialogueSpeaker.Manager,
                        "ضعوا معالم الطواف في أماكنها الصحيحة على الطاولة ثم ابدؤوا الطواف.",
                        "Placez les reperes du Tawaf sur la maquette puis commencez le tour.",
                        PilgrimCommand.RaiseHand,
                        null,
                        true));
                    defaultSteps.Add(new HajjDialogueStep(
                        TutorialState.Action,
                        DialogueSpeaker.Manager,
                        "أحسنتم. ابدؤوا الطواف حول الكعبة ثم توضّؤوا وصلّوا ركعتين خلف مقام إبراهيم.",
                        "Effectuez le tour dans le sens anti-horaire, puis le Wudu et les 2 Raka'at.",
                        PilgrimCommand.Walk));
                }

                asset.SetSteps(defaultSteps);
                EditorUtility.SetDirty(asset);
            }

            return asset;
        }

        private static TeleportationArea ConfigureCourtyardAndPath(Scene scene, int teleportLayerBit)
        {
            GameObject env = GameObject.Find("_Environment");
            GameObject floor = GameObject.Find("Place du Haram (sol de demonstration)");
            GameObject kaaba = GameObject.Find("Kaaba (bloc de demonstration)");

            if (env != null)
            {
                HajjCourtyardEnvironment courtyard = env.GetComponent<HajjCourtyardEnvironment>();
                if (courtyard == null)
                {
                    courtyard = env.AddComponent<HajjCourtyardEnvironment>();
                }

                if (env.GetComponent<HajjRuntimeNavigation>() == null)
                {
                    env.AddComponent<HajjRuntimeNavigation>();
                }

                TawafPath path = env.GetComponent<TawafPath>();
                if (path == null)
                {
                    path = env.AddComponent<TawafPath>();
                }

                if (kaaba != null)
                {
                    path.Configure(kaaba.transform, null);
                    path.ConfigureMetrics(7.4f, 1.02f, 10);
                }

                courtyard.BuildCourtyardInEditor();
                EditorUtility.SetDirty(courtyard);
            }

            HidePlaceholderMesh("Pelerin_01 (capsule de demonstration)");
            HidePlaceholderMesh("Pelerin_02 (capsule de demonstration)");
            HidePlaceholderMesh("Pelerin_03 (capsule de demonstration)");
            HidePlaceholderMesh("Silhouette du Manager");
            HidePlaceholderMesh("ManagerActor");

            GameObject entrance = GameObject.Find("ManagerEntrance");
            if (entrance != null)
            {
                entrance.transform.position = new Vector3(0f, 0f, -13.5f);
            }

            GameObject arrival = GameObject.Find("ManagerArrival");
            if (arrival != null)
            {
                arrival.transform.position = new Vector3(0f, 0f, -9.5f);
            }

            TeleportationArea area = null;
            if (floor != null)
            {
                if (floor.GetComponent<BoxCollider>() == null)
                {
                    BoxCollider col = floor.AddComponent<BoxCollider>();
                    col.center = Vector3.zero;
                    col.size = Vector3.one;
                }

                area = floor.GetComponent<TeleportationArea>();
                if (area == null)
                {
                    area = floor.AddComponent<TeleportationArea>();
                }

                // Chapitre 6 section 4.1 : Teleportation Area uniquement sur le calque Teleport
                area.interactionLayers = teleportLayerBit;
                area.matchOrientation = MatchOrientation.WorldSpaceUp;
                area.teleportTrigger = BaseTeleportationInteractable.TeleportTrigger.OnSelectExited;
                EditorUtility.SetDirty(area);
            }

            return area;
        }

        private static GameObject ConfigureXrRig(
            Scene scene,
            int allTokensMask,
            int teleportLayerBit,
            out XRInteractionManager interactionManager,
            out TeleportationProvider teleportProvider)
        {
            GameObject xrRoot = GameObject.Find("_XR (à configurer)") ?? GameObject.Find("_XR");
            if (xrRoot == null)
            {
                xrRoot = new GameObject("_XR");
            }
            else
            {
                xrRoot.name = "_XR";
            }

            interactionManager = FindInScene<XRInteractionManager>(scene);
            if (interactionManager == null)
            {
                GameObject mgrGo = new GameObject("XR Interaction Manager");
                mgrGo.transform.SetParent(xrRoot.transform, false);
                interactionManager = mgrGo.AddComponent<XRInteractionManager>();
            }

            // PDF 3 section 2.3 : prefab XR Interaction Simulator present a la racine de la Hierarchy
            EnsureSimulatorInScene(scene);

            XROrigin existingOrigin = FindInScene<XROrigin>(scene);
            GameObject originGo;
            Camera xrCam;

            if (existingOrigin != null)
            {
                originGo = existingOrigin.gameObject;
                xrCam = existingOrigin.Camera;
            }
            else
            {
                GameObject starterPrefab = FindStarterAssetsRigPrefab();
                if (starterPrefab != null)
                {
                    originGo = (GameObject)PrefabUtility.InstantiatePrefab(starterPrefab, xrRoot.transform);
                    originGo.transform.position = new Vector3(0f, 0f, -13.8f);
                    existingOrigin = originGo.GetComponent<XROrigin>();
                    xrCam = existingOrigin != null ? existingOrigin.Camera : originGo.GetComponentInChildren<Camera>(true);
                }
                else
                {
                    originGo = new GameObject("XR Origin (Hajj Rig)");
                    originGo.transform.SetParent(xrRoot.transform, false);
                    originGo.transform.position = new Vector3(0f, 0f, -13.8f);
                    originGo.tag = "Player";

                    CharacterController cc = originGo.AddComponent<CharacterController>();
                    cc.height = 1.75f;
                    cc.radius = 0.3f;
                    cc.center = new Vector3(0f, 0.875f, 0f);

                    existingOrigin = originGo.AddComponent<XROrigin>();
                    GameObject offsetGo = new GameObject("Camera Offset");
                    offsetGo.transform.SetParent(originGo.transform, false);
                    existingOrigin.CameraFloorOffsetObject = offsetGo;

                    GameObject camGo = new GameObject("XR Camera");
                    camGo.transform.SetParent(offsetGo.transform, false);
                    camGo.tag = "MainCamera";
                    xrCam = camGo.AddComponent<Camera>();
                    camGo.AddComponent<AudioListener>();
                    existingOrigin.Camera = xrCam;

                    GameObject locomotionGo = new GameObject("Locomotion");
                    locomotionGo.transform.SetParent(originGo.transform, false);
                    locomotionGo.AddComponent<TeleportationProvider>();
                    locomotionGo.AddComponent<ContinuousMoveProvider>();
                    locomotionGo.AddComponent<SnapTurnProvider>();
                }
            }

            // PDF 2 section 3.4 & PDF 3 section 2.6 : Scale (1,1,1) et Tracking Origin Mode = Floor
            // Conserve CameraYOffset=1.36144 pour le Simulateur PC (XROrigin le remet a 0 automatiquement sur casque Floor)
            originGo.transform.localScale = Vector3.one;

            // Garantit un CharacterController solide sur l'XR Origin pour bloquer la traversee des murs et de la Kaaba
            CharacterController rigCc = originGo.GetComponent<CharacterController>();
            if (rigCc == null)
            {
                rigCc = originGo.AddComponent<CharacterController>();
            }

            rigCc.enabled = true;
            rigCc.height = 1.75f;
            rigCc.radius = 0.35f;
            rigCc.center = new Vector3(0f, 0.875f, 0f);
            rigCc.skinWidth = 0.04f;
            rigCc.stepOffset = 0.35f;
            rigCc.slopeLimit = 45f;
            rigCc.minMoveDistance = 0f;
            EditorUtility.SetDirty(rigCc);
            PrefabUtility.RecordPrefabInstancePropertyModifications(rigCc);

            if (existingOrigin != null)
            {
                existingOrigin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
                existingOrigin.CameraYOffset = 1.36144f;
                if (existingOrigin.CameraFloorOffsetObject != null)
                {
                    Vector3 offsetPos = existingOrigin.CameraFloorOffsetObject.transform.localPosition;
                    offsetPos.y = 1.36144f;
                    existingOrigin.CameraFloorOffsetObject.transform.localPosition = offsetPos;
                }

                EditorUtility.SetDirty(existingOrigin);
                PrefabUtility.RecordPrefabInstancePropertyModifications(existingOrigin);
            }

            // PDF 3 section 2.7 : Input Action Manager avec XRI Default Input Actions
            InputActionAsset defaultActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(DefaultInputActionsPath);
            InputActionManager inputActionManager = originGo.GetComponent<InputActionManager>();
            if (inputActionManager == null)
            {
                inputActionManager = originGo.AddComponent<InputActionManager>();
            }

            if (defaultActions != null)
            {
                if (inputActionManager.actionAssets == null)
                {
                    inputActionManager.actionAssets = new List<InputActionAsset> { defaultActions };
                }
                else if (!inputActionManager.actionAssets.Contains(defaultActions))
                {
                    inputActionManager.actionAssets.Add(defaultActions);
                }

                inputActionManager.enabled = true;
                EditorUtility.SetDirty(inputActionManager);
            }

            // PDF 3 section 2.5 : une seule camera MainCamera active et un seul AudioListener actif en mode XR
            GameObject desktopCamObj = GameObject.Find("_Cameras/Main Camera") ?? FindNonRigMainCamera(originGo);
            Camera desktopCam = desktopCamObj != null ? desktopCamObj.GetComponent<Camera>() : null;
            if (desktopCam != null)
            {
                desktopCam.enabled = false;
                desktopCam.gameObject.tag = "Untagged";
                AudioListener desktopListener = desktopCam.GetComponent<AudioListener>();
                if (desktopListener != null)
                {
                    desktopListener.enabled = false;
                    EditorUtility.SetDirty(desktopListener);
                }

                EditorUtility.SetDirty(desktopCam);
                desktopCam.gameObject.SetActive(false);
            }

            if (xrCam != null)
            {
                xrCam.gameObject.tag = "MainCamera";
                xrCam.enabled = true;
                AudioListener xrListener = xrCam.GetComponent<AudioListener>();
                if (xrListener == null)
                {
                    xrListener = xrCam.gameObject.AddComponent<AudioListener>();
                }

                xrListener.enabled = true;
                EditorUtility.SetDirty(xrCam);
                EditorUtility.SetDirty(xrListener);
            }

            // Configuration des interactors (Near-Far & Teleport) + ControllerInputActionManager + XRControllerDebug
            int grabInteractMask = (1 << 0) | allTokensMask;
            int floorRaycastMask = 1 << 0; // Layer physique Default (sol et murs)
            ConfigureControllersAndInteractors(originGo, interactionManager, grabInteractMask, teleportLayerBit, floorRaycastMask);

            // Configuration Locomotion (Chapitre 6 sections 4.1, 4.2, 4.3)
            teleportProvider = ConfigureLocomotion(originGo, xrCam, floorRaycastMask);

            // Mains 3D animees avec Blend Tree 1D "Grip" (Chapitre 6 section 1.1)
            BuildAnimatedHands(originGo, defaultActions);

            XRComfortController comfort = xrRoot.GetComponent<XRComfortController>();
            if (comfort == null)
            {
                comfort = xrRoot.AddComponent<XRComfortController>();
            }

            SerializedObject comfortSo = new SerializedObject(comfort);
            SerializedProperty presetProp = comfortSo.FindProperty("defaultPreset");
            if (presetProp != null)
            {
                presetProp.enumValueIndex = (int)ComfortLocomotionPreset.ContinuousWithVignetteAndSnapTurn;
                comfortSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(comfort);

            XRModeManager modeManager = xrRoot.GetComponent<XRModeManager>();
            if (modeManager == null)
            {
                modeManager = xrRoot.AddComponent<XRModeManager>();
            }

            modeManager.Configure(originGo, desktopCam, xrCam);
            SerializedObject modeSo = new SerializedObject(modeManager);
            SerializedProperty forceProp = modeSo.FindProperty("activateXrOriginIfConfiguredWhenForced");
            if (forceProp != null)
            {
                forceProp.boolValue = true;
                modeSo.ApplyModifiedPropertiesWithoutUndo();
            }

            originGo.SetActive(true);

            // Retire les anciennes spheres statiques de mains de HajjVRAvatar pour ne pas dupliquer les mains 3D animees
            BuildVrAvatar(originGo, xrCam);
            return originGo;
        }

        private static void EnsureSimulatorInScene(Scene scene)
        {
            GameObject simPrefab = FindSimulatorPrefab();
            if (simPrefab == null)
            {
                return;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform existing = FindChildByExactName(root.transform, "XR Interaction Simulator");
                if (existing != null)
                {
                    if (existing.GetComponent<XRInteractionSimulator>() != null)
                    {
                        if (existing.parent != null)
                        {
                            existing.SetParent(null, false);
                        }

                        existing.gameObject.SetActive(true);
                        EditorUtility.SetDirty(existing.gameObject);
                        return;
                    }

                    // Remplace l'ancien prefab UI errone (sans XRInteractionSimulator)
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);
                }
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(simPrefab);
            instance.name = "XR Interaction Simulator";
            EditorUtility.SetDirty(instance);
        }

        private static void ConfigureControllersAndInteractors(
            GameObject originGo,
            XRInteractionManager interactionManager,
            int grabInteractMask,
            int teleportLayerBit,
            int floorRaycastMask)
        {
            Transform leftController = FindChildByExactName(originGo.transform, "Left Controller");
            Transform rightController = FindChildByExactName(originGo.transform, "Right Controller");

            if (leftController != null)
            {
                ConfigureSingleController(leftController, isLeft: true, interactionManager, grabInteractMask, teleportLayerBit, floorRaycastMask);
            }

            if (rightController != null)
            {
                ConfigureSingleController(rightController, isLeft: false, interactionManager, grabInteractMask, teleportLayerBit, floorRaycastMask);
            }
        }

        private static void ConfigureSingleController(
            Transform controller,
            bool isLeft,
            XRInteractionManager interactionManager,
            int grabInteractMask,
            int teleportLayerBit,
            int floorRaycastMask)
        {
            // ControllerInputActionManager : Smooth Motion ON a gauche, OFF a droite ; Smooth Turn OFF partout
            ControllerInputActionManager actionMgr = controller.GetComponent<ControllerInputActionManager>();
            if (actionMgr != null)
            {
                actionMgr.smoothMotionEnabled = isLeft;
                actionMgr.smoothTurnEnabled = false;
                EditorUtility.SetDirty(actionMgr);
                PrefabUtility.RecordPrefabInstancePropertyModifications(actionMgr);
            }

            // XRControllerDebug (PDF 2 sections 4.3-4.4) desactive par defaut pour garder la Console propre
            if (controller.GetComponent<XRControllerDebug>() == null)
            {
                controller.gameObject.AddComponent<XRControllerDebug>();
            }

            // Near-Far Interactor : Default + les 4 couches dediees des jetons
            NearFarInteractor nearFar = controller.GetComponentInChildren<NearFarInteractor>(true);
            if (nearFar != null)
            {
                nearFar.interactionManager = interactionManager;
                nearFar.enableNearCasting = true;
                nearFar.enableFarCasting = true;
                nearFar.interactionLayers = grabInteractMask;
                EditorUtility.SetDirty(nearFar);
                PrefabUtility.RecordPrefabInstancePropertyModifications(nearFar);

                SphereInteractionCaster sphereCaster = nearFar.GetComponentInChildren<SphereInteractionCaster>(true);
                if (sphereCaster != null)
                {
                    sphereCaster.physicsLayerMask |= floorRaycastMask;
                    EditorUtility.SetDirty(sphereCaster);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(sphereCaster);
                }

                CurveInteractionCaster curveCaster = nearFar.GetComponentInChildren<CurveInteractionCaster>(true);
                if (curveCaster != null)
                {
                    curveCaster.raycastMask |= floorRaycastMask;
                    EditorUtility.SetDirty(curveCaster);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(curveCaster);
                }
            }

            // Teleport Interactor (XR Ray Interactor) : Projectile Curve + Teleport uniquement + KeepSelectedTargetValid = false
            Transform teleportChild = FindChildContains(controller, "Teleport Interactor");
            if (teleportChild != null)
            {
                XRRayInteractor teleportRay = teleportChild.GetComponent<XRRayInteractor>();
                if (teleportRay != null)
                {
                    teleportRay.interactionManager = interactionManager;
                    teleportRay.lineType = XRRayInteractor.LineType.ProjectileCurve;
                    teleportRay.interactionLayers = teleportLayerBit;
                    teleportRay.keepSelectedTargetValid = false;
                    teleportRay.raycastMask |= floorRaycastMask;
                    EditorUtility.SetDirty(teleportRay);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(teleportRay);
                }
            }
        }

        private static TeleportationProvider ConfigureLocomotion(GameObject originGo, Camera xrCam, int floorRaycastMask)
        {
            TeleportationProvider teleportProvider = originGo.GetComponentInChildren<TeleportationProvider>(true);

            DynamicMoveProvider dynamicMove = originGo.GetComponentInChildren<DynamicMoveProvider>(true);
            if (dynamicMove != null)
            {
                // Chapitre 6 section 4.2 : Move Speed = 1, Strafe ON, Fly OFF, Head Relative
                dynamicMove.moveSpeed = 1.0f;
                dynamicMove.enableStrafe = true;
                dynamicMove.enableFly = false;
                if (xrCam != null)
                {
                    dynamicMove.headTransform = xrCam.transform;
                }

                dynamicMove.leftHandMovementDirection = DynamicMoveProvider.MovementDirection.HeadRelative;
                EditorUtility.SetDirty(dynamicMove);
                PrefabUtility.RecordPrefabInstancePropertyModifications(dynamicMove);
            }
            else
            {
                ContinuousMoveProvider move = originGo.GetComponentInChildren<ContinuousMoveProvider>(true);
                if (move != null)
                {
                    move.moveSpeed = 1.0f;
                    move.enableStrafe = true;
                    move.enableFly = false;
                    if (xrCam != null)
                    {
                        move.forwardSource = xrCam.transform;
                    }

                    EditorUtility.SetDirty(move);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(move);
                }
            }

            SnapTurnProvider snapTurn = originGo.GetComponentInChildren<SnapTurnProvider>(true);
            if (snapTurn != null)
            {
                // Chapitre 6 section 4.3 : Snap Turn 45 deg, Debounce 0.3s, Left/Right ON, Turn Around OFF
                snapTurn.enabled = true;
                snapTurn.turnAmount = 45f;
                snapTurn.debounceTime = 0.3f;
                snapTurn.enableTurnLeftRight = true;
                snapTurn.enableTurnAround = false;
                EditorUtility.SetDirty(snapTurn);
                PrefabUtility.RecordPrefabInstancePropertyModifications(snapTurn);
            }

            ContinuousTurnProvider continuousTurn = originGo.GetComponentInChildren<ContinuousTurnProvider>(true);
            if (continuousTurn != null)
            {
                continuousTurn.enabled = false;
                EditorUtility.SetDirty(continuousTurn);
                PrefabUtility.RecordPrefabInstancePropertyModifications(continuousTurn);
            }

            GravityProvider gravity = originGo.GetComponentInChildren<GravityProvider>(true);
            if (gravity != null)
            {
                gravity.sphereCastLayerMask |= floorRaycastMask;
                EditorUtility.SetDirty(gravity);
                PrefabUtility.RecordPrefabInstancePropertyModifications(gravity);
            }

            return teleportProvider;
        }

        private static void BuildAnimatedHands(GameObject originGo, InputActionAsset defaultActions)
        {
            Material skinMat = GetOrCreateHandMaterial();
            AnimatorController leftCtrl = BuildHandAnimatorController(isLeft: true);
            AnimatorController rightCtrl = BuildHandAnimatorController(isLeft: false);

            InputActionReference leftSelectValue = FindInputActionReference(defaultActions, "XRI Left Interaction", "Select Value");
            InputActionReference rightSelectValue = FindInputActionReference(defaultActions, "XRI Right Interaction", "Select Value");

            Transform leftController = FindChildByExactName(originGo.transform, "Left Controller");
            Transform rightController = FindChildByExactName(originGo.transform, "Right Controller");

            if (leftController != null)
            {
                SetupHandOnController(leftController, "Left Controller Visual", "HandVisual_L", "HandModel_L", isLeft: true, skinMat, leftCtrl, leftSelectValue);
            }

            if (rightController != null)
            {
                SetupHandOnController(rightController, "Right Controller Visual", "HandVisual_R", "HandModel_R", isLeft: false, skinMat, rightCtrl, rightSelectValue);
            }
        }

        private static void SetupHandOnController(
            Transform controller,
            string oldVisualName,
            string handRootName,
            string handModelName,
            bool isLeft,
            Material skinMat,
            AnimatorController animatorController,
            InputActionReference selectValueAction)
        {
            // Masque uniquement les Renderers de l'ancien visuel controleur ; garde le controleur actif
            Transform oldVisual = FindChildByExactName(controller, oldVisualName);
            if (oldVisual != null)
            {
                foreach (Renderer r in oldVisual.GetComponentsInChildren<Renderer>(true))
                {
                    r.enabled = false;
                    EditorUtility.SetDirty(r);
                }
            }

            Transform existingHand = controller.Find(handRootName);
            if (existingHand != null)
            {
                UnityEngine.Object.DestroyImmediate(existingHand.gameObject);
            }

            GameObject handVisualRoot = new GameObject(handRootName);
            handVisualRoot.transform.SetParent(controller, false);
            handVisualRoot.transform.localPosition = Vector3.zero;
            handVisualRoot.transform.localRotation = Quaternion.identity;
            handVisualRoot.transform.localScale = Vector3.one;

            GameObject handModel = CreateRiggedHandModel(handModelName, isLeft, skinMat);
            handModel.transform.SetParent(handVisualRoot.transform, false);
            handModel.transform.localPosition = new Vector3(0f, -0.02f, 0.02f);
            handModel.transform.localRotation = Quaternion.identity;
            handModel.transform.localScale = Vector3.one * 1.15f;

            Animator anim = handModel.AddComponent<Animator>();
            anim.applyRootMotion = false;
            anim.runtimeAnimatorController = animatorController;

            ControllerHandAnimator driver = handVisualRoot.AddComponent<ControllerHandAnimator>();
            driver.Configure(anim, selectValueAction);

            PrefabUtility.SaveAsPrefabAsset(handModel, $"Assets/Prefabs/XR/{handModelName}.prefab");
            EditorUtility.SetDirty(handVisualRoot);
        }

        private static GameObject CreateRiggedHandModel(string modelName, bool isLeft, Material skinMat)
        {
            GameObject root = new GameObject(modelName);
            float mirror = isLeft ? -1f : 1f;

            // Poignet et paume sans collider ni Rigidbody
            AddHandSegmentMesh(root.transform, "Wrist", new Vector3(0f, -0.008f, -0.055f), new Vector3(0.064f, 0.032f, 0.05f), skinMat);
            AddHandSegmentMesh(root.transform, "Palm", new Vector3(0f, 0f, 0f), new Vector3(0.082f, 0.026f, 0.085f), skinMat);

            // 4 doigts articules (3 phalanges chacun)
            (string name, float x, float zBase, float p1, float p2, float p3, float width)[] fingers =
            {
                ("Index",  -0.029f * mirror, 0.043f, 0.034f, 0.024f, 0.019f, 0.016f),
                ("Middle", -0.009f * mirror, 0.046f, 0.038f, 0.027f, 0.020f, 0.0165f),
                ("Ring",    0.011f * mirror, 0.043f, 0.035f, 0.025f, 0.019f, 0.0155f),
                ("Pinky",   0.030f * mirror, 0.038f, 0.027f, 0.019f, 0.016f, 0.0135f)
            };

            foreach (var f in fingers)
            {
                Transform p1Pivot = CreatePivot(root.transform, $"{f.name}_Proximal", new Vector3(f.x, 0f, f.zBase), Quaternion.identity);
                AddHandSegmentMesh(p1Pivot, "Mesh", new Vector3(0f, 0f, f.p1 * 0.5f), new Vector3(f.width, f.width * 0.85f, f.p1), skinMat);

                Transform p2Pivot = CreatePivot(p1Pivot, $"{f.name}_Intermediate", new Vector3(0f, 0f, f.p1), Quaternion.identity);
                AddHandSegmentMesh(p2Pivot, "Mesh", new Vector3(0f, 0f, f.p2 * 0.5f), new Vector3(f.width * 0.92f, f.width * 0.8f, f.p2), skinMat);

                Transform p3Pivot = CreatePivot(p2Pivot, $"{f.name}_Distal", new Vector3(0f, 0f, f.p2), Quaternion.identity);
                AddHandSegmentMesh(p3Pivot, "Mesh", new Vector3(0f, 0f, f.p3 * 0.5f), new Vector3(f.width * 0.85f, f.width * 0.74f, f.p3), skinMat);
            }

            // Pouce articule (2 phalanges)
            Transform thumb1 = CreatePivot(
                root.transform,
                "Thumb_Proximal",
                new Vector3(-0.044f * mirror, -0.004f, -0.005f),
                Quaternion.Euler(10f, -35f * mirror, 15f * mirror));
            AddHandSegmentMesh(thumb1, "Mesh", new Vector3(0f, 0f, 0.018f), new Vector3(0.019f, 0.017f, 0.036f), skinMat);

            Transform thumb2 = CreatePivot(thumb1, "Thumb_Distal", new Vector3(0f, 0f, 0.036f), Quaternion.identity);
            AddHandSegmentMesh(thumb2, "Mesh", new Vector3(0f, 0f, 0.014f), new Vector3(0.017f, 0.015f, 0.028f), skinMat);

            return root;
        }

        private static Transform CreatePivot(Transform parent, string name, Vector3 localPos, Quaternion localRot)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = localPos;
            pivot.transform.localRotation = localRot;
            pivot.transform.localScale = Vector3.one;
            return pivot.transform;
        }

        private static void AddHandSegmentMesh(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;

            Collider col = part.GetComponent<Collider>();
            if (col != null)
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            Renderer r = part.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
            }
        }

        private static AnimatorController BuildHandAnimatorController(bool isLeft)
        {
            string suffix = isLeft ? "L" : "R";
            string openPath = $"{HandAnimationsDir}/MainOuverte_{suffix}.anim";
            string closedPath = $"{HandAnimationsDir}/MainFermee_{suffix}.anim";
            string ctrlPath = $"{HandAnimationsDir}/Hand_{suffix}_Controller.controller";

            AnimationClip openClip = BuildHandPoseClip(openPath, $"MainOuverte_{suffix}", isLeft, closed: false);
            AnimationClip closedClip = BuildHandPoseClip(closedPath, $"MainFermee_{suffix}", isLeft, closed: true);

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
            {
                AssetDatabase.DeleteAsset(ctrlPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            controller.AddParameter("Grip", AnimatorControllerParameterType.Float);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState blendState = controller.CreateBlendTreeInController("GripBlendTree", out BlendTree blendTree, 0);
            blendTree.blendType = BlendTreeType.Simple1D;
            blendTree.blendParameter = "Grip";
            blendTree.useAutomaticThresholds = false;
            blendTree.AddChild(openClip, 0f);
            blendTree.AddChild(closedClip, 1f);

            sm.defaultState = blendState;
            EditorUtility.SetDirty(blendTree);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimationClip BuildHandPoseClip(string assetPath, string clipName, bool isLeft, bool closed)
        {
            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (existing != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }

            AnimationClip clip = new AnimationClip { name = clipName };
            float mirror = isLeft ? -1f : 1f;

            string[] fingerNames = { "Index", "Middle", "Ring", "Pinky" };
            foreach (string f in fingerNames)
            {
                SetConstantRotationCurve(clip, f + "_Proximal", Quaternion.Euler(closed ? 78f : 6f, 0f, 0f));
                SetConstantRotationCurve(clip, $"{f}_Proximal/{f}_Intermediate", Quaternion.Euler(closed ? 88f : 8f, 0f, 0f));
                SetConstantRotationCurve(clip, $"{f}_Proximal/{f}_Intermediate/{f}_Distal", Quaternion.Euler(closed ? 62f : 5f, 0f, 0f));
            }

            Quaternion thumb1 = closed
                ? Quaternion.Euler(28f, -12f * mirror, 42f * mirror)
                : Quaternion.Euler(10f, -35f * mirror, 15f * mirror);
            Quaternion thumb2 = closed
                ? Quaternion.Euler(52f, 0f, 0f)
                : Quaternion.Euler(5f, 0f, 0f);

            SetConstantRotationCurve(clip, "Thumb_Proximal", thumb1);
            SetConstantRotationCurve(clip, "Thumb_Proximal/Thumb_Distal", thumb2);

            AssetDatabase.CreateAsset(clip, assetPath);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void SetConstantRotationCurve(AnimationClip clip, string relativePath, Quaternion q)
        {
            clip.SetCurve(relativePath, typeof(Transform), "localRotation.x", AnimationCurve.Constant(0f, 0.25f, q.x));
            clip.SetCurve(relativePath, typeof(Transform), "localRotation.y", AnimationCurve.Constant(0f, 0.25f, q.y));
            clip.SetCurve(relativePath, typeof(Transform), "localRotation.z", AnimationCurve.Constant(0f, 0.25f, q.z));
            clip.SetCurve(relativePath, typeof(Transform), "localRotation.w", AnimationCurve.Constant(0f, 0.25f, q.w));
        }

        private static Material GetOrCreateHandMaterial()
        {
            const string matPath = "Assets/Materials/XR/HandSkin.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat != null)
            {
                return mat;
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(urpLit) { name = "HandSkin" };
            Color skinColor = new Color(0.82f, 0.63f, 0.49f, 1f);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", skinColor);
            }
            else
            {
                mat.color = skinColor;
            }

            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", 0.25f);
            }

            AssetDatabase.CreateAsset(mat, matPath);
            return mat;
        }

        private static Material GetOrCreateSuccessGreenMaterial()
        {
            const string matPath = "Assets/Materials/XR/AssemblageOK_Green.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat != null)
            {
                return mat;
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(urpLit) { name = "AssemblageOK_Green" };
            Color green = new Color(0.14f, 0.88f, 0.36f, 1f);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", green);
            }
            else
            {
                mat.color = green;
            }

            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", green * 0.65f);
            }

            AssetDatabase.CreateAsset(mat, matPath);
            return mat;
        }

        private static InputActionReference FindInputActionReference(InputActionAsset asset, string mapName, string actionName)
        {
            if (asset == null)
            {
                return null;
            }

            string assetPath = AssetDatabase.GetAssetPath(asset);
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            foreach (UnityEngine.Object obj in all)
            {
                if (obj is InputActionReference reference &&
                    reference.action != null &&
                    reference.action.actionMap != null &&
                    string.Equals(reference.action.actionMap.name, mapName, StringComparison.Ordinal) &&
                    string.Equals(reference.action.name, actionName, StringComparison.Ordinal))
                {
                    return reference;
                }
            }

            return null;
        }

        private static void HidePlaceholderMesh(string objectName)
        {
            GameObject obj = GameObject.Find(objectName);
            if (obj == null)
            {
                return;
            }

            Renderer r = obj.GetComponent<Renderer>();
            if (r != null)
            {
                r.enabled = false;
                EditorUtility.SetDirty(r);
            }
        }

        private static void BuildVrAvatar(GameObject originGo, Camera xrCam)
        {
            if (originGo == null)
            {
                return;
            }

            Transform leftController = FindChildByExactName(originGo.transform, "Left Controller");
            Transform rightController = FindChildByExactName(originGo.transform, "Right Controller");

            HajjVRAvatar existingAvatar = originGo.GetComponentInChildren<HajjVRAvatar>(true);
            if (existingAvatar == null)
            {
                GameObject avatarGo = new GameObject("Hajj VR Avatar (Ihram)");
                avatarGo.transform.SetParent(originGo.transform, false);
                existingAvatar = avatarGo.AddComponent<HajjVRAvatar>();

                GameObject torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                torso.name = "Ihram Torso";
                torso.transform.SetParent(avatarGo.transform, false);
                torso.transform.localScale = new Vector3(0.36f, 0.34f, 0.24f);
                UnityEngine.Object.DestroyImmediate(torso.GetComponent<Collider>());
            }

            // Retire les anciennes spheres de mains statiques si presentes (remplacees par HandVisual_L/R animees)
            Transform oldLeft = existingAvatar.transform.Find("Left Hand Visual");
            if (oldLeft != null)
            {
                UnityEngine.Object.DestroyImmediate(oldLeft.gameObject);
            }

            Transform oldRight = existingAvatar.transform.Find("Right Hand Visual");
            if (oldRight != null)
            {
                UnityEngine.Object.DestroyImmediate(oldRight.gameObject);
            }

            Transform existingTorso = existingAvatar.transform.Find("Ihram Torso");
            existingAvatar.Configure(
                xrCam != null ? xrCam.transform : null,
                leftController,
                rightController,
                existingTorso,
                null,
                null);

            PrefabUtility.SaveAsPrefabAsset(existingAvatar.gameObject, "Assets/Prefabs/XR/HajjVRAvatar.prefab");
        }

        private static RitualWorkshopCoordinator BuildRitualWorkshopAndPrefabs(
            Scene scene,
            XRInteractionManager interactionManager,
            Dictionary<RitualMilestoneId, int> tokenLayerBits)
        {
            GameObject interactablesRoot = GameObject.Find("_Interactables");
            if (interactablesRoot == null)
            {
                interactablesRoot = new GameObject("_Interactables");
            }

            Vector3 workshopPos = new Vector3(0f, 0f, -11.5f);
            Transform existingWorkshop = interactablesRoot.transform.Find("RitualOrientationWorkshop");
            if (existingWorkshop != null)
            {
                workshopPos = existingWorkshop.position;
                UnityEngine.Object.DestroyImmediate(existingWorkshop.gameObject);
            }

            GameObject workshopGo = new GameObject("RitualOrientationWorkshop");
            workshopGo.transform.SetParent(interactablesRoot.transform, false);
            workshopGo.transform.position = workshopPos;
            RitualWorkshopCoordinator coordinator = workshopGo.AddComponent<RitualWorkshopCoordinator>();

            // PDF 2 section 3.4 & Chapitre 6 section 0 : table a hauteur humaine ~0,75 m
            GameObject table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            table.name = "Orientation Table";
            table.transform.SetParent(workshopGo.transform, false);
            table.transform.localPosition = new Vector3(0f, 0.375f, 0f);
            table.transform.localScale = new Vector3(2.4f, 0.75f, 1.1f);

            List<RitualSocketSlot> sockets = new List<RitualSocketSlot>(WorkshopMilestones.Length);
            for (int i = 0; i < WorkshopMilestones.Length; i++)
            {
                var m = WorkshopMilestones[i];
                int dedicatedBit = tokenLayerBits.TryGetValue(m.id, out int b) ? b : (1 << m.slotIndex);

                // Socket (Chapitre 6 sections 3.1 & 3.2)
                GameObject socketGo = new GameObject($"Socket_{m.id}");
                socketGo.transform.SetParent(workshopGo.transform, false);
                socketGo.transform.localPosition = new Vector3(m.xOffset, 0.84f, 0.24f);
                socketGo.transform.localRotation = Quaternion.identity;
                socketGo.transform.localScale = Vector3.one;

                BoxCollider socketTrigger = socketGo.AddComponent<BoxCollider>();
                socketTrigger.isTrigger = true;
                socketTrigger.size = new Vector3(0.18f, 0.18f, 0.18f);

                Transform attachPose = CreatePivot(socketGo.transform, "AttachPose", Vector3.zero, Quaternion.identity);

                RitualSocketSlot slot = socketGo.AddComponent<RitualSocketSlot>();
                slot.interactionManager = interactionManager;
                slot.socketActive = true;
                slot.hoverSocketSnapping = false;
                slot.attachTransform = attachPose;
                slot.interactionLayers = dedicatedBit; // Calque dedie UNIQUEMENT (Default decoche)

                GameObject indicator = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                indicator.name = "SocketIndicator";
                indicator.transform.SetParent(socketGo.transform, false);
                indicator.transform.localPosition = new Vector3(0f, -0.08f, 0f);
                indicator.transform.localScale = new Vector3(0.22f, 0.015f, 0.22f);
                UnityEngine.Object.DestroyImmediate(indicator.GetComponent<Collider>());

                slot.Configure(m.id, indicator.GetComponent<Renderer>());
                EditorUtility.SetDirty(slot);
                sockets.Add(slot);

                // Jeton saisissable (Chapitre 6 sections 2.1, 2.3 & 3.2)
                GameObject tokenGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tokenGo.name = $"Token_{m.id}";
                tokenGo.transform.SetParent(workshopGo.transform, false);
                tokenGo.transform.localPosition = new Vector3(m.xOffset, 0.83f, -0.26f);
                tokenGo.transform.localScale = new Vector3(0.14f, 0.14f, 0.14f);

                BoxCollider tokenCollider = tokenGo.GetComponent<BoxCollider>();
                tokenCollider.isTrigger = false;

                Rigidbody rb = tokenGo.AddComponent<Rigidbody>();
                rb.mass = 0.2f;
                rb.useGravity = true;
                rb.isKinematic = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;

                Transform gripPose = CreatePivot(tokenGo.transform, "GripPose", Vector3.zero, Quaternion.identity);

                XRGrabInteractable grab = tokenGo.AddComponent<XRGrabInteractable>();
                grab.interactionManager = interactionManager;
                grab.selectMode = InteractableSelectMode.Single;
                grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
                grab.addDefaultGrabTransformers = true;
                grab.attachTransform = gripPose;
                grab.useDynamicAttach = false;
                grab.trackPosition = true;
                grab.trackRotation = true;
                grab.colliders.Clear();
                grab.colliders.Add(tokenCollider);
                grab.interactionLayers = dedicatedBit; // Calque dedie UNIQUEMENT (Default decoche)

                tokenGo.AddComponent<GrabLogger>();

                RitualTokenInteractable token = tokenGo.AddComponent<RitualTokenInteractable>();
                token.Configure(m.id, m.ar, m.fr);

                PrefabUtility.SaveAsPrefabAsset(tokenGo, $"Assets/Prefabs/Interactables/Token_{m.id}.prefab");
            }

            coordinator.SetSlots(sockets.ToArray());

            // Chapitre 6 section 3.3 : ValidationAssemblage + sphere verte AssemblageOK (inactive au depart, sans collider)
            GameObject validationGo = new GameObject("ValidationAssemblage");
            validationGo.transform.SetParent(workshopGo.transform, false);
            validationGo.transform.localPosition = Vector3.zero;
            AssemblyStatus assemblyStatus = validationGo.AddComponent<AssemblyStatus>();

            GameObject okSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            okSphere.name = "AssemblageOK";
            okSphere.transform.SetParent(workshopGo.transform, false);
            okSphere.transform.localPosition = new Vector3(0f, 1.15f, 0.24f);
            okSphere.transform.localScale = Vector3.one * 0.16f;
            UnityEngine.Object.DestroyImmediate(okSphere.GetComponent<Collider>());
            Renderer okRenderer = okSphere.GetComponent<Renderer>();
            if (okRenderer != null)
            {
                okRenderer.sharedMaterial = GetOrCreateSuccessGreenMaterial();
            }

            okSphere.SetActive(false);
            assemblyStatus.Configure(sockets.Cast<XRSocketInteractor>().ToArray(), okSphere);
            EditorUtility.SetDirty(assemblyStatus);

            // Livret de Douas saisissable en VR (AA3.4)
            GameObject bookGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bookGo.name = "DuaBook";
            bookGo.transform.SetParent(workshopGo.transform, false);
            bookGo.transform.localPosition = new Vector3(0f, 0.78f, 0f);
            bookGo.transform.localScale = new Vector3(0.24f, 0.04f, 0.32f);

            BoxCollider bookCol = bookGo.GetComponent<BoxCollider>();
            bookCol.isTrigger = false;

            Rigidbody bookRb = bookGo.AddComponent<Rigidbody>();
            bookRb.mass = 0.2f;
            bookRb.useGravity = true;
            bookRb.isKinematic = false;
            bookRb.interpolation = RigidbodyInterpolation.Interpolate;

            Transform bookGrip = CreatePivot(bookGo.transform, "GripPose", Vector3.zero, Quaternion.identity);

            XRGrabInteractable bookGrab = bookGo.AddComponent<XRGrabInteractable>();
            bookGrab.interactionManager = interactionManager;
            bookGrab.selectMode = InteractableSelectMode.Single;
            bookGrab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            bookGrab.addDefaultGrabTransformers = true;
            bookGrab.attachTransform = bookGrip;
            bookGrab.useDynamicAttach = false;
            bookGrab.trackPosition = true;
            bookGrab.trackRotation = true;
            bookGrab.colliders.Clear();
            bookGrab.colliders.Add(bookCol);
            bookGrab.interactionLayers = 1 << 0; // Default

            bookGo.AddComponent<GrabLogger>();
            PrefabUtility.SaveAsPrefabAsset(bookGo, "Assets/Prefabs/Interactables/DuaBook.prefab");

            // Systeme de nettoyage autour de la Kaaba : 8 sacs poubelle (garbage-bag) + 1 poubelle (garbage-can)
            BuildKaabaCleanupSystem(scene, interactablesRoot.transform, workshopPos, interactionManager);

            PrefabUtility.SaveAsPrefabAsset(workshopGo, "Assets/Prefabs/Interactables/RitualOrientationWorkshop.prefab");
            return coordinator;
        }

        private static void BuildKaabaCleanupSystem(
            Scene scene,
            Transform interactablesRoot,
            Vector3 workshopPos,
            XRInteractionManager interactionManager)
        {
            Transform existing = interactablesRoot.Find("KaabaCleanupSystem");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject systemGo = new GameObject("KaabaCleanupSystem");
            systemGo.transform.SetParent(interactablesRoot, false);
            systemGo.transform.position = Vector3.zero;
            GarbageCleanupManager manager = systemGo.AddComponent<GarbageCleanupManager>();

            // 1. Poubelle (Assets/Resources/garbage-can/source/LP.fbx) placee bien visible a droite de la table
            GameObject binGo = new GameObject("GarbageCan_Main");
            binGo.transform.SetParent(systemGo.transform, false);
            binGo.transform.position = new Vector3(workshopPos.x + 2.35f, 0f, workshopPos.z + 0.35f);
            binGo.transform.rotation = Quaternion.identity;
            binGo.transform.localScale = Vector3.one;

            // Zone de depot trigger couvrant l'ouverture et le dessus de la poubelle
            BoxCollider binTrigger = binGo.AddComponent<BoxCollider>();
            binTrigger.isTrigger = true;
            binTrigger.center = new Vector3(0f, 0.85f, 0f);
            binTrigger.size = new Vector3(0.95f, 1.35f, 0.95f);

            // Visuel importe garbage-can/source/LP.fbx
            GameObject canPrefab = Resources.Load<GameObject>("garbage-can/source/LP");
            if (canPrefab != null)
            {
                GameObject canVisual = (GameObject)PrefabUtility.InstantiatePrefab(canPrefab, binGo.transform);
                canVisual.name = "GarbageCan_ImportedModel";
                Material canMat = GetOrCreatePbrUrpMaterial(
                    "GarbageCan_PBR",
                    "garbage-can/textures/LP_DefaultMaterial_BaseColor",
                    "garbage-can/textures/LP_DefaultMaterial_Normal",
                    "garbage-can/textures/LP_DefaultMaterial_AO",
                    0.35f,
                    0.25f);
                ApplyModelMaterialAndRemoveColliders(canVisual, canMat);
                FitVisualToTargetHeight(canVisual, 1.15f, Vector3.zero);
            }
            else
            {
                GameObject fallbackCan = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                fallbackCan.name = "GarbageCanFallback";
                fallbackCan.transform.SetParent(binGo.transform, false);
                fallbackCan.transform.localPosition = new Vector3(0f, 0.52f, 0f);
                fallbackCan.transform.localScale = new Vector3(0.62f, 0.52f, 0.62f);
                UnityEngine.Object.DestroyImmediate(fallbackCan.GetComponent<Collider>());
                Renderer r = fallbackCan.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = GetOrCreateSimpleUrpMaterial("GarbageCanFallbackMat", new Color(0.18f, 0.45f, 0.25f, 1f), 0.35f);
                }
            }

            // Anneau vert au sol pour reperer facilement la poubelle
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "BinHighlightRing";
            ring.transform.SetParent(binGo.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            ring.transform.localScale = new Vector3(1.15f, 0.02f, 1.15f);
            UnityEngine.Object.DestroyImmediate(ring.GetComponent<Collider>());
            Renderer ringRenderer = ring.GetComponent<Renderer>();
            if (ringRenderer != null)
            {
                ringRenderer.sharedMaterial = GetOrCreateSimpleUrpMaterial("GarbageBinRingMat", new Color(0.18f, 0.72f, 0.36f, 1f), 0.3f);
            }

            GarbageBinReceiver receiver = binGo.AddComponent<GarbageBinReceiver>();
            receiver.Configure(manager, ringRenderer);
            PrefabUtility.SaveAsPrefabAsset(binGo, "Assets/Prefabs/Interactables/GarbageCan.prefab");

            // 2. 8 sacs poubelle (garbage-bag) places dans l'espace vide de la cour (LOIN des pelerins qui tournent autour de la Kaaba)
            GameObject bagPrefab = Resources.Load<GameObject>("garbage-bag/source/Extracted/Garbage_Bag");
            Material bagMat = GetOrCreatePbrUrpMaterial(
                "GarbageBag_PBR",
                "garbage-bag/textures/Garbage_Bag_Albedo",
                "garbage-bag/textures/Garbage_Bag_Normal",
                "garbage-bag/textures/Garbage_Bag_AO",
                0.42f,
                0.05f);

            // Positions dans l'esplanade libre autour de la table et de la poubelle (hors des couloirs de Tawaf)
            Vector3[] openCourtyardOffsets =
            {
                new Vector3(-2.4f, 0.24f, -0.8f),
                new Vector3(-3.8f, 0.24f, -1.6f),
                new Vector3(-5.2f, 0.24f, -0.4f),
                new Vector3(-6.4f, 0.24f, -1.9f),
                new Vector3( 3.6f, 0.24f, -0.6f),
                new Vector3( 4.8f, 0.24f, -1.8f),
                new Vector3( 6.0f, 0.24f, -0.5f),
                new Vector3( 1.9f, 0.24f, -2.0f)
            };

            List<GarbageItem> items = new List<GarbageItem>(openCourtyardOffsets.Length);
            GameObject prefabTemplate = null;

            for (int i = 0; i < openCourtyardOffsets.Length; i++)
            {
                Vector3 pos = new Vector3(
                    workshopPos.x + openCourtyardOffsets[i].x,
                    openCourtyardOffsets[i].y,
                    workshopPos.z + openCourtyardOffsets[i].z);
                float angleDeg = i * 47f + 15f;

                GameObject bagGo = new GameObject($"GarbageBag_{i + 1:00}");
                bagGo.transform.SetParent(systemGo.transform, false);
                bagGo.transform.position = pos;
                bagGo.transform.rotation = Quaternion.Euler(0f, angleDeg + 35f, 0f);
                bagGo.transform.localScale = Vector3.one;

                BoxCollider bagCol = bagGo.AddComponent<BoxCollider>();
                bagCol.isTrigger = false;
                bagCol.center = Vector3.zero;
                bagCol.size = new Vector3(0.42f, 0.46f, 0.42f);

                Rigidbody bagRb = bagGo.AddComponent<Rigidbody>();
                bagRb.mass = 0.25f;
                bagRb.useGravity = true;
                bagRb.isKinematic = false;
                bagRb.interpolation = RigidbodyInterpolation.Interpolate;

                if (bagPrefab != null)
                {
                    GameObject bagVisual = (GameObject)PrefabUtility.InstantiatePrefab(bagPrefab, bagGo.transform);
                    bagVisual.name = "GarbageBag_ImportedModel";
                    ApplyModelMaterialAndRemoveColliders(bagVisual, bagMat);
                    FitVisualToTargetHeight(bagVisual, 0.48f, new Vector3(0f, -0.23f, 0f));
                }
                else
                {
                    GameObject fallbackBag = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    fallbackBag.name = "GarbageBagFallback";
                    fallbackBag.transform.SetParent(bagGo.transform, false);
                    fallbackBag.transform.localScale = new Vector3(0.38f, 0.42f, 0.38f);
                    UnityEngine.Object.DestroyImmediate(fallbackBag.GetComponent<Collider>());
                    Renderer r = fallbackBag.GetComponent<Renderer>();
                    if (r != null)
                    {
                        r.sharedMaterial = GetOrCreateSimpleUrpMaterial("GarbageBagFallbackMat", new Color(0.14f, 0.16f, 0.18f, 1f), 0.45f);
                    }
                }

                Transform bagGrip = CreatePivot(bagGo.transform, "GripPose", Vector3.zero, Quaternion.identity);

                XRGrabInteractable grab = bagGo.AddComponent<XRGrabInteractable>();
                grab.interactionManager = interactionManager;
                grab.selectMode = InteractableSelectMode.Single;
                grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
                grab.addDefaultGrabTransformers = true;
                grab.attachTransform = bagGrip;
                grab.useDynamicAttach = false;
                grab.trackPosition = true;
                grab.trackRotation = true;
                grab.colliders.Clear();
                grab.colliders.Add(bagCol);
                grab.interactionLayers = 1 << 0; // Default : saisissable des deux mains (proche et loin)

                bagGo.AddComponent<GrabLogger>();
                GarbageItem item = bagGo.AddComponent<GarbageItem>();
                item.Configure($"Sac poubelle {i + 1}");
                items.Add(item);

                if (prefabTemplate == null)
                {
                    prefabTemplate = bagGo;
                }
            }

            if (prefabTemplate != null)
            {
                PrefabUtility.SaveAsPrefabAsset(prefabTemplate, "Assets/Prefabs/Interactables/GarbageBag.prefab");
            }

            manager.Configure(items.ToArray(), receiver);
            EditorUtility.SetDirty(manager);
        }

        private static void ApplyModelMaterialAndRemoveColliders(GameObject modelRoot, Material targetMat)
        {
            foreach (Camera cam in modelRoot.GetComponentsInChildren<Camera>(true))
            {
                UnityEngine.Object.DestroyImmediate(cam);
            }

            foreach (Light light in modelRoot.GetComponentsInChildren<Light>(true))
            {
                UnityEngine.Object.DestroyImmediate(light);
            }

            foreach (Collider col in modelRoot.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            if (targetMat == null)
            {
                return;
            }

            foreach (Renderer r in modelRoot.GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < slots.Length; i++)
                {
                    slots[i] = targetMat;
                }

                r.sharedMaterials = slots;
            }
        }

        private static void FitVisualToTargetHeight(GameObject visual, float targetHeight, Vector3 desiredBottomLocalPos)
        {
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;

            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            float rawHeight = Mathf.Max(0.001f, bounds.size.y);
            float scale = targetHeight / rawHeight;
            visual.transform.localScale = Vector3.one * scale;

            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            Transform parent = visual.transform.parent;
            Vector3 desiredBottomWorld = parent != null ? parent.TransformPoint(desiredBottomLocalPos) : desiredBottomLocalPos;
            Vector3 currentBottomWorld = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            visual.transform.position += desiredBottomWorld - currentBottomWorld;
        }

        private static Material GetOrCreatePbrUrpMaterial(
            string matName,
            string baseMapResource,
            string normalMapResource,
            string occlusionMapResource,
            float smoothness,
            float metallic)
        {
            string matPath = $"Assets/Materials/XR/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(urpLit) { name = matName };
                AssetDatabase.CreateAsset(mat, matPath);
            }

            Texture2D baseTex = !string.IsNullOrEmpty(baseMapResource) ? Resources.Load<Texture2D>(baseMapResource) : null;
            Texture2D normalTex = !string.IsNullOrEmpty(normalMapResource) ? Resources.Load<Texture2D>(normalMapResource) : null;
            Texture2D occTex = !string.IsNullOrEmpty(occlusionMapResource) ? Resources.Load<Texture2D>(occlusionMapResource) : null;

            if (baseTex != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", baseTex);
            }

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", Color.white);
            }

            if (normalTex != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normalTex);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (occTex != null && mat.HasProperty("_OcclusionMap"))
            {
                mat.SetTexture("_OcclusionMap", occTex);
            }

            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }

            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", metallic);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateSimpleUrpMaterial(string name, Color color, float smoothness)
        {
            string matPath = $"Assets/Materials/XR/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat != null)
            {
                return mat;
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(urpLit) { name = name };
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            else
            {
                mat.color = color;
            }

            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }

            AssetDatabase.CreateAsset(mat, matPath);
            return mat;
        }

        private static HajarAlAswadTrigger BuildHajarAlAswadTrigger(Scene scene, GameObject xrOrigin)
        {
            GameObject env = GameObject.Find("_Environment");
            Transform parent = env != null ? env.transform : null;
            GameObject existing = GameObject.Find("HajarAlAswad_LapTrigger");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing);
            }

            GameObject triggerGo = new GameObject("HajarAlAswad_LapTrigger");
            if (parent != null)
            {
                triggerGo.transform.SetParent(parent, false);
            }

            triggerGo.transform.position = new Vector3(8.8f, 1.2f, 3.2f);
            triggerGo.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            BoxCollider col = triggerGo.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(1.8f, 3.0f, 13.0f);

            HajarAlAswadTrigger lapTrigger = triggerGo.AddComponent<HajarAlAswadTrigger>();
            GameObject kaaba = GameObject.Find("Kaaba (bloc de demonstration)");
            lapTrigger.Configure(kaaba != null ? kaaba.transform : null, xrOrigin != null ? xrOrigin.transform : null, 1);

            PrefabUtility.SaveAsPrefabAsset(triggerGo, "Assets/Prefabs/Environment/HajarAlAswadTrigger.prefab");
            return lapTrigger;
        }

        private static WorldDialogueView BuildWorldDialogueBoardPrefab(Scene scene)
        {
            GameObject uiRoot = GameObject.Find("_UI");
            if (uiRoot == null)
            {
                uiRoot = new GameObject("_UI");
            }

            Vector3 boardPos = new Vector3(0f, 2.25f, -9.8f);
            Transform existing = uiRoot.transform.Find("WorldDialogueBoard");
            if (existing != null)
            {
                boardPos = existing.position;
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject boardGo = new GameObject("WorldDialogueBoard");
            boardGo.transform.SetParent(uiRoot.transform, false);
            boardGo.transform.position = boardPos;
            boardGo.transform.localScale = Vector3.one * 0.0022f;

            Canvas canvas = boardGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform canvasRect = boardGo.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(1100f, 520f);

            boardGo.AddComponent<GraphicRaycaster>();
            boardGo.AddComponent<TrackedDeviceGraphicRaycaster>();
            WorldDialogueView view = boardGo.AddComponent<WorldDialogueView>();

            Image bg = boardGo.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.055f, 0.07f, 0.92f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Text header = CreateUiText(boardGo.transform, "StatusHeader", font, 28, new Vector2(0f, 195f), new Vector2(1020f, 60f), new Color(1f, 0.86f, 0.45f));
            Text dialogue = CreateUiText(boardGo.transform, "ArabicDialogue", font, 40, new Vector2(0f, 35f), new Vector2(1020f, 220f), Color.white);
            Text laps = CreateUiText(boardGo.transform, "LapSummary", font, 26, new Vector2(0f, -110f), new Vector2(1020f, 50f), new Color(0.75f, 0.92f, 0.85f));

            Button nextBtn = CreateUiButton(boardGo.transform, "NextStepButton", "Suivant / التالي", font, new Vector2(-300f, -195f), new Vector2(280f, 70f), out _);
            Button replayBtn = CreateUiButton(boardGo.transform, "ReplayAudioButton", "Audio / إعادة", font, new Vector2(0f, -195f), new Vector2(260f, 70f), out _);
            Button comfortBtn = CreateUiButton(boardGo.transform, "ComfortButton", "Confort : Continu + Vignette", font, new Vector2(310f, -195f), new Vector2(320f, 70f), out Text comfortLabel);

            view.ConfigureReferences(dialogue, header, laps, nextBtn, replayBtn, comfortBtn, comfortLabel);
            PrefabUtility.SaveAsPrefabAsset(boardGo, "Assets/Prefabs/UI/WorldDialogueBoard.prefab");
            return view;
        }

        private static void WireManagers(
            Scene scene,
            HajjScenarioSO scenario,
            GameObject xrOrigin,
            RitualWorkshopCoordinator workshop,
            HajarAlAswadTrigger lapTrigger,
            WorldDialogueView dialogueView)
        {
            HajjGuideManager guide = FindInScene<HajjGuideManager>(scene);
            if (guide != null)
            {
                SerializedObject so = new SerializedObject(guide);
                so.FindProperty("scenarioAsset").objectReferenceValue = scenario;

                GameObject mainCam = GameObject.Find("_Cameras/Main Camera") ?? FindNonRigMainCamera(xrOrigin);
                if (mainCam != null)
                {
                    so.FindProperty("desktopCamera").objectReferenceValue = mainCam.GetComponent<Camera>();
                }

                XRModeManager modeManager = FindInScene<XRModeManager>(scene);
                so.FindProperty("xrModeManager").objectReferenceValue = modeManager;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            HajjTawafDemo demo = FindInScene<HajjTawafDemo>(scene);
            if (demo != null)
            {
                SerializedObject demoSo = new SerializedObject(demo);
                GameObject mainCam = GameObject.Find("_Cameras/Main Camera") ?? FindNonRigMainCamera(xrOrigin);
                if (mainCam != null)
                {
                    demoSo.FindProperty("desktopCamera").objectReferenceValue = mainCam.GetComponent<Camera>();
                }

                if (xrOrigin != null)
                {
                    demoSo.FindProperty("xrOrigin").objectReferenceValue = xrOrigin.transform;
                    Camera xrCam = xrOrigin.GetComponentInChildren<Camera>(true);
                    demoSo.FindProperty("xrCamera").objectReferenceValue = xrCam;
                }

                TawafPath path = FindInScene<TawafPath>(scene);
                demoSo.FindProperty("tawafPath").objectReferenceValue = path;
                SerializedProperty desktopProp = demoSo.FindProperty("startInDesktopMode");
                if (desktopProp != null)
                {
                    desktopProp.boolValue = false;
                }

                SerializedProperty lapsProp = demoSo.FindProperty("tawafLaps");
                if (lapsProp != null)
                {
                    lapsProp.intValue = 1;
                }

                demoSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static GameObject FindNonRigMainCamera(GameObject xrOrigin)
        {
            foreach (Camera cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                if (xrOrigin != null && cam.transform.IsChildOf(xrOrigin.transform))
                {
                    continue;
                }

                return cam.gameObject;
            }

            return null;
        }

        private static GameObject FindSimulatorPrefab()
        {
            const string exactPath = "Assets/Samples/XR Interaction Toolkit/3.6.1/XR Interaction Simulator/XR Interaction Simulator.prefab";
            GameObject direct = AssetDatabase.LoadAssetAtPath<GameObject>(exactPath);
            if (direct != null && direct.GetComponent<XRInteractionSimulator>() != null)
            {
                return direct;
            }

            string[] guids = AssetDatabase.FindAssets("XR Interaction Simulator t:Prefab");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.Equals(Path.GetFileName(path), "XR Interaction Simulator.prefab", StringComparison.Ordinal))
                {
                    continue;
                }

                GameObject candidate = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (candidate != null && candidate.GetComponent<XRInteractionSimulator>() != null)
                {
                    return candidate;
                }
            }

            return null;
        }

        private static GameObject FindStarterAssetsRigPrefab()
        {
            string[] guids = AssetDatabase.FindAssets("XR Origin (XR Rig) t:Prefab");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("Starter Assets") && !path.Contains("AR Starter Assets"))
                {
                    return AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
            }

            return null;
        }

        private static Transform FindChildContains(Transform root, string partialName)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.Contains(partialName, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }

            return null;
        }

        private static Transform FindChildByExactName(Transform root, string exactName)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(child.name, exactName, StringComparison.Ordinal))
                {
                    return child;
                }
            }

            return null;
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static Text CreateUiText(Transform parent, string name, Font font, int size, Vector2 pos, Vector2 sizeDelta, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = sizeDelta;
            Text txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.supportRichText = false;
            return txt;
        }

        private static Button CreateUiButton(
            Transform parent,
            string name,
            string label,
            Font font,
            Vector2 pos,
            Vector2 sizeDelta,
            out Text labelComponent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = sizeDelta;

            Image img = go.GetComponent<Image>();
            img.color = new Color(0.16f, 0.36f, 0.42f, 1f);

            Button btn = go.GetComponent<Button>();
            labelComponent = CreateUiText(go.transform, "Label", font, 22, Vector2.zero, sizeDelta, Color.white);
            labelComponent.text = label;
            return btn;
        }
    }
}
