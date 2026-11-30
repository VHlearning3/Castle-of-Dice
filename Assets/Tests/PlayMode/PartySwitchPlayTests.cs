using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
    /// Party phase 3 (Vili, 2026-11-29): in the village Roland leads; switching (F1-F3, portraits) hands control to
    /// Elisa and Sylvaine and back. The scene's hero becomes the chosen one where that hero stood, each hero keeps
    /// their own HP and level, the portraits show who leads, the sheet shows every member, saving keeps everyone,
    /// and no switch happens in a fight. With PARTY_SHOTS_DIR set, saves screenshots.
    /// </summary>
    public class PartySwitchPlayTests
    {
        private const string SaveKey = "CastleOfDice_SaveData";
        private string saveBackup;
        private string shots;

        [SetUp]
        public void Backup()
        {
            saveBackup = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
            shots = Environment.GetEnvironmentVariable("PARTY_SHOTS_DIR");
            if (!string.IsNullOrEmpty(shots)) Directory.CreateDirectory(shots);
            PartySpawner.Enabled = true;
        }

        [TearDown]
        public void Restore()
        {
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup);
            else PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator SwitchingHeroes_MovesControl_AndKeepsEveryonesProgress()
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 10; i++) yield return null;
            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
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

            PlayerUnit sceneHero = Party.Leader;
            Assert.AreEqual(CharacterClassType.Warrior, sceneHero.CharacterClass.ClassType);
            PlayerUnit elisa = PartySpawner.Instance.FindCompanion(CharacterClassType.Mage);
            Assert.IsNotNull(elisa, "Elisa travels with Roland");

            PartyFrameUI frame = PlayerHUD.Instance.transform.Find(PartyFrameUI.RootName)?.GetComponent<PartyFrameUI>();
            Assert.IsNotNull(frame, "the portraits are on the HUD");
            frame.Refresh();
            Assert.IsTrue(frame.IsShown);
            Assert.IsTrue(frame.SlotIsLeader(0), "Roland's portrait has the gold frame");
            yield return Shot("frame_roland_leads");

            // Roland takes a hit, Elisa is a level ahead
            sceneHero.SetCurrentHP(17);
            int rolandMax = sceneHero.MaxHP;
            PlayerDataSO.CompanionData(CharacterClassType.Mage).CurrentLevel = 2;
            elisa.InitializeUnit();
            Assert.AreEqual(2, elisa.Level);
            yield return null;

            // 1. Take control of Elisa
            Vector3 elisaSpot = elisa.transform.position;
            Vector3 rolandSpot = sceneHero.transform.position;
            Assert.IsTrue(PartySwitch.SwitchTo(CharacterClassType.Mage), "F2 hands control to Elisa");
            yield return null;

            Assert.AreSame(sceneHero, Party.Leader, "the scene's own hero is still the one the game follows");
            Assert.AreEqual(CharacterClassType.Mage, sceneHero.CharacterClass.ClassType, "and it is Elisa now");
            Assert.AreEqual(2, sceneHero.Level, "with Elisa's level");
            Assert.Less(Flat(sceneHero.transform.position, elisaSpot), 0.6f, "where Elisa stood");
            PlayerUnit roland = PartySpawner.Instance.FindCompanion(CharacterClassType.Warrior);
            Assert.IsNotNull(roland, "Roland walks along as a companion");
            Assert.AreEqual(17, roland.CurrentHP, "with the HP he had");
            Assert.AreEqual(rolandMax, roland.MaxHP);
            Assert.Less(Flat(roland.transform.position, rolandSpot), 0.6f, "where he stood");
            Assert.IsNull(PartySpawner.Instance.FindCompanion(CharacterClassType.Mage), "Elisa is not also a companion");
            Assert.AreEqual(CharacterClassType.Mage, PlayerDataSO.Session.HeroClassType);
            CameraFollow cam = UnityEngine.Object.FindAnyObjectByType<CameraFollow>();
            Assert.AreSame(sceneHero.transform, cam.Target);
            frame.Refresh();
            Assert.IsTrue(frame.SlotIsLeader(1), "Elisa's portrait has the gold frame");
            Assert.IsFalse(frame.SlotIsLeader(0));
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("frame_elisa_leads");

            // Companions settle into place after the switch (the reconcile keeps both)
            yield return new WaitForSecondsRealtime(1f);
            Assert.AreEqual(2, CountCompanions(), "still two companions after the switch");

            // 2. The sheet shows every party member
            CharacterSheetUI sheet = CharacterSheetUI.EnsureInstance();
            Assert.IsTrue(sheet.Open());
            Assert.AreSame(sceneHero, sheet.ShownHero);
            // The sheet remembers its last page (an earlier test may have left it on Features): HP is on Stats
            sheet.ShowTab(CharacterSheetUI.Tab.Stats);
            sheet.ShowHero(CharacterClassType.Warrior);
            Assert.AreSame(roland, sheet.ShownHero, "the Roland button shows Roland's sheet");
            StringAssert.Contains(roland.CurrentHP + "/" + roland.MaxHP, sheet.BodyText, "Roland's own HP on his page");
            yield return Shot("sheet_roland_tab");
            sheet.Close();
            yield return null;

            // 3. Saving while Elisa leads keeps all three
            SaveSystem.SaveGame(PlayerDataSO.Session, sceneHero);
            PlayerSaveData save = SaveSystem.PeekSave();
            Assert.AreEqual((int)CharacterClassType.Mage, save.characterClass);
            Assert.AreEqual(3, save.party.Count);
            HeroSaveData rolandSaved = save.party.Find(h => h.characterClass == (int)CharacterClassType.Warrior);
            Assert.IsNotNull(rolandSaved);
            Assert.AreEqual(17, rolandSaved.currentHP);

            // 4. No switching in a fight
            GameManager.Instance.SetMode(GamePlayMode.Combat);
            yield return null;
            Assert.IsFalse(PartySwitch.SwitchTo(CharacterClassType.Rogue, false), "no switching mid-fight");
            GameManager.Instance.SetMode(GamePlayMode.Exploration);
            yield return new WaitForSecondsRealtime(1f);

            // 5. Sylvaine, then Roland again
            Assert.IsTrue(PartySwitch.SwitchTo(CharacterClassType.Rogue));
            yield return null;
            Assert.AreEqual(CharacterClassType.Rogue, sceneHero.CharacterClass.ClassType);
            Assert.IsNotNull(PartySpawner.Instance.FindCompanion(CharacterClassType.Mage), "Elisa is a companion again");
            Assert.AreEqual(2, PartySpawner.Instance.FindCompanion(CharacterClassType.Mage).Level, "and keeps her level");

            Assert.IsTrue(PartySwitch.SwitchTo(CharacterClassType.Warrior));
            yield return null;
            Assert.AreEqual(CharacterClassType.Warrior, sceneHero.CharacterClass.ClassType);
            Assert.AreEqual(17, sceneHero.CurrentHP, "Roland comes back with his own HP");
            Assert.AreEqual(1, sceneHero.Level);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual(2, CountCompanions());
            yield return Shot("frame_roland_again");
        }

        private static int CountCompanions()
        {
            var heroes = new List<PlayerUnit>();
            Party.GetRegistered(heroes);
            int count = 0;
            foreach (PlayerUnit hero in heroes) if (hero != null && hero.IsCompanion && hero.gameObject.activeInHierarchy) count++;
            return count;
        }

        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        private IEnumerator Shot(string name)
        {
            if (string.IsNullOrEmpty(shots)) yield break;
            yield return new WaitForSecondsRealtime(0.8f);
            Camera cam = Camera.main;
            if (cam == null) yield break;
            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt;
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
            Canvas.ForceUpdateCanvases();
            cam.Render();
            foreach (Canvas canvas in switched) if (canvas != null) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            File.WriteAllBytes(Path.Combine(shots, name + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);
        }
    }
}
