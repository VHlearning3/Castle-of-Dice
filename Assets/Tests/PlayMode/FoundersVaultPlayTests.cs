using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Features.FoundersChalice;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// The Founder's Chalice in the Founder's Vault (Vili 2026-11-30) with the whole party: the entry seals the stairs,
    /// a wrong chalice kills the drinker and hands control to the next hero, the right one brings the fallen back,
    /// three wrong chalices end in Game Over, and keeping a chalice past the Great Seal starts the Guardian's fight.
    /// </summary>
    public class FoundersVaultPlayTests
    {
        private const string SaveKey = TestSaveIsolation.Key;
        private string saveBackup;
        private string gameOverMessage;

        [SetUp]
        public void Backup()
        {
            saveBackup = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
            PartySpawner.Enabled = true;
            gameOverMessage = null;
            ChaliceDeathBridge.GameOverOverride = msg => { gameOverMessage = msg; return true; };
        }

        [TearDown]
        public void Restore()
        {
            Time.timeScale = 1f;
            ChaliceDeathBridge.GameOverOverride = null;
            ChalicePassiveChecks.Forced = ChalicePassiveChecks.ForcedOutcome.None;
            GameInput.SetExplorationInputEnabled(true);
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup);
            else PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }

        private IEnumerator EnterVault()
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 10; i++) yield return null;
            MainMenuController menu = MainMenuController.Instance ?? Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
#if UNITY_EDITOR
            CharacterClassSO cls = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>("Assets/Data/Character_Warrior_SirRoland.asset");
#else
            CharacterClassSO cls = null;
