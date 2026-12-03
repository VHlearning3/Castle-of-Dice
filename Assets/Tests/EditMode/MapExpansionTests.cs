using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;
using CastleOfTheD20.Editor;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Map expansion (Vili 2026-12-03): the four new zones' plumbing (scene name, zone, display name, map marker,
    /// ambience, Test Start), the seven newer heroes' quests offered by their real givers without the test scene,
    /// and the blonde elf teaching the Tower's magic word again for 500 gold after a wrong try.
    /// Nothing here saves; the assembly's TestSaveIsolation keeps any save in the test slot anyway.
    /// </summary>
    [TestFixture]
    public class MapExpansionTests
    {
        private readonly List<string> savedFlags = new List<string>();
        private readonly List<Object> made = new List<Object>();
        private InventoryManager inventory;

        [SetUp]
        public void SetUp()
        {
            TestSaveIsolation.Restore();
            savedFlags.Clear();
            StoryFlags.CaptureTo(savedFlags);
            StoryFlags.Clear();

            inventory = Track(new GameObject("MapExp_Inventory")).AddComponent<InventoryManager>();
            SetStaticProperty(typeof(InventoryManager), "Instance", inventory);
            inventory.RestoreFromSave(gold: 0, scrapMetal: 0, rerollScrolls: 0);
        }

        [TearDown]
        public void TearDown()
        {
            SetStaticProperty(typeof(InventoryManager), "Instance", null);
            for (int i = made.Count - 1; i >= 0; i--)
            {
                if (made[i] != null) Object.DestroyImmediate(made[i]);
            }
            made.Clear();
            StoryFlags.Clear();
            StoryFlags.Restore(savedFlags);
        }

        #region Zone plumbing

        [Test]
        public void NewZones_HaveTheirOwnGameLocations_AppendedAfterTheVault()
        {
            Assert.AreEqual(15, (int)GameLocation.Elderwood);
            Assert.AreEqual(16, (int)GameLocation.IronridgeMine);
            Assert.AreEqual(17, (int)GameLocation.ArchiveCellars);
            Assert.AreEqual(18, (int)GameLocation.SmugglersGrotto);
            Assert.AreEqual(14, (int)GameLocation.FoundersVault, "older saves keep their numbers");
            Assert.AreEqual(GameLocation.CrownHall, GameLocation.ThroneRoom, "the alias is untouched");
        }

        [Test]
        public void SceneNames_MapToTheNewZones_AndOldScenesKeepTheirs()
        {
            Assert.AreEqual("Zone_13_Elderwood", MapExpansionZones.ElderwoodScene);
            Assert.AreEqual("Zone_14_IronridgeMine", MapExpansionZones.MineScene);
            Assert.AreEqual("Zone_15_ArchiveCellars", MapExpansionZones.CellarsScene);
            Assert.AreEqual("Zone_16_SmugglersGrotto", MapExpansionZones.GrottoScene);

            Assert.AreEqual(GameLocation.Elderwood, SceneLoader.ParseLocationFromSceneName(MapExpansionZones.ElderwoodScene));
            Assert.AreEqual(GameLocation.IronridgeMine, SceneLoader.ParseLocationFromSceneName(MapExpansionZones.MineScene));
            Assert.AreEqual(GameLocation.ArchiveCellars, SceneLoader.ParseLocationFromSceneName(MapExpansionZones.CellarsScene),
                "\"Cellars\" must not read as the village's wine cellar");
            Assert.AreEqual(GameLocation.SmugglersGrotto, SceneLoader.ParseLocationFromSceneName(MapExpansionZones.GrottoScene));

            for (int i = 0; i < MapExpansionZones.Scenes.Length; i++)
            {
                Assert.IsTrue(MapExpansionZones.TryGetLocation(MapExpansionZones.Scenes[i], out GameLocation loc));
                Assert.AreEqual(MapExpansionZones.Locations[i], loc);
                Assert.AreEqual(MapExpansionZones.Scenes[i], MapExpansionZones.SceneOf(loc));
                Assert.IsTrue(MapExpansionZones.IsExpansionLocation(loc));
                Assert.IsTrue(VargraveZones.IsZoneScene(MapExpansionZones.Scenes[i]), "listed as a zone (ambience, Test Start)");
            }

            // The older scenes still resolve as before
            Assert.AreEqual(GameLocation.Village, SceneLoader.ParseLocationFromSceneName("Zone_1_VillageAndCellar"));
            Assert.AreEqual(GameLocation.Forest, SceneLoader.ParseLocationFromSceneName("Zone_2_ForestPath"));
            Assert.AreEqual(GameLocation.Library, SceneLoader.ParseLocationFromSceneName("Zone_4_Library"));
            Assert.AreEqual(GameLocation.Tower, SceneLoader.ParseLocationFromSceneName("Zone_6_Tower"));
            Assert.AreEqual(GameLocation.Swamp, SceneLoader.ParseLocationFromSceneName(VargraveZones.SwampScene));
            Assert.AreEqual(GameLocation.FoundersVault, SceneLoader.ParseLocationFromSceneName("Zone_12_FoundersVault"));
            Assert.IsFalse(MapExpansionZones.TryGetLocation("Zone_1_VillageAndCellar", out _));
            Assert.IsFalse(MapExpansionZones.TryGetLocation(null, out _));
            Assert.IsFalse(MapExpansionZones.IsExpansionLocation(GameLocation.Forest));
        }

        [Test]
        public void DisplayNames_AreTheAgreedOnes_OnMapBannerAndDoorSigns()
        {
            Assert.AreEqual("Elderwood", DungeonMapUIController.GetZoneDisplayName(GameLocation.Elderwood));
            Assert.AreEqual("Ironridge Mine", DungeonMapUIController.GetZoneDisplayName(GameLocation.IronridgeMine));
            Assert.AreEqual("Archive Cellars", DungeonMapUIController.GetZoneDisplayName(GameLocation.ArchiveCellars));
            Assert.AreEqual("Smugglers' Grotto", DungeonMapUIController.GetZoneDisplayName(GameLocation.SmugglersGrotto));

            foreach (GameLocation loc in MapExpansionZones.Locations)
            {
                Assert.IsFalse(string.IsNullOrEmpty(MapExpansionZones.Subtitle(loc)), loc + " needs a banner subtitle");

                // A door into the zone is signed with the zone's name, from the scene name alone
                DoorTeleporter door = Track(new GameObject("Door_To_" + loc)).AddComponent<DoorTeleporter>();
                door.TargetSceneName = MapExpansionZones.SceneOf(loc);
                Assert.AreEqual(DungeonMapUIController.GetZoneDisplayName(loc), ZoneExitSign.DestinationName(door));
            }
        }

        [Test]
        public void MapMarkers_SitWhereThePlanPutsThem()
        {
            Assert.AreEqual(new Vector2(600f, 205f), DungeonMapUIController.MapPoint(DungeonMapUIController.KeyElderwood));
            Assert.AreEqual(new Vector2(790f, 95f), DungeonMapUIController.MapPoint(DungeonMapUIController.KeyMine));
            Assert.AreEqual(new Vector2(225f, 540f), DungeonMapUIController.MapPoint(DungeonMapUIController.KeyGrotto));

            Assert.AreEqual(DungeonMapUIController.KeyElderwood, DungeonMapUIController.GetNodeKeyForLocation(GameLocation.Elderwood));
            Assert.AreEqual(DungeonMapUIController.KeyMine, DungeonMapUIController.GetNodeKeyForLocation(GameLocation.IronridgeMine));
            Assert.AreEqual(DungeonMapUIController.KeyGrotto, DungeonMapUIController.GetNodeKeyForLocation(GameLocation.SmugglersGrotto));
            Assert.AreEqual(DungeonMapUIController.KeyLibrary, DungeonMapUIController.GetNodeKeyForLocation(GameLocation.ArchiveCellars),
                "the cellars sit on the Grand Archives' card, like the Founder's Vault on the Hall's");
            Assert.AreEqual(DungeonMapUIController.KeyHall, DungeonMapUIController.GetNodeKeyForLocation(GameLocation.FoundersVault));
        }

        [Test]
        public void NewZones_HaveAmbienceMusicAndATestStartName()
        {
            Assert.AreEqual("Amb_Forest", AmbiencePlayer.LoopFor(GameLocation.Elderwood));
            Assert.AreEqual("Amb_Crypt", AmbiencePlayer.LoopFor(GameLocation.ArchiveCellars));
            foreach (GameLocation loc in MapExpansionZones.Locations)
            {
                string loop = AmbiencePlayer.LoopFor(loc);
                Assert.IsNotNull(loop, "no ambience for " + loc);
                Assert.IsNotNull(Resources.Load<AudioClip>(AudioLibrary.AmbienceRoot + loop), "missing loop " + loop);
                Assert.IsFalse(string.IsNullOrEmpty(TestStartWindow.ZoneLabel(MapExpansionZones.SceneOf(loc))),
                    loc + " has no name in the Test Start window");
            }

            Assert.AreEqual(GameLocation.Forest, MapExpansionZones.MusicParent(GameLocation.Elderwood));
            Assert.AreEqual(GameLocation.Forest, MapExpansionZones.MusicParent(GameLocation.IronridgeMine));
            Assert.AreEqual(GameLocation.Library, MapExpansionZones.MusicParent(GameLocation.ArchiveCellars));
            Assert.AreEqual(GameLocation.Swamp, MapExpansionZones.MusicParent(GameLocation.SmugglersGrotto));

            ZoneMusicSO music = Track(ScriptableObject.CreateInstance<ZoneMusicSO>());
            Assert.AreEqual(music.GetTrackForLocation(GameLocation.Forest), music.GetTrackForLocation(GameLocation.Elderwood));
            Assert.AreEqual(music.GetTrackForLocation(GameLocation.Forest), music.GetTrackForLocation(GameLocation.IronridgeMine));
            Assert.AreEqual(music.GetTrackForLocation(GameLocation.Library), music.GetTrackForLocation(GameLocation.ArchiveCellars));
            Assert.AreEqual(music.GetTrackForLocation(GameLocation.Swamp), music.GetTrackForLocation(GameLocation.SmugglersGrotto));
        }

        #endregion

        #region The newer heroes' quests in the real game

        private static readonly (CharacterClassType cls, string giver, string place)[] RealGivers =
        {
            (CharacterClassType.Cleric, "Lady Othelia", "Castle Courtyard"),
            (CharacterClassType.Ranger, ForestHermit.GiverName, "Elderwood"),
            (CharacterClassType.Barbarian, "Baldur", "Ironridge Mine"),
            (CharacterClassType.Bard, TavernElfWarning.SpeakerName, "Elderwood"),
            (CharacterClassType.Druid, "Mirabel", "Blackfen Marsh"),
            (CharacterClassType.Warlock, HubDialogues.MerchantName, "Archive Cellars"),
            (CharacterClassType.Pirate, "Barnaby", "Smugglers' Grotto"),
        };

        [Test]
        public void ExtendedQuests_AreOfferedByTheirRealGivers_WithoutTheTestScene()
        {
            Assert.IsNull(Object.FindAnyObjectByType<UniqueQuestsTestBootstrap>(), "no test scene bootstrap is loaded");
            Assert.AreEqual(7, ClassQuests.Extended.Length);

            var nodes = new List<DialogueNodeSO>();
            try
            {
                foreach ((CharacterClassType cls, string giver, string place) in RealGivers)
                {
                    PlayerUnit hero = CreateHero(cls);
                    ClassQuests.Definition def = ClassQuests.For(hero);
                    Assert.IsNotNull(def, cls + " has a quest");
                    Assert.IsTrue(ClassQuests.IsExtended(def));

                    DialogueOption offer = ClassQuestDialogues.BuildOption(giver, hero, nodes);
                    Assert.IsNotNull(offer, giver + " offers the " + cls + " quest in the real game");
                    StringAssert.StartsWith("[" + cls + "]", offer.OptionText);

                    DialogueNodeSO answer = offer.NextNodeSuccess;
                    StringAssert.Contains(place, answer.DialogueText, "the giver names the real place");
                    StringAssert.Contains(def.QuestId, answer.Options[0].CombatDebuffTag, "accepting starts the quest");
                    StringAssert.Contains(place, def.Location, "the journal names the real place");

                    // Nobody else's giver offers it, and this giver offers it to nobody else
                    Assert.IsNull(ClassQuestDialogues.BuildOption("Granny Bramble", hero, nodes));
                }

                PlayerUnit knight = CreateHero(CharacterClassType.Warrior);
                Assert.IsNull(ClassQuestDialogues.BuildOption(ForestHermit.GiverName, knight, nodes), "the hermit has nothing for the knight");
                Assert.IsNull(ClassQuestDialogues.BuildOption(HubDialogues.MerchantName, knight, nodes));
                Assert.IsNull(ClassQuestDialogues.BuildOption(TavernElfWarning.SpeakerName, knight, nodes));
                Assert.IsNotNull(ClassQuestDialogues.BuildOption("Baldur", knight, nodes), "Baldur still gives the knight his own quest");
            }
            finally
            {
                ClassQuestDialogues.ReleaseNodes(nodes);
            }
        }

        [Test]
        public void ARewardedQuest_IsNotOfferedAgain()
        {
            var nodes = new List<DialogueNodeSO>();
            try
            {
                PlayerUnit druid = CreateHero(CharacterClassType.Druid);
                Assert.IsNotNull(ClassQuestDialogues.BuildOption("Mirabel", druid, nodes));
                StoryFlags.Set(ClassQuests.Druid.RewardFlag);
                Assert.IsNull(ClassQuestDialogues.BuildOption("Mirabel", druid, nodes));
            }
            finally
            {
                ClassQuestDialogues.ReleaseNodes(nodes);
            }
        }

        [Test]
        public void Hermit_TalksToTheRanger_AndKeepsHisBubbleForEveryoneElse()
        {
            GameObject go = Track(new GameObject("NPC_Old_Hermit"));
            go.AddComponent<CapsuleCollider>();
            ForestHermit hermit = go.AddComponent<ForestHermit>();
            try
            {
                Assert.IsNull(hermit.BuildQuestDialogue(CreateHero(CharacterClassType.Warrior)), "the knight only gets the bubble");

                DialogueNodeSO talk = hermit.BuildQuestDialogue(CreateHero(CharacterClassType.Ranger));
                Assert.IsNotNull(talk, "the ranger gets a real talk");
                Assert.AreEqual(ForestHermit.Line, talk.DialogueText, "it opens on his old line");
                Assert.AreEqual(2, talk.Options.Count);
                StringAssert.StartsWith("[Ranger]", talk.Options[0].OptionText);
                Assert.IsTrue(DialogueController.IsExitOption(talk.Options[1]));

                StoryFlags.Set(ClassQuests.Ranger.RewardFlag);
                Assert.IsNull(hermit.BuildQuestDialogue(CreateHero(CharacterClassType.Ranger)), "back to the bubble once the quest is done");
            }
            finally
            {
                hermit.BuildQuestDialogue(null); // releases the nodes of the last talk
            }
        }

        [Test]
        public void Pip_OffersTheWarlockHerQuest_BeforeHisExitLine()
        {
            GameObject go = Track(new GameObject("NPC_Pip"));
            go.AddComponent<CapsuleCollider>();
            ScriptedNpc pip = go.AddComponent<ScriptedNpc>();
            pip.NpcKind = ScriptedNpc.Kind.TrappedMerchant;

            DialogueNodeSO plain = Track(pip.BuildDialogue(CreateHero(CharacterClassType.Mage)));
            int plainCount = plain.Options.Count;
            foreach (DialogueOption o in plain.Options) StringAssert.DoesNotContain("[Warlock]", o.OptionText);

            DialogueNodeSO withQuest = pip.BuildDialogue(CreateHero(CharacterClassType.Warlock));
            try
            {
                Assert.AreEqual(HubDialogues.MerchantName, withQuest.SpeakerName);
                Assert.AreEqual(plainCount + 1, withQuest.Options.Count, "one more choice for the warlock");
                StringAssert.StartsWith("[Warlock]", withQuest.Options[withQuest.Options.Count - 2].OptionText);
                Assert.IsTrue(DialogueController.IsExitOption(withQuest.Options[withQuest.Options.Count - 1]), "his exit stays last");
            }
            finally
            {
                pip.BuildDialogue(null); // releases the quest nodes of the last talk
            }
        }

        [Test]
        public void BlondeElf_OffersTheBardHisQuest_NextToHerWarning()
        {
            TavernElfWarning elf = NewElf();

            DialogueNodeSO plain = elf.BuildDialogue(CreateHero(CharacterClassType.Warrior));
            Assert.AreEqual(MirrorTwinQuest.WarningLine, plain.DialogueText);
            Assert.AreEqual(1, plain.Options.Count, "only the way on to the word");

            DialogueNodeSO forBard = elf.BuildDialogue(CreateHero(CharacterClassType.Bard));
            Assert.AreEqual(MirrorTwinQuest.WarningLine, forBard.DialogueText, "her warning still comes first");
            Assert.AreEqual(2, forBard.Options.Count);
            StringAssert.StartsWith("[Bard]", forBard.Options[1].OptionText);
            StringAssert.Contains(ClassQuests.Bard.QuestId, forBard.Options[1].NextNodeSuccess.Options[0].CombatDebuffTag);
        }

        #endregion

        #region The magic word, taught again for gold

        [Test]
        public void WrongWord_CanBeBoughtBack_For500Gold_AndTheWallListensAgain()
        {
            Assert.AreEqual(500, MirrorTwinQuest.ReteachPrice);
            StoryFlags.Set(TowerChallenge.CompletedFlag);
            StoryFlags.Set(GiantElixirInteraction.DrunkFlag);
            MirrorWordGate wall = NewWall();
            wall.Choose(MirrorTwinQuest.WordChoices[0]);
            Assert.IsTrue(MirrorTwinQuest.IsWordFailed, "a wrong word");
            Assert.IsFalse(MirrorWordGate.IsReady);

            inventory.AddGold(600);
            TavernElfWarning elf = NewElf();
            DialogueNodeSO talk = elf.BuildDialogue(CreateHero(CharacterClassType.Warrior));
            DialogueOption pay = Find(talk, TavernElfWarning.ReteachOptionText);
            Assert.IsNotNull(pay, "with 500 gold she offers to teach the word again");
            StringAssert.Contains("500", pay.OptionText, "the choice names the price");
            Assert.IsNull(Find(talk, TavernElfWarning.ReteachAskOptionText));
            Assert.AreEqual(600, inventory.CurrentGold, "nothing is paid until the choice is taken");

            int retaught = 0;
            System.Action count = () => retaught++;
            MirrorTwinQuest.WordRetaught += count;
            try
            {
                elf.HandleReteachUpdated(pay.NextNodeSuccess); // the talk reaches her teaching line
                elf.HandleReteachUpdated(pay.NextNodeSuccess); // shown again: no second charge
            }
            finally
            {
                MirrorTwinQuest.WordRetaught -= count;
            }

            Assert.AreEqual(1, retaught);
            Assert.AreEqual(100, inventory.CurrentGold, "500 gold taken, once");
            Assert.IsFalse(StoryFlags.Has(MirrorTwinQuest.WordFailedFlag), "the failed try is cleared");
            Assert.IsFalse(MirrorTwinQuest.IsWordFailed);
            StringAssert.Contains(MirrorTwinQuest.MagicWord, pay.NextNodeSuccess.DialogueText, "she says the word again");
            Assert.IsTrue(MirrorWordGate.IsReady, "the wall asks again");
            wall.Rearm(); // what the wall does on WordRetaught and when the Tower loads
            Assert.IsTrue(wall.IsInteractable, "and can be spoken to");

            // The new try works like the first: the right word opens the room
            wall.Choose(MirrorTwinQuest.MagicWord);
            Assert.IsTrue(MirrorTwinQuest.IsWordSpoken);
            Assert.IsTrue(TowerMirrorRoom.IsOpen);
            Assert.IsNull(Find(elf.BuildDialogue(CreateHero(CharacterClassType.Warrior)), TavernElfWarning.ReteachOptionText),
                "nothing to buy once the wall is open");
        }

        [Test]
        public void TheWord_CanBeBoughtAgain_EveryTimeItFails()
        {
            StoryFlags.Set(TowerChallenge.CompletedFlag);
            StoryFlags.Set(GiantElixirInteraction.DrunkFlag);
            MirrorWordGate wall = NewWall();
            inventory.AddGold(1000);

            for (int round = 1; round <= 2; round++)
            {
                wall.Rearm();
                wall.Choose(MirrorTwinQuest.WordChoices[2]);
                Assert.IsTrue(MirrorTwinQuest.IsWordFailed, "wrong again, round " + round);
                Assert.IsFalse(wall.IsInteractable);
                Assert.IsTrue(MirrorTwinQuest.TryBuyWordAgain(), "she teaches it again, round " + round);
                Assert.AreEqual(1000 - 500 * round, inventory.CurrentGold);
                Assert.IsTrue(MirrorWordGate.IsReady);
            }

            Assert.AreEqual(0, inventory.CurrentGold);
            Assert.IsFalse(MirrorTwinQuest.TryBuyWordAgain(), "nothing failed, nothing to buy");
        }

        [Test]
        public void WithoutTheGold_SheNamesThePrice_AndNothingChanges()
        {
            StoryFlags.Set(TowerChallenge.CompletedFlag);
            StoryFlags.Set(GiantElixirInteraction.DrunkFlag);
            StoryFlags.Set(MirrorTwinQuest.WordFailedFlag);
            inventory.AddGold(499);

            Assert.IsFalse(MirrorTwinQuest.CanAffordReteach);
            TavernElfWarning elf = NewElf();
            DialogueNodeSO talk = elf.BuildDialogue(CreateHero(CharacterClassType.Warrior));
            Assert.IsNull(Find(talk, TavernElfWarning.ReteachOptionText), "no paying choice without 500 gold");
            DialogueOption ask = Find(talk, TavernElfWarning.ReteachAskOptionText);
            Assert.IsNotNull(ask, "she can still be asked");
            Assert.AreEqual(TavernElfWarning.ReteachPriceLine, ask.NextNodeSuccess.DialogueText);
            StringAssert.Contains("500 gold", ask.NextNodeSuccess.DialogueText, "her answer names the price");
            StringAssert.DoesNotContain(MirrorTwinQuest.MagicWord, ask.NextNodeSuccess.DialogueText, "and does not give the word away");

            elf.HandleReteachUpdated(ask.NextNodeSuccess);
            Assert.IsFalse(MirrorTwinQuest.TryBuyWordAgain(), "refused without the gold");
            Assert.AreEqual(499, inventory.CurrentGold, "no gold taken");
            Assert.IsTrue(MirrorTwinQuest.IsWordFailed, "the wall stays silent");
            Assert.IsFalse(MirrorWordGate.IsReady);
        }

        [Test]
        public void WithNoFailedTry_SheSellsNothing()
        {
            inventory.AddGold(900);
            TavernElfWarning elf = NewElf();
            DialogueNodeSO talk = elf.BuildDialogue(CreateHero(CharacterClassType.Warrior));
            Assert.AreEqual(1, talk.Options.Count, "just her warning and the word");
            Assert.IsFalse(MirrorTwinQuest.TryBuyWordAgain());
            Assert.AreEqual(900, inventory.CurrentGold);

            // A beaten twin outranks an old failed flag: nothing to buy either
            StoryFlags.Set(MirrorTwinQuest.WordFailedFlag);
            StoryFlags.Set(MirrorTwinQuest.DefeatedFlag);
            Assert.IsFalse(MirrorTwinQuest.TryBuyWordAgain());
            Assert.AreEqual(900, inventory.CurrentGold);
        }

        #endregion

        #region Helpers

        private static DialogueOption Find(DialogueNodeSO node, string optionText)
        {
            for (int i = 0; i < node.Options.Count; i++)
            {
                if (node.Options[i] != null && node.Options[i].OptionText == optionText) return node.Options[i];
            }
            return null;
        }

        private TavernElfWarning NewElf()
        {
            GameObject go = Track(new GameObject(TavernElfWarning.ElfObjectName));
            go.AddComponent<CapsuleCollider>();
            return go.AddComponent<TavernElfWarning>();
        }

        private MirrorWordGate NewWall()
        {
            GameObject wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wall.name = "Tower_Wall_North";
            return MirrorWordGate.Attach(wall);
        }

        private PlayerUnit CreateHero(CharacterClassType type)
        {
            GameObject go = Track(new GameObject("Hero_" + type));
            go.AddComponent<StatusEffectController>();
            PlayerUnit hero = go.AddComponent<PlayerUnit>();
            hero.InitializeUnit();
            CharacterClassSO cls = Track(ScriptableObject.CreateInstance<CharacterClassSO>());
            cls.Initialize(type, "Test " + type, "Test", 24, 13, 4, 3, new List<AbilitySO> { Track(ScriptableObject.CreateInstance<AbilitySO>()) });
            hero.SetCharacterClass(cls);
            return hero;
        }

        private T Track<T>(T obj) where T : Object
        {
            if (obj != null) made.Add(obj);
            return obj;
        }

        private static void SetStaticProperty(System.Type type, string property, object value)
        {
            PropertyInfo p = type.GetProperty(property, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(p, type.Name + "." + property + " not found");
            p.SetValue(null, value);
        }

        #endregion
    }
}
