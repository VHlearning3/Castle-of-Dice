using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The blonde elf in the tavern's gallery (Vili, 2026-10-08) gives the only hint of the secret boss quest:
    /// "Beware my evil twin on top of the magic tower, traveler." Talking to her starts nothing in the quest
    /// tracker; it only sets <see cref="MirrorTwinQuest.WarnedFlag"/>. After the warning she teaches the magic
    /// word (<see cref="MirrorTwinQuest.MagicWord"/>) that opens the Tower's north wall. Once the twin is beaten, the hero can give
    /// her the twin's Black Trident, which plays the secret ending "You cleansed the tower". After a wrong word at
    /// the wall she teaches it again for <see cref="MirrorTwinQuest.ReteachPrice"/> gold, every time it fails
    /// (Vili 2026-12-03). She also hands the bard his own quest, The Song of the Singing Stones. The tavern scene
    /// belongs to the tavern's builder, so she is made talkable here when the tavern loads.
    /// </summary>
    public class TavernElfWarning : Interactable
    {
        public const string ElfObjectName = "NPC_Blonde_Elf";
        public const string SpeakerName = "Blonde Elf";

        private readonly List<DialogueNodeSO> nodes = new List<DialogueNodeSO>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != TavernEntrance.SceneName) return;
            Attach();
        }

        /// <summary>Makes the tavern's blonde elf talkable (once). Returns her warning, or null when she is missing.</summary>
        public static TavernElfWarning Attach()
        {
            GameObject elf = GameObject.Find(ElfObjectName);
            if (elf == null) return null;
            TavernElfWarning existing = elf.GetComponent<TavernElfWarning>();
            if (existing != null) return existing;

            if (elf.GetComponent<Collider>() == null)
            {
                // A body-sized capsule from her renderers, so a click on her lands
                Bounds b = new Bounds(elf.transform.position, Vector3.zero);
                bool any = false;
                foreach (Renderer r in elf.GetComponentsInChildren<Renderer>(true))
                {
                    if (!any) { b = r.bounds; any = true; }
                    else b.Encapsulate(r.bounds);
                }
                CapsuleCollider col = elf.AddComponent<CapsuleCollider>();
                Vector3 lossy = elf.transform.lossyScale;
                float s = Mathf.Max(0.01f, lossy.y);
                float height = any ? b.size.y : 1.7f;
                col.height = height / s;
                col.radius = Mathf.Min(0.45f, height * 0.18f) / s;
                col.center = elf.transform.InverseTransformPoint(any ? b.center : elf.transform.position + Vector3.up * 0.85f);
            }
            return elf.AddComponent<TavernElfWarning>();
        }

        protected override void Awake()
        {
            base.Awake();
            promptMessage = "Talk to the blonde elf";
            interactionRadius = Mathf.Max(interactionRadius, 3f);
        }

        public override void Interact(PlayerUnit player)
        {
            StoryFlags.Set(MirrorTwinQuest.WarnedFlag);
            ClearNodes();

            // With her sister's trident in the bag, the hero can hand it over: the secret ending (Vili, 2026-10-08)
            if (MirrorTwinQuest.IsDefeated && MirrorTwinQuest.HasTrident)
            {
                StartTridentHandIn(player);
                return;
            }

            DialogueController dialogue = DialogueController.Instance;
            if (dialogue == null) return;
            DialogueNodeSO start = BuildDialogue(player);
            StopListeningForReteach();
            if (reteachNode != null)
            {
                DialogueController.OnDialogueUpdated += HandleReteachUpdated;
                DialogueController.OnDialogueEnded += StopListeningForReteach;
            }
            dialogue.StartDialogue(start, player);
        }

        #region Teaching the word again (Vili 2026-12-03) and the bard's quest

        /// <summary>Her line when the hero pays: the word, once more.</summary>
        public const string ReteachLine =
            "She weighs the purse, then leans close. Waking cold stone is costly work, traveler. Listen well this time: \"" +
            MirrorTwinQuest.MagicWord + "\". The north wall will hear you once more.";

        /// <summary>Her line when the hero cannot pay: it names the price.</summary>
        public static string ReteachPriceLine =>
            "You spoke them wrong, and the wall went cold. I can wake the words again, but it costs me dearly: " +
            "bring me " + MirrorTwinQuest.ReteachPrice + " gold, and I will teach you once more.";

        private DialogueNodeSO reteachNode;
        private bool reteachPaid;

        /// <summary>The choice that pays for the word (shown with 500 gold in the pouch after a wrong try).</summary>
        public static string ReteachOptionText => "[Pay " + MirrorTwinQuest.ReteachPrice + " gold] The wall went cold. Teach me the words again.";

        /// <summary>The choice shown after a wrong try when the hero cannot pay; her answer names the price.</summary>
        public const string ReteachAskOptionText = "The wall went cold. Can you teach me the words again?";

        /// <summary>
        /// Her whole talk with <paramref name="hero"/>: the warning and the word, plus, when they apply, the bard's
        /// own quest and (after a wrong word at the Tower wall) teaching the word again for gold.
        /// </summary>
        public DialogueNodeSO BuildDialogue(PlayerUnit hero)
        {
            DialogueNodeSO warning = BuildWarningDialogue();
            reteachNode = null;
            reteachPaid = false;

            var options = new List<DialogueOption>();
            for (int i = 0; i < warning.Options.Count; i++) options.Add(warning.Options[i]);

            if (MirrorTwinQuest.IsWordFailed)
            {
                if (MirrorTwinQuest.CanAffordReteach)
                {
                    reteachNode = NewNode(ReteachLine);
                    reteachNode.SetOptions(new List<DialogueOption>
                    {
                        new DialogueOption("[Leave] \"" + MirrorTwinQuest.MagicWord + "\". This time I'll remember.", null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]")
                    });
                    options.Add(new DialogueOption(ReteachOptionText, reteachNode));
                }
                else
                {
                    DialogueNodeSO price = NewNode(ReteachPriceLine);
                    price.SetOptions(new List<DialogueOption>
                    {
                        new DialogueOption("[Leave] I'll come back with the gold.", null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]")
                    });
                    options.Add(new DialogueOption(ReteachAskOptionText, price));
                }
            }

            // The bard's own quest (ClassQuestDialogues: "Blonde Elf"), until he has taken it
            DialogueOption quest = ClassQuestDialogues.BuildOption(SpeakerName, hero, nodes);
            if (quest != null) options.Add(quest);

            if (options.Count != warning.Options.Count) warning.SetOptions(options);
            return warning;
        }

        /// <summary>
        /// The hero reached her teaching line: the gold is taken and the failed try cleared, once
        /// (<see cref="MirrorTwinQuest.TryBuyWordAgain"/>). Public for the tests.
        /// </summary>
        public void HandleReteachUpdated(DialogueNodeSO node)
        {
            if (node == null || node != reteachNode || reteachPaid) return;
            reteachPaid = true;
            MirrorTwinQuest.TryBuyWordAgain();
        }

        private void StopListeningForReteach()
        {
            DialogueController.OnDialogueUpdated -= HandleReteachUpdated;
            DialogueController.OnDialogueEnded -= StopListeningForReteach;
        }

        #endregion

        /// <summary>
        /// Her warning, then the two-part word that opens the Tower's north wall (Vili 2026-10-12).
        /// </summary>
        public DialogueNodeSO BuildWarningDialogue()
        {
            DialogueNodeSO word = NewNode(MirrorTwinQuest.WordLine);
            word.SetOptions(new List<DialogueOption>
            {
                new DialogueOption("[Leave] \"" + MirrorTwinQuest.MagicWord + "\". I'll remember.", null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]")
            });

            DialogueNodeSO warning = NewNode(MirrorTwinQuest.WarningLine);
            warning.SetOptions(new List<DialogueOption> { new DialogueOption("Your twin? Where do I find her?", word) });
            return warning;
        }

        #region The Black Trident (secret ending)

        private DialogueNodeSO handedOverNode;
        private bool tridentHandedOver;
        private PlayerUnit endingHero;

        /// <summary>The elf's first words when the hero comes back with the trident.</summary>
        public const string TridentGreeting =
            "That trident... it is hers. Then you went up the tower, and my sister is gone. Will you give it to me, traveler?";

        /// <summary>
        /// The hand-in: give the trident (the secret ending plays when the talk ends) or keep it for now and go on
        /// to the Gargoyle King.
        /// </summary>
        public DialogueNodeSO BuildTridentDialogue()
        {
            DialogueNodeSO last = NewNode(
                "Then Oakhaven is safe, even if the castle sleeps on under its stone. Sit, traveler. Tonight the Foaming Tankard drinks to you.");
            last.SetOptions(new List<DialogueOption> { new DialogueOption("[End] I'll take that drink.", null) });

            handedOverNode = NewNode(
                "She closes her hand around the black shaft, and the violet sparks die. \"The mirror kept her bound to the tower, and the tower kept its hunger. " +
                "No one will climb down from it to hunt this village again. The Gargoyle King still sits his throne... but he will never reach us here.\"");
            handedOverNode.SetOptions(new List<DialogueOption> { new DialogueOption("And the castle?", last) });

            DialogueNodeSO offer = NewNode(TridentGreeting);
            offer.SetOptions(new List<DialogueOption>
            {
                new DialogueOption("[Give her the Black Trident] It's over. Take it.", handedOverNode),
                new DialogueOption("[Not yet] I still need it.", null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]")
            });
            return offer;
        }

        private void StartTridentHandIn(PlayerUnit player)
        {
            DialogueController dialogue = DialogueController.Instance;
            if (dialogue == null) return;

            endingHero = player;
            tridentHandedOver = false;
            DialogueController.OnDialogueUpdated -= HandleDialogueUpdated;
            DialogueController.OnDialogueEnded -= HandleDialogueEnded;
            DialogueController.OnDialogueUpdated += HandleDialogueUpdated;
            DialogueController.OnDialogueEnded += HandleDialogueEnded;
            dialogue.StartDialogue(BuildTridentDialogue(), player);
        }

        private void HandleDialogueUpdated(DialogueNodeSO node)
        {
            if (node == null || node != handedOverNode || tridentHandedOver) return;
            tridentHandedOver = true;
            MirrorTwinQuest.ReturnTrident();
        }

        private void HandleDialogueEnded()
        {
            DialogueController.OnDialogueUpdated -= HandleDialogueUpdated;
            DialogueController.OnDialogueEnded -= HandleDialogueEnded;
            if (!tridentHandedOver) return;
            ThroneRoomEnding.PlayTowerCleansedEnding(endingHero != null ? endingHero : Party.Leader);
        }

        private void OnDestroy()
        {
            StopListeningForReteach();
            DialogueController.OnDialogueUpdated -= HandleDialogueUpdated;
            DialogueController.OnDialogueEnded -= HandleDialogueEnded;
            ClearNodes();
        }

        #endregion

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
