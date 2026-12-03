using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>The druid's quest, The Wolf in the Withered Grove (2026-12-03): the three-step machine and the healed grove.</summary>
    public class DruidQuestTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [SetUp]
        public void SetUp() => StoryFlags.Clear();

        [TearDown]
        public void TearDown()
        {
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
            }
            spawned.Clear();
            StoryFlags.Clear();
        }

        [Test]
        public void Steps_AreAnimalHandlingNatureMedicine_WithTheDesignDCs()
        {
            Assert.AreEqual(3, DruidWolfSteps.Steps.Length);
            Assert.AreEqual(HeroSkill.AnimalHandling, DruidWolfSteps.Steps[0].Skill);
            Assert.AreEqual(12, DruidWolfSteps.Steps[0].DC);
            Assert.AreEqual(HeroSkill.Nature, DruidWolfSteps.Steps[1].Skill);
            Assert.AreEqual(12, DruidWolfSteps.Steps[1].DC);
            Assert.AreEqual(HeroSkill.Medicine, DruidWolfSteps.Steps[2].Skill);
            Assert.AreEqual(13, DruidWolfSteps.Steps[2].DC);
            Assert.AreEqual("[Animal Handling DC 12] Speak softly", DruidWolfSteps.Steps[0].Prompt);
            Assert.AreEqual("[Nature DC 12] Offer herbs", DruidWolfSteps.Steps[1].Prompt);
            Assert.AreEqual("[Medicine DC 13] Draw the bolt and mend the wound", DruidWolfSteps.Steps[2].Prompt);
        }

        [Test]
        public void StepMachine_FailureRepeats_SuccessAdvances_LastHealsTheGrove()
        {
            Assert.AreEqual(0, DruidWolfSteps.CurrentStep());
            Assert.AreEqual(0, DruidWolfSteps.Resolve(0, false), "a failure repeats the step");
            Assert.AreEqual(0, DruidWolfSteps.Resolve(1, true), "steps can't be skipped");
            Assert.IsFalse(StoryFlags.Has(DruidWolfSteps.StepFlag(2)));

            Assert.AreEqual(1, DruidWolfSteps.Resolve(0, true));
            Assert.IsTrue(StoryFlags.Has(DruidWolfSteps.StepFlag(1)), "step flags persist");
            Assert.AreEqual(2, DruidWolfSteps.Resolve(1, true));
            Assert.AreEqual(2, DruidWolfSteps.Resolve(2, false));
            Assert.IsFalse(StoryFlags.Has(DruidWolfSteps.HealedFlag));

            Assert.AreEqual(3, DruidWolfSteps.Resolve(2, true));
            Assert.IsTrue(DruidWolfSteps.AllDone);
            Assert.IsTrue(StoryFlags.Has(DruidWolfSteps.HealedFlag));
        }

        [Test]
        public void HealingTheWolf_ClearsDeadPropsAndShowsTheChest()
        {
            GameObject dead = Track(new GameObject("DeadProps"));
            GameObject thorn = new GameObject("Thorns");
            thorn.transform.SetParent(dead.transform, false);
            GameObject chest = Track(new GameObject("Chest"));
            chest.SetActive(false);

            DruidWolf wolf = Track(new GameObject("Wolf")).AddComponent<DruidWolf>();
            wolf.DeadProps = dead.transform;
            wolf.Chest = chest;
            wolf.Heal();

            Assert.IsTrue(wolf.IsHealed);
            Assert.IsTrue(StoryFlags.Has(DruidWolfSteps.HealedFlag));
            Assert.IsFalse(thorn.activeSelf, "dead props are gone");
            Assert.IsTrue(chest.activeSelf, "the hollow oak gives up the chest");
        }

        private T Track<T>(T obj) where T : Object
        {
            spawned.Add(obj);
            return obj;
        }
    }
}
