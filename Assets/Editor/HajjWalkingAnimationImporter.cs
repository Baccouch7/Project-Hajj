using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public sealed class HajjWalkingAnimationImporter : AssetPostprocessor
{
    private const string ModelPath = "Assets/Resources/PilgrimModels/Walking.fbx";
    private const string PrayerModelPath = "Assets/Resources/muslim-prayer-islam-salah/source/abdul male.fbx";
    private const string PilgrimObjPath = "Assets/Resources/PilgrimModels/Pilgrim.obj";
    private const string ControllerPath = "Assets/Resources/PilgrimModels/Walking.controller";
    private static bool _updatingController;

    [InitializeOnLoadMethod]
    private static void ConfigureExistingAsset()
    {
        EditorApplication.delayCall += () =>
        {
            bool reimportedAny = EnsureHumanoidLoopImport(ModelPath);
            reimportedAny |= EnsureHumanoidLoopImport(PrayerModelPath);

            AnimatorController existingController = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            bool controllerNeedsPrayerState = existingController == null ||
                !existingController.parameters.Any(p => p.name == "IsPraying");

            if (!reimportedAny && controllerNeedsPrayerState)
            {
                CreateOrUpdateController();
            }

            ModelImporter pilgrimObjImporter = AssetImporter.GetAtPath(PilgrimObjPath) as ModelImporter;
            if (pilgrimObjImporter != null && !pilgrimObjImporter.isReadable)
            {
                pilgrimObjImporter.isReadable = true;
                pilgrimObjImporter.SaveAndReimport();
            }
        };
    }

    private static bool EnsureHumanoidLoopImport(string fbxPath)
    {
        ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null)
        {
            return false;
        }

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips.Length == 0)
        {
            clips = importer.defaultClipAnimations;
        }

        bool requiresReimport =
            importer.animationType != ModelImporterAnimationType.Human ||
            importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel ||
            !importer.importAnimation ||
            !importer.isReadable ||
            clips.Any(clip => !clip.loopTime || !clip.loopPose);

        if (requiresReimport)
        {
            ConfigureImporter(importer, clips);
            importer.SaveAndReimport();
            return true;
        }

        return false;
    }

    private void OnPreprocessModel()
    {
        if (assetPath == PilgrimObjPath && assetImporter is ModelImporter objImporter)
        {
            objImporter.isReadable = true;
            return;
        }

        if ((assetPath != ModelPath && assetPath != PrayerModelPath) ||
            assetImporter is not ModelImporter importer)
        {
            return;
        }

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips.Length == 0)
        {
            clips = importer.defaultClipAnimations;
        }

        ConfigureImporter(importer, clips);
    }

    private static void ConfigureImporter(ModelImporter importer, ModelImporterClipAnimation[] clips)
    {
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        importer.isReadable = true;

        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.loopTime = true;
            clip.loopPose = true;
        }

        importer.clipAnimations = clips;
    }

    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        if (_updatingController ||
            (!importedAssets.Contains(ModelPath) &&
             !importedAssets.Contains(PrayerModelPath) &&
             File.Exists(ControllerPath)))
        {
            return;
        }

        EditorApplication.delayCall += CreateOrUpdateController;
    }

    private static void CreateOrUpdateController()
    {
        if (_updatingController)
        {
            return;
        }

        AnimationClip walkingClip = LoadPrimaryClip(ModelPath);
        if (walkingClip == null)
        {
            Debug.LogError($"HajjWalkingAnimationImporter : aucun clip de marche exploitable trouvé dans {ModelPath}.");
            return;
        }

        AnimationClip prayerClip = LoadPrimaryClip(PrayerModelPath);

        _updatingController = true;
        try
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState walkingState = FindOrAddState(stateMachine, "Walking");
            walkingState.motion = walkingClip;
            stateMachine.defaultState = walkingState;

            if (!controller.parameters.Any(parameter => parameter.name == "IsWalking"))
            {
                controller.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);
            }

            if (!controller.parameters.Any(parameter => parameter.name == "IsPraying"))
            {
                controller.AddParameter("IsPraying", AnimatorControllerParameterType.Bool);
            }

            if (prayerClip != null)
            {
                AnimatorState prayingState = FindOrAddState(stateMachine, "Praying");
                prayingState.motion = prayerClip;
                EnsureBoolTransition(walkingState, prayingState, "IsPraying", true);
                EnsureBoolTransition(prayingState, walkingState, "IsPraying", false);
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            _updatingController = false;
        }
    }

    private static AnimationClip LoadPrimaryClip(string fbxPath)
    {
        return AssetDatabase.LoadAllAssetsAtPath(fbxPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(clip => clip.length > 0.1f && !clip.name.StartsWith("__", StringComparison.Ordinal));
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
            if (t.destinationState == to && t.conditions.Any(c => c.parameter == param))
            {
                return;
            }
        }

        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0.2f;
        transition.AddCondition(expected ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, param);
    }
}
