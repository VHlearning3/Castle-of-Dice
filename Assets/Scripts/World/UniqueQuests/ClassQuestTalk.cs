using System;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Dialogue;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Code-built conversations for the talking quests (cleric's graves, druid's wolf, warlock's sigils; 2026-12-03).
    /// Nodes are made at runtime (DontSave) and freed when the next talk starts. Choices made with
    /// <see cref="Choice"/> run C# through <see cref="DialogueOption.Handler"/>, so a quest can roll its own
    /// <see cref="ClassQuestRoll"/> check inside the talk and branch on the result.
    /// </summary>
    public sealed class ClassQuestTalk
    {
        private readonly List<DialogueNodeSO> nodes = new List<DialogueNodeSO>();

        /// <summary>A line spoken by <paramref name="speaker"/> with its choices.</summary>
        public DialogueNodeSO Node(string speaker, string text, params DialogueOption[] options)
        {
            DialogueNodeSO node = ScriptableObject.CreateInstance<DialogueNodeSO>();
            node.name = "UQ_" + speaker;
            node.hideFlags = HideFlags.DontSave;
            node.Initialize(speaker, text, null, false);
            node.SetOptions(new List<DialogueOption>(options ?? new DialogueOption[0]));
            nodes.Add(node);
            return node;
        }

        /// <summary>A choice that runs <paramref name="onChosen"/> (which then shows the next line or ends the talk).</summary>
        public static DialogueOption Choice(string text, Action onChosen)
        {
            return new DialogueOption(text, null).WithHandler(_ => onChosen?.Invoke());
        }

        /// <summary>A choice that closes the conversation.</summary>
        public static DialogueOption Leave(string text = "[Leave] Step back.")
        {
            return new DialogueOption(text, null, false, 10, "", null, DialogueActionTrigger.TAG_CLOSE_DIALOGUE);
        }

        /// <summary>Opens the conversation at <paramref name="node"/>, with <paramref name="actor"/> rolling its checks.</summary>
        public void Start(DialogueNodeSO node, PlayerUnit actor)
        {
            Clear(node);
            DialogueController.Instance?.StartDialogue(node, actor);
        }

        /// <summary>Moves the open conversation to <paramref name="node"/> (and shows the window again after a roll).</summary>
        public static void Show(DialogueNodeSO node)
        {
            if (DialogueController.IsAnyDialogueOpen) DialogueController.Instance.ShowNode(node);
        }

        /// <summary>Hides the window while a check's dice roll.</summary>
        public static void HideForCheck()
        {
            if (DialogueController.IsAnyDialogueOpen) DialogueController.Instance.HideForCheck();
        }

        /// <summary>Ends the open conversation.</summary>
        public static void End()
        {
            if (DialogueController.IsAnyDialogueOpen) DialogueController.Instance.EndDialogue();
        }

        /// <summary>Frees the nodes of earlier talks: everything made before <paramref name="first"/>.</summary>
        private void Clear(DialogueNodeSO first)
        {
            int keepFrom = nodes.IndexOf(first);
            if (keepFrom <= 0) return;
            for (int i = 0; i < keepFrom; i++)
            {
                if (nodes[i] == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(nodes[i]);
                else UnityEngine.Object.DestroyImmediate(nodes[i]);
            }
            nodes.RemoveRange(0, keepFrom);
        }
    }
}
