using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// A fight in a zone built without a combat grid (Blackfen Marsh, Vili 2026-11-29: "the grid does not show and the
    /// game does not go on") makes its own grid in its own scene; a zone that has one keeps using it.
    /// </summary>
    [TestFixture]
    public class RoomCombatGridTests
    {
        private readonly List<Object> spawned = new List<Object>();
        private GridManager registeredBefore;

        [SetUp]
        public void SetUp()
        {
            registeredBefore = GridManager.Instance;
            GridManager.Instance = null;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned) if (o != null) Object.DestroyImmediate(o);
            foreach (GridManager g in Object.FindObjectsByType<GridManager>(FindObjectsSortMode.None))
            {
                if (g.name == DungeonRoomController.RuntimeGridName) Object.DestroyImmediate(g.gameObject);
            }
            spawned.Clear();
            GridManager.Instance = registeredBefore;
        }

        private DungeonRoomController Room()
        {
            var go = new GameObject("Fight_Test");
            spawned.Add(go);
            var room = go.AddComponent<DungeonRoomController>();
            room.generateGridOnCombat = true;
            return room;
        }

        [Test]
        public void ZoneWithoutGrid_RoomMakesOneInItsScene()
        {
            DungeonRoomController room = Room();
            GridManager grid = room.FindOrCreateGrid();
            Assert.IsTrue(grid != null, "The room makes a grid.");
            Assert.AreEqual(DungeonRoomController.RuntimeGridName, grid.name);
            Assert.AreEqual(room.gameObject.scene, grid.gameObject.scene, "The grid unloads with the zone.");
            Assert.AreSame(grid, room.FindOrCreateGrid(), "A second fight in the zone reuses it.");
        }

        [Test]
        public void ZoneWithGrid_RoomUsesIt()
        {
            var gridGo = new GameObject("CombatGrid");
            spawned.Add(gridGo);
            GridManager own = gridGo.AddComponent<GridManager>();
            DungeonRoomController room = Room();
            Assert.AreSame(own, room.FindOrCreateGrid());
        }

        [Test]
        public void DestroyedGridOfTheZoneLeft_IsNotUsed()
        {
            var gridGo = new GameObject("Forest_CombatGrid");
            GridManager old = gridGo.AddComponent<GridManager>();
            GridManager.Instance = old;
            Object.DestroyImmediate(gridGo);
            DungeonRoomController room = Room();
            GridManager grid = room.FindOrCreateGrid();
            Assert.IsTrue(grid != null, "A live grid is found or made.");
            Assert.AreEqual(DungeonRoomController.RuntimeGridName, grid.name);
        }

        [Test]
        public void RoomThatDoesNotGenerateGrids_MakesNone()
        {
            DungeonRoomController room = Room();
            room.generateGridOnCombat = false;
            Assert.IsTrue(room.FindOrCreateGrid() == null);
        }
    }
}
