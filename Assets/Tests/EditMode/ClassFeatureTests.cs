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

        [Test]
        public void NewHeroes_HaveAFeatureAtLevels2_3And5()
        {
            foreach (CharacterClassType type in new[] { CharacterClassType.Cleric, CharacterClassType.Ranger, CharacterClassType.Barbarian,
                CharacterClassType.Bard, CharacterClassType.Druid, CharacterClassType.Warlock, CharacterClassType.Pirate })
            {
                foreach (int level in new[] { 2, 3, 5 })
                {
                    StringAssert.Contains(":", ClassFeatures.FeatureAt(type, level), $"{type} level {level} has a named feature");
                }
                Assert.IsEmpty(ClassFeatures.FeatureAt(type, 4), $"{type}: level 4 brings the fifth ability instead");
                Assert.IsEmpty(ClassFeatures.FeatureAt(type, 1));
            }
        }

        [Test]
        public void NewHeroes_FeaturesUnlockAtTheirLevels_AndStayWithTheirClass()
        {
            PlayerUnit maren = CreateHero("Character_Cleric_Maren");
            PlayerUnit kestrel = CreateHero("Character_Ranger_Kestrel");
            PlayerUnit grisa = CreateHero("Character_Barbarian_Grisa");
            PlayerUnit fennick = CreateHero("Character_Bard_Fennick");
            PlayerUnit wren = CreateHero("Character_Druid_Wren");
            PlayerUnit vesper = CreateHero("Character_Warlock_Vesper");
            PlayerUnit[] all = { maren, kestrel, grisa, fennick, wren, vesper };
            foreach (PlayerUnit hero in all)
            {
                Assert.IsFalse(ClassFeatures.HasActionSurge(hero) || ClassFeatures.HasArcaneRecovery(hero) || ClassFeatures.HasCunningAction(hero),
                    $"{hero.UnitName}: nothing at level 1");
                hero.Level = 2;
            }

            Assert.IsTrue(ClassFeatures.HasArcaneRecovery(maren));
            Assert.AreEqual("Channel Divinity", ClassFeatures.RecoveryName(maren));
            Assert.IsTrue(kestrel.HasCunningAction);
            Assert.AreEqual("Skirmisher", ClassFeatures.CunningActionName(kestrel));
            Assert.IsTrue(ClassFeatures.HasActionSurge(grisa));
            Assert.AreEqual("Frenzy", ClassFeatures.ActionSurgeName(grisa));
            Assert.IsTrue(ClassFeatures.HasArcaneRecovery(fennick));
            Assert.IsTrue(ClassFeatures.HasArcaneRecovery(wren));
            Assert.IsTrue(ClassFeatures.HasArcaneRecovery(vesper));
            Assert.IsFalse(ClassFeatures.HasActionSurge(maren) || ClassFeatures.HasArcaneRecovery(kestrel) || ClassFeatures.HasArcaneRecovery(grisa));

            Assert.AreEqual(0, ClassFeatures.HealingBonus(maren));
            Assert.AreEqual(20, ClassFeatures.CriticalThreshold(grisa));
            Assert.IsFalse(ClassFeatures.HasUncannyDodge(fennick));
            foreach (PlayerUnit hero in all) hero.Level = 3;
            Assert.AreEqual(ClassFeatures.DiscipleOfLifeBonus, ClassFeatures.HealingBonus(maren), "Disciple of Life");
            Assert.AreEqual(0, ClassFeatures.HealingBonus(wren));
            Assert.AreEqual(19, ClassFeatures.CriticalThreshold(grisa), "Brutal Critical");
            Assert.AreEqual(19, ClassFeatures.CriticalThreshold(vesper), "Hexblade's Curse");
            Assert.AreEqual(20, ClassFeatures.CriticalThreshold(maren));
            Assert.IsTrue(ClassFeatures.HasUncannyDodge(fennick), "Cutting Words");
            Assert.AreEqual("Cutting Words", ClassFeatures.UncannyDodgeName(fennick));

            AbilitySO aimed = kestrel.ActiveAbilities[FindSlot(kestrel, "ranger_aimed_shot")];
            AbilitySO thorn = wren.ActiveAbilities[FindSlot(wren, "druid_thorn_whip")];
            AbilitySO flame = maren.ActiveAbilities[FindSlot(maren, "cleric_sacred_flame")];
            Assert.IsTrue(ClassFeatures.AddsDie(kestrel, aimed), "Hunter's Prey");
            Assert.IsTrue(ClassFeatures.GrazesOnMiss(wren, thorn), "Grasping Thorns");
            Assert.IsFalse(ClassFeatures.AddsDie(maren, flame), "Potent Spellcasting waits for level 5");
            Assert.AreEqual(0, ClassFeatures.ExtraAttackDie(kestrel, aimed));

            foreach (PlayerUnit hero in all) hero.Level = 5;
            Assert.IsTrue(ClassFeatures.AddsDie(maren, flame), "Potent Spellcasting");
            Assert.AreEqual(8, ClassFeatures.ExtraAttackDie(kestrel, aimed));
            Assert.AreEqual(8, ClassFeatures.ExtraAttackDie(grisa, grisa.ActiveAbilities[FindSlot(grisa, "barbarian_cleaving_axe")]));
            Assert.AreEqual(10, ClassFeatures.ExtraAttackDie(vesper, vesper.ActiveAbilities[FindSlot(vesper, "warlock_eldritch_blast")]));
            Assert.IsTrue(ClassFeatures.AddsDie(fennick, fennick.ActiveAbilities[FindSlot(fennick, "bard_vicious_mockery")]));
            Assert.IsTrue(ClassFeatures.AddsDie(wren, wren.ActiveAbilities[FindSlot(wren, "druid_call_lightning")]));
            Assert.AreEqual(0, ClassFeatures.ExtraAttackDie(maren, flame), "the cleric has no Extra Attack");
        }

        [Test]
        public void AgonizingBeams_EldritchBlastFiresTwice_AtLevel5()
        {
            int fourHits = SwingTenTimes(4, "Character_Warlock_Vesper", "warlock_eldritch_blast");
            int fiveHits = SwingTenTimes(5, "Character_Warlock_Vesper", "warlock_eldritch_blast");
            Assert.LessOrEqual(fourHits, 10, "one beam per cast at level 4");
            Assert.Greater(fiveHits, 10, "level 5 adds a second beam");
        }

        [Test]
        public void DiscipleOfLife_HealingWordRestoresMore()
        {
            PlayerUnit maren = CreateHero("Character_Cleric_Maren");
            CreateUnit<AbilityExecutor>("CF_Executor");
            int slot = FindSlot(maren, "cleric_healing_word");
            maren.Level = 3;
            int lowest = int.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                maren.TakeDamage(maren.CurrentHP - 1);
                maren.ResetTurnFlags();
                int before = maren.CurrentHP;
                Assert.IsTrue(maren.UseAbility(slot, maren.GridPosition, AbilityExecutor.Instance));
                lowest = Mathf.Min(lowest, maren.CurrentHP - before);
                ResetCooldowns(maren);
            }
            Assert.GreaterOrEqual(lowest, 1 + ClassFeatures.DiscipleOfLifeBonus, "even a roll of 1 heals the bonus on top");
        }

        private int SwingTenTimes(int level) => SwingTenTimes(level, "Character_Warrior_SirRoland", "warrior_sword_slash");

        private int SwingTenTimes(int level, string classAsset, string abilityId)
        {
            PlayerUnit warrior = CreateHero(classAsset);
            warrior.Level = level;
            CreateUnit<AbilityExecutor>("CF_Executor");
            EnemyUnit dummy = CreateUnit<EnemyUnit>("Dummy");
            dummy.ConfigureStats("Training Dummy", 999, 1, 1, 0);
            dummy.MoveToTile(grid.GetTileAt(new Vector2Int(5, 6)));

            int hits = 0;
            dummy.OnHealthChanged += (hp, max) => hits++;
            int slot = FindSlot(warrior, abilityId);
            for (int i = 0; i < 10; i++)
            {
                warrior.ResetTurnFlags();
                ResetCooldowns(warrior);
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

        private static void ResetCooldowns(PlayerUnit hero)
        {
            FieldInfo f = typeof(PlayerUnit).GetField("cooldowns", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(f, "PlayerUnit.cooldowns");
            ((System.Collections.IDictionary)f.GetValue(hero)).Clear();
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
