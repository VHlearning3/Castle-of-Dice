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
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// "A Rose for Vargrave" (Vili 2026-10-27) played from Mirabel to the last dance with Sir Roland: Mirabel's quest, the
    /// Forest's west gate, Blackfen Marsh (the pumpkin field, Granny Bramble, Casimir), supper at Vargrave Manor, Elowen's
    /// Tower (fight, stairs, Elowen, the cult's note), the Skull Gate (cult fight, Lord Aldous), the Vargrave Undercroft
    /// (barracks, kitchen, Tilda's lantern, the cage, Mother Hollow) and back to the manor and Mirabel. Fights are won by
    /// felling the enemies once they are on the grid. With VARGRAVE_SHOTS_DIR set, saves in-game screenshots (HUD included).
    /// </summary>
    [Category("Slow")] // over a minute: left out of the fast PlayMode run (Tools/run-tests.ps1 without -Full)
    public class VargraveZonesPlayTests
    {
        private const string SaveKey = TestSaveIsolation.Key;
        private string saveBackup;
        private float? musicBackup;
        private float? sfxBackup;
        private string shots;
        private int shotIndex;

        [SetUp]
        public void BackupPrefs()
        {
            saveBackup = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
            musicBackup = PlayerPrefs.HasKey(PauseMenuUI.MusicVolumeKey) ? PlayerPrefs.GetFloat(PauseMenuUI.MusicVolumeKey) : (float?)null;
            sfxBackup = PlayerPrefs.HasKey(PauseMenuUI.SfxVolumeKey) ? PlayerPrefs.GetFloat(PauseMenuUI.SfxVolumeKey) : (float?)null;
            shots = Environment.GetEnvironmentVariable("VARGRAVE_SHOTS_DIR");
            if (!string.IsNullOrEmpty(shots)) Directory.CreateDirectory(shots);
        }

        [TearDown]
        public void RestorePrefs()
        {
            Time.timeScale = 1f;
            StoryPanelUI.CloseIfOpen();
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup);
            else PlayerPrefs.DeleteKey(SaveKey);
            if (musicBackup.HasValue) PlayerPrefs.SetFloat(PauseMenuUI.MusicVolumeKey, musicBackup.Value);
            else PlayerPrefs.DeleteKey(PauseMenuUI.MusicVolumeKey);
            if (sfxBackup.HasValue) PlayerPrefs.SetFloat(PauseMenuUI.SfxVolumeKey, sfxBackup.Value);
            else PlayerPrefs.DeleteKey(PauseMenuUI.SfxVolumeKey);
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator RoseForVargrave_PlaysThroughAllFiveZones()
        {
            yield return StartAdventure("Character_Warrior_SirRoland");
            QuestManager quests = QuestManager.Instance;
            Assert.IsNotNull(quests.GetQuest(VargraveQuest.QuestId), "The subplot's quest is registered.");

            // ---- Act 1: Mirabel in Oakhaven, Tilda asleep beside her
            VillageNPC mirabel = FindVillager("Mirabel");
            Assert.IsNotNull(mirabel, "Mirabel stands in the village.");
            GameObject tilda = GameObject.Find(VargraveRuntime.TildaName);
            Assert.IsNotNull(tilda, "Tilda sleeps beside Mirabel (built at runtime).");
            yield return Stand(mirabel.transform, 4f);
            yield return Shot("village_tilda_asleep");
            mirabel.Interact(Hero());
            yield return Frames(5);
            Assert.IsTrue(Pick("Mirabel, you look worried"), "Mirabel offers the subplot.");
            yield return Shot("act1_mirabel_tilda");
            Assert.IsTrue(Pick("Then I'll find this Lord Vargrave."));
            yield return Shot("act1_mirabel_accept");
            EndDialogue();
            Assert.AreEqual(QuestState.InProgress, quests.GetQuestState(VargraveQuest.QuestId), "The quest is accepted.");
            Assert.IsTrue(HasItem(VargraveDialogues.GarlicCharmId), "Mirabel gives the garlic charm.");

            // ---- The Forest's west gate
            yield return Load(VargraveZones.ForestScene, VargraveZones.SpawnForestFromMarsh);
            GameObject gate = GameObject.Find(VargraveRuntime.MarshGateName);
            Assert.IsNotNull(gate, "The Forest has a gate to Blackfen Marsh.");
            yield return Shot("forest_marsh_gate");

            // ---- Act 2: Blackfen Marsh
            yield return Load(VargraveZones.SwampScene, VargraveZones.SpawnMarshFromForest);
            Assert.AreEqual(GameLocation.Swamp, GameManager.Instance.CurrentLocation);
            yield return Shot("act2_marsh_arrival");
            DoorTeleporter ferry = Door("Door_Marsh_Ferry");
            Assert.IsTrue(ferry.IsStoryLocked, "No ferry before Casimir's invitation.");

            yield return Talk(VargraveNpc.Kind.GrannyBramble);
            yield return Shot("act2_granny_bramble");
            Assert.IsTrue(Pick("What cult?"));
            yield return Shot("act2_granny_cult");
            EndDialogue();

            yield return WinFight(VargraveQuest.MarshRoomKey, "act2_marsh_pumpkin_fight");
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.MarshFightWonFlag), "Winning the pumpkin field brings Casimir.");
            yield return Talk(VargraveNpc.Kind.CasimirMarsh);
            yield return Shot("act2_casimir_meets_you");
            Assert.IsTrue(Pick("Did you take Tilda?"));
            Assert.IsTrue(Pick("[Flirt]"));
            yield return Shot("act2_casimir_flirt");
            Assert.IsTrue(Pick("[Continue] Who are you"));
            yield return Shot("act2_casimir_invitation");
            EndDialogue();
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.MetCasimirFlag));
            Assert.IsFalse(ferry.IsStoryLocked, "The ferry takes the hero now.");

            // ---- Act 3: supper at Vargrave Manor
            yield return Through(ferry);
            Assert.AreEqual(VargraveZones.ManorScene, SceneManager.GetActiveScene().name);
            yield return Shot("act3_manor_arrival");
            yield return Talk(VargraveNpc.Kind.CasimirManor);
            yield return Shot("act3_supper");
            Assert.IsTrue(Pick("Who is the woman in the portrait?"));
            Assert.IsTrue(Pick("[Roland]"), "The knight's own line.");
            yield return Shot("act3_supper_roland");
            Assert.IsTrue(Pick("[Continue] What do you want"));
            EndDialogue();
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.SupperFlag));

            // ---- Act 4: Elowen's Tower
            yield return Load(VargraveZones.SwampScene, VargraveZones.SpawnMarshFromManor);
            DoorTeleporter towerPath = Door("Door_Marsh_Tower");
            Assert.IsFalse(towerPath.IsStoryLocked);
            yield return Through(towerPath);
            Assert.AreEqual(GameLocation.AlchemistTower, GameManager.Instance.CurrentLocation);
            yield return Shot("act4_tower_arrival");
            yield return WinFight(VargraveQuest.TowerRoomKey, "act4_tower_fight");
            yield return Talk(VargraveNpc.Kind.StairsUp, false);
            yield return Frames(20);
            Assert.Greater(Hero().transform.position.y, 4f, "The spiral stairs lead upstairs.");
            yield return Talk(VargraveNpc.Kind.Elowen);
            yield return Shot("act4_elowen");
            Assert.IsTrue(Pick("Can the draught be undone?"));
            Assert.IsTrue(Pick("[Continue] I'll take your formula"));
            yield return Shot("act4_elowen_brooch");
            EndDialogue();
            Assert.IsTrue(HasItem(VargraveDialogues.RoseBroochId), "Elowen gives her brooch.");
            yield return Talk(VargraveNpc.Kind.StairsDown, false);
            yield return Frames(20);
            yield return Talk(VargraveNpc.Kind.CultNote);
            yield return Shot("act4_cult_note");
            EndDialogue();
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.CasimirTakenFlag), "The cult has taken Casimir.");

            // ---- Act 5: the Skull Gate
            yield return Load(VargraveZones.SwampScene, VargraveZones.SpawnMarshFromTower);
            yield return Through(Door("Door_Marsh_SkullGate"));
            Assert.AreEqual(GameLocation.SkullCave, GameManager.Instance.CurrentLocation);
            yield return Shot("act5_skull_gate_arrival");
            Assert.IsTrue(Door("Door_Skull_Undercroft").IsStoryLocked, "The skull's throat is locked without the family key.");
            yield return WinFight(VargraveQuest.SkullMouthRoomKey, "act5_skull_cult_fight");
            yield return Talk(VargraveNpc.Kind.Aldous);
            yield return Shot("act5_lord_aldous");
            Assert.IsTrue(Pick("[Fight]"), "The hero may fight the mummy.");
            yield return WinFight(VargraveQuest.AldousRoomKey, "act5_mummy_fight", false);
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.FamilyKeyFlag), "The mummy leaves the family key.");
            Assert.IsTrue(HasItem(VargraveDialogues.FamilyKeyId));

            // ---- Act 6: the Vargrave Undercroft
            yield return Through(Door("Door_Skull_Undercroft"));
            Assert.AreEqual(GameLocation.Undercroft, GameManager.Instance.CurrentLocation);
            yield return Shot("act6_undercroft_arrival");
            yield return WinFight(VargraveQuest.BarracksRoomKey, "act6_barracks_fight");
            yield return WinFight(VargraveQuest.KitchenRoomKey, "act6_kitchen_pumpkin_brute");
            yield return Talk(VargraveNpc.Kind.LanternShelf);
            yield return Shot("act6_lantern_shelves");
            Assert.IsTrue(Pick("[Break them all]"));
            yield return Shot("act6_lanterns_broken");
            EndDialogue();
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.LanternBrokenFlag), "Tilda's lantern is broken.");
            yield return Talk(VargraveNpc.Kind.CasimirCage);
            yield return Shot("act6_casimir_in_cage");
            Assert.IsTrue(Pick("[Romance]"));
            yield return PickCheck("(Free him");
            yield return Shot("act6_cage_opened");
            EndDialogue();
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.CasimirFreedFlag), "Casimir is out of the cage.");
            yield return Talk(VargraveNpc.Kind.MotherHollow);
            yield return Shot("act6_mother_hollow");
            Assert.IsTrue(Pick("[Fight]"));
            yield return WinFight(VargraveQuest.HollowRoomKey, "act6_mother_hollow_fight", false);
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.HollowDefeatedFlag), "Mother Hollow is beaten.");

            // ---- Act 7: one dance at Vargrave
            DoorTeleporter stair = Door("Door_Undercroft_Manor");
            Assert.IsFalse(stair.IsStoryLocked, "The stair to the manor opens after the boss.");
            yield return Through(stair);
            Assert.AreEqual(VargraveZones.ManorScene, SceneManager.GetActiveScene().name);
            yield return Talk(VargraveNpc.Kind.CasimirManor);
            yield return Shot("act7_elowens_chair");
            Assert.IsTrue(Pick("She told me to tell you"));
            Assert.IsTrue(Pick("[Continue]"));
            yield return Shot("act7_would_you_dance");
            Assert.IsTrue(Pick("[Dance]"));
            yield return Shot("act7_dance");
            Assert.IsTrue(Pick("[Continue]"));
            yield return Shot("act7_the_choice");
            Assert.IsTrue(Pick("[Give him the Dawnlight Elixir]"), "Both formula halves allow the cure.");
            yield return Shot("act7_cured");
            EndDialogue();
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.FateCuredFlag));
            Assert.IsTrue(quests.IsReadyToTurnIn(VargraveQuest.QuestId), "Every act is done.");

            // ---- Back to Mirabel: Tilda is awake
            yield return Load(TavernEntrance.VillageSceneName, "");
            mirabel = FindVillager("Mirabel");
            yield return Stand(mirabel.transform, 4f);
            yield return Shot("epilogue_tilda_awake");
            mirabel.Interact(Hero());
            yield return Frames(5);
            Assert.IsTrue(Pick("[Quest] Tilda is safe"));
            yield return Shot("epilogue_mirabel");
            EndDialogue();
            Assert.AreEqual(QuestState.Completed, quests.GetQuestState(VargraveQuest.QuestId), "Mirabel takes the quest back.");
            if (QuestJournalUI.Instance != null)
            {
                QuestJournalUI.Instance.Open();
                yield return Frames(5);
                yield return Shot("epilogue_quest_journal");
            }
        }

        #region Helpers

        private static PlayerUnit Hero() => PlayerHUD.FindHero() ?? Party.Leader;

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        private static VillageNPC FindVillager(string name)
        {
            foreach (VillageNPC npc in UnityEngine.Object.FindObjectsByType<VillageNPC>(FindObjectsSortMode.None))
            {
                if (npc.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return npc;
            }
            return null;
        }

        private static bool HasItem(string id)
        {
            InventoryManager inv = InventoryManager.Instance;
            ItemSO item = inv != null ? inv.FindItemByID(id) : null;
            return item != null && inv.HasItem(item, 1);
        }

        private static DoorTeleporter Door(string name)
        {
            GameObject go = GameObject.Find(name);
            Assert.IsNotNull(go, name + " exists");
            return go.GetComponent<DoorTeleporter>();
        }

        private static VargraveNpc Npc(VargraveNpc.Kind kind)
        {
            foreach (VargraveNpc npc in UnityEngine.Object.FindObjectsByType<VargraveNpc>(FindObjectsSortMode.None))
            {
                if (npc.NpcKind == kind) return npc;
            }
            Assert.Fail("No " + kind + " in " + SceneManager.GetActiveScene().name);
            return null;
        }

        /// <summary>Puts the hero <paramref name="distance"/> m in front of someone, facing them, and lets the camera settle.</summary>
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
            yield return new WaitForSecondsRealtime(1.5f); // the camera glides after the hero
        }

        private static IEnumerator Talk(VargraveNpc.Kind kind, bool expectDialogue = true)
        {
            VargraveNpc npc = Npc(kind);
            Assert.IsTrue(npc.IsInteractable, kind + " is part of the story now");
            if (kind != VargraveNpc.Kind.StairsUp && kind != VargraveNpc.Kind.StairsDown) yield return Stand(npc.transform, kind == VargraveNpc.Kind.GrannyBramble ? 2.4f : 3.5f);
            npc.Interact(Hero());
            yield return Frames(5);
            if (expectDialogue) Assert.IsTrue(DialogueController.Instance.IsInDialogue, kind + " speaks");
        }

        /// <summary>Picks the visible choice whose text starts with (or contains) <paramref name="text"/>.</summary>
        private static bool Pick(string text)
        {
            DialogueController dc = DialogueController.Instance;
            if (dc == null || !dc.IsInDialogue) return false;
            foreach (DialogueOption o in dc.GetVisibleOptions(dc.CurrentNode))
            {
                if (o.OptionText.StartsWith(text, StringComparison.Ordinal) || o.OptionText.Contains(text))
                {
                    dc.SelectOption(o);
                    return true;
                }
            }
            Debug.Log("[VargraveZonesPlayTests] Choices: " + string.Join(" | ", dc.GetVisibleOptions(dc.CurrentNode).ConvertAll(x => x.OptionText)));
            return false;
        }

        /// <summary>Picks a skill-check choice and waits for the dice (no reroll) and the answer.</summary>
        private static IEnumerator PickCheck(string text)
        {
            DialogueNodeSO before = DialogueController.Instance.CurrentNode;
            Assert.IsTrue(Pick(text), "The check is offered: " + text);
            float until = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < until && DialogueController.Instance.IsInDialogue && DialogueController.Instance.CurrentNode == before)
            {
                if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                else if (DiceUIController.Instance != null && DiceUIController.Instance.IsDisplaying) DiceUIController.Instance.Dismiss();
                yield return null;
            }
            yield return Frames(10);
        }

        private static void EndDialogue()
        {
            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) DialogueController.Instance.EndDialogue();
            CloseModals();
        }

        private static void CloseModals()
        {
            StoryPanelUI.CloseIfOpen();
            LevelUpUIController levelUp = LevelUpUIController.Instance;
            for (int i = 0; i < 5 && levelUp != null && levelUp.IsModalOpen; i++) levelUp.CloseLevelUpModal();
        }

        private static IEnumerator Through(DoorTeleporter door)
        {
            Assert.IsFalse(door.IsStoryLocked, door.name + " is open");
            // doors ignore the first 0.6 s after a load and keep a 1 s cooldown between trips (real seconds, not frames)
            yield return new WaitForSecondsRealtime(1.2f);
            door.PerformTeleport(Hero().gameObject);
            yield return Frames(2);
            yield return WaitForLoad();
            CloseModals();
        }

        private static IEnumerator Load(string scene, string spawn)
        {
            SceneLoader.Instance.LoadScene(scene, spawn);
            yield return Frames(2);
            yield return WaitForLoad();
            CloseModals();
        }

        /// <summary>Starts a fight (walking into it, or from the conversation already picked), shoots it, fells the foes.</summary>
        private IEnumerator WinFight(string key, string shot, bool trigger = true)
        {
            DungeonRoomController room = null;
            foreach (DungeonRoomController r in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (r.roomKey == key) room = r;
            }
            Assert.IsNotNull(room, "Fight " + key);
            if (trigger)
            {
                yield return Stand(room.transform, 0.5f);
                room.TriggerEncounter();
            }
            float until = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < until && !InCombat()) yield return null;
            Assert.IsTrue(InCombat(), key + " starts");
            until = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < until
                && !(TurnManager.Instance.CurrentState == TurnState.PlayerTurn && TurnManager.Instance.CurrentActiveUnit is PlayerUnit))
            {
                if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot(shot);
            var foes = new List<EnemyUnit>();
            foreach (EnemyUnit e in room.GetComponentsInChildren<EnemyUnit>(true))
            {
                if (e.gameObject.activeInHierarchy && e.IsAlive) foes.Add(e);
            }
            Assert.Greater(foes.Count, 0, key + " has enemies on the grid");
            foreach (EnemyUnit e in foes) e.TakeDamage(999);
            // waves (2026-12-03): a fight that still owes one brings it in when the field is empty, so fell those too
            until = Time.realtimeSinceStartup + 90f;
            while (InCombat() && Time.realtimeSinceStartup < until)
            {
                if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                TurnManager tm = TurnManager.Instance;
                if (tm.CurrentState == TurnState.PlayerTurn && tm.CurrentActiveUnit is PlayerUnit)
                {
                    var late = new List<EnemyUnit>();
                    foreach (CombatUnit u in tm.ActiveUnits) if (u is EnemyUnit e && e.IsAlive) late.Add(e);
                    foreach (EnemyUnit e in late) e.TakeDamage(999);
                    yield return new WaitForSecondsRealtime(0.4f);
                }
                yield return null;
            }
            yield return Frames(40);
            CloseModals();
            Assert.IsTrue(room.IsCleared, key + " is won");
        }

        private static bool InCombat() => TurnManager.Instance != null && TurnManager.Instance.IsCombatActive;

        private IEnumerator Shot(string name)
        {
            if (string.IsNullOrEmpty(shots)) yield break;
            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam == null) yield break;
            // let the dialogue's typewriter finish its line
            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) yield return new WaitForSecondsRealtime(4f);

            const int w = 1920, h = 1080;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            RenderTexture previous = cam.targetTexture;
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
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            shotIndex++;
            File.WriteAllBytes(Path.Combine(shots, shotIndex.ToString("00") + "_" + name + ".png"), tex.EncodeToPNG());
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
