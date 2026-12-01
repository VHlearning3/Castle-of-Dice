using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// Party XP (playtest 2026-12-01, Vili): in the village with Roland, Elisa and Sylvaine, one XP award levels all
    /// three. The level-up windows come one after another, each for its own hero, and each pick lands on that hero.
    /// A pick left unmade shows LEVEL UP on the hero's portrait, which opens that hero's window.
    /// </summary>
    public class PartyXpPlayTests
    {
        [SetUp]
        public void SetUp()
        {
            PartySpawner.Enabled = true;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator OneAward_LevelsEveryHero_WithAWindowEach()
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 10; i++) yield return null;
            MainMenuController menu = MainMenuController.Instance ?? Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
#if UNITY_EDITOR
            CharacterClassSO warrior = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>("Assets/Data/Character_Warrior_SirRoland.asset");
#else
            CharacterClassSO warrior = null;
#endif
            menu.SelectCharacterClass(warrior);
            float until = Time.realtimeSinceStartup + 40f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            StoryPanelUI.CloseIfOpen();
            yield return new WaitForSecondsRealtime(2f);

            PlayerUnit roland = Party.Leader;
            Assert.AreEqual(CharacterClassType.Warrior, roland.CharacterClass.ClassType);
            PlayerUnit elisa = PartySpawner.Instance.FindCompanion(CharacterClassType.Mage);
            PlayerUnit sylvaine = PartySpawner.Instance.FindCompanion(CharacterClassType.Rogue);
            Assert.IsNotNull(elisa, "Elisa travels with Roland");
            Assert.IsNotNull(sylvaine, "Sylvaine travels with Roland");
            Assert.AreEqual(1, elisa.Level);
            int elisaMax = elisa.MaxHP, sylvaineMax = sylvaine.MaxHP;

            // 1. One battle's XP: everyone reaches level 2 at once, with their own hit points
            PlayerProgressionManager progression = PlayerProgressionManager.Instance;
            Assert.IsTrue(progression.AwardExperience(ExperienceTable.XpForLevel(2), "Test battle", "Test:partyxp"));
            yield return null;
            Assert.AreEqual(2, roland.Level);
            Assert.AreEqual(2, elisa.Level, "Elisa levels with the party");
            Assert.AreEqual(2, sylvaine.Level, "Sylvaine levels with the party");
            Assert.AreEqual(elisaMax + PlayerUnit.HitPointsPerLevel(CharacterClassType.Mage), elisa.MaxHP, "Elisa's own HP per level");
            Assert.AreEqual(sylvaineMax + PlayerUnit.HitPointsPerLevel(CharacterClassType.Rogue), sylvaine.MaxHP);
            Assert.AreEqual(ExperienceTable.XpForLevel(2), elisa.OwnProgression.Experience);

            // 2. Three windows, one hero at a time
            LevelUpUIController ui = LevelUpUIController.Instance;
            Assert.IsTrue(ui.IsModalOpen);
            Assert.AreEqual(2, ui.QueuedLevelUps, "Elisa's and Sylvaine's windows wait their turn");
            PlayerUnit[] order = { roland, elisa, sylvaine };
            for (int i = 0; i < order.Length; i++)
            {
                Assert.IsTrue(ui.IsModalOpen, "window " + (i + 1) + " is open");
                Assert.AreSame(order[i], ui.PendingHero, "window " + (i + 1) + " is " + order[i].UnitName + "'s");
                Assert.AreEqual(2, ui.PendingLevel);
                TMPro.TMP_Text title = Field<TMPro.TMP_Text>(ui, "titleText");
                if (title != null) StringAssert.Contains(order[i].UnitName.ToUpperInvariant(), title.text, "the title names the hero");
                int max = order[i].MaxHP;
                Field<UnityEngine.UI.Button>(ui, "resilienceCardButton").onClick.Invoke();
                yield return null;
                Assert.AreEqual(max + LevelUpUIController.ResilienceHitPoints, order[i].MaxHP, order[i].UnitName + " got the +8");
                Assert.AreEqual(0, order[i].OwnProgression.PendingLevelUps);
            }
            Assert.IsFalse(ui.IsModalOpen, "all three picks made");
            Assert.AreEqual(CharacterClassType.Warrior, PlayerDataSO.Session.HeroClassType, "Roland still leads");

            // 3. A pick left unmade: LEVEL UP on the portrait opens that hero's window
            Assert.IsTrue(progression.AwardExperience(ExperienceTable.XpForLevel(3) - progression.Experience, "Test battle", "Test:partyxp2"));
            yield return null;
            ui.DiscardPendingLevelUps();   // the windows go away, the picks stay owed
            Assert.AreEqual(1, elisa.OwnProgression.PendingLevelUps);
            PartyFrameUI frame = PlayerHUD.Instance.transform.Find(PartyFrameUI.RootName)?.GetComponent<PartyFrameUI>();
            Assert.IsNotNull(frame);
            frame.Refresh();
            int elisaSlot = -1;
            for (int i = 0; i < frame.SlotCount; i++) if (frame.SlotClassShown(i) == CharacterClassType.Mage) elisaSlot = i;
            Assert.GreaterOrEqual(elisaSlot, 0);
            Assert.IsTrue(frame.SlotShowsLevelUp(elisaSlot), "Elisa's portrait says LEVEL UP");
            Assert.IsTrue(PartyFrameUI.OpenLevelUp(CharacterClassType.Mage), "a click opens her window");
            Assert.AreSame(elisa, ui.PendingHero);
            Assert.AreEqual(3, ui.PendingLevel);
            frame.Refresh();
            Assert.IsFalse(frame.SlotShowsLevelUp(elisaSlot), "no mark while her window is open");
            Field<UnityEngine.UI.Button>(ui, "resilienceCardButton").onClick.Invoke();
            yield return null;
            Assert.AreEqual(0, elisa.OwnProgression.PendingLevelUps);
            frame.Refresh();
            Assert.IsFalse(frame.SlotShowsLevelUp(elisaSlot));

            // 4. The save carries every hero's level, XP and the picks still owed
            SaveSystem.SaveGame(PlayerDataSO.Session, roland);
            PlayerSaveData save = SaveSystem.PeekSave();
            HeroSaveData elisaSaved = save.party.Find(h => h.characterClass == (int)CharacterClassType.Mage);
            HeroSaveData sylvaineSaved = save.party.Find(h => h.characterClass == (int)CharacterClassType.Rogue);
            Assert.AreEqual(3, elisaSaved.currentLevel);
            Assert.AreEqual(ExperienceTable.XpForLevel(3), elisaSaved.experience);
            Assert.AreEqual(0, elisaSaved.pendingLevelUps);
            Assert.AreEqual(3, sylvaineSaved.currentLevel);
            Assert.AreEqual(1, sylvaineSaved.pendingLevelUps, "Sylvaine's level 3 pick is still owed");
            Assert.AreEqual(1, save.pendingLevelUps, "and Roland's");
        }

        private static T Field<T>(object target, string name)
        {
            return (T)target.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(target);
        }
    }
}
