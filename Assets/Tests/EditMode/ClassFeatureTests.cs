using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CastleOfTheD20.Bosses;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// The class features of the level redesign (Vili, 2026-10-12): Action Surge, Improved Critical and Extra
    /// Attack for Sir Roland; Arcane Recovery, Potent Frost and Empowered Spells for Elisa; Cunning Action,
    /// Assassinate and Uncanny Dodge for Sylvaine; Shadow Step every other turn and the 100 HP Gargoyle King.
    /// </summary>
    [TestFixture]
    public class ClassFeatureTests
    {
        private readonly List<Object> spawned = new List<Object>();
        private GridManager grid;
        private PlayerDataSO sessionData;

        [SetUp]
        public void SetUp()
        {
            sessionData = ScriptableObject.CreateInstance<PlayerDataSO>();
            PlayerDataSO.Session = sessionData;

            grid = Track(new GameObject("CF_Grid")).AddComponent<GridManager>();
            GridManager.Instance = grid;
            grid.GenerateGridAt(Vector3.zero, 12, 12, 1.6f);

            StoryFlags.Clear();
            RerollableRoll.Reset();
            RerollableRoll.CanPauseOverride = () => false;
            DifficultySettings.Reset();
            DiceSystem.ResetRandom();
        }

        [TearDown]
        public void TearDown()
        {
            RerollableRoll.Reset();
            RerollableRoll.CanPauseOverride = null;
            DifficultySettings.Reset();
            DiceSystem.ResetRandom();
            StoryFlags.Clear();
            SetStaticProperty(typeof(TurnManager), "Instance", null);
            GridManager.Instance = null;
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null) Object.DestroyImmediate(spawned[i] is Component c ? c.gameObject : spawned[i]);
            }
            spawned.Clear();
            PlayerDataSO.Session = null;
            if (sessionData != null) Object.DestroyImmediate(sessionData);
        }

        [Test]
        public void Features_UnlockAtTheirLevels()
        {
            PlayerUnit warrior = CreateHero("Character_Warrior_SirRoland");
            Assert.IsFalse(ClassFeatures.HasActionSurge(warrior));
            warrior.Level = 2;
            Assert.IsTrue(ClassFeatures.HasActionSurge(warrior));
            Assert.IsFalse(ClassFeatures.HasImprovedCritical(warrior));
            warrior.Level = 3;
            Assert.AreEqual(19, ClassFeatures.CriticalThreshold(warrior));
            Assert.IsFalse(ClassFeatures.HasExtraAttack(warrior));
            warrior.Level = 5;
            Assert.IsTrue(ClassFeatures.HasExtraAttack(warrior));
            Assert.IsFalse(ClassFeatures.HasCunningAction(warrior), "features stay with their class");

            PlayerUnit rogue = CreateHero("Character_Rogue_Corvo");
            Assert.IsFalse(rogue.HasCunningAction, "Cunning Action comes at level 2");
            rogue.Level = 2;
            Assert.IsTrue(rogue.HasCunningAction);
            rogue.Level = 3;
            Assert.IsTrue(ClassFeatures.HasAssassinate(rogue));
            Assert.IsFalse(ClassFeatures.HasUncannyDodge(rogue));

            foreach (CharacterClassType type in new[] { CharacterClassType.Warrior, CharacterClassType.Mage, CharacterClassType.Rogue })
            {
                foreach (int level in new[] { 2, 3, 5 })
                {
                    Assert.IsNotEmpty(ClassFeatures.FeatureAt(type, level), $"{type} level {level}");
                }
                Assert.IsEmpty(ClassFeatures.FeatureAt(type, 4), "level 4 brings the fifth ability instead");
            }
        }

        [Test]
        public void ImprovedCritical_MakesANatural19ACrit_FromLevel3()
        {
            PlayerUnit warrior = CreateHero("Character_Warrior_SirRoland");
            warrior.Level = 2;
            DiceResult nineteen = DiceSystem.EvaluateRoll(19, 0, 30, AdvantageType.None, false);
            Assert.IsFalse(ClassFeatures.AdjustHit(warrior, null, nineteen).isCriticalSuccess);

            warrior.Level = 3;
            DiceResult adjusted = ClassFeatures.AdjustHit(warrior, null, nineteen);
            Assert.IsTrue(adjusted.isCriticalSuccess);
            Assert.IsTrue(adjusted.isSuccess, "a critical always hits");

            DiceResult eighteen = DiceSystem.EvaluateRoll(18, 0, 30, AdvantageType.None, false);
            Assert.IsFalse(ClassFeatures.AdjustHit(warrior, null, eighteen).isCriticalSuccess);
        }

        [Test]
        public void ActionSurge_GivesOneMoreActionPerFight()
        {
            PlayerUnit warrior = CreateHero("Character_Warrior_SirRoland");
            warrior.HasActedThisTurn = true;
            Assert.IsFalse(warrior.CanActionSurge, "not at level 1");

            warrior.Level = 2;
            Assert.IsTrue(warrior.CanActionSurge);
            Assert.IsTrue(warrior.ActionSurge());
            Assert.IsFalse(warrior.HasActedThisTurn, "the action is back");

            warrior.HasActedThisTurn = true;
            Assert.IsFalse(warrior.ActionSurge(), "once per fight");

            warrior.ResetForNewFight();
            warrior.HasActedThisTurn = true;
            Assert.IsTrue(warrior.CanActionSurge, "a new fight brings it back");
        }

        [Test]
        public void ExtraAttack_SwordSlashStrikesTwice_AtLevel5()
        {
            int fourHits = SwingTenTimes(4);
            int fiveHits = SwingTenTimes(5);
            Assert.LessOrEqual(fourHits, 10, "one hit per Sword Slash at level 4");
            Assert.Greater(fiveHits, 10, "level 5 adds a second hit");
        }

        private int SwingTenTimes(int level)
        {
            PlayerUnit warrior = CreateHero("Character_Warrior_SirRoland");
            warrior.Level = level;
            CreateUnit<AbilityExecutor>("CF_Executor");
            EnemyUnit dummy = CreateUnit<EnemyUnit>("Dummy");
            dummy.ConfigureStats("Training Dummy", 999, 1, 1, 0);
            dummy.MoveToTile(grid.GetTileAt(new Vector2Int(5, 6)));

            int hits = 0;
            dummy.OnHealthChanged += (hp, max) => hits++;
            int slot = FindSlot(warrior, "warrior_sword_slash");
            for (int i = 0; i < 10; i++)
            {
                warrior.ResetTurnFlags();
                Assert.IsTrue(warrior.UseAbility(slot, dummy.GridPosition, AbilityExecutor.Instance));
            }
            Object.DestroyImmediate(AbilityExecutor.Instance.gameObject);
            Object.DestroyImmediate(dummy.gameObject);
            Object.DestroyImmediate(warrior.gameObject);
            return hits;
        }

        [Test]
        public void ArcaneRecovery_ReadiesTheLongestCooldown_OncePerFight()
        {
            PlayerUnit mage = CreateHero("Character_Mage_Elira");
            mage.Level = 2;
            int shield = FindSlot(mage, "mage_mana_shield");
            int blink = FindSlot(mage, "mage_blink");
            StartCooldown(mage, mage.ActiveAbilities[shield]);
            StartCooldown(mage, mage.ActiveAbilities[blink]);
            Assert.Greater(mage.GetCooldownRemaining(shield), mage.GetCooldownRemaining(blink));

            Assert.IsTrue(mage.CanArcaneRecovery);
            Assert.IsNotNull(mage.ArcaneRecovery());
            Assert.AreEqual(0, mage.GetCooldownRemaining(shield), "Mana Shield had the longest wait");
            Assert.Greater(mage.GetCooldownRemaining(blink), 0);
            Assert.IsTrue(mage.HasUsedBonusActionThisTurn, "it is a bonus action");

            mage.ResetTurnFlags();
            Assert.IsFalse(mage.CanArcaneRecovery, "once per fight");
            Assert.IsNull(mage.ArcaneRecovery());
        }

        [Test]
        public void EmpoweredSpells_AddADieToFrostbiteAndFireball_AtLevel5()
        {
            PlayerUnit mage = CreateHero("Character_Mage_Elira");
            AbilitySO frost = mage.ActiveAbilities[FindSlot(mage, "mage_frostbite")];
            AbilitySO fireball = mage.ActiveAbilities[FindSlot(mage, "mage_fireball")];
            AbilitySO shield = mage.ActiveAbilities[FindSlot(mage, "mage_mana_shield")];

            mage.Level = 4;
            Assert.AreEqual(0, ClassFeatures.RollEmpoweredSpellDice(mage, frost));
            mage.Level = 5;
            for (int i = 0; i < 20; i++)
            {
                int extra = ClassFeatures.RollEmpoweredSpellDice(mage, frost);
                Assert.That(extra, Is.InRange(1, 6), "one more d6: Frostbite 2d6");
                Assert.That(ClassFeatures.RollEmpoweredSpellDice(mage, fireball), Is.InRange(1, 6), "Fireball 3d6");
            }
            Assert.AreEqual(0, ClassFeatures.RollEmpoweredSpellDice(mage, shield));
            Assert.IsTrue(ClassFeatures.HasPotentFrost(mage));
        }

        [Test]
        public void Assassinate_AdvantageBeforeTheEnemyActs_AndSurprisedFoesTakeCrits()
        {
            PlayerUnit rogue = CreateHero("Character_Rogue_Corvo");
            rogue.Level = 3;
            EnemyUnit skeleton = CreateUnit<EnemyUnit>("Skeleton");
            skeleton.ConfigureStats("Armored Skeleton Guard", 40, 12, 4, 2);
            skeleton.MoveToTile(grid.GetTileAt(new Vector2Int(9, 9)));

            TurnManager tm = CreateUnit<TurnManager>("CF_TurnManager");
            SetStaticProperty(typeof(TurnManager), "Instance", tm);
            CreateUnit<AbilityExecutor>("CF_Executor");
            tm.SetSurprisedForNextFight(new List<CombatUnit> { skeleton });
            tm.StartCombat(new List<CombatUnit> { rogue, skeleton });

            if (tm.IsSurprised(skeleton))
            {
                // The rogue won initiative: the skeleton has not acted and is surprised
                Assert.IsFalse(tm.HasTakenTurn(skeleton));
                Assert.AreEqual(AdvantageType.Advantage, CombatRules.AttackAdvantage(rogue, skeleton));
                DiceResult hit = DiceSystem.EvaluateRoll(15, 5, 12, AdvantageType.None, false);
                Assert.IsTrue(ClassFeatures.AdjustHit(rogue, skeleton, hit).isCriticalSuccess, "a hit on a surprised foe is a crit");
                tm.EndPlayerTurn();
            }

            // The skeleton's (lost) turn has come round: no more Advantage from Assassinate
            Assert.IsTrue(tm.HasTakenTurn(skeleton));
            Assert.AreEqual(AdvantageType.None, CombatRules.AttackAdvantage(rogue, skeleton));
            DiceResult later = DiceSystem.EvaluateRoll(15, 5, 12, AdvantageType.None, false);
            Assert.IsFalse(ClassFeatures.AdjustHit(rogue, skeleton, later).isCriticalSuccess);
        }

        [Test]
        public void UncannyDodge_HalvesOneHitPerRound_AtLevel5()
        {
            PlayerUnit rogue = CreateHero("Character_Rogue_Corvo");
            rogue.Level = 5;
            EnemyUnit skeleton = CreateUnit<EnemyUnit>("Skeleton");
            skeleton.ConfigureStats("Armored Skeleton Guard", 40, 12, 4, 2);

            TurnManager tm = CreateUnit<TurnManager>("CF_TurnManager");
            SetStaticProperty(typeof(TurnManager), "Instance", tm);
            SetField(tm, "isCombatActive", true);
            SetField(tm, "currentActiveUnit", skeleton);

            int hp = rogue.CurrentHP;
            rogue.TakeDamage(10);
            Assert.AreEqual(hp - 5, rogue.CurrentHP, "the first hit is halved");
            Assert.IsTrue(rogue.HasUsedReactionThisRound);
            rogue.TakeDamage(10);
            Assert.AreEqual(hp - 15, rogue.CurrentHP, "the second hit that round lands in full");

            rogue.ResetTurnFlags();
            rogue.Level = 4;
            int before = rogue.CurrentHP;
            rogue.TakeDamage(6);
            Assert.AreEqual(before - 6, rogue.CurrentHP, "not before level 5");
            SetField(tm, "isCombatActive", false);
        }

        [Test]
        public void ShadowStep_HasATwoTurnCooldown_AndTheKingHas100HP()
        {
            PlayerUnit rogue = CreateHero("Character_Rogue_Corvo");
            int step = FindSlot(rogue, "rogue_shadow_step");
            Assert.AreEqual(2, AbilityCooldowns.GetCooldownTurns(rogue.ActiveAbilities[step]));
            StartCooldown(rogue, rogue.ActiveAbilities[step]);
            Assert.IsFalse(rogue.CanUseAbility(step), "not on the next turn...");
            rogue.TickCooldowns();
            Assert.IsFalse(rogue.CanUseAbility(step));
            rogue.TickCooldowns();
            Assert.IsTrue(rogue.CanUseAbility(step), "...but the turn after");

            GargoyleKingBoss king = CreateUnit<GargoyleKingBoss>("King");
            king.InitializeUnit();
            Assert.AreEqual(100, king.MaxHP);
            Assert.AreEqual(ExperienceTable.KingXP, king.ExperienceValue);
        }

        #region Helpers

        private PlayerUnit CreateHero(string classAsset)
        {
            CharacterClassSO cls = AssetDatabase.LoadAssetAtPath<CharacterClassSO>($"Assets/Data/{classAsset}.asset");
            Assert.IsNotNull(cls, classAsset);
            sessionData.SelectedClass = cls;
            PlayerUnit hero = CreateUnit<PlayerUnit>("Hero_" + classAsset);
            hero.InitializeUnit();
            hero.MoveToTile(grid.GetTileAt(new Vector2Int(5, 5)));
            return hero;
        }

        private static void StartCooldown(PlayerUnit hero, AbilitySO ability)
        {
            MethodInfo m = typeof(PlayerUnit).GetMethod("StartCooldown", BindingFlags.Instance | BindingFlags.NonPublic);
            m.Invoke(hero, new object[] { ability });
        }

        private static int FindSlot(PlayerUnit hero, string id)
        {
            for (int i = 0; i < hero.ActiveAbilities.Count; i++)
            {
                if (hero.ActiveAbilities[i].BaseAbilityID == id) return i;
            }
            Assert.Fail($"{id} not found.");
            return -1;
        }

        private T Track<T>(T obj) where T : Object
        {
            spawned.Add(obj);
            return obj;
        }

        private T CreateUnit<T>(string name) where T : Component
        {
            GameObject go = Track(new GameObject(name));
            T component = go.AddComponent<T>();
            StatusEffectController effects = go.GetComponent<StatusEffectController>();
            if (effects != null) Invoke(effects, "Awake");
            Invoke(component, "Awake");
            return component;
        }

        private static void Invoke(object target, string method)
        {
            for (System.Type t = target.GetType(); t != null; t = t.BaseType)
            {
                MethodInfo m = t.GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (m != null)
                {
                    m.Invoke(target, null);
                    return;
                }
            }
        }

        private static void SetField(object target, string field, object value)
        {
            FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(f, field);
            f.SetValue(target, value);
        }

        private static void SetStaticProperty(System.Type type, string property, object value)
        {
            PropertyInfo p = type.GetProperty(property, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            p?.SetValue(null, value);
        }

        #endregion
    }
}
