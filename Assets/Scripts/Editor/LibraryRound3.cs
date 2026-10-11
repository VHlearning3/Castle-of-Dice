using System.Collections.Generic;
using CastleOfTheD20.Combat;
using CastleOfTheD20.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Vili's third round on the Grand Archives (2026-10-11, on top of his hand edits f7a345a), all in place:
    /// - the two pentagrams become linked portals (<see cref="PentagramPortal"/>); the way down from the upper one
    ///   leads straight into the Shadow Witch's fight, so she now waits in the north-east corner of her square,
    ///   the corner nearest the lower pentagram;
    /// - two Curse Cultists guard the Castle Hall door: their fight starts the first time the hero comes in from
    ///   the Hall (keyed room <see cref="HallCultistsKey"/>, cleared for good once won).
    /// Only the <see cref="HallCultistsRoot"/> root is replaced on a rerun; nothing else is rebuilt.
    /// Batch: -executeMethod CastleOfTheD20.Editor.LibraryRebuild.BatchRound3AndScreenshots.
    /// </summary>
    public static partial class LibraryRebuild
    {
        public const string HallCultistsRoot = "Library_Hall_Cultists";
        public const string HallCultistsKey = "LibraryHallCultists";
        public const string LowerPentagramPath = "Zone_Dressing/Spell_Circle/Pentagram";
        public const string UpperPentagramPath = "Library_Rebuild/Upper_Floor_Furnishings/Upper_Spell_Circle/Pentagram";

        /// <summary>Tiles of the Witch, her mirror image and (before the fight) her dialogue double: the corner by the lower pentagram.</summary>
        public static readonly Vector2Int WitchSpotTile = new Vector2Int(14, 17), DecoySpotTile = new Vector2Int(15, 15);

        /// <summary>The cultists' fight square in front of the Hall door: 12 x 12 tiles, x 24.8..44, z -9.6..9.6.</summary>
        public static readonly Rect HallCultistArea = new Rect(24.8f, -9.6f, 19.2f, 19.2f);

        public static void BatchRound3AndScreenshots()
        {
            BuildRound3();
            Screenshots("Screenshots/Library", "r3");
        }

        public static void BuildRound3()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            LinkPentagrams();
            MoveWitchToPentagramCorner();
            BuildHallCultists(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[LibraryRebuild] Round 3: pentagram portals, the Witch by the lower pentagram, Hall cultists.");
        }

        private static void LinkPentagrams()
        {
            Transform lower = FindPath(LowerPentagramPath), upper = FindPath(UpperPentagramPath);
            if (lower == null || upper == null)
            {
                Debug.LogError("[LibraryRebuild] Pentagrams not found: " + (lower == null ? LowerPentagramPath : UpperPentagramPath));
                return;
            }
            PentagramPortal down = upper.GetComponent<PentagramPortal>();
            if (down == null) down = upper.gameObject.AddComponent<PentagramPortal>();
            PentagramPortal up = lower.GetComponent<PentagramPortal>();
            if (up == null) up = lower.gameObject.AddComponent<PentagramPortal>();
            down.partner = up;
            up.partner = down;
            Transform trigger = FindPath("Library_Encounter_Trigger");
            down.fightOnArrival = trigger != null ? trigger.GetComponent<DungeonRoomController>() : null;
            up.fightOnArrival = null;
            EditorUtility.SetDirty(down);
            EditorUtility.SetDirty(up);
        }

        private static void MoveWitchToPentagramCorner()
        {
            Quaternion facing = Quaternion.Euler(0f, 225f, 0f);   // into her square, toward its middle
            Vector3 boss = WitchTileCentre(WitchSpotTile.x, WitchSpotTile.y), decoy = WitchTileCentre(DecoySpotTile.x, DecoySpotTile.y);
            Transform b = FindPath("Enemies/Boss_ShadowMageMalakor");
            if (b != null) b.SetPositionAndRotation(new Vector3(boss.x, b.position.y, boss.z), facing);
            Transform d = FindPath("Enemies/Shadow_Decoy");
            if (d != null) d.SetPositionAndRotation(new Vector3(decoy.x, d.position.y, decoy.z), facing);
            Transform n = FindPath("NPC_Malakor");
            if (n != null) n.SetPositionAndRotation(new Vector3(boss.x, n.position.y, boss.z), facing);
        }

        private static void BuildHallCultists(Scene scene)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == HallCultistsRoot) Object.DestroyImmediate(go);
            }
            Transform group = new GameObject(HallCultistsRoot).transform;

            var gridPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/CombatGrid.prefab");
            if (gridPrefab != null)
            {
                var grid = (GameObject)PrefabUtility.InstantiatePrefab(gridPrefab, group);
                grid.name = "CombatGrid_HallCultists";
                grid.transform.position = new Vector3(HallCultistArea.center.x, 0.05f, HallCultistArea.center.y);
            }

            // On the west half of the golden circle, facing the door
            CultistCaster a = BuildLibraryCultist(group, "Library_Cultist_A", new Vector3(29.6f, 0f, -2.4f));
            CultistCaster b = BuildLibraryCultist(group, "Library_Cultist_B", new Vector3(29.6f, 0f, 2.4f));

            // The trigger covers the floor just inside the Hall door, where the hero arrives from the Castle Hall
            var trigger = new GameObject(HallCultistsRoot + "_Trigger");
            trigger.transform.SetParent(group, false);
            trigger.transform.position = new Vector3(39.5f, 2.5f, 0f);
            var col = trigger.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(8f, 6f, 9f);
            var room = trigger.AddComponent<DungeonRoomController>();
            room.roomLocation = "Library";
            room.bossIdentifier = "";
            room.roomKey = HallCultistsKey;
            room.roomEnemies = new List<GameObject>();
            if (a != null) room.roomEnemies.Add(a.gameObject);
            if (b != null) room.roomEnemies.Add(b.gameObject);
            room.showEnemiesBeforeFight = true;
            room.gridWidth = 12;
            room.gridHeight = 12;
            room.gridTileSize = 1.6f;
            room.gridAreaXZ = HallCultistArea;
            room.gridCenterOffset = new Vector3(HallCultistArea.center.x - 39.5f, 0f, HallCultistArea.center.y);
            Transform barrier = FindPath("Barrier_East");
            room.exitBarriers = new List<GameObject>();
            if (barrier != null) room.exitBarriers.Add(barrier.gameObject);
            EditorUtility.SetDirty(room);
        }

        /// <summary>A Curse Cultist like the Forest Path's (ReviewContentBuilder.BuildCultist): hooded caster, 18 HP, AC 11.</summary>
        private static CultistCaster BuildLibraryCultist(Transform parent, string name, Vector3 floorPos)
        {
            const float height = 2.6f;
            var cultist = new GameObject(name) { tag = "Enemy" };
            cultist.transform.SetParent(parent, false);
            cultist.transform.position = floorPos + new Vector3(0f, height * 0.5f, 0f);
            cultist.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var col = cultist.AddComponent<CapsuleCollider>();
            col.height = height;
            col.radius = 0.55f;
            col.center = Vector3.zero;
            CultistCaster caster = cultist.AddComponent<CultistCaster>();
            var visualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SetupRiggedEnemiesEditor.CultistVisualPath);
            if (visualPrefab != null)
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(visualPrefab, cultist.transform);
                visual.name = "Visuals";
                visual.transform.localPosition = new Vector3(0f, -height * 0.5f, 0f);
                visual.transform.localRotation = Quaternion.identity;
            }
            var so = new SerializedObject(caster);
            so.FindProperty("unitName").stringValue = "Curse Cultist";
            so.FindProperty("maxHP").intValue = 18;
            so.FindProperty("currentHP").intValue = 18;
            so.FindProperty("armorClass").intValue = 11;
            so.FindProperty("attackBonus").intValue = 3;
            so.FindProperty("initiativeBonus").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            cultist.SetActive(false);
            return caster;
        }
    }
}
