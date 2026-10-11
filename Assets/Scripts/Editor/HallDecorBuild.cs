using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// The Castle Hall (Zone 5) interior after Vili's floor sketch (2026-10-11):
    /// <list type="bullet">
    /// <item>a carpet from the rune ring to every door in its own colour: black to the Throne Room, purple to the
    /// Library, blue to the Tower stairs and red (as before) to the Courtyard, all woven and evenly tiled;</item>
    /// <item>door pieces on both sides of every door: stone knight statues at the Throne Room, small bookshelves at the
    /// Library, landscape paintings at the Tower stairs and armour stands at the Courtyard;</item>
    /// <item>four corner rooms: a dining hall (south-west, round the old banquet table), a living room at the fireplace
    /// (north-east), an art gallery round the Queen's vault (south-east) and a knights' armoury and trophy corner
    /// (north-west, where the old rest area was);</item>
    /// <item>two skeleton guards and a skeleton archer in plain sight in front of the Throne Room door: walking up to
    /// them starts the fight (room key <see cref="GuardRoomKey"/>, 12x12 grid in front of the door), and the door
    /// stays shut until they have fallen (<see cref="DoorTeleporter"/>'s guard room).</item>
    /// </list>
    /// Everything new lives under one <see cref="RootName"/> root that a rerun replaces. Edits to existing objects are
    /// small and repeatable: the old north and south carpets, the old rest area and one wall torch beside the Tower
    /// stairs are switched off (not deleted), and the Throne Room door gets its guard room.
    /// Props come from BlenderSources/HallDecor_build.py (Assets/Models/HallDecor); carpets, the living-room rug and
    /// the paintings use textures generated here (Assets/Textures/HallDecor).
    /// Batch only (no menu item): -executeMethod CastleOfTheD20.Editor.HallDecorBuild.BatchBuildAndScreenshots
    /// (shots to the HALLDECOR_SHOTS_DIR env var, else Screenshots/HallDecor).
    /// </summary>
    public static class HallDecorBuild
    {
        public const string ScenePath = "Assets/Scenes/Zone_5_CastleHall.unity";
        public const string RootName = "Hall_Decor";
        public const string GuardRoomKey = "HallThroneGuards";

        private const string ModelDir = "Assets/Models/HallDecor";
        private const string MatDir = "Assets/Materials/HallDecor";
        private const string TexDir = "Assets/Textures/HallDecor";
        private const string MeshAsset = ModelDir + "/HallDecor_Meshes.asset";

        /// <summary>The guard fight's grid: 12 x 12 tiles of 1.6 m right in front of the Throne Room door.</summary>
        public static readonly Rect GuardGridArea = new Rect(-9.6f, 19.4f, 19.2f, 19.2f);
        /// <summary>The guard fight's trigger box (x/z): the nave in front of the door, between the pillar rows.</summary>
        public static readonly Rect GuardTriggerArea = new Rect(-13f, 19.5f, 26f, 20f);
        public static readonly Vector3[] GuardSpots = { new Vector3(-2.4f, 0f, 32.6f), new Vector3(2.4f, 0f, 32.6f), new Vector3(0f, 0f, 35.6f) };

        // Carpets: half width, how far they reach (the ring has radius 7.2, doors are at |39.5|)
        private const float CarpetHalf = 3f, CarpetTrim = 0.3f, CarpetStart = 7.2f, CarpetEnd = 38f;
        private const float CarpetY = 0.022f, CarpetTile = 2f;

        /// <summary>
        /// Furniture scale: the Blender pieces are built at real size, the game's people stand about 1.4 times taller
        /// (heroes and villagers reach 2.5-2.7 m), so chairs, tables and racks are scaled to match them.
        /// </summary>
        private const float S = 1.4f, StatueScale = 1.6f, PaintScale = 1.25f;

        private static Material carpetRed, carpetBlack, carpetPurple, carpetBlue, carpetTrimGold, carpetTrimSilver, rugMat, lightCanvas;
        private static readonly List<Material> landscapes = new List<Material>();
        private static readonly List<Material> portraits = new List<Material>();
        private static readonly List<Mesh> meshes = new List<Mesh>();
        private static Transform root;

        #region Entry points

        public static void BatchBuildAndScreenshots()
        {
            Build();
            string dir = System.Environment.GetEnvironmentVariable("HALLDECOR_SHOTS_DIR");
            Screenshots(string.IsNullOrEmpty(dir) ? "Screenshots/HallDecor" : dir, "after");
        }

        public static void BatchScreenshotsOnly()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            string dir = System.Environment.GetEnvironmentVariable("HALLDECOR_SHOTS_DIR");
            Screenshots(string.IsNullOrEmpty(dir) ? "Screenshots/HallDecor" : dir, System.Environment.GetEnvironmentVariable("HALLDECOR_TAG") ?? "after");
        }

        public static void Build()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == RootName) Object.DestroyImmediate(go);
            }
            meshes.Clear();
            EnsureFolder(MatDir);
            EnsureFolder(TexDir);
            BuildTextures();
            BuildMaterials();
            ImportModels();

            root = new GameObject(RootName).transform;
            BuildCarpets();
            BuildDoorPieces();
            BuildDiningHall();
            BuildLivingRoom();
            BuildGallery();
            BuildArmoury();
            DungeonRoomController guards = BuildGuards();
            BuildMimic(scene);
            SaveMeshes();
            EditExistingObjects(guards);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[HallDecorBuild] Built " + meshes.Count + " meshes under " + RootName + ".");
        }

        #endregion

        #region Carpets

        private static void BuildCarpets()
        {
            Transform g = Group("Carpets", root);
            // Towards the Throne Room (north, black), the Courtyard (south, red), the Library (west, purple), the Tower (east, blue)
            Runner(g, "Carpet_ThroneRoom", Vector3.forward, carpetBlack, carpetTrimSilver);
            Runner(g, "Carpet_Courtyard", Vector3.back, carpetRed, carpetTrimGold);
            Runner(g, "Carpet_Library", Vector3.left, carpetPurple, carpetTrimGold);
            Runner(g, "Carpet_Tower", Vector3.right, carpetBlue, carpetTrimSilver);
        }

        /// <summary>A runner from the rune ring to the door in <paramref name="dir"/>: woven cloth, a trim band down each edge.</summary>
        private static void Runner(Transform parent, string name, Vector3 dir, Material cloth, Material trim)
        {
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            var mb = new MeshBuild(2).Tile(0, new Vector2(CarpetTile, CarpetTile)).Tile(1, new Vector2(1f, 1f));
            Vector3 a = dir * CarpetStart, b = dir * CarpetEnd;
            float inner = CarpetHalf - CarpetTrim;
            // cloth top and the low edge all round
            mb.Quad(0, a - side * inner + Vector3.up * CarpetY, b - side * inner + Vector3.up * CarpetY, b + side * inner + Vector3.up * CarpetY, a + side * inner + Vector3.up * CarpetY, Vector3.up);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 o0 = side * (s * inner), o1 = side * (s * CarpetHalf);
                mb.Quad(1, a + o0 + Vector3.up * (CarpetY + 0.002f), b + o0 + Vector3.up * (CarpetY + 0.002f), b + o1 + Vector3.up * (CarpetY + 0.002f), a + o1 + Vector3.up * (CarpetY + 0.002f), Vector3.up);
                mb.Quad(1, a + o1, b + o1, b + o1 + Vector3.up * (CarpetY + 0.002f), a + o1 + Vector3.up * (CarpetY + 0.002f), side * s);
            }
            foreach (Vector3 end in new[] { a, b })
            {
                Vector3 outward = end == a ? -dir : dir;
                mb.Quad(1, end - side * CarpetHalf, end + side * CarpetHalf, end + side * CarpetHalf + Vector3.up * (CarpetY + 0.002f), end - side * CarpetHalf + Vector3.up * (CarpetY + 0.002f), outward);
                // a trim band across each end
                Vector3 inw = -outward * 0.3f;
                mb.Quad(1, end - side * inner + Vector3.up * (CarpetY + 0.002f), end + side * inner + Vector3.up * (CarpetY + 0.002f), end + side * inner + inw + Vector3.up * (CarpetY + 0.002f), end - side * inner + inw + Vector3.up * (CarpetY + 0.002f), Vector3.up);
            }
            GameObject go = Piece(name, parent, (a + b) * 0.5f, 0f, mb, cloth, trim);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        #endregion

        #region Door pieces

        private static void BuildDoorPieces()
        {
            Transform g = Group("Door_Pieces", root);
            // Throne Room (north wall): stone knight statues looking down the black carpet
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject statue = PlaceModel("HD_Statue_Knight", g, new Vector3(s * 6.7f, 0f, 37.5f), 0f, StatueScale);
                statue.name = s < 0 ? "Statue_Knight_W" : "Statue_Knight_E";
                Blocker(statue);
            }
            Light(g, "Statue_Light", new Vector3(0f, 7f, 34.5f), new Color(1f, 0.85f, 0.7f), 1.3f, 15f);

            // Library (west wall): small bookshelves, backs against the wall fill (inner face x -38.8)
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject shelf = PlaceModel("HD_Bookshelf_Small", g, new Vector3(-38.45f, 0f, s * 6.5f), -90f, S);
                shelf.name = s < 0 ? "Bookshelf_S" : "Bookshelf_N";
                Blocker(shelf);
            }

            // Tower stairs (east wall): two landscapes on the wall fills (inner face x 38.8, 4 m wide)
            for (int s = -1; s <= 1; s += 2)
            {
                Painting(g, s < 0 ? "Painting_Tower_S" : "Painting_Tower_N", "HD_Frame_Land", new Vector3(38.78f, 4.3f, s * 6.5f), 90f, 1.15f,
                    landscapes[s < 0 ? 0 : 1], 2.4f, 1.6f, Full);
            }
            Light(g, "Tower_Paintings_Light", new Vector3(34.5f, 6f, 0f), new Color(1f, 0.88f, 0.72f), 1.1f, 13f);

            // Courtyard (south wall): armour stands either side of the door
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject stand = PlaceModel("HD_Armor_Stand", g, new Vector3(s * 6.7f, 0f, -38.1f), 180f, S);
                stand.name = s < 0 ? "Armor_Stand_W" : "Armor_Stand_E";
                Blocker(stand);
            }
        }

        #endregion

        #region Dining hall (south-west)

        private static void BuildDiningHall()
        {
            Transform g = Group("Dining_Hall", root);
            // The old banquet table (x -35..-22, z -18) keeps its benches; high chairs at both ends
            Chair(g, new Vector3(-35.8f, 0f, -18f), -90f);
            Chair(g, new Vector3(-21.2f, 0f, -18f), 90f);

            // A second long table (11.2 x 2.8 m) with high-backed chairs, a white runner and a feast
            Vector3 tb = new Vector3(-28.5f, 0f, -29f);
            float top = 0.95f * S + 0.015f;
            Blocker(PlaceModel("HD_Long_Table", g, tb, 0f, S));
            for (int i = 0; i < 5; i++)
            {
                float x = tb.x - 4f + i * 2f;
                Chair(g, new Vector3(x, 0f, tb.z + 1.95f), 180f);
                Chair(g, new Vector3(x, 0f, tb.z - 1.95f), 0f);
                Setting(g, new Vector3(x, top, tb.z + 0.9f), 180f);
                Setting(g, new Vector3(x, top, tb.z - 0.9f), 0f);
            }
            Chair(g, new Vector3(tb.x - 6.3f, 0f, tb.z), -90f);
            Chair(g, new Vector3(tb.x + 6.3f, 0f, tb.z), 90f);
            PlaceModel("HD_Feast", g, new Vector3(tb.x - 2.8f, top, tb.z), 0f, S);
            PlaceModel("HD_Feast", g, new Vector3(tb.x + 2.8f, top, tb.z), 180f, S);

            // Sideboards against the south and west walls with paintings above, standing candelabra round the tables
            foreach (float x in new[] { -32f, -22f })
            {
                Blocker(PlaceModel("HD_Sideboard", g, new Vector3(x, 0f, -38.53f), 180f, S));
            }
            Blocker(PlaceModel("HD_Sideboard", g, new Vector3(-38.53f, 0f, -25f), -90f, S));
            Painting(g, "Painting_Dining_1", "HD_Frame_Land", new Vector3(-32f, 5.3f, -38.98f), 180f, PaintScale, landscapes[4], 2.4f, 1.6f, Full);
            Painting(g, "Painting_Dining_2", "HD_Frame_Land", new Vector3(-22f, 5.3f, -38.98f), 180f, PaintScale, landscapes[2], 2.4f, 1.6f, Full);
            foreach (Vector3 p in new[] { new Vector3(-36.4f, 0f, -23.6f), new Vector3(-20.6f, 0f, -23.6f), new Vector3(-36.4f, 0f, -34.4f), new Vector3(-20.6f, 0f, -34.4f) })
            {
                Blocker(PlaceThroneModel("Candelabra", g, p, 0f, 1.25f));
                Light(g, "Candelabra_Light", p + Vector3.up * 3.6f, new Color(1f, 0.72f, 0.42f), 1.3f, 10f);
            }
            Light(g, "Dining_Light", new Vector3(-28.5f, 7f, -24f), new Color(1f, 0.8f, 0.55f), 1.4f, 20f);
        }

        private static void Chair(Transform g, Vector3 at, float yaw) => Blocker(PlaceModel("HD_Dining_Chair", g, at, yaw, S));

        private static void Setting(Transform g, Vector3 at, float yaw) => PlaceModel("HD_Place_Setting", g, at, yaw, S);

        #endregion

        #region Living room (north-east, at the fireplace)

        private static void BuildLivingRoom()
        {
            Transform g = Group("Living_Room", root);
            Vector3 c = new Vector3(28.4f, 0f, 24f);   // in front of the fireplace (x 35.9..39, z 19..29)
            Rug(g, "Living_Rug", c, 9f, 9f, rugMat);
            Blocker(PlaceModel("HD_Sofa", g, new Vector3(c.x - 3.4f, 0f, c.z), -90f, S));
            foreach (float dz in new[] { -2.9f, 2.9f })
            {
                Vector3 p = new Vector3(c.x - 3.4f, 0f, c.z + dz);
                Blocker(PlaceModel("HD_Side_Table", g, p, 0f, S));
                Light(g, "SideTable_Light", p + Vector3.up * 1.7f, new Color(1f, 0.72f, 0.42f), 0.9f, 7f);
            }
            Blocker(PlaceModel("HD_Coffee_Table", g, new Vector3(c.x - 0.4f, 0f, c.z), -90f, S));
            Vector3 fire = new Vector3(36f, 0f, 24f);
            foreach (Vector3 p in new[] { new Vector3(c.x + 2.2f, 0f, c.z - 3.6f), new Vector3(c.x + 2.2f, 0f, c.z + 3.6f) })
            {
                Blocker(PlaceModel("HD_Armchair", g, p, YawFacing(p, Vector3.Lerp(fire, c, 0.55f)), S));
            }
            // Bookshelves and a painting on the north wall, plants by the hearth
            foreach (float x in new[] { 19.8f, 22.6f, 25.4f })
            {
                Blocker(PlaceModel("HD_Bookshelf_Small", g, new Vector3(x, 0f, 38.6f), 0f, S));
            }
            Painting(g, "Painting_Living", "HD_Frame_Land", new Vector3(22.6f, 6.2f, 38.98f), 0f, PaintScale, landscapes[3], 2.4f, 1.6f, Full);
            foreach (Vector3 p in new[] { new Vector3(34.4f, 0f, 30.8f), new Vector3(34.4f, 0f, 17.2f) })
            {
                GameObject plant = PlaceProp(g, "Assets/PREFABS/Plant.prefab", p, 0f, 2f);
                if (plant != null) Blocker(plant);
            }
            Light(g, "Living_Light", new Vector3(28f, 6f, 24f), new Color(1f, 0.75f, 0.5f), 1.5f, 16f);
        }

        #endregion

        #region Art gallery (south-east, round the Queen's vault)

        private static void BuildGallery()
        {
            Transform g = Group("Art_Gallery", root);
            // South wall: two landscapes behind a velvet rope
            Painting(g, "Painting_Gallery_S1", "HD_Frame_Land", new Vector3(17.6f, 4.3f, -38.98f), 180f, PaintScale, landscapes[5], 2.4f, 1.6f, Full);
            Painting(g, "Painting_Gallery_S2", "HD_Frame_Land", new Vector3(23.4f, 4.3f, -38.98f), 180f, PaintScale, landscapes[0], 2.4f, 1.6f, Full);
            RopeLine(g, new Vector3(15.4f, 0f, -37.0f), new Vector3(26.2f, 0f, -37.0f), 4);
            // East wall (north of the vault): three paintings behind a rope
            Painting(g, "Painting_Gallery_E1", "HD_Frame_Land", new Vector3(38.98f, 4.3f, -13.4f), 90f, PaintScale, landscapes[6], 2.4f, 1.6f, Full);
            Painting(g, "Painting_Gallery_E2", "HD_Frame_Land", new Vector3(38.98f, 4.3f, -18.8f), 90f, PaintScale, landscapes[4], 2.4f, 1.6f, Full);
            Painting(g, "Painting_Gallery_E3", "HD_Frame_Land", new Vector3(38.98f, 4.3f, -24.2f), 90f, PaintScale, landscapes[3], 2.4f, 1.6f, Full);
            RopeLine(g, new Vector3(37.0f, 0f, -11.4f), new Vector3(37.0f, 0f, -26.2f), 5);

            // A free-standing panel: the castle's old masters on its south face, a landscape on the north face
            Vector3 panel = new Vector3(24.4f, 0f, -19.6f);
            Blocker(PlaceModel("HD_Gallery_Panel", g, panel, 0f, S));
            float face = 0.12f * S + 0.005f;
            for (int i = 0; i < 2; i++)
            {
                float x = panel.x + (i == 0 ? -1.35f : 1.35f);
                Painting(g, "Portrait_" + i, "HD_Frame_Tall", new Vector3(x, 2.6f, panel.z - face), 0f, PaintScale, portraits[i], 1.3f, 1.7f, Crop(portraits[i], 1.3f / 1.7f));
            }
            Painting(g, "Painting_Panel_N", "HD_Frame_Land", new Vector3(panel.x, 2.6f, panel.z + face), 180f, PaintScale, landscapes[7], 2.4f, 1.6f, Full);

            // Busts on pedestals, a marble knight in the middle, benches to sit and look, plants in the corners
            foreach (Vector3 p in new[] { new Vector3(15.6f, 0f, -14.2f), new Vector3(15.6f, 0f, -25.4f), new Vector3(31.2f, 0f, -12.4f) })
            {
                Blocker(PlaceModel("HD_Bust_Pedestal", g, p, YawFacing(p, new Vector3(24f, 0f, -24f)), S));
            }
            GameObject marble = PlaceModel("HD_Statue_Knight", g, new Vector3(23.4f, 0f, -28.4f), 0f, 1.3f);
            marble.name = "Statue_Marble";
            foreach (MeshRenderer r in marble.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = LoadMat("M_HD_Marble");
                r.sharedMaterials = mats;
            }
            Blocker(marble);
            Blocker(PlaceModel("HD_Gallery_Bench", g, new Vector3(23.4f, 0f, -33.8f), 0f, S));
            Blocker(PlaceModel("HD_Gallery_Bench", g, new Vector3(32.2f, 0f, -18.8f), 90f, S));
            foreach (Vector3 p in new[] { new Vector3(14.6f, 0f, -37.6f), new Vector3(28.2f, 0f, -37.6f) })
            {
                GameObject plant = PlaceProp(g, "Assets/PREFABS/Plant.prefab", p, 0f, 2f);
                if (plant != null) Blocker(plant);
            }
            Light(g, "Gallery_Light_S", new Vector3(21f, 7f, -33f), new Color(1f, 0.92f, 0.8f), 1.4f, 15f);
            Light(g, "Gallery_Light_E", new Vector3(33.5f, 7f, -18.8f), new Color(1f, 0.92f, 0.8f), 1.4f, 15f);
            Light(g, "Gallery_Light_Panel", new Vector3(24.4f, 6f, -24f), new Color(1f, 0.92f, 0.8f), 1.0f, 10f);
        }

        /// <summary>Brass posts from a to b with sagging red ropes between them.</summary>
        private static void RopeLine(Transform g, Vector3 a, Vector3 b, int spans)
        {
            Vector3 step = (b - a) / spans;
            Vector3 d = step.normalized;
            // Blender +X turns to (cos yaw, 0, -sin yaw): point it along the line
            float yaw = Mathf.Atan2(-d.z, d.x) * Mathf.Rad2Deg;
            for (int i = 0; i <= spans; i++)
            {
                Blocker(PlaceModel("HD_Stanchion_Post", g, a + step * i, 0f, S));
                if (i == spans) continue;
                // The rope model runs from x 0 to x 1 (Blender): stretch it to the span along its own length only
                GameObject rope = PlaceModel("HD_Stanchion_Rope", g, a + step * i, yaw, S);
                ScaleAlongWorld(rope.transform, d, step.magnitude / S);
            }
        }

        #endregion

        #region Armoury and trophy corner (north-west)

        private static void BuildArmoury()
        {
            Transform g = Group("Armoury", root);
            // North wall: two weapon racks, a shield over each, a stag between them and two boars
            foreach (float x in new[] { -32.6f, -21.6f })
            {
                Blocker(PlaceModel("HD_Weapon_Rack", g, new Vector3(x, 0f, 38.86f), 0f, S));
                PlaceModel("HD_Shield_Plaque", g, new Vector3(x, 6.6f, 38.98f), 0f, S);
            }
            PlaceModel("HD_Trophy_Stag", g, new Vector3(-27.4f, 6.8f, 38.98f), 0f, 1.9f);
            PlaceModel("HD_Trophy_Boar", g, new Vector3(-17.0f, 6.4f, 38.98f), 0f, 1.8f);
            PlaceModel("HD_Trophy_Boar", g, new Vector3(-37.0f, 6.4f, 38.98f), 0f, 1.8f);

            // West wall between the windows: two dragon banners over armour stands, a shield in the corner
            foreach (float z in new[] { 19.4f, 24.6f })
            {
                PlaceThroneModel("Banner_Dragon", g, new Vector3(-38.8f, 8.6f, z), -90f, 1f);
                Blocker(PlaceModel("HD_Armor_Stand", g, new Vector3(-38.25f, 0f, z), -90f, S));
            }
            PlaceModel("HD_Shield_Plaque", g, new Vector3(-38.98f, 6.4f, 36.4f), -90f, S);

            // Training floor: two dummies facing the nave, barrels of spears in the corners
            foreach (Vector3 p in new[] { new Vector3(-28.4f, 0f, 27.4f), new Vector3(-22.6f, 0f, 24.2f) })
            {
                Blocker(PlaceModel("HD_Training_Dummy", g, p, YawFacing(p, new Vector3(-12f, 0f, 12f)), S));
            }
            Blocker(PlaceModel("HD_Barrel_Weapons", g, new Vector3(-37.2f, 0f, 37.6f), 30f, S));
            Blocker(PlaceModel("HD_Barrel_Weapons", g, new Vector3(-17.4f, 0f, 37.8f), -20f, S));
            Blocker(PlaceModel("HD_Barrel_Weapons", g, new Vector3(-37.6f, 0f, 22.0f), 75f, 1.2f));
            Light(g, "Armoury_Light", new Vector3(-27f, 7f, 30f), new Color(1f, 0.8f, 0.6f), 1.6f, 18f);
            Light(g, "Armoury_Light_W", new Vector3(-34f, 6f, 22f), new Color(1f, 0.8f, 0.6f), 1.0f, 10f);
        }

        #endregion

        #region Throne Room guards

        private static DungeonRoomController BuildGuards()
        {
            Transform enc = Group("Throne_Guards", root);
            Vector3 centre = new Vector3(GuardGridArea.center.x, 0f, GuardGridArea.center.y);

            var gridPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/CombatGrid.prefab");
            var grid = (GameObject)PrefabUtility.InstantiatePrefab(gridPrefab, enc);
            grid.name = "CombatGrid_ThroneGuards";
            grid.transform.position = centre + Vector3.up * 0.05f;

            var guard = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/Enemies/Enemy_SkeletonGuard.prefab");
            var archer = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/Enemies/Enemy_SkeletonArcher.prefab");
            var enemies = new List<GameObject>
            {
                Enemy(enc, guard, "ThroneGuard_Skeleton_W", GuardSpots[0]),
                Enemy(enc, guard, "ThroneGuard_Skeleton_E", GuardSpots[1]),
                Enemy(enc, archer, "ThroneGuard_Archer", GuardSpots[2]),
            };

            var trig = new GameObject("ThroneGuards_Trigger");
            trig.transform.SetParent(enc, false);
            trig.transform.position = new Vector3(GuardTriggerArea.center.x, 3f, GuardTriggerArea.center.y);
            var box = trig.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(GuardTriggerArea.width, 6f, GuardTriggerArea.height);
            var room = trig.AddComponent<DungeonRoomController>();
            room.roomLocation = "CastleHall";
            room.roomKey = GuardRoomKey;
            room.roomEnemies = enemies;
            room.exitBarriers = new List<GameObject>();
            room.showEnemiesBeforeFight = true;
            room.maxEnemiesInFight = 3;
            room.generateGridOnCombat = true;
            room.gridWidth = 12;
            room.gridHeight = 12;
            room.gridTileSize = 1.6f;
            room.fitGridAroundPlayer = true;
            room.gridAreaXZ = GuardGridArea;
            room.gridCenterOffset = Vector3.zero;
            EditorUtility.SetDirty(room);
            return room;
        }

        private static GameObject Enemy(Transform parent, GameObject prefab, string name, Vector3 at)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            // The enemy root stands 1.5 m up (its model hangs 1.5 m below); they look down the carpet, south
            go.transform.SetPositionAndRotation(at + Vector3.up * 1.5f, Quaternion.Euler(0f, 180f, 0f));
            go.SetActive(false);
            return go;
        }

        #endregion

        #region Mimic in the armoury

        public const string MimicRoomKey = "HallMimic";
        /// <summary>The mimic hides among the armoury's chests and barrels, against the west wall.</summary>
        public static readonly Vector3 MimicSpot = new Vector3(-34.6f, 0f, 30.2f);
        /// <summary>Its fight stays inside the armoury corner (12 x 12 tiles of 1.6 m).</summary>
        public static readonly Rect MimicGridArea = new Rect(-38.6f, 19.4f, 19.2f, 19.2f);

        /// <summary>
        /// A copy of the Tower's mimic (disguise chest, its guardian room and the mimic itself) hidden in the armoury.
        /// Opening the chest starts the fight; once beaten it stays gone (room key <see cref="MimicRoomKey"/>).
        /// </summary>
        private static void BuildMimic(Scene hall)
        {
            Transform g = Group("Hall_Mimic", root);
            Scene tower = EditorSceneManager.OpenScene("Assets/Scenes/Zone_6_Tower.unity", OpenSceneMode.Additive);
            MimicChest source = null;
            foreach (GameObject go in tower.GetRootGameObjects())
            {
                source = go.GetComponentInChildren<MimicChest>(true);
                if (source != null) break;
            }
            if (source == null || source.GuardianRoom == null || source.GuardianRoom.roomEnemies.Count == 0)
            {
                Debug.LogError("[HallDecorBuild] No mimic in the Tower to copy.");
                EditorSceneManager.CloseScene(tower, true);
                return;
            }
            Transform srcChest = source.transform, srcRoom = source.GuardianRoom.transform;
            GameObject srcEnemy = source.GuardianRoom.roomEnemies[0];
            Quaternion turn = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Inverse(Quaternion.Euler(0f, srcChest.eulerAngles.y, 0f));   // the lid faces the room (east)
            Vector3 Offset(Transform t) => turn * (t.position - srcChest.position);

            GameObject chest = Object.Instantiate(srcChest.gameObject, g);
            chest.name = "Mimic_Disguise";
            chest.transform.SetPositionAndRotation(MimicSpot + Vector3.up * srcChest.position.y, turn * srcChest.rotation);

            GameObject roomGo = new GameObject("Mimic_Room");
            roomGo.transform.SetParent(g, false);
            roomGo.transform.SetPositionAndRotation(MimicSpot + Offset(srcRoom) + Vector3.up * (srcRoom.position.y - MimicSpot.y), srcRoom.rotation);
            var srcBox = srcRoom.GetComponent<BoxCollider>();
            var box = roomGo.AddComponent<BoxCollider>();
            if (srcBox != null) EditorUtility.CopySerialized(srcBox, box);
            box.isTrigger = true;
            var room = roomGo.AddComponent<DungeonRoomController>();
            EditorUtility.CopySerialized(source.GuardianRoom, room);

            GameObject enemy = Object.Instantiate(srcEnemy, g);
            enemy.name = "Hall_Mimic";
            Vector3 eo = Offset(srcEnemy.transform);
            enemy.transform.SetPositionAndRotation(new Vector3(MimicSpot.x + eo.x, srcEnemy.transform.position.y, MimicSpot.z + eo.z), turn * srcEnemy.transform.rotation);
            enemy.SetActive(false);
            EditorSceneManager.CloseScene(tower, true);
            SceneManager.SetActiveScene(hall);

            var gridPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/CombatGrid.prefab");
            var grid = (GameObject)PrefabUtility.InstantiatePrefab(gridPrefab, g);
            grid.name = "CombatGrid_Mimic";
            grid.transform.position = new Vector3(MimicGridArea.center.x, 0.05f, MimicGridArea.center.y);

            room.roomLocation = "CastleHall";
            room.roomKey = MimicRoomKey;
            room.bossIdentifier = string.Empty;
            room.roomEnemies = new List<GameObject> { enemy };
            room.exitBarriers = new List<GameObject>();
            room.secretPassageOrChest = null;
            room.bossDialogueNpc = null;
            room.showEnemiesBeforeFight = false;
            room.gridAreaXZ = MimicGridArea;
            EditorUtility.SetDirty(room);

            var mimic = chest.GetComponent<MimicChest>();
            var so = new SerializedObject(mimic);
            so.FindProperty("guardianRoom").objectReferenceValue = room;
            so.FindProperty("propChest").objectReferenceValue = chest;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion

        #region Existing objects

        private static void EditExistingObjects(DungeonRoomController guards)
        {
            // The new runners replace the old flat red carpets; the armoury replaces the old rest area
            SetActive("Zone_Dressing/Red_Carpet/Carpet_North", false);
            SetActive("Zone_Dressing/Red_Carpet/Carpet_South", false);
            SetActive("Zone_Dressing/Rest_Area", false);
            // The wall torch beside the Tower stairs (z 6) sat where the north landscape hangs
            Transform torches = FindPath("Zone_Dressing/Torches");
            if (torches != null)
            {
                foreach (Transform t in torches)
                {
                    if (t.name == "Wall_Torch_E" && Mathf.Abs(t.position.z - 6f) < 0.5f) t.gameObject.SetActive(false);
                }
            }

            // The Throne Room door stays shut while the guards stand
            Transform trigger = FindPath("Door_Hall_ThroneRoom/Door_Hall_ThroneRoom_Trigger");
            DoorTeleporter door = trigger != null ? trigger.GetComponent<DoorTeleporter>() : null;
            if (door == null) { Debug.LogError("[HallDecorBuild] No Throne Room door teleporter."); return; }
            var so = new SerializedObject(door);
            so.FindProperty("guardRoom").objectReferenceValue = guards;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetActive(string path, bool active)
        {
            Transform t = FindPath(path);
            if (t != null) t.gameObject.SetActive(active);
            else Debug.LogWarning("[HallDecorBuild] Not found: " + path);
        }

        private static Transform FindPath(string path)
        {
            string[] parts = path.Split('/');
            foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name != parts[0]) continue;
                Transform t = go.transform;
                for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
                if (t != null) return t;
            }
            return null;
        }

        #endregion

        #region Paintings and rugs

        private static readonly Rect Full = new Rect(0f, 0f, 1f, 1f);

        /// <summary>The middle of a square picture cropped to the canvas aspect (width / height), so it is never stretched.</summary>
        private static Rect Crop(Material m, float aspect)
        {
            Texture t = m.GetTexture("_BaseMap");
            float texAspect = t != null ? (float)t.width / t.height : 1f;
            if (aspect < texAspect)
            {
                float w = aspect / texAspect;
                return new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            float h = texAspect / aspect;
            return new Rect(0f, (1f - h) * 0.5f, 1f, h);
        }

        /// <summary>A frame model hung with its back on a wall plane, and its canvas: a quad with the picture.</summary>
        private static void Painting(Transform parent, string name, string frameModel, Vector3 at, float yaw, float scale, Material picture, float w, float h, Rect uv)
        {
            GameObject frame = PlaceModel(frameModel, parent, at, yaw, scale);
            frame.name = name;
            Vector3 front = Front(yaw);
            Vector3 right = Vector3.Cross(Vector3.up, -front);
            Vector3 c = at + front * (0.03f * scale);
            var mesh = new Mesh { name = "HD_Canvas_" + name };
            Vector3 hr = right * (w * scale * 0.5f), hu = Vector3.up * (h * scale * 0.5f);
            var go = new GameObject(name + "_Canvas");
            go.transform.SetParent(frame.transform.parent, false);
            go.transform.position = c;
            go.isStatic = true;
            mesh.vertices = new[] { -hr - hu, hr - hu, hr + hu, -hr + hu };
            mesh.normals = new[] { front, front, front, front };
            mesh.uv = new[] { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax) };
            // Bottom-left, top-right, bottom-right runs clockwise seen from the front: Unity's front face
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = picture;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A flat rug whose picture covers it exactly once (the texture has the rug's own proportions).</summary>
        private static void Rug(Transform parent, string name, Vector3 centre, float w, float d, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            go.isStatic = true;
            float hw = w * 0.5f, hd = d * 0.5f, y = 0.028f;
            var mesh = new Mesh { name = "HD_" + name };
            mesh.vertices = new[]
            {
                new Vector3(-hw, y, -hd), new Vector3(hw, y, -hd), new Vector3(hw, y, hd), new Vector3(-hw, y, hd),
                new Vector3(-hw, 0f, -hd), new Vector3(hw, 0f, -hd), new Vector3(hw, 0f, hd), new Vector3(-hw, 0f, hd),
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0.002f), new Vector2(1f, 0.002f), new Vector2(1f, 0.998f), new Vector2(0f, 0.998f),
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 1, 5, 4, 0, 1, 5, 2, 6, 5, 1, 2, 6, 3, 7, 6, 2, 3, 7, 0, 4, 7, 3, 0 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        #endregion

        #region Textures

        private const int WeaveSize = 512, RugSize = 1024, PaintW = 768, PaintH = 512;
        private static readonly string[] LandscapeNames = { "AlpineDawn", "OakhavenHills", "SeaCliffs", "WinterMoon", "AutumnValley", "NightPeaks", "AlpineNoon", "GoldenHills" };

        private static void BuildTextures()
        {
            SaveTexture(TexDir + "/HD_Carpet_Weave.png", WeaveSize, WeaveSize, (u, v) => Weave(u, v, true), true);
            SaveTexture(TexDir + "/HD_Carpet_Trim.png", 256, 256, (u, v) => Weave(u, v, false), true);
            SaveTexture(TexDir + "/HD_Rug_Living.png", RugSize, RugSize, RugPixel, false);
            for (int i = 0; i < LandscapeNames.Length; i++)
            {
                int kind = i;
                SaveTexture(TexDir + "/HD_Landscape_" + LandscapeNames[i] + ".png", PaintW, PaintH, (u, v) => Landscape(kind, u, v), false);
            }
        }

        private static void SaveTexture(string path, int w, int h, System.Func<float, float, Color> pixel, bool repeat)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++) px[y * w + x] = pixel((x + 0.5f) / w, (y + 0.5f) / h);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 8;
            importer.sRGBTexture = true;
            importer.SaveAndReimport();
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Value noise on a torus of <paramref name="cells"/> cells: tiles seamlessly across u and v.</summary>
        private static float TileNoise(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int Wrap(int i) => ((i % cells) + cells) % cells;
            float a = Hash(Wrap(x0), Wrap(y0), seed), b = Hash(Wrap(x0 + 1), Wrap(y0), seed);
            float c = Hash(Wrap(x0), Wrap(y0 + 1), seed), d = Hash(Wrap(x0 + 1), Wrap(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>
        /// Woven cloth, near white (the material tints it): an over-under weave of 96 threads per tile and, for the
        /// cloth, a damask diamond lattice two motifs across. Tiles seamlessly; one tile = <see cref="CarpetTile"/> m.
        /// </summary>
        private static Color Weave(float u, float v, bool motif)
        {
            const int threads = 96;
            float tu = u * threads, tv = v * threads;
            bool warpOver = ((Mathf.FloorToInt(tu) + Mathf.FloorToInt(tv)) & 1) == 0;
            float across = warpOver ? Mathf.Sin(Mathf.PI * (tu - Mathf.Floor(tu))) : Mathf.Sin(Mathf.PI * (tv - Mathf.Floor(tv)));
            float shade = 0.86f + 0.06f * across;
            shade += (TileNoise(u, v, 32, 11) - 0.5f) * 0.08f + (TileNoise(u, v, 128, 12) - 0.5f) * 0.05f;
            if (motif)
            {
                // diamond lattice, period half a tile (1 m)
                float fu = u * 2f - Mathf.Floor(u * 2f) - 0.5f, fv = v * 2f - Mathf.Floor(v * 2f) - 0.5f;
                float d = Mathf.Abs(fu) + Mathf.Abs(fv);
                if (Mathf.Abs(d - 0.42f) < 0.025f) shade *= 0.72f;
                else if (Mathf.Abs(d - 0.36f) < 0.012f) shade *= 1.12f;
                if (d < 0.16f) shade *= 0.82f + 0.18f * Mathf.Clamp01(Mathf.Abs(d - 0.08f) / 0.04f);
                // four-petal rosette where the lattice lines meet
                float gu = u * 2f + 0.5f, gv = v * 2f + 0.5f;
                float qu = gu - Mathf.Floor(gu) - 0.5f, qv = gv - Mathf.Floor(gv) - 0.5f;
                float r = Mathf.Sqrt(qu * qu + qv * qv), ang = Mathf.Atan2(qv, qu);
                if (r < 0.06f + 0.025f * Mathf.Cos(ang * 4f)) shade *= 1.14f;
            }
            else
            {
                // trim: a running band of small chevrons
                float c = Mathf.Abs((u * 8f) % 1f - 0.5f);
                if (Mathf.Abs(((v * 8f + c) % 1f) - 0.5f) < 0.08f) shade *= 0.82f;
            }
            shade = Mathf.Clamp01(shade);
            return new Color(shade, shade, shade);
        }

        /// <summary>The living-room rug: a deep red field, navy and gold borders, a medallion and corner pieces.</summary>
        private static Color RugPixel(float u, float v)
        {
            Color red = new Color(0.46f, 0.07f, 0.07f), navy = new Color(0.08f, 0.11f, 0.26f), gold = new Color(0.82f, 0.62f, 0.26f), cream = new Color(0.88f, 0.82f, 0.66f);
            float x = u - 0.5f, y = v - 0.5f;
            float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
            Color c;
            if (edge < 0.035f) c = navy;
            else if (edge < 0.045f) c = cream;
            else if (edge < 0.105f)
            {
                // gold border with navy diamonds running round
                float along = Mathf.Abs(u - 0.5f) > Mathf.Abs(v - 0.5f) ? v : u;
                float k = Mathf.Abs((along * 16f) % 1f - 0.5f) + Mathf.Abs((edge - 0.075f) / 0.06f);
                c = k < 0.3f ? navy : gold;
            }
            else if (edge < 0.115f) c = cream;
            else
            {
                c = red;
                // fine lattice in the field
                float lu = (u * 20f) % 1f, lv = (v * 20f) % 1f;
                if (Mathf.Abs(Mathf.Abs(lu - 0.5f) + Mathf.Abs(lv - 0.5f) - 0.45f) < 0.03f) c = Color.Lerp(red, gold, 0.35f);
                // central medallion: an eight-pointed star in a ring
                float r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x);
                float star = 0.15f + 0.05f * Mathf.Abs(Mathf.Cos(a * 4f));
                if (r < star + 0.012f) c = gold;
                if (r < star) c = navy;
                if (r < 0.085f) c = gold;
                if (r < 0.07f) c = red;
                if (r < 0.03f) c = cream;
                // corner pieces
                foreach (Vector2 k in new[] { new Vector2(0.115f, 0.115f), new Vector2(0.885f, 0.115f), new Vector2(0.115f, 0.885f), new Vector2(0.885f, 0.885f) })
                {
                    float cr = Vector2.Distance(new Vector2(u, v), k);
                    if (cr < 0.13f && cr > 0.115f) c = gold;
                    else if (cr < 0.115f) c = navy;
                }
            }
            float weave = 0.9f + 0.1f * Mathf.Sin(u * RugSize * 0.5f) * Mathf.Sin(v * RugSize * 0.5f);
            float n = 0.92f + 0.16f * Mathf.PerlinNoise(u * 40f, v * 40f);
            return c * (weave * n);
        }

        private static float Fbm(float x, float y, int oct)
        {
            float s = 0f, a = 0.5f, f = 1f;
            for (int i = 0; i < oct; i++)
            {
                s += a * Mathf.PerlinNoise(x * f, y * f);
                f *= 2f;
                a *= 0.5f;
            }
            return s / (1f - Mathf.Pow(0.5f, oct));
        }

        /// <summary>Ridge line height at x: a base plus sharp fractal peaks.</summary>
        private static float Ridge(float x, float seed, float freq, float amp, float baseY, bool sharp)
        {
            float n = Fbm(x * freq + seed, seed * 0.37f, 5);
            if (sharp) n = 1f - Mathf.Abs(n * 2f - 1f);
            return baseY + amp * n;
        }

        private static Color Sky(float y, Color horizon, Color zenith) => Color.Lerp(horizon, zenith, Mathf.Pow(Mathf.Clamp01(y), 0.75f));

        private static Color Glow(Color c, float x, float y, Vector2 at, float radius, Color glow, float disc)
        {
            float d = Vector2.Distance(new Vector2(x * 1.5f, y), new Vector2(at.x * 1.5f, at.y));
            if (d < disc) return Color.Lerp(glow, Color.white, 0.4f);
            return c + glow * (0.55f * Mathf.Exp(-d / radius));
        }

        private static bool Pine(float x, float y, float px, float baseY, float h, float w)
        {
            if (y < baseY || y > baseY + h) return false;
            float t = (y - baseY) / h;
            float tier = 1f - ((t * 4f) % 1f) * 0.35f;
            return Mathf.Abs(x - px) < w * (1f - t) * tier + 0.002f;
        }

        /// <summary>A painted landscape (u, v in 0..1, v up), six kinds; a brush texture and varnish on top.</summary>
        private static Color Landscape(int kind, float x, float y)
        {
            Color c;
            switch (kind)
            {
                case 0: c = AlpineDawn(x, y); break;
                case 1: c = OakhavenHills(x, y); break;
                case 2: c = SeaCliffs(x, y); break;
                case 3: c = WinterMoon(x, y); break;
                case 4: c = AutumnValley(x, y); break;
                case 5: c = NightPeaks(x, y); break;
                // two more views of the same lands, mirrored and seen at other hours
                case 6: c = AlpineDawn(1f - x, y) * new Color(0.82f, 0.95f, 1.12f); break;
                default: c = OakhavenHills(1f - x, y) * new Color(1.15f, 0.98f, 0.72f); break;
            }
            float stroke = Mathf.PerlinNoise(x * 70f + kind * 13f, y * 22f) * 0.6f + Mathf.PerlinNoise(x * 23f, y * 90f + kind) * 0.4f;
            c *= 0.9f + 0.18f * stroke;
            float vig = Mathf.Clamp01(1f - 0.55f * Mathf.Pow(Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 1.25f, 2.2f));
            c = Color.Lerp(c * vig, new Color(0.55f, 0.42f, 0.2f) * c.grayscale, 0.08f);
            c.a = 1f;
            return c;
        }

        private static Color AlpineDawn(float x, float y)
        {
            float water = 0.36f;
            float yy = y < water ? 2f * water - y + (Mathf.PerlinNoise(x * 6f, y * 160f) - 0.5f) * 0.015f : y;
            Color c = Glow(Sky(yy, new Color(1f, 0.72f, 0.52f), new Color(0.32f, 0.47f, 0.78f)), x, yy, new Vector2(0.68f, 0.56f), 0.12f, new Color(1f, 0.8f, 0.55f), 0.035f);
            if (yy > 0.62f) c = Color.Lerp(c, Color.white, Mathf.Clamp01((Fbm(x * 4f, yy * 9f, 4) - 0.55f) * 3f) * 0.6f);
            float far = Ridge(x, 3.1f, 2.6f, 0.3f, 0.42f, true);
            if (yy < far) { c = Color.Lerp(new Color(0.52f, 0.55f, 0.72f), new Color(0.95f, 0.9f, 0.95f), Mathf.Clamp01((yy - far + 0.08f) / 0.05f)); }
            float near = Ridge(x, 7.7f, 4f, 0.2f, 0.36f, true);
            if (yy < near) { c = Color.Lerp(new Color(0.22f, 0.29f, 0.36f), new Color(0.85f, 0.85f, 0.92f), Mathf.Clamp01((yy - near + 0.05f) / 0.03f) * (near > 0.5f ? 1f : 0f)); }
            if (y < water) c = Color.Lerp(c * 0.75f, new Color(0.18f, 0.3f, 0.42f), 0.35f);
            float shore = 0.16f + 0.05f * Fbm(x * 3f, 1.3f, 3);
            if (y < shore) c = Color.Lerp(new Color(0.12f, 0.2f, 0.1f), new Color(0.25f, 0.32f, 0.15f), y / shore);
            for (int i = 0; i < 14; i++)
            {
                float px = (i * 0.137f + 0.02f) % 1f;
                if (px > 0.35f && px < 0.62f) continue;
                if (Pine(x, y, px, shore - 0.03f, 0.18f + 0.1f * Hash(i, 3, 5), 0.03f + 0.015f * Hash(i, 4, 5))) c = new Color(0.05f, 0.13f, 0.08f);
            }
            return c;
        }

        private static Color OakhavenHills(float x, float y)
        {
            Color c = Sky(y, new Color(0.62f, 0.8f, 0.95f), new Color(0.22f, 0.42f, 0.82f));
            float cl = Fbm(x * 3f, y * 7f, 5);
            if (y > 0.55f) c = Color.Lerp(c, new Color(0.97f, 0.97f, 0.98f), Mathf.Clamp01((cl - 0.52f) * 4f));
            float far = Ridge(x, 2.2f, 1.6f, 0.08f, 0.44f, false);
            if (y < far) c = new Color(0.45f, 0.58f, 0.62f);
            // castle on the middle hill
            float hill = Ridge(x, 5.5f, 2f, 0.1f, 0.34f, false);
            float cx = 0.66f;
            bool castle = false;
            foreach (float tx in new[] { -0.07f, -0.035f, 0.0f, 0.04f, 0.075f })
            {
                float top = hill + (Mathf.Abs(tx) < 0.01f ? 0.2f : 0.13f) + (tx > 0.05f ? 0.03f : 0f);
                float half = Mathf.Abs(tx) < 0.01f ? 0.016f : 0.012f;
                if (Mathf.Abs(x - (cx + tx)) < half && y < top && y > hill - 0.02f) castle = true;
                if (Mathf.Abs(x - (cx + tx)) < half * 1.4f && y >= top && y < top + 0.04f * (1f - Mathf.Abs(x - (cx + tx)) / (half * 1.4f))) castle = true;   // cone roof
            }
            if (Mathf.Abs(x - cx) < 0.075f && y < hill + 0.09f && y > hill - 0.02f) castle = true;
            if (castle) c = y > hill + 0.13f && Mathf.Abs(x - cx) > 0.011f ? new Color(0.45f, 0.18f, 0.16f) : new Color(0.62f, 0.62f, 0.66f);
            if (y < hill) c = Color.Lerp(new Color(0.42f, 0.6f, 0.28f), new Color(0.6f, 0.62f, 0.3f), Mathf.PerlinNoise(x * 12f, y * 3f) > 0.55f ? 0.7f : 0f);
            float near = Ridge(x, 9.1f, 1.3f, 0.09f, 0.18f, false);
            if (y < near) c = Color.Lerp(new Color(0.2f, 0.4f, 0.14f), new Color(0.32f, 0.52f, 0.2f), y / near);
            for (int i = 0; i < 9; i++)
            {
                float px = Hash(i, 1, 9), py = Ridge(px, 9.1f, 1.3f, 0.09f, 0.18f, false) + 0.02f;
                float r = 0.03f + 0.02f * Hash(i, 2, 9);
                Vector2 d = new Vector2((x - px) * 1.5f, y - py - r);
                if (d.magnitude < r * (1f + 0.15f * (Mathf.PerlinNoise(x * 60f, y * 60f) - 0.5f))) c = Color.Lerp(new Color(0.12f, 0.3f, 0.1f), new Color(0.3f, 0.5f, 0.2f), Mathf.Clamp01(d.y / r + 0.5f));
                if (Mathf.Abs(x - px) < 0.004f && y < py && y > py - 0.04f) c = new Color(0.25f, 0.16f, 0.1f);
            }
            return c;
        }

        private static Color SeaCliffs(float x, float y)
        {
            float sea = 0.4f;
            Vector2 sun = new Vector2(0.56f, 0.47f);
            Color c = Glow(Sky(y, new Color(1f, 0.6f, 0.3f), new Color(0.32f, 0.2f, 0.45f)), x, y, sun, 0.16f, new Color(1f, 0.55f, 0.25f), 0.06f);
            float band = Fbm(x * 2f, y * 14f, 4);
            if (y > 0.5f) c = Color.Lerp(c, new Color(0.65f, 0.3f, 0.35f), Mathf.Clamp01((band - 0.5f) * 3f) * 0.7f);
            if (y < sea)
            {
                c = Color.Lerp(new Color(0.08f, 0.12f, 0.28f), new Color(0.35f, 0.25f, 0.35f), y / sea);
                float glitter = Mathf.Exp(-Mathf.Abs(x - sun.x) * 9f) * Mathf.Clamp01(Mathf.PerlinNoise(x * 40f, y * 200f) * 2f - 0.8f);
                c += new Color(1f, 0.6f, 0.3f) * glitter * (y / sea);
                if (Mathf.PerlinNoise(x * 8f, y * 90f) > 0.72f) c += new Color(0.08f, 0.08f, 0.1f);
            }
            // cliffs on the left with orange rim light
            float edge = 0.3f + 0.08f * Fbm(y * 4f, 2f, 4) - (y - 0.2f) * 0.25f;
            float top = 0.68f + 0.06f * Fbm(x * 5f, 4.4f, 3);
            if (x < edge && y < top)
            {
                c = Color.Lerp(new Color(0.16f, 0.1f, 0.12f), new Color(0.3f, 0.18f, 0.16f), Fbm(x * 12f, y * 12f, 3));
                if (x > edge - 0.012f || y > top - 0.012f) c = new Color(0.85f, 0.45f, 0.2f);
                if (y > top - 0.03f) c = Color.Lerp(c, new Color(0.15f, 0.25f, 0.1f), 0.6f);
            }
            // far headland on the right
            if (x > 0.78f && y < sea + 0.05f + (x - 0.78f) * 0.4f) c = new Color(0.28f, 0.18f, 0.28f);
            return c;
        }

        private static Color WinterMoon(float x, float y)
        {
            Color c = Glow(Sky(y, new Color(0.6f, 0.66f, 0.8f), new Color(0.12f, 0.17f, 0.38f)), x, y, new Vector2(0.76f, 0.8f), 0.08f, new Color(0.85f, 0.88f, 1f), 0.045f);
            if (Hash(Mathf.FloorToInt(x * PaintW), Mathf.FloorToInt(y * PaintH), 21) > 0.9985f && y > 0.55f) c = Color.white;
            float far = Ridge(x, 4.4f, 2f, 0.14f, 0.38f, true);
            if (y < far) c = Color.Lerp(new Color(0.55f, 0.6f, 0.75f), new Color(0.82f, 0.86f, 0.95f), (y - far + 0.1f) / 0.1f);
            float hill = Ridge(x, 8.2f, 1.5f, 0.08f, 0.25f, false);
            if (y < hill) c = Color.Lerp(new Color(0.7f, 0.76f, 0.9f), new Color(0.92f, 0.94f, 1f), y / hill);
            for (int i = 0; i < 26; i++)
            {
                float px = Hash(i, 7, 3);
                float baseY = Ridge(px, 8.2f, 1.5f, 0.08f, 0.25f, false) - 0.04f - 0.12f * Hash(i, 8, 3);
                float h = 0.16f + 0.16f * Hash(i, 9, 3);
                if (Pine(x, y, px, baseY, h, 0.025f + 0.02f * Hash(i, 10, 3)))
                {
                    float t = (y - baseY) / h;
                    c = ((t * 4f) % 1f) > 0.82f ? new Color(0.85f, 0.88f, 0.95f) : new Color(0.06f, 0.12f, 0.12f);
                }
            }
            return c;
        }

        private static Color AutumnValley(float x, float y)
        {
            Color c = Sky(y, new Color(0.97f, 0.86f, 0.6f), new Color(0.45f, 0.62f, 0.85f));
            if (y > 0.6f) c = Color.Lerp(c, new Color(1f, 0.95f, 0.88f), Mathf.Clamp01((Fbm(x * 3f, y * 8f, 4) - 0.55f) * 3f) * 0.7f);
            float far = Ridge(x, 1.7f, 2.4f, 0.16f, 0.46f, true);
            if (y < far) c = new Color(0.5f, 0.55f, 0.7f);
            float hills = Ridge(x, 6.6f, 2f, 0.1f, 0.38f, false);
            if (y < hills) c = Color.Lerp(new Color(0.82f, 0.5f, 0.15f), new Color(0.65f, 0.28f, 0.1f), Mathf.PerlinNoise(x * 10f, y * 10f));
            float near = Ridge(x, 2.9f, 1.2f, 0.06f, 0.2f, false);
            if (y < near) c = Color.Lerp(new Color(0.45f, 0.4f, 0.12f), new Color(0.6f, 0.52f, 0.2f), y / near);
            // river winding up the valley
            if (y < 0.4f)
            {
                float rx = 0.5f + 0.13f * Mathf.Sin(y * 13f) * (0.4f - y) * 2.2f;
                float rw = 0.008f + 0.14f * (0.4f - y);
                if (Mathf.Abs(x - rx) < rw) c = Color.Lerp(new Color(0.42f, 0.58f, 0.8f), new Color(0.8f, 0.85f, 0.9f), Mathf.PerlinNoise(x * 30f, y * 120f) * 0.6f);
            }
            for (int i = 0; i < 16; i++)
            {
                float px = Hash(i, 1, 4), py = 0.12f + 0.26f * Hash(i, 2, 4);
                float r = 0.02f + 0.02f * (0.4f - py) * 3f;
                Vector2 d = new Vector2((x - px) * 1.5f, y - py - r);
                if (d.magnitude < r)
                {
                    Color leaf = Hash(i, 3, 4) > 0.5f ? new Color(0.85f, 0.3f, 0.08f) : new Color(0.9f, 0.62f, 0.12f);
                    c = Color.Lerp(leaf * 0.6f, leaf, Mathf.Clamp01(d.y / r + 0.6f));
                }
            }
            return c;
        }

        private static Color NightPeaks(float x, float y)
        {
            Color c = Glow(Sky(y, new Color(0.12f, 0.15f, 0.3f), new Color(0.02f, 0.03f, 0.09f)), x, y, new Vector2(0.28f, 0.76f), 0.1f, new Color(0.7f, 0.75f, 0.95f), 0.05f);
            if (Hash(Mathf.FloorToInt(x * PaintW), Mathf.FloorToInt(y * PaintH), 33) > 0.997f) c = new Color(0.9f, 0.92f, 1f);
            float far = Ridge(x, 5.1f, 2.8f, 0.32f, 0.3f, true);
            if (y < far) c = Color.Lerp(new Color(0.1f, 0.13f, 0.25f), new Color(0.45f, 0.5f, 0.7f), Mathf.Clamp01((y - far + 0.02f) / 0.02f) * 0.6f);
            float near = Ridge(x, 2.4f, 3.5f, 0.18f, 0.18f, true);
            if (y < near) c = new Color(0.04f, 0.05f, 0.1f);
            // a village with lit windows in the valley
            if (y < 0.12f && Hash(Mathf.FloorToInt(x * 120f), Mathf.FloorToInt(y * 90f), 44) > 0.93f) c = new Color(1f, 0.75f, 0.3f);
            return c;
        }

        #endregion

        #region Materials and models

        private static void BuildMaterials()
        {
            Texture2D weave = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/HD_Carpet_Weave.png");
            Texture2D trim = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/HD_Carpet_Trim.png");
            // The red keeps the old carpet's colour (Zone_Dressing CarpetRed a8242e)
            carpetRed = Lit("M_HD_Carpet_Red", weave, new Color(0.66f, 0.15f, 0.19f), 0.05f);
            carpetBlack = Lit("M_HD_Carpet_Black", weave, new Color(0.14f, 0.14f, 0.15f), 0.05f);
            carpetPurple = Lit("M_HD_Carpet_Purple", weave, new Color(0.36f, 0.14f, 0.52f), 0.05f);
            carpetBlue = Lit("M_HD_Carpet_Blue", weave, new Color(0.13f, 0.27f, 0.66f), 0.05f);
            carpetTrimGold = Lit("M_HD_Carpet_TrimGold", trim, new Color(0.86f, 0.66f, 0.28f), 0.25f);
            carpetTrimSilver = Lit("M_HD_Carpet_TrimSilver", trim, new Color(0.72f, 0.74f, 0.78f), 0.25f);
            rugMat = Lit("M_HD_Rug_Living", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/HD_Rug_Living.png"), Color.white, 0.05f);
            landscapes.Clear();
            foreach (string n in LandscapeNames)
            {
                landscapes.Add(Lit("M_HD_Painting_" + n, AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/HD_Landscape_" + n + ".png"), Color.white, 0.35f));
            }
            portraits.Clear();
            foreach (string n in new[] { "CursedCommander", "GargoyleKing" })
            {
                portraits.Add(Lit("M_HD_Portrait_" + n, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Portraits/" + n + ".png"), Color.white, 0.35f));
            }
            AssetDatabase.SaveAssets();
        }

        private static Material LoadMat(string name) => AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + name + ".mat");

        private static Material Lit(string name, Texture2D tex, Color tint, float smooth, float metallic = 0f, Color? emission = null)
        {
            string path = MatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void ImportModels()
        {
            Texture2D planks = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Materials/Cellar/Cellar_WoodPlanks.png");
            Texture2D marble = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/ThroneRoom/TR_White_Marble.png");
            var mats = new Dictionary<string, Material>
            {
                { "HD_Wood", Lit("M_HD_Wood", planks, new Color(0.72f, 0.5f, 0.34f), 0.15f) },
                { "HD_WoodDark", Lit("M_HD_WoodDark", planks, new Color(0.36f, 0.22f, 0.15f), 0.2f) },
                { "HD_Stone", Lit("M_HD_StatueStone", marble, new Color(0.6f, 0.6f, 0.6f), 0.15f) },
                { "HD_Marble", Lit("M_HD_Marble", marble, new Color(0.98f, 0.97f, 0.95f), 0.45f) },
                { "HD_Steel", Lit("M_HD_Steel", null, new Color(0.62f, 0.64f, 0.68f), 0.65f, 0.85f) },
                { "HD_Iron", Lit("M_HD_Iron", null, new Color(0.1f, 0.1f, 0.11f), 0.45f, 0.7f) },
                { "HD_Gold", Lit("M_HD_Gold", null, new Color(0.95f, 0.72f, 0.3f), 0.6f, 0.9f) },
                { "HD_Brass", Lit("M_HD_Brass", null, new Color(0.82f, 0.6f, 0.26f), 0.55f, 0.85f) },
                { "HD_VelvetRed", Lit("M_HD_VelvetRed", null, new Color(0.5f, 0.05f, 0.07f), 0.12f) },
                { "HD_VelvetGreen", Lit("M_HD_VelvetGreen", null, new Color(0.12f, 0.3f, 0.17f), 0.12f) },
                { "HD_Leather", Lit("M_HD_Leather", null, new Color(0.34f, 0.18f, 0.09f), 0.3f) },
                { "HD_Linen", Lit("M_HD_Linen", null, new Color(0.92f, 0.89f, 0.82f), 0.1f) },
                { "HD_Straw", Lit("M_HD_Straw", null, new Color(0.8f, 0.66f, 0.32f), 0.05f) },
                { "HD_Burlap", Lit("M_HD_Burlap", null, new Color(0.56f, 0.44f, 0.3f), 0.05f) },
                { "HD_Fur", Lit("M_HD_Fur", null, new Color(0.4f, 0.27f, 0.17f), 0.05f) },
                { "HD_FurDark", Lit("M_HD_FurDark", null, new Color(0.18f, 0.13f, 0.1f), 0.05f) },
                { "HD_Bone", Lit("M_HD_Bone", null, new Color(0.88f, 0.83f, 0.7f), 0.3f) },
                { "HD_Eye", Lit("M_HD_Eye", null, new Color(0.02f, 0.02f, 0.02f), 0.9f) },
                { "HD_Pewter", Lit("M_HD_Pewter", null, new Color(0.68f, 0.68f, 0.66f), 0.55f, 0.8f) },
                { "HD_Candle", Lit("M_HD_Candle", null, new Color(0.95f, 0.9f, 0.78f), 0.25f, 0f, new Color(0.18f, 0.12f, 0.05f)) },
                { "HD_Flame", Lit("M_HD_Flame", null, new Color(1f, 0.8f, 0.45f), 0f, 0f, new Color(2.6f, 1.5f, 0.55f)) },
                { "HD_Roast", Lit("M_HD_Roast", null, new Color(0.6f, 0.3f, 0.11f), 0.5f) },
                { "HD_Bread", Lit("M_HD_Bread", null, new Color(0.82f, 0.57f, 0.27f), 0.15f) },
                { "HD_Apple", Lit("M_HD_Apple", null, new Color(0.72f, 0.09f, 0.07f), 0.6f) },
                { "HD_Grape", Lit("M_HD_Grape", null, new Color(0.32f, 0.11f, 0.38f), 0.6f) },
                { "HD_Wine", Lit("M_HD_Wine", null, new Color(0.38f, 0.02f, 0.07f), 0.85f) },
                { "HD_RopeRed", Lit("M_HD_RopeRed", null, new Color(0.6f, 0.04f, 0.06f), 0.2f) },
                { "HD_ClothBlue", Lit("M_HD_ClothBlue", null, new Color(0.11f, 0.2f, 0.5f), 0.15f) },
                { "HD_Book_Red", Lit("M_HD_Book_Red", null, new Color(0.5f, 0.08f, 0.07f), 0.25f) },
                { "HD_Book_Blue", Lit("M_HD_Book_Blue", null, new Color(0.11f, 0.19f, 0.45f), 0.25f) },
                { "HD_Book_Green", Lit("M_HD_Book_Green", null, new Color(0.11f, 0.33f, 0.17f), 0.25f) },
                { "HD_Book_Brown", Lit("M_HD_Book_Brown", null, new Color(0.42f, 0.25f, 0.11f), 0.25f) },
                { "HD_Book_Purple", Lit("M_HD_Book_Purple", null, new Color(0.31f, 0.11f, 0.39f), 0.25f) },
                { "HD_Book_Tan", Lit("M_HD_Book_Tan", null, new Color(0.75f, 0.63f, 0.42f), 0.25f) },
            };
            foreach (string path in Directory.GetFiles(ModelDir, "*.fbx"))
            {
                string p = path.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(p) as ModelImporter;
                if (importer == null) continue;
                importer.globalScale = 1f;
                importer.useFileScale = true;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importNormals = ModelImporterNormals.Import;
                importer.addCollider = false;
                importer.isReadable = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                foreach (var pair in mats)
                {
                    if (pair.Value != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
                }
                importer.SaveAndReimport();
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void SaveMeshes()
        {
            AssetDatabase.DeleteAsset(MeshAsset);
            if (meshes.Count == 0) return;
            AssetDatabase.CreateAsset(meshes[0], MeshAsset);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], MeshAsset);
            AssetDatabase.SaveAssets();
        }

        #endregion

        #region Scene helpers

        /// <summary>The way a model placed with <paramref name="yaw"/> looks (its front is Blender -Y, south at yaw 0).</summary>
        private static Vector3 Front(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.back;

        /// <summary>The yaw that turns a model at <paramref name="from"/> to look at <paramref name="to"/>.</summary>
        private static float YawFacing(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            return Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg;
        }

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void Light(Transform parent, string name, Vector3 at, Color c, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        /// <summary>A world-aligned box collider round a placed model's renderers (furniture blocks walking and the nav mesh).</summary>
        private static void Blocker(GameObject go)
        {
            Bounds b = default;
            bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!any) return;
            // World-aligned and world-sized whatever the model's turn and (uniform) scale
            var col = new GameObject("Blocker");
            col.transform.SetParent(go.transform, false);
            col.transform.SetPositionAndRotation(b.center, Quaternion.identity);
            col.transform.localScale = Vector3.one;
            FixWorldScale(col.transform);
            col.isStatic = true;
            col.AddComponent<BoxCollider>().size = Vector3.Scale(b.size, new Vector3(0.92f, 1f, 0.92f));
        }

        /// <summary>Makes a child's world scale exactly one (its box then has world size) under a uniformly scaled parent.</summary>
        private static void FixWorldScale(Transform t)
        {
            Vector3 ls = t.lossyScale;
            Vector3 l = t.localScale;
            t.localScale = new Vector3(l.x / Mathf.Max(1e-4f, Mathf.Abs(ls.x)), l.y / Mathf.Max(1e-4f, Mathf.Abs(ls.y)), l.z / Mathf.Max(1e-4f, Mathf.Abs(ls.z)));
        }

        /// <summary>Stretches a rope model (Blender x 0..1) to <paramref name="length"/> along <paramref name="dir"/>.</summary>
        private static void ScaleAlongWorld(Transform t, Vector3 dir, float length)
        {
            // Find which local axis of the model lies along dir and scale only that one
            Vector3 l = t.localScale;
            Vector3[] axes = { t.right, t.up, t.forward };
            int best = 0;
            float bestDot = 0f;
            for (int i = 0; i < 3; i++)
            {
                float d = Mathf.Abs(Vector3.Dot(axes[i], dir));
                if (d > bestDot) { bestDot = d; best = i; }
            }
            if (best == 0) l.x *= length;
            else if (best == 1) l.y *= length;
            else l.z *= length;
            t.localScale = l;
        }

        private static GameObject Piece(string name, Transform parent, Vector3 pos, float yaw, MeshBuild mb, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.isStatic = true;
            Mesh mesh = mb.ToMesh(go.transform, name);
            meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            var used = new Material[mesh.subMeshCount];
            for (int i = 0; i < used.Length; i++) used[i] = mats[Mathf.Min(i, mats.Length - 1)];
            r.sharedMaterials = used;
            return go;
        }

        /// <summary>Places one of the hall's Blender models by its origin (their front looks along +Z in the FBX).</summary>
        private static GameObject PlaceModel(string model, Transform parent, Vector3 pos, float yaw, float scale) =>
            PlaceFbx(ModelDir + "/" + model + ".fbx", model, parent, pos, yaw, scale);

        /// <summary>Places one of the Throne Room's Blender models (candelabra, dragon banner).</summary>
        private static GameObject PlaceThroneModel(string model, Transform parent, Vector3 pos, float yaw, float scale) =>
            PlaceFbx("Assets/Models/ThroneRoom/" + model + ".fbx", model, parent, pos, yaw, scale);

        private static GameObject PlaceFbx(string path, string model, Transform parent, Vector3 pos, float yaw, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("[HallDecorBuild] Missing model " + path); return new GameObject(model + "_Missing"); }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = model;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw + 180f, 0f) * prefab.transform.rotation;
            go.transform.localScale = prefab.transform.localScale * scale;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
            return go;
        }

        /// <summary>Places a pack prefab so its renderers' footprint centre sits on <paramref name="at"/> (xz) and its base on at.y.</summary>
        private static GameObject PlaceProp(Transform parent, string path, Vector3 at, float yaw, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("[HallDecorBuild] Missing prefab " + path); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localScale = prefab.transform.localScale * scale;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation;
            go.transform.position = Vector3.zero;
            Bounds b = default;
            bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (any) go.transform.position = new Vector3(at.x - b.center.x, at.y - b.min.y, at.z - b.center.z);
            else go.transform.position = at;
            return go;
        }

        #endregion

        #region Screenshots

        public static void Screenshots(string dir, string tag)
        {
            Directory.CreateDirectory(dir);
            var camGo = new GameObject("ShotCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 600f;
            GameObject main = GameObject.Find("Main Camera");
            Camera mc = main != null ? main.GetComponent<Camera>() : null;
            if (mc != null) { cam.clearFlags = mc.clearFlags; cam.backgroundColor = mc.backgroundColor; main.SetActive(false); }
            // The 16 m walls hide the room from outside: switch the near walls off for the overview shots
            var hidden = new List<Renderer>();
            void HideWalls(System.Func<Bounds, bool> which)
            {
                foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!r.enabled || r.bounds.max.y < 9f) continue;
                    if (which(r.bounds)) { r.enabled = false; hidden.Add(r); }
                }
            }
            void ShowWalls()
            {
                foreach (Renderer r in hidden) if (r != null) r.enabled = true;
                hidden.Clear();
            }
            // The guards wait in plain sight in the game (DungeonRoomController.showEnemiesBeforeFight)
            var guards = new List<GameObject>();
            Transform enc = FindPath(RootName + "/Throne_Guards");
            if (enc != null)
            {
                foreach (Transform t in enc)
                {
                    if (t.name.StartsWith("ThroneGuard_") && !t.gameObject.activeSelf) { t.gameObject.SetActive(true); guards.Add(t.gameObject); }
                }
            }
            HideWalls(b => b.size.y > 9f || b.min.y > 9f);
            Shot(cam, new Vector3(0f, 120f, 0f), Vector3.zero, dir + "/" + tag + "_top.png", 1600, 1600, true, 40f);
            ShowWalls();
            HideWalls(b => b.size.y > 9f && b.max.z < -30f);
            Shot(cam, new Vector3(0f, 34f, -66f), new Vector3(0f, 0f, 2f), dir + "/" + tag + "_from_south.png", 1920, 1080, false, 50f);
            ShowWalls();
            HideWalls(b => b.size.y > 9f && (b.max.z < -30f || b.max.x < -30f));
            Shot(cam, new Vector3(-48f, 24f, -48f), new Vector3(-26f, 0f, -24f), dir + "/" + tag + "_sw_dining.png", 1920, 1080, false, 45f);
            ShowWalls();
            HideWalls(b => b.size.y > 9f && (b.max.z < -30f || b.min.x > 30f));
            Shot(cam, new Vector3(48f, 24f, -48f), new Vector3(25f, 0f, -22f), dir + "/" + tag + "_se_gallery.png", 1920, 1080, false, 45f);
            ShowWalls();
            HideWalls(b => b.size.y > 9f && (b.max.z < -30f || b.min.x > 30f || b.max.x < -30f));
            Shot(cam, new Vector3(6f, 20f, -2f), new Vector3(27f, 0f, 25f), dir + "/" + tag + "_ne_living.png", 1920, 1080, false, 50f);
            Shot(cam, new Vector3(-6f, 20f, -2f), new Vector3(-27f, 0f, 25f), dir + "/" + tag + "_nw_armoury.png", 1920, 1080, false, 50f);
            ShowWalls();
            Shot(cam, new Vector3(0f, 14f, 10f), new Vector3(0f, 2f, 36f), dir + "/" + tag + "_throne_door.png", 1920, 1080, false, 50f);
            Shot(cam, new Vector3(-16f, 9f, 0f), new Vector3(-39f, 2.5f, 0f), dir + "/" + tag + "_library_door.png", 1920, 1080, false, 50f);
            Shot(cam, new Vector3(18f, 9f, 0f), new Vector3(39f, 3.5f, 0f), dir + "/" + tag + "_tower_door.png", 1920, 1080, false, 50f);
            ShowWalls();
            HideWalls(b => b.size.y > 9f && b.max.z > 30f);
            Shot(cam, new Vector3(0f, 10f, -18f), new Vector3(0f, 2f, -39f), dir + "/" + tag + "_courtyard_door.png", 1920, 1080, false, 50f);
            ShowWalls();
            // Close-ups
            Shot(cam, new Vector3(-20f, 6f, -30f), new Vector3(-29f, 1f, -26f), dir + "/" + tag + "_close_dining.png", 1600, 900, false, 50f);
            Shot(cam, new Vector3(20f, 5f, 17f), new Vector3(29f, 1f, 25f), dir + "/" + tag + "_close_living.png", 1600, 900, false, 50f);
            Shot(cam, new Vector3(14f, 5f, -13f), new Vector3(26f, 2f, -26f), dir + "/" + tag + "_close_gallery.png", 1600, 900, false, 55f);
            Shot(cam, new Vector3(-16f, 5f, 18f), new Vector3(-28f, 2f, 32f), dir + "/" + tag + "_close_armoury.png", 1600, 900, false, 55f);
            Shot(cam, new Vector3(0f, 4.5f, 24f), new Vector3(0f, 2f, 35f), dir + "/" + tag + "_close_guards.png", 1600, 900, false, 55f);
            foreach (GameObject guard in guards) guard.SetActive(false);
            Object.DestroyImmediate(camGo);
            if (main != null) main.SetActive(true);
        }

        private static void Shot(Camera cam, Vector3 pos, Vector3 look, string file, int w, int h, bool straightDown, float fov)
        {
            cam.fieldOfView = fov;
            cam.transform.position = pos;
            if (straightDown) cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            else cam.transform.LookAt(look);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }

        #endregion

        #region Mesh building

        /// <summary>Faces in world space with world-space planar UVs, handed out as a mesh in its GameObject's local space.</summary>
        private class MeshBuild
        {
            private readonly List<Vector3> v = new List<Vector3>();
            private readonly List<Vector3> n = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<int>[] tris;
            private readonly Vector2[] tiles;

            public MeshBuild(int submeshes)
            {
                tris = new List<int>[submeshes];
                tiles = new Vector2[submeshes];
                for (int i = 0; i < submeshes; i++)
                {
                    tris[i] = new List<int>();
                    tiles[i] = Vector2.one;
                }
            }

            public MeshBuild Tile(int sub, Vector2 metres)
            {
                tiles[sub] = metres;
                return this;
            }

            private Vector2 WorldUv(Vector3 w, Vector3 normal, int sub)
            {
                Vector2 tile = tiles[sub];
                if (Mathf.Abs(normal.y) > 0.7f) return new Vector2(w.x / tile.x, w.z / tile.y);
                Vector3 h = new Vector3(normal.x, 0f, normal.z).normalized;
                Vector3 t = Vector3.Cross(h, Vector3.up);
                return new Vector2(Vector3.Dot(w, t) / tile.x, w.y / tile.y);
            }

            public void Tri(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                Vector3 nrm = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(nrm, outward) < 0f) { Vector3 t = b; b = c; c = t; }
                nrm = Vector3.Cross(b - a, c - a).normalized;
                int i0 = v.Count;
                foreach (Vector3 p in new[] { a, b, c })
                {
                    v.Add(p);
                    n.Add(nrm);
                    uv.Add(WorldUv(p, nrm, s));
                }
                tris[s].Add(i0); tris[s].Add(i0 + 1); tris[s].Add(i0 + 2);
            }

            public void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                Tri(s, a, b, c, outward);
                Tri(s, a, c, d, outward);
            }

            public Mesh ToMesh(Transform space, string name)
            {
                var mesh = new Mesh { name = "HD_" + name };
                var lv = new Vector3[v.Count];
                var ln = new Vector3[n.Count];
                for (int i = 0; i < v.Count; i++)
                {
                    lv[i] = space.InverseTransformPoint(v[i]);
                    ln[i] = space.InverseTransformDirection(n[i]);
                }
                mesh.vertices = lv;
                mesh.normals = ln;
                mesh.uv = uv.ToArray();
                int used = 0;
                for (int i = 0; i < tris.Length; i++) if (tris[i].Count > 0) used = i + 1;
                mesh.subMeshCount = Mathf.Max(1, used);
                for (int i = 0; i < mesh.subMeshCount; i++) mesh.SetTriangles(tris[i], i);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }

        #endregion
    }
}
