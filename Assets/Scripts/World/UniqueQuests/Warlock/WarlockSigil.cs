using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// One sigil stone of the warlock's quest (2026-12-03). The patron offers two pacts (<see cref="WarlockPacts"/>);
    /// [Deception DC 13] reads the small print once per pair. The honest pact lights the floating crystal violet; the
    /// lie costs the warlock 2 HP (never below 1) and the patron draws a new pair. Lit state is a story flag.
    /// </summary>
    public class WarlockSigil : Interactable
    {
        /// <summary>Shown when no warlock is in the party.</summary>
        public const string NotAWarlockMessage = "A voice whispers in a tongue you can't follow.\nOnly one already bound to a patron could bargain here.";

        /// <summary>Speaker of the patron's lines.</summary>
        public const string Speaker = "The Patron";

        [Tooltip("Which stone this is (1..3).")]
        [SerializeField] private int stoneNumber = 1;

        [Tooltip("The crystal floating over the stone (bobs and turns).")]
        [SerializeField] private Transform crystal;

        [Tooltip("Renderers that take the lit material when the pact is sealed.")]
        [SerializeField] private Renderer[] glowRenderers = new Renderer[0];

        [Tooltip("Violet material of a sealed stone.")]
        [SerializeField] private Material litMaterial;

        [Tooltip("The circle that brings the chest once all three stones are lit.")]
        [SerializeField] private WarlockCircle circle;

        private readonly ClassQuestTalk talk = new ClassQuestTalk();
        private PlayerUnit actor;
        private Vector3 crystalHome;
        private int pair = -1;
        private bool revealed;
        private bool revealTried;
        private bool lit;
        private bool resolving;

        public int StoneNumber
        {
            get => stoneNumber;
            set => stoneNumber = Mathf.Clamp(value, 1, WarlockPacts.StoneCount);
        }

        public Transform Crystal { get => crystal; set => crystal = value; }

        public Renderer[] GlowRenderers
        {
            get => glowRenderers;
            set => glowRenderers = value ?? new Renderer[0];
        }

        public Material LitMaterial { get => litMaterial; set => litMaterial = value; }

        public WarlockCircle Circle { get => circle; set => circle = value; }

        /// <summary>Whether this stone's pact is sealed.</summary>
        public bool IsLit => lit;

        protected override void Awake()
        {
            base.Awake();
            interactionRadius = Mathf.Max(interactionRadius, 2.8f);
            if (crystal != null) crystalHome = crystal.localPosition;
            pair = WarlockPacts.FirstPair(stoneNumber);
            if (WarlockPacts.IsLit(stoneNumber)) SetLit();
            else promptMessage = "Touch the sigil stone";
        }

        private void Update()
        {
            if (crystal == null) return;
            float t = Time.time + stoneNumber * 1.7f;
            crystal.localPosition = crystalHome + Vector3.up * (Mathf.Sin(t * 1.6f) * 0.08f);
            crystal.Rotate(0f, (lit ? 70f : 25f) * Time.deltaTime, 0f, Space.World);
        }

        public override bool CanInteract(PlayerUnit player)
        {
            return !lit && base.CanInteract(player);
        }

        public override void Interact(PlayerUnit player)
        {
            if (lit || resolving) return;
            actor = ClassQuestActor.Find(player, CharacterClassType.Warlock);
            if (actor == null)
            {
                LockpickMinigameUI.ShowToast(NotAWarlockMessage);
                SFXManager.Instance?.PlaySFX(SFXClipType.CriticalFailure, transform.position);
                return;
            }

            ClassQuestActor.AnnounceIfCompanion(player, actor);
            talk.Start(PactNode(null), actor);
        }

        private WarlockPacts.Pair Current => WarlockPacts.Pairs[Mathf.Clamp(pair, 0, WarlockPacts.Pairs.Length - 1)];

        private DialogueNodeSO PactNode(string lead)
        {
            WarlockPacts.Pair p = Current;
            string text = (string.IsNullOrEmpty(lead) ? "A cold voice rises out of the sigil stone." : lead)
                          + "\n\"Two bargains, little vessel. Choose one, and this stone is yours.\"\n\nI. " + p.First + "\nII. " + p.Second;
            if (revealed)
            {
                text += "\n\nThe small print (pact " + (p.LieIndex == 0 ? "I" : "II") + " is a lie): " + p.SmallPrint;
            }

            if (revealTried)
            {
                return talk.Node(Speaker, text,
                    ClassQuestTalk.Choice("Accept the first pact.", () => Accept(0)),
                    ClassQuestTalk.Choice("Accept the second pact.", () => Accept(1)),
                    ClassQuestTalk.Leave("[Leave] Not today."));
            }
            return talk.Node(Speaker, text,
                ClassQuestTalk.Choice("[Deception DC " + WarlockPacts.SmallPrintDC + "] Read the small print.", ReadSmallPrint),
                ClassQuestTalk.Choice("Accept the first pact.", () => Accept(0)),
                ClassQuestTalk.Choice("Accept the second pact.", () => Accept(1)),
                ClassQuestTalk.Leave("[Leave] Not today."));
        }

        private void ReadSmallPrint()
        {
            if (resolving || lit || actor == null || revealTried) return;
            resolving = true;
            ClassQuestTalk.HideForCheck();
            ClassQuestRoll.Skill(actor, HeroSkill.Deception, WarlockPacts.SmallPrintDC, AdvantageType.None,
                WarlockPacts.XpKey(stoneNumber), result =>
                {
                    resolving = false;
                    revealTried = true;
                    revealed = result.isSuccess;
                    string lead = revealed
                        ? "A liar knows a liar's words. Between the lines, the patron's trick shows plainly."
                        : "The words twist as you read them. Whatever hides there slips away.";
                    ClassQuestTalk.Show(PactNode(lead));
                });
        }

        private void Accept(int index)
        {
            if (resolving || lit || actor == null) return;
            if (Current.IsTrue(index))
            {
                actor.TrySetAnimatorTrigger("CastSpell");
                SFXManager.Instance?.PlaySFX(SFXClipType.SpellCast, transform.position);
                Seal();
                ClassQuestTalk.Show(talk.Node(Speaker,
                    "The sigil drinks the pact and burns violet.\n\"Done. This stone is yours, little vessel.\"",
                    ClassQuestTalk.Leave("[Leave] Step back from the stone.")));
                return;
            }

            int before = actor.CurrentHP;
            actor.SetCurrentHP(WarlockPacts.HpAfterLie(before));
            int lost = before - actor.CurrentHP;
            SFXManager.Instance?.PlaySFX(SFXClipType.DamageTaken, transform.position);
            pair = WarlockPacts.NextPair(pair);
            revealed = false;
            revealTried = false;

            string cost = lost > 0 ? " (-" + lost + " HP)" : string.Empty;
            ClassQuestTalk.Show(talk.Node(Speaker,
                "The patron laughs, and something cold is taken from you." + cost + "\n\"Careless. Shall we try another?\"",
                ClassQuestTalk.Choice("[Continue] Hear another offer.", () => ClassQuestTalk.Show(PactNode(null))),
                ClassQuestTalk.Leave("[Leave] Enough for now.")));
        }

        /// <summary>Seals this stone's pact (flag, violet light, circle). Public for tests and the editor.</summary>
        public void Seal()
        {
            if (lit) return;
            StoryFlags.Set(WarlockPacts.StoneFlag(stoneNumber));
            SetLit();
            if (circle != null) circle.NotifyStoneLit();
        }

        private void SetLit()
        {
            lit = true;
            isInteractable = false;
            promptMessage = string.Empty;
            if (litMaterial == null) return;
            for (int i = 0; i < glowRenderers.Length; i++)
            {
                if (glowRenderers[i] == null) continue;
                Material[] slots = glowRenderers[i].sharedMaterials;
                for (int s = 0; s < slots.Length; s++) slots[s] = litMaterial;
                glowRenderers[i].sharedMaterials = slots;
            }
        }
    }
}