#endif
            Assert.IsTrue(menu != null && cls != null, "Main menu and the class load.");
            menu.SelectCharacterClass(cls);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            ChaliceVaultState.ResetAll();

            SceneLoader.Instance.LoadScene(FoundersVaultZone.SceneName, FoundersVaultZone.SpawnFromHall);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            Assert.AreEqual(FoundersVaultZone.SceneName, SceneManager.GetActiveScene().name, "The vault loads.");
            Assert.AreEqual(GameLocation.FoundersVault, GameManager.Instance.CurrentLocation, "The vault is its own zone.");

            float until = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < until && Party.Members.Count < 3) yield return null;
            Assert.AreEqual(3, Party.Members.Count, "The whole party came down.");
            Assert.IsNotNull(ChaliceVaultController.Active, "The vault has its puzzle.");
            ChaliceVaultController.Active.DrinkSeconds = 0.1f;
            ChaliceVaultController.Active.DeathPauseSeconds = 0.1f;
        }

        private static void CloseTalk()
        {
            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) DialogueController.Instance.EndDialogue();
        }

        private static IEnumerator WaitIdle(ChaliceVaultController vault)
        {
            float until = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (vault.IsBusy && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < 5; i++) yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator WrongChaliceKills_ControlMoves_RightChaliceRevives()
        {
            yield return EnterVault();
            ChaliceVaultController vault = ChaliceVaultController.Active;

            // A. entry: sealed stairs, the Guardian speaks
            vault.HandleEntered(Party.Leader);
            Assert.AreEqual(VaultPhase.Active, ChaliceVaultState.Phase);
            Assert.IsTrue(vault.EntrySlab.activeSelf, "The stairs are sealed behind the party.");
            CloseTalk();
            yield return null;

            // C. inspect: every living hero rolls once
            ChalicePassiveChecks.Forced = ChalicePassiveChecks.ForcedOutcome.Pass;
            string text = vault.Inspect(ChaliceCatalog.Find("clay_mug"));
            StringAssert.Contains(ChaliceCatalog.Find("clay_mug").ClueText, text, "A success adds the clue for good.");

            // D. a wrong chalice: the drinker dies outright, the next hero leads
            PlayerUnit drinker = Party.Leader;
            CharacterClassType drinkerType = drinker.CharacterClass.ClassType;
            vault.Drink(vault.FindChalice("ruby_gold"));
            yield return WaitIdle(vault);
            Assert.IsTrue(ChaliceVaultState.IsFallen(drinkerType), "The drinker is remembered as fallen.");
            Assert.IsNotNull(Party.Leader, "Someone leads.");
            Assert.AreNotEqual(drinkerType, Party.Leader.CharacterClass.ClassType, "Control moved to a living hero.");
            Assert.IsTrue(Party.Leader.IsAlive);
            Assert.AreEqual(2, vault.AliveCount(), "Two heroes stand.");
            Assert.IsTrue(GameInput.IsExplorationInputEnabled, "Play goes on.");
            Assert.IsNull(gameOverMessage, "No Game Over while someone lives.");

            // Exploring again does not bring the fallen hero back
            GameManager.Instance.SetMode(GamePlayMode.Dialogue);
            GameManager.Instance.SetMode(GamePlayMode.Exploration);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreEqual(2, vault.AliveCount(), "The fallen stay fallen.");

            // The right chalice: the fallen rise, everyone is whole, the vault is solved
            vault.Drink(vault.FindChalice("clay_mug"));
            yield return WaitIdle(vault);
            Assert.AreEqual(VaultPhase.Resolved, ChaliceVaultState.Phase);
            Assert.AreEqual(3, vault.AliveCount(), "The fallen hero is back.");
            foreach (PlayerUnit hero in Party.Members) Assert.AreEqual(hero.MaxHP, hero.CurrentHP, hero.UnitName + " is whole.");
            Assert.IsFalse(ChaliceVaultState.IsFallen(drinkerType));
            Assert.IsTrue(vault.RewardChest == null || vault.RewardChest.activeSelf, "The chest appears.");
            Assert.IsTrue(vault.Passage == null || vault.Passage.activeSelf, "The passage opens.");
            Assert.IsFalse(vault.EntrySlab.activeSelf, "The stairs open again.");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ThreeWrongChalices_GameOver()
        {
            yield return EnterVault();
            ChaliceVaultController vault = ChaliceVaultController.Active;
            vault.HandleEntered(Party.Leader);
            CloseTalk();
            yield return null;

            foreach (string id in new[] { "ruby_gold", "silver_lion", "crystal_wine" })
            {
                vault.Drink(vault.FindChalice(id));
                yield return WaitIdle(vault);
            }
            Assert.AreEqual(0, vault.AliveCount(), "No one stands.");
            Assert.AreEqual(ChaliceVaultTexts.GameOverMessage, gameOverMessage, "The vault asks for Game Over.");
            GameInput.SetExplorationInputEnabled(true);
            vault.ForgetDeaths(true);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator KeepingAChalicePastTheSeal_StartsTheGuardiansFight()
        {
            yield return EnterVault();
            ChaliceVaultController vault = ChaliceVaultController.Active;
            ChaliceVaultState.MarkEntered();
            ChaliceVaultState.MarkResolved();
            vault.ApplyState();
            Assert.IsTrue(vault.Take(vault.FindChalice("ruby_gold")), "The gold chalice can be taken once solved.");
            Assert.IsTrue(ChaliceVaultController.CarriesAnyChalice());

            vault.HandleSealCrossed(Party.Leader);
            yield return null;
            DialogueController talk = DialogueController.Instance;
            Assert.IsTrue(talk != null && talk.IsInDialogue, "The Guardian warns.");
            DialogueOption keep = null;
            foreach (DialogueOption o in talk.CurrentNode.Options) if (o.OptionText == ChaliceVaultTexts.OptionKeep) keep = o;
            Assert.IsNotNull(keep);
            talk.SelectOption(keep);

            float until = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < until && (TurnManager.Instance == null || !TurnManager.Instance.IsCombatActive)) yield return null;
            Assert.AreEqual(VaultPhase.GuardianHostile, ChaliceVaultState.Phase);
            Assert.IsTrue(TurnManager.Instance != null && TurnManager.Instance.IsCombatActive, "Keeping it starts the fight.");
            TurnManager.Instance.EndCombat(false);
            Party.ReviveAll();
        }

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 40f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < 30; i++) yield return null;
        }
    }
}
