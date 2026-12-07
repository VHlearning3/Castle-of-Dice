using System.Collections.Generic;
using CastleOfTheD20.Core;
using CastleOfTheD20.DevTools;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Builds Assets/Scenes/Test/AnimationTest.unity: a ground, a light, a camera and an AnimationTestBench
    /// listing every animated character with its real prefab. The animator state names are baked here
    /// because the state machine is only readable in the editor. Re-run after adding a character or
    /// changing a controller. The scene is deliberately left out of Build Settings.
    /// </summary>
    public static class AnimationTestSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Test/AnimationTest.unity";
        private const string GroundMaterialPath = "Assets/Scenes/Test/AnimationTest_Ground.mat";

        private const string PlayerHero = "Assets/PREFABS/Players/PlayerHero.prefab";
        private const string Npcs = "Assets/PREFABS/NPCs/";
        private const string Visuals = "Assets/PREFABS/Characters/";

        private struct Def
        {
            public string name, group, path, child, note;
            public bool weapons;
            public CharacterClassType heroClass;
        }

        private const string Players = "Assets/PREFABS/Players/";
        private const string EnemiesV2 = "Assets/PREFABS/Characters/EnemiesV2/";
        private const string NpcUbc = "Assets/PREFABS/Characters/NPC_UBC/";
        private const string NewZones = "Assets/PREFABS/Characters/NewZones/";
        private const string Legacy = LegacyHeroModels.Folder + "/";
        private const string Compare = AnimationTestBench.CompareGroup;

        private static readonly Def[] Defs =
        {
            // Heroes: the models inside PlayerHero, as the game shows them
            new Def { name = "Sir Roland the Brave", group = "Heroes", path = PlayerHero, child = "Knight_Model", heroClass = CharacterClassType.Warrior, note = "Sword and shield are saved on his hand bones in PlayerHero." },
            new Def { name = "Scholar Elisa Star-Eye", group = "Heroes", path = PlayerHero, child = "Mage_Model", weapons = true, heroClass = CharacterClassType.Mage, note = "Staff attached from HeroWeaponMounts, as in the game." },
            new Def { name = "Sylvaine the Veiled", group = "Heroes", path = PlayerHero, child = "Rogue_Model", weapons = true, heroClass = CharacterClassType.Rogue, note = "Daggers attached from HeroWeaponMounts, as in the game." },
            new Def { name = "Captain Bram \"Powderbeard\" Vance", group = "Heroes", path = PlayerHero, child = "Pirate_Model", heroClass = CharacterClassType.Pirate },
            new Def { name = "Sister Maren", group = "Heroes", path = PlayerHero, child = "Cleric_Model", heroClass = CharacterClassType.Cleric },
            new Def { name = "Kestrel Thornwood", group = "Heroes", path = PlayerHero, child = "Ranger_Model", heroClass = CharacterClassType.Ranger },
            new Def { name = "Grisa Stonejaw", group = "Heroes", path = PlayerHero, child = "Barbarian_Model", heroClass = CharacterClassType.Barbarian },
            new Def { name = "Fennick Larkspur", group = "Heroes", path = PlayerHero, child = "Bard_Model", heroClass = CharacterClassType.Bard },
            new Def { name = "Wren of the Blackfen", group = "Heroes", path = PlayerHero, child = "Druid_Model", heroClass = CharacterClassType.Druid },
            new Def { name = "Vesper Hale", group = "Heroes", path = PlayerHero, child = "Warlock_Model", heroClass = CharacterClassType.Warlock },

            // NPCs
            // Old vs new hero models, in pairs (old first). Old = frozen copy in Assets/Art/_Legacy/Heroes
            // (see LegacyHeroModels), new = the live PlayerHero model. Add a pair when a hero is remodelled.
            new Def { name = "Elisa - OLD", group = Compare, path = Legacy + "Legacy_Elisa_Web.prefab", heroClass = CharacterClassType.Mage, note = "Gemini's web model (2026-12-06 to 2026-12-07), staff saved in her hand. The UBC model before it is still Legacy_Elisa.prefab." },
            new Def { name = "Elisa - NEW", group = Compare, path = PlayerHero, child = "Mage_Model", weapons = true, heroClass = CharacterClassType.Mage, note = "Tripo sculpt baked to 12.6k, own face texture (2026-12-07)." },
            new Def { name = "Bram - OLD", group = Compare, path = Legacy + "Legacy_Bram.prefab", heroClass = CharacterClassType.Pirate, note = "Model and blunderbuss before the web remodel." },
            new Def { name = "Bram - NEW", group = Compare, path = PlayerHero, child = "Pirate_Model", heroClass = CharacterClassType.Pirate, note = "Baked from the 70k high poly (master 2026-12-06)." },
            new Def { name = "Kestrel - OLD", group = Compare, path = Legacy + "Legacy_Kestrel.prefab", heroClass = CharacterClassType.Ranger, note = "Gemini's UBC ranger." },
            new Def { name = "Kestrel - NEW", group = Compare, path = PlayerHero, child = "Ranger_Model", heroClass = CharacterClassType.Ranger, note = "The ranger elf (master 2026-12-07)." },
            new Def { name = "Fennick - OLD", group = Compare, path = Legacy + "Legacy_Fennick.prefab", heroClass = CharacterClassType.Bard, note = "Gemini's UBC bard." },
            new Def { name = "Fennick - NEW", group = Compare, path = PlayerHero, child = "Bard_Model", heroClass = CharacterClassType.Bard, note = "Gemini's web bard with the lute (master 2026-12-07)." },
            new Def { name = "Maren - OLD", group = Compare, path = Legacy + "Legacy_Maren.prefab", heroClass = CharacterClassType.Cleric, note = "Gemini's UBC cleric." },
            new Def { name = "Maren - NEW", group = Compare, path = PlayerHero, child = "Cleric_Model", heroClass = CharacterClassType.Cleric, note = "New Sister Maren with her own mace (master 2026-12-07)." },

            new Def { name = "Wren - OLD", group = Compare, path = Legacy + "Legacy_Wren.prefab", heroClass = CharacterClassType.Druid, note = "Gemini's UBC druid with the library antler staff." },
            new Def { name = "Wren - NEW", group = Compare, path = PlayerHero, child = "Druid_Model", heroClass = CharacterClassType.Druid, note = "New Wren with her own antler staff (master 2026-12-07)." },
            new Def { name = "Grisa - OLD", group = Compare, path = Legacy + "Legacy_Grisa.prefab", heroClass = CharacterClassType.Barbarian, note = "Gemini's UBC orc woman, the barbarian hero until 2026-12-07." },
            new Def { name = "Grisa - NEW", group = Compare, path = PlayerHero, child = "Barbarian_Model", heroClass = CharacterClassType.Barbarian, note = "The Orc Warrior: Vili's Tripo sculpt baked high to low, own axe (OrcWarriorHeroSetup, 2026-12-07)." },
            new Def { name = "Vesper - OLD", group = Compare, path = Legacy + "Legacy_Vesper.prefab", heroClass = CharacterClassType.Warlock, note = "Gemini's UBC warlock with the library tome in the right hand." },
            new Def { name = "Vesper - NEW", group = Compare, path = PlayerHero, child = "Warlock_Model", heroClass = CharacterClassType.Warlock, note = "Vili's Tripo sculpt baked high to low, own chained tome in the left hand (master 2026-12-07)." },

            new Def { name = "Baldur the Smith", group = "NPCs", path = Npcs + "NPC_Baldur_Smith.prefab" },
            new Def { name = "Barnaby", group = "NPCs", path = Npcs + "NPC_Barnaby_3dmodel.prefab" },
            new Def { name = "Mirabel", group = "NPCs", path = Npcs + "NPC_Mirabel_3dmodel.prefab" },
            new Def { name = "Elder Othelia", group = "NPCs", path = Npcs + "NPC_Othelia_3dmodel.prefab" },
            new Def { name = "Old Hermit", group = "NPCs", path = Npcs + "NPC_Forest_Hermit.prefab", note = "Sits on a log in the Whispering Woods." },
            new Def { name = "Elf Waitress", group = "NPCs", path = Npcs + "NPC_Elf_Waitress.prefab", note = "Walks between the tables in the Foaming Tankard." },
            new Def { name = "The Blonde Elf", group = "NPCs", path = "Assets/Characters/BlondeElf/BlondeElf.prefab", note = "Tavern; gives the Mirror Twin quest." },
            new Def { name = "Patron: Elder", group = "NPCs", path = Npcs + "Tavern/Patron_Elder.prefab", note = "Tavern patrons share NPC_Tavern_Patron_Animator." },
            new Def { name = "Patron: Farmer", group = "NPCs", path = Npcs + "Tavern/Patron_Farmer.prefab" },
            new Def { name = "Patron: Lass", group = "NPCs", path = Npcs + "Tavern/Patron_Lass.prefab" },
            new Def { name = "Patron: Sellsword", group = "NPCs", path = Npcs + "Tavern/Patron_Sellsword.prefab" },
            new Def { name = "Pip the Peddler (ghost)", group = "NPCs", path = Visuals + "Visual_NPC_Pip_Ghost.prefab", note = "Floats in place; talk and trade only." },
            new Def { name = "Sir Aldric (ghost)", group = "NPCs", path = Visuals + "Visual_NPC_Aldric_Ghost.prefab", note = "Castle Hall and the Founder's Vault." },
            new Def { name = "Granny Bramble", group = "NPCs", path = NewZones + "Visual_GrannyBramble.prefab", note = "Blackfen Marsh." },
            new Def { name = "Elowen", group = "NPCs", path = NewZones + "Visual_Elowen.prefab", note = "Elowen's Tower." },
            new Def { name = "Tilda", group = "NPCs", path = "Assets/Resources/VargraveCharacters/Visual_Tilda.prefab", note = "Spawned at run time in Vargrave." },
            new Def { name = "Prisoner A", group = "NPCs", path = NewZones + "Visual_PrisonerA.prefab", note = "Vargrave Undercroft." },
            new Def { name = "Prisoner B", group = "NPCs", path = NewZones + "Visual_PrisonerB.prefab", note = "Vargrave Undercroft." },

            // Enemies
            new Def { name = "Giant Cellar Rat", group = "Enemies", path = Visuals + "Visual_Enemy_Rat.prefab" },
            new Def { name = "Rotting Zombie", group = "Enemies", path = Visuals + "Visual_Enemy_Zombie.prefab" },
            new Def { name = "Skeleton Guard", group = "Enemies", path = Visuals + "Visual_Enemy_Skeleton.prefab" },
            new Def { name = "Skeleton Archer", group = "Enemies", path = Visuals + "Visual_Enemy_SkeletonArcher.prefab", note = "The guard's model with a bow; Attack is the bow shot." },
            new Def { name = "Curse Cultist", group = "Enemies", path = Visuals + "Visual_Enemy_Cultist.prefab" },
            new Def { name = "Mimic", group = "Enemies", path = Visuals + "Visual_Enemy_Mimic.prefab" },
            new Def { name = "Grey Wolf", group = "Enemies", path = Visuals + "Visual_Enemy_Wolf.prefab" },
            new Def { name = "Moonfang Wolf", group = "Enemies", path = EnemiesV2 + "Visual_Enemy_MoonfangWolf.prefab", note = "Elderwood; the grey wolf's controller." },
            new Def { name = "Thornling", group = "Enemies", path = EnemiesV2 + "Visual_Enemy_Thornling.prefab", note = "Elderwood." },
            new Def { name = "Dead Miner", group = "Enemies", path = EnemiesV2 + "Visual_Enemy_DeadMiner.prefab", note = "Ironridge Mine; the zombie's controller." },
            new Def { name = "Cave Bat Swarm", group = "Enemies", path = EnemiesV2 + "Visual_Enemy_CaveBatSwarm.prefab", note = "Ironridge Mine." },
            new Def { name = "Bat Swarm", group = "Enemies", path = EnemiesV2 + "Visual_Enemy_BatSwarm.prefab", note = "Vargrave." },
            new Def { name = "Bog Wisp", group = "Enemies", path = EnemiesV2 + "Visual_Enemy_BogWisp.prefab", note = "Blackfen Marsh." },
            new Def { name = "Pact Acolyte", group = "Enemies", path = EnemiesV2 + "Visual_Enemy_PactAcolyte.prefab", note = "Archive Cellars." },
            new Def { name = "Bound Tome", group = "Enemies", path = EnemiesV2 + "Visual_Enemy_BoundTome.prefab", note = "Archive Cellars." },
            new Def { name = "Smuggler Cutthroat", group = "Enemies", path = EnemiesV2 + "Visual_Enemy_SmugglerCutthroat.prefab", note = "Smugglers' Grotto." },
            new Def { name = "Smuggler Powderman", group = "Enemies", path = EnemiesV2 + "Visual_Enemy_SmugglerPowderman.prefab", note = "Smugglers' Grotto." },
            new Def { name = "Gourdling", group = "Enemies", path = NpcUbc + "Visual_Gourdling.prefab", note = "Blackfen Marsh." },
            new Def { name = "Lantern Acolyte", group = "Enemies", path = NpcUbc + "Visual_LanternAcolyte.prefab", note = "Elowen's Tower." },
            new Def { name = "Hollow Reaper", group = "Enemies", path = NpcUbc + "Visual_HollowReaper.prefab", note = "Blackfen Marsh." },
            new Def { name = "Pumpkin Brute", group = "Enemies", path = NpcUbc + "Visual_PumpkinBrute.prefab", note = "Vargrave Undercroft." },
            new Def { name = "Bomb Gourd", group = "Enemies", path = NewZones + "Visual_Pumpkin_Tall.prefab", note = "Enemy_BombGourd uses this model." },
            new Def { name = "Crown-Lantern", group = "Enemies", path = NewZones + "Visual_Pumpkin_Grin.prefab", note = "Enemy_CrownLantern uses this model (Mother Hollow's lantern)." },
            new Def { name = "Orc Barbarian", group = "Enemies", path = Visuals + "Visual_Orc_Barbarian.prefab", note = "New model (2026-12-06). Not placed in the game yet." },

            // Bosses
            new Def { name = "Cursed Commander", group = "Bosses", path = Visuals + "Visual_Boss_CursedCommander.prefab" },
            new Def { name = "Shadow Witch", group = "Bosses", path = Visuals + "Visual_Boss_Malakor.prefab", note = "Also her mirror image." },
            new Def { name = "Gargoyle King (stage 1)", group = "Bosses", path = Visuals + "Visual_Boss_Golem_Stage1.prefab" },
            new Def { name = "Gargoyle King (Stone Form)", group = "Bosses", path = Visuals + "Visual_Boss_Golem_Stage2.prefab" },
            new Def { name = "Mirror Twin", group = "Bosses", path = "Assets/Characters/MirrorTwin/MirrorTwin.prefab", note = "Secret boss in the Tower's mirror room." },
            new Def { name = "Lord Casimir Vargrave", group = "Bosses", path = NewZones + "Visual_Casimir.prefab" },
            new Def { name = "Mother Hollow", group = "Bosses", path = NewZones + "Visual_MotherHollow.prefab", note = "Vargrave Undercroft throne." },
            new Def { name = "Lord Aldous Vargrave", group = "Bosses", path = NewZones + "Visual_Mummy.prefab", note = "Skull Cave entrance." },
        };

        private static readonly string[,] Missing =
        {
            { "Village cat", "no rig; VillageCat.cs only breathes and meows" },
            { "Pumpkin Witch", "Visual_Pumpkin_Witch has a rig but no scene or enemy uses it yet" },
        };

        [MenuItem("CastleOfDice/Build Animation Test Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            EditorUtility.DisplayDialog("Animation Test", "Built " + ScenePath + ".\nPress Play to try the animations.", "OK");
        }

        /// <summary>Batch entry point: -executeMethod CastleOfTheD20.Editor.AnimationTestSceneBuilder.Build</summary>
        public static void Build()
        {
            System.IO.Directory.CreateDirectory("Assets/Scenes/Test");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.66f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.44f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.21f, 0.18f);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.17f, 0.2f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;
            cam.fieldOfView = 40f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 3f, -8f), Quaternion.Euler(15f, 0f, 0f));

            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            light.color = new Color(1f, 0.95f, 0.86f);
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, 150f, 0f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, 0f, 12f);
            ground.transform.localScale = new Vector3(8f, 1f, 6f);
            ground.GetComponent<Renderer>().sharedMaterial = GroundMaterial();

            GameObject benchGo = new GameObject("AnimationTestBench");
            AnimationTestBench bench = benchGo.AddComponent<AnimationTestBench>();
            bench.viewCamera = cam;
            bench.entries = BuildEntries();
            bench.missing = new AnimationTestBench.MissingEntry[Missing.GetLength(0)];
            for (int i = 0; i < Missing.GetLength(0); i++)
                bench.missing[i] = new AnimationTestBench.MissingEntry { displayName = Missing[i, 0], reason = Missing[i, 1] };

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[AnimationTest] Built {ScenePath} with {bench.entries.Length} characters.");
        }

        /// <summary>
        /// Batch entry point: -executeMethod CastleOfTheD20.Editor.AnimationTestSceneBuilder.UpdateEntries
        /// Opens the existing scene and replaces only the bench's character list (entries and missing),
        /// leaving the camera, light, ground and any hand edits as they are.
        /// </summary>
        public static void UpdateEntries()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            AnimationTestBench bench = Object.FindFirstObjectByType<AnimationTestBench>();
            if (bench == null)
            {
                Debug.LogError("[AnimationTest] No AnimationTestBench in " + ScenePath + ".");
                return;
            }
            bench.entries = BuildEntries();
            bench.missing = new AnimationTestBench.MissingEntry[Missing.GetLength(0)];
            for (int i = 0; i < Missing.GetLength(0); i++)
                bench.missing[i] = new AnimationTestBench.MissingEntry { displayName = Missing[i, 0], reason = Missing[i, 1] };
            EditorUtility.SetDirty(bench);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[AnimationTest] Updated {ScenePath}: {bench.entries.Length} characters.");
        }

        private static AnimationTestBench.Entry[] BuildEntries() => BuildEntries(null);

        /// <summary>Bench entries for every Def, or only those of <paramref name="onlyGroup"/> when given.</summary>
        internal static AnimationTestBench.Entry[] BuildEntries(string onlyGroup)
        {
            List<AnimationTestBench.Entry> list = new List<AnimationTestBench.Entry>();
            foreach (Def d in Defs)
            {
                if (onlyGroup != null && d.group != onlyGroup) continue;
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(d.path);
                if (prefab == null)
                {
                    Debug.LogWarning($"[AnimationTest] Missing prefab {d.path}, skipping {d.name}.");
                    continue;
                }

                AnimationTestBench.Entry e = new AnimationTestBench.Entry
                {
                    displayName = d.name,
                    group = d.group,
                    prefab = prefab,
                    modelChild = d.child,
                    attachHeroWeapons = d.weapons,
                    heroClass = d.heroClass,
                    note = d.note,
                };

                Transform model = string.IsNullOrEmpty(d.child) ? prefab.transform : FindDeep(prefab.transform, d.child);
                Animator animator = model != null ? model.GetComponentInChildren<Animator>(true) : null;
                AnimatorController controller = animator != null ? AsController(animator.runtimeAnimatorController) : null;
                if (controller == null)
                    Debug.LogWarning($"[AnimationTest] {d.name} has no AnimatorController.");
                else
                {
                    List<string> names = new List<string>();
                    List<string> paths = new List<string>();
                    AnimatorControllerLayer layer = controller.layers[0];
                    CollectStates(layer.stateMachine, layer.name, names, paths);
                    e.stateNames = names.ToArray();
                    e.statePaths = paths.ToArray();
                }
                list.Add(e);
            }
            return list.ToArray();
        }

        private static AnimatorController AsController(RuntimeAnimatorController rac)
        {
            AnimatorOverrideController over = rac as AnimatorOverrideController;
            return over != null ? over.runtimeAnimatorController as AnimatorController : rac as AnimatorController;
        }

        private static void CollectStates(AnimatorStateMachine sm, string prefix, List<string> names, List<string> paths)
        {
            foreach (ChildAnimatorState cs in sm.states)
            {
                names.Add(cs.state.name);
                paths.Add(prefix + "." + cs.state.name);
            }
            foreach (ChildAnimatorStateMachine sub in sm.stateMachines)
                CollectStates(sub.stateMachine, prefix + "." + sub.stateMachine.name, names, paths);
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindDeep(parent.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private static Material GroundMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(GroundMaterialPath);
            if (mat != null) return mat;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader != null ? shader : Shader.Find("Standard"));
            mat.SetColor("_BaseColor", new Color(0.36f, 0.34f, 0.3f));
            mat.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(mat, GroundMaterialPath);
            return mat;
        }
    }
}
