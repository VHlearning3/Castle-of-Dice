using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// Vili, 2026-11-30 (BG3 style): the choices wait until the line has typed out, and a click during the
    /// typewriter shows the whole line at once. Baldur's greeting in Oakhaven is the line used here.
    /// </summary>
    public class DialogueTypewriterSkipPlayTests
    {
        private const string SaveKey = TestSaveIsolation.Key;
        private string saveBackup;

        [SetUp]
        public void BackupPrefs()
        {
            saveBackup = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
        }

        [TearDown]
        public void RestorePrefs()
        {
            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) DialogueController.Instance.EndDialogue();
            Time.timeScale = 1f;
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup);
            else PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ChoicesWaitForTheLine_AndSkippingShowsTheWholeLine()
        {
            yield return StartAdventure("Character_Warrior_SirRoland");
            PlayerUnit hero = Party.Leader;

            VillageNPC baldur = null;
            foreach (VillageNPC npc in Object.FindObjectsByType<VillageNPC>(FindObjectsSortMode.None))
            {
                if (npc.IsBlacksmith) baldur = npc;
            }
            Assert.IsNotNull(baldur, "Baldur stands in Oakhaven.");

            baldur.Interact(hero);
            yield return Frames(3);
            DialogueUIController ui = DialogueUIController.Instance;
            Assert.IsNotNull(ui);
            Assert.IsTrue(DialogueController.Instance.IsInDialogue, "Baldur talks.");
            Assert.IsTrue(Interactable.IsWorldClickBlocked(), "Clicks on the world wait while he talks.");

            string full = DialogueController.Instance.CurrentNode.DialogueText;
            Assert.IsTrue(ui.IsTyping, "The greeting types out.");
            Assert.IsFalse(ui.ChoicesRevealed, "The choices wait for the line.");
            TMP_Text body = BodyText(ui, full);
            Assert.IsNotNull(body, "The dialogue box has its body text.");
            Assert.Less(body.text.Length, full.Length, "Only part of the line is shown yet.");

            ui.CompleteTyping();
            yield return null;
            Assert.IsFalse(ui.IsTyping);
            Assert.AreEqual(full, body.text, "Skipping shows the whole line at once.");
            Assert.IsTrue(ui.ChoicesRevealed, "Then the choices can be picked.");

            DialogueController.Instance.EndDialogue();
            yield return Frames(3);
            Assert.IsFalse(Interactable.IsWorldClickBlocked(), "After the talk the world can be clicked again.");
        }

        private static TMP_Text BodyText(DialogueUIController ui, string full)
        {
            foreach (TMP_Text t in ui.GetComponentsInChildren<TMP_Text>(false))
            {
                if (t.text.Length > 0 && full.StartsWith(t.text)) return t;
            }
            return null;
        }

        private IEnumerator StartAdventure(string classAsset)
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            yield return Frames(10);
#if UNITY_EDITOR
            CharacterClassSO cls = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>($"Assets/Data/{classAsset}.asset");
#else
            CharacterClassSO cls = null;
#endif
            MainMenuController menu = MainMenuController.Instance ?? Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            Assert.IsTrue(menu != null && cls != null, "Main menu and the class load.");
            menu.SelectCharacterClass(cls);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return Frames(10);
        }

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 30f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            yield return Frames(10);
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }
    }
}
