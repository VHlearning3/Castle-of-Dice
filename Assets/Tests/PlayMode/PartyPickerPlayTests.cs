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
    /// Choose Your Hero with all ten heroes (Vili, 2026-11-30): every roster hero has a card on screen, the first pick
    /// leads and two more join; the adventure starts with that party, each hero in their own model. With
    /// PARTY_SHOTS_DIR set, saves screenshots of the screen and of the party in the village.
    /// </summary>
    public class PartyPickerPlayTests
    {
        private const string SaveKey = TestSaveIsolation.Key;
        private string saveBackup;

        [SetUp]
        public void Backup()
        {
            saveBackup = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
            PartySpawner.Enabled = true;
        }

        [TearDown]
        public void Restore()
        {
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup);
            else PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
            PartySpawner.ClearChosenCrew();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator PickingALeaderAndTwoCompanions_StartsWithThatParty()
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 15; i++) yield return null;

            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            Assert.IsNotNull(menu);
            menu.OpenClassSelection();
            for (int i = 0; i < 5; i++) yield return null;

            HeroRosterSO roster = HeroRosterSO.Instance;
            Assert.AreEqual(roster.Heroes.Count, menu.PickerCards.Count, "a card for every hero");
            Assert.GreaterOrEqual(menu.PickerCards.Count, 10);
            var rects = new List<Rect>();
            foreach (Transform card in menu.PickerCards)
            {
                Rect r = ScreenRect((RectTransform)card);
                Assert.IsTrue(r.xMin >= -0.5f && r.xMax <= Screen.width + 0.5f && r.yMin >= -0.5f && r.yMax <= Screen.height + 0.5f, card.name + " is on screen");
                foreach (Rect other in rects) Assert.IsFalse(r.Overlaps(other), card.name + " does not cover another card");
                rects.Add(r);
            }
            Assert.IsFalse(BeginButton(menu).interactable, "Begin waits for three heroes");

            CharacterClassSO maren = roster.ClassFor(CharacterClassType.Cleric);
            CharacterClassSO grisa = roster.ClassFor(CharacterClassType.Barbarian);
            CharacterClassSO wren = roster.ClassFor(CharacterClassType.Druid);
            CharacterClassSO roland = roster.ClassFor(CharacterClassType.Warrior);
            menu.PickHero(maren);
            menu.PickHero(roland);
            menu.PickHero(roland);   // dropped again
            menu.PickHero(grisa);
            menu.PickHero(wren);
            Assert.AreEqual(new[] { maren, grisa, wren }, new List<CharacterClassSO>(menu.PartyPicks).ToArray());
            Assert.IsTrue(BeginButton(menu).interactable);
            yield return Shot("party_picker.png");

            menu.BeginPickedAdventure();
            float until = Time.realtimeSinceStartup + 40f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            StoryPanelUI.CloseIfOpen();
            yield return new WaitForSecondsRealtime(2f);

            CollectionAssert.AreEqual(new[] { CharacterClassType.Cleric, CharacterClassType.Barbarian, CharacterClassType.Druid }, PartySpawner.Members);
            PlayerUnit leader = Party.Leader;
            Assert.AreEqual(CharacterClassType.Cleric, leader.CharacterClass.ClassType, "Maren leads");
            AssertOwnModel(leader, CharacterClassType.Cleric);
            foreach (CharacterClassType type in new[] { CharacterClassType.Barbarian, CharacterClassType.Druid })
            {
                PlayerUnit companion = PartySpawner.Instance.FindCompanion(type);
                Assert.IsNotNull(companion, type + " travels with Maren");
                AssertOwnModel(companion, type);
            }
            Assert.IsNull(PartySpawner.Instance.FindCompanion(CharacterClassType.Mage), "Elisa stays home");
            yield return Shot("party_in_village.png");
        }

        private static void AssertOwnModel(PlayerUnit hero, CharacterClassType type)
        {
            HeroClassModels models = hero.GetComponent<HeroClassModels>();
            GameObject model = models.ModelOf(type);
            Assert.IsTrue(model.activeInHierarchy, type + "'s own model is shown");
            Assert.AreSame(model.GetComponent<Animator>(), hero.UnitAnimator, type + " animates its own model");
        }

        private static UnityEngine.UI.Button BeginButton(MainMenuController menu)
        {
            // The modal's name differs between the scene's own menu and one built at runtime: go through a card
            Transform begin = menu.PickerCards[0].parent.Find("Begin_Btn");
            Assert.IsNotNull(begin, "Choose Your Hero has a Begin Adventure button");
            return begin.GetComponent<UnityEngine.UI.Button>();
        }

        private static Rect ScreenRect(RectTransform rt)
        {
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private static IEnumerator Shot(string file)
        {
            string dir = Environment.GetEnvironmentVariable("PARTY_SHOTS_DIR");
            if (string.IsNullOrEmpty(dir)) yield break;
            Directory.CreateDirectory(dir);
            yield return null;
            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam == null) yield break;

            List<Canvas> moved = new List<Canvas>();
            foreach (Canvas c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.1f;
                moved.Add(c);
            }
            const int w = 1600, h = 900;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            RenderTexture previous = cam.targetTexture;
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, file), tex.EncodeToPNG());
            cam.targetTexture = previous;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);
            foreach (Canvas c in moved)
                if (c != null) c.renderMode = RenderMode.ScreenSpaceOverlay;
        }
    }
}
