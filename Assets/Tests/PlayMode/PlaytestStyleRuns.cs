using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// Playtest harness (2026-12-01): three whole-game playthroughs in different player styles. They do not
    /// assert the game's content; they play it like a person would (picker, doors, walking, dialogue, fights,
    /// menus, endings, credits) and write a report of everything odd: errors in the log, stuck dialogue, doors
    /// that do not lead anywhere, places the hero cannot walk to, fights that stall. Reports go to PLAYTEST_DIR
    /// (default Logs/Playtest). Only the final "game reached the end" check fails the test.
    /// </summary>
    [Category("Slow")]
    [Category("Playtest")]
    public class PlaytestStyleRuns
    {
        private const string SaveKey = TestSaveIsolation.Key;
        private string saveBackup;
        private float? musicBackup;
        private float? sfxBackup;

        private readonly StringBuilder report = new StringBuilder();
        private readonly List<string> findings = new List<string>();
        private readonly Dictionary<string, int> errorCounts = new Dictionary<string, int>();
        private readonly Dictionary<string, string> errorWhere = new Dictionary<string, string>();
        private readonly Dictionary<string, int> warningCounts = new Dictionary<string, int>();
        private string style = "";
        private string step = "";
        private string shotsDir;
        private int shotIndex;
        private System.Random rng;
        private Keyboard keyboard;
        private float runStart;

        private enum Fighting { Smart, Chaotic, Afk }

        #region Setup

        [SetUp]
        public void Backup()
        {
            saveBackup = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
            musicBackup = PlayerPrefs.HasKey(PauseMenuUI.MusicVolumeKey) ? PlayerPrefs.GetFloat(PauseMenuUI.MusicVolumeKey) : (float?)null;
            sfxBackup = PlayerPrefs.HasKey(PauseMenuUI.SfxVolumeKey) ? PlayerPrefs.GetFloat(PauseMenuUI.SfxVolumeKey) : (float?)null;
            PartySpawner.Enabled = true;
            TurnManager.AutosaveBeforeFights = true;
            SceneLoader.AutosaveOnZoneChange = true;
            report.Clear(); findings.Clear(); errorCounts.Clear(); errorWhere.Clear(); warningCounts.Clear();
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Collect;
            keyboard = InputSystem.AddDevice<Keyboard>();
            runStart = Time.realtimeSinceStartup;
        }

        [TearDown]
        public void Restore()
        {
            Time.timeScale = 1f;
            Application.logMessageReceived -= Collect;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (PauseMenuUI.IsPaused && PauseMenuUI.Instance != null) PauseMenuUI.Instance.Resume();
            if (DefeatUIController.Instance != null) DefeatUIController.Instance.Hide();
            if (LevelUpUIController.Instance != null) LevelUpUIController.Instance.DiscardPendingLevelUps();
            PlayerPrefs.DeleteKey(SaveSystem.AutosaveKey);
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup); else PlayerPrefs.DeleteKey(SaveKey);
            if (musicBackup.HasValue) PlayerPrefs.SetFloat(PauseMenuUI.MusicVolumeKey, musicBackup.Value); else PlayerPrefs.DeleteKey(PauseMenuUI.MusicVolumeKey);
            if (sfxBackup.HasValue) PlayerPrefs.SetFloat(PauseMenuUI.SfxVolumeKey, sfxBackup.Value); else PlayerPrefs.DeleteKey(PauseMenuUI.SfxVolumeKey);
            PlayerPrefs.Save();
            PartySpawner.ClearChosenCrew();
        }

        #endregion

        #region Run 1: the speedrunner

        /// <summary>Skips every line, takes the shortest way to the King, breaks the crown.</summary>
        [UnityTest, Timeout(3600000)]
        public IEnumerator Run1_Speedrunner()
        {
            Begin("speedrunner", 1);
            yield return StartWithParty(DifficultyLevel.Normal, CharacterClassType.Warrior, CharacterClassType.Cleric, CharacterClassType.Ranger, readIntro: false);
            Time.timeScale = 3f;

            // Tries the Throne Room road straight away: the Forest, the Courtyard, the Hall
            yield return GoTo("Zone_2_ForestPath", walk: true);
            yield return GoTo("Zone_3_CastleCourtyard", walk: true);
            yield return GoTo("Zone_5_CastleHall", walk: true);

            // The barred throne door says why
            DoorTeleporter throne = FindDoorTo("Zone_7_ThroneRoom");
            if (throne != null)
            {
                yield return new WaitForSecondsRealtime(1.3f);
                throne.PerformTeleport(Hero().gameObject);
                yield return Frames(5);
                yield return WaitForLoad();
                Note(SceneManager.GetActiveScene().name == "Zone_5_CastleHall", "Throne Room door stays barred before the guards fall",
                    "Medium: the Throne Room door let the party through before the Great Hall guards were beaten");
            }

            yield return FightRoom(r => r.roomKey == GameManager.ThroneGuardsRoomKey, "Hall throne guards", Fighting.Smart, walkIn: true);
            yield return GoTo("Zone_7_ThroneRoom", walk: true);
            yield return FightRoom(r => r.bossIdentifier == "GargoyleKing", "Gargoyle King", Fighting.Smart, walkIn: true);
            yield return PlayEnding(takeCrown: false);
            yield return Finish();
        }

        #endregion

        #region Run 2: the careful explorer

        /// <summary>Reads everything, walks to every object and person, every zone, every fight, the secret ending.</summary>
        [UnityTest, Timeout(7200000)]
        public IEnumerator Run2_CarefulExplorer()
        {
            Begin("explorer", 2);
            yield return StartWithParty(DifficultyLevel.Normal, CharacterClassType.Mage, CharacterClassType.Bard, CharacterClassType.Druid, readIntro: true);
            Time.timeScale = 2f;

            // Oakhaven: every villager, every barrel, the cellar
            yield return SweepScene(Fighting.Smart, passes: 2);
            yield return GoTo("Zone_Tavern", walk: true);
            yield return SweepScene(Fighting.Smart, passes: 1);
            yield return GoTo("Zone_1_VillageAndCellar", walk: true);
            yield return GoTo("Zone_2_ForestPath", walk: true);
            yield return SweepScene(Fighting.Smart, passes: 2);

            // The Hidden Trail is a rogue's door: it should say so
            DoorTeleporter trail = FindDoorTo("Zone_2.5_SecretForestPath");
            if (trail != null)
            {
                yield return new WaitForSecondsRealtime(1.3f);
                trail.PerformTeleport(Hero().gameObject);
                yield return Frames(5);
                yield return WaitForLoad();
                Note(SceneManager.GetActiveScene().name == "Zone_2_ForestPath", "Hidden Trail door refuses a mage", "Medium: a party without a rogue walked onto the Hidden Trail");
            }

            // Blackfen Marsh and the Vargrave zones, as far as the story lets them
            foreach (string z in new[] { "Zone_8_BlackfenMarsh", "Zone_9_VargraveManor", "Zone_8_BlackfenMarsh", "Zone_10_ElowensTower", "Zone_8_BlackfenMarsh",
                "Skull_Cave_Entrance_area", "Zone_11_VargraveUndercroft", "Skull_Cave_Entrance_area", "Zone_8_BlackfenMarsh", "Zone_2_ForestPath" })
            {
                bool first = !visited.Contains(z);
                yield return GoTo(z, walk: true);
                if (SceneManager.GetActiveScene().name == z && first) yield return SweepScene(Fighting.Smart, passes: 2);
            }

            yield return GoTo("Zone_3_CastleCourtyard", walk: true);
            yield return SweepScene(Fighting.Smart, passes: 2);
            yield return GoTo("Zone_5_CastleHall", walk: true);
            yield return SweepScene(Fighting.Smart, passes: 2);
            yield return GoTo("Zone_4_Library", walk: true);
            yield return SweepScene(Fighting.Smart, passes: 2);
            yield return GoTo("Zone_5_CastleHall", walk: true);
            yield return GoTo("Zone_12_FoundersVault", walk: true);
            yield return SweepScene(Fighting.Smart, passes: 2);
            yield return GoTo("Zone_5_CastleHall", walk: true);

            // The Tower: the elf's word first (from the tavern), then runes, elixir, the wall, the mirror
            yield return GoTo("Zone_6_Tower", walk: true);
            yield return SolveTower();
            yield return SweepScene(Fighting.Smart, passes: 2);
            yield return MirrorTwin();

            // A look into the Throne Room (the King is left for another day)
            yield return GoTo("Zone_5_CastleHall", walk: true);
            yield return GoTo("Zone_7_ThroneRoom", walk: false);
            yield return Shot("throne_room_look");
            if (!InCombat()) yield return GoTo("Zone_5_CastleHall", walk: false);

            // The trident back to the elf: the secret ending
            yield return GoTo("Zone_1_VillageAndCellar", walk: false);
            yield return GoTo("Zone_Tavern", walk: true);
            yield return SecretEnding();
            yield return Finish();
        }

        private readonly HashSet<string> visited = new HashSet<string>();

        private IEnumerator SolveTower()
        {
            step = "Tower challenge";
            TowerChallenge challenge = UnityEngine.Object.FindAnyObjectByType<TowerChallenge>();
            if (challenge == null) { Finding("High", "Zone_6_Tower: no TowerChallenge in the scene"); yield break; }
            for (int i = 0; i < challenge.Pillars.Count && i < TowerChallenge.Solution.Length; i++)
            {
                RunePillar p = challenge.Pillars[i];
                yield return WalkTo(p.transform.position, p.name, 2.2f);
                for (int turns = 0; turns < 6 && p.Current != TowerChallenge.Solution[i]; turns++)
                {
                    p.Interact(Hero());
                    yield return Pump(0.4f);
                }
            }
            yield return Pump(2f);
            Note(challenge.RunesSolved, "Rune pillars solved", "High: setting the runes SUN-MOON-STAR did not solve the Tower");
            yield return HandleCombatIfAny(Fighting.Smart, "Tower after runes");
            MimicChest mimic = UnityEngine.Object.FindAnyObjectByType<MimicChest>();
            if (mimic != null && mimic.IsInteractable)
            {
                yield return WalkTo(mimic.transform.position, "mimic chest", 2.2f);
                mimic.Interact(Hero());
                yield return Pump(1f);
                yield return HandleCombatIfAny(Fighting.Smart, "Tower mimic");
            }
            GiantElixirInteraction elixir = UnityEngine.Object.FindAnyObjectByType<GiantElixirInteraction>();
            if (elixir != null && elixir.IsInteractable)
            {
                yield return WalkTo(elixir.transform.position, "Giant's Elixir", 2.2f);
                elixir.Interact(Hero());
                yield return Pump(1f);
                yield return DriveDialogue("elixir", preferMagicWord: true);
            }
            MirrorWordGate gate = UnityEngine.Object.FindAnyObjectByType<MirrorWordGate>();
            float until = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < until && !InDialogue()) yield return null;
            if (!InDialogue() && gate != null && gate.IsInteractable)
            {
                yield return WalkTo(gate.transform.position, "mirror wall", 2.5f);
                gate.Interact(Hero());
                yield return Pump(0.5f);
            }
            yield return DriveDialogue("mirror wall", preferMagicWord: true);
            Log($"Tower: complete={challenge.IsComplete}, word spoken={StoryFlags.Has(MirrorTwinQuest.WordSpokenFlag)}");
        }

        private IEnumerator MirrorTwin()
        {
            step = "Mirror Twin";
            MirrorTwinEncounter encounter = UnityEngine.Object.FindAnyObjectByType<MirrorTwinEncounter>(FindObjectsInactive.Include);
            if (encounter == null || !StoryFlags.Has(MirrorTwinQuest.WordSpokenFlag))
            {
                Finding("Medium", $"Mirror Twin not reachable for the explorer (encounter {(encounter != null ? "found" : "missing")}, word spoken {StoryFlags.Has(MirrorTwinQuest.WordSpokenFlag)}, warned {StoryFlags.Has(MirrorTwinQuest.WarnedFlag)})");
                yield break;
            }
            yield return WalkTo(new Vector3(0f, Hero().transform.position.y, 25f), "mirror", 3f);
            float until = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < until && !InCombat())
            {
                if (InDialogue()) yield return DriveDialogue("Mirror Twin");
                yield return Pump(0.2f);
            }
            Note(InCombat(), "Mirror Twin fight starts at the mirror", "High: walking up to the mirror after the word did not start the Mirror Twin");
            for (int attempt = 1; attempt <= 3 && !MirrorTwinQuest.IsDefeated; attempt++)
            {
                if (!InCombat())
                {
                    DungeonRoomController twinRoom = FindRoom(r => r.roomKey == "MirrorTwin");
                    if (twinRoom != null && !twinRoom.IsCleared) { twinRoom.TriggerEncounter(); yield return Pump(1f); }
                    float u2 = Time.realtimeSinceStartup + 15f;
                    while (Time.realtimeSinceStartup < u2 && !InCombat()) { if (InDialogue()) yield return DriveDialogue("Mirror Twin"); yield return null; }
                }
                if (!InCombat()) break;
                yield return AutoBattle("Mirror Twin" + (attempt > 1 ? $" (try {attempt})" : ""), Fighting.Smart, god: attempt == 3);
                if (TurnManager.Instance != null && TurnManager.Instance.CurrentState == TurnState.Defeat) yield return GameOverFlow("Mirror_Twin");
                yield return HandleModals("Mirror Twin");
                yield return DriveDialogue("Mirror Twin (after)");
            }
            Note(MirrorTwinQuest.HasTrident, "Black Trident in the bag", "High: the Mirror Twin left no Black Trident");
        }

        private IEnumerator SecretEnding()
        {
            step = "Secret ending";
            GameObject elfGo = GameObject.Find(TavernElfWarning.ElfObjectName);
            TavernElfWarning elf = elfGo != null ? elfGo.GetComponent<TavernElfWarning>() : null;
            if (elf == null) { Finding("High", "Tavern: the blonde elf is missing"); yield break; }
            yield return WalkTo(elf.transform.position, "blonde elf", 2.5f);
            elf.Interact(Hero());
            yield return Pump(0.5f);
            yield return DriveDialogue("blonde elf (trident)", pickFirst: true);
            float until = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < until && GameObject.Find("TowerCleansed_Ending") == null) yield return null;
            Note(GameObject.Find("TowerCleansed_Ending") != null, "Secret ending 'You cleansed the tower' plays", "High: giving the trident did not start the secret ending");
            yield return EndingScreens("TowerCleansed");
        }

        #endregion

        #region Run 3: the chaotic / AFK player

        /// <summary>Wrong order, key spam, menus in fights, dies on purpose, loads, rests, buys and sells, takes the crown.</summary>
        [UnityTest, Timeout(7200000)]
        public IEnumerator Run3_ChaoticAfk()
        {
            Begin("chaotic", 3);
            // Mashes keys over the menu and the intro
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            yield return Frames(15);
            yield return SpamKeys(40);
            yield return StartWithParty(DifficultyLevel.Hard, CharacterClassType.Rogue, CharacterClassType.Barbarian, CharacterClassType.Warlock, readIntro: false, spam: true);
            Time.timeScale = 2f;

            yield return SpamKeys(60);
            yield return ClickRandomButtons(12, "village HUD");
            yield return CloseEverything();

            // Shops: buys and sells at random, then rests with and without rations
            yield return ChaosShop();
            yield return ChaosRest();

            // The cellar, AFK: the party stands still until it falls, then the Game Over screen's first button
            DungeonRoomController cellar = FindRoom(r => r.roomLocation == "Cellar");
            if (cellar != null)
            {
                yield return FightRoom(r => r == cellar, "Cellar (AFK)", Fighting.Afk, walkIn: true, attempts: 1);
                yield return GameOverFlow("cellar");
                if (!cellar.IsCleared) yield return FightRoom(r => r == cellar, "Cellar (retry)", Fighting.Chaotic, walkIn: true);
            }
            else Finding("High", "Zone_1: no cellar fight found");

            // Out of order: Hidden Trail into the Library, the Witch before anything else
            yield return GoTo("Zone_2_ForestPath", walk: false);
            yield return SpamKeys(30);
            yield return GoTo("Zone_2.5_SecretForestPath", walk: true);
            yield return SweepScene(Fighting.Chaotic, passes: 1, chaos: true);
            yield return GoTo("Zone_4_Library", walk: true);
            yield return SaveAndReloadMidway("Library arrival");
            yield return SweepScene(Fighting.Chaotic, passes: 1, chaos: true);

            // Back and forth through the same door, quickly
            yield return GoTo("Zone_5_CastleHall", walk: false);
            for (int i = 0; i < 3; i++)
            {
                yield return GoTo("Zone_4_Library", walk: false, quick: true);
                yield return GoTo("Zone_5_CastleHall", walk: false, quick: true);
            }
            yield return SweepScene(Fighting.Chaotic, passes: 1, chaos: true);
            yield return ChaosRest();

            // The Tower runes in the wrong order, then right
            yield return GoTo("Zone_6_Tower", walk: true);
            TowerChallenge challenge = UnityEngine.Object.FindAnyObjectByType<TowerChallenge>();
            if (challenge != null)
            {
                for (int k = 0; k < 9; k++) { challenge.Pillars[rng.Next(challenge.Pillars.Count)].Interact(Hero()); yield return Pump(0.2f); }
                yield return HandleCombatIfAny(Fighting.Chaotic, "Tower wrong runes");
                yield return SolveTower();
            }
            yield return GoTo("Zone_5_CastleHall", walk: false);
            yield return FightRoom(r => r.roomKey == GameManager.ThroneGuardsRoomKey, "Hall throne guards (chaos)", Fighting.Chaotic, walkIn: true);
            yield return GoTo("Zone_7_ThroneRoom", walk: true);
            yield return SpamKeys(20);
            yield return FightRoom(r => r.bossIdentifier == "GargoyleKing", "Gargoyle King (chaos)", Fighting.Chaotic, walkIn: true);
            yield return PlayEnding(takeCrown: true);

            // After the credits: Continue from the main menu
            MainMenuController menu = Menu();
            if (menu != null && menu.IsMenuOpen && SaveSystem.HasSavedGame())
            {
                step = "Continue after the ending";
                menu.ContinueGame();
                yield return Frames(5);
                yield return WaitForLoad();
                yield return Pump(2f);
                Log($"Continue after the ending: scene {SceneManager.GetActiveScene().name}, menu open {menu.IsMenuOpen}, hero {(Hero() != null)}");
                Note(Hero() != null && !menu.IsMenuOpen, "Continue works after the ending", "Medium: Continue from the main menu after finishing the game does not bring the hero back");
                yield return Shot("continue_after_ending");
            }
            yield return Finish();
        }

        private IEnumerator ChaosShop()
        {
            step = "Shop chaos";
            foreach (VillageNPC npc in UnityEngine.Object.FindObjectsByType<VillageNPC>(FindObjectsSortMode.None))
            {
                if (npc.name.IndexOf("Baldur", StringComparison.OrdinalIgnoreCase) < 0) continue;
                yield return WalkTo(npc.transform.position, npc.name, 2.5f);
                for (int t = 0; t < 3; t++)
                {
                    npc.Interact(Hero());
                    yield return Pump(0.5f);
                    yield return DriveDialogue("Baldur (chaos)", random: true, maxSteps: 12, stopAtShop: true);
                    if (ShopOpen())
                    {
                        yield return Shot("shop_open");
                        yield return ClickRandomButtons(25, "shop");
                        if (ShopOpen()) ShopUIController.Instance.CloseShop();
                    }
                    yield return CloseEverything();
                }
                break;
            }
        }

        private IEnumerator ChaosRest()
        {
            step = "Rest chaos";
            for (int i = 0; i < 3; i++)
            {
                yield return PressKey(Key.R);
                yield return Pump(0.5f);
                yield return DriveDialogue("rest menu", random: true, maxSteps: 6);
                float until = Time.realtimeSinceStartup + 8f;
                while (Time.realtimeSinceStartup < until && RestMenu.Instance.IsCamping) yield return null;
                Note(!RestMenu.Instance.IsCamping, "Rest ends", "High: the camp (rest) never ended");
                yield return CloseEverything();
            }
        }

        private IEnumerator SaveAndReloadMidway(string where)
        {
            step = "Save/load " + where;
            yield return PressKey(Key.Escape);
            yield return Pump(0.3f);
            Note(PauseMenuUI.IsPaused, "Esc opens the pause menu", "Medium: Esc did not open the pause menu in " + where);
            if (!PauseMenuUI.IsPaused && PauseMenuUI.Instance != null) { PauseMenuUI.Instance.Open(); yield return Pump(0.3f); }
            Button save = FindButton("Save");
            if (save != null) { save.onClick.Invoke(); yield return Pump(0.5f); }
            else Finding("Low", "Pause menu has no Save button found by label");
            if (PauseMenuUI.IsPaused) PauseMenuUI.Instance.Resume();
            int gold = InventoryManager.Instance != null ? InventoryManager.Instance.CurrentGold : -1;
            string scene = SceneManager.GetActiveScene().name;
            if (GameLoader.LoadManualSave())
            {
                yield return Frames(5);
                yield return WaitForLoad();
                yield return Pump(1f);
                int goldAfter = InventoryManager.Instance != null ? InventoryManager.Instance.CurrentGold : -1;
                Log($"Reloaded save in {where}: scene {scene} -> {SceneManager.GetActiveScene().name}, gold {gold} -> {goldAfter}, party {PartyCount()}");
                Note(SceneManager.GetActiveScene().name == scene && goldAfter == gold && PartyCount() == 3, "Load Game restores scene, gold and party",
                    $"Medium: Load Game after saving in {where} changed state (scene {scene}->{SceneManager.GetActiveScene().name}, gold {gold}->{goldAfter}, party {PartyCount()})");
            }
            else Finding("Medium", "Load Game failed right after saving in " + where);
            yield return CloseEverything();
        }

        private IEnumerator GameOverFlow(string where)
        {
            step = "Game over " + where;
            float until = Time.realtimeSinceStartup + 10f;
            DefeatUIController defeat = DefeatUIController.Instance ?? UnityEngine.Object.FindAnyObjectByType<DefeatUIController>(FindObjectsInactive.Include);
            while (Time.realtimeSinceStartup < until && (defeat == null || !defeat.gameObject.activeInHierarchy || !AnyActiveButton(defeat.transform))) { yield return null; defeat = DefeatUIController.Instance; }
            yield return Shot("game_over_" + where);
            if (defeat == null) { Finding("High", "No Game Over screen after the party fell in the " + where); yield break; }
            yield return SpamKeys(15);
            MethodInfo retry = typeof(DefeatUIController).GetMethod("OnRetryClicked", BindingFlags.Instance | BindingFlags.NonPublic);
            Note(retry != null, "Game Over retry button", "Low: harness could not find the retry handler");
            if (retry != null) retry.Invoke(defeat, null);
            yield return Frames(5);
            yield return WaitForLoad();
            yield return Pump(2f);
            Log($"After Game Over retry ({where}): scene {SceneManager.GetActiveScene().name}, combat {InCombat()}, party HP {PartyHp()}");
            Note(Hero() != null && Hero().IsAlive, "Party is back after Load Autosave / Try Again", "High: after Game Over the retry left no standing hero");
            yield return Shot("after_retry_" + where);
            yield return CloseEverything();
        }

        #endregion

        #region Shared flow

        private void Begin(string name, int seed)
        {
            style = name;
            LogAssert.ignoreFailingMessages = true;
            rng = new System.Random(1000 + seed);
            string root = Environment.GetEnvironmentVariable("PLAYTEST_DIR");
            if (string.IsNullOrEmpty(root)) root = Path.Combine("Logs", "Playtest");
            shotsDir = Path.Combine(root, name);
            Directory.CreateDirectory(shotsDir);
            report.AppendLine($"Playtest run '{name}' {DateTime.Now:yyyy-MM-dd HH:mm}");
        }

        private IEnumerator StartWithParty(DifficultyLevel difficulty, CharacterClassType lead, CharacterClassType c1, CharacterClassType c2, bool readIntro, bool spam = false)
        {
            step = "New Adventure";
            if (SceneManager.GetActiveScene().name != "Zone_1_VillageAndCellar")
            {
                SceneManager.LoadScene("Zone_1_VillageAndCellar");
                yield return Frames(15);
            }
            MainMenuController menu = Menu();
            if (menu == null) { Finding("High", "No main menu in Zone_1"); yield break; }
            yield return Shot("main_menu");
            menu.OpenRules(); yield return Frames(3); yield return Shot("rules"); menu.CloseRules();
            menu.OpenOptions(); yield return Frames(3); menu.CloseOptions();
            menu.OpenClassSelection();
            yield return Frames(5);
            menu.SelectDifficulty(difficulty);
            HeroRosterSO roster = HeroRosterSO.Instance;
            if (spam) { menu.PickHero(roster.ClassFor(c2)); menu.PickHero(roster.ClassFor(c2)); menu.PickHero(roster.ClassFor(c1)); menu.PickHero(roster.ClassFor(c1)); }
            menu.ResetPartyPicks();
            menu.PickHero(roster.ClassFor(lead));
            menu.PickHero(roster.ClassFor(c1));
            menu.PickHero(roster.ClassFor(c2));
            yield return Shot("hero_select");
            menu.BeginPickedAdventure();
            if (spam) yield return SpamKeys(20);
            yield return Frames(5);
            yield return WaitForLoad();
            yield return Frames(10);
            Note(StoryPanelUI.IsOpen, "Story intro shows", "Low: no story intro after New Adventure");
            if (readIntro) { yield return new WaitForSecondsRealtime(3f); yield return Shot("intro"); }
            StoryPanelUI.CloseIfOpen();
            yield return Pump(1f);
            Note(Hero() != null && PartyCount() == 3, $"Party of 3 starts ({lead}, {c1}, {c2})", $"High: New Adventure did not start with the picked party (party {PartyCount()})");
            visited.Add(SceneManager.GetActiveScene().name);
            yield return Shot("start_village");
        }

        private IEnumerator Finish()
        {
            Time.timeScale = 1f;
            float minutes = (Time.realtimeSinceStartup - runStart) / 60f;
            report.AppendLine();
            report.AppendLine($"Run time {minutes:0.0} min, zones visited: {string.Join(", ", visited)}");
            report.AppendLine();
            report.AppendLine($"FINDINGS ({findings.Count}):");
            foreach (string f in findings) report.AppendLine("  " + f);
            report.AppendLine();
            report.AppendLine($"ERRORS / EXCEPTIONS ({errorCounts.Count} distinct):");
            foreach (var kv in errorCounts) report.AppendLine($"  x{kv.Value}  {kv.Key}    [first at: {errorWhere[kv.Key]}]");
            report.AppendLine();
            report.AppendLine($"WARNINGS ({warningCounts.Count} distinct, top 40):");
            int n = 0;
            foreach (var kv in warningCounts) { if (n++ >= 40) break; report.AppendLine($"  x{kv.Value}  {kv.Key}"); }
            File.WriteAllText(Path.Combine(shotsDir, "..", $"report_{style}.txt"), report.ToString());
            Debug.Log("[Playtest] report written for " + style);
            yield return null;
        }

        #endregion

        #region Travel

        private static readonly Dictionary<string, string[]> Links = new Dictionary<string, string[]>
        {
            { "Zone_1_VillageAndCellar", new[] { "Zone_2_ForestPath", "Zone_Tavern" } },
            { "Zone_Tavern", new[] { "Zone_1_VillageAndCellar" } },
            { "Zone_2_ForestPath", new[] { "Zone_1_VillageAndCellar", "Zone_2.5_SecretForestPath", "Zone_3_CastleCourtyard", "Zone_8_BlackfenMarsh" } },
            { "Zone_2.5_SecretForestPath", new[] { "Zone_2_ForestPath", "Zone_4_Library" } },
            { "Zone_3_CastleCourtyard", new[] { "Zone_2_ForestPath", "Zone_5_CastleHall" } },
            { "Zone_4_Library", new[] { "Zone_2.5_SecretForestPath", "Zone_5_CastleHall" } },
            { "Zone_5_CastleHall", new[] { "Zone_12_FoundersVault", "Zone_3_CastleCourtyard", "Zone_4_Library", "Zone_6_Tower", "Zone_7_ThroneRoom" } },
            { "Zone_6_Tower", new[] { "Zone_5_CastleHall" } },
            { "Zone_7_ThroneRoom", new[] { "Zone_5_CastleHall" } },
            { "Zone_12_FoundersVault", new[] { "Zone_5_CastleHall" } },
            { "Zone_8_BlackfenMarsh", new[] { "Skull_Cave_Entrance_area", "Zone_10_ElowensTower", "Zone_2_ForestPath", "Zone_9_VargraveManor" } },
            { "Zone_9_VargraveManor", new[] { "Zone_8_BlackfenMarsh" } },
            { "Zone_10_ElowensTower", new[] { "Zone_8_BlackfenMarsh" } },
            { "Skull_Cave_Entrance_area", new[] { "Zone_11_VargraveUndercroft", "Zone_8_BlackfenMarsh" } },
            { "Zone_11_VargraveUndercroft", new[] { "Skull_Cave_Entrance_area", "Zone_9_VargraveManor" } },
        };

        private static List<string> Route(string from, string to)
        {
            var prev = new Dictionary<string, string> { { from, null } };
            var q = new Queue<string>();
            q.Enqueue(from);
            while (q.Count > 0)
            {
                string s = q.Dequeue();
                if (s == to) break;
                if (!Links.TryGetValue(s, out string[] next)) continue;
                foreach (string n in next) if (!prev.ContainsKey(n)) { prev[n] = s; q.Enqueue(n); }
            }
            var path = new List<string>();
            if (!prev.ContainsKey(to)) return path;
            for (string s = to; s != from; s = prev[s]) path.Insert(0, s);
            return path;
        }

        /// <summary>Goes scene by scene through the real doors (walking up to each when <paramref name="walk"/>).</summary>
        private IEnumerator GoTo(string scene, bool walk, bool quick = false)
        {
            int guard = 0;
            while (SceneManager.GetActiveScene().name != scene && guard++ < 8)
            {
                string here = SceneManager.GetActiveScene().name;
                List<string> route = Route(here, scene);
                if (route.Count == 0) { Finding("High", $"Harness: no route {here} -> {scene}"); yield break; }
                string next = route[0];
                step = $"Door {here} -> {next}";
                yield return HandleCombatIfAny(Fighting.Smart, "before door");
                if (Party.FirstDowned() != null) yield return HelpUpDowned();
                DoorTeleporter door = FindDoorTo(next);
                for (int pick = 0; pick < 3 && door == null; pick++)
                {
                    // A locked gate (the rogue's Hidden Trail) shows its door once the lock is picked
                    LockpickInteraction lockGate = null;
                    foreach (LockpickInteraction l in UnityEngine.Object.FindObjectsByType<LockpickInteraction>(FindObjectsSortMode.None))
                        if (l.gameObject.activeInHierarchy && l.IsInteractable && l.name.IndexOf("Gate", StringComparison.OrdinalIgnoreCase) >= 0) lockGate = l;
                    if (lockGate == null) break;
                    yield return WalkTo(lockGate.transform.position, "locked gate", 2f);
                    lockGate.Interact(Hero());
                    yield return Pump(0.5f);
                    yield return HandleModals("locked gate");
                    yield return Pump(1.5f);
                    door = FindDoorTo(next);
                    Log($"{here}: picked the lock of {lockGate.name} (try {pick + 1}): door {(door != null ? "appeared" : "still missing")}");
                }
                if (door == null)
                {
                    Finding("High", $"{here}: no door to {next} (expected from the scene files)");
                    yield break;
                }
                if (door.IsStoryLocked || door.IsGuarded)
                {
                    Log($"{here}: door to {next} is {(door.IsGuarded ? "guarded" : "story-locked")} ({door.LockedMessage})");
                    yield break;
                }
                if (walk)
                {
                    bool walked = false;
                    yield return WalkTo(door.transform.position, "door to " + next, 0.5f, r => walked = r, door);
                    yield return new WaitForSecondsRealtime(1.2f);
                    if (door != null && SceneManager.GetActiveScene().name == here && !SceneLoader.Instance.IsLoading) door.Interact(Hero());
                }
                else
                {
                    if (!quick) yield return new WaitForSecondsRealtime(1.2f);
                    door.PerformTeleport(Hero().gameObject);
                }
                yield return Frames(3);
                yield return WaitForLoad();
                yield return Frames(10);
                if (SceneManager.GetActiveScene().name == here)
                {
                    if (quick && door != null) { yield return new WaitForSecondsRealtime(1.3f); if (door != null) door.PerformTeleport(Hero().gameObject); yield return Frames(3); yield return WaitForLoad(); }
                    if (SceneManager.GetActiveScene().name == here)
                    {
                        string toast = LockpickMinigameUI.Instance != null ? LockpickMinigameUI.Instance.VisibleToastMessage : null;
                        Log($"{here}: door to {next} did not take the party (toast: {toast ?? "none"})");
                        if (!string.IsNullOrEmpty(toast)) yield break;
                        Finding("High", $"{here}: the door to {next} ({(door != null ? door.name : "destroyed")}) did nothing, no message");
                        yield break;
                    }
                }
                yield return Arrived(next);
            }
        }

        private IEnumerator Arrived(string scene)
        {
            step = "Arrived " + scene;
            bool first = visited.Add(scene);
            StoryPanelUI.CloseIfOpen();
            yield return Pump(1.5f);
            PlayerUnit hero = Hero();
            if (hero == null) { Finding("High", $"{scene}: no hero after arriving"); yield break; }
            Vector3 p = hero.transform.position;
            // Ground below the feet: the first non-hero collider under a point a little above them
            bool ground = false;
            RaycastHit hit = default;
            float bestY = float.NegativeInfinity;
            foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 0.5f, Vector3.down, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<PlayerUnit>() != null || h.collider.GetComponentInParent<CharacterController>() != null) continue;
                if (h.point.y > bestY) { bestY = h.point.y; hit = h; ground = true; }
            }
            bool onNav = NavMesh.SamplePosition(p, out NavMeshHit nh, 1.5f, NavMesh.AllAreas);
            if (!ground) Finding("High", $"{scene}: the hero arrived over nothing at {p} (no ground below)");
            else if (Mathf.Abs(hit.point.y - p.y) > 0.4f) Finding("Medium", $"{scene}: the hero arrived {hit.point.y - p.y:+0.0;-0.0} m off the ground ({hit.collider.name}) at {p}");
            if (!onNav) Finding("Medium", $"{scene}: arrival point {p} is not on the walkable NavMesh (click-to-move cannot start)");
            int companions = 0;
            foreach (PlayerUnit u in Party.Members) if (u != null && u != hero && u.gameObject.activeInHierarchy && Vector3.Distance(u.transform.position, p) < 12f) companions++;
            if (PartyCount() == 3 && companions < 2) Finding("Medium", $"{scene}: only {companions} companions arrived next to the leader");
            Camera cam = Camera.main;
            if (cam == null) Finding("High", $"{scene}: no main camera");
            else
            {
                Vector3 vp = cam.WorldToViewportPoint(p + Vector3.up);
                if (vp.z < 0 || vp.x < -0.05f || vp.x > 1.05f || vp.y < -0.05f || vp.y > 1.05f) Finding("Medium", $"{scene}: the leader is off screen after arriving (viewport {vp})");
            }
            if (first) yield return Shot("arrive_" + scene);
            Log($"Arrived {scene} at {p} (ground {ground}, navmesh {onNav}, companions near {companions})");
        }

        private static DoorTeleporter FindDoorTo(string scene)
        {
            DoorTeleporter best = null;
            foreach (DoorTeleporter d in UnityEngine.Object.FindObjectsByType<DoorTeleporter>(FindObjectsSortMode.None))
            {
                if (d.TargetSceneName != scene || !d.gameObject.activeInHierarchy) continue;
                if (best == null || (!d.IsStoryLocked && best.IsStoryLocked)) best = d;
            }
            return best;
        }

        /// <summary>Walks with click-to-move; reports and teleports when the hero cannot get there.</summary>
        private IEnumerator WalkTo(Vector3 target, string what, float reach, Action<bool> result = null, DoorTeleporter door = null)
        {
            PlayerUnit hero = Hero();
            if (hero == null) yield break;
            string scene = SceneManager.GetActiveScene().name;
            PlayerExplorationMovement mover = hero.GetComponent<PlayerExplorationMovement>();
            Vector3 goal = target;
            if (NavMesh.SamplePosition(target, out NavMeshHit nh, 4f, NavMesh.AllAreas)) goal = nh.position;
            bool ok = false;
            if (mover != null && !InCombat() && mover.MoveTo(goal, false))
            {
                float until = Time.realtimeSinceStartup + 25f;
                Vector3 last = hero.transform.position;
                float lastMove = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup < until)
                {
                    if (hero == null || SceneManager.GetActiveScene().name != scene || (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading)) { ok = true; break; }
                    if (InCombat() || InDialogue()) { ok = true; break; }
                    Vector3 hp = hero.transform.position;
                    if (Flat(hp, target) <= reach + 1.2f || (!mover.IsMoving && Flat(hp, goal) <= 1.5f)) { ok = true; break; }
                    if ((hp - last).sqrMagnitude > 0.04f) { last = hp; lastMove = Time.realtimeSinceStartup; }
                    else if (Time.realtimeSinceStartup - lastMove > 5f) break;
                    if (!mover.IsMoving && Time.realtimeSinceStartup - lastMove > 1.5f) break;
                    yield return null;
                }
                if (!ok && hero != null && SceneManager.GetActiveScene().name == scene)
                {
                    var path = new NavMeshPath();
                    NavMesh.CalculatePath(hero.transform.position, goal, NavMesh.AllAreas, path);
                    Finding("Medium", $"{scene}: click-to-move could not reach {what} (stopped {Flat(hero.transform.position, target):0.0} m away at {hero.transform.position}, NavMesh path from there: {path.status})");
                    yield return Shot("stuck_" + Safe(what));
                }
            }
            else if (!InCombat())
            {
                Finding("Low", $"{scene}: click-to-move refused a path to {what} at {target} (NavMesh point {(goal != target ? "found" : "missing")})");
            }
            if (!ok && hero != null && SceneManager.GetActiveScene().name == scene && !InCombat()) Teleport(hero, goal, target);
            result?.Invoke(ok);
            yield return Frames(2);
        }

        private static float Flat(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

        private static void Teleport(PlayerUnit hero, Vector3 pos, Vector3 lookAt)
        {
            PlayerExplorationMovement mover = hero.GetComponent<PlayerExplorationMovement>();
            if (mover != null) mover.StopMoving();
            CharacterController cc = hero.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            NavMeshAgent agent = hero.GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled) agent.Warp(pos); else hero.transform.position = pos;
            Vector3 d = lookAt - pos; d.y = 0;
            if (d.sqrMagnitude > 0.01f) hero.transform.rotation = Quaternion.LookRotation(d);
            Physics.SyncTransforms();
            if (cc != null) cc.enabled = true;
        }

        #endregion

        #region Sweeping a scene

        private readonly HashSet<string> touched = new HashSet<string>();

        /// <summary>Walks to every interactable thing and person and uses it; fights every room on the way.</summary>
        private IEnumerator SweepScene(Fighting fighting, int passes, bool chaos = false)
        {
            string scene = SceneManager.GetActiveScene().name;
            for (int pass = 0; pass < passes; pass++)
            {
                var list = new List<Interactable>();
                foreach (Interactable it in UnityEngine.Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                {
                    if (it == null || !it.gameObject.activeInHierarchy || it is DoorTeleporter || it is RunePillar || it is MirrorWordGate) continue;
                    if (it is PlayerUnit) continue;
                    if (style == "explorer" && it.GetType().Name == "ChaliceInteractable") continue; // run 1 of the explorer drank the wrong cups and lost two heroes
                    if (scene == "Zone_7_ThroneRoom" && fighting != Fighting.Chaotic) continue;
                    string key = scene + "/" + TPath(it.transform);
                    if (touched.Contains(key) && !chaos) continue;
                    list.Add(it);
                }
                Log($"Sweep {scene} pass {pass + 1}: {list.Count} things to use");
                Vector3 from = Hero() != null ? Hero().transform.position : Vector3.zero;
                list.Sort((a, b) => Flat(a.transform.position, from).CompareTo(Flat(b.transform.position, from)));
                foreach (Interactable it in list)
                {
                    if (SceneManager.GetActiveScene().name != scene) { Log($"Sweep left {scene} (now {SceneManager.GetActiveScene().name})"); yield return GoTo(scene, walk: false); if (SceneManager.GetActiveScene().name != scene) yield break; break; }
                    if (it == null || !it.gameObject.activeInHierarchy) continue;
                    string label = it.GetType().Name + " '" + it.name + "'";
                    string key = scene + "/" + TPath(it.transform);
                    if (!it.IsInteractable) continue; // hidden for now (the tower's cult note): try again on a later pass
                    touched.Add(key);
                    step = $"{scene}: {label}";
                    yield return WalkTo(it.transform.position, label, Mathf.Max(1.5f, it.InteractionRadius));
                    yield return HandleCombatIfAny(fighting, label + " (walked into)");
                    if (it == null || !it.gameObject.activeInHierarchy || !it.IsInteractable) continue;
                    try { it.Interact(Hero()); }
                    catch (Exception e) { Finding("High", $"{scene}: using {label} threw {e.GetType().Name}: {e.Message}"); }
                    yield return Pump(0.6f);
                    if (chaos) { yield return SpamKeys(6); if (it != null && it.IsInteractable) { try { it.Interact(Hero()); } catch (Exception e) { Finding("High", $"{scene}: using {label} twice threw {e.Message}"); } } }
                    yield return HandleModals(label);
                    yield return DriveDialogue(label, random: chaos, preferMagicWord: true);
                    yield return HandleModals(label);
                    yield return HandleCombatIfAny(fighting, label);
                    yield return WaitWhileLoading();
                }
                // Rooms nobody walked into yet
                foreach (DungeonRoomController room in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
                {
                    if (SceneManager.GetActiveScene().name != scene) break;
                    if (room == null || room.IsCleared || !room.gameObject.activeInHierarchy) continue;
                    if (room.CountEnemiesThatJoin() == 0 && room.roomEnemies.Count == 0 && string.IsNullOrEmpty(room.bossIdentifier)) continue;
                    if (room.IsKingRoom && fighting != Fighting.Chaotic) continue;
                    if (room.roomKey == GameManager.ThroneGuardsRoomKey && style == "explorer" && false) continue;
                    yield return FightRoom(r => r == room, $"{scene} room '{(string.IsNullOrEmpty(room.roomKey) ? room.name : room.roomKey)}'", fighting, walkIn: true);
                }
            }
        }

        private static string TPath(Transform t)
        {
            string p = t.name;
            for (Transform x = t.parent; x != null; x = x.parent) p = x.name + "/" + p;
            return p;
        }

        #endregion

        #region Dialogue and modals

        private static bool InDialogue() => DialogueController.Instance != null && DialogueController.Instance.IsInDialogue;
        private static bool ShopOpen() => ShopUIController.Instance != null && ShopUIController.Instance.IsShopOpen;

        private readonly HashSet<string> chosen = new HashSet<string>();
        private int lockpicks;

        /// <summary>Helps every downed ally up (the out-of-combat Help), as a player must before taking a door.</summary>
        private IEnumerator HelpUpDowned()
        {
            for (int i = 0; i < 3; i++)
            {
                DownedHelpInteractable help = null;
                foreach (DownedHelpInteractable h in UnityEngine.Object.FindObjectsByType<DownedHelpInteractable>(FindObjectsSortMode.None))
                    if (h != null && h.gameObject.activeInHierarchy && h.IsInteractable) { help = h; break; }
                if (help == null) yield break;
                yield return WalkTo(help.transform.position, "downed ally", 1.5f);
                help.Interact(Hero());
                yield return Pump(0.6f);
                Log("Helped a downed ally up out of combat");
            }
        }

        /// <summary>Plays a conversation to its end, preferring choices not seen before (explorer) or random ones (chaos).</summary>
        private IEnumerator DriveDialogue(string who, bool random = false, bool pickFirst = false, bool preferMagicWord = false, int maxSteps = 60, bool stopAtShop = false)
        {
            int steps = 0;
            float stuckSince = -1f;
            DialogueNodeSO lastNode = null;
            while (InDialogue())
            {
                yield return HandleModals(who);
                if (stopAtShop && ShopOpen()) yield break;
                DialogueController dc = DialogueController.Instance;
                if (dc == null || !dc.IsInDialogue) break;
                DialogueNodeSO node = dc.CurrentNode;
                if (node == null) { yield return null; if (stuckSince < 0) stuckSince = Time.realtimeSinceStartup; if (Time.realtimeSinceStartup - stuckSince > 6f) { Finding("Medium", $"{Scene()}: {who}: dialogue open with no node for 6 s"); dc.EndDialogue(); } continue; }
                List<DialogueOption> options = dc.GetVisibleOptions(node);
                if (options == null || options.Count == 0)
                {
                    if (stuckSince < 0) stuckSince = Time.realtimeSinceStartup;
                    if (Time.realtimeSinceStartup - stuckSince > 8f)
                    {
                        Finding("Medium", $"{Scene()}: {who}: dialogue node '{Trim(node.DialogueText)}' ({node.SpeakerName}) has no choices and does not close");
                        dc.EndDialogue();
                    }
                    yield return null;
                    continue;
                }
                stuckSince = -1f;
                if (++steps > maxSteps)
                {
                    if (maxSteps >= 60) Finding("Medium", $"{Scene()}: {who}: dialogue still going after {maxSteps} choices (loop?) at '{Trim(node.DialogueText)}'");
                    dc.EndDialogue();
                    break;
                }
                DialogueOption pick = null;
                if (preferMagicWord) foreach (DialogueOption o in options) if (o.OptionText.Contains(MirrorTwinQuest.MagicWord)) pick = o;
                if (pick == null && pickFirst) pick = options[0];
                if (pick == null && random) pick = options[rng.Next(options.Count)];
                if (pick == null)
                {
                    // New choices first, the way out last; avoid the King's crown (another run takes it)
                    foreach (DialogueOption o in options)
                    {
                        string k = node.name + "|" + node.SpeakerName + "|" + o.OptionText;
                        if (chosen.Contains(k) || DialogueController.IsExitOption(o)) continue;
                        if (o.OptionText.IndexOf("Take the crown", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        if (o.OptionText.IndexOf("Put up your fists", StringComparison.OrdinalIgnoreCase) >= 0) continue; // the explorer does not punch villagers
                        if (preferMagicWord && style == "explorer" && node.SpeakerName == MirrorWordGate.SpeakerName && !o.OptionText.Contains(MirrorTwinQuest.MagicWord)) continue;
                        pick = o;
                        break;
                    }
                    if (pick == null)
                    {
                        foreach (DialogueOption o in options) if (DialogueController.IsExitOption(o)) { pick = o; break; }
                    }
                    if (pick == null) pick = options[options.Count - 1];
                }
                chosen.Add(node.name + "|" + node.SpeakerName + "|" + pick.OptionText);
                if (node == lastNode && steps > 3 && !random && style != "chaotic") { /* the same node again is normal for hubs */ }
                lastNode = node;
                try { dc.SelectOption(pick); }
                catch (Exception e) { Finding("High", $"{Scene()}: {who}: choosing '{pick.OptionText}' threw {e.GetType().Name}: {e.Message}"); dc.EndDialogue(); }
                yield return Pump(0.4f);
            }
            yield return HandleModals(who);
        }

        private static string Trim(string s) => string.IsNullOrEmpty(s) ? "" : (s.Length > 70 ? s.Substring(0, 70) + "..." : s).Replace("\n", " ");

        /// <summary>Dice, level-ups, story panels, shops, minigames: the windows that stop play.</summary>
        private IEnumerator HandleModals(string who)
        {
            for (int i = 0; i < 40; i++)
            {
                bool any = false;
                if (RerollableRoll.IsAwaitingDecision) { RerollableRoll.Accept(); any = true; }
                if (DiceUIController.Instance != null && DiceUIController.Instance.IsDisplaying) { DiceUIController.Instance.Dismiss(); any = true; }
                if (StoryPanelUI.IsOpen) { StoryPanelUI.CloseIfOpen(); any = true; }
                LevelUpUIController lu = LevelUpUIController.Instance;
                if (lu != null && lu.IsModalOpen) { yield return Shot("level_up"); ChooseLevelUp(lu); any = true; }
                if (ShopOpen() && style != "chaotic") { yield return Shot("shop"); ShopUIController.Instance.CloseShop(); any = true; }
                if (LockpickMinigameUI.IsOpen)
                {
                    MethodInfo finish = typeof(LockpickMinigameUI).GetMethod("Finish", BindingFlags.Instance | BindingFlags.NonPublic);
                    finish?.Invoke(LockpickMinigameUI.Instance, new object[] { style == "chaotic" && (lockpicks++ % 2 == 0) ? LockpickOutcome.Cancelled : LockpickOutcome.Unlocked });
                    any = true;
                }
                if (TomeShelfMinigameUI.IsOpen)
                {
                    MethodInfo finish = typeof(TomeShelfMinigameUI).GetMethod("Finish", BindingFlags.Instance | BindingFlags.NonPublic);
                    finish?.Invoke(TomeShelfMinigameUI.Instance, new object[] { true });
                    any = true;
                }
                if (!any) yield break;
                yield return Frames(3);
            }
            Finding("Medium", $"{Scene()}: {who}: a modal window kept reopening");
        }

        private void ChooseLevelUp(LevelUpUIController lu)
        {
            string[] picks = { "OnResilienceChosen", "OnAbilityRankChosen", "OnAttributeChosen", "OnToughChosen" };
            string m = style == "chaotic" ? picks[rng.Next(picks.Length)] : picks[0];
            MethodInfo mi = typeof(LevelUpUIController).GetMethod(m, BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null)
                ?? typeof(LevelUpUIController).GetMethod("OnResilienceChosen", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            try { if (mi != null) mi.Invoke(lu, null); else lu.CloseLevelUpModal(); }
            catch (Exception e) { Finding("High", $"{Scene()}: level-up choice {m} threw {e.InnerException?.Message ?? e.Message}"); lu.CloseLevelUpModal(); }
        }

        private IEnumerator CloseEverything()
        {
            yield return HandleModals("close");
            if (InDialogue()) DialogueController.Instance.EndDialogue();
            if (ShopOpen()) ShopUIController.Instance.CloseShop();
            if (InventoryUI.IsOpen && InventoryUI.Instance != null) InventoryUI.Instance.Close();
            if (CharacterSheetUI.IsOpen && CharacterSheetUI.Instance != null) CharacterSheetUI.Instance.Close();
            if (QuestJournalUI.Instance != null && QuestJournalUI.Instance.IsOpen) QuestJournalUI.Instance.Close();
            if (DungeonMapUIController.Instance != null && DungeonMapUIController.Instance.IsMapOpen) DungeonMapUIController.Instance.CloseMap();
            if (PauseMenuUI.IsPaused && PauseMenuUI.Instance != null) PauseMenuUI.Instance.Resume();
            yield return Frames(3);
        }

        private IEnumerator Pump(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
            {
                if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                yield return null;
            }
        }

        private IEnumerator WaitWhileLoading()
        {
            yield return Frames(2);
            yield return WaitForLoad();
        }

        #endregion

        #region Fights

        private static bool InCombat() => TurnManager.Instance != null && TurnManager.Instance.IsCombatActive;

        private static DungeonRoomController FindRoom(Predicate<DungeonRoomController> which)
        {
            foreach (DungeonRoomController r in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None)) if (which(r)) return r;
            return null;
        }

        private IEnumerator FightRoom(Predicate<DungeonRoomController> which, string label, Fighting fighting, bool walkIn, int attempts = 4)
        {
            step = "Fight: " + label;
            DungeonRoomController room = FindRoom(which);
            if (room == null) { Finding("High", $"{Scene()}: fight '{label}' not found"); yield break; }
            if (room.IsCleared) { Log($"{label}: already cleared"); yield break; }
            if (!InCombat() && walkIn)
            {
                yield return WalkTo(room.transform.position + room.gridCenterOffset, label, 1.5f);
                float until = Time.realtimeSinceStartup + 6f;
                while (Time.realtimeSinceStartup < until && !InCombat() && !InDialogue() && !(room.IsAwaitingBossDialogue)) yield return null;
                if (InDialogue()) { yield return Shot("boss_talk_" + Safe(label)); yield return DriveDialogue(label + " (pre-fight talk)", random: fighting == Fighting.Chaotic); }
            }
            if (!InCombat() && !room.IsCleared)
            {
                Log($"{label}: walking in did not start it, triggering");
                room.TriggerEncounter();
                yield return Pump(1f);
                if (InDialogue()) yield return DriveDialogue(label + " (pre-fight talk)", random: fighting == Fighting.Chaotic);
                if (!InCombat() && !room.IsCleared) { room.BeginEncounter(Hero()); yield return Pump(1f); if (InDialogue()) yield return DriveDialogue(label + " (pre-fight talk)"); }
            }
            if (!InCombat())
            {
                if (!room.IsCleared) Finding("High", $"{Scene()}: fight '{label}' could not be started");
                yield break;
            }
            for (int attempt = 1; attempt <= attempts; attempt++)
            {
                bool god = attempt == attempts && attempts > 1;
                if (god) Finding("Medium", $"{Scene()}: '{label}' lost {attempts - 1} times in a row ({style}, party levels {PartyLevels()}); last try with the harness healing the party (balance?)");
                yield return AutoBattle(label + (attempt > 1 ? $" (try {attempt})" : ""), fighting, god);
                if (room.IsCleared || !InCombat() && !(TurnManager.Instance != null && TurnManager.Instance.CurrentState == TurnState.Defeat)) break;
                if (attempt == attempts) break;
                if (attempt == attempts - 1 && attempts > 1) { /* next try is the healed one */ }
                // Lost: the Game Over screen's own button (Load Autosave / Try Again)
                yield return GameOverFlow(Safe(label));
                if (fighting == Fighting.Afk) fighting = Fighting.Smart;
                room = FindRoom(which);
                if (room == null || room.IsCleared) break;
                if (!InCombat())
                {
                    yield return WalkTo(room.transform.position + room.gridCenterOffset, label, 1.5f);
                    yield return Pump(2f);
                    if (InDialogue()) yield return DriveDialogue(label);
                    if (!InCombat()) { room.TriggerEncounter(); yield return Pump(1f); if (InDialogue()) yield return DriveDialogue(label); }
                }
                if (!InCombat()) break;
            }
            yield return Pump(1.5f);
            yield return HandleModals(label);
            yield return DriveDialogue(label + " (after)", random: fighting == Fighting.Chaotic);
            room = FindRoom(which);
            Log($"{label}: cleared={room != null && room.IsCleared}, party HP {PartyHp()}");
        }

        private IEnumerator HandleCombatIfAny(Fighting fighting, string label)
        {
            if (!InCombat()) yield break;
            yield return AutoBattle(label, fighting);
            if (TurnManager.Instance != null && TurnManager.Instance.CurrentState == TurnState.Defeat) yield return GameOverFlow(Safe(label));
            yield return HandleModals(label);
            yield return DriveDialogue(label + " (after)");
        }

        private IEnumerator AutoBattle(string label, Fighting fighting, bool god = false)
        {
            step = "Battle: " + label;
            TurnManager tm = TurnManager.Instance;
            if (tm == null || !tm.IsCombatActive) yield break;
            yield return Pump(1.5f);
            yield return Shot("fight_" + Safe(label));
            int heroTurns = 0, menus = 0;
            float start = Time.realtimeSinceStartup;
            float lastProgress = Time.realtimeSinceStartup;
            CombatUnit lastActive = null;
            int lastTurn = -1;
            bool cheated = false;
            while (tm != null && tm.IsCombatActive)
            {
                yield return HandleModals(label);
                if (InDialogue()) yield return DriveDialogue(label + " (mid-fight)", random: fighting == Fighting.Chaotic);
                if (tm.CurrentActiveUnit != lastActive || tm.TurnCounter != lastTurn) { lastActive = tm.CurrentActiveUnit; lastTurn = tm.TurnCounter; lastProgress = Time.realtimeSinceStartup; }
                if (Time.realtimeSinceStartup - lastProgress > 45f)
                {
                    Finding("High", $"{Scene()}: fight '{label}' stalled for 45 s on {(lastActive != null ? lastActive.name : "nobody")} ({tm.CurrentState})");
                    if (tm.CurrentState == TurnState.PlayerTurn) tm.EndPlayerTurn(); else tm.NextTurn();
                    lastProgress = Time.realtimeSinceStartup;
                }
                if (Time.realtimeSinceStartup - start > 900f || heroTurns > 90)
                {
                    Finding("Medium", $"{Scene()}: fight '{label}' still going after {heroTurns} hero turns / {(Time.realtimeSinceStartup - start) / 60f:0} min: harness ended it (balance?)");
                    KillAll(); cheated = true;
                    yield return Pump(3f);
                    break;
                }
                if (tm.CurrentState == TurnState.PlayerTurn && tm.CurrentActiveUnit is PlayerUnit hero && !hero.IsWalking)
                {
                    heroTurns++;
                    if (god) foreach (PlayerUnit p in Party.Members) if (p != null && p.IsAlive) p.Heal(999);
                    if (fighting == Fighting.Afk) { yield return Pump(0.5f); tm.EndPlayerTurn(); }
                    else
                    {
                        if (fighting == Fighting.Chaotic && rng.NextDouble() < 0.35) { yield return OpenMenuMidFight(); menus++; }
                        yield return HeroTurn(hero, fighting);
                        if (tm.IsCombatActive && tm.CurrentActiveUnit == hero && tm.CurrentState == TurnState.PlayerTurn) tm.EndPlayerTurn();
                    }
                    yield return Pump(0.2f);
                }
                yield return null;
            }
            string end = tm != null ? tm.CurrentState.ToString() : "none";
            Log($"Battle '{label}' ({fighting}): {end} after {heroTurns} hero turns, {(Time.realtimeSinceStartup - start):0} s{(cheated ? " (ended by harness)" : "")}{(menus > 0 ? $", {menus} menus opened mid-fight" : "")}");
            yield return Pump(1f);
            yield return Shot("after_" + Safe(label));
        }

        private static void KillAll()
        {
            if (TurnManager.Instance == null) return;
            var foes = new List<EnemyUnit>();
            foreach (CombatUnit u in TurnManager.Instance.ActiveUnits) if (u is EnemyUnit e && e.IsAlive) foes.Add(e);
            foreach (EnemyUnit e in foes) e.TakeDamage(9999);
        }

        private IEnumerator OpenMenuMidFight()
        {
            Key[] keys = { Key.I, Key.C, Key.J, Key.M, Key.L, Key.Escape, Key.H, Key.Tab };
            Key k = keys[rng.Next(keys.Length)];
            yield return PressKey(k);
            yield return Pump(0.3f);
            if (rng.NextDouble() < 0.5) yield return ClickRandomButtons(3, "mid-fight " + k);
            if (rng.NextDouble() < 0.2)
            {
                // Saves in the middle of the fight, from the pause menu
                yield return PressKey(Key.Escape);
                yield return Pump(0.2f);
                Button save = FindButton("Save");
                if (save != null) save.onClick.Invoke();
                yield return Pump(0.3f);
            }
            yield return CloseEverything();
        }

        private IEnumerator HeroTurn(PlayerUnit hero, Fighting fighting)
        {
            GridManager grid = GridManager.Instance;
            if (grid == null || hero == null || !hero.IsAlive) yield break;

            // A downed ally first: help them up
            if (hero.CanHelp && fighting == Fighting.Smart) { hero.HelpUp(); yield return Pump(1f); yield break; }

            EnemyUnit target = NearestEnemy(hero);
            if (target == null) yield break;

            int slot = 0;
            var usable = new List<int>();
            for (int i = 0; i < 5; i++) if (hero.GetAbility(i) != null && hero.CanUseAbility(i)) usable.Add(i);
            if (usable.Count == 0) yield break;
            if (fighting == Fighting.Chaotic) slot = usable[rng.Next(usable.Count)];
            else
            {
                // Heal a hurt friend, else the strongest damage spell in reach
                PlayerUnit hurt = MostHurtAlly();
                int best = -1, bestScore = -1;
                foreach (int i in usable)
                {
                    AbilitySO a = hero.GetAbility(i);
                    int score = a.HealsTarget ? (hurt != null && hurt.CurrentHP < hurt.MaxHP * 0.45f ? 100 : -1)
                        : a.DealsDamage && !a.TargetsAllies ? a.DamageDiceCount * a.DamageDiceSides + a.BaseValue : 1;
                    if (score > bestScore) { bestScore = score; best = i; }
                }
                slot = best < 0 ? usable[0] : best;
            }
            AbilitySO ability = hero.GetAbility(slot);
            int range = Mathf.Max(1, ability.Range);

            if (fighting == Fighting.Chaotic && rng.NextDouble() < 0.2)
            {
                if (rng.NextDouble() < 0.5 && hero.CanDash) hero.Dash(); else if (hero.CanDodge) hero.Dodge();
            }

            // Step out of hazards, then close in
            GridTile standing = grid.GetTileAt(hero.GridPosition);
            bool needMove = !ability.TargetsAllies && ability.TargetType != AbilityTargetType.Self
                && (grid.GetDistance(hero.GridPosition, target.GridPosition) > range || !grid.HasLineOfSight(hero.GridPosition, target.GridPosition));
            if (!hero.HasMovedThisTurn && (needMove || (standing != null && standing.HazardWarning)))
            {
                GridTile tile = grid.FindBestReachableTileToTarget(hero.GridPosition, hero.MovementRange, target.GridPosition, range)
                    ?? grid.FindReachableTileClosestToTarget(hero.GridPosition, hero.MovementRange, target.GridPosition);
                if (fighting == Fighting.Chaotic && rng.NextDouble() < 0.3)
                {
                    List<GridTile> all = grid.GetReachableTiles(hero.GridPosition, hero.MovementRange);
                    if (all.Count > 0) tile = all[rng.Next(all.Count)];
                }
                if (tile != null && tile != hero.CurrentTile)
                {
                    hero.WalkToTile(tile);
                    hero.HasMovedThisTurn = true;
                    float until = Time.realtimeSinceStartup + 12f;
                    while (hero != null && hero.IsWalking && Time.realtimeSinceStartup < until) yield return null;
                    if (hero != null && hero.IsWalking) Finding("Medium", $"{Scene()}: {hero.UnitName} still walking 12 s after a grid move");
                }
            }
            if (hero == null || !hero.IsAlive || !InCombat()) yield break;
            target = NearestEnemy(hero);
            if (target == null) yield break;

            // Target: enemy, ally or self, or (chaos) any tile
            var candidates = new List<Vector2Int>();
            if (ability.TargetType == AbilityTargetType.Self) candidates.Add(hero.GridPosition);
            else if (ability.TargetsAllies) { PlayerUnit h = MostHurtAlly(); if (h != null) candidates.Add(h.GridPosition); candidates.Add(hero.GridPosition); }
            else if (ability.TargetsEmptyTile)
            {
                foreach (GridTile t in grid.GetReachableTiles(hero.GridPosition, range)) if (!t.IsOccupied) { candidates.Add(t.GridPosition); if (candidates.Count > 3) break; }
            }
            else candidates.Add(target.GridPosition);
            if (fighting == Fighting.Chaotic && rng.NextDouble() < 0.25)
            {
                List<GridTile> any = grid.GetReachableTiles(hero.GridPosition, range + 2);
                if (any.Count > 0) candidates.Insert(0, any[rng.Next(any.Count)].GridPosition);
            }
            bool used = false;
            foreach (Vector2Int c in candidates)
            {
                try { used = hero.UseAbility(slot, c, AbilityExecutor.Instance); }
                catch (Exception e) { Finding("High", $"{Scene()}: {hero.UnitName} using {ability.AbilityName} threw {e.GetType().Name}: {e.Message}"); }
                if (used) break;
            }
            float settle = Time.realtimeSinceStartup + 3.5f;
            while (Time.realtimeSinceStartup < settle && InCombat())
            {
                if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                yield return null;
            }
            yield return HandleModals("turn");
        }

        private static EnemyUnit NearestEnemy(PlayerUnit hero)
        {
            if (TurnManager.Instance == null || GridManager.Instance == null) return null;
            EnemyUnit best = null;
            int bestDist = int.MaxValue;
            foreach (CombatUnit unit in TurnManager.Instance.ActiveUnits)
            {
                if (!(unit is EnemyUnit enemy) || !enemy.IsAlive) continue;
                int d = GridManager.Instance.GetDistance(hero.GridPosition, enemy.GridPosition);
                if (d < bestDist) { bestDist = d; best = enemy; }
            }
            return best;
        }

        private static PlayerUnit MostHurtAlly()
        {
            PlayerUnit best = null;
            float worst = 2f;
            foreach (PlayerUnit p in Party.Members)
            {
                if (p == null || !p.IsAlive) continue;
                float f = p.CurrentHP / (float)Mathf.Max(1, p.MaxHP);
                if (f < worst) { worst = f; best = p; }
            }
            return best;
        }

        #endregion

        #region Endings

        private IEnumerator PlayEnding(bool takeCrown)
        {
            step = "Ending";
            float until = Time.realtimeSinceStartup + 40f;
            while (Time.realtimeSinceStartup < until && !InDialogue()) yield return HandleModals("ending");
            Note(InDialogue(), "The King's crown is offered after the fight", "High: no ending conversation after the Gargoyle King fell");
            yield return Shot("crown_offer");
            int guard = 0;
            while (InDialogue() && guard++ < 30)
            {
                DialogueController dc = DialogueController.Instance;
                List<DialogueOption> opts = dc.GetVisibleOptions(dc.CurrentNode);
                if (opts == null || opts.Count == 0) { yield return Pump(0.5f); continue; }
                DialogueOption pick = opts[0];
                foreach (DialogueOption o in opts)
                {
                    if (takeCrown && o.OptionText.Contains("[Take the crown]")) pick = o;
                    if (!takeCrown && o.OptionText.Contains("[Break the crown]")) pick = o;
                }
                dc.SelectOption(pick);
                yield return Pump(0.6f);
            }
            // The ending plays its own scenes and talks; follow them
            yield return EndingScreens(takeCrown ? "Evil" : "Good");
            Note(StoryFlags.Has(ThroneRoomEnding.AdventureCompleteFlag) || takeCrown, "Adventure counted as complete", "Medium: AdventureComplete flag missing after the ending");
            if (takeCrown) Note(StoryFlags.Has(ThroneRoomEnding.EvilEndingFlag), "Evil ending flag set", "Medium: taking the crown did not set the evil ending flag");
        }

        /// <summary>Talks through the closing scene, presses Continue on the stats, waits out the credits, checks the menu.</summary>
        private IEnumerator EndingScreens(string which)
        {
            step = "Ending screens " + which;
            float until = Time.realtimeSinceStartup + 240f;
            bool sawStats = false, sawCredits = false;
            while (Time.realtimeSinceStartup < until)
            {
                if (InDialogue()) { yield return Shot("ending_talk"); yield return DriveDialogue("ending " + which, pickFirst: true); }
                GameObject stats = GameObject.Find("Ending_Stats");
                if (stats != null)
                {
                    if (!sawStats) { sawStats = true; yield return new WaitForSecondsRealtime(1.2f); yield return Shot("ending_stats_" + which); }
                    Button b = stats.GetComponentInChildren<Button>();
                    if (b != null) b.onClick.Invoke();
                }
                if (GameObject.Find("Ending_Credits") != null && !sawCredits) { sawCredits = true; yield return new WaitForSecondsRealtime(4f); yield return Shot("credits_" + which); }
                MainMenuController menu = MainMenuController.Instance;
                if (sawCredits && GameObject.Find("Ending_Credits") == null && menu != null && menu.IsMenuOpen) break;
                yield return null;
            }
            yield return WaitForLoad();
            yield return Pump(2f);
            Note(sawStats, $"{which} ending: stats screen", $"High: the {which} ending showed no stats screen");
            Note(sawCredits, $"{which} ending: credits roll", $"High: the {which} ending rolled no credits");
            MainMenuController m = Menu();
            Note(m != null && m.IsMenuOpen, $"{which} ending: back at the main menu", $"High: after the {which} ending the game did not return to the main menu");
            yield return Shot("menu_after_" + which);
        }

        #endregion

        #region Input chaos

        private IEnumerator PressKey(Key key)
        {
            if (keyboard == null) yield break;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;
        }

        private IEnumerator SpamKeys(int count)
        {
            Key[] keys = { Key.I, Key.C, Key.J, Key.M, Key.L, Key.Escape, Key.H, Key.R, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5,
                Key.Space, Key.Tab, Key.Q, Key.E, Key.W, Key.A, Key.S, Key.D, Key.F1, Key.F2, Key.F3, Key.Home, Key.V, Key.Enter };
            for (int i = 0; i < count; i++)
            {
                try { }
                finally { }
                yield return PressKey(keys[rng.Next(keys.Length)]);
                if (rng.NextDouble() < 0.3) yield return null;
            }
            yield return Pump(0.3f);
        }

        private static readonly string[] AvoidLabels = { "quit", "main menu", "new adventure", "delete", "load", "exit", "leave", "reset", "back to", "return to" };

        /// <summary>Presses random buttons on whatever windows are open (never the ones that leave the game).</summary>
        private IEnumerator ClickRandomButtons(int count, string where)
        {
            for (int i = 0; i < count; i++)
            {
                var buttons = new List<Button>();
                foreach (Button b in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                {
                    if (b == null || !b.isActiveAndEnabled || !b.interactable) continue;
                    string label = Label(b).ToLowerInvariant() + " " + b.name.ToLowerInvariant();
                    bool bad = false;
                    foreach (string a in AvoidLabels) if (label.Contains(a)) bad = true;
                    if (!bad) buttons.Add(b);
                }
                if (buttons.Count == 0) yield break;
                Button pick = buttons[rng.Next(buttons.Count)];
                string name = $"{pick.name} '{Label(pick)}'";
                try { pick.onClick.Invoke(); }
                catch (Exception e) { Exception inner = e.InnerException ?? e; Finding("High", $"{Scene()}: {where}: pressing {name} threw {inner.GetType().Name}: {FirstLine(inner.Message)} @ {FirstFrame(inner)}"); }
                yield return Pump(0.25f);
                if (InDialogue()) yield return DriveDialogue("button " + name, random: true, maxSteps: 8);
                yield return HandleModals("button " + name);
            }
        }

        private static string FirstFrame(Exception e)
        {
            string[] all = (e.StackTrace ?? "").Split(NewLine);
            foreach (string l in all) if (l.Contains("CastleOfTheD20") && !l.Contains("Tests.PlayMode")) return l.Trim();
            return all.Length > 0 ? all[0].Trim() : "";
        }

        private static readonly char[] NewLine = { (char)10 };

        private static string FirstLine(string s)
        {
            return (s ?? "").Split(NewLine)[0];
        }

        private static string Label(Button b)
        {
            TMPro.TMP_Text t = b.GetComponentInChildren<TMPro.TMP_Text>();
            if (t != null) return t.text ?? "";
            Text u = b.GetComponentInChildren<Text>();
            return u != null ? u.text ?? "" : "";
        }

        private static Button FindButton(string label)
        {
            foreach (Button b in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                if (b.isActiveAndEnabled && Label(b).IndexOf(label, StringComparison.OrdinalIgnoreCase) >= 0 && Label(b).IndexOf("Load", StringComparison.OrdinalIgnoreCase) < 0) return b;
            return null;
        }

        private static bool AnyActiveButton(Transform root)
        {
            foreach (Button b in root.GetComponentsInChildren<Button>()) if (b.isActiveAndEnabled) return true;
            return false;
        }

        #endregion

        #region Helpers

        private static PlayerUnit Hero() => Party.Leader;
        private static string Scene() => SceneManager.GetActiveScene().name;
        private static MainMenuController Menu() => MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);

        private static int PartyCount()
        {
            int n = 0;
            foreach (PlayerUnit p in Party.Members) if (p != null) n++;
            return n;
        }

        private static string PartyLevels()
        {
            var sb = new StringBuilder();
            foreach (PlayerUnit p in Party.Members) if (p != null) sb.Append($"{p.UnitName} L{p.Level}; ");
            return sb.ToString();
        }

        private static string PartyHp()
        {
            var sb = new StringBuilder();
            foreach (PlayerUnit p in Party.Members) if (p != null) sb.Append($"{p.UnitName} {p.CurrentHP}/{p.MaxHP}{(p.IsDowned ? " DOWN" : "")}{(p.IsDead ? " DEAD" : "")}; ");
            return sb.ToString();
        }

        private static string Safe(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s) sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            return sb.Length > 40 ? sb.ToString(0, 40) : sb.ToString();
        }

        private void Log(string line)
        {
            string t = $"[{(Time.realtimeSinceStartup - runStart) / 60f:00.0}m] {line}";
            report.AppendLine(t);
            Debug.Log("[Playtest] " + t);
        }

        private void Finding(string severity, string what)
        {
            string f = $"[{severity}] {what}  (step: {step})";
            if (findings.Contains(f)) return;
            findings.Add(f);
            Log("FINDING " + f);
        }

        private void Note(bool ok, string what, string ifNot)
        {
            if (ok) Log("OK " + what);
            else { string sev = ifNot.Split(':')[0]; Finding(sev, ifNot.Substring(ifNot.IndexOf(':') + 1).Trim()); }
        }

        private void Collect(string message, string stackTrace, LogType type)
        {
            if (message != null && message.StartsWith("[Playtest]")) return;
            string first = (message ?? "").Split('\n')[0];
            if (first.Length > 220) first = first.Substring(0, 220);
            if (type == LogType.Warning)
            {
                warningCounts[first] = warningCounts.TryGetValue(first, out int w) ? w + 1 : 1;
                return;
            }
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            string key = $"{type}: {first}";
            if (!errorCounts.ContainsKey(key))
            {
                string frame = "";
                if (!string.IsNullOrEmpty(stackTrace))
                {
                    foreach (string l in stackTrace.Split('\n')) if (l.Contains("CastleOfTheD20") && !l.Contains("Tests.PlayMode")) { frame = l.Trim(); break; }
                }
                errorWhere[key] = $"{Scene()} / {step} / {frame}";
            }
            errorCounts[key] = errorCounts.TryGetValue(key, out int n) ? n + 1 : 1;
        }

        private IEnumerator Shot(string name)
        {
            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam == null || string.IsNullOrEmpty(shotsDir)) yield break;
            const int w = 1280, h = 720;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = cam.targetTexture;
            var switched = new List<Canvas>();
            try
            {
                cam.targetTexture = rt;
                foreach (Canvas canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                {
                    if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = cam;
                    canvas.planeDistance = Mathf.Max(cam.nearClipPlane + 0.05f, 0.4f + (1000 - Mathf.Clamp(canvas.sortingOrder, 0, 999)) * 0.0005f);
                    switched.Add(canvas);
                }
            }
            catch (Exception) { }
            yield return null;
            try
            {
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                shotIndex++;
                File.WriteAllBytes(System.IO.Path.Combine(shotsDir, $"{shotIndex:000}_{Safe(Scene())}_{Safe(name)}.png"), tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
            }
            catch (Exception) { }
            if (cam != null) cam.targetTexture = previous;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(rt);
            foreach (Canvas canvas in switched) if (canvas != null) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        private static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 60f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            yield return null;
        }

        #endregion
    }
}
