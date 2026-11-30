#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Party phase 4 (Vili, 2026-11-29): enemies weigh which hero to go after, heroes flank, an area spell warns
    /// about the friends in it, and the party's noisiest / sharpest hero rolls Stealth / Perception.
    /// </summary>
    [TestFixture]
    public class PartyCombatTests
    {
        private readonly List<Object> created = new List<Object>();
        private GridManager grid;
        private PlayerDataSO previousSession;

        [SetUp]
        public void SetUp()
        {
            Party.Clear();
            previousSession = PlayerDataSO.Session;
            PlayerDataSO session = ScriptableObject.CreateInstance<PlayerDataSO>();
            created.Add(session);
            PlayerDataSO.Session = session;

            GameObject gridGo = new GameObject("Test_Grid");
            created.Add(gridGo);
            grid = gridGo.AddComponent<GridManager>();
            GridManager.Instance = grid;
            grid.GenerateGridAt(Vector3.zero, 12, 12, 1.6f);
        }

        [TearDown]
        public void TearDown()
        {
            Party.Clear();
            PlayerDataSO.ClearCompanionData();
            PlayerDataSO.Session = previousSession;
            GridManager.Instance = null;
            for (int i = created.Count - 1; i >= 0; i--)
            {
                if (created[i] != null) Object.DestroyImmediate(created[i]);
            }
            created.Clear();
        }

        private PlayerUnit Hero(string asset, Vector2Int tile, bool companion)
        {
            GameObject go = new GameObject(asset);
            created.Add(go);
            go.AddComponent<StatusEffectController>();
            PlayerUnit hero = go.AddComponent<PlayerUnit>();
            CharacterClassSO cls = AssetDatabase.LoadAssetAtPath<CharacterClassSO>("Assets/Data/" + asset + ".asset");
            Assert.IsNotNull(cls, asset);
            if (companion)
            {
                PlayerDataSO data = PlayerDataSO.CompanionData(cls.ClassType);
                data.SelectedClass = cls;
                hero.MakeCompanion(data);
                hero.InitializeUnit();
            }
            else
            {
                hero.SetCharacterClass(cls);
            }
            hero.MoveToTile(grid.GetTileAt(tile));
            return hero;
        }

        private EnemyUnit Enemy(Vector2Int tile)
        {
            GameObject go = new GameObject("Test_Enemy");
            created.Add(go);
            go.AddComponent<StatusEffectController>();
            EnemyUnit enemy = go.AddComponent<EnemyUnit>();
            enemy.MoveToTile(grid.GetTileAt(tile));
            return enemy;
        }

        [Test]
        public void TargetScore_PrefersNear_Wounded_AndLightlyArmouredHeroes()
        {
            Assert.Less(EnemyUnit.TargetScore(1, 20, 20, 12), EnemyUnit.TargetScore(4, 20, 20, 12), "nearer first");
            Assert.Less(EnemyUnit.TargetScore(2, 5, 20, 12), EnemyUnit.TargetScore(2, 20, 20, 12), "the wounded draw enemies");
            Assert.Less(EnemyUnit.TargetScore(2, 20, 20, 12), EnemyUnit.TargetScore(2, 20, 20, 16), "light armour draws enemies");
            // The random spread can never make a hero two tiles farther away look closer
            Assert.Greater(EnemyUnit.TargetScore(3, 20, 20, 12) - EnemyUnit.TargetScore(1, 20, 20, 12), EnemyUnit.TargetScoreJitter);
        }

        [Test]
        public void Flanking_NeedsAFriendRightAcrossTheEnemy()
        {
            EnemyUnit enemy = Enemy(new Vector2Int(5, 5));
            PlayerUnit roland = Hero("Character_Warrior_SirRoland", new Vector2Int(4, 5), false);
            PlayerUnit sylvaine = Hero("Character_Rogue_Corvo", new Vector2Int(6, 5), true);
            var units = new List<CombatUnit> { roland, sylvaine, enemy };

            Assert.IsTrue(CombatRules.IsFlanking(roland, enemy, units), "Roland and Sylvaine on opposite sides");
            Assert.IsTrue(CombatRules.IsFlanking(sylvaine, enemy, units));

            sylvaine.MoveToTile(grid.GetTileAt(new Vector2Int(6, 6)));
            Assert.IsFalse(CombatRules.IsFlanking(roland, enemy, units), "not straight across");
            sylvaine.MoveToTile(grid.GetTileAt(new Vector2Int(4, 4)));
            Assert.IsFalse(CombatRules.IsFlanking(sylvaine, enemy, units), "diagonal across needs (6, 6)");

            // Diagonal flanking works too, and a ranged hero (not adjacent) never flanks
            sylvaine.MoveToTile(grid.GetTileAt(new Vector2Int(6, 6)));
            Assert.IsTrue(CombatRules.IsFlanking(sylvaine, enemy, new List<CombatUnit> { sylvaine, Hero("Character_Mage_Elira", new Vector2Int(4, 4), true), enemy }));
            Assert.IsFalse(CombatRules.IsFlanking(roland, enemy, new List<CombatUnit> { roland, enemy }), "alone, no flank");
            roland.MoveToTile(grid.GetTileAt(new Vector2Int(2, 5)));
            Assert.IsFalse(CombatRules.IsFlanking(roland, enemy, units), "two tiles away is not melee");

            // Enemies do not flank heroes
            Assert.IsFalse(CombatRules.IsFlanking(enemy, roland, units));
        }

        [Test]
        public void Fireball_Warns_WhenAFriendStandsInTheBlast()
        {
            AbilitySO fireball = AssetDatabase.LoadAssetAtPath<AbilitySO>("Assets/Data/Ability_Mage_Fireball.asset");
            PlayerUnit elisa = Hero("Character_Mage_Elira", new Vector2Int(1, 1), false);
            PlayerUnit roland = Hero("Character_Warrior_SirRoland", new Vector2Int(6, 5), true);
            Enemy(new Vector2Int(5, 5));

            string warning = CombatUIController.AreaAllyWarning(elisa, fireball, new Vector2Int(5, 5));
            StringAssert.Contains("Sir Roland the Brave", warning, "Roland stands next to the target");
            Assert.IsNull(CombatUIController.AreaAllyWarning(elisa, fireball, new Vector2Int(9, 9)), "nobody there");
            Assert.IsNull(CombatUIController.AreaAllyWarning(roland, fireball, new Vector2Int(6, 5)), "the caster is not warned about themself");

            List<PlayerUnit> allies = AbilityExecutor.CollectAlliesInArea3x3(elisa, new Vector2Int(5, 5), grid);
            Assert.AreEqual(new[] { roland }, allies);
        }

        [Test]
        public void Encounter_BringsACompanionLeftUpstairs_BesideTheLeader()
        {
            // Vili 2026-11-30: the cellar hatch moves only the leader and the rats attack at once
            PlayerUnit roland = Hero("Character_Warrior_SirRoland", new Vector2Int(5, 5), false);
            PlayerUnit elisa = Hero("Character_Mage_Elira", new Vector2Int(6, 5), true);
            roland.transform.position = new Vector3(0f, -49.8f, -5f);
            elisa.transform.position = new Vector3(3f, 0f, 20f);

            Assert.IsTrue(DungeonRoomController.BringAlongIfLeftBehind(elisa, roland), "upstairs is another floor");
            Assert.Less(Mathf.Abs(elisa.transform.position.y - roland.transform.position.y), 1f);
            Assert.Less(Vector3.Distance(elisa.transform.position, roland.transform.position), 3f);

            // A companion walking right behind stays where they are
            Vector3 near = roland.transform.position + new Vector3(1.5f, 0f, -1f);
            elisa.transform.position = near;
            Assert.IsFalse(DungeonRoomController.BringAlongIfLeftBehind(elisa, roland));
            Assert.AreEqual(near, elisa.transform.position);

            // Far behind on the same floor counts too
            elisa.transform.position = roland.transform.position + new Vector3(30f, 0f, 0f);
            Assert.IsTrue(DungeonRoomController.BringAlongIfLeftBehind(elisa, roland));
        }

        [Test]
        public void Awareness_TheNoisiestSneaks_TheSharpestKeepsWatch()
        {
            PlayerUnit roland = Hero("Character_Warrior_SirRoland", new Vector2Int(1, 1), false);
            PlayerUnit elisa = Hero("Character_Mage_Elira", new Vector2Int(2, 1), true);
            PlayerUnit sylvaine = Hero("Character_Rogue_Corvo", new Vector2Int(3, 1), true);
            var party = new List<CombatUnit> { roland, elisa, sylvaine };

            PlayerUnit noisy = DungeonRoomController.PickHero(roland, party, HeroSkill.Stealth, lowest: true);
            PlayerUnit sneaky = DungeonRoomController.PickHero(roland, party, HeroSkill.Stealth, lowest: false);
            Assert.AreSame(sylvaine, sneaky, "Sylvaine has Expertise in Stealth");
            Assert.AreNotSame(sylvaine, noisy, "the party is only as quiet as its loudest member");
            Assert.LessOrEqual(HeroAttributes.GetSkillBonus(noisy, HeroSkill.Stealth), HeroAttributes.GetSkillBonus(roland, HeroSkill.Stealth));

            PlayerUnit watch = DungeonRoomController.PickHero(roland, party, HeroSkill.Perception, lowest: false);
            foreach (CombatUnit unit in party)
            {
                Assert.GreaterOrEqual(HeroAttributes.GetSkillBonus(watch, HeroSkill.Perception), HeroAttributes.GetSkillBonus((PlayerUnit)unit, HeroSkill.Perception));
            }

            Assert.AreSame(roland, DungeonRoomController.PickHero(roland, new List<CombatUnit>(), HeroSkill.Stealth, true), "alone, the hero rolls");
        }

        [Test]
        public void HelpRowAction_HasADescription()
        {
            StringAssert.Contains("Help", CombatUIController.RowActionDescription(CombatUIController.RowAction.Help));
            Assert.IsNotNull(CombatUIController.HudIcon("Help"), "Resources/HudIcons/Help.png");
        }
    }
}
#endif
