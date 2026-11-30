using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>
    /// One chalice on the altar (spec C, D). Clicking it opens [Inspect Closer] / [Drink from Chalice] / [Leave]
    /// while the puzzle runs, and [Inspect Closer] / [Take the Chalice] / [Leave] once it is solved. Drinking always
    /// asks first: "Are you sure &lt;hero&gt; should drink from the &lt;chalice&gt;?".
    /// </summary>
    public class ChaliceInteractable : Interactable
    {
        [Tooltip("Id of the chalice asset in Resources/FoundersChalice (e.g. clay_mug).")]
        [SerializeField] private string chaliceId;

        [Tooltip("Liquid or glow shown while the chalice is still full (optional).")]
        [SerializeField] private GameObject fullVisual;

        private ChaliceDefinitionSO definition;
        private readonly List<DialogueNodeSO> nodes = new List<DialogueNodeSO>(6);
        private DialogueOption inspectOption, drinkOption, takeOption, confirmOption;
        private PlayerUnit asker;
        private bool listening;
        private bool drinkConfirmed;

        public string ChaliceId
        {
            get => chaliceId;
            set
            {
                chaliceId = value;
                definition = null;
            }
        }

        public GameObject FullVisual
        {
            get => fullVisual;
            set => fullVisual = value;
        }

        /// <summary>This chalice's data, or null when the id is unknown.</summary>
        public ChaliceDefinitionSO Definition
        {
            get
            {
                if (definition == null) definition = ChaliceCatalog.Find(chaliceId);
                return definition;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            interactionRadius = Mathf.Max(interactionRadius, 3f);
            if (Definition != null) promptMessage = "Examine the " + Definition.DisplayName;
        }

        /// <summary>Hides a taken chalice and empties a tested one.</summary>
        public void RefreshVisual()
        {
            bool taken = ChaliceVaultState.IsTaken(chaliceId);
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = !taken;
            Collider click = GetComponent<Collider>();
            if (click != null) click.enabled = !taken;
            isInteractable = !taken;
            if (fullVisual != null) fullVisual.SetActive(!taken && !ChaliceVaultState.IsTested(chaliceId));
        }

        public override void Interact(PlayerUnit player)
        {
            ChaliceVaultController vault = ChaliceVaultController.Active;
            ChaliceDefinitionSO def = Definition;
            DialogueController dialogue = DialogueController.Instance;
            if (vault == null || def == null || dialogue == null || vault.IsBusy) return;
            if (ChaliceVaultState.IsTaken(chaliceId)) return;

            asker = player != null ? player : Party.Leader;
            ClearNodes();
            DialogueNodeSO start = NewNode(def.InspectText);
            inspectOption = new DialogueOption(ChaliceVaultTexts.OptionInspect, null);
            drinkOption = ChaliceVaultState.CanDrink ? new DialogueOption(ChaliceVaultTexts.OptionDrink, null) : null;
            takeOption = ChaliceVaultState.CanTake ? new DialogueOption(ChaliceVaultTexts.OptionTake, null, false, 10, "", null, DialogueActionTrigger.TAG_CLOSE_DIALOGUE) : null;
            var options = new List<DialogueOption> { inspectOption };
            if (drinkOption != null) options.Add(drinkOption);
            if (takeOption != null) options.Add(takeOption);
            options.Add(Leave(ChaliceVaultTexts.OptionLeave));
            start.SetOptions(options);

            Listen();
            drinkConfirmed = false;
            dialogue.StartDialogue(start, asker);
        }

        private static DialogueOption Leave(string text)
        {
            return new DialogueOption(text, null, false, 10, "", null, DialogueActionTrigger.TAG_CLOSE_DIALOGUE);
        }

        private void HandleOptionSelected(DialogueOption option)
        {
            DialogueController dialogue = DialogueController.Instance;
            ChaliceVaultController vault = ChaliceVaultController.Active;
            ChaliceDefinitionSO def = Definition;
            if (dialogue == null || vault == null || def == null) return;

            if (option == inspectOption)
            {
                DialogueNodeSO closer = NewNode(vault.Inspect(def));
                var options = new List<DialogueOption>();
                if (drinkOption != null) options.Add(drinkOption = new DialogueOption(ChaliceVaultTexts.OptionDrink, null));
                if (takeOption != null) options.Add(takeOption = new DialogueOption(ChaliceVaultTexts.OptionTake, null, false, 10, "", null, DialogueActionTrigger.TAG_CLOSE_DIALOGUE));
                options.Add(Leave(ChaliceVaultTexts.OptionLeave));
                closer.SetOptions(options);
                dialogue.RedirectTo(closer);
            }
            else if (drinkOption != null && option == drinkOption)
            {
                string heroName = asker != null ? asker.UnitName : "your hero";
                DialogueNodeSO confirm = NewNode(ChaliceVaultTexts.ConfirmDrink(heroName, def.DisplayName));
                confirmOption = new DialogueOption(ChaliceVaultTexts.OptionConfirmDrink, null, false, 10, "", null, DialogueActionTrigger.TAG_CLOSE_DIALOGUE);
                confirm.SetOptions(new List<DialogueOption> { confirmOption, Leave(ChaliceVaultTexts.OptionCancelDrink) });
                dialogue.RedirectTo(confirm);
            }
            else if (confirmOption != null && option == confirmOption)
            {
                drinkConfirmed = true;
            }
            else if (takeOption != null && option == takeOption)
            {
                vault.Take(this);
            }
        }

        private void HandleDialogueEnded()
        {
            StopListening();
            if (!drinkConfirmed) return;
            drinkConfirmed = false;
            ChaliceVaultController.Active?.Drink(this);
        }

        private void Listen()
        {
            StopListening();
            listening = true;
            DialogueController.OnOptionSelected += HandleOptionSelected;
            DialogueController.OnDialogueEnded += HandleDialogueEnded;
        }

        private void StopListening()
        {
            if (!listening) return;
            listening = false;
            DialogueController.OnOptionSelected -= HandleOptionSelected;
            DialogueController.OnDialogueEnded -= HandleDialogueEnded;
        }

        private DialogueNodeSO NewNode(string text)
        {
            DialogueNodeSO node = ScriptableObject.CreateInstance<DialogueNodeSO>();
            node.hideFlags = HideFlags.DontSave;
            ChaliceDefinitionSO def = Definition;
            node.Initialize(def != null ? def.DisplayName : "Chalice", text, null, false);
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

        private void OnDestroy()
        {
            StopListening();
            ClearNodes();
        }
    }
}
