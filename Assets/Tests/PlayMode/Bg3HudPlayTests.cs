using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Economy;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// BG3-style HUD fixes (Vili, 2026-11-30): with a picked crew (Kestrel, Roland, Elisa) the party's portraits stand
    /// down the left edge while exploring and stay there in a fight (under the turn order); every ability card keeps
    /// its name on one line and all its text inside the card, the card inside the screen; the Move bar is the big one.
    /// With HUD_SHOTS_DIR set, saves screenshots.
    /// </summary>
    public class Bg3HudPlayTests
    {
        private string shots;

        [SetUp]
        public void SetUp()
        {
            shots = Environment.GetEnvironmentVariable("HUD_SHOTS_DIR");
            if (!string.IsNullOrEmpty(shots)) Directory.CreateDirectory(shots);
            PartySpawner.Enabled = true;
        }

        [TearDown]
        public void TearDown()
        {
            PartySpawner.ClearChosenCrew();
            AbilityTooltipUI.HideTooltip();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator PartyColumn_AbilityCards_AndMoveBar_FitTheScreen()
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 15; i++) yield return null;

            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            Assert.IsNotNull(menu);
            menu.OpenClassSelection();
            for (int i = 0; i < 5; i++) yield return null;
            HeroRosterSO roster = HeroRosterSO.Instance;
            menu.PickHero(roster.ClassFor(CharacterClassType.Ranger));
            menu.PickHero(roster.ClassFor(CharacterClassType.Warrior));
            menu.PickHero(roster.ClassFor(CharacterClassType.Mage));
            menu.BeginPickedAdventure();
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return new WaitForSecondsRealtime(2f);

            // 1. Exploring: three portraits down the left edge, Kestrel framed gold
            PartyFrameUI frame = PlayerHUD.Instance.transform.Find(PartyFrameUI.RootName)?.GetComponent<PartyFrameUI>();
            Assert.IsNotNull(frame, "the party column is built");
            frame.Refresh();
            Assert.AreEqual(3, frame.SlotCount, "a portrait for each of the picked heroes");
            Assert.IsTrue(frame.IsShown, "the party column shows while exploring");
            Assert.IsTrue(frame.SlotIsLeader(0), "Kestrel, the leader, has the gold frame");
            AssertColumnOnLeft(frame);
            yield return Shot("1_party_exploring", null);

            // 2. A fight in the Whispering Woods
            SceneLoader.Instance.LoadScene("Zone_2_ForestPath", "Spawn_From_Village");
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return new WaitForSecondsRealtime(2f);
            PlayerUnit leader = Party.Leader;
            DungeonRoomController room = FindRoom("Zombie");
            Assert.IsNotNull(room, "the Forest's zombie fight");
            Teleport(leader, room.transform.position + new Vector3(0f, 0.5f, 0f));
            yield return new WaitForSecondsRealtime(1.5f);
            TurnManager tm = TurnManager.Instance;
            if (tm == null || !tm.IsCombatActive)
            {
                room.BeginEncounter(leader);
                tm = TurnManager.Instance;
            }
            yield return new WaitForSecondsRealtime(1f);
            StoryPanelUI.CloseIfOpen();
            Assert.IsTrue(tm != null && tm.IsCombatActive, "the zombie fight starts");

            // Kestrel's turn (the others end theirs)
            PlayerUnit kestrel = null;
            for (int turn = 0; turn < 8 && kestrel == null; turn++)
            {
                yield return WaitForHeroTurn(tm);
                if (tm.CurrentActiveUnit is PlayerUnit acting && acting.CharacterClass != null && acting.CharacterClass.ClassType == CharacterClassType.Ranger) kestrel = acting;
                else tm.EndPlayerTurn();
            }
            Assert.IsNotNull(kestrel, "Kestrel gets a turn");
            yield return null;

            frame.Refresh();
            Assert.IsTrue(frame.IsShown, "the party column stays in a fight");
            AssertColumnOnLeft(frame);
            RectTransform rail = CombatHud.Instance != null ? CombatHud.Instance.Rail : null;
            if (rail != null && rail.gameObject.activeInHierarchy)
            {
                Rect railRect = ScreenRect(rail);
                Rect firstSlot = ScreenRect(frame.SlotRect(0));
                Assert.Less(firstSlot.yMax, railRect.yMin + 0.5f, "the portraits sit under the turn order, not on it");
            }

            // 3. The Move bar: the bigger one, inside the action bar's row
            Button move = CombatUIController.Instance.MoveButton;
            Assert.IsNotNull(move);
            RectTransform moveRect = (RectTransform)move.transform;
            Assert.AreEqual(CombatUIController.MoveSegmentWidth, moveRect.rect.width, 0.5f);
            Assert.AreEqual(CombatUIController.MoveSegmentHeight, moveRect.rect.height, 0.5f);
            TMP_Text moveCount = move.transform.Find("Move_Count").GetComponent<TMP_Text>();
            StringAssert.Contains("/" + kestrel.MovementRange, moveCount.text, "the bar says tiles left / tiles of reach");
            yield return Shot("2_fight_party_and_move", null);

            // 4. Every ability card: name on one line, all text inside, card on screen
            IReadOnlyList<Button> buttons = CombatUIController.Instance.AbilityButtons;
            int aimedShot = -1;
            for (int i = 0; i < kestrel.ActiveAbilities.Count && i < buttons.Count; i++)
            {
                if (buttons[i] == null || !buttons[i].gameObject.activeInHierarchy) continue;
                AbilityTooltipUI.ShowTooltipForSlot(i, (RectTransform)buttons[i].transform);
                yield return null;
                AssertCardFits(kestrel.ActiveAbilities[i].AbilityName);
                if (kestrel.ActiveAbilities[i].AbilityName == "Aimed Shot") aimedShot = i;
            }
            Assert.GreaterOrEqual(aimedShot, 0, "Kestrel has Aimed Shot on the bar");
            int shotSlot = aimedShot;
            yield return Shot("3_tooltip_aimed_shot", () => AbilityTooltipUI.ShowTooltipForSlot(shotSlot, (RectTransform)buttons[shotSlot].transform));
            AbilityTooltipUI.ShowTooltipForSlot(shotSlot, (RectTransform)buttons[shotSlot].transform); // without HUD_SHOTS_DIR the picture step shows nothing
            yield return null;
            AssertCardFits("Aimed Shot");
            int last = Mathf.Min(kestrel.ActiveAbilities.Count, buttons.Count) - 1;
            yield return Shot("4_tooltip_last_slot", () => AbilityTooltipUI.ShowTooltipForSlot(last, (RectTransform)buttons[last].transform));
            AbilityTooltipUI.HideTooltip();
        }

        /// <summary>
        /// Pictures of today's menus (bag, hero sheet, journal, map, log, pause) for the BG3 menu rework proposal.
        /// Only with HUD_SHOTS_DIR set; otherwise skipped.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator MenuPictures_ForTheReworkProposal()
        {
            if (string.IsNullOrEmpty(shots)) Assert.Ignore("HUD_SHOTS_DIR not set");
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 15; i++) yield return null;
            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            menu.OpenClassSelection();
            for (int i = 0; i < 5; i++) yield return null;
            yield return Shot("menu_0_party_picker", null);
            HeroRosterSO roster = HeroRosterSO.Instance;
            menu.PickHero(roster.ClassFor(CharacterClassType.Ranger));
            menu.PickHero(roster.ClassFor(CharacterClassType.Warrior));
            menu.PickHero(roster.ClassFor(CharacterClassType.Mage));
            menu.BeginPickedAdventure();
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return new WaitForSecondsRealtime(2f);

            // Equipment (2026-11-30): a found item goes on the leader's free Special slot, the next on a companion
            Assert.IsTrue(MagicItemPickup.Give(MagicItems.OathkeeperShieldId));
            Assert.IsTrue(MagicItemPickup.Give(MagicItems.BootsOfStridingId));
            Assert.IsTrue(Equipment.TryGetWearer(MagicItems.OathkeeperShieldId, out CharacterClassType shieldWearer));
            Assert.AreEqual(CharacterClassType.Ranger, shieldWearer, "Kestrel, the leader, wears the first find");
            Assert.IsTrue(Equipment.TryGetWearer(MagicItems.BootsOfStridingId, out CharacterClassType bootsWearer));
            Assert.AreNotEqual(CharacterClassType.Ranger, bootsWearer, "the boots go to a companion with a free slot");

            InventoryUI.Toggle();
            yield return null;
            InventoryUI bag = InventoryUI.Instance;
            Assert.IsTrue(InventoryUI.IsOpen);
            Assert.GreaterOrEqual(bag.CellCount, 3, "shield, boots and the Rune of Fate in the grid");
            bag.PickItem(MagicItems.BootsOfStridingId);
            Assert.AreEqual("Equip on Kestrel", bag.DetailButtonText);
            yield return Shot("menu_1_bag", null);
            bag.PressDetailButton();
            Assert.IsTrue(Equipment.TryGetWearer(MagicItems.BootsOfStridingId, out bootsWearer));
            Assert.AreEqual(CharacterClassType.Ranger, bootsWearer, "Equip moves the boots to Kestrel");
            Assert.IsFalse(MagicItems.IsWorn(MagicItems.OathkeeperShieldId), "and her shield goes back to the bag");
            bag.ShowHero(CharacterClassType.Warrior);
            bag.PickItem(MagicItems.OathkeeperShieldId);
            bag.PressDetailButton();
            Assert.IsTrue(Equipment.TryGetWearer(MagicItems.OathkeeperShieldId, out shieldWearer));
            Assert.AreEqual(CharacterClassType.Warrior, shieldWearer);
            yield return Shot("menu_1b_bag_roland", null);
            bag.Close();
            yield return null;

            CharacterSheetUI.Toggle();
            yield return Shot("menu_2_hero", null);
            if (CharacterSheetUI.Instance != null) CharacterSheetUI.Instance.Close();
            yield return null;

            if (QuestJournalUI.Instance != null)
            {
                QuestJournalUI.Instance.Open();
                yield return Shot("menu_3_quests", null);
                QuestJournalUI.Instance.Close();
                yield return null;
            }
            if (DungeonMapUIController.Instance != null)
            {
                DungeonMapUIController.Instance.ShowMap();
                yield return Shot("menu_4_map", null);
                DungeonMapUIController.Instance.CloseMap();
                yield return null;
            }
            CombatLogPanel.Toggle();
            yield return Shot("menu_5_log", null);
            CombatLogPanel.Toggle();
            yield return null;
            if (PauseMenuUI.Instance != null)
            {
                PauseMenuUI.Instance.Open();
                yield return Shot("menu_6_pause", null);
            }
            Time.timeScale = 1f;
        }

        private static void AssertColumnOnLeft(PartyFrameUI frame)
        {
            Rect first = ScreenRect(frame.SlotRect(0));
            Assert.Less(first.xMin, Screen.width * 0.1f, "the portraits hug the left edge");
            for (int i = 0; i < frame.SlotCount; i++)
            {
                RectTransform slot = frame.SlotRect(i);
                if (slot == null || !slot.gameObject.activeInHierarchy) continue;
                Rect r = ScreenRect(slot);
                Assert.IsTrue(r.yMin >= -0.5f && r.yMax <= Screen.height + 0.5f, "portrait " + i + " is on screen");
                if (i > 0) Assert.Less(r.yMax, ScreenRect(frame.SlotRect(i - 1)).yMin, "portraits stack downwards");
            }
        }

        private static void AssertCardFits(string abilityName)
        {
            Assert.IsTrue(AbilityTooltipUI.IsShown, abilityName + ": the card shows");
            RectTransform card = AbilityTooltipUI.CardRect;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(card);

            TMP_Text title = AbilityTooltipUI.Title;
            title.ForceMeshUpdate();
            Assert.AreEqual(1, title.textInfo.lineCount, abilityName + ": the name stays on one line");
            Assert.AreEqual(abilityName, title.text);
            Assert.LessOrEqual(title.preferredWidth, title.rectTransform.rect.width + 1f, abilityName + ": the name fits its line");

            Rect cardRect = WorldRect(card);
            foreach (TMP_Text text in AbilityTooltipUI.Texts)
            {
                text.ForceMeshUpdate();
                Rect r = WorldRect(text.rectTransform);
                Assert.IsTrue(cardRect.Contains(r.min - Vector2.one * -0.5f) && cardRect.Contains(r.max - Vector2.one * 0.5f),
                    abilityName + ": " + text.name + " lies inside the card");
                Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1f, abilityName + ": " + text.name + " is not cut off");
            }

            RectTransform canvas = card.parent as RectTransform;
            Rect bounds = WorldRect(canvas);
            Assert.IsTrue(bounds.Contains(cardRect.min) && bounds.Contains(cardRect.max), abilityName + ": the card stays on screen");
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private static Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Canvas canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        private static DungeonRoomController FindRoom(string nameContains)
        {
            foreach (DungeonRoomController room in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (room.name.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0) return room;
            }
            return null;
        }

        private static IEnumerator WaitForHeroTurn(TurnManager tm)
        {
            float until = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < until && tm.IsCombatActive
                && !(tm.CurrentState == TurnState.PlayerTurn && tm.CurrentActiveUnit is PlayerUnit p && p.IsAlive))
            {
                StoryPanelUI.CloseIfOpen();
                yield return null;
            }
            yield return null;
        }

        private static void Teleport(PlayerUnit hero, Vector3 pos)
        {
            PlayerExplorationMovement move = hero.GetComponent<PlayerExplorationMovement>();
            if (move != null) move.TeleportTo(pos, hero.transform.rotation);
            else hero.transform.position = pos;
        }

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 40f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < 30; i++) yield return null;
        }

        /// <summary>
        /// Renders the camera and the UI into a 1600x900 PNG. <paramref name="afterSwitch"/> runs once the canvases
        /// are camera-space at that size (so a card placed then is placed for the picture).
        /// </summary>
        private IEnumerator Shot(string name, Action afterSwitch)
        {
            if (string.IsNullOrEmpty(shots)) yield break;
            yield return new WaitForSecondsRealtime(0.5f);
            Camera cam = Camera.main;
            if (cam == null) yield break;
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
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
            // Batch runs lose focus and open the pause menu; close it unless it is the picture
            if (PauseMenuUI.IsPaused && name.IndexOf("pause", StringComparison.OrdinalIgnoreCase) < 0) PauseMenuUI.Instance.Resume();
            yield return null;
            Canvas.ForceUpdateCanvases();
            afterSwitch?.Invoke();
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            File.WriteAllBytes(Path.Combine(shots, name + ".png"), tex.EncodeToPNG());
            foreach (Canvas canvas in switched) if (canvas != null) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            cam.targetTexture = null;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);
            yield return null;
        }
    }
}
