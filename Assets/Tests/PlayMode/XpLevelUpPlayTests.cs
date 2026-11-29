using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.DevTools;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// XP and the level-up picks in the real HUD (Vili, 2026-10-12): the XP bar under the HP bar, the level 2 window
    /// (+8 Max HP or Rank 2), the level 4 window (attribute or Tough) and the five Rank 2 slots at level 5. The
    /// texts must fit their boxes. With XP_SHOTS_DIR set, saves a screenshot of each.
    /// </summary>
    [Category("Slow")] // over a minute: left out of the fast PlayMode run (Tools/run-tests.ps1 without -Full)
    public class XpLevelUpPlayTests
    {
        private static readonly string[] SavedKeys = { TestSaveIsolation.Key, "CastleOfDice_MusicVolume", "CastleOfDice_SfxVolume" };
        private readonly string[] backup = new string[3];
        private readonly bool[] had = new bool[3];

        [SetUp]
        public void BackupSave()
        {
            for (int i = 0; i < SavedKeys.Length; i++)
            {
                had[i] = PlayerPrefs.HasKey(SavedKeys[i]);
                if (!had[i]) continue;
                backup[i] = i == 0 ? PlayerPrefs.GetString(SavedKeys[i]) : PlayerPrefs.GetFloat(SavedKeys[i]).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        [TearDown]
        public void RestoreSave()
        {
            LevelUpUIController.Instance?.DiscardPendingLevelUps();
            EditorTestStart.End();
            TestSaveIsolation.Restore(); // End() points saves at the real slot: back to the test slot
            Time.timeScale = 1f;
            for (int i = 0; i < SavedKeys.Length; i++)
            {
                if (!had[i]) PlayerPrefs.DeleteKey(SavedKeys[i]);
                else if (i == 0) PlayerPrefs.SetString(SavedKeys[i], backup[i]);
                else PlayerPrefs.SetFloat(SavedKeys[i], float.Parse(backup[i], System.Globalization.CultureInfo.InvariantCulture));
            }
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator XpBar_AndTheLevelUpPicks_FitAndWork()
        {
            LogAssert.ignoreFailingMessages = true;
            var setup = new DevTools.EditorTestStartSetup { scene = "Zone_5_CastleHall", hero = CharacterClassType.Warrior, level = 1 };
            SceneManager.LoadScene(TavernEntrance.VillageSceneName);
            yield return null;
            EditorTestStart.Begin(JsonUtility.ToJson(setup.BuildSave()), setup.spawn);
            float until = Time.realtimeSinceStartup + 90f;
            while (!EditorTestStart.IsReady && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(EditorTestStart.IsReady, "the test start finished");
            for (int i = 0; i < 20; i++) yield return null;

            PlayerProgressionManager progression = PlayerProgressionManager.Instance;
            PlayerUnit hero = UnityEngine.Object.FindAnyObjectByType<PlayerUnit>();
            Assert.IsNotNull(progression);
            Assert.IsNotNull(hero);

            // 1. The XP bar under the HP bar
            progression.AwardExperience(30, "Test", "Test:xp1");
            yield return null;
            HeroXpBar bar = UnityEngine.Object.FindAnyObjectByType<HeroXpBar>();
            Assert.IsNotNull(bar, "the hero card has an XP bar");
            Assert.AreEqual("XP 30 / 50", bar.LabelText);
            Assert.AreEqual(0.6f, bar.Fill, 0.01f);
            AssertFits(bar.GetComponentInChildren<TMP_Text>(), "XP bar text");
            yield return Shot("XP_Bar_Level1.png");

            // 2. Level 2: +8 Max HP or Rank 2
            progression.AwardExperience(25, "Test", "Test:xp2");
            yield return null;
            LevelUpUIController ui = LevelUpUIController.Instance;
            Assert.IsNotNull(ui);
            Assert.IsTrue(ui.IsModalOpen, "55 XP reaches level 2");
            Assert.AreEqual(2, ui.PendingLevel);
            AssertCards(ui, hpShown: true, attributeShown: false, rankShown: true);
            yield return Shot("LevelUp_Level2.png");
            int maxBefore = hero.MaxHP;
            Card(ui, "resilienceCardButton").onClick.Invoke();
            Assert.AreEqual(maxBefore + LevelUpUIController.ResilienceHitPoints, hero.MaxHP);
            yield return null;
            yield return Shot("XP_Bar_Level2.png");

            // 3. Levels 3 and 4 at once: Rank 2 first, then the feat level
            progression.AwardExperience(800 - progression.Experience, "Test", "Test:xp3");
            yield return null;
            Assert.AreEqual(3, ui.PendingLevel);
            Assert.AreEqual(1, ui.QueuedLevelUps, "level 4 waits for its own window");
            Card(ui, "abilityCardButton").onClick.Invoke();
            yield return null;
            Button[] slots = Field<Button[]>(ui, "abilitySlotButtons");
            slots[0].onClick.Invoke();
            Assert.IsTrue(hero.ActiveAbilities[0].IsRank2);
            yield return null;

            Assert.IsTrue(ui.IsModalOpen);
            Assert.AreEqual(4, ui.PendingLevel);
            AssertCards(ui, hpShown: true, attributeShown: true, rankShown: false);
            StringAssert.Contains("TOUGH", Field<TMP_Text>(ui, "resilienceTitleText").text);
            yield return Shot("LevelUp_Level4.png");
            Card(ui, "attributeCardButton").onClick.Invoke();
            Assert.AreEqual(4, hero.PrimaryAttributeBonus);
            Assert.AreEqual(5, hero.ActiveAbilities.Count, "level 4 teaches the fifth ability");

            // 4. Level 5: five abilities to choose from
            progression.AwardExperience(1300 - progression.Experience, "Test", "Test:xp4");
            yield return null;
            Assert.AreEqual(5, ui.PendingLevel);
            AssertCards(ui, hpShown: true, attributeShown: false, rankShown: true);
            yield return Shot("LevelUp_Level5.png");
            Card(ui, "abilityCardButton").onClick.Invoke();
            yield return null;
            slots = Field<Button[]>(ui, "abilitySlotButtons");
            Assert.AreEqual(5, slots.Length);
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(slots[i].gameObject.activeSelf, $"slot {i}");
                AssertFits(slots[i].GetComponentInChildren<TMP_Text>(), $"Rank 2 slot {i}");
            }
            Assert.IsFalse(slots[0].interactable, "slot 0 is Rank 2 already");
            yield return Shot("LevelUp_Level5_Rank2.png");
            slots[4].onClick.Invoke();
            Assert.IsTrue(hero.ActiveAbilities[4].IsRank2, "the level 4 ability reaches Rank 2");
            Assert.AreEqual(5, hero.Level);
            yield return null;
            Assert.AreEqual("XP 1300  (max level)", bar.LabelText);
            yield return Shot("XP_Bar_Level5.png");
        }

        private static Button Card(LevelUpUIController ui, string field) => Field<Button>(ui, field);

        private static T Field<T>(LevelUpUIController ui, string name)
        {
            return (T)typeof(LevelUpUIController).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(ui);
        }

        private static void AssertCards(LevelUpUIController ui, bool hpShown, bool attributeShown, bool rankShown)
        {
            Assert.AreEqual(hpShown, Card(ui, "resilienceCardButton").gameObject.activeSelf, "HP / Tough card");
            Assert.AreEqual(attributeShown, Card(ui, "attributeCardButton").gameObject.activeSelf, "attribute card");
            Assert.AreEqual(rankShown, Card(ui, "abilityCardButton").gameObject.activeSelf, "Rank 2 card");
            foreach (string text in new[] { "titleText", "milestoneSubtitleText", "resilienceTitleText", "resilienceDescText",
                         "attributeTitleText", "attributeDescText", "abilityTitleText", "abilityDescText" })
            {
                TMP_Text t = Field<TMP_Text>(ui, text);
                if (t != null && t.gameObject.activeInHierarchy) AssertFits(t, text);
            }
        }

        private static void AssertFits(TMP_Text text, string what)
        {
            Assert.IsNotNull(text, what);
            text.ForceMeshUpdate();
            Assert.IsFalse(text.isTextOverflowing, $"{what} overflows its box: \"{text.text}\"");
            Vector2 preferred = text.GetPreferredValues(text.text, text.rectTransform.rect.width, 0f);
            Assert.LessOrEqual(preferred.y, text.rectTransform.rect.height + 2f, $"{what} is taller than its box: \"{text.text}\"");
        }

        /// <summary>The game camera with the HUD (overlay canvases drawn onto it for one frame).</summary>
        private static IEnumerator Shot(string name)
        {
            string dir = Environment.GetEnvironmentVariable("XP_SHOTS_DIR");
            if (string.IsNullOrEmpty(dir)) yield break;
            Directory.CreateDirectory(dir);
            yield return null;

            Camera cam = Camera.main;
            if (cam == null)
            {
                CameraFollow follow = UnityEngine.Object.FindAnyObjectByType<CameraFollow>();
                cam = follow != null ? follow.GetComponent<Camera>() : UnityEngine.Object.FindAnyObjectByType<Camera>();
            }
            if (cam == null) yield break;
            DevTools.EncounterDebugOverlay.Visible = false;

            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var overlay = new System.Collections.Generic.List<Canvas>();
            foreach (Canvas c in canvases)
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                overlay.Add(c);
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.05f;
            }
            Canvas.ForceUpdateCanvases();

            const int w = 1600, h = 900;
            RenderTexture rt = new RenderTexture(w, h, 24);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name), tex.EncodeToPNG());
            cam.targetTexture = prev;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);

            foreach (Canvas c in overlay)
            {
                if (c != null) c.renderMode = RenderMode.ScreenSpaceOverlay;
            }
        }
    }
}
