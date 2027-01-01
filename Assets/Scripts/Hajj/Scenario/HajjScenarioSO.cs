using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hajj.Scenario
{
    public enum TutorialState
    {
        Intro,
        Explanation,
        Dialogue,
        PracticeWorkshop,
        Action,
        Completed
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
    public sealed class HajjDialogueStep
    {
        [SerializeField] private TutorialState state = TutorialState.Explanation;
        [SerializeField] private DialogueSpeaker speaker = DialogueSpeaker.Manager;
        [SerializeField, TextArea(2, 4)] private string arabicText;
        [SerializeField, TextArea(1, 3)] private string frenchSummary;
        [SerializeField] private AudioClip voiceClip;
        [SerializeField] private PilgrimCommand pilgrimCommand = PilgrimCommand.None;
        [SerializeField] private bool requiresRitualAnchoring;

        public TutorialState State => state;
        public DialogueSpeaker Speaker => speaker;
        public string ArabicText => arabicText;
        public string FrenchSummary => frenchSummary;
        public AudioClip VoiceClip => voiceClip;
        public PilgrimCommand PilgrimCommand => pilgrimCommand;
        public bool RequiresRitualAnchoring => requiresRitualAnchoring;

        public HajjDialogueStep() { }

        public HajjDialogueStep(
            TutorialState state,
            DialogueSpeaker speaker,
            string arabicText,
            string frenchSummary,
            PilgrimCommand pilgrimCommand,
            AudioClip voiceClip = null,
            bool requiresRitualAnchoring = false)
        {
            this.state = state;
            this.speaker = speaker;
            this.arabicText = arabicText;
            this.frenchSummary = frenchSummary;
            this.pilgrimCommand = pilgrimCommand;
            this.voiceClip = voiceClip;
            this.requiresRitualAnchoring = requiresRitualAnchoring;
        }
    }

    /// <summary>
    /// Donnees decouplees du scenario pedagogique Hajj Tawaf.
    /// Permet de modifier les etapes sans editer la scene.
    /// </summary>
    [CreateAssetMenu(fileName = "HajjScenario_Tawaf", menuName = "Hajj XR/Scenario Data")]
    public sealed class HajjScenarioSO : ScriptableObject
    {
        [SerializeField] private List<HajjDialogueStep> steps = new List<HajjDialogueStep>();

        public IReadOnlyList<HajjDialogueStep> Steps => steps;

        public void SetSteps(IEnumerable<HajjDialogueStep> newSteps)
        {
            steps.Clear();
            if (newSteps != null)
            {
                steps.AddRange(newSteps);
            }
        }
    }
}
