using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// The abilities of the six new heroes (Vili, 2026-11-30): Sister Maren (Cleric), Kestrel Thornwood (Ranger),
    /// Grisa Stonejaw (Barbarian), Fennick Larkspur (Bard), Wren of the Blackfen (Druid) and Vesper Hale (Warlock).
    /// Each has four starting abilities and a fifth for level 4, with an icon in the faceted style of the others.
    /// </summary>
    [TestFixture]
    public class NewHeroAbilityTests
    {
        /// <summary>Asset names per hero: four starting abilities, the level 4 ability last.</summary>
        private static readonly Dictionary<string, string[]> Heroes = new Dictionary<string, string[]>
        {
            { "Cleric", new[] { "MaceOfDawn", "SacredFlame", "HealingWord", "ShieldOfFaith", "RadiantBurst" } },
            { "Ranger", new[] { "AimedShot", "EnsnaringArrow", "Volley", "Camouflage", "PiercingShot" } },
            { "Barbarian", new[] { "CleavingAxe", "Rage", "GroundSlam", "RecklessAttack", "SkullSplitter" } },
            { "Bard", new[] { "ViciousMockery", "SongOfHealing", "BardicInspiration", "Thunderwave", "HypnoticLullaby" } },
            { "Druid", new[] { "ThornWhip", "Entangle", "SwampMend", "Barkskin", "CallLightning" } },
            { "Warlock", new[] { "EldritchBlast", "Hex", "ArmorOfShadows", "MistyStep", "HungerOfHadar" } },
        };

        private readonly List<Object> spawned = new List<Object>();
        private GridManager grid;
        private PlayerDataSO sessionData;

        private static AbilitySO Load(string cls, string name)
        {
            AbilitySO ability = AssetDatabase.LoadAssetAtPath<AbilitySO>($"Assets/Data/Ability_{cls}_{name}.asset");
            Assert.IsNotNull(ability, $"Ability_{cls}_{name}");
            return ability;
        }

        [Test]
        public void EveryNewHero_HasFiveAbilities_WithUniqueIdsAndOwnIcons()
        {
            var ids = new HashSet<string>();
            var icons = new HashSet<Sprite>();
            foreach (var hero in Heroes)
            {
                Assert.AreEqual(5, hero.Value.Length, hero.Key);
                foreach (string name in hero.Value)
                {
                    AbilitySO a = Load(hero.Key, name);
                    Assert.IsTrue(a.AbilityID.StartsWith(hero.Key.ToLowerInvariant() + "_"), a.AbilityID);
                    Assert.IsTrue(ids.Add(a.AbilityID), "duplicate id " + a.AbilityID);
                    Assert.IsNotEmpty(a.AbilityName);
                    Assert.Greater(a.Description.Length, 30, a.AbilityID + " needs a real description");
                    Assert.IsNotNull(a.AbilityIcon, a.AbilityID + " icon");
                    Assert.AreEqual("UI_Icon_" + name, a.AbilityIcon.name);
                    Assert.AreEqual(256, a.AbilityIcon.texture.width);
                    Assert.IsTrue(icons.Add(a.AbilityIcon), "icon shared by " + a.AbilityID);
                    Assert.IsTrue(a.DealsDamage || a.AppliedEffect != StatusEffectType.None || a.TargetsEmptyTile,
                        a.AbilityID + " must do something");
                }
            }
            Assert.AreEqual(30, ids.Count);
        }

        [Test]
        public void NewIds_DoNotTriggerTheOriginalHeroesSpecialCases()
        {
            string[] specials = { "shield_block", "war_cry", "iron_will", "mana_shield", "blink", "smoke_bomb", "fireball",
                "backstab", "shadow_step", "shadowstep", "retaliation", "arcane_chains", "poison_cloud", "sword_slash", "frost", "lockpick" };
            foreach (var hero in Heroes)
            {
                foreach (string name in hero.Value)
                {
                    string id = Load(hero.Key, name).AbilityID;
                    foreach (string s in specials) Assert.IsFalse(id.Contains(s), $"{id} contains {s}");
                }
            }
        }

        [Test]
        public void SavingThrows_CooldownsAndBonusActions_FollowThePlan()
        {
            AssertSave("Cleric", "SacredFlame", HeroAttribute.Dexterity, false);
            AssertSave("Cleric", "RadiantBurst", HeroAttribute.Constitution, true);
            AssertSave("Barbarian", "GroundSlam", HeroAttribute.Strength, true);
            AssertSave("Bard", "ViciousMockery", HeroAttribute.Wisdom, false);
            AssertSave("Bard", "Thunderwave", HeroAttribute.Constitution, true);
            AssertSave("Bard", "HypnoticLullaby", HeroAttribute.Wisdom, false);
            AssertSave("Druid", "Entangle", HeroAttribute.Strength, false);
            AssertSave("Druid", "CallLightning", HeroAttribute.Dexterity, true);
            AssertSave("Warlock", "HungerOfHadar", HeroAttribute.Constitution, true);
            Assert.IsFalse(CombatRules.TryGetSave(Load("Ranger", "Volley"), out _, out _), "Volley rolls to hit each enemy");

            foreach (var (cls, name) in new[] { ("Cleric", "HealingWord"), ("Barbarian", "Rage"), ("Barbarian", "RecklessAttack"),
                         ("Bard", "BardicInspiration"), ("Warlock", "MistyStep"), ("Ranger", "Camouflage") })
            {
                Assert.IsTrue(ActionEconomy.IsBonusAction(Load(cls, name)), name + " is a bonus action");
            }
            Assert.IsFalse(ActionEconomy.IsBonusAction(Load("Bard", "SongOfHealing")));

            foreach (var hero in Heroes)
            {
                Assert.AreEqual(3, AbilityCooldowns.GetCooldownTurns(Load(hero.Key, hero.Value[4])), hero.Key + " level 4 ability");
                Assert.AreEqual(0, AbilityCooldowns.GetCooldownTurns(Load(hero.Key, hero.Value[0])), hero.Key + " basic attack");
            }
        }

        private static void AssertSave(string cls, string name, HeroAttribute attribute, bool half)
        {
            Assert.IsTrue(CombatRules.TryGetSave(Load(cls, name), out HeroAttribute got, out bool gotHalf), name);
            Assert.AreEqual(attribute, got, name);
            Assert.AreEqual(half, gotHalf, name + " half on a save");
        }

        [Test]
        public void Rank2_HealsMore_OrMakesTheEffectLastLonger()
        {
            AbilitySO heal = Load("Cleric", "HealingWord").CreateRank2();
            Assert.IsTrue(heal.HealsTarget && heal.TargetsAllies, "Rank 2 keeps the ally targeting");
            Assert.AreEqual(3, heal.BaseValue);
            Assert.AreEqual("Heals 3 more HP", Load("Cleric", "HealingWord").GetRank2Summary());

            AbilitySO entangle = Load("Druid", "Entangle");
            AbilitySO entangle2 = entangle.CreateRank2();
            Assert.AreEqual(entangle.EffectDurationTurns + 1, entangle2.EffectDurationTurns);
            Assert.IsFalse(entangle2.DealsDamage, "a control spell does not start dealing damage at Rank 2");
            Assert.AreEqual("Effect lasts 1 turn longer", entangle.GetRank2Summary());

            AbilitySO barkskin2 = Load("Druid", "Barkskin").CreateRank2();
            Assert.IsFalse(barkskin2.HealsTarget, "Barkskin Rank 2 is a longer ward, not a heal");
            Assert.AreEqual(4, barkskin2.EffectDurationTurns);

            AbilitySO rage = Load("Barbarian", "Rage");
            Assert.AreEqual("Heals 3 more HP", rage.GetRank2Summary());
            Assert.AreEqual(rage.BaseValue + 3, rage.CreateRank2().BaseValue);

            AbilitySO misty = Load("Warlock", "MistyStep");
            Assert.IsTrue(misty.TargetsEmptyTile);
            Assert.AreEqual(misty.Range + 2, misty.CreateRank2().Range);

            Assert.AreEqual("+3 damage", Load("Warlock", "EldritchBlast").GetRank2Summary());

            // The original heroes keep their upgrades
            Assert.AreEqual("5x5 cloud and Blind lasts 1 turn longer", AssetDatabase.LoadAssetAtPath<AbilitySO>("Assets/Data/Ability_Rogue_SmokeBomb.asset").GetRank2Summary());
            Assert.AreEqual("+3 damage", AssetDatabase.LoadAssetAtPath<AbilitySO>("Assets/Data/Ability_Mage_ArcaneChains.asset").GetRank2Summary());
        }

        // ---------- execution ----------

        [SetUp]
        public void SetUp()
        {
            sessionData = ScriptableObject.CreateInstance<PlayerDataSO>();
            PlayerDataSO.Session = sessionData;
            grid = Track(new GameObject("NH_Grid")).AddComponent<GridManager>();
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
        public void HealingWord_HealsTheCaster_AndRefusesAnEnemyTarget()
        {
            PlayerUnit hero = CreateHero(new Vector2Int(5, 5));
            AbilityExecutor executor = CreateUnit<AbilityExecutor>("NH_Executor");
            EnemyUnit enemy = CreateUnit<EnemyUnit>("NH_Enemy");
            enemy.ConfigureStats("Dummy", 30, 10, 1, 0);
            enemy.MoveToTile(grid.GetTileAt(new Vector2Int(5, 7)));

            hero.TakeDamage(12);
            int hurt = hero.CurrentHP;
            AbilitySO heal = Load("Cleric", "HealingWord");
            Assert.IsTrue(executor.ExecuteAbility(hero, heal, hero.GridPosition));
            Assert.Greater(hero.CurrentHP, hurt, "1d8 + WIS restores hit points");

            int enemyHp = enemy.CurrentHP;
            Assert.IsFalse(executor.ExecuteAbility(hero, heal, enemy.GridPosition), "a heal never lands on a foe");
            Assert.AreEqual(enemyHp, enemy.CurrentHP);
            Assert.IsNull(AbilityExecutor.FindAllyUnit(hero, enemy.GridPosition, grid));
            Assert.AreEqual(hero, AbilityExecutor.FindAllyUnit(hero, hero.GridPosition, grid));
        }

        [Test]
        public void AllyBuffs_LandOnAnotherHero()
        {
            PlayerUnit caster = CreateHero(new Vector2Int(5, 5));
            PlayerUnit ally = CreateHero(new Vector2Int(6, 6));
            AbilityExecutor executor = CreateUnit<AbilityExecutor>("NH_Executor");

            Assert.IsTrue(executor.ExecuteAbility(caster, Load("Cleric", "ShieldOfFaith"), ally.GridPosition));
            Assert.IsTrue(ally.StatusEffects.HasEffect(StatusEffectType.Dodging));
            Assert.IsFalse(caster.StatusEffects.HasEffect(StatusEffectType.Dodging));

            Assert.IsTrue(executor.ExecuteAbility(caster, Load("Druid", "Barkskin"), ally.GridPosition));
            Assert.AreEqual(1, ally.StatusEffects.ManaShieldCharges);

            Assert.IsTrue(executor.ExecuteAbility(caster, Load("Bard", "BardicInspiration"), ally.GridPosition));
            Assert.IsTrue(ally.StatusEffects.HasEffect(StatusEffectType.AdvantageNextAttack));
        }

        [Test]
        public void SelfBuffs_RageAndArmorOfShadows()
        {
            PlayerUnit hero = CreateHero(new Vector2Int(5, 5));
            AbilityExecutor executor = CreateUnit<AbilityExecutor>("NH_Executor");
            hero.TakeDamage(10);
            int hurt = hero.CurrentHP;

            Assert.IsTrue(executor.ExecuteAbility(hero, Load("Barbarian", "Rage"), hero.GridPosition));
            Assert.AreEqual(hurt + 6, hero.CurrentHP);
            Assert.IsTrue(hero.StatusEffects.HasEffect(StatusEffectType.Retaliation));

            Assert.IsTrue(executor.ExecuteAbility(hero, Load("Warlock", "ArmorOfShadows"), hero.GridPosition));
            Assert.AreEqual(1, hero.StatusEffects.ManaShieldCharges);
        }

        [Test]
        public void MistyStep_TeleportsToAnEmptyTileInRange()
        {
            PlayerUnit hero = CreateHero(new Vector2Int(5, 5));
            AbilityExecutor executor = CreateUnit<AbilityExecutor>("NH_Executor");
            AbilitySO misty = Load("Warlock", "MistyStep");

            Assert.IsFalse(executor.ExecuteAbility(hero, misty, new Vector2Int(5, 10)), "5 tiles is out of range");
            Assert.IsTrue(executor.ExecuteAbility(hero, misty, new Vector2Int(5, 8)));
            Assert.AreEqual(new Vector2Int(5, 8), hero.GridPosition);
        }

        // ---------- helpers ----------

        private PlayerUnit CreateHero(Vector2Int at)
        {
            CharacterClassSO cls = AssetDatabase.LoadAssetAtPath<CharacterClassSO>("Assets/Data/Character_Warrior_SirRoland.asset");
            Assert.IsNotNull(cls);
            sessionData.SelectedClass = cls;
            PlayerUnit hero = CreateUnit<PlayerUnit>("NH_Hero");
            hero.InitializeUnit();
            hero.MoveToTile(grid.GetTileAt(at));
            return hero;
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
    }
}
