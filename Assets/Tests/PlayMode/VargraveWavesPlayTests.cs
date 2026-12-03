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
using CastleOfTheD20.Economy;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// The Vargrave fights' new parts in the real zones (2026-12-03): the marsh's optional wisp fight in its fog, the
    /// pumpkin field's wave and Casimir's bats ending it, the hunter's-path duel he flies away from, and the tower's
    /// Bomb Gourd that waits upstairs and blows up when it falls.
    /// </summary>
    [Category("Slow")]
    public class VargraveWavesPlayTests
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
            Time.timeScale = 1f;
            StoryPanelUI.CloseIfOpen();
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup);
            else PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Marsh_WispFog_FieldWave_CasimirsBats_AndTheHuntersDuel()
        {
            yield return StartAdventure("Character_Warrior_SirRoland");
            yield return Load(VargraveZones.SwampScene, VargraveZones.SpawnMarshFromForest);
            Assert.AreEqual(VargraveZones.SwampScene, SceneManager.GetActiveScene().name);

            // ---- the optional second fight: two wisps and a gourdling, in plain sight on the west bank
            DungeonRoomController wisps = VargraveEncounters.FindRoom(VargraveQuest.WispRoomKey);
            Assert.IsNotNull(wisps, "The wisp fight is built when the marsh loads.");
            Assert.AreEqual(3, wisps.roomEnemies.Count);
            int wispCount = 0;
            foreach (GameObject go in wisps.roomEnemies)
            {
                Assert.IsTrue(go.activeInHierarchy, go.name + " waits in plain sight.");
                if (go.GetComponent<BogWispUnit>() != null) wispCount++;
            }
            Assert.AreEqual(2, wispCount);
            yield return Stand(wisps.transform, 1f);
            wisps.TriggerEncounter();
            yield return WaitForPlayerTurn();
            Assert.AreEqual(VargraveEncounters.FogSightTiles, GridManager.SightLimit, "The wisps fight in fog: sight 4 tiles.");
            foreach (GameObject go in wisps.roomEnemies)
            {
                EnemyUnit e = go.GetComponent<EnemyUnit>();
                Assert.IsNotNull(e.CurrentTile, e.name + " stands on the grid.");
            }
            yield return FellEveryone();
            Assert.IsTrue(wisps.IsCleared);
            Assert.AreEqual(0, GridManager.SightLimit, "The fog lifts when the fight ends.");

            // ---- the pumpkin field: wave on round 2, Casimir's bats on round 4 (or sooner, with the hero below half)
            DungeonRoomController field = VargraveEncounters.FindRoom(VargraveQuest.MarshRoomKey);
            EncounterWaves waves = field.GetComponent<EncounterWaves>();
            Assert.IsNotNull(waves, "The pumpkin field has its waves.");
            Assert.AreEqual(EncounterWaves.Plan.MarshField, waves.WavePlan);
            Hero().Heal(999);
            yield return Stand(field.transform, 0.5f);
            field.TriggerEncounter();
            yield return WaitForPlayerTurn();
            Assert.GreaterOrEqual(LivingEnemies(), 3, "2 Reapers and a Gourdling start it (5 if the hero was caught off guard and round 2 has begun).");

            int most = 3;
            float until = Time.realtimeSinceStartup + 240f;
            while (InCombat() && Time.realtimeSinceStartup < until)
            {
                if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                TurnManager tm = TurnManager.Instance;
                most = Mathf.Max(most, LivingEnemies());
                if (tm.CurrentState == TurnState.PlayerTurn && tm.CurrentActiveUnit is PlayerUnit hero)
                {
                    // the hero only stands and takes it: the story ends this fight, not the sword
                    if (tm.TurnCounter <= EncounterWaves.MarshWaveRound) hero.Heal(999);
                    tm.EndPlayerTurn();
                    yield return new WaitForSecondsRealtime(0.3f);
                }
                yield return null;
            }
            yield return Frames(40);
            CloseModals();
            Assert.IsTrue(waves.WaveArrived, "Round 2 brought the wave.");
            Assert.AreEqual(5, most, "Five against one.");
            Assert.IsTrue(waves.Interrupted, "Casimir's bats ended the fight.");
            Assert.IsTrue(field.IsCleared, "It counts as won.");
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.MarshFightWonFlag));
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.MarshInterruptedFlag));
            VargraveNpc casimir = VargraveNpc.Find(VargraveNpc.Kind.CasimirMarsh);
            Assert.IsNotNull(casimir);
            Assert.IsTrue(casimir.IsInteractable, "Casimir steps out of the fog.");

            // ---- the hunter's path: [Attack] starts a duel, and at half health he flies off
            Hero().Heal(999);
            yield return Stand(casimir.transform, 3.5f);
            casimir.Interact(Hero());
            yield return Frames(5);
            Assert.IsTrue(Pick("[Attack]"), "The marsh conversation offers the attack.");
            yield return Frames(3);
            Assert.IsTrue(Pick("[Fight]"));
            yield return WaitForPlayerTurn();
            Assert.IsFalse(StoryFlags.Has(VargraveQuest.HuntedFlag), "The hunter's path begins only when the duel is decided.");
            DungeonRoomController duel = VargraveEncounters.FindRoom(VargraveQuest.MarshDuelRoomKey);
            Assert.AreEqual(duel, DungeonRoomController.ActiveRoom);
            CasimirBoss boss = null;
            foreach (CombatUnit u in TurnManager.Instance.ActiveUnits) if (u is CasimirBoss c) boss = c;
            Assert.IsNotNull(boss, "Lord Casimir is the enemy of this fight.");
            Assert.AreEqual(60, boss.MaxHP);
            Assert.IsNotNull(boss.CurrentTile);
            Assert.IsFalse(casimir.IsInteractable, "The talking figure steps aside while the boss fights.");

            boss.TakeDamage(31);
            Assert.IsTrue(boss.HasFled, "At half health he breaks into bats and flies off.");
            until = Time.realtimeSinceStartup + 20f;
            while (InCombat() && Time.realtimeSinceStartup < until) yield return null;
            yield return Frames(40);
            CloseModals();
            Assert.IsTrue(duel.IsCleared);
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.HuntedFlag), "Now the hero walks the hunter's path.");
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.MetCasimirFlag), "The invitation stands: the ferry opens.");
            Assert.IsFalse(StoryFlags.Has(VargraveQuest.CasimirSlainFlag));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Tower_TheBombGourdComesDownTheStairs_AndBlowsUp()
        {
            yield return StartAdventure("Character_Warrior_SirRoland");
            yield return Load(VargraveZones.TowerScene, VargraveZones.SpawnTowerFromMarsh);
            DungeonRoomController room = VargraveEncounters.FindRoom(VargraveQuest.TowerRoomKey);
            Assert.IsNotNull(room);
            EncounterWaves waves = room.GetComponent<EncounterWaves>();
            Assert.IsNotNull(waves);
            BombGourdUnit bomb = room.GetComponentInChildren<BombGourdUnit>(true);
            Assert.IsNotNull(bomb, "The tower's Bomb Gourd is a BombGourdUnit.");
            yield return Frames(5);
            Assert.IsFalse(bomb.gameObject.activeInHierarchy, "It is not in the room before the fight.");

            yield return Stand(room.transform, 0.5f);
            room.TriggerEncounter();
            yield return WaitForPlayerTurn();
            TurnManager tm = TurnManager.Instance;
            Assert.AreEqual(2, LivingEnemies(), "Reaper + Acolyte start it.");
            Assert.IsTrue(waves.HasPendingWave());

            var first = new List<EnemyUnit>();
            foreach (CombatUnit u in tm.ActiveUnits) if (u is EnemyUnit e && e.IsAlive) first.Add(e);
            foreach (EnemyUnit e in first) e.TakeDamage(999);
            yield return Frames(5);
            Assert.IsTrue(InCombat(), "The fight is not won before the wave has come.");
            Assert.IsTrue(bomb.gameObject.activeInHierarchy && bomb.IsAlive, "The Bomb Gourd bounces down the stairs.");
            Assert.IsNotNull(bomb.CurrentTile);

            bomb.TakeDamage(999);
            Assert.IsTrue(bomb.HasExploded, "It goes off when it falls.");
            float until = Time.realtimeSinceStartup + 20f;
            while (InCombat() && Time.realtimeSinceStartup < until)
            {
                if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                yield return null;
            }
            yield return Frames(40);
            CloseModals();
            Assert.IsTrue(room.IsCleared);
        }

        #region Helpers

        private static PlayerUnit Hero() => PlayerHUD.FindHero() ?? Party.Leader;

        private static bool InCombat() => TurnManager.Instance != null && TurnManager.Instance.IsCombatActive;

        private static int LivingEnemies()
        {
            int n = 0;
            foreach (CombatUnit u in TurnManager.Instance.ActiveUnits) if (u is EnemyUnit e && e.IsAlive) n++;
            return n;
        }

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        private static IEnumerator WaitForPlayerTurn()
        {
            float until = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < until && !InCombat()) yield return null;
            Assert.IsTrue(InCombat(), "The fight starts.");
            until = Time.realtimeSinceStartup + 90f;
            while (Time.realtimeSinceStartup < until && InCombat()
                && !(TurnManager.Instance.CurrentState == TurnState.PlayerTurn && TurnManager.Instance.CurrentActiveUnit is PlayerUnit))
            {
                if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.4f);
        }

        /// <summary>Fells every enemy on the field on the hero's turns until the fight is over.</summary>
        private static IEnumerator FellEveryone()
        {
            float until = Time.realtimeSinceStartup + 90f;
            while (InCombat() && Time.realtimeSinceStartup < until)
            {
                if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                TurnManager tm = TurnManager.Instance;
                if (tm.CurrentState == TurnState.PlayerTurn && tm.CurrentActiveUnit is PlayerUnit)
                {
                    var foes = new List<EnemyUnit>();
                    foreach (CombatUnit u in tm.ActiveUnits) if (u is EnemyUnit e && e.IsAlive) foes.Add(e);
                    foreach (EnemyUnit e in foes) e.TakeDamage(999);
                    yield return new WaitForSecondsRealtime(0.4f);
                }
                yield return null;
            }
            yield return Frames(40);
            CloseModals();
        }

        private static IEnumerator Stand(Transform target, float distance)
        {
            PlayerUnit hero = Hero();
            Vector3 dir = target.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
            Vector3 pos = target.position + dir.normalized * distance;
            if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore)) pos.y = hit.point.y;
            CharacterController cc = hero.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            hero.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-dir.normalized));
            Physics.SyncTransforms();
            if (cc != null) cc.enabled = true;
            yield return Frames(30);
            yield return new WaitForSecondsRealtime(1f);
        }

        private static bool Pick(string text)
        {
            DialogueController dc = DialogueController.Instance;
            if (dc == null || !dc.IsInDialogue) return false;
            foreach (DialogueOption o in dc.GetVisibleOptions(dc.CurrentNode))
            {
                if (o.OptionText.StartsWith(text, System.StringComparison.Ordinal) || o.OptionText.Contains(text))
                {
                    dc.SelectOption(o);
                    return true;
                }
            }
            return false;
        }

        private static void CloseModals()
        {
            StoryPanelUI.CloseIfOpen();
            LevelUpUIController levelUp = LevelUpUIController.Instance;
            for (int i = 0; i < 5 && levelUp != null && levelUp.IsModalOpen; i++) levelUp.CloseLevelUpModal();
        }

        private static IEnumerator Load(string scene, string spawn)
        {
            SceneLoader.Instance.LoadScene(scene, spawn);
            yield return Frames(2);
            yield return WaitForLoad();
            CloseModals();
        }

        private static IEnumerator StartAdventure(string classAsset)
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 10; i++) yield return null;
            MainMenuController menu = MainMenuController.Instance ?? Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
#if UNITY_EDITOR
            CharacterClassSO cls = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>($"Assets/Data/{classAsset}.asset");
#else
            CharacterClassSO cls = null;
#endif
            Assert.IsTrue(menu != null && cls != null, "Main menu and the class load.");
            menu.SelectCharacterClass(cls);
            for (int i = 0; i < 5; i++) yield return null;
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return null;
        }

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 40f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < 30; i++) yield return null;
        }

        #endregion
    }
}
