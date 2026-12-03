using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Hunter's path (Vili 2026-12-03): at the manor the hero may lower the weapon instead of the second fight. That drops
    /// the hunter's path flag and leads into the ordinary supper.
    /// </summary>
    public class CasimirLowerWeaponTests
    {
        private GameObject go;

        [SetUp]
        public void SetUp() => StoryFlags.Clear();

        [TearDown]
        public void TearDown()
        {
            StoryFlags.Clear();
            if (go != null) Object.DestroyImmediate(go);
        }

        [Test]
        public void LoweringTheWeapon_EndsTheHuntersPath_AndServesSupper()
        {
            StoryFlags.Set(VargraveQuest.MetCasimirFlag);
            StoryFlags.Set(VargraveQuest.HuntedFlag);
            go = new GameObject("Casimir_Test");
            VargraveNpc npc = go.AddComponent<VargraveNpc>();
            npc.NpcKind = VargraveNpc.Kind.CasimirManor;

            DialogueNodeSO start = VargraveDialogues.Build(npc, null);
            DialogueOption lower = null;
            foreach (DialogueOption o in start.Options)
                if (o.OptionText.StartsWith("[Lower your weapon]")) lower = o;
            Assert.IsNotNull(lower, "the manor's hunter greeting offers to lower the weapon");
            Assert.IsTrue(start.Options.Count >= 3, "fight, lower the weapon and leave");

            DialogueNodeSO peace = lower.NextNodeSuccess;
            Assert.IsNotNull(peace);
            typeof(VargraveDialogues).GetMethod("RunNodeAction", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { peace });
            Assert.IsFalse(StoryFlags.Has(VargraveQuest.HuntedFlag), "the hunter's path is dropped");

            DialogueNodeSO supper = peace.Options[0].NextNodeSuccess;
            Assert.IsNotNull(supper);
            StringAssert.StartsWith("Welcome.", supper.DialogueText, "the ordinary supper follows");
        }
    }
}
