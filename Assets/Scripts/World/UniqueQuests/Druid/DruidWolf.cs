using System.Collections;
using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The druid's wounded wolf (2026-12-03). A talker: three checks in a row (<see cref="DruidWolfSteps"/>), a failure
    /// repeats the step. When mended the wolf lies down, the grove regrows (dead props shrink away, the Regrowth
    /// children grow from nothing) and the hollow oak gives up the reward chest. State is in story flags.
    /// </summary>
    public class DruidWolf : Interactable
    {
        /// <summary>Shown when no druid is in the party.</summary>
        public const string NotADruidMessage = "The wolf bares its teeth and backs into the thorns.\nOnly a druid could reach it.";

        /// <summary>Speaker of the wolf's lines.</summary>
        public const string Speaker = "Wounded Wolf";

        [Tooltip("The wolf model (lowered as it lies down).")]
        [SerializeField] private Transform wolfVisual;

        [Tooltip("Green growth: each child grows from nothing when the grove heals.")]
        [SerializeField] private Transform regrowth;

        [Tooltip("Dead wood and thorns: each child shrinks away when the grove heals.")]
        [SerializeField] private Transform deadProps;

        [Tooltip("Optional bark or brambles over the hollow oak's opening; shrinks away when the grove heals.")]
        [SerializeField] private Transform oakCover;

        [Tooltip("The quest chest in the hollow oak (hidden until the grove heals).")]
        [SerializeField] private GameObject chest;

        private readonly ClassQuestTalk talk = new ClassQuestTalk();
        private Transform[] growing = new Transform[0];
        private Vector3[] growScale = new Vector3[0];
        private Vector3 wolfHome;
        private Vector3 chestScale = Vector3.one;
        private PlayerUnit actor;
        private bool healed;
        private bool resolving;

        public Transform WolfVisual { get => wolfVisual; set => wolfVisual = value; }
        public Transform Regrowth { get => regrowth; set => regrowth = value; }
        public Transform DeadProps { get => deadProps; set => deadProps = value; }
        public Transform OakCover { get => oakCover; set => oakCover = value; }
        public GameObject Chest { get => chest; set => chest = value; }

        /// <summary>Whether the wolf is mended and the grove healed.</summary>
        public bool IsHealed => healed;

        protected override void Awake()
        {
            base.Awake();
            interactionRadius = Mathf.Max(interactionRadius, 3f);
            if (wolfVisual != null) wolfHome = wolfVisual.localPosition;
            if (chest != null) chestScale = chest.transform.localScale;

            if (regrowth != null)
            {
                growing = new Transform[regrowth.childCount];
                growScale = new Vector3[growing.Length];
                for (int i = 0; i < growing.Length; i++)
                {
                    growing[i] = regrowth.GetChild(i);
                    growScale[i] = growing[i].localScale;
                }
            }

            if (StoryFlags.Has(DruidWolfSteps.HealedFlag)) SetHealed();
            else
            {
                promptMessage = "Approach the wounded wolf";
                for (int i = 0; i < growing.Length; i++) growing[i].gameObject.SetActive(false);
                if (chest != null) chest.SetActive(false);
            }
        }

        public override bool CanInteract(PlayerUnit player)
        {
            return !healed && base.CanInteract(player);
        }

        public override void Interact(PlayerUnit player)
        {
            if (healed || resolving) return;
            actor = ClassQuestActor.Find(player, CharacterClassType.Druid);
            if (actor == null)
            {
                LockpickMinigameUI.ShowToast(NotADruidMessage);
                SFXManager.Instance?.PlaySFX(SFXClipType.CriticalFailure, transform.position);
                return;
            }

            ClassQuestActor.AnnounceIfCompanion(player, actor);
            int step = DruidWolfSteps.CurrentStep();
            if (step >= DruidWolfSteps.Steps.Length)
            {
                Heal();
                return;
            }
            talk.Start(StepNode(step, null), actor);
        }

        private DialogueNodeSO StepNode(int index, string lead)
        {
            DruidWolfSteps.Step step = DruidWolfSteps.Steps[index];
            string text = string.IsNullOrEmpty(lead) ? step.Situation : lead + "\n\n" + step.Situation;
            return talk.Node(Speaker, text,
                ClassQuestTalk.Choice(step.Prompt, () => Attempt(index)),
                ClassQuestTalk.Leave("[Leave] Back away slowly."));
        }

        private void Attempt(int index)
        {
            if (resolving || healed || actor == null) return;
            resolving = true;
            ClassQuestTalk.HideForCheck();

            DruidWolfSteps.Step step = DruidWolfSteps.Steps[index];
            ClassQuestRoll.Skill(actor, step.Skill, step.DC, AdvantageType.None, DruidWolfSteps.XpKey(index + 1), result =>
            {
                resolving = false;
                int next = DruidWolfSteps.Resolve(index, result.isSuccess);
                if (!result.isSuccess)
                {
                    SFXManager.Instance?.PlaySFX(SFXClipType.CriticalFailure, transform.position);
                    ClassQuestTalk.Show(talk.Node(Speaker, DruidWolfSteps.SnarlLine,
                        ClassQuestTalk.Choice("[Continue] Try again, more gently.", () => ClassQuestTalk.Show(StepNode(index, null))),
                        ClassQuestTalk.Leave("[Leave] Give it some room.")));
                    return;
                }

                if (next < DruidWolfSteps.Steps.Length)
                {
                    ClassQuestTalk.Show(StepNode(next, step.SuccessLine));
                    return;
                }

                actor.TrySetAnimatorTrigger("CastSpell");
                ClassQuestTalk.Show(talk.Node(Speaker, step.SuccessLine + "\n\nThe wolf lies down at your feet. Around you the withered grove "
                                                       + "draws a long breath, and green creeps back into the dead wood.",
                    ClassQuestTalk.Leave("[Leave] Rest now, friend.")));
                Heal();
            });
        }

        /// <summary>Heals the grove (flag set by <see cref="DruidWolfSteps.Resolve"/>). Public for tests and the editor.</summary>
        public void Heal()
        {
            if (healed) return;
            StoryFlags.Set(DruidWolfSteps.HealedFlag);
            healed = true;
            isInteractable = false;
            promptMessage = string.Empty;
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(Regrow());
            else SetHealed();
        }

        private IEnumerator Regrow()
        {
            // The wolf lies down at once; the grove waits for the talk to close
            const float lie = 0.8f;
            Vector3 down = wolfHome + Vector3.down * 0.22f;
            for (float t = 0f; t < lie; t += Time.deltaTime)
            {
                if (wolfVisual != null) wolfVisual.localPosition = Vector3.Lerp(wolfHome, down, Mathf.SmoothStep(0f, 1f, t / lie));
                yield return null;
            }
            if (wolfVisual != null) wolfVisual.localPosition = down;

            while (DialogueController.IsAnyDialogueOpen) yield return null;

            LockpickMinigameUI.ShowToast("The grove breathes again.");
            SFXManager.Instance?.PlaySFX(SFXClipType.QuestComplete, transform.position);

            Transform[] dead = Children(deadProps);
            Vector3[] deadScale = new Vector3[dead.Length];
            for (int i = 0; i < dead.Length; i++) deadScale[i] = dead[i].localScale;
            Vector3 coverScale = oakCover != null ? oakCover.localScale : Vector3.one;
            for (int i = 0; i < growing.Length; i++)
            {
                growing[i].localScale = Vector3.zero;
                growing[i].gameObject.SetActive(true);
            }

            const float grow = 2f;
            for (float t = 0f; t < grow; t += Time.deltaTime)
            {
                float k = t / grow;
                for (int i = 0; i < dead.Length; i++) dead[i].localScale = deadScale[i] * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.5f)));
                for (int i = 0; i < growing.Length; i++)
                {
                    // Each plant starts a little after the one before
                    float own = Mathf.Clamp01((k - 0.4f * i / Mathf.Max(1, growing.Length)) / 0.6f);
                    growing[i].localScale = growScale[i] * Mathf.SmoothStep(0f, 1f, own);
                }
                if (oakCover != null) oakCover.localScale = coverScale * (1f - Mathf.SmoothStep(0f, 1f, k));
                yield return null;
            }

            SetHealed();
            if (chest != null)
            {
                chest.transform.localScale = Vector3.zero;
                const float pop = 0.6f;
                for (float t = 0f; t < pop; t += Time.deltaTime)
                {
                    chest.transform.localScale = chestScale * Mathf.SmoothStep(0f, 1f, t / pop);
                    yield return null;
                }
                chest.transform.localScale = chestScale;
            }
            PlayerUnit leader = Party.Leader;
            if (leader != null) RuntimeNavMesh.RefreshAsync(leader.transform);
        }

        private void SetHealed()
        {
            healed = true;
            isInteractable = false;
            promptMessage = string.Empty;
            if (wolfVisual != null) wolfVisual.localPosition = wolfHome + Vector3.down * 0.22f;
            Transform[] dead = Children(deadProps);
            for (int i = 0; i < dead.Length; i++) dead[i].gameObject.SetActive(false);
            for (int i = 0; i < growing.Length; i++)
            {
                growing[i].localScale = growScale[i];
                growing[i].gameObject.SetActive(true);
            }
            if (oakCover != null) oakCover.gameObject.SetActive(false);
            if (chest != null)
            {
                chest.transform.localScale = chestScale;
                chest.SetActive(true);
            }
        }

        private static Transform[] Children(Transform parent)
        {
            if (parent == null) return new Transform[0];
            Transform[] list = new Transform[parent.childCount];
            for (int i = 0; i < list.Length; i++) list[i] = parent.GetChild(i);
            return list;
        }
    }
}
