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
    /// One grave of the cleric's quest (2026-12-03). Clicking it opens a short talk: the epitaph, then the four rites.
    /// The cleric (or a cleric in the party) rolls WIS + proficiency DC 12; the right rite, or a retry after a failure,
    /// has advantage. Success turns the blue spirit flame gold and fades it; the yard opens the crypt when all four rest.
    /// </summary>
    public class ClericGrave : Interactable
    {
        /// <summary>Shown when no cleric is in the party.</summary>
        public const string NotAClericMessage = "Blue flames gutter over the graves.\nOnly a priest's rite could lay these dead to rest.";

        /// <summary>Speaker of the epitaph line.</summary>
        public const string EpitaphSpeaker = "Epitaph";

        /// <summary>Speaker of the spirit's answer.</summary>
        public const string SpiritSpeaker = "Restless Spirit";

        /// <summary>Said when a rite fails.</summary>
        public const string FailLine = "The flame gutters. The spirit is listening now.";

        private static readonly Color BlueFlame = new Color(0.35f, 0.62f, 1f, 1f);
        private static readonly Color GoldFlame = new Color(1f, 0.8f, 0.32f, 1f);
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Tooltip("Which grave this is (1..4), matching ClericRites.Graves.")]
        [SerializeField] private int graveNumber = 1;

        [Tooltip("The blue spirit flame over the mound.")]
        [SerializeField] private Renderer flame;

        [Tooltip("The yard that opens the crypt once all four graves rest.")]
        [SerializeField] private ClericChapelYard yard;

        private readonly ClassQuestTalk talk = new ClassQuestTalk();
        private PlayerUnit actor;
        private bool laid;
        private bool resolving;
        private MaterialPropertyBlock block;

        public int GraveNumber
        {
            get => graveNumber;
            set => graveNumber = Mathf.Clamp(value, 1, ClericRites.GraveCount);
        }

        public Renderer Flame
        {
            get => flame;
            set => flame = value;
        }

        public ClericChapelYard Yard
        {
            get => yard;
            set => yard = value;
        }

        /// <summary>Whether this grave's spirit has been laid to rest.</summary>
        public bool IsLaid => laid;

        protected override void Awake()
        {
            base.Awake();
            interactionRadius = Mathf.Max(interactionRadius, 2.6f);
            if (ClericRites.IsLaid(graveNumber)) SetLaid();
            else
            {
                promptMessage = "Read the epitaph";
                SetFlameColor(BlueFlame);
            }
        }

        public override bool CanInteract(PlayerUnit player)
        {
            return !laid && base.CanInteract(player);
        }

        public override void Interact(PlayerUnit player)
        {
            if (laid || resolving) return;
            actor = ClassQuestActor.Find(player, CharacterClassType.Cleric);
            if (actor == null)
            {
                LockpickMinigameUI.ShowToast(NotAClericMessage);
                SFXManager.Instance?.PlaySFX(SFXClipType.CriticalFailure, transform.position);
                return;
            }

            ClassQuestActor.AnnounceIfCompanion(player, actor);
            talk.Start(EpitaphNode(), actor);
        }

        private ClericRites.Grave GraveData => ClericRites.Graves[Mathf.Clamp(graveNumber, 1, ClericRites.GraveCount) - 1];

        private DialogueNodeSO EpitaphNode()
        {
            ClericRites.Grave grave = GraveData;
            string who = actor != null && !string.IsNullOrEmpty(actor.UnitName) ? actor.UnitName : "The cleric";
            string hint = StoryFlags.Has(ClericRites.ListeningFlag(graveNumber))
                ? "The spirit is listening now: the next rite here rolls with advantage."
                : "The rite he waits for rolls with advantage.";
            string text = "Here lies " + grave.Name + ".\n\"" + grave.Epitaph + "\"\n\nA blue flame flickers above the mound. "
                          + who + " kneels. Which rite will be spoken?\n(" + hint + ")";

            return talk.Node(EpitaphSpeaker, text,
                RiteChoice(ClericRites.Rite.Dawn),
                RiteChoice(ClericRites.Rite.Waters),
                RiteChoice(ClericRites.Rite.Hearth),
                RiteChoice(ClericRites.Rite.Bells),
                ClassQuestTalk.Leave("[Leave] Let him rest a while longer."));
        }

        private DialogueOption RiteChoice(ClericRites.Rite rite)
        {
            return ClassQuestTalk.Choice("[Wisdom (Rite) DC " + ClericRites.RiteDC + "] Speak the " + ClericRites.RiteName(rite) + ".",
                () => SpeakRite(rite));
        }

        private void SpeakRite(ClericRites.Rite rite)
        {
            if (resolving || laid || actor == null) return;
            resolving = true;
            ClassQuestTalk.HideForCheck();

            bool listening = StoryFlags.Has(ClericRites.ListeningFlag(graveNumber));
            AdvantageType advantage = ClericRites.AdvantageFor(graveNumber, rite, listening);
            ClassQuestRoll.Attribute(actor, HeroAttribute.Wisdom, true, "Rite", ClericRites.RiteDC, advantage,
                ClericRites.XpKey(graveNumber), result =>
                {
                    resolving = false;
                    if (result.isSuccess) Succeed();
                    else Fail();
                });
        }

        private void Succeed()
        {
            ClericRites.Grave grave = GraveData;
            actor?.TrySetAnimatorTrigger("CastSpell");
            SFXManager.Instance?.PlaySFX(SFXClipType.SpellCast, transform.position);
            Lay();

            ClassQuestTalk.Show(talk.Node(SpiritSpeaker,
                "The blue flame turns gold, flares once and fades. A tired voice, very far away: \"At last.\"\n\n"
                + grave.Name + " rests.",
                ClassQuestTalk.Leave("[Leave] Rest well.")));
        }

        private void Fail()
        {
            StoryFlags.Set(ClericRites.ListeningFlag(graveNumber));
            SFXManager.Instance?.PlaySFX(SFXClipType.CriticalFailure, transform.position);
            ClassQuestTalk.Show(talk.Node(SpiritSpeaker, FailLine,
                ClassQuestTalk.Choice("[Continue] Try another rite.", () => ClassQuestTalk.Show(EpitaphNode())),
                ClassQuestTalk.Leave("[Leave] Come back later.")));
        }

        /// <summary>Lays this grave to rest (flag, flame, yard). Public for tests and the editor.</summary>
        public void Lay()
        {
            if (laid) return;
            StoryFlags.Set(ClericRites.LaidFlag(graveNumber));
            laid = true;
            isInteractable = false;
            promptMessage = string.Empty;
            if (Application.isPlaying && flame != null && flame.gameObject.activeInHierarchy) StartCoroutine(FadeFlame());
            else if (flame != null) flame.gameObject.SetActive(false);
            if (yard != null) yard.NotifyGraveLaid();
        }

        private void SetLaid()
        {
            laid = true;
            isInteractable = false;
            promptMessage = string.Empty;
            if (flame != null) flame.gameObject.SetActive(false);
        }

        private IEnumerator FadeFlame()
        {
            Transform t = flame.transform;
            Vector3 scale = t.localScale;
            const float turn = 0.7f;
            for (float time = 0f; time < turn; time += Time.deltaTime)
            {
                float k = time / turn;
                SetFlameColor(Color.Lerp(BlueFlame, GoldFlame, k));
                t.localScale = scale * (1f + 0.35f * Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            SetFlameColor(GoldFlame);

            const float fade = 0.9f;
            for (float time = 0f; time < fade; time += Time.deltaTime)
            {
                float k = time / fade;
                t.localScale = scale * (1f - k * k);
                t.localPosition += Vector3.up * (0.4f * Time.deltaTime);
                yield return null;
            }
            flame.gameObject.SetActive(false);
        }

        private void SetFlameColor(Color c)
        {
            if (flame == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            flame.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            block.SetColor(ColorId, c);
            flame.SetPropertyBlock(block);
        }
    }
}
