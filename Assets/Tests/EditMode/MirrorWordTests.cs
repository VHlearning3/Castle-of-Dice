using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Vili 2026-10-12: the tavern's blonde elf teaches a two-part magic word, and the Tower's north wall opens to
    /// the mirror (and the secret boss) only when the hero picks that word from three, with one try. The wall
    /// asks after the rune challenge and the Giant's Elixir. The elixir's vial disappears once drunk.
    /// </summary>
    [TestFixture]
    public class MirrorWordTests
    {
        private readonly List<string> savedFlags = new List<string>();
        private readonly List<Object> made = new List<Object>();

        [SetUp]
        public void SaveFlags()
        {
            savedFlags.Clear();
            StoryFlags.CaptureTo(savedFlags);
            StoryFlags.Clear();
        }

        [TearDown]
        public void RestoreFlags()
        {
            for (int i = 0; i < made.Count; i++)
            {
                if (made[i] != null) Object.DestroyImmediate(made[i]);
            }
            made.Clear();
            StoryFlags.Clear();
            StoryFlags.Restore(savedFlags);
        }

        [Test]
        public void Words_AreThreeTwoPartWords_WithTheRightOneOnce()
        {
            string[] words = MirrorTwinQuest.WordChoices;
            Assert.AreEqual(3, words.Length, "three words to pick from");
            int right = 0;
            var seen = new HashSet<string>();
            foreach (string w in words)
            {
                Assert.AreEqual(2, w.Split(' ').Length, w + " has two parts");
                Assert.IsTrue(seen.Add(w), "no word twice");
                if (w == MirrorTwinQuest.MagicWord) right++;
            }
            Assert.AreEqual(1, right, "the elf's word is among them once");
            Assert.AreNotEqual(MirrorTwinQuest.MagicWord, words[0], "and not always the first choice");
        }

        [Test]
        public void Elf_WarnsFirst_ThenTeachesTheWord()
        {
            var go = new GameObject(TavernElfWarning.ElfObjectName);
            made.Add(go);
            go.AddComponent<CapsuleCollider>();
            TavernElfWarning elf = go.AddComponent<TavernElfWarning>();

            DialogueNodeSO warning = elf.BuildWarningDialogue();
            Assert.AreEqual(MirrorTwinQuest.WarningLine, warning.DialogueText, "her old warning comes first, word for word");
            Assert.AreEqual(TavernElfWarning.SpeakerName, warning.SpeakerName);
            Assert.AreEqual(1, warning.Options.Count, "the talk goes on to the word");
            DialogueNodeSO word = warning.Options[0].NextNodeSuccess;
            Assert.IsNotNull(word);
            StringAssert.Contains(MirrorTwinQuest.MagicWord, word.DialogueText, "she says the word");
            StringAssert.Contains("north wall", word.DialogueText);
            Assert.AreEqual(1, word.Options.Count);
            Assert.IsTrue(DialogueController.IsExitOption(word.Options[0]), "then the hero leaves");
            StringAssert.Contains(MirrorTwinQuest.MagicWord, word.Options[0].OptionText, "repeating the word");
        }

        [Test]
        public void Wall_AsksOnlyAfterTheChallengeAndTheElixir()
        {
            Assert.IsFalse(MirrorWordGate.IsReady, "a new adventure: the wall is silent");
            StoryFlags.Set(TowerChallenge.CompletedFlag);
            Assert.IsFalse(MirrorWordGate.IsReady, "the runes alone are not enough");
            Assert.IsFalse(TowerMirrorRoom.IsOpen, "and no longer open the room");
            StoryFlags.Set(GiantElixirInteraction.DrunkFlag);
            Assert.IsTrue(MirrorWordGate.IsReady, "after the elixir the wall asks for the word");
            Assert.IsFalse(TowerMirrorRoom.IsOpen);
        }

        [Test]
        public void Wall_OffersTheThreeWords_AndSayingNothingSpendsNoTry()
        {
            MirrorWordGate gate = NewWall();
            DialogueNodeSO ask = gate.BuildDialogue();
            Assert.AreEqual(MirrorWordGate.AskLine, ask.DialogueText);
            Assert.AreEqual(4, ask.Options.Count, "three words and a way to keep quiet");
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(MirrorTwinQuest.WordChoices[i], gate.WordOf(ask.Options[i]));
                StringAssert.Contains(MirrorTwinQuest.WordChoices[i], ask.Options[i].OptionText);
                Assert.IsFalse(DialogueController.IsExitOption(ask.Options[i]), "a word is not a way out");
                Assert.IsFalse(ask.Options[i].RequiresCheck, "no dice: the hero remembers or not");
            }
            Assert.IsTrue(DialogueController.IsExitOption(ask.Options[3]), "saying nothing leaves");
            Assert.IsNull(gate.WordOf(ask.Options[3]));
            Assert.AreEqual(MirrorWordGate.RightLine, ask.Options[1].NextNodeSuccess.DialogueText);
            Assert.AreEqual(MirrorWordGate.WrongLine, ask.Options[0].NextNodeSuccess.DialogueText);
            Assert.AreEqual(MirrorWordGate.WrongLine, ask.Options[2].NextNodeSuccess.DialogueText);

            StoryFlags.Set(TowerChallenge.CompletedFlag);
            StoryFlags.Set(GiantElixirInteraction.DrunkFlag);
            Assert.IsTrue(MirrorWordGate.IsReady, "keeping quiet keeps the try");
        }

        [Test]
        public void RightWord_OpensTheRoom()
        {
            StoryFlags.Set(TowerChallenge.CompletedFlag);
            StoryFlags.Set(GiantElixirInteraction.DrunkFlag);
            MirrorWordGate gate = NewWall();
            int opened = 0;
            System.Action count = () => opened++;
            MirrorWordGate.Spoken += count;
            try
            {
                gate.Choose(MirrorTwinQuest.MagicWord);
            }
            finally
            {
                MirrorWordGate.Spoken -= count;
            }
            Assert.AreEqual(1, opened, "the wall opens");
            Assert.IsTrue(StoryFlags.Has(MirrorTwinQuest.WordSpokenFlag), "and remembers it in the save");
            Assert.IsTrue(TowerMirrorRoom.IsOpen);
            Assert.IsFalse(MirrorWordGate.IsReady, "it asks no more");
        }

        [Test]
        public void WrongWord_SealsTheWallForGood()
        {
            StoryFlags.Set(TowerChallenge.CompletedFlag);
            StoryFlags.Set(GiantElixirInteraction.DrunkFlag);
            MirrorWordGate gate = NewWall();
            int opened = 0;
            System.Action count = () => opened++;
            MirrorWordGate.Spoken += count;
            try
            {
                gate.Choose(MirrorTwinQuest.WordChoices[0]);
                gate.Choose(MirrorTwinQuest.MagicWord); // no second try
            }
            finally
            {
                MirrorWordGate.Spoken -= count;
            }
            Assert.AreEqual(0, opened);
            Assert.IsTrue(MirrorTwinQuest.IsWordFailed, "the one try is spent");
            Assert.IsFalse(StoryFlags.Has(MirrorTwinQuest.WordSpokenFlag));
            Assert.IsFalse(MirrorWordGate.IsReady);
            Assert.IsFalse(TowerMirrorRoom.IsOpen, "the mirror room stays shut");
        }

        [Test]
        public void OldSaves_WithTheTwinBeaten_KeepTheRoomOpen()
        {
            StoryFlags.Set(TowerChallenge.CompletedFlag);
            StoryFlags.Set(MirrorTwinQuest.DefeatedFlag);
            Assert.IsTrue(TowerMirrorRoom.IsOpen);
        }

        [Test]
        public void TowerScene_ElixirVialAndGlowSitUnderThePedestal()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Zone_6_Tower.unity", OpenSceneMode.Single);
            try
            {
                GiantElixirInteraction elixir = Object.FindAnyObjectByType<GiantElixirInteraction>();
                Assert.IsNotNull(elixir, "the elixir's pedestal");
                Assert.IsNotNull(elixir.transform.Find(GiantElixirInteraction.VialName), "the vial that disappears when drunk");
                Assert.IsNotNull(elixir.transform.Find(GiantElixirInteraction.GlowName), "and its glow");
                TowerMirrorRoom opener = Object.FindAnyObjectByType<TowerMirrorRoom>();
                Assert.IsNotNull(opener.BlockingWall.GetComponent<Collider>(), "the north wall can be clicked to speak to it");
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private MirrorWordGate NewWall()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Tower_Wall_North";
            made.Add(wall);
            return MirrorWordGate.Attach(wall);
        }
    }
}
