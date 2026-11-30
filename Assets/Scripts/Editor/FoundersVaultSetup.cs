using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using CastleOfTheD20.Features.FoundersChalice;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// One-off setup of the Founder's Vault (Founder's Chalice, Vili 2026-11-30). Batch only, not in the CastleOfDice
    /// menu:
    /// <c>-executeMethod CastleOfTheD20.Editor.FoundersVaultSetup.BatchSetup</c>.
    /// <list type="bullet">
    /// <item>Imports the Blender props (BlenderSources/FoundersVault_build.py → Assets/Models/FoundersVault) onto
    /// CastleOfDice/Village Triplanar materials.</item>
    /// <item>Creates <c>Zone_12_FoundersVault</c> from the Great Hall's framework (camera, managers, hero) with the vault
    /// itself: stone walls and floor, LowPolyVillageAll pillars and props, the altar with five chalices, the Great Seal,
    /// the Guardian, the reward chest and the hidden passage. It refuses to touch an existing vault scene unless
    /// <c>-forceVaultRebuild</c> is given, so hand edits stay.</item>
    /// <item>Adds the stair head to the Great Hall as its own root <c>Founders_Vault_Entrance</c> (north wall, west of
    /// the Throne Room door); nothing else in the hall is touched.</item>
    /// </list>
    /// </summary>
    public static class FoundersVaultSetup
    {
        public const string ModelFolder = "Assets/Models/FoundersVault";
        public const string MaterialFolder = "Assets/Materials/FoundersVault";
        public const string FrameworkScenePath = "Assets/Scenes/Zone_5_CastleHall.unity";
        public const string ForceFlag = "-forceVaultRebuild";

        private static readonly string[] FrameworkRoots = { "Main Camera", "EventSystem", "Managers", "PlayerHero" };

        // Vault interior: floor x -12..12, z -18..18, walls 7 m
        public const float HalfWidth = 12f, HalfLength = 18f, WallHeight = 7f;
        public static readonly Vector3 ArrivalPoint = new Vector3(0f, 0.5f, -12.5f);
        public static readonly Vector3 SealCentre = new Vector3(0f, 0f, -8.5f);
        public static readonly Vector3 AltarCentre = new Vector3(0f, 0f, 12.5f);
        public const int RewardGold = 100;
        public const float ChaliceSpacing = 1.15f, AltarTopHeight = 1.15f, ChaliceScale = 1.6f;

        // Great Hall: the stair head stands free in the north-west quarter (between the window bays and the west pillar
        // row, clear of the armoury on the north wall), its arch turned east toward the nave
        public static readonly Vector3 HallEntrancePosition = new Vector3(-24f, 0f, 12f);
        public const float HallEntranceYaw = -90f;
        public static readonly Vector3 HallArrivalPoint = new Vector3(-17.5f, 0.5f, 12f);
        public const float HallArrivalYaw = 90f;

        public const string ArchitectureRoot = "Vault_Architecture";
        public const string PropsRoot = "Vault_Props";
        public const string LightsRoot = "Vault_Lights";
        public const string PuzzleRoot = "Founders_Chalice";
        public const string AltarName = "Chalice_Altar";
        public const string GuardianName = "Founders_Guardian";
        public const string SealName = "Great_Seal";
        public const string SealTriggerName = "Seal_Boundary";
        public const string EntrySlabName = "Vault_Entry_Slab";
        public const string EntryTriggerName = "Vault_Entry_Trigger";
        public const string ExitDoorName = "Door_Vault_CastleHall";
        public const string RewardChestName = "Vault_Reward_Chest";
        public const string PassageName = "Founders_Passage";
        public const string GuardianFightName = "Guardian_Fight";

        private static bool HasArg(string flag) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), flag) >= 0;

        public static void BatchSetup()
        {
            bool ok = true;
            try
            {
                SetupAll(HasArg(ForceFlag));
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                ok = false;
            }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void SetupAll(bool forceVault)
        {
            ImportModels();
            if (forceVault || AssetDatabase.LoadAssetAtPath<SceneAsset>(FoundersVaultZone.ScenePath) == null) BuildVaultScene();
            else Debug.Log("[FoundersVaultSetup] The vault scene exists; left as it is (use " + ForceFlag + " to rebuild).");
            AddHallEntrance();
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[FoundersVaultSetup] Done.");
        }

        #region Materials and models

        private static Material Existing(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);

        /// <summary>A Village Triplanar material of our own, made once from the vault gold as a template.</summary>
        private static Material Own(string name, Color color, string detailGuid, float tile, float glow = 0f, float smooth = 0.1f, float shine = 0f)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material m = Existing(path);
            if (m == null)
            {
                System.IO.Directory.CreateDirectory(MaterialFolder);
                Material template = Existing("Assets/Materials/Vault/M_Vault_Gold.mat");
                m = new Material(template) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            if (!string.IsNullOrEmpty(detailGuid))
            {
                Texture tex = AssetDatabase.LoadAssetAtPath<Texture>(AssetDatabase.GUIDToAssetPath(detailGuid));
                if (tex != null) m.SetTexture("_BaseMap", tex);
            }
            m.SetFloat("_TileSize", tile);
            m.SetFloat("_Glow", glow);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Shine", shine);
            if (glow > 0f) m.SetColor("_EmissionColor", color * glow);
            EditorUtility.SetDirty(m);
            return m;
        }

        private const string DetailIron = "53cfb4a067580b84a80e92fea0ebf8c3";
        private const string DetailGlass = "8ca0177ebe3ce014d945f94aaed341ca";
        private const string DetailPlaster = "5382cf43ac3c7a84cb3962ef9d62e424";
        private const string DetailWater = "284c1ac6e8fc2ee4e9f89b15b9fd92e7";
        private const string DetailFloor = "63e913f74f6867b47b0cdc63e135642e";

        private static Dictionary<string, Material> materials;

        private static Dictionary<string, Material> Materials()
        {
            if (materials != null) return materials;
            materials = new Dictionary<string, Material>
            {
                { "FV_Gold", Existing("Assets/Materials/Vault/M_Vault_Gold.mat") },
                { "FV_Ruby", Existing("Assets/Materials/Vault/M_Vault_Ruby.mat") },
                { "FV_Iron", Existing("Assets/Materials/Vault/M_Vault_IronDark.mat") },
                { "FV_Silver", Own("M_FV_Silver", new Color(0.80f, 0.82f, 0.86f), DetailIron, 0.5f, 0f, 0.45f, 1f) },
                { "FV_Glass", Own("M_FV_Glass", new Color(0.82f, 0.90f, 0.95f), DetailGlass, 0.5f, 0.15f, 0.6f, 1f) },
                { "FV_Crimson", Own("M_FV_Crimson", new Color(0.85f, 0.06f, 0.10f), DetailWater, 0.5f, 1.2f, 0.5f) },
                { "FV_RuneGlow", Own("M_FV_RuneGlow", new Color(1f, 0.48f, 0.12f), DetailIron, 0.5f, 1.4f) },
                { "FV_Clay", Own("M_FV_Clay", new Color(0.66f, 0.45f, 0.30f), DetailPlaster, 0.4f, 0f, 0.05f) },
                { "FV_Water", Own("M_FV_Water", new Color(0.60f, 0.78f, 0.88f), DetailWater, 0.4f, 0.1f, 0.6f, 1f) },
                { "FV_SealStone", Existing("Assets/Materials/NewZones/M_Dun_StoneTrim.mat") },
                { "FV_SealRune", Own("M_FV_SealRune", new Color(0.50f, 0.80f, 1f), DetailIron, 0.5f, 1.6f) },
                { "FV_HallWall", Existing("Assets/Materials/Doors/M_Door_Stone.mat") }, // the hall stone needs UVs; the door stone is triplanar
                { "FV_DoorStone", Existing("Assets/Materials/Doors/M_Door_Stone.mat") },
                { "FV_DoorStoneTrim", Existing("Assets/Materials/Doors/M_Door_StoneTrim.mat") },
                { "FV_StairStone", Existing("Assets/Materials/Doors/M_Stair_Stone.mat") },
                { "FV_Void", Existing("Assets/Materials/Doors/M_Door_Passage.mat") },
            };
            return materials;
        }

        private static void ImportModels()
        {
            materials = null;
            Dictionary<string, Material> mats = Materials();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ModelFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;
                importer.globalScale = 1f;
                importer.useFileScale = true;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importCameras = false;
                importer.importLights = false;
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

        private static GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/" + name + ".fbx");
        private static GameObject Pack(string name) => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/LowPolyVillageAll/Models/" + name + ".FBX");

        #endregion

        #region Vault scene

        private static Scene OpenFrameworkScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(FoundersVaultZone.ScenePath) == null)
            {
                AssetDatabase.CopyAsset(FrameworkScenePath, FoundersVaultZone.ScenePath);
                AssetDatabase.Refresh();
            }
            Scene scene = EditorSceneManager.OpenScene(FoundersVaultZone.ScenePath, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(FrameworkRoots, root.name) < 0) Object.DestroyImmediate(root);
            }
            return scene;
        }

        private static void BuildVaultScene()
        {
            Scene scene = OpenFrameworkScene();
            Transform arch = Root(scene, ArchitectureRoot);
            Transform props = Root(scene, PropsRoot);
            Transform lights = Root(scene, LightsRoot);
            Transform puzzle = Root(scene, PuzzleRoot);

            BuildArchitecture(arch);
            BuildProps(props);
            BuildPuzzle(puzzle);
            BuildLights(scene, lights);
            BuildSpawnsAndExit(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, FoundersVaultZone.ScenePath);
            Debug.Log("[FoundersVaultSetup] Built " + FoundersVaultZone.ScenePath);
        }

        private static Transform Root(Scene scene, string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go.transform;
        }

        private static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void BuildArchitecture(Transform arch)
        {
            Material floor = Existing("Assets/Materials/NewZones/M_Dun_FloorTile.mat");
            Material wall = Existing("Assets/Materials/NewZones/M_Dun_StoneWall.mat");
            Material trim = Existing("Assets/Materials/NewZones/M_Dun_StoneTrim.mat");

            Cube("Vault_Floor", arch, new Vector3(0f, -0.5f, 0f), new Vector3(HalfWidth * 2f + 2f, 1f, HalfLength * 2f + 2f), floor);
            float h = WallHeight;
            Cube("Vault_Wall_West", arch, new Vector3(-HalfWidth - 0.5f, h / 2f, 0f), new Vector3(1f, h, HalfLength * 2f + 2f), wall);
            Cube("Vault_Wall_East", arch, new Vector3(HalfWidth + 0.5f, h / 2f, 0f), new Vector3(1f, h, HalfLength * 2f + 2f), wall);
            Cube("Vault_Wall_North", arch, new Vector3(0f, h / 2f, HalfLength + 0.5f), new Vector3(HalfWidth * 2f, h, 1f), wall);
            // South wall in two pieces around the stair opening (4 m wide)
            float side = HalfWidth - 2f;
            Cube("Vault_Wall_South_L", arch, new Vector3(-2f - side / 2f, h / 2f, -HalfLength - 0.5f), new Vector3(side, h, 1f), wall);
            Cube("Vault_Wall_South_R", arch, new Vector3(2f + side / 2f, h / 2f, -HalfLength - 0.5f), new Vector3(side, h, 1f), wall);
            Cube("Vault_Stair_Lintel", arch, new Vector3(0f, h - 1f, -HalfLength - 0.5f), new Vector3(4f, 2f, 1f), wall);
            // Skirting trim along the long walls
            Cube("Vault_Trim_West", arch, new Vector3(-HalfWidth + 0.1f, 0.25f, 0f), new Vector3(0.4f, 0.5f, HalfLength * 2f), trim, false);
            Cube("Vault_Trim_East", arch, new Vector3(HalfWidth - 0.1f, 0.25f, 0f), new Vector3(0.4f, 0.5f, HalfLength * 2f), trim, false);

            // Stairs up out of the vault: stone steps climbing south into a dark well
            Transform stairs = new GameObject("Vault_Stairs_Up").transform;
            stairs.SetParent(arch, false);
            Material step = Existing("Assets/Materials/Doors/M_Stair_Stone.mat");
            for (int i = 0; i < 6; i++)
            {
                float y = 0.22f * (i + 1);
                Cube("Step_" + i, stairs, new Vector3(0f, y / 2f, -HalfLength - 0.2f - 0.5f * i), new Vector3(3.8f, y, 0.5f), step, false);
            }
            Cube("Stair_Well_Dark", stairs, new Vector3(0f, 3f, -HalfLength - 3.6f), new Vector3(4f, 6f, 0.2f),
                Existing("Assets/Materials/Doors/M_Door_Passage.mat"), false);
            Cube("Stair_Cheek_L", stairs, new Vector3(-2.3f, h / 2f, -HalfLength - 2f), new Vector3(0.6f, h, 3.6f), wall);
            Cube("Stair_Cheek_R", stairs, new Vector3(2.3f, h / 2f, -HalfLength - 2f), new Vector3(0.6f, h, 3.6f), wall);

            // The entry slab: stands open in the wall until the Guardian seals it on the first visit
            GameObject slab = Cube(EntrySlabName, arch, new Vector3(0f, 2.4f, -HalfLength + 0.2f), new Vector3(4.2f, 4.8f, 0.6f), trim);
            slab.SetActive(false);
        }

        private static GameObject Place(GameObject source, string name, Transform parent, Vector3 pos, float yaw, float targetHeight = 0f, float scale = 1f)
        {
            if (source == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (targetHeight > 0f)
            {
                Bounds b = WorldBounds(go);
                if (b.size.y > 0.01f) scale = targetHeight / b.size.y;
            }
            go.transform.localScale = Vector3.one * scale;
            // The pack's UCX_ collision meshes are not readable and break the runtime NavMesh: switch them off
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
            {
                if (child != null && child != go.transform && child.name.StartsWith("UCX_")) child.gameObject.SetActive(false);
            }
            // Sit on the floor (the placed point's height)
            Bounds after = WorldBounds(go);
            float floorY = parent != null ? parent.TransformPoint(pos).y : pos.y;
            if (after.size.y > 0.01f) go.transform.position += Vector3.up * (floorY - after.min.y);
            return go;
        }

        private static Bounds WorldBounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        private static void AddBoxCollider(GameObject go)
        {
            if (go == null) return;
            Bounds b = WorldBounds(go);
            var box = go.AddComponent<BoxCollider>();
            box.center = go.transform.InverseTransformPoint(b.center);
            Vector3 s = go.transform.lossyScale;
            box.size = new Vector3(b.size.x / Mathf.Max(0.0001f, s.x), b.size.y / Mathf.Max(0.0001f, s.y), b.size.z / Mathf.Max(0.0001f, s.z));
        }

        private static void BuildProps(Transform props)
        {
            // Four great pillars down the chamber, a ruined pair by the stairs
            foreach (Vector3 p in new[] { new Vector3(-7f, 0f, -2f), new Vector3(7f, 0f, -2f), new Vector3(-7f, 0f, 8f), new Vector3(7f, 0f, 8f) })
            {
                AddBoxCollider(Place(Pack("Pillar"), "Pillar", props, p, 0f, WallHeight));
            }
            AddBoxCollider(Place(Pack("Pillar_ruined_1"), "Pillar_Ruined", props, new Vector3(-9.5f, 0f, -14f), 30f, 3.2f));
            AddBoxCollider(Place(Pack("Pillar_ruined_2"), "Pillar_Ruined", props, new Vector3(9.5f, 0f, -14.5f), -20f, 2.6f));
            // Storage of the founders' day: barrels and crates against the walls
            AddBoxCollider(Place(Pack("Barrel"), "Barrel", props, new Vector3(-10.5f, 0f, -4f), 10f, 1.3f));
            AddBoxCollider(Place(Pack("Barrel"), "Barrel", props, new Vector3(-10.6f, 0f, -5.6f), 70f, 1.3f));
            AddBoxCollider(Place(Pack("Box_2"), "Crate", props, new Vector3(10.4f, 0f, -5f), 15f, 1.1f));
            AddBoxCollider(Place(Pack("Box_3"), "Crate", props, new Vector3(10.6f, 0f, 2.5f), -8f, 0.9f));
            Place(Pack("Rock_3"), "Rubble", props, new Vector3(-11f, 0f, 15.5f), 40f, 0.8f);
            Place(Pack("Rock_4"), "Rubble", props, new Vector3(11f, 0f, 16f), 160f, 0.7f);
            // Pale crystals in the north corners give the altar end its cold light
            Place(Pack("Crystal_2"), "Crystal", props, new Vector3(-10.8f, 0f, 16.5f), 15f, 1.6f);
            Place(Pack("Crystal_4"), "Crystal", props, new Vector3(10.8f, 0f, 16.4f), -30f, 1.4f);
        }

        private static void BuildPuzzle(Transform puzzle)
        {
            Material trim = Existing("Assets/Materials/NewZones/M_Dun_StoneTrim.mat");
            Material wall = Existing("Assets/Materials/NewZones/M_Dun_StoneWall.mat");

            // The altar: a long stone table on two plinths
            Transform altar = new GameObject(AltarName).transform;
            altar.SetParent(puzzle, false);
            altar.localPosition = AltarCentre;
            Cube("Altar_Top", altar, new Vector3(0f, AltarTopHeight - 0.15f, 0f), new Vector3(6.4f, 0.3f, 1.5f), trim);
            Cube("Altar_Plinth_L", altar, new Vector3(-2.3f, (AltarTopHeight - 0.3f) / 2f, 0f), new Vector3(1.2f, AltarTopHeight - 0.3f, 1.2f), wall);
            Cube("Altar_Plinth_R", altar, new Vector3(2.3f, (AltarTopHeight - 0.3f) / 2f, 0f), new Vector3(1.2f, AltarTopHeight - 0.3f, 1.2f), wall);
            Cube("Altar_Step", altar, new Vector3(0f, 0.08f, -1.1f), new Vector3(7.2f, 0.16f, 0.9f), trim);

            // The five chalices, left to right as the catalog orders them
            IReadOnlyList<ChaliceDefinitionSO> chalices = LoadChalices();
            for (int i = 0; i < chalices.Count; i++)
            {
                ChaliceDefinitionSO c = chalices[i];
                float x = (i - (chalices.Count - 1) / 2f) * ChaliceSpacing;
                GameObject model = Model("Chalice_" + c.ChaliceId);
                GameObject go = model != null ? (GameObject)PrefabUtility.InstantiatePrefab(model) : GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "Chalice_" + c.AltarSlot + "_" + c.ChaliceId;
                go.transform.SetParent(altar, false);
                go.transform.localPosition = new Vector3(x, AltarTopHeight, 0.1f);
                go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // fronts toward the hall side (-Z)
                go.transform.localScale = Vector3.one * ChaliceScale; // read at the game camera's distance
                Collider old = go.GetComponent<Collider>();
                if (old != null) Object.DestroyImmediate(old);
                var click = go.AddComponent<BoxCollider>();
                click.center = new Vector3(0f, 0.25f, 0f);
                click.size = new Vector3(0.6f, 0.6f, 0.6f);
            }

            // Candles at the altar ends
            Material wax = Own("M_FV_Wax", new Color(0.95f, 0.90f, 0.78f), DetailPlaster, 0.3f, 0.3f);
            foreach (float x in new[] { -3f, 3f })
            {
                Cube("Candle", altar, new Vector3(x, AltarTopHeight + 0.18f, 0.35f), new Vector3(0.12f, 0.36f, 0.12f), wax, false);
            }

            // The Guardian: the founder's ghostly knight beside the altar
            GameObject ghost = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/Characters/Visual_NPC_Aldric_Ghost.prefab");
            Transform guardian = new GameObject(GuardianName).transform;
            guardian.SetParent(puzzle, false);
            guardian.localPosition = AltarCentre + new Vector3(4.6f, 0f, 0.4f);
            guardian.localRotation = Quaternion.Euler(0f, 200f, 0f);
            if (ghost != null)
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(ghost, guardian);
                visual.name = "Visual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
            }
            var guardianClick = guardian.gameObject.AddComponent<CapsuleCollider>();
            guardianClick.center = new Vector3(0f, 1.4f, 0f);
            guardianClick.height = 2.8f;
            guardianClick.radius = 0.6f;
            var barkAnchor = new GameObject("Bark_Anchor").transform;
            barkAnchor.SetParent(guardian, false);
            barkAnchor.localPosition = new Vector3(0f, 3.4f, 0f);

            // The Great Seal across the threshold, and the trigger that watches it
            GameObject sealModel = Model("Great_Seal");
            if (sealModel != null)
            {
                var seal = (GameObject)PrefabUtility.InstantiatePrefab(sealModel);
                seal.name = SealName;
                seal.transform.SetParent(puzzle, false);
                seal.transform.localPosition = SealCentre + Vector3.up * 0.005f;
            }
            var sealTrigger = new GameObject(SealTriggerName);
            sealTrigger.transform.SetParent(puzzle, false);
            sealTrigger.transform.localPosition = SealCentre + new Vector3(0f, 1.5f, -1.5f);
            sealTrigger.layer = 2;
            var sealBox = sealTrigger.AddComponent<BoxCollider>();
            sealBox.isTrigger = true;
            sealBox.size = new Vector3(HalfWidth * 2f, 3f, 1.5f);

            // First steps inside: the entry trigger (spec A), just past the stair foot
            var entry = new GameObject(EntryTriggerName);
            entry.transform.SetParent(puzzle, false);
            entry.transform.localPosition = new Vector3(0f, 1.5f, -6f);
            entry.layer = 2;
            var entryBox = entry.AddComponent<BoxCollider>();
            entryBox.isTrigger = true;
            entryBox.size = new Vector3(HalfWidth * 2f, 3f, 2f);

            // Reward chest and the founder's passage, hidden until the right chalice is drunk
            GameObject chestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath("fbd4d42de1087f341b2e50b8a912d5b7"));
            if (chestPrefab != null)
            {
                var chest = (GameObject)PrefabUtility.InstantiatePrefab(chestPrefab, puzzle);
                chest.name = RewardChestName;
                chest.transform.localPosition = new Vector3(-7.5f, 0f, 14.5f);
                chest.transform.localRotation = Quaternion.Euler(0f, 160f, 0f);
                // The founder's reward: 100 gold and nothing else (Vili 2026-11-30)
                var reward = chest.GetComponentInChildren<ChestRewardInteraction>(true);
                if (reward == null)
                {
                    // The chest prefab is only the model; scenes add the reward (as the Tower's chest does)
                    if (chest.GetComponentInChildren<Collider>(true) == null) AddBoxCollider(chest);
                    reward = chest.AddComponent<ChestRewardInteraction>();
                }
                if (reward != null)
                {
                    var so = new SerializedObject(reward);
                    SetInt(so, "goldReward", RewardGold);
                    SerializedProperty item = so.FindProperty("itemReward");
                    if (item != null) item.objectReferenceValue = null;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                chest.SetActive(false);
            }

            Transform passage = new GameObject(PassageName).transform;
            passage.SetParent(puzzle, false);
            passage.localPosition = new Vector3(7.5f, 0f, HalfLength - 0.1f);
            Cube("Passage_Dark", passage, new Vector3(0f, 2f, 0f), new Vector3(2.6f, 4f, 0.2f), Existing("Assets/Materials/Doors/M_Door_Passage.mat"), false);
            Cube("Passage_Lintel", passage, new Vector3(0f, 4.2f, -0.15f), new Vector3(3.4f, 0.5f, 0.5f), trim, false);
            Cube("Passage_Jamb_L", passage, new Vector3(-1.5f, 2f, -0.15f), new Vector3(0.4f, 4f, 0.5f), trim, false);
            Cube("Passage_Jamb_R", passage, new Vector3(1.5f, 2f, -0.15f), new Vector3(0.4f, 4f, 0.5f), trim, false);
            var passageDoor = new GameObject("Passage_Trigger");
            passageDoor.transform.SetParent(passage, false);
            passageDoor.transform.localPosition = new Vector3(0f, 1.5f, -0.6f);
            var passageBox = passageDoor.AddComponent<BoxCollider>();
            passageBox.isTrigger = true;
            passageBox.size = new Vector3(2.6f, 3f, 1.2f);
            var passageTeleporter = passageDoor.AddComponent<DoorTeleporter>();
            passageTeleporter.InitializeSceneTeleporter(FoundersVaultZone.HallSceneName, FoundersVaultZone.SpawnHallFromVault,
                "CastleHall", "Take the Founder's Passage", 3.5f, true);
            passage.gameObject.SetActive(false);

            WirePuzzle(puzzle, slab: null);
        }

        /// <summary>Puts the puzzle's components on the objects built above and links them.</summary>
        private static void WirePuzzle(Transform puzzle, GameObject slab)
        {
            GameObject entrySlab = slab;
            if (entrySlab == null)
            {
                foreach (GameObject r in puzzle.gameObject.scene.GetRootGameObjects())
                {
                    Transform t = r.transform.Find(EntrySlabName);
                    if (t != null) { entrySlab = t.gameObject; break; }
                }
            }

            Transform altar = puzzle.Find(AltarName);
            if (altar != null)
            {
                foreach (Transform child in altar)
                {
                    if (!child.name.StartsWith("Chalice_")) continue;
                    string[] parts = child.name.Split(new[] { '_' }, 3);
                    if (parts.Length < 3) continue;
                    var chalice = child.gameObject.AddComponent<ChaliceInteractable>();
                    chalice.ChaliceId = parts[2];
                }
            }

            Transform guardianT = puzzle.Find(GuardianName);
            VaultGuardian guardian = null;
            if (guardianT != null)
            {
                guardian = guardianT.gameObject.AddComponent<VaultGuardian>();
                guardian.BarkAnchor = guardianT.Find("Bark_Anchor");
            }

            Transform entry = puzzle.Find(EntryTriggerName);
            if (entry != null) entry.gameObject.AddComponent<VaultEntryTrigger>();
            Transform seal = puzzle.Find(SealTriggerName);
            if (seal != null) seal.gameObject.AddComponent<SealBoundaryTrigger>();

            // The Guardian's fighting form: a spectral skeleton knight, one elite on a 12 x 12 grid
            var fightGo = new GameObject(GuardianFightName);
            fightGo.transform.SetParent(puzzle, false);
            fightGo.transform.localPosition = new Vector3(0f, 0f, 2f);
            var fight = fightGo.AddComponent<DungeonRoomController>();
            fight.roomLocation = "FoundersVault";
            fight.roomKey = "FoundersGuardian";
            fight.maxEnemiesInFight = 1;
            fight.gridWidth = 12;
            fight.gridHeight = 12;
            fight.fitGridAroundPlayer = true;
            fight.gridAreaXZ = new Rect(-HalfWidth + 0.5f, -HalfLength + 1f, HalfWidth * 2f - 1f, HalfLength * 2f - 2f);
            // No exit barriers: the entry slab (shown by the vault while the Guardian is hostile) already shuts the stairs
            GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/Enemies/Enemy_SkeletonGuard.prefab");
            if (enemyPrefab != null)
            {
                var boss = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab, fightGo.transform);
                boss.name = "Boss_Founders_Guardian";
                boss.transform.position = AltarCentre + new Vector3(4.6f, 0f, -1.5f);
                boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                var unit = boss.GetComponent<Combat.EnemyUnit>();
                if (unit != null)
                {
                    var so = new SerializedObject(unit);
                    SetInt(so, "maxHP", 45); SetInt(so, "currentHP", 45); SetInt(so, "armorClass", 15);
                    SetInt(so, "attackBonus", 5); SetInt(so, "damageDiceCount", 1); SetInt(so, "damageDiceSides", 10); SetInt(so, "damageDiceBonus", 3);
                    SerializedProperty name = so.FindProperty("unitName");
                    if (name != null) name.stringValue = ChaliceVaultTexts.GuardianName;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                boss.SetActive(false);
                fight.roomEnemies.Add(boss);
            }

            var controller = puzzle.gameObject.AddComponent<ChaliceVaultController>();
            controller.Guardian = guardian;
            controller.EntrySlab = entrySlab;
            Transform chest = puzzle.Find(RewardChestName);
            controller.RewardChest = chest != null ? chest.gameObject : null;
            Transform passage = puzzle.Find(PassageName);
            controller.Passage = passage != null ? passage.gameObject : null;
            controller.GuardianFight = fight;
            puzzle.gameObject.AddComponent<ChaliceVaultDebug>();
        }

        private static void SetInt(SerializedObject so, string field, int value)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p != null) p.intValue = value;
        }

        private static IReadOnlyList<ChaliceDefinitionSO> LoadChalices()
        {
            var list = new List<ChaliceDefinitionSO>();
            foreach (string guid in AssetDatabase.FindAssets("t:ChaliceDefinitionSO", new[] { "Assets/Resources/" + ChaliceCatalog.ResourcesFolder }))
            {
                var c = AssetDatabase.LoadAssetAtPath<ChaliceDefinitionSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (c != null) list.Add(c);
            }
            list.Sort((a, b) => a.AltarSlot.CompareTo(b.AltarSlot));
            return list;
        }

        private static void Point(Transform parent, string name, Vector3 pos, Color color, float range, float intensity, bool flicker, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (flicker) go.AddComponent<LightFlicker>().Amount = 0.1f;
        }

        private static void BuildLights(Scene scene, Transform lights)
        {
            Color torch = new Color(1f, 0.62f, 0.30f);
            Point(lights, "Torch_SW", new Vector3(-HalfWidth + 0.6f, 3.4f, -10f), torch, 11f, 2.2f, true);
            Point(lights, "Torch_SE", new Vector3(HalfWidth - 0.6f, 3.4f, -10f), torch, 11f, 2.2f, true);
            Point(lights, "Torch_W", new Vector3(-HalfWidth + 0.6f, 3.4f, 3f), torch, 11f, 2f, true);
            Point(lights, "Torch_E", new Vector3(HalfWidth - 0.6f, 3.4f, 3f), torch, 11f, 2f, true);
            Point(lights, "Altar_Candles", AltarCentre + new Vector3(0f, 2.2f, -0.8f), new Color(1f, 0.78f, 0.45f), 9f, 2.6f, true, true);
            Point(lights, "Seal_Glow", SealCentre + new Vector3(0f, 0.8f, 0f), new Color(0.45f, 0.72f, 1f), 7f, 1.4f, false);
            Point(lights, "Crystal_Cold", new Vector3(0f, 5f, 16f), new Color(0.55f, 0.75f, 1f), 16f, 0.8f, false);

            // Torch sconces as small trim blocks on the walls
            Material iron = Existing("Assets/Materials/Vault/M_Vault_IronDark.mat");
            Material glow = Own("M_FV_TorchFlame", new Color(1f, 0.55f, 0.15f), DetailIron, 0.5f, 2f);
            foreach (Transform t in lights)
            {
                if (!t.name.StartsWith("Torch_")) continue;
                Cube("Sconce", lights, t.localPosition + Vector3.down * 0.5f, new Vector3(0.25f, 0.5f, 0.25f), iron, false);
                Cube("Flame", lights, t.localPosition + Vector3.down * 0.15f, new Vector3(0.18f, 0.28f, 0.18f), glow, false);
            }

            RenderSettings.sun = null;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            Color ambient = new Color(0.20f, 0.22f, 0.30f);
            RenderSettings.ambientSkyColor = ambient;
            RenderSettings.ambientEquatorColor = ambient * 0.7f;
            RenderSettings.ambientGroundColor = ambient * 0.4f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.05f, 0.05f, 0.08f);
            RenderSettings.fogDensity = 0.012f;

            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name != "Main Camera") continue;
                Camera cam = r.GetComponent<Camera>();
                if (cam == null) continue;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.05f, 0.05f, 0.08f);
            }
        }

        private static void BuildSpawnsAndExit(Scene scene)
        {
            var spawn = new GameObject(FoundersVaultZone.SpawnFromHall);
            SceneManager.MoveGameObjectToScene(spawn, scene);
            spawn.transform.position = ArrivalPoint;
            spawn.transform.rotation = Quaternion.identity;

            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name != "PlayerHero") continue;
                r.transform.SetPositionAndRotation(ArrivalPoint, Quaternion.identity);
            }

            // Climbing the stairs back up: the walk trigger on the bottom steps
            var exit = new GameObject(ExitDoorName);
            SceneManager.MoveGameObjectToScene(exit, scene);
            exit.transform.position = new Vector3(0f, 1.5f, -HalfLength - 1.2f);
            var box = exit.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(3.8f, 3f, 1.6f);
            var door = exit.AddComponent<DoorTeleporter>();
            door.InitializeSceneTeleporter(FoundersVaultZone.HallSceneName, FoundersVaultZone.SpawnHallFromVault, "CastleHall",
                "Climb the stairs to The Great Hall", 4.5f, true);
        }

        #endregion

        #region Great Hall entrance

        private static void AddHallEntrance()
        {
            Scene scene = EditorSceneManager.OpenScene(FrameworkScenePath, OpenSceneMode.Single);
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == FoundersVaultZone.HallEntranceRoot || r.name == FoundersVaultZone.SpawnHallFromVault) Object.DestroyImmediate(r);
            }

            var root = new GameObject(FoundersVaultZone.HallEntranceRoot);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = HallEntrancePosition;
            // Built facing -Z (arch side) and then turned as a whole

            GameObject model = Model("Vault_Stair_Head");
            if (model != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                inst.name = HallDoorsSetup.StairsModelName; // the hall's stair exits carry this name (like the Tower stairs)
                inst.transform.localPosition = Vector3.zero;
                // Turn it so its deep side (the arch) points into the hall (-Z): try the four quarter turns
                float bestYaw = 0f, bestZ = float.MaxValue;
                for (int q = 0; q < 4; q++)
                {
                    inst.transform.localRotation = Quaternion.Euler(0f, q * 90f, 0f);
                    float z = WorldBounds(inst).center.z;
                    if (z < bestZ) { bestZ = z; bestYaw = q * 90f; }
                }
                inst.transform.localRotation = Quaternion.Euler(0f, bestYaw, 0f);
            }

            // Solid stone only (back slab, cheek walls, arch piers); the way in under the arch stays walkable
            AddSolid(root.transform, "Solid_Back", new Vector3(0f, 3.25f, 0.25f), new Vector3(6f, 6.5f, 0.5f));
            AddSolid(root.transform, "Solid_Cheek_L", new Vector3(-2.6f, 2.4f, -2f), new Vector3(0.8f, 4.8f, 4.5f));
            AddSolid(root.transform, "Solid_Cheek_R", new Vector3(2.6f, 2.4f, -2f), new Vector3(0.8f, 4.8f, 4.5f));
            AddSolid(root.transform, "Solid_Pier_L", new Vector3(-1.95f, 1.5f, -4.55f), new Vector3(0.9f, 3f, 0.9f));
            AddSolid(root.transform, "Solid_Pier_R", new Vector3(1.95f, 1.5f, -4.55f), new Vector3(0.9f, 3f, 0.9f));

            // Walking in under the arch onto the top step takes the party down
            var trigger = new GameObject("Door_Hall_FoundersVault_Trigger");
            trigger.transform.SetParent(root.transform, false);
            trigger.transform.localPosition = new Vector3(0f, 1.5f, -2.9f);
            var box = trigger.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2.8f, 3f, 1.6f);
            var door = trigger.AddComponent<DoorTeleporter>();
            door.InitializeSceneTeleporter(FoundersVaultZone.SceneName, FoundersVaultZone.SpawnFromHall, "FoundersVault",
                "Descend into the Founder's Vault", 4.5f, true);

            root.transform.rotation = Quaternion.Euler(0f, HallEntranceYaw, 0f);

            var light = new GameObject("Stair_Light");
            light.transform.SetParent(root.transform, false);
            light.transform.localPosition = new Vector3(0f, 3.4f, -2.2f);
            Light l = light.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.55f, 0.72f, 1f);
            l.range = 7f;
            l.intensity = 1.6f;
            l.shadows = LightShadows.None;

            var spawn = new GameObject(FoundersVaultZone.SpawnHallFromVault);
            SceneManager.MoveGameObjectToScene(spawn, scene);
            spawn.transform.position = HallArrivalPoint;
            spawn.transform.rotation = Quaternion.Euler(0f, HallArrivalYaw, 0f);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[FoundersVaultSetup] Great Hall: stair head added at " + HallEntrancePosition);
        }

        private static void AddSolid(Transform parent, string name, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.AddComponent<BoxCollider>().size = size;
        }

        #endregion

        #region Review shots

        public const string ShotFolder = @"D:\Unity\_shots\2026-11-30_founders-vault";

        /// <summary>Batch: renders review shots of the vault and the hall entrance into <see cref="ShotFolder"/>.</summary>
        public static void BatchShots()
        {
            bool ok = true;
            try { CaptureShots(ShotFolder); }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void CaptureShots(string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(FoundersVaultZone.ScenePath, OpenSceneMode.Single);
            Shot(folder, "vault_overview", new Vector3(0f, 1f, 0f), 55f, 0f, 34f, 50f);
            Shot(folder, "vault_from_stairs", new Vector3(0f, 1.5f, 4f), 22f, 0f, 20f, 55f);
            Shot(folder, "vault_altar", AltarCentre + new Vector3(0f, 1.2f, 0f), 18f, 0f, 6.5f, 45f);
            Shot(folder, "vault_chalices_close", AltarCentre + new Vector3(0f, AltarTopHeight + 0.2f, 0f), 12f, 0f, 3.2f, 40f);
            Shot(folder, "vault_seal", SealCentre, 50f, 20f, 13f, 50f);
            Shot(folder, "vault_guardian", AltarCentre + new Vector3(4.6f, 1.4f, 0.4f), 15f, 200f, 6f, 45f);

            EditorSceneManager.OpenScene(FrameworkScenePath, OpenSceneMode.Single);
            Shot(folder, "hall_entrance", HallEntrancePosition + new Vector3(3f, 2.5f, 0f), 25f, -90f, 16f, 50f);
            Shot(folder, "hall_topdown", new Vector3(0f, 0f, 0f), 89f, 0f, 95f, 50f);
            Shot(folder, "hall_entrance_wide", HallEntrancePosition + new Vector3(4f, 2f, 0f), 40f, -60f, 30f, 55f);
            Debug.Log("[FoundersVaultSetup] Shots written to " + folder);
        }

        private static void Shot(string folder, string name, Vector3 look, float pitch, float yaw, float distance, float fov)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.farClipPlane = 400f;
            cam.fieldOfView = fov;
            go.transform.SetPositionAndRotation(look - rot * Vector3.forward * distance, rot);
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
        }

        #endregion

        private static void AddToBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (list.Exists(s => s.path == FoundersVaultZone.ScenePath)) return;
            list.Add(new EditorBuildSettingsScene(FoundersVaultZone.ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
