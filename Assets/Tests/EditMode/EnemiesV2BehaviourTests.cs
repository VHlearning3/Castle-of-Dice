using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Economy;
using CastleOfTheD20.Editor;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// The enemies of 2026-12-03: the Vargrave rules that were missing (Bomb Gourd blast, Bat Swarm, Bog Wisp, Pumpkin
    /// Brute, Lord Aldous, Lantern Acolyte, Mother Hollow's phases, Casimir on the hunter's path, the waves), the
    /// enemies of the map expansion, their prefabs in Resources/Enemies and the batch class that places them.
    /// </summary>
    [TestFixture]
    public class EnemiesV2BehaviourTests
    {
        private readonly List<Object> spawned = new List<Object>();
        private GameManager gameManager;
        private GridManager grid;
        private InventoryManager inventory;
        private PlayerDataSO sessionData;

        [SetUp]
        public void SetUp()
        {
            sessionData = ScriptableObject.CreateInstance<PlayerDataSO>();
            PlayerDataSO.Session = sessionData;

            gameManager = Track(new GameObject("EV2_GameManager")).AddComponent<GameManager>();
            SetStatic(typeof(GameManager), "_instance", gameManager);

            grid = Track(new GameObject("EV2_Grid")).AddComponent<GridManager>();
            GridManager.Instance = grid;
            grid.GenerateGridAt(Vector3.zero, 12, 12, 1.6f);
            GridManager.SightLimit = 0;

            inventory = Track(new GameObject("EV2_Inventory")).AddComponent<InventoryManager>();
            SetStaticProperty(typeof(InventoryManager), "Instance", inventory);
            inventory.RestoreFromSave(gold: 0, scrapMetal: 0, rerollScrolls: 0);

            StoryFlags.Clear();
            RerollableRoll.Reset();
            RerollableRoll.CanPauseOverride = () => false;
            DifficultySettings.Reset();
            DiceSystem.ResetRandom();
            TurnManager.VictoryHolds.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (EncounterWaves waves in Object.FindObjectsByType<EncounterWaves>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                waves.Release();
            }
            TurnManager.VictoryHolds.Clear();
            RerollableRoll.Reset();
            RerollableRoll.CanPauseOverride = null;
            DifficultySettings.Reset();
            DiceSystem.ResetRandom();
            GridManager.SightLimit = 0;
            StoryFlags.Clear();

            foreach (TurnManager tm in Object.FindObjectsByType<TurnManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(tm.gameObject);
            }
            // summons and waves are made by the game code, not by Track
            foreach (EnemyUnit enemy in Object.FindObjectsByType<EnemyUnit>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (enemy != null) Object.DestroyImmediate(enemy.gameObject);
            }
            SetStaticProperty(typeof(InventoryManager), "Instance", null);
            SetStaticProperty(typeof(TurnManager), "Instance", null);
            GridManager.Instance = null;
            SetStatic(typeof(GameManager), "_instance", null);

            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
            }
            spawned.Clear();
            PlayerDataSO.Session = null;
            if (sessionData != null) Object.DestroyImmediate(sessionData);
        }

        #region Bomb Gourd

        [Test]
        public void BombGourd_ExplodesWhenKilled_AndHurtsEveryoneNextToIt()
        {
            PlayerUnit hero = CreateHero();
            BombGourdUnit gourd = Enemy<BombGourdUnit>(6, 5);
            EnemyUnit neighbour = Plain("Hollow Reaper", 22, 7, 5);
            EnemyUnit far = Plain("Hollow Reaper", 22, 10, 10);
            StartFight(hero, gourd, neighbour, far);
            int heroHP = hero.CurrentHP;

            gourd.TakeDamage(99);

            Assert.IsTrue(gourd.HasExploded, "A killed Bomb Gourd goes off.");
            Assert.IsFalse(gourd.IsAlive);
            Assert.Less(hero.CurrentHP, heroHP, "The hero next to it is caught in the blast (half on a DEX save).");
            Assert.Less(neighbour.CurrentHP, 22, "The blast does not spare the cult's own.");
            Assert.AreEqual(22, far.CurrentHP, "Outside the 3x3 nobody is hurt.");
        }

        [Test]
        public void BombGourd_BurstsBesideAHero_InsteadOfBiting_AndSetsOffTheNextGourd()
        {
            PlayerUnit hero = CreateHero();
            BombGourdUnit first = Enemy<BombGourdUnit>(6, 5);
            BombGourdUnit second = Enemy<BombGourdUnit>(7, 5);
            EnemyUnit far = Plain("Hollow Reaper", 22, 11, 11);
            StartFight(hero, first, second, far);
            int heroHP = hero.CurrentHP;

            first.ExecuteTurnAction(grid);

            Assert.IsTrue(first.HasExploded, "Next to a hero the gourd bursts.");
            Assert.IsFalse(first.IsAlive);
            Assert.Less(hero.CurrentHP, heroHP);
            // 2d6 against 10 HP: the second gourd usually dies and bursts too; either way it must not be untouched
            Assert.Less(second.CurrentHP, 10, "The gourd beside it is in the blast.");
            if (!second.IsAlive) Assert.IsTrue(second.HasExploded, "A gourd killed by a blast goes off in turn.");
        }

        [Test]
        public void BombGourd_ThatFlees_DoesNotExplode()
        {
            PlayerUnit hero = CreateHero();
            BombGourdUnit gourd = Enemy<BombGourdUnit>(6, 5);
            EnemyUnit other = Plain("Hollow Reaper", 22, 10, 10);
            StartFight(hero, gourd, other);
            int heroHP = hero.CurrentHP;

            gourd.Flee("runs");

            Assert.IsTrue(gourd.HasFled);
            Assert.IsFalse(gourd.HasExploded);
            Assert.AreEqual(heroHP, hero.CurrentHP);
        }

        #endregion

        #region Bat Swarm and Bog Wisp

        [Test]
        public void BatSwarm_FliesStraightToItsPrey_AndItsBiteBlinds()
        {
            PlayerUnit hero = CreateHero();
            BatSwarmUnit bats = Enemy<BatSwarmUnit>(5, 10);
            // a wall of blocked tiles between them: a walker would have to go round
            for (int x = 0; x < 12; x++) grid.GetTileAt(new Vector2Int(x, 8)).IsWalkable = false;
            StartFight(hero, bats);

            Assert.AreEqual(10, bats.MaxHP);
            Assert.AreEqual(12, bats.ArmorClass);
            Assert.AreEqual(ExperienceTable.VerminXP, bats.ExperienceValue);

            SeedSoFirstRollIs(r => r >= 17 && r <= 19);
            bats.ExecuteTurnAction(grid);

            Assert.AreEqual(1, grid.GetDistance(bats.GridPosition, hero.GridPosition), "The swarm flies over the wall to the hero's side.");
            Assert.IsTrue(hero.StatusEffects.HasEffect(StatusEffectType.Blind), "A hit leaves the hero Blinded.");
        }

        [Test]
        public void BogWisp_Lure_PullsTheHeroTwoTiles_OnAFailedSave()
        {
            PlayerUnit hero = CreateHero();
            BogWispUnit wisp = Enemy<BogWispUnit>(5, 9);
            StartFight(hero, wisp);
            Assert.AreEqual(8, wisp.MaxHP);
            Assert.AreEqual(15, wisp.ArmorClass);
            int hp = hero.CurrentHP;

            SeedSoFirstRollIs(r => r >= 19);
            wisp.Lure(hero, grid);
            Assert.AreEqual(new Vector2Int(5, 5), hero.GridPosition, "A hero who saves stays put.");
            Assert.AreEqual(hp, hero.CurrentHP);

            SeedSoFirstRollIs(r => r == 2);
            wisp.Lure(hero, grid);
            Assert.AreEqual(BogWispUnit.LureTiles, grid.GetDistance(new Vector2Int(5, 5), hero.GridPosition), "A lured hero stumbles 2 tiles towards the light.");
            Assert.Less(grid.GetDistance(hero.GridPosition, wisp.GridPosition), 4);
            Assert.Less(hero.CurrentHP, hp, "The cold fire burns.");
        }

        [Test]
        public void BogWisp_FlickersToThreeOrFourTilesFromTheHero()
        {
            PlayerUnit hero = CreateHero();
            BogWispUnit wisp = Enemy<BogWispUnit>(5, 10);
            StartFight(hero, wisp);
            SeedSoFirstRollIs(r => r >= 19);

            wisp.ExecuteTurnAction(grid);

            int d = grid.GetDistance(wisp.GridPosition, hero.GridPosition);
            Assert.IsTrue(d >= 3 && d <= 4, $"The wisp keeps 3 to 4 tiles away (was {d}).");
        }

        #endregion

        #region Pumpkin Brute, Lord Aldous, Lantern Acolyte

        [Test]
        public void PumpkinBrute_VineGrab_HoldsAHeroWhoFailsTheSave()
        {
            PlayerUnit hero = CreateHero();
            PumpkinBruteUnit brute = Enemy<PumpkinBruteUnit>(5, 8);
            StartFight(hero, brute);
            Assert.AreEqual(38, brute.MaxHP);

            SeedSoFirstRollIs(r => r >= 19);
            brute.VineGrab(hero);
            Assert.IsFalse(hero.StatusEffects.HasEffect(StatusEffectType.Immobilized));

            SeedSoFirstRollIs(r => r == 2);
            brute.VineGrab(hero);
            Assert.IsTrue(hero.StatusEffects.HasEffect(StatusEffectType.Immobilized), "STR save failed: no moving next turn.");
        }

        [Test]
        public void LordAldous_BurnsHalfAgainAsMuch_AndHisCurseHalvesHealing()
        {
            PlayerUnit hero = CreateHero();
            MummyLordUnit mummy = Enemy<MummyLordUnit>(6, 5);
            StartFight(hero, mummy);
            Assert.AreEqual(50, mummy.MaxHP);
            Assert.AreEqual(ExperienceTable.AldousXP, mummy.ExperienceValue);

            mummy.TakeDamage(10);
            Assert.AreEqual(40, mummy.CurrentHP, "A sword does what it says.");
            CombatRules.BeginFire();
            mummy.TakeDamage(10);
            CombatRules.EndFire();
            Assert.AreEqual(25, mummy.CurrentHP, "Fire deals +50 %.");
            Assert.IsFalse(CombatRules.IsFireDamage);
            Assert.AreEqual(8, MummyLordUnit.FireDamage(5), "Rounded up.");

            hero.TakeDamage(12);
            int hurt = hero.CurrentHP;
            SeedSoFirstRollIs(r => r == 2);
            mummy.Curse(hero);
            Assert.IsTrue(hero.StatusEffects.HasEffect(StatusEffectType.MummyCurse));
            hero.Heal(10);
            Assert.AreEqual(hurt + 5, hero.CurrentHP, "Under the Mummy's Curse a potion heals half.");

            hero.StatusEffects.RemoveEffect(StatusEffectType.MummyCurse);
            hero.Heal(4);
            Assert.AreEqual(hurt + 9, hero.CurrentHP);

            SeedSoFirstRollIs(r => r == 2);
            mummy.Wrappings(hero);
            Assert.IsTrue(hero.StatusEffects.HasEffect(StatusEffectType.Immobilized), "Wrappings: STR save failed, held fast.");
        }

        [Test]
        public void BarrelBlast_CountsAsFire_AgainstTheMummy()
        {
            // the scopes that mark fire: the barrel blast is the one that needs no hero ability asset
            PlayerUnit hero = CreateHero();
            hero.MoveToTile(grid.GetTileAt(new Vector2Int(1, 1)));
            MummyLordUnit mummy = Enemy<MummyLordUnit>(6, 5);
            EnemyUnit plain = Plain("Hollow Reaper", 50, 6, 7);
            StartFight(hero, mummy, plain);

            ExplosiveBarrel barrel = Track(new GameObject("EV2_Barrel")).AddComponent<ExplosiveBarrel>();
            barrel.PlaceOn(grid.GetTileAt(new Vector2Int(6, 6)), grid);
            barrel.Explode();

            int plainLost = 50 - plain.CurrentHP;
            int mummyLost = 50 - mummy.CurrentHP;
            Assert.Greater(plainLost, 0);
            Assert.AreEqual(MummyLordUnit.FireDamage(plainLost), mummyLost, "The same blast burns the mummy half again as much.");
        }

        [Test]
        public void LanternAcolyte_LightsAPumpkin_WhichThenHitsHarder()
        {
            PlayerUnit hero = CreateHero();
            LanternAcolyteUnit acolyte = Enemy<LanternAcolyteUnit>(8, 8);
            EnemyUnit gourd = Plain("Gourdling", 12, 7, 7);
            EnemyUnit reaper = Plain("Hollow Reaper", 22, 9, 9);
            StartFight(hero, acolyte, gourd, reaper);

            Assert.AreEqual("Lantern Acolyte", acolyte.UnitName);
            Assert.AreEqual(LanternAcolyteUnit.FlareRange, acolyte.AttackRange);
            Assert.AreEqual("1d6+2", acolyte.DamageFormula);
            Assert.IsTrue(acolyte.CanSurrender, "Still a cultist.");

            Assert.IsTrue(acolyte.TryLightPumpkin(grid));
            Assert.AreEqual(LanternAcolyteUnit.LitBonusDieSides, gourd.BonusDamageDieSides);
            Assert.AreEqual(0, reaper.BonusDamageDieSides, "Only pumpkins are lit.");
            Assert.IsFalse(acolyte.TryLightPumpkin(grid), "A pumpkin is lit once.");

            gourd.ConfigureDamageDice(0, 0, 0);
            gourd.ConfigureStats("Gourdling", 12, 11, 3, 3);
            for (int i = 0; i < 10; i++) Assert.Greater(gourd.RollAttackDamage(), 3, "A lit pumpkin adds 1d4 to every hit.");

            gourd.Revive();
            Assert.AreEqual(0, gourd.BonusDamageDieSides, "A retry of the fight puts the light out.");
        }

        #endregion

        #region Mother Hollow

        [Test]
        public void MotherHollow_AtHalfHealth_DrinksTheLight_AndHerCrownCanBeBroken()
        {
            PlayerUnit hero = CreateHero();
            MotherHollowBoss boss = Enemy<MotherHollowBoss>(5, 9);
            StartFight(hero, boss);
            Assert.AreEqual(55, boss.MaxHP);
            Assert.IsFalse(boss.IsPhaseTwo);

            boss.TakeDamage(28);
            Assert.IsTrue(boss.IsPhaseTwo, "Phase 2 at half health.");
            CrownLanternUnit crown = boss.Crown;
            Assert.IsNotNull(crown, "Her crown-lantern floats free.");
            Assert.AreEqual(10, crown.MaxHP);
            Assert.AreEqual(12, crown.ArmorClass);
            Assert.LessOrEqual(grid.GetDistance(crown.GridPosition, boss.GridPosition), 2);
            Assert.IsTrue(Contains(TurnManager.Instance.ActiveUnits, crown), "It can be attacked like any enemy.");

            int before = boss.CurrentHP;
            SeedSoFirstRollIs(r => r >= 19);
            boss.ExecuteTurnAction(grid);
            Assert.Greater(boss.CurrentHP, before, "The crown heals her 1d8 a round.");

            crown.TakeDamage(10);
            Assert.IsNull(boss.Crown, "Broken.");
            int after = boss.CurrentHP;
            SeedSoFirstRollIs(r => r >= 19);
            boss.ExecuteTurnAction(grid);
            Assert.AreEqual(after, boss.CurrentHP, "No crown, no healing.");
        }

        [Test]
        public void MotherHollow_TheHerosWords_ChangeTheFight()
        {
            PlayerUnit hero = CreateHero();
            StoryFlags.Set(VargraveQuest.HollowShieldBrokenFlag);
            StoryFlags.Set(VargraveQuest.HollowNoHealFlag);
            StoryFlags.Set(VargraveQuest.HollowNoWaveFlag);
            MotherHollowBoss boss = Enemy<MotherHollowBoss>(5, 9);
            StartFight(hero, boss);

            Assert.AreEqual(55 - MotherHollowBoss.NoShieldHPCut, boss.MaxHP, "No lantern shield.");
            boss.PrepareForFight();
            Assert.AreEqual(55 - MotherHollowBoss.NoShieldHPCut, boss.MaxHP, "Preparing twice (a retry) does not cut twice.");

            Assert.IsNull(boss.HarvestCall(grid), "Cowed pumpkins: the first call fails.");
            Assert.IsNotNull(boss.HarvestCall(grid), "The second one works.");

            boss.TakeDamage(boss.MaxHP / 2 + 1);
            Assert.IsTrue(boss.IsPhaseTwo);
            Assert.IsNull(boss.Crown, "A swapped crown gives her nothing.");
        }

        [Test]
        public void MotherHollow_HarvestCall_KeepsAtMostTwoPumpkins_AndTheyGoDarkWithHer()
        {
            PlayerUnit hero = CreateHero();
            MotherHollowBoss boss = Enemy<MotherHollowBoss>(5, 9);
            StartFight(hero, boss);

            EnemyUnit a = boss.HarvestCall(grid);
            EnemyUnit b = boss.HarvestCall(grid);
            Assert.IsNotNull(a);
            Assert.IsNotNull(b);
            Assert.AreEqual("Gourdling", a.UnitName);
            Assert.IsNull(boss.HarvestCall(grid), "Never more than 2 pumpkins on the field.");
            Assert.AreEqual(2, boss.HarvestedCount);

            a.TakeDamage(99);
            Assert.IsNotNull(boss.HarvestCall(grid), "A fallen pumpkin makes room for a new one.");

            StoryFlags.Set(VargraveQuest.HollowNoHealFlag); // keeps the crown out of this check
            boss.TakeDamage(999);
            Assert.IsFalse(boss.IsAlive);
            Assert.IsFalse(b.IsAlive, "Her pumpkins collapse when she falls.");
            Assert.IsTrue(b.HasFled);
            Assert.IsFalse(TurnManager.Instance.IsCombatActive, "The fight is won.");
        }

        [Test]
        public void MotherHollow_OnTheHuntersPath_IsStronger_AndStartsInPhaseTwo()
        {
            PlayerUnit hero = CreateHero();
            StoryFlags.Set(VargraveQuest.CasimirSlainFlag);
            MotherHollowBoss boss = Enemy<MotherHollowBoss>(5, 9);
            StartFight(hero, boss);

            Assert.AreEqual(55 + MotherHollowBoss.HunterBonusHP, boss.MaxHP);
            Assert.IsFalse(MotherHollowBoss.CasimirHelps);
            SeedSoFirstRollIs(r => r >= 19);
            boss.ExecuteTurnAction(grid);
            Assert.IsTrue(boss.IsPhaseTwo, "With Casimir's heart she starts in phase 2.");
        }

        [Test]
        public void MotherHollow_SleepGaze_AndABlowWakesTheSleeper()
        {
            PlayerUnit hero = CreateHero();
            MotherHollowBoss boss = Enemy<MotherHollowBoss>(5, 9);
            StartFight(hero, boss);

            SeedSoFirstRollIs(r => r == 2);
            boss.SleepGaze(hero);
            Assert.IsTrue(hero.StatusEffects.HasEffect(StatusEffectType.Asleep));
            hero.TakeDamage(1);
            Assert.IsFalse(hero.StatusEffects.HasEffect(StatusEffectType.Asleep), "Any damage wakes them.");
        }

        [Test]
        public void MotherHollow_CasimirHelpsUntilDawn()
        {
            PlayerUnit hero = CreateHero();
            StoryFlags.Set(VargraveQuest.CasimirFreedFlag);
            MotherHollowBoss boss = Enemy<MotherHollowBoss>(5, 9);
            StartFight(hero, boss);
            Assert.IsTrue(MotherHollowBoss.CasimirHelps);

            int hp = boss.CurrentHP;
            boss.CasimirHelp(grid);
            int lash = hp - boss.CurrentHP;
            Assert.IsTrue(lash >= 3 && lash <= 10, $"Blood Lash is 1d8+2 (was {lash}).");

            Assert.IsFalse(boss.DawnBroke);
            boss.BreakDawn();
            Assert.IsTrue(boss.DawnBroke);
            Assert.AreEqual(8, MotherHollowBoss.DawnRound);

            StoryFlags.Set(VargraveQuest.CasimirSlainFlag);
            Assert.IsFalse(MotherHollowBoss.CasimirHelps, "A dead man helps nobody.");
        }

        #endregion

        #region Casimir (hunter's path)

        [Test]
        public void Casimir_InTheMarsh_FliesOffAtHalfHealth()
        {
            PlayerUnit hero = CreateHero();
            CasimirBoss casimir = Enemy<CasimirBoss>(5, 9);
            casimir.FleesAtHalfHealth = true;
            StartFight(hero, casimir);
            Assert.AreEqual(60, casimir.MaxHP);
            Assert.AreEqual(15, casimir.ArmorClass);
            Assert.AreEqual(CasimirBoss.MarshDuelXP, casimir.ExperienceValue);

            casimir.TakeDamage(29);
            Assert.IsTrue(casimir.IsAlive);
            casimir.TakeDamage(2);

            Assert.IsTrue(casimir.HasFled, "At half health he breaks into bats.");
            Assert.IsFalse(TurnManager.Instance.IsCombatActive, "The duel is won.");
        }

        [Test]
        public void Casimir_InHisHall_CallsOneBatSwarm_AtHalfHealth()
        {
            PlayerUnit hero = CreateHero();
            CasimirBoss casimir = Enemy<CasimirBoss>(5, 9);
            StartFight(hero, casimir);
            Assert.AreEqual(ExperienceTable.CasimirXP, casimir.ExperienceValue);

            casimir.TakeDamage(31);

            Assert.IsTrue(casimir.IsAlive);
            Assert.IsTrue(casimir.CalledBats);
            int swarms = 0;
            foreach (CombatUnit u in TurnManager.Instance.ActiveUnits) if (u is BatSwarmUnit b && b.IsAlive) swarms++;
            Assert.AreEqual(1, swarms, "One swarm joins the fight.");

            casimir.TakeDamage(5);
            swarms = 0;
            foreach (CombatUnit u in TurnManager.Instance.ActiveUnits) if (u is BatSwarmUnit) swarms++;
            Assert.AreEqual(1, swarms, "Only once.");
        }

        [Test]
        public void Casimir_MistSteps_AndHisBiteHealsHim()
        {
            PlayerUnit hero = CreateHero();
            CasimirBoss casimir = Enemy<CasimirBoss>(5, 11);
            StartFight(hero, casimir);

            Assert.IsTrue(casimir.MistStep(hero.GridPosition, grid));
            Assert.AreEqual(1, grid.GetDistance(casimir.GridPosition, hero.GridPosition), "Mist Step puts him beside his prey from 6 tiles away.");

            casimir.TakeDamage(20);
            int casimirHP = casimir.CurrentHP;
            int heroHP = hero.CurrentHP;
            SeedSoFirstRollIs(r => r >= 12 && r <= 19);
            casimir.ExecuteTurnAction(grid);

            int drained = heroHP - hero.CurrentHP;
            Assert.GreaterOrEqual(drained, 4, "Bite: 1d8+3.");
            Assert.AreEqual(casimirHP + drained / 2, casimir.CurrentHP, "He heals half of what he drains.");
        }

        [Test]
        public void HuntersPath_HidesTheCage_AndKeepsTheFightKeys()
        {
            Assert.AreEqual(VargraveQuest.MarshDuelRoomKey, VargraveNpc.FightKeyOf(VargraveNpc.Kind.CasimirMarsh));
            Assert.AreEqual(VargraveQuest.ManorCasimirRoomKey, VargraveNpc.FightKeyOf(VargraveNpc.Kind.CasimirManor));
            Assert.AreEqual(VargraveQuest.AldousRoomKey, VargraveNpc.FightKeyOf(VargraveNpc.Kind.Aldous));
            Assert.IsNull(VargraveNpc.FightKeyOf(VargraveNpc.Kind.GrannyBramble));

            Assert.IsTrue(VargraveNpc.IsActiveNow(VargraveNpc.Kind.CasimirCage));
            StoryFlags.Set(VargraveQuest.CasimirSlainFlag);
            Assert.IsFalse(VargraveNpc.IsActiveNow(VargraveNpc.Kind.CasimirCage), "Nobody hangs in the cage once he is dead.");
            Assert.IsTrue(VargraveNpc.IsActiveNow(VargraveNpc.Kind.Prisoner), "The villagers still wait in their cells.");
            StoryFlags.Set(VargraveQuest.PrisonersFreedFlag);
            Assert.IsFalse(VargraveNpc.IsActiveNow(VargraveNpc.Kind.Prisoner));

            StoryFlags.Set(VargraveQuest.FateStakedFlag);
            Assert.IsFalse(VargraveNpc.IsActiveNow(VargraveNpc.Kind.CasimirManor));
        }

        #endregion

        #region Waves

        [Test]
        public void Waves_EachVargraveFightHasItsPlan()
        {
            Assert.AreEqual(EncounterWaves.Plan.MarshField, EncounterWaves.PlanFor(VargraveQuest.MarshRoomKey));
            Assert.AreEqual(EncounterWaves.Plan.TowerStairs, EncounterWaves.PlanFor(VargraveQuest.TowerRoomKey));
            Assert.AreEqual(EncounterWaves.Plan.Barracks, EncounterWaves.PlanFor(VargraveQuest.BarracksRoomKey));
            Assert.AreEqual(EncounterWaves.Plan.Kitchen, EncounterWaves.PlanFor(VargraveQuest.KitchenRoomKey));
            Assert.AreEqual(EncounterWaves.Plan.None, EncounterWaves.PlanFor(VargraveQuest.SkullMouthRoomKey), "The Skull Gate fight stays as it is.");
            Assert.IsNull(EncounterWaves.Attach(Room("Other", "SomeOtherRoom")));
        }

        [Test]
        public void Waves_Tower_TheBombGourdWaits_AndTheFightIsNotWonBeforeItComes()
        {
            PlayerUnit hero = CreateHero();
            EnemyUnit reaper = Plain("Hollow Reaper", 22, 8, 8);
            BombGourdUnit bomb = Enemy<BombGourdUnit>(10, 10);
            DungeonRoomController room = Room("Tower", VargraveQuest.TowerRoomKey, reaper, bomb);
            EncounterWaves waves = EncounterWaves.Attach(room);
            Assert.IsNotNull(waves);
            Assert.IsTrue(waves.HoldsBackAtStart(bomb));
            Assert.IsFalse(waves.HoldsBackAtStart(reaper));

            TurnManager tm = Begin(room, hero);
            Assert.IsFalse(bomb.gameObject.activeSelf, "The Bomb Gourd is not in the room when the fight starts.");
            Assert.IsFalse(Contains(tm.ActiveUnits, bomb));
            Assert.AreEqual(1, waves.ReserveCount);
            Assert.IsTrue(waves.HasPendingWave());

            reaper.TakeDamage(99);

            Assert.IsTrue(tm.IsCombatActive, "A wave still owed keeps the fight going.");
            Assert.IsTrue(waves.WaveArrived, "With the field empty it arrives at once.");
            Assert.IsTrue(bomb.gameObject.activeSelf);
            Assert.IsTrue(Contains(tm.ActiveUnits, bomb));
            Assert.AreEqual(ExperienceTable.RegularXP + ExperienceTable.GourdXP, room.ExperienceReward, "The wave counts towards the room's XP.");

            bomb.TakeDamage(99);
            Assert.IsFalse(tm.IsCombatActive, "Now it is won.");
        }

        [Test]
        public void Waves_Barracks_TheAcolyteComesOnRoundTwo()
        {
            PlayerUnit hero = CreateHero();
            EnemyUnit a = Plain("Hollow Reaper", 22, 8, 8);
            EnemyUnit b = Plain("Hollow Reaper", 22, 9, 8);
            LanternAcolyteUnit acolyte = Enemy<LanternAcolyteUnit>(10, 10);
            DungeonRoomController room = Room("Barracks", VargraveQuest.BarracksRoomKey, a, b, acolyte);
            room.maxEnemiesInFight = 3;
            EncounterWaves waves = EncounterWaves.Attach(room);
            TurnManager tm = Begin(room, hero);

            Assert.IsFalse(Contains(tm.ActiveUnits, acolyte), "2 + 1: the Acolyte is the wave.");
            waves.OnRound(1);
            Assert.IsFalse(waves.WaveArrived);
            waves.OnRound(EncounterWaves.ReserveRound);
            Assert.IsTrue(waves.WaveArrived);
            Assert.IsTrue(Contains(tm.ActiveUnits, acolyte));
            Assert.IsFalse(waves.HasPendingWave());
        }

        [Test]
        public void Waves_Marsh_TwoGourdlingsOnRoundTwo_AndCasimirsBatsEndItOnRoundFour()
        {
            PlayerUnit hero = CreateHero();
            EnemyUnit a = Plain("Hollow Reaper", 22, 8, 8);
            EnemyUnit b = Plain("Hollow Reaper", 22, 9, 9);
            EnemyUnit g = Plain("Gourdling", 12, 8, 10);
            DungeonRoomController room = Room("Marsh", VargraveQuest.MarshRoomKey, a, b, g);
            room.maxEnemiesInFight = 3;
            EncounterWaves waves = EncounterWaves.Attach(room);
            TurnManager tm = Begin(room, hero);
            Assert.AreEqual(3, CountEnemies(tm));

            waves.OnRound(EncounterWaves.MarshWaveRound);
            Assert.AreEqual(EncounterWaves.MarshWaveSize, waves.SpawnedCount);
            Assert.AreEqual(5, CountEnemies(tm), "Five against one.");
            Assert.LessOrEqual(CountEnemies(tm), 7, "Vili's cap: at most 7 enemies in a fight.");

            waves.OnRound(3);
            Assert.IsFalse(waves.Interrupted);
            waves.OnRound(EncounterWaves.MarshInterruptRound);

            Assert.IsTrue(waves.Interrupted);
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.MarshInterruptedFlag));
            Assert.IsTrue(a.HasFled && b.HasFled && g.HasFled, "Everyone left runs for the fog.");
            Assert.IsFalse(tm.IsCombatActive, "The fight ends as won, and Casimir steps out of the fog.");
            Assert.IsTrue(room.IsCleared);
        }

        [Test]
        public void Waves_Kitchen_TwoPumpkinsWakeFromRoundThree()
        {
            PlayerUnit hero = CreateHero();
            PumpkinBruteUnit brute = Enemy<PumpkinBruteUnit>(9, 9);
            DungeonRoomController room = Room("Kitchen", VargraveQuest.KitchenRoomKey, brute);
            room.maxEnemiesInFight = 1;
            EncounterWaves waves = EncounterWaves.Attach(room);
            TurnManager tm = Begin(room, hero);

            waves.OnRound(2);
            Assert.AreEqual(0, waves.KitchenWoken);
            waves.OnRound(3);
            Assert.AreEqual(1, waves.KitchenWoken);
            waves.OnRound(4);
            waves.OnRound(5);
            Assert.AreEqual(EncounterWaves.KitchenPumpkins, waves.KitchenWoken, "Two carved pumpkins wake, no more.");
            Assert.AreEqual(3, CountEnemies(tm));
            Assert.IsFalse(waves.HasPendingWave(), "Killing everything before they wake wins the fight.");
        }

        [Test]
        public void Fog_LimitsSight_ToFourTiles()
        {
            Assert.IsTrue(grid.HasLineOfSight(new Vector2Int(1, 1), new Vector2Int(9, 1)));
            GridManager.SightLimit = VargraveEncounters.FogSightTiles;
            Assert.IsFalse(grid.HasLineOfSight(new Vector2Int(1, 1), new Vector2Int(9, 1)), "In the wisps' fog nothing 8 tiles away can be shot at.");
            Assert.IsTrue(grid.HasLineOfSight(new Vector2Int(1, 1), new Vector2Int(5, 1)));
            VargraveEncounters.ClearFog();
            Assert.AreEqual(0, GridManager.SightLimit);
        }

        #endregion

        #region Map expansion enemies

        [Test]
        public void MoonfangWolf_IsAnElite_ThatHowlsAtHalfHealth()
        {
            PlayerUnit hero = CreateHero();
            MoonfangWolf wolf = Enemy<MoonfangWolf>(6, 5);
            StartFight(hero, wolf);

            Assert.AreEqual("Moonfang Wolf", wolf.UnitName);
            Assert.AreEqual(34, wolf.MaxHP);
            Assert.AreEqual(13, wolf.ArmorClass);
            Assert.AreEqual(6, wolf.MovementRange);
            Assert.AreEqual("2d6+2", wolf.DamageFormula);
            Assert.AreEqual(ExperienceTable.MoonfangXP, wolf.ExperienceValue);
            Assert.IsTrue(DungeonRoomController.IsElite(wolf));

            wolf.TakeDamage(16);
            Assert.IsFalse(wolf.HasHowled);
            SeedSoFirstRollIs(r => r == 2);
            wolf.TakeDamage(2);
            Assert.IsTrue(wolf.HasHowled);
            Assert.IsTrue(hero.StatusEffects.HasEffect(StatusEffectType.Blind), "The howl shakes a hero who fails the WIS save.");
        }

        [Test]
        public void Thornling_BurnsEasily_AndDeadMiner_GetsUpOnce()
        {
            PlayerUnit hero = CreateHero();
            ThornlingUnit thorn = Enemy<ThornlingUnit>(8, 8);
            DeadMinerUnit miner = Enemy<DeadMinerUnit>(9, 9);
            StartFight(hero, thorn, miner);

            Assert.AreEqual(14, thorn.MaxHP);
            Assert.AreEqual(ExperienceTable.VerminXP, thorn.ExperienceValue);
            CombatRules.BeginFire();
            thorn.TakeDamage(4);
            CombatRules.EndFire();
            Assert.AreEqual(14 - 6, thorn.CurrentHP, "Dry wood: fire +50 %.");

            Assert.AreEqual(26, miner.MaxHP);
            Assert.AreEqual("1d10+2", miner.DamageFormula);
            SeedSoFirstRollIs(r => r == 20);
            miner.TakeDamage(26);
            Assert.IsTrue(miner.IsAlive, "Undead Fortitude: the first killing blow leaves it at 1 HP on a CON save.");
            Assert.AreEqual(1, miner.CurrentHP);
            Assert.IsTrue(miner.FortitudeUsed);
            miner.TakeDamage(5);
            Assert.IsFalse(miner.IsAlive, "Only once.");
        }

        [Test]
        public void BoundTome_PageStorm_CutsOnlyHeroes_OnEveryThirdTurn()
        {
            PlayerUnit hero = CreateHero();
            BoundTomeUnit tome = Enemy<BoundTomeUnit>(5, 8);
            EnemyUnit ally = Plain("Pact Acolyte", 18, 6, 5);
            StartFight(hero, tome, ally);
            Assert.AreEqual(16, tome.MaxHP);
            Assert.AreEqual(14, tome.ArmorClass);
            Assert.AreEqual(BoundTomeUnit.BoltRange, tome.AttackRange);

            tome.ExecuteTurnAction(grid);
            tome.ExecuteTurnAction(grid);
            hero.Heal(100);
            int hp = hero.CurrentHP;
            SeedSoFirstRollIs(r => r >= 19); // the storm's 1d6 comes up 6, so even a saved half is felt
            tome.ExecuteTurnAction(grid);

            Assert.Less(hero.CurrentHP, hp, "Page Storm always cuts (half on a save).");
            Assert.AreEqual(18, ally.CurrentHP, "Its own side is not cut.");
        }

        [Test]
        public void Smugglers_DirtyFighting_AndThePowdermansBomb()
        {
            PlayerUnit hero = CreateHero();
            SmugglerCutthroat cutthroat = Enemy<SmugglerCutthroat>(6, 5);
            SmugglerPowderman powderman = Enemy<SmugglerPowderman>(5, 8);
            StartFight(hero, cutthroat, powderman);

            Assert.AreEqual(22, cutthroat.MaxHP);
            Assert.AreEqual("1d8+2", cutthroat.DamageFormula);
            Assert.AreEqual(18, powderman.MaxHP);
            Assert.AreEqual(SmugglerPowderman.ThrowRange, powderman.AttackRange);

            cutthroat.ExecuteTurnAction(grid);
            Assert.AreEqual(0, cutthroat.BonusDamageDieSides, "Dirty Fighting's extra die is only for that cut.");

            // turn 1 with a mate beside the hero: he keeps the bomb and throws a knife
            hero.Heal(100);
            powderman.ExecuteTurnAction(grid);
            Assert.AreEqual(22, cutthroat.CurrentHP, "He does not bomb his own mate.");

            // the mate is gone: on his next bomb turn (3) the bomb flies and always hurts (half on a save)
            cutthroat.TakeDamage(99);
            powderman.ExecuteTurnAction(grid);
            hero.Heal(100);
            int hp = hero.CurrentHP;
            Assert.IsTrue(grid.GetDistance(powderman.GridPosition, hero.GridPosition) >= 2);
            powderman.ExecuteTurnAction(grid);
            Assert.Less(hero.CurrentHP, hp, "The powder bomb: 2d6 in the 3x3, DEX save for half.");
        }

        [Test]
        public void ExperienceTable_KnowsTheNewEnemies()
        {
            Assert.AreEqual(25, ExperienceTable.ForEnemyName("Bat Swarm"));
            Assert.AreEqual(25, ExperienceTable.ForEnemyName("Cave Bat Swarm"));
            Assert.AreEqual(25, ExperienceTable.ForEnemyName("Bog Wisp"));
            Assert.AreEqual(25, ExperienceTable.ForEnemyName("Thornling"));
            Assert.AreEqual(100, ExperienceTable.ForEnemyName("Moonfang Wolf"));
            Assert.AreEqual(400, ExperienceTable.ForEnemyName("Lord Casimir Vargrave"));
            Assert.AreEqual(50, ExperienceTable.ForEnemyName("Smuggler Cutthroat"));
            Assert.AreEqual(25, ExperienceTable.ForEnemyName("Grey Wolf"));
        }

        #endregion

        #region Prefabs and the map expansion batch

        [Test]
        public void EveryEnemy_HasAReadyPrefab_InResources()
        {
            foreach (EnemiesV2Setup.Spec spec in EnemiesV2Setup.Specs)
            {
                GameObject prefab = Resources.Load<GameObject>(EnemyTactics.PrefabFolder + spec.Prefab);
                Assert.IsNotNull(prefab, spec.Prefab + " is missing from Resources/Enemies (run EnemiesV2Setup.BuildAll).");
                EnemyUnit unit = prefab.GetComponent<EnemyUnit>();
                Assert.IsNotNull(unit, spec.Prefab);
                Assert.AreEqual(spec.Unit, unit.GetType(), spec.Prefab);
                Assert.AreEqual("Enemy", prefab.tag, spec.Prefab);
                Assert.IsNotNull(prefab.GetComponent<CapsuleCollider>(), spec.Prefab);
                Assert.IsNotNull(prefab.GetComponent<StatusEffectController>(), spec.Prefab);
                Assert.IsNotNull(prefab.GetComponentInChildren<Renderer>(true), spec.Prefab + " has no model.");
                var so = new SerializedObject(unit);
                Assert.AreEqual(spec.Name, so.FindProperty("unitName").stringValue, spec.Prefab);
                Assert.AreEqual(spec.HP, so.FindProperty("maxHP").intValue, spec.Prefab);
                Assert.AreEqual(spec.AC, so.FindProperty("armorClass").intValue, spec.Prefab);
            }
        }

        [Test]
        public void VargraveScenes_UseTheNewUnitClasses()
        {
            AssertSceneUnit("Zone_10_ElowensTower", "unitName: Bomb Gourd", typeof(BombGourdUnit));
            AssertSceneUnit("Skull_Cave_Entrance_area", "unitName: Bomb Gourd", typeof(BombGourdUnit));
            AssertSceneUnit("Skull_Cave_Entrance_area", "unitName: Lord Aldous Vargrave", typeof(MummyLordUnit));
            AssertSceneUnit("Zone_11_VargraveUndercroft", "unitName: Pumpkin Brute", typeof(PumpkinBruteUnit));
            AssertSceneUnit("Zone_11_VargraveUndercroft", "unitName: Mother Hollow", typeof(MotherHollowBoss));
            AssertSceneUnit("Zone_11_VargraveUndercroft", "displayName: Lantern Acolyte", typeof(LanternAcolyteUnit));
            AssertSceneUnit("Zone_10_ElowensTower", "displayName: Lantern Acolyte", typeof(LanternAcolyteUnit));
        }

        // Every MonoBehaviour block of the scene file that holds <marker> must point at the script of <type>
        private static void AssertSceneUnit(string scene, string marker, System.Type type)
        {
            string path = "Assets/Scenes/" + scene + ".unity";
            string guid = null;
            foreach (string g in AssetDatabase.FindAssets("t:MonoScript " + type.Name))
            {
                MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(g));
                if (script != null && script.GetClass() == type) guid = g;
            }
            Assert.IsNotNull(guid, type.Name + " script not found.");
            string[] blocks = System.IO.File.ReadAllText(path).Split(new[] { "\n--- " }, System.StringSplitOptions.None);
            int found = 0;
            foreach (string block in blocks)
            {
                if (!block.Contains("MonoBehaviour:") || !block.Contains(marker + "\n") && !block.Contains(marker + "\r")) continue;
                if (!block.Contains("attackBonus:")) continue; // an EnemyUnit, not a name label
                found++;
                StringAssert.Contains("guid: " + guid, block, $"{scene}: the unit with '{marker}' should be a {type.Name}.");
            }
            Assert.Greater(found, 0, $"{scene}: no unit with '{marker}'.");
        }

        [Test]
        public void MapExpansionEncounters_PlansAreSound_AndMissingScenesAreSkipped()
        {
            var keys = new HashSet<string>();
            foreach (MapExpansionEncounters.Plan plan in MapExpansionEncounters.Plans)
            {
                Assert.IsTrue(plan.Enemies.Length >= 2 && plan.Enemies.Length <= 3, plan.Scene + ": 2-3 enemies.");
                Assert.IsTrue(keys.Add(plan.RoomKey), "Each fight has its own roomKey.");
                foreach (string enemy in plan.Enemies)
                {
                    Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(EnemiesV2Setup.PathOf(enemy)), enemy);
                }
            }
            Assert.AreEqual(4, MapExpansionEncounters.Plans.Length);

            bool anyScene = false;
            foreach (MapExpansionEncounters.Plan plan in MapExpansionEncounters.Plans)
            {
                if (System.IO.File.Exists(MapExpansionEncounters.ScenePath(plan.Scene))) anyScene = true;
            }
            // on a branch without the new zones the batch must do nothing (and must not throw)
            if (!anyScene) Assert.AreEqual(0, MapExpansionEncounters.Apply());
        }

        [Test]
        public void MapExpansionEncounters_Build_AddsOneRoot_OnOpenGround_AwayFromTheArrival()
        {
            // built into the test's own scene (nothing is saved): a yard, a boulder on the preferred point, the arrival
            grid.ClearGrid();
            Scene scene = SceneManager.GetActiveScene();
            MapExpansionEncounters.Plan plan = MapExpansionEncounters.Plans[1]; // the mine: preferred (8, 0, -8)
            GameObject ground = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            ground.name = "Yard_Ground";
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(80f, 1f, 80f);
            GameObject boulder = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            boulder.name = "Boulder";
            boulder.transform.position = plan.Preferred + Vector3.up * 1.5f;
            boulder.transform.localScale = new Vector3(3f, 3f, 3f);
            GameObject spawn = Track(new GameObject(plan.FloorAnchor));
            spawn.transform.position = new Vector3(-7f, 0.1f, -13.5f);
            Physics.SyncTransforms();

            GameObject root = Track(MapExpansionEncounters.Build(scene, plan));
            Assert.IsNotNull(root, "An open spot is found beside the boulder.");
            Assert.AreEqual(MapExpansionEncounters.RootPrefix + plan.Scene, root.name);
            DungeonRoomController room = root.GetComponentInChildren<DungeonRoomController>();
            Assert.IsNotNull(room);
            Assert.AreEqual(plan.RoomKey, room.roomKey);
            Assert.AreEqual(plan.Enemies.Length, room.roomEnemies.Count);
            Assert.AreEqual(plan.Enemies.Length, room.maxEnemiesInFight);
            Assert.IsTrue(room.showEnemiesBeforeFight);

            Vector3 centre = room.transform.position;
            Assert.Greater(Vector3.Distance(new Vector3(centre.x, 0f, centre.z), new Vector3(plan.Preferred.x, 0f, plan.Preferred.z)), 1.9f, "Not on the boulder.");
            Assert.GreaterOrEqual(Vector3.Distance(new Vector3(centre.x, 0f, centre.z), new Vector3(-7f, 0f, -13.5f)), 8f, "Not on the arrival point.");
            foreach (GameObject enemy in room.roomEnemies)
            {
                Assert.IsNotNull(enemy.GetComponent<EnemyUnit>());
                CapsuleCollider col = enemy.GetComponent<CapsuleCollider>();
                Assert.AreEqual(col.height * 0.5f, enemy.transform.position.y, 0.05f, enemy.name + " stands on the ground.");
            }

            GameObject again = Track(MapExpansionEncounters.Build(scene, plan));
            Assert.IsNotNull(again);
            int roots = 0;
            foreach (GameObject go in scene.GetRootGameObjects()) if (go.name.StartsWith(MapExpansionEncounters.RootPrefix)) roots++;
            Assert.AreEqual(1, roots, "A rerun replaces its own root.");
        }

        #endregion

        #region Helpers

        private PlayerUnit CreateHero()
        {
            CharacterClassSO cls = AssetDatabase.LoadAssetAtPath<CharacterClassSO>("Assets/Data/Character_Warrior_SirRoland.asset");
            Assert.IsNotNull(cls);
            sessionData.SelectedClass = cls;
            PlayerUnit hero = CreateUnit<PlayerUnit>("EV2_Hero");
            hero.InitializeUnit();
            hero.MoveToTile(grid.GetTileAt(new Vector2Int(5, 5)));
            return hero;
        }

        private T Enemy<T>(int x, int y) where T : EnemyUnit
        {
            T unit = CreateUnit<T>("EV2_" + typeof(T).Name);
            unit.gameObject.tag = "Enemy";
            unit.InitializeUnit();
            unit.MoveToTile(grid.GetTileAt(new Vector2Int(x, y)));
            return unit;
        }

        private EnemyUnit Plain(string name, int hp, int x, int y)
        {
            EnemyUnit unit = CreateUnit<EnemyUnit>("EV2_" + name.Replace(' ', '_'));
            unit.ConfigureStats(name, hp, 12, 4, 2);
            unit.MoveToTile(grid.GetTileAt(new Vector2Int(x, y)));
            return unit;
        }

        private DungeonRoomController Room(string name, string key, params EnemyUnit[] enemies)
        {
            DungeonRoomController room = Track(new GameObject("EV2_Room_" + name)).AddComponent<DungeonRoomController>();
            room.roomLocation = "Swamp";
            room.roomKey = key;
            room.generateGridOnCombat = false;
            foreach (EnemyUnit e in enemies) room.roomEnemies.Add(e.gameObject);
            room.maxEnemiesInFight = Mathf.Max(1, enemies.Length);
            Invoke(room, "Awake");
            return room;
        }

        private TurnManager Begin(DungeonRoomController room, PlayerUnit hero)
        {
            Invoke(room, "Start");
            TurnManager tm = CreateTurnManager();
            room.BeginEncounter(hero);
            Assert.IsTrue(tm.IsCombatActive);
            return tm;
        }

        private static int CountEnemies(TurnManager tm)
        {
            int n = 0;
            foreach (CombatUnit u in tm.ActiveUnits) if (u is EnemyUnit e && e.IsAlive) n++;
            return n;
        }

        private static bool Contains(IReadOnlyList<CombatUnit> units, CombatUnit unit)
        {
            for (int i = 0; i < units.Count; i++) if (units[i] == unit) return true;
            return false;
        }

        private TurnManager CreateTurnManager()
        {
            TurnManager tm = CreateUnit<TurnManager>("EV2_TurnManager");
            SetStaticProperty(typeof(TurnManager), "Instance", tm);
            CreateUnit<AbilityExecutor>("EV2_Executor");
            return tm;
        }

        private TurnManager StartFight(params CombatUnit[] units)
        {
            TurnManager tm = CreateTurnManager();
            tm.StartCombat(new List<CombatUnit>(units));
            return tm;
        }

        private static void SeedSoFirstRollIs(System.Func<int, bool> first)
        {
            for (int seed = 1; seed < 100000; seed++)
            {
                System.Random rng = new System.Random(seed);
                if (first(rng.Next(1, 21)))
                {
                    DiceSystem.SetSeed(seed);
                    return;
                }
            }
            Assert.Fail("No seed found.");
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

        private static void SetStatic(System.Type type, string field, object value)
        {
            FieldInfo f = type.GetField(field, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(f, $"{type.Name}.{field} not found.");
            f.SetValue(null, value);
        }

        private static void SetStaticProperty(System.Type type, string property, object value)
        {
            PropertyInfo p = type.GetProperty(property, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            p?.SetValue(null, value);
        }

        #endregion
    }
}
