#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Vili, 2026-11-30: the Blonde Elf's talk stuck on "Your twin? Where do I find her?". Clicking the choice
    /// also reached the elf behind the dialogue box (OnMouseDown ignores UI), which restarted her talk and
    /// destroyed the pressed button. World clicks are now ignored while a conversation is open.
    /// </summary>
    [TestFixture]
    public class DialogueWorldClickTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
            }
            spawned.Clear();
        }

        [Test]
        public void WorldClicks_AreIgnored_WhileADialogueIsOpen()
        {
            GameObject go = new GameObject("T_Dialogue");
            spawned.Add(go);
            go.AddComponent<DialogueController>();
            DialogueController dialogue = DialogueController.Instance;
            Assert.IsNotNull(dialogue);

            DialogueNodeSO node = ScriptableObject.CreateInstance<DialogueNodeSO>();
            spawned.Add(node);
            node.Initialize(TavernElfWarning.SpeakerName, "Beware my evil twin.", null, false);
            node.SetOptions(new List<DialogueOption> { new DialogueOption("Your twin? Where do I find her?", null) });

            Assert.IsFalse(DialogueController.IsAnyDialogueOpen);
            dialogue.StartDialogue(node, null);
            try
            {
                Assert.IsTrue(DialogueController.IsAnyDialogueOpen);
                Assert.IsTrue(Interactable.IsWorldClickBlocked(), "A click on the speaker behind the box must not restart the talk.");
            }
            finally
            {
                dialogue.EndDialogue();
            }
            Assert.IsFalse(Interactable.IsWorldClickBlocked(), "After the talk the world can be clicked again.");
        }
    }
}
#endif
