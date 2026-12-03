using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// The bard's Singing Stones (2026-12-03): the seeded phrases (3, 4, 5 notes), a wrong note restarting the
    /// round, finishing the song, and the answered state opening the vault.
    /// </summary>
    [TestFixture]
    public class BardQuestTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            StoryFlags.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
            }
            spawned.Clear();
            if (LockpickMinigameUI.Instance != null) Object.DestroyImmediate(LockpickMinigameUI.Instance.gameObject);
            StoryFlags.Clear();
        }

        [Test]
        public void Phrases_HaveThreeFourAndFiveNotes()
        {
            StoneMelody song = new StoneMelody();
            Assert.AreEqual(3, song.RoundCount);
            Assert.AreEqual(3, song.Phrase(0).Length);
            Assert.AreEqual(4, song.Phrase(1).Length);
            Assert.AreEqual(5, song.Phrase(2).Length);
        }

        [Test]
        public void Phrases_AreSeeded_InRange_AndNeverRepeatANote()
        {
            StoneMelody a = new StoneMelody(42);
            StoneMelody b = new StoneMelody(42);
            for (int r = 0; r < a.RoundCount; r++)
            {
                CollectionAssert.AreEqual(a.Phrase(r), b.Phrase(r), "same seed, same phrase");
                int[] p = a.Phrase(r);
                for (int i = 0; i < p.Length; i++)
                {
                    Assert.That(p[i], Is.InRange(0, StoneMelody.NoteCount - 1));
                    if (i > 0) Assert.AreNotEqual(p[i - 1], p[i], "no note twice in a row");
                }
            }
        }

        [Test]
        public void PlayingEveryPhrase_FinishesTheSong()
        {
            StoneMelody song = new StoneMelody();
            for (int r = 0; r < song.RoundCount; r++)
            {
                Assert.AreEqual(r, song.Round);
                int[] phrase = (int[])song.CurrentPhrase.Clone();
                for (int i = 0; i < phrase.Length; i++)
                {
                    StoneMelody.PressResult result = song.Press(phrase[i]);
                    if (i < phrase.Length - 1) Assert.AreEqual(StoneMelody.PressResult.Correct, result);
                    else Assert.AreEqual(r == song.RoundCount - 1 ? StoneMelody.PressResult.Finished : StoneMelody.PressResult.RoundComplete, result);
                }
            }
            Assert.IsTrue(song.IsFinished);
            Assert.AreEqual(-1, song.Expected);
            Assert.AreEqual(StoneMelody.PressResult.Ignored, song.Press(0));
        }

        [Test]
        public void WrongNote_RestartsTheRound_NotTheSong()
        {
            StoneMelody song = new StoneMelody();
            foreach (int n in (int[])song.Phrase(0).Clone()) song.Press(n);
            Assert.AreEqual(1, song.Round);

            int[] phrase = song.CurrentPhrase;
            Assert.AreEqual(StoneMelody.PressResult.Correct, song.Press(phrase[0]));
            int wrong = (phrase[1] + 1) % StoneMelody.NoteCount;
            Assert.AreEqual(StoneMelody.PressResult.Wrong, song.Press(wrong));
            Assert.AreEqual(1, song.Round, "still round 2");
            Assert.AreEqual(0, song.Progress, "back to the first note");
            Assert.AreEqual(phrase[0], song.Expected);

            for (int i = 0; i < phrase.Length - 1; i++) song.Press(phrase[i]);
            Assert.AreEqual(StoneMelody.PressResult.RoundComplete, song.Press(phrase[phrase.Length - 1]));
            Assert.AreEqual(2, song.Round);
        }

        [Test]
        public void OutOfRangeNote_IsIgnored()
        {
            StoneMelody song = new StoneMelody();
            Assert.AreEqual(StoneMelody.PressResult.Ignored, song.Press(-1));
            Assert.AreEqual(StoneMelody.PressResult.Ignored, song.Press(StoneMelody.NoteCount));
            Assert.AreEqual(0, song.Progress);
        }

        [Test]
        public void NoteClips_AreBuiltOnce()
        {
            AudioClip c = StoneNotes.Get(0);
            Assert.IsNotNull(c);
            Assert.AreSame(c, StoneNotes.Get(0));
            Assert.IsNull(StoneNotes.Get(5));
        }

        [Test]
        public void Answer_SetsFlag_OpensDoor_ShowsChest()
        {
            GameObject echo = Track(new GameObject("EchoStone"));
            GameObject door = Track(new GameObject("VaultDoor"));
            GameObject chest = Track(new GameObject("Chest"));
            chest.SetActive(false);
            SingingStones stones = echo.AddComponent<SingingStones>();
            stones.VaultDoor = door.transform;
            stones.RewardChest = chest;

            stones.Answer(null);

            Assert.IsTrue(StoryFlags.Has(SingingStones.AnsweredFlag));
            Assert.IsTrue(stones.IsAnswered);
            Assert.IsFalse(door.activeSelf);
            Assert.IsTrue(chest.activeSelf);
            Assert.IsFalse(stones.IsInteractable);
        }

        private GameObject Track(GameObject go)
        {
            spawned.Add(go);
            return go;
        }
    }
}
