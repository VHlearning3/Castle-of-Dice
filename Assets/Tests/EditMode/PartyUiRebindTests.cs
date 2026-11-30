#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Bug 2026-11-30: the hero sheet's party buttons (C) and the F1-F3 portraits were built once when the game
    /// started and kept Roland, Elisa and Sylvaine, so a party picked later (Bram's crew, any of the ten heroes)
    /// could not be shown or switched to. They now follow the party that travels.
    /// </summary>
    [TestFixture]
    public class PartyUiRebindTests
    {
        private List<string> savedFlags;
        private readonly List<GameObject> created = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            savedFlags = new List<string>();
            StoryFlags.CaptureTo(savedFlags);
            PartySpawner.ClearChosenCrew();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in created)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            created.Clear();
            if (CharacterSheetUI.Instance != null) Object.DestroyImmediate(CharacterSheetUI.Instance.gameObject);
            StoryFlags.Restore(savedFlags);
        }

        [Test]
        public void ShortNames_OfTheNewHeroes()
        {
            Assert.AreEqual("Bram", CharacterSheetUI.ShortName("Captain Bram \"Powderbeard\" Vance"));
            Assert.AreEqual("Maren", CharacterSheetUI.ShortName("Sister Maren"));
            Assert.AreEqual("Grisa", CharacterSheetUI.ShortName("Grisa Stonejaw"));
            Assert.AreEqual("Wren", CharacterSheetUI.ShortName("Wren of the Blackfen"));
        }

        [Test]
        public void CurrentMembers_IsThePickedParty()
        {
            PartySpawner.SetChosenCrew(CharacterClassType.Barbarian, new[] { CharacterClassType.Bard, CharacterClassType.Druid });
            CollectionAssert.AreEqual(new[] { CharacterClassType.Barbarian, CharacterClassType.Bard, CharacterClassType.Druid }, PartySwitch.CurrentMembers());
            Assert.AreEqual(CharacterClassType.Druid, PartySwitch.SlotClass(2));
        }

        [Test]
        public void HeroSheetButtons_FollowAPartyPickedAfterTheSheetWasBuilt()
        {
            CharacterSheetUI sheet = CharacterSheetUI.EnsureInstance(); // built with the original three
            Assert.AreEqual(CharacterClassType.Warrior, sheet.HeroButtonClass(0));
            Assert.AreEqual("Roland", sheet.HeroButtonLabel(0));

            StoryFlags.Set(PartySpawner.PirateCaptainFlag); // an adventure begun as Captain Bram
            sheet.Refresh(null);
            Assert.AreEqual(CharacterClassType.Pirate, sheet.HeroButtonClass(0));
            Assert.AreEqual("Bram", sheet.HeroButtonLabel(0));
            Assert.AreEqual(CharacterClassType.Warrior, sheet.HeroButtonClass(1));
            Assert.AreEqual(CharacterClassType.Mage, sheet.HeroButtonClass(2));

            PartySpawner.SetChosenCrew(CharacterClassType.Cleric, new[] { CharacterClassType.Ranger, CharacterClassType.Warlock });
            sheet.Refresh(null);
            Assert.AreEqual("Maren", sheet.HeroButtonLabel(0));
            Assert.AreEqual("Kestrel", sheet.HeroButtonLabel(1));
            Assert.AreEqual("Vesper", sheet.HeroButtonLabel(2));
        }

        [Test]
        public void PartyPortraits_FollowAPartyPickedAfterTheFrameWasBuilt()
        {
            GameObject hud = new GameObject("TestHUD", typeof(RectTransform));
            created.Add(hud);
            PartyFrameUI frame = PartyFrameUI.Ensure(hud.transform);
            Assert.AreEqual(CharacterClassType.Rogue, frame.SlotClassShown(2));

            PartySpawner.SetChosenCrew(CharacterClassType.Pirate, new[] { CharacterClassType.Druid, CharacterClassType.Bard });
            frame.Refresh();
            Assert.AreEqual(CharacterClassType.Pirate, frame.SlotClassShown(0));
            Assert.AreEqual(CharacterClassType.Druid, frame.SlotClassShown(1));
            Assert.AreEqual(CharacterClassType.Bard, frame.SlotClassShown(2));
            Assert.IsNotNull(hud.transform.Find(PartyFrameUI.RootName + "/Party_Slot_Druid"));
        }
    }
}
#endif
