using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The Tower's north wall listens for the tavern elf's magic word (Vili 2026-10-12). Once the rune challenge is
    /// done and the hero has drunk the Giant's Elixir, the wall whispers and offers three two-part words
    /// (<see cref="MirrorTwinQuest.WordChoices"/>). The right one (<see cref="MirrorTwinQuest.MagicWord"/>) opens
    /// the mirror room; a wrong one silences the wall until the tavern elf teaches the word again for gold
    /// (<see cref="MirrorTwinQuest.TryBuyWordAgain"/>, Vili 2026-12-03). Saying nothing spends no try, and
    /// the wall can be spoken to again. Attached at runtime by <see cref="TowerMirrorRoom"/>, so the scene is
    /// untouched.
    /// </summary>
    public class MirrorWordGate : Interactable
    {
        public const string SpeakerName = "The North Wall";
        public const string Prompt = "Speak to the north wall";

        /// <summary>The wall's whisper, asking for the word.</summary>
        public const string AskLine =
            "Faint silver letters stir in the stone of the north wall, and a whisper fills the tower: " +
            "\"Speak the words, and I open. Speak them wrong, and I fall silent.\"";

        public const string RightLine =
            "The letters flare silver. Deep inside the wall something gives way with a long, grinding groan.";

        public const string WrongLine =
            "The letters gutter out one by one. The whisper falls silent, and the stone grows cold. " +
            "The words are lost to it. Only the one who taught them could wake them again.";

        public const string SilentToast = "The north wall is cold and silent. Only the elf who taught the words could wake them again.";

        /// <summary>Raised when the right word is spoken (the mirror room opens once the talk ends).</summary>
        public static event Action Spoken;

        /// <summary>Seconds after drinking the elixir before the wall speaks up.</summary>
        public const float AskDelay = 1.5f;

        private readonly List<DialogueNodeSO> nodes = new List<DialogueNodeSO>();
        private readonly List<DialogueOption> wordOptions = new List<DialogueOption>();
        private bool listening;
        private bool openWhenTalkEnds;
        private Coroutine asking;

        /// <summary>
        /// Whether the wall asks for the word now: challenge done, elixir drunk, the try unspent (a failed try comes
        /// back when the elf teaches the word again).
        /// </summary>
        public static bool IsReady =>
            StoryFlags.Has(TowerChallenge.CompletedFlag) && GiantElixirInteraction.IsDrunk
            && !MirrorTwinQuest.IsWordSpoken && !StoryFlags.Has(MirrorTwinQuest.WordFailedFlag);

        /// <summary>Makes the wall listen (once). Returns its gate.</summary>
        public static MirrorWordGate Attach(GameObject wall)
        {
            if (wall == null) return null;
            MirrorWordGate gate = wall.GetComponent<MirrorWordGate>();
            return gate != null ? gate : wall.AddComponent<MirrorWordGate>();
        }

        protected override void Awake()
        {
            base.Awake();
            promptMessage = Prompt;
            interactionRadius = Mathf.Max(interactionRadius, 3f);
            isInteractable = IsReady;
        }

        private void OnEnable()
        {
            GiantElixirInteraction.OnGiantElixirConsumed += HandleElixirDrunk;
            MirrorTwinQuest.WordRetaught += Rearm;
            Rearm(); // the word may have been taught again while the wall was switched off
        }

        /// <summary>The wall listens again when it should (the elf taught the word again after a wrong try).</summary>
        public void Rearm()
        {
            isInteractable = IsReady;
        }

        private void OnDisable()
        {
            GiantElixirInteraction.OnGiantElixirConsumed -= HandleElixirDrunk;
            MirrorTwinQuest.WordRetaught -= Rearm;
            StopListening();
        }

        private void OnDestroy()
        {
            ClearNodes();
        }

        private void HandleElixirDrunk(GiantElixirInteraction elixir, PlayerUnit player, int bonus)
        {
            isInteractable = IsReady;
            if (!IsReady || !isActiveAndEnabled) return;
            if (asking != null) StopCoroutine(asking);
            asking = StartCoroutine(AskWhenFree(player));
        }

        /// <summary>Waits for the drink, any level-up and other talk to finish, then asks for the word.</summary>
        private IEnumerator AskWhenFree(PlayerUnit player)
        {
            yield return new WaitForSeconds(AskDelay);
            while (!IsFree()) yield return null;
            asking = null;
            if (IsReady) Ask(player);
        }

        private static bool IsFree()
        {
            DialogueController dialogue = DialogueController.Instance;
            if (dialogue != null && dialogue.IsInDialogue) return false;
            if (GameManager.Instance != null && GameManager.Instance.CurrentMode == GamePlayMode.Combat) return false;
            LevelUpUIController levelUp = LevelUpUIController.Instance;
            if (levelUp != null && levelUp.IsModalOpen) return false;
            return !StoryPanelUI.IsOpen;
        }

        public override void Interact(PlayerUnit player)
        {
            if (!IsReady)
            {
                if (StoryFlags.Has(MirrorTwinQuest.WordFailedFlag)) LockpickMinigameUI.ShowToast(SilentToast);
                isInteractable = false;
                return;
            }
            Ask(player);
        }

        /// <summary>The wall's question with the three words and a way to say nothing yet.</summary>
        public DialogueNodeSO BuildDialogue()
        {
            ClearNodes();
            wordOptions.Clear();

            DialogueNodeSO right = NewNode(RightLine);
            right.SetOptions(new List<DialogueOption> { new DialogueOption("[Leave] Step back from the wall.", null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]") });
            DialogueNodeSO wrong = NewNode(WrongLine);
            wrong.SetOptions(new List<DialogueOption> { new DialogueOption("[Leave] Step back from the wall.", null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]") });

            DialogueNodeSO ask = NewNode(AskLine);
            var options = new List<DialogueOption>();
            for (int i = 0; i < MirrorTwinQuest.WordChoices.Length; i++)
            {
                string word = MirrorTwinQuest.WordChoices[i];
                var option = new DialogueOption("\"" + word + "!\"", word == MirrorTwinQuest.MagicWord ? right : wrong);
                wordOptions.Add(option);
                options.Add(option);
            }
            options.Add(new DialogueOption("[Leave] Say nothing yet.", null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]"));
            ask.SetOptions(options);
            return ask;
        }

        /// <summary>The word an option speaks, or null when it is not one of the three words.</summary>
        public string WordOf(DialogueOption option)
        {
            int i = wordOptions.IndexOf(option);
            return i >= 0 && i < MirrorTwinQuest.WordChoices.Length ? MirrorTwinQuest.WordChoices[i] : null;
        }

        private void Ask(PlayerUnit player)
        {
            DialogueController dialogue = DialogueController.Instance;
            if (dialogue == null) return;

            DialogueNodeSO start = BuildDialogue();
            StopListening();
            listening = true;
            openWhenTalkEnds = false;
            DialogueController.OnOptionSelected += HandleOptionSelected;
            DialogueController.OnDialogueEnded += HandleDialogueEnded;
            dialogue.StartDialogue(start, player != null ? player : Party.Leader);
        }

        private void HandleOptionSelected(DialogueOption option)
        {
            string word = WordOf(option);
            if (word == null) return;
            Choose(word);
        }

        /// <summary>Spends the try: the right word opens the wall when the talk ends, a wrong one silences it.</summary>
        public void Choose(string word)
        {
            if (!IsReady) return;
            if (word == MirrorTwinQuest.MagicWord)
            {
                StoryFlags.Set(MirrorTwinQuest.WordSpokenFlag);
                openWhenTalkEnds = true;
                if (!listening) RaiseSpoken();
            }
            else
            {
                StoryFlags.Set(MirrorTwinQuest.WordFailedFlag);
            }
            isInteractable = false;
        }

        private void HandleDialogueEnded()
        {
            bool open = openWhenTalkEnds;
            StopListening();
            if (open) RaiseSpoken();
        }

        private void RaiseSpoken()
        {
            openWhenTalkEnds = false;
            Spoken?.Invoke();
        }

        private void StopListening()
        {
            listening = false;
            DialogueController.OnOptionSelected -= HandleOptionSelected;
            DialogueController.OnDialogueEnded -= HandleDialogueEnded;
        }

        private DialogueNodeSO NewNode(string text)
        {
            DialogueNodeSO node = ScriptableObject.CreateInstance<DialogueNodeSO>();
            node.hideFlags = HideFlags.DontSave;
            node.Initialize(SpeakerName, text, null, false);
            nodes.Add(node);
            return node;
        }

        private void ClearNodes()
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
