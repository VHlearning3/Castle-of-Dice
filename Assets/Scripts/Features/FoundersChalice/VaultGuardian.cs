using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>
    /// The Founder's Guardian: the ghostly knight beside the altar. Speaks the vault's lines as overhead barks and,
    /// when talked to, a short conversation that fits the puzzle's phase.
    /// </summary>
    public class VaultGuardian : Interactable
    {
        [Tooltip("Where the Guardian's speech bubble floats (above the head).")]
        [SerializeField] private Transform barkAnchor;

        private SpeechBubble bubble;
        private readonly List<DialogueNodeSO> nodes = new List<DialogueNodeSO>(4);

        public Transform BarkAnchor
        {
            get => barkAnchor;
            set => barkAnchor = value;
        }

        protected override void Awake()
        {
            base.Awake();
            if (string.IsNullOrEmpty(promptMessage) || promptMessage == "Interact") promptMessage = "Speak with the Guardian";
            interactionRadius = Mathf.Max(interactionRadius, 3.5f);
        }

        /// <summary>Shows a line over the Guardian's head.</summary>
        public void Bark(string text, float seconds = 4.5f)
        {
            if (string.IsNullOrEmpty(text)) return;
            UI.CombatUIController.Instance?.LogCombatMessage("<color=#9FC8FF>" + ChaliceVaultTexts.GuardianName + ":</color> " + text);
            if (!isActiveAndEnabled) return; // the ghost has stepped aside (his fighting form took his place)
            if (bubble == null)
            {
                Transform anchor = barkAnchor != null ? barkAnchor : transform;
                bubble = anchor.GetComponent<SpeechBubble>();
                if (bubble == null) bubble = anchor.gameObject.AddComponent<SpeechBubble>();
            }
            bubble.Show(text, seconds);
        }

        /// <summary>Opens a conversation with one line and a single way out.</summary>
        public void Say(string text, PlayerUnit player = null)
        {
            DialogueController dialogue = DialogueController.Instance;
            if (dialogue == null)
            {
                Bark(text);
                return;
            }
            DialogueNodeSO node = NewNode(text);
            node.SetOptions(new List<DialogueOption> { new DialogueOption("[Leave]", null, false, 10, "", null, DialogueActionTrigger.TAG_CLOSE_DIALOGUE) });
            dialogue.StartDialogue(node, player != null ? player : Party.Leader);
        }

        public override void Interact(PlayerUnit player)
        {
            switch (ChaliceVaultState.Phase)
            {
                case VaultPhase.Sealed:
                case VaultPhase.Active:
                    Say(ChaliceVaultTexts.GuardianIntro, player);
                    break;
                case VaultPhase.Resolved:
                    Say(ChaliceVaultTexts.GuardianAfterResolved, player);
                    break;
                case VaultPhase.GuardianDefeated:
                    Say(ChaliceVaultTexts.GuardianAfterDefeat, player);
                    break;
                default:
                    Bark(ChaliceVaultTexts.GuardianHostile);
                    break;
            }
        }

        /// <summary>A conversation node owned by the Guardian (destroyed with it).</summary>
        public DialogueNodeSO NewNode(string text)
        {
            DialogueNodeSO node = ScriptableObject.CreateInstance<DialogueNodeSO>();
            node.hideFlags = HideFlags.DontSave;
            node.Initialize(ChaliceVaultTexts.GuardianName, text, null, false);
            nodes.Add(node);
            if (nodes.Count > 16)
            {
                if (nodes[0] != null) Destroy(nodes[0]);
                nodes.RemoveAt(0);
            }
            return node;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i] == null) continue;
                if (Application.isPlaying) Destroy(nodes[i]);
                else DestroyImmediate(nodes[i]);
            }
            nodes.Clear();
        }
    }
}
