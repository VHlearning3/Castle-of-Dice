#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using CastleOfTheD20.Core;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Data;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Small finds of the whole-game playtest of 2026-12-01: hidden enemies named "Combatant", falls forgotten by
    /// Load Autosave, the stats screen crediting only the leader, the party's Rogue unable to pick a lock for the
    /// leader, and BoxColliders under a mirrored (negative) scale.
    /// </summary>
    [TestFixture]
    public class PlaytestPolishTests
    {
        private readonly List<Object> created = new List<Object>();
        private CharacterClassSO previousSessionClass;

        [SetUp]
        public void RememberSession()
        {
            previousSessionClass = PlayerDataSO.Session != null ? PlayerDataSO.Session.SelectedClass : null;
        }

        [TearDown]
        public void TearDown()
        {
            if (LockpickMinigameUI.Instance != null) Object.DestroyImmediate(LockpickMinigameUI.Instance.gameObject);
            for (int i = created.Count - 1; i >= 0; i--)
            {
                if (created[i] is GameObject go && go != null && go.GetComponent<PlayerUnit>() != null)
                {
                    Party.Unregister(go.GetComponent<PlayerUnit>());
                }
                if (created[i] != null) Object.DestroyImmediate(created[i]);
            }
            created.Clear();
            GameInput.SetExplorationInputEnabled(true);
            if (PlayerDataSO.Session != null) PlayerDataSO.Session.SelectedClass = previousSessionClass;
        }

        #region L8: hidden enemies

        [Test]
        public void HiddenEnemy_HasItsNameAndStatsWhenItJoinsTheFight_AndTheLateStartKeepsItsWounds()
        {
            GameObject go = Track(new GameObject("Test_Mimic"));
            go.AddComponent<StatusEffectController>();
            MimicUnit mimic = go.AddComponent<MimicUnit>();

            mimic.EnsureInitialized();
            Assert.AreEqual("Mimic", mimic.UnitName, "not the default \"Combatant\"");
            Assert.AreEqual(32, mimic.MaxHP);

            mimic.TakeDamage(10);
            Assert.AreEqual(22, mimic.CurrentHP);

            // Its own Start comes a frame later: it must not heal the mimic back to full
            mimic.EnsureInitialized();
            Assert.AreEqual(22, mimic.CurrentHP);
        }

        #endregion

        #region L9: ending stats

        [Test]
        public void LoadingASaveMidPlay_KeepsTheFallsOfTheFightJustLost()
        {
            AdventureStats.Restore(10, 1, 3);
            int before = AdventureStats.Deaths;
            try
            {
                AdventureStats.Restore(8, 1, 0); // the autosave, written before the three falls
                AdventureStats.KeepFallsThroughLoad(before);
                Assert.AreEqual(3, AdventureStats.Deaths);

                AdventureStats.Restore(8, 1, 5); // a save that already knows more falls keeps them
                AdventureStats.KeepFallsThroughLoad(before);
                Assert.AreEqual(5, AdventureStats.Deaths);
            }
            finally
            {
                AdventureStats.Reset();
            }
        }

        [Test]
        public void JoinNames_ReadsLikeASentence()
        {
            Assert.AreEqual("The hero", ThroneRoomEnding.JoinNames(new List<string>()));
            Assert.AreEqual("Elisa", ThroneRoomEnding.JoinNames(new List<string> { "Elisa" }));
            Assert.AreEqual("Elisa and Wren", ThroneRoomEnding.JoinNames(new List<string> { "Elisa", "Wren" }));
            Assert.AreEqual("Elisa, Fennick and Wren", ThroneRoomEnding.JoinNames(new List<string> { "Elisa", "Fennick", "Wren" }));
        }

        [Test]
        public void StatsScreen_CreditsTheWholeParty_LeaderFirst()
        {
            PlayerUnit fennick = CreateHero(CharacterClassType.Warrior, "Fennick");
            PlayerUnit elisa = CreateHero(CharacterClassType.Mage, "Elisa");
            PlayerUnit wren = CreateHero(CharacterClassType.Rogue, "Wren");
            Party.Register(fennick);
            Party.Register(elisa);
            Party.Register(wren);

            StringAssert.StartsWith("<b>Elisa, Fennick and Wren</b> broke the curse", ThroneRoomEnding.BuildStatsText(elisa));
            StringAssert.StartsWith("<b>Elisa, Fennick and Wren</b> cleansed the Tower", ThroneRoomEnding.BuildTowerCleansedStatsText(elisa));
            StringAssert.StartsWith("<b>The hero</b>", ThroneRoomEnding.BuildStatsText(null));
        }

        #endregion

        #region L11: the party's Rogue picks the lock

        [Test]
        public void PartyRogue_StepsForwardToPickTheLock_ForTheLeader()
        {
            LockpickInteraction lockpick = CreateLock();
            PlayerUnit knight = CreateHero(CharacterClassType.Warrior, "Roland");
            PlayerUnit rogue = CreateHero(CharacterClassType.Rogue, "Sylvaine");
            Party.Register(knight);
            Party.Register(rogue);

            Assert.AreSame(rogue, LockpickInteraction.FindLockpicker(knight));
            Assert.IsTrue(DoorTeleporter.CanPartyUseDoor(SecretForestPath.SceneName, knight), "she opens her trail for the party");
            Assert.IsFalse(DoorTeleporter.CanUseDoor(SecretForestPath.SceneName, knight), "the knight alone still cannot");

            lockpick.Interact(knight);

            Assert.IsTrue(LockpickMinigameUI.IsOpen, "the Rogue's minigame opens");
            Assert.IsTrue(lockpick.IsLocked, "the lock opens only when the minigame is won");
        }

        [Test]
        public void WithoutARogue_TheLockStillRefusesTheKnight()
        {
            LockpickInteraction lockpick = CreateLock();
            PlayerUnit knight = CreateHero(CharacterClassType.Warrior, "Roland");
            PlayerUnit mage = CreateHero(CharacterClassType.Mage, "Elisa");
            Party.Register(knight);
            Party.Register(mage);

            Assert.IsNull(LockpickInteraction.FindLockpicker(knight));
            Assert.IsFalse(DoorTeleporter.CanPartyUseDoor(SecretForestPath.SceneName, knight));

            lockpick.Interact(knight);

            Assert.IsFalse(LockpickMinigameUI.IsOpen);
            Assert.AreEqual(LockpickInteraction.CannotLockpickMessage, LockpickMinigameUI.Instance.VisibleToastMessage);
        }

        #endregion

        #region L13: no BoxCollider under a negative scale

        [Test]
        public void BuildScenes_HaveNoBoxColliderUnderANegativeScale()
        {
            List<string> bad = new List<string>();
            try
            {
                foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
                {
                    if (!buildScene.enabled) continue;
                    Scene scene = EditorSceneManager.OpenScene(buildScene.path, OpenSceneMode.Single);
                    foreach (GameObject root in scene.GetRootGameObjects())
                    {
                        foreach (BoxCollider box in root.GetComponentsInChildren<BoxCollider>(true))
                        {
                            Vector3 s = box.transform.lossyScale;
                            Vector3 size = box.size;
                            if (s.x < 0f || s.y < 0f || s.z < 0f || size.x < 0f || size.y < 0f || size.z < 0f)
                            {
                                bad.Add($"{scene.name}: {Path(box.transform)} scale {s} size {size}");
                            }
                        }
                    }
                }
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        private static string Path(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        #endregion

        #region Helpers

        private T Track<T>(T obj) where T : Object
        {
            created.Add(obj);
            return obj;
        }

        private PlayerUnit CreateHero(CharacterClassType classType, string name)
        {
            GameObject go = Track(new GameObject("Test_Hero_" + name));
            go.AddComponent<StatusEffectController>();
            PlayerUnit hero = go.AddComponent<PlayerUnit>();

            CharacterClassSO cls = Track(ScriptableObject.CreateInstance<CharacterClassSO>());
            var abilities = new List<AbilitySO> { Track(ScriptableObject.CreateInstance<AbilitySO>()) };
            cls.Initialize(classType, name, "Test", 30, 13, 4, 3, abilities);
            hero.SetCharacterClass(cls);
            return hero;
        }

        private LockpickInteraction CreateLock()
        {
            GameObject gate = Track(new GameObject("Test_Lock_Chest"));
            LockpickInteraction lockpick = gate.AddComponent<LockpickInteraction>();
            SerializedObject so = new SerializedObject(lockpick);
            so.FindProperty("lockpickDC").intValue = 13;
            so.FindProperty("rewardGold").intValue = 0;
            so.FindProperty("hiddenPathObject").objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();
            return lockpick;
        }

        #endregion
    }
}
#endif
