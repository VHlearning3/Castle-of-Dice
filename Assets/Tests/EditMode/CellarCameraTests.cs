#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Village cellar camera and size (Vili, 2026-11-30): the camera lost the fight behind walls and pillars,
    /// and the 12 x 12 grid did not fit the 18 x 18 m cellar. The cellar is now 28 x 24 m with a 16 x 14 grid,
    /// and a <see cref="CameraRoomVolume"/> cuts away the near walls and pillars in front of the fighters.
    /// </summary>
    [TestFixture]
    public class CellarCameraTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < created.Count; i++)
            {
                if (created[i] != null) Object.DestroyImmediate(created[i]);
            }
            created.Clear();
        }

        private GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 scale)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            return go;
        }

        /// <summary>A 10 x 10 m room at the origin: north and east walls, a pillar, a low crate and a kept ladder.</summary>
        private CameraRoomVolume MakeRoom(out Renderer north, out Renderer east, out Renderer pillar, out Renderer crate, out Renderer ladder)
        {
            GameObject root = new GameObject("TestRoom");
            created.Add(root);
            north = Cube("North", root.transform, new Vector3(0f, 2.5f, 5f), new Vector3(10f, 5f, 1f)).GetComponent<Renderer>();
            east = Cube("East", root.transform, new Vector3(5f, 2.5f, 0f), new Vector3(1f, 5f, 10f)).GetComponent<Renderer>();
            pillar = Cube("Pillar", root.transform, new Vector3(2f, 2.5f, 0f), new Vector3(1f, 5f, 1f)).GetComponent<Renderer>();
            crate = Cube("Crate", root.transform, new Vector3(0f, 0.3f, -3f), new Vector3(1f, 0.6f, 1f)).GetComponent<Renderer>();
            ladder = Cube("Ladder", root.transform, new Vector3(0f, 2.5f, -4.8f), new Vector3(0.8f, 5f, 0.2f)).GetComponent<Renderer>();

            CameraRoomVolume room = root.AddComponent<CameraRoomVolume>();
            room.Center = new Vector3(0f, 2.5f, 0f);
            room.Size = new Vector3(11f, 5f, 11f);
            room.KeepVisible = new[] { ladder.transform };
            return room;
        }

        private static List<Renderer> Hidden(CameraRoomVolume room, Vector3 camera, Vector3 look)
        {
            var renderers = new List<Renderer>();
            var colliders = new List<Collider>();
            room.CollectHidden(camera, new List<Vector3> { look }, renderers, colliders);
            return renderers;
        }

        [Test]
        public void Room_SortsWallsAndInsidePieces()
        {
            CameraRoomVolume room = MakeRoom(out _, out _, out _, out _, out _);
            room.CountPieces(out int walls, out int inside);
            Assert.AreEqual(2, walls, "North and east walls sit on the room's sides (the ladder is kept).");
            Assert.AreEqual(1, inside, "Only the pillar stands inside; the low crate never blocks the view.");
        }

        [Test]
        public void Camera_OnTheEastSide_HidesEastWallAndPillarInFront()
        {
            CameraRoomVolume room = MakeRoom(out Renderer north, out Renderer east, out Renderer pillar, out _, out Renderer ladder);
            List<Renderer> hidden = Hidden(room, new Vector3(15f, 8f, 0f), new Vector3(0f, 1.2f, 0f));

            CollectionAssert.Contains(hidden, east, "The wall between the camera and the room goes.");
            CollectionAssert.Contains(hidden, pillar, "The pillar in front of the hero goes.");
            CollectionAssert.DoesNotContain(hidden, north, "The far wall stays as a backdrop.");
            CollectionAssert.DoesNotContain(hidden, ladder, "The exit ladder always stays.");
        }

        [Test]
        public void Camera_OnTheSouthSide_KeepsFarWallsAndClearPillar()
        {
            CameraRoomVolume room = MakeRoom(out Renderer north, out Renderer east, out Renderer pillar, out _, out _);
            List<Renderer> hidden = Hidden(room, new Vector3(0f, 8f, -15f), new Vector3(-2f, 1.2f, 0f));

            CollectionAssert.DoesNotContain(hidden, north);
            CollectionAssert.DoesNotContain(hidden, east);
            CollectionAssert.DoesNotContain(hidden, pillar, "A pillar off the line of sight stays.");
        }

        [Test]
        public void Pan_StaysInsideTheRoom()
        {
            CameraRoomVolume room = MakeRoom(out _, out _, out _, out _, out _);
            Assert.IsTrue(room.Contains(new Vector3(1f, 0f, 1f)));
            Assert.IsFalse(room.Contains(new Vector3(30f, 0f, 1f)));
            Assert.AreSame(room, CameraRoomVolume.Containing(new Vector3(1f, 0.1f, -2f)));

            Vector3 clamped = room.ClampFocus(new Vector3(40f, 0f, -40f));
            Assert.LessOrEqual(clamped.x, 5.5f);
            Assert.GreaterOrEqual(clamped.z, -5.5f);
        }

        [Test]
        public void VillageCellar_IsBiggerAndTheGridFitsInside()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Zone_1_VillageAndCellar.unity", OpenSceneMode.Single);
            try
            {
                GameObject cellar = GameObject.Find("Cellar_Chamber");
                Assert.IsNotNull(cellar);
                CameraRoomVolume room = cellar.GetComponent<CameraRoomVolume>();
                Assert.IsNotNull(room, "The cellar has a camera room.");
                Assert.GreaterOrEqual(room.Size.x, 28f);
                Assert.GreaterOrEqual(room.Size.z, 24f);

                room.CountPieces(out int walls, out int inside);
                Assert.GreaterOrEqual(walls, 20, "Planks, beams, posts and walls are cut away by side.");
                Assert.GreaterOrEqual(inside, 4, "The four pillars are cut away when they hide a fighter.");

                DungeonRoomController encounter = cellar.GetComponentInChildren<DungeonRoomController>();
                Assert.AreEqual(16, encounter.gridWidth);
                Assert.AreEqual(14, encounter.gridHeight);
                Rect area = encounter.GetGridArea();
                Assert.GreaterOrEqual(area.width, encounter.gridWidth * encounter.gridTileSize, "The grid fits the floor east-west.");
                Assert.GreaterOrEqual(area.height, encounter.gridHeight * encounter.gridTileSize, "The grid fits the floor north-south.");

                // The floor reaches the walls, and the fight area lies inside the camera room
                Assert.IsTrue(room.Contains(new Vector3(area.xMin + 0.1f, cellar.transform.position.y, area.yMin + 0.1f)));
                Assert.IsTrue(room.Contains(new Vector3(area.xMax - 0.1f, cellar.transform.position.y, area.yMax - 0.1f)));

                Transform spawn = cellar.transform.Find("Cellar_PlayerSpawnPoint");
                Assert.IsTrue(area.Contains(new Vector2(spawn.position.x, spawn.position.z)), "The fight still starts at the ladder.");
                foreach (Transform rat in cellar.transform.Find("Cellar_Enemies"))
                {
                    Assert.IsTrue(area.Contains(new Vector2(rat.position.x, rat.position.z)), rat.name + " is inside the fight area.");
                }
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
#endif
