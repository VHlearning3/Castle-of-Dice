using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// The A+C combat HUD (Vili, 2026-10-17): in a fight only the turn order, the turn banner, the hero's HP ring,
    /// the abilities and the target show; the bar stays up on enemy turns (WAIT); every menu opens in a fight and
    /// the game can be saved. With HUD_SHOTS_DIR set, saves review screenshots.
    /// </summary>
    public class CombatHudPlayTests
    {
        private const string SaveKey = "CastleOfDice_SaveData";
        private string saveBackup;
        private float? musicBackup;
        private float? sfxBackup;
        private string shots;

        [SetUp]
        public void BackupPrefs()
        {
            saveBackup = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
            musicBackup = PlayerPrefs.HasKey(PauseMenuUI.MusicVolumeKey) ? PlayerPrefs.GetFloat(PauseMenuUI.MusicVolumeKey) : (float?)null;
            sfxBackup = PlayerPrefs.HasKey(PauseMenuUI.SfxVolumeKey) ? PlayerPrefs.GetFloat(PauseMenuUI.SfxVolumeKey) : (float?)null;
            shots = Environment.GetEnvironmentVariable("HUD_SHOTS_DIR");
            if (!string.IsNullOrEmpty(shots)) Directory.CreateDirectory(shots);
        }

        [TearDown]
        public void RestorePrefs()
        {
            Time.timeScale = 1f;
            StoryPanelUI.CloseIfOpen();
            if (PauseMenuUI.IsPaused) PauseMenuUI.Instance.Resume();
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup);
            else PlayerPrefs.DeleteKey(SaveKey);
            if (musicBackup.HasValue) PlayerPrefs.SetFloat(PauseMenuUI.MusicVolumeKey, musicBackup.Value);
            else PlayerPrefs.DeleteKey(PauseMenuUI.MusicVolumeKey);
            if (sfxBackup.HasValue) PlayerPrefs.SetFloat(PauseMenuUI.SfxVolumeKey, sfxBackup.Value);
            else PlayerPrefs.DeleteKey(PauseMenuUI.SfxVolumeKey);
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator HallGuards_HudShowsTurnHeroAbilitiesAndMenus()
        {
            yield return StartAdventure("Character_Warrior_SirRoland");

            // Exploring: the short hero card, the menu bar, no fight pieces
            CombatHud hud = CombatHud.Instance;
            Assert.IsNotNull(hud, "The A+C HUD layer is built.");
            yield return null;
            Assert.IsTrue(hud.MenuBar.gameObject.activeInHierarchy, "The menu bar shows while exploring.");
            Assert.IsFalse(hud.Rail.gameObject.activeSelf, "No turn order outside a fight.");
            yield return Shot("hud_01_exploring.png");

            SceneLoader.Instance.LoadScene("Zone_5_CastleHall");
            yield return null;
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();

            DungeonRoomController guards = null;
            foreach (DungeonRoomController room in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (room.roomKey == GameManager.ThroneGuardsRoomKey) guards = room;
            }
            Assert.IsNotNull(guards, "The throne door guards' room.");
            guards.TriggerEncounter();
            yield return WaitForCombat();
            yield return WaitForHeroTurn();
            DialogueSkip();
            yield return new WaitForSecondsRealtime(0.5f);

            CombatUIController ui = CombatUIController.Instance;
            PlayerUnit hero = PlayerHUD.FindHero();
            Assert.IsNotNull(ui);
            Assert.IsNotNull(hero);

            // Turn order: every fighter, the hero framed; the banner says it is the hero's turn
            Assert.AreEqual(LivingFighters(), hud.RailCount, "Every living fighter is on the turn order.");
            Assert.AreEqual("YOUR TURN", hud.BannerText.text);
            Assert.IsTrue(hud.BannerText.gameObject.activeInHierarchy);

            // The exploring cards stepped aside
            Transform heroCard = PlayerHUD.Instance.transform.Find("Hero_Status_Card");
            Assert.AreEqual(0f, heroCard.GetComponent<CanvasGroup>().alpha, 0.001f, "The hero card hides in a fight.");
            Transform questCard = PlayerHUD.Instance.transform.Find("Quest_Tracker_Card");
            Assert.AreEqual(0f, questCard.GetComponent<CanvasGroup>().alpha, 0.001f, "The quest card hides in a fight.");

            // The bar: square slots, a locked LV 4 slot (level 1 hero), the potion and END
            Assert.IsTrue(ui.CombatActionBar.activeInHierarchy);
            Assert.AreEqual(CombatUIController.SlotSize, ((RectTransform)ui.AbilityButtons[0].transform).sizeDelta.x, 0.01f);
            Assert.IsTrue(ui.LockedSlot != null && ui.LockedSlot.activeInHierarchy, "The fifth slot shows locked until level 4.");
            Assert.IsNotNull(ui.PotionSlot);
            Assert.AreEqual("END", ui.EndLabel.text);
            HeroOrbUI orb = ui.CombatActionBar.GetComponentInChildren<HeroOrbUI>(true);
            Assert.IsNotNull(orb, "The hero portrait with the HP ring.");
            Assert.AreEqual($"{hero.CurrentHP} / {hero.MaxHP}", orb.HpText.text);
            Assert.AreEqual(hero.ArmorClass.ToString(), orb.AcText.text);
            Assert.IsTrue(ui.ActionsPocket.gameObject.activeInHierarchy, "Dash, Dodge and Disengage sit in the pocket.");

            // Number keys and the target card: aim at the nearest guard
            EnemyUnit target = NearestEnemy(hero);
            Assert.IsNotNull(target);
            MethodInfo preview = typeof(CombatUIController).GetMethod("UpdateHitChancePreview", BindingFlags.Instance | BindingFlags.NonPublic);
            // (the mouse is not over the enemy in a batch run, so the card is put up again right before the shot)
            preview.Invoke(ui, new object[] { target });
            Assert.IsTrue(ui.TargetCard.gameObject.activeSelf, "The target card shows next to the enemy.");
            StringAssert.Contains("to hit", ui.HitChanceText.text);
            yield return Shot("hud_02_your_turn.png", () => preview.Invoke(ui, new object[] { target }));
            preview.Invoke(ui, new object[] { null });

            // Pocket hint card
            ui.ShowRowHint(CombatUIController.RowAction.Disengage);
            yield return null;
            StringAssert.Contains("Disengage", ui.RowHintText.text);
            yield return Shot("hud_03_actions_hint.png");
            ui.ShowRowHint(null);

            // Every menu opens in a fight
            Assert.IsTrue(InventoryUI.EnsureInstance().Open(), "The bag opens in a fight.");
            Assert.IsTrue(InventoryUI.IsCombatBagOpen, "In a fight the bag is the side panel.");
            yield return null;
            yield return Shot("hud_04_bag.png");
            InventoryUI.Instance.Close();

            Assert.IsTrue(CharacterSheetUI.EnsureInstance().Open(), "The hero sheet opens in a fight.");
            yield return null;
            yield return Shot("hud_05_hero_stats.png");
            CharacterSheetUI.Instance.ShowTab(CharacterSheetUI.Tab.SkillsAndLevel);
            yield return null;
            StringAssert.Contains("LEVEL", CharacterSheetUI.Instance.BodyText);
            yield return Shot("hud_06_hero_skills.png");
            CharacterSheetUI.Instance.ShowTab(CharacterSheetUI.Tab.Features);
            yield return null;
            StringAssert.Contains("Death's Door", CharacterSheetUI.Instance.BodyText);
            yield return Shot("hud_07_hero_features.png");
            CharacterSheetUI.Instance.Close();

            QuestJournalUI.Instance.Open();
            yield return null;
            Assert.IsTrue(QuestJournalUI.Instance.IsOpen, "The quest journal opens in a fight.");
            yield return Shot("hud_08_quests.png");
            QuestJournalUI.Instance.Close();

            DungeonMapUIController.Instance.ShowMap();
            yield return null;
            Assert.IsTrue(DungeonMapUIController.Instance.IsMapOpen, "The map opens in a fight.");
            yield return Shot("hud_09_map.png");
            DungeonMapUIController.Instance.CloseMap();

            CombatLogPanel.Toggle();
            yield return null;
            Assert.IsTrue(CombatLogPanel.IsOpen, "The log opens with L / the LOG button.");
            yield return Shot("hud_10_log.png");
            CombatLogPanel.Toggle();

            // Saving is allowed in a fight
            PauseMenuUI.Instance.Open();
            yield return null;
            FieldInfo saveField = typeof(PauseMenuUI).GetField("saveButton", BindingFlags.Instance | BindingFlags.NonPublic);
            Button save = saveField.GetValue(PauseMenuUI.Instance) as Button;
            Assert.IsTrue(save.interactable, "Save Game works in a fight.");
            PauseMenuUI.Instance.Resume();

            // Enemy turn: the bar stays, greyed, END reads WAIT, the banner names the enemy
            ui.GetType().GetMethod("OnEndTurnClicked", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);
            float until = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < until && TurnManager.Instance.CurrentState == TurnState.PlayerTurn) yield return null;
            yield return null;
            if (TurnManager.Instance.IsCombatActive && !(TurnManager.Instance.CurrentActiveUnit is PlayerUnit))
            {
                Assert.IsTrue(ui.CombatActionBar.activeInHierarchy, "The bar stays up on enemy turns.");
                Assert.AreEqual("WAIT", ui.EndLabel.text);
                StringAssert.EndsWith("'S TURN", hud.BannerText.text);
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Shot("hud_11_enemy_turn.png");
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator GargoyleKing_BossBarOverTheBanner()
        {
            yield return StartAdventure("Character_Mage_Elira");
            SceneLoader.Instance.LoadScene("Zone_7_ThroneRoom");
            yield return null;
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();

            DungeonRoomController king = null;
            foreach (DungeonRoomController room in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (room.IsKingRoom) king = room;
            }
            Assert.IsNotNull(king);
            king.TriggerEncounter();
            yield return WaitForCombat();
            yield return WaitForHeroTurn();
            DialogueSkip();
            yield return new WaitForSecondsRealtime(0.5f);

            Transform bossBar = PlayerHUD.Instance.transform.parent.Find(CombatHud.BossBarName);
            Assert.IsNotNull(bossBar);
            Assert.IsTrue(bossBar.gameObject.activeSelf, "The King gets the boss bar.");
            StringAssert.Contains("Gargoyle King", bossBar.Find("Boss_Name").GetComponent<TMP_Text>().text);
            yield return Shot("hud_12_boss.png");
        }

        #region Helpers

        private static int LivingFighters()
        {
            int n = 0;
            foreach (CombatUnit unit in TurnManager.Instance.ActiveUnits) if (unit != null && unit.IsAlive) n++;
            return Mathf.Min(n, CombatHud.MaxRailRows);
        }

        private static EnemyUnit NearestEnemy(PlayerUnit hero)
        {
            EnemyUnit best = null;
            float bestDistance = float.MaxValue;
            foreach (CombatUnit unit in TurnManager.Instance.ActiveUnits)
            {
                if (!(unit is EnemyUnit enemy) || !enemy.IsAlive) continue;
                float d = Vector3.Distance(enemy.transform.position, hero.transform.position);
                if (d < bestDistance) { bestDistance = d; best = enemy; }
            }
            return best;
        }

        private static IEnumerator WaitForCombat()
        {
            float until = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < until && (TurnManager.Instance == null || !TurnManager.Instance.IsCombatActive))
            {
                DialogueSkip();
                yield return null;
            }
            Assert.IsTrue(TurnManager.Instance != null && TurnManager.Instance.IsCombatActive, "The fight starts.");
        }

        private static IEnumerator WaitForHeroTurn()
        {
            float until = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < until
                && !(TurnManager.Instance.CurrentState == TurnState.PlayerTurn && TurnManager.Instance.CurrentActiveUnit is PlayerUnit))
            {
                DialogueSkip();
                if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                yield return null;
            }
            Assert.AreEqual(TurnState.PlayerTurn, TurnManager.Instance.CurrentState, "The hero gets a turn.");
        }

        private static void DialogueSkip()
        {
            if (Dialogue.DialogueController.Instance != null && Dialogue.DialogueController.Instance.IsInDialogue)
            {
                Dialogue.DialogueController.Instance.EndDialogue();
            }
        }

        private IEnumerator Shot(string file, Action beforeRender = null)
        {
            if (string.IsNullOrEmpty(shots)) yield break;
            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam == null) yield break;

            const int w = 1920, h = 1080;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            RenderTexture previous = cam.targetTexture;
            cam.targetTexture = rt;

            // Overlay canvases are not in Camera.Render(): draw them through the camera for this shot
            var switched = new List<Canvas>();
            foreach (Canvas canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f + (1000 - Mathf.Clamp(canvas.sortingOrder, 0, 999)) * 0.001f;
                switched.Add(canvas);
            }
            yield return null;
            beforeRender?.Invoke();
            Canvas.ForceUpdateCanvases();

            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(shots, file), tex.EncodeToPNG());
            cam.targetTexture = previous;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);

            foreach (Canvas canvas in switched)
            {
                if (canvas != null) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
        }

        private static IEnumerator StartAdventure(string classAsset)
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 10; i++) yield return null;
            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            CharacterClassSO cls = LoadClass(classAsset);
            Assert.IsTrue(menu != null && cls != null, "Main menu and the class load.");
            menu.SelectCharacterClass(cls);
            for (int i = 0; i < 5; i++) yield return null;
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return null;
        }

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 30f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < 10; i++) yield return null;
        }

        private static CharacterClassSO LoadClass(string assetName)
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>($"Assets/Data/{assetName}.asset");
#else
            return null;
#endif
        }

        #endregion
    }
}
