using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// The story content of "A Rose for Vargrave" in the five zone scenes: doors and spawn points in story order
    /// (Forest -> Blackfen Marsh -> Vargrave Manor / Elowen's Tower / the Skull Gate -> Vargrave Undercroft -> Manor), the
    /// people (placeholder figures with name labels where no model exists yet, Vili's mummy), the fights with the new
    /// enemies (cultists of the Hollow Harvest, Vili's three pumpkins, Lord Aldous the mummy, Mother Hollow) and the
    /// letters. Everything goes under one root per scene, "Vargrave_Content", replaced on a rerun; the Skull Gate scene
    /// keeps everything else as it is. Called by NewZonesSceneSetup.BatchBuild.
    /// </summary>
    public static class NewZonesContent
    {
        public const string RootName = "Vargrave_Content";
        private const float S = NewZonesSceneSetup.ZoneScale;
        private const string EnemyModelFolder = NewZonesSceneSetup.ModelFolder + "/Enemies";
        private const string CharacterFolder = "Assets/Characters/NewZones";
        private const string VisualFolder = "Assets/PREFABS/Characters/NewZones";
        private const string ItemFolder = "Assets/Resources/Items";

        public static void BuildAll()
        {
            BuildItems();
            BuildCreatureVisuals();
            BuildSwamp();
            BuildManor();
            BuildTower();
            BuildSkullGate();
            BuildUndercroft();
            AssetDatabase.SaveAssets();
        }

        #region Scene helpers

        private static Scene Open(string sceneName, out Transform root)
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/" + sceneName + ".unity", OpenSceneMode.Single);
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == RootName) UnityEngine.Object.DestroyImmediate(go);
            }
            var r = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(r, scene);
            root = r.transform;
            Physics.SyncTransforms();
            return scene;
        }

        private static void Save(Scene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[NewZonesContent] Content built in " + scene.path);
        }

        /// <summary>Probe coordinates (Blender metres) to world: scaled, on the highest ground below <paramref name="fromY"/>.</summary>
        private static Vector3 W(float x, float z, float fromY = 40f, float scale = S)
        {
            var p = new Vector3(x * scale, 0f, z * scale);
            p.y = Ground(p, fromY);
            return p;
        }

        private static float Ground(Vector3 at, float fromY)
        {
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(at.x, fromY, at.z), Vector3.down, fromY + 20f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            foreach (RaycastHit h in hits)
            {
                if (h.point.y > best) best = h.point.y;
            }
            return best > float.MinValue ? best : 0f;
        }

        private static Quaternion Yaw(float degrees) => Quaternion.Euler(0f, degrees, 0f);

        private static Quaternion Facing(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 0.001f ? Quaternion.LookRotation(d) : Quaternion.identity;
        }

        private static GameObject Spawn(Transform root, string name, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(pos + Vector3.up * 0.5f, rot);
            return go;
        }

        /// <summary>A walk-in door to another zone (its sign and braziers are built at runtime by ZoneExitSign).</summary>
        private static DoorTeleporter Door(Transform root, string name, Vector3 pos, Quaternion rot, Vector3 size, string scene, string spawn,
            string zone, string prompt, string requiredFlag = "", string lockedMessage = "")
        {
            var go = new GameObject(name);
            go.layer = 2;
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(pos + Vector3.up * size.y * 0.5f, rot);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            var door = go.AddComponent<DoorTeleporter>();
            door.InitializeSceneTeleporter(scene, spawn, zone, prompt, 4.5f, true);
            var so = new SerializedObject(door);
            so.FindProperty("requiredStoryFlag").stringValue = requiredFlag;
            so.FindProperty("lockedMessage").stringValue = lockedMessage;
            so.ApplyModifiedPropertiesWithoutUndo();
            return door;
        }

        private static VargraveNpc Npc(Transform root, VargraveNpc.Kind kind, string name, Vector3 pos, Quaternion rot, GameObject body,
            float radius = 0.7f, float height = 2.6f)
        {
            var go = new GameObject("NPC_" + name.Replace(' ', '_').Replace("'", ""));
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(pos, rot);
            if (body != null)
            {
                body.transform.SetParent(go.transform, false);
                body.transform.SetSiblingIndex(0);
            }
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, height * 0.5f, 0f);
            col.height = height;
            col.radius = radius;
            var npc = go.AddComponent<VargraveNpc>();
            var so = new SerializedObject(npc);
            so.FindProperty("kind").enumValueIndex = (int)kind;
            so.FindProperty("displayName").stringValue = name;
            so.FindProperty("promptMessage").stringValue = VargraveNpc.Prompt(kind, name);
            so.ApplyModifiedPropertiesWithoutUndo();
            return npc;
        }

        /// <summary>A character's low-poly model (BlenderSources/NewZones_npcs_build.py) with the name over the head.</summary>
        private static GameObject Person(string key, string label, float scale = 1f)
        {
            GameObject v = CreatureVisual(key, scale);
            Bounds b = RenderBounds(v);
            Label(v.transform, label, (b.size.y > 0.1f ? b.size.y / Mathf.Max(0.01f, scale) : 2.6f) + 0.35f);
            return v;
        }

        /// <summary>Elowen is a ghost: her colours pale toward moonlight blue and glow softly, like Pip and Sir Aldric.</summary>
        private static GameObject Ghost(GameObject v)
        {
            foreach (Renderer r in v.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponent<TMPro.TextMeshPro>() != null) continue;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    Color c = mats[i].HasProperty("_BaseColor") ? mats[i].GetColor("_BaseColor") : Color.white;
                    Color pale = Color.Lerp(c, new Color(0.62f, 0.8f, 1f), 0.55f);
                    mats[i] = Lit("Ghost_" + mats[i].name, pale, pale * 0.45f);
                }
                r.sharedMaterials = mats;
            }
            return v;
        }

        private static void Note(Transform root, string id, Vector3 pos, float yaw)
        {
            LoreNote note = LoreNote.Create(id, pos, yaw, root);
            note.gameObject.name = "LoreNote_" + id;
        }

        private static void SetRef(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A fight: the enemies stand where they are (inactive until it starts unless shown), a trigger starts it.</summary>
        private static DungeonRoomController Fight(Transform root, string key, string location, Vector3 triggerPos, Vector3 triggerSize,
            Rect area, int grid, List<GameObject> enemies, bool walkIn, bool show, string bossId = "")
        {
            var go = new GameObject("Fight_" + key);
            go.transform.SetParent(root, false);
            go.transform.position = triggerPos + Vector3.up * triggerSize.y * 0.5f;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = triggerSize;
            // fights that start from a conversation (the mummy, Mother Hollow) are not walked into
            box.enabled = walkIn;
            var room = go.AddComponent<DungeonRoomController>();
            room.roomLocation = location;
            room.roomKey = key;
            room.bossIdentifier = bossId;
            room.roomEnemies = enemies;
            room.exitBarriers = new List<GameObject>();
            room.showEnemiesBeforeFight = show;
            room.maxEnemiesInFight = enemies.Count;
            room.generateGridOnCombat = true;
            room.gridWidth = grid;
            room.gridHeight = grid;
            room.gridTileSize = 1.6f;
            room.fitGridAroundPlayer = true;
            room.gridAreaXZ = area;
            room.gridCenterOffset = new Vector3(area.center.x - go.transform.position.x, 0f, area.center.y - go.transform.position.z);
            foreach (GameObject e in enemies) e.transform.SetParent(go.transform, true);
            EditorUtility.SetDirty(room);
            return room;
        }

        /// <summary>Invisible walls on the edge of an outdoor zone (layer 2: no clicks, but the hero cannot walk off the map).</summary>
        private static void Bounds(Transform root, float half, float height = 12f)
        {
            var g = new GameObject("Zone_Bounds");
            g.transform.SetParent(root, false);
            foreach (var (pos, size) in new[]
            {
                (new Vector3(half, height * 0.5f, 0f), new Vector3(1f, height, half * 2f)),
                (new Vector3(-half, height * 0.5f, 0f), new Vector3(1f, height, half * 2f)),
                (new Vector3(0f, height * 0.5f, half), new Vector3(half * 2f, height, 1f)),
                (new Vector3(0f, height * 0.5f, -half), new Vector3(half * 2f, height, 1f)),
            })
            {
                var w = new GameObject("Bound");
                w.layer = 2;
                w.transform.SetParent(g.transform, false);
                w.transform.localPosition = pos;
                w.AddComponent<BoxCollider>().size = size;
            }
        }

        private static Material Lit(string name, Color color, Color emission = default)
        {
            Directory.CreateDirectory(CharacterFolder + "/Materials");
            string path = CharacterFolder + "/Materials/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.15f);
            if (emission.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            return m;
        }

        #endregion

        #region Items

        private static void BuildItems()
        {
            Item(VargraveDialogues.GarlicCharmId, "GarlicCharm", "Garlic Charm", "Mirabel's grandmother's charm: a braid of garlic on a red string. Silly, she says. Wear it anyway.");
            Item(VargraveDialogues.RoseBroochId, "RoseBrooch", "Elowen's Rose Brooch", "A silver rose with one red enamel petal. Lord Casimir would know it anywhere.");
            Item(VargraveDialogues.FamilyKeyId, "VargraveKey", "Vargrave Family Key", "An old iron key with a grey wolf on its bow. It opens the stairs behind the Skull Gate.");
            Item(VargraveDialogues.DawnlightId, "DawnlightFormula", "Dawnlight Formula", "Elowen's notes on the Dawnlight Elixir: sunrise in a bottle. Half of the recipe is missing.");
        }

        private static void Item(string id, string icon, string itemName, string description)
        {
            string path = ItemFolder + "/Item_" + id + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<Data.ItemSO>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<Data.ItemSO>();
                AssetDatabase.CreateAsset(item, path);
            }
            // 256 px icons from Tools/Icons/gen_vargrave_items.js
            string iconPath = "Assets/UI/Sprites/UI_Icon_" + icon + ".png";
            if (AssetImporter.GetAtPath(iconPath) is TextureImporter ti && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
            var so = new SerializedObject(item);
            so.FindProperty("itemID").stringValue = id;
            so.FindProperty("itemName").stringValue = itemName;
            so.FindProperty("description").stringValue = description;
            so.FindProperty("itemType").intValue = 3; // quest item, like the Black Trident
            so.FindProperty("isConsumable").boolValue = false;
            so.FindProperty("itemIcon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);
        }

        #endregion

        #region Creatures (Vili's mummy and pumpkins)

        private sealed class Creature
        {
            public string Key;      // FBX name
            public float Height;    // target height in metres
            public string MoveTake; // Walk or Hop
            public string Folder = VisualFolder;
            public float Yaw;       // turns a model whose front is not +Z after import
            public string PrefabPath => Folder + "/Visual_" + Key + ".prefab";
        }

        private static readonly Creature[] Creatures =
        {
            new Creature { Key = "Mummy", Height = 2.7f, MoveTake = "Walk" },
            new Creature { Key = "Pumpkin_Grin", Height = 1.35f, MoveTake = "Hop" },
            new Creature { Key = "Pumpkin_Tall", Height = 1.45f, MoveTake = "Hop" },
            new Creature { Key = "Pumpkin_Witch", Height = 2.6f, MoveTake = "Hop" },
            // the people of the subplot (BlenderSources/NewZones_npcs_build.py), heights with hats, collars and staffs
            new Creature { Key = "Casimir", Yaw = 180f, Height = 2.8f, MoveTake = "Walk" },
            new Creature { Key = "Elowen", Yaw = 180f, Height = 2.5f, MoveTake = "Walk" },
            new Creature { Key = "GrannyBramble", Yaw = 180f, Height = 2.55f, MoveTake = "Walk" },
            new Creature { Key = "MotherHollow", Yaw = 180f, Height = 3.25f, MoveTake = "Walk" },
            new Creature { Key = "PrisonerA", Yaw = 180f, Height = 2.55f, MoveTake = "Walk" },
            new Creature { Key = "PrisonerB", Yaw = 180f, Height = 2.35f, MoveTake = "Walk" },
            // Tilda sleeps in the village, which is built at runtime: her visual lives in Resources
            new Creature { Key = "Tilda", Yaw = 180f, Height = 2.3f, MoveTake = "Walk", Folder = VargraveNpc.ResourcesVisualFolder },
        };

        private static void BuildCreatureVisuals()
        {
            Directory.CreateDirectory(VisualFolder);
            Directory.CreateDirectory(VargraveNpc.ResourcesVisualFolder);
            Directory.CreateDirectory(CharacterFolder);
            AssetDatabase.Refresh();
            foreach (Creature c in Creatures) BuildCreature(c);
            foreach (string prop in new[] { "Sarcophagus_Base", "Sarcophagus_Lid" })
            {
                string fbx = EnemyModelFolder + "/" + prop + ".fbx";
                if (AssetImporter.GetAtPath(fbx) is ModelImporter mi)
                {
                    RemapMaterials(mi, prop);
                    mi.importAnimation = false;
                    mi.animationType = ModelImporterAnimationType.None;
                    mi.isReadable = true; // their mesh colliders feed the runtime NavMesh
                    mi.bakeAxisConversion = true;
                    mi.SaveAndReimport();
                }
            }
        }

        private static void RemapMaterials(ModelImporter importer, string key)
        {
            string json = Path.Combine(EnemyModelFolder, key + "_materials.json");
            if (!File.Exists(json)) return;
            var data = JsonUtility.FromJson<NewZonesSceneSetup.ZoneData>(File.ReadAllText(json));
            foreach (NewZonesSceneSetup.MatData m in data.materials)
            {
                Color c = new Color(m.color[0], m.color[1], m.color[2]).gamma;
                Color e = new Color(m.emission[0], m.emission[1], m.emission[2]);
                Material mat = Lit(m.name, c, e.maxColorComponent > 0f ? e.gamma * 0.6f : default);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), mat);
            }
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }

        private static void BuildCreature(Creature c)
        {
            string fbx = EnemyModelFolder + "/" + c.Key + ".fbx";
            if (!(AssetImporter.GetAtPath(fbx) is ModelImporter importer))
            {
                Debug.LogError("[NewZonesContent] Missing " + fbx + " (run BlenderSources/NewZones_enemies_export.py)");
                return;
            }
            RemapMaterials(importer, c.Key);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            importer.bakeAxisConversion = true;
            importer.clipAnimations = new ModelImporterClipAnimation[0];
            importer.SaveAndReimport();
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                string n = clip.name.Contains("|") ? clip.name.Substring(clip.name.LastIndexOf('|') + 1) : clip.name;
                clip.name = n;
                clip.loopTime = n.EndsWith("Idle") || n.EndsWith("Walk") || n.EndsWith("Hop");
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            var byRole = new Dictionary<string, AnimationClip>();
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(fbx))
            {
                if (!(o is AnimationClip clip) || clip.name.StartsWith("__preview__")) continue;
                foreach (string role in new[] { "Idle", "Walk", "Hop", "Attack", "Death" })
                    if (clip.name.EndsWith(role)) byRole[role] = clip;
            }
            Debug.Log($"[NewZonesContent] {c.Key}: clips {string.Join(", ", byRole.Keys)}");

            string controllerPath = CharacterFolder + "/" + c.Key + "_Animator.controller";
            AssetDatabase.DeleteAsset(controllerPath);
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            foreach (string p in new[] { "Attack", "Die", "TakeHit", "CastSpell" }) ctrl.AddParameter(p, AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idle = sm.AddState("Idle");
            idle.motion = byRole.TryGetValue("Idle", out AnimationClip ic) ? ic : null;
            sm.defaultState = idle;
            AnimatorState move = sm.AddState("Move");
            move.motion = byRole.TryGetValue(c.MoveTake, out AnimationClip mc) ? mc : idle.motion;
            AnimatorStateTransition toMove = idle.AddTransition(move);
            toMove.hasExitTime = false; toMove.duration = 0.1f;
            toMove.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
            AnimatorStateTransition toIdle = move.AddTransition(idle);
            toIdle.hasExitTime = false; toIdle.duration = 0.1f;
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");
            AnimatorState attack = sm.AddState("Attack");
            attack.motion = byRole.TryGetValue("Attack", out AnimationClip ac) ? ac : null;
            foreach (string trig in new[] { "Attack", "CastSpell" })
            {
                AnimatorStateTransition t = sm.AddAnyStateTransition(attack);
                t.hasExitTime = false; t.duration = 0.05f;
                t.AddCondition(AnimatorConditionMode.If, 0f, trig);
            }
            AnimatorStateTransition back = attack.AddTransition(idle);
            back.hasExitTime = true; back.exitTime = 0.95f; back.duration = 0.1f;
            AnimatorState die = sm.AddState("Die");
            die.motion = byRole.TryGetValue("Death", out AnimationClip dc) ? dc : null;
            AnimatorStateTransition toDie = sm.AddAnyStateTransition(die);
            toDie.hasExitTime = false; toDie.duration = 0.05f; toDie.canTransitionToSelf = false;
            toDie.AddCondition(AnimatorConditionMode.If, 0f, "Die");

            // Feet-pivot visual: the model scaled to its game height, facing +Z
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var root = new GameObject("Visual_" + c.Key);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            model.transform.SetParent(root.transform, false);
            Bounds b = RenderBounds(model);
            float scale = b.size.y > 0.01f ? c.Height / b.size.y : 1f;
            model.transform.localScale = Vector3.one * scale;
            // the people from Low poly NPCs.blend come in facing -Z (unlike the mummy and pumpkins): turn them to +Z
            model.transform.localRotation = Quaternion.Euler(0f, c.Yaw, 0f) * model.transform.localRotation;
            b = RenderBounds(model);
            model.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            Animator anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>(); // no ?? on Unity objects (fake null)
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            PrefabUtility.SaveAsPrefabAsset(root, c.PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static Bounds RenderBounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        private static GameObject CreatureVisual(string key, float extraScale = 1f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VisualFolder + "/Visual_" + key + ".prefab");
            if (prefab == null) return new GameObject("Visuals");
            var v = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            v.name = "Visuals";
            v.transform.localScale = Vector3.one * extraScale;
            return v;
        }

        #endregion

        #region Enemies

        private enum Foe { Reaper, Acolyte, Gourdling, BombGourd, PumpkinBrute, Aldous, MotherHollow }

        /// <summary>One enemy of the subplot (script v2, section 8), standing at <paramref name="pos"/>, inactive.</summary>
        private static GameObject Enemy(Foe foe, string name, Vector3 pos, Quaternion rot)
        {
            float height;
            GameObject visual;
            var go = new GameObject(name) { tag = "Enemy" };
            // each enemy's own rules (2026-12-03): Combat/Enemies; the scenes built earlier were switched in place by EnemiesV2Setup
            EnemyUnit unit;
            switch (foe)
            {
                case Foe.Acolyte: unit = go.AddComponent<LanternAcolyteUnit>(); break;
                case Foe.BombGourd: unit = go.AddComponent<BombGourdUnit>(); break;
                case Foe.PumpkinBrute: unit = go.AddComponent<PumpkinBruteUnit>(); break;
                case Foe.Aldous: unit = go.AddComponent<MummyLordUnit>(); break;
                case Foe.MotherHollow: unit = go.AddComponent<MotherHollowBoss>(); break;
                default: unit = go.AddComponent<EnemyUnit>(); break;
            }
            string display; int hp, ac, bonus, move, range, dice, sides, dmgBonus;
            switch (foe)
            {
                case Foe.Reaper:
                    display = "Hollow Reaper"; hp = 22; ac = 13; bonus = 4; move = 3; range = 1; dice = 1; sides = 8; dmgBonus = 2;
                    visual = CultistVisual(new Color(0.78f, 0.33f, 0.06f), new Color(0.07f, 0.06f, 0.06f), 1f); height = 2.6f; break;
                case Foe.Acolyte:
                    display = "Lantern Acolyte"; hp = 18; ac = 12; bonus = 4; move = 3; range = 5; dice = 1; sides = 6; dmgBonus = 2;
                    visual = CultistVisual(new Color(0.12f, 0.1f, 0.1f), new Color(0.95f, 0.62f, 0.15f), 1f); height = 2.6f; break;
                case Foe.Gourdling:
                    display = "Gourdling"; hp = 12; ac = 11; bonus = 3; move = 5; range = 1; dice = 1; sides = 6; dmgBonus = 0;
                    visual = CreatureVisual("Pumpkin_Grin"); height = 1.4f; break;
                case Foe.BombGourd:
                    display = "Bomb Gourd"; hp = 10; ac = 10; bonus = 3; move = 4; range = 1; dice = 2; sides = 6; dmgBonus = 0;
                    visual = CreatureVisual("Pumpkin_Tall"); height = 1.5f; break;
                case Foe.PumpkinBrute:
                    display = "Pumpkin Brute"; hp = 38; ac = 13; bonus = 5; move = 3; range = 1; dice = 2; sides = 6; dmgBonus = 2;
                    visual = CreatureVisual("Pumpkin_Witch"); height = 2.6f; break;
                case Foe.Aldous:
                    display = VargraveDialogues.AldousName; hp = 50; ac = 13; bonus = 5; move = 3; range = 1; dice = 1; sides = 10; dmgBonus = 3;
                    visual = CreatureVisual("Mummy"); height = 2.7f; break;
                default:
                    display = VargraveDialogues.HollowName; hp = 55; ac = 14; bonus = 5; move = 3; range = 5; dice = 2; sides = 6; dmgBonus = 0;
                    visual = CreatureVisual("MotherHollow"); height = 3.2f; break;
            }
            go.transform.SetPositionAndRotation(pos + Vector3.up * height * 0.5f, rot);
            var col = go.AddComponent<CapsuleCollider>();
            col.height = height;
            col.radius = Mathf.Min(0.55f, height * 0.35f);
            visual.transform.SetParent(go.transform, false);
            visual.transform.localPosition = new Vector3(0f, -height * 0.5f, 0f);
            visual.transform.localRotation = Quaternion.identity;

            var so = new SerializedObject(unit);
            so.FindProperty("unitName").stringValue = display;
            so.FindProperty("maxHP").intValue = hp;
            so.FindProperty("currentHP").intValue = hp;
            so.FindProperty("armorClass").intValue = ac;
            so.FindProperty("movementRange").intValue = move;
            so.FindProperty("attackBonus").intValue = bonus;
            so.FindProperty("attackRange").intValue = range;
            so.FindProperty("damageDiceCount").intValue = dice;
            so.FindProperty("damageDiceSides").intValue = sides;
            so.FindProperty("damageDiceBonus").intValue = dmgBonus;
            so.FindProperty("attackDamage").intValue = Mathf.RoundToInt(dice * (sides + 1) * 0.5f) + dmgBonus;
            SerializedProperty dn = so.FindProperty("displayName");
            if (dn != null) dn.stringValue = display;
            Animator anim = visual.GetComponentInChildren<Animator>();
            if (anim != null) so.FindProperty("unitAnimator").objectReferenceValue = anim;
            so.ApplyModifiedPropertiesWithoutUndo();
            go.SetActive(false);
            return go;
        }

        /// <summary>The cultist model in the Hollow Harvest's colours.</summary>
        private static GameObject CultistVisual(Color robe, Color trim, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SetupRiggedEnemiesEditor.CultistVisualPath);
            if (prefab == null) return new GameObject("Visuals");
            var v = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            v.name = "Visuals";
            v.transform.localScale *= scale;
            string tag = ColorUtility.ToHtmlStringRGB(robe);
            foreach (Renderer r in v.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name;
                    if (n.Contains("Skin") || n.Contains("Eyes")) continue; // faces and glowing eyes stay as they are
                    Color c = n.Contains("Trim") ? trim : n.Contains("Shadow") ? robe * 0.35f : robe;
                    c.a = 1f;
                    Material copy = Lit("HH_" + n + "_" + tag, c);
                    if (mats[i].HasProperty("_BaseMap") && mats[i].GetTexture("_BaseMap") != null) copy.SetTexture("_BaseMap", mats[i].GetTexture("_BaseMap"));
                    mats[i] = copy;
                }
                r.sharedMaterials = mats;
            }
            return v;
        }

        #endregion

        #region Blackfen Marsh

        private static void BuildSwamp()
        {
            Scene scene = Open(VargraveZones.SwampScene, out Transform root);
            Vector3 arrive = W(1.1f, -26f);
            Spawn(root, VargraveZones.SpawnMarshFromForest, arrive, Yaw(0f)).AddComponent<StartSpawnPoint>();
            Door(root, "Door_Marsh_Forest", W(1.1f, -29.6f), Yaw(180f), new Vector3(6f, 4f, 2f), VargraveZones.ForestScene,
                VargraveZones.SpawnForestFromMarsh, "Forest", "Return to the Whispering Woods");

            // the ferry to the manor waits beside the bridge
            Vector3 ferry = W(6.6f, -7.6f);
            Door(root, "Door_Marsh_Ferry", ferry, Yaw(90f), new Vector3(3f, 4f, 3f), VargraveZones.ManorScene, VargraveZones.SpawnManorFromMarsh,
                "Manor", "Take the ferry to " + VargraveZones.ManorName, VargraveQuest.MetCasimirFlag,
                "The ferryman shakes his hood: \"No fares to the manor without an invitation, friend.\"");
            Boat(root, ferry + new Vector3(2.4f, 0f, 0f));
            Spawn(root, VargraveZones.SpawnMarshFromManor, W(4.6f, -8.2f), Yaw(270f));
            Note(root, "swamp_ferryman", W(5.4f, -9.6f) + Vector3.up * 0.05f, 30f);

            Door(root, "Door_Marsh_Tower", W(16.5f, -7f), Yaw(90f), new Vector3(3f, 4f, 6f), VargraveZones.TowerScene, VargraveZones.SpawnTowerFromMarsh,
                "AlchemistTower", "Follow the torches to " + VargraveZones.TowerName, VargraveQuest.SupperFlag,
                "Fog chokes the path east. Lord Vargrave said he would explain everything at supper first.");
            Spawn(root, VargraveZones.SpawnMarshFromTower, W(14.4f, -7f), Yaw(270f));

            Door(root, "Door_Marsh_SkullGate", W(10.8f, 15f), Yaw(0f), new Vector3(5f, 4f, 2.5f), VargraveZones.SkullScene, VargraveZones.SpawnSkullFromMarsh,
                "SkullCave", "Enter the deep fen: " + VargraveZones.SkullName, VargraveQuest.CasimirTakenFlag,
                "Black candle wax seals the path into the deep fen. The cult's note in Elowen's Tower will tell you where they went.");
            Spawn(root, VargraveZones.SpawnMarshFromSkull, W(10.2f, 12.2f), Yaw(180f));

            Vector3 granny = W(2.6f, 3.3f);
            Npc(root, VargraveNpc.Kind.GrannyBramble, VargraveDialogues.GrannyName, granny, Facing(granny, W(3.5f, -1.5f)), // toward the bridge end
                Person("GrannyBramble", VargraveDialogues.GrannyName));
            Note(root, "swamp_bramble_sign", W(1.3f, 1.1f) + Vector3.up * 0.05f, 10f);

            Vector3 casimir = W(2.0f, -10.4f);
            Npc(root, VargraveNpc.Kind.CasimirMarsh, VargraveDialogues.CasimirName, casimir, Facing(casimir, arrive),
                Person("Casimir", VargraveDialogues.CasimirName));

            var enemies = new List<GameObject>
            {
                Enemy(Foe.Reaper, "Marsh_Reaper_A", W(-2.6f, -13.2f), Facing(W(-2.6f, -13.2f), arrive)),
                Enemy(Foe.Reaper, "Marsh_Reaper_B", W(4.9f, -13.6f), Facing(W(4.9f, -13.6f), arrive)),
                Enemy(Foe.Gourdling, "Marsh_Gourdling", W(1.0f, -11.6f), Facing(W(1.0f, -11.6f), arrive)),
            };
            Fight(root, VargraveQuest.MarshRoomKey, "Swamp", W(1.2f, -18.5f), new Vector3(9f, 6f, 4f),
                new Rect(-12f * S, -27.5f * S, 26f * S, 22f * S), 12, enemies, true, true);
            Bounds(root, 29.5f * S);
            Palisade(root, 27.5f * S, -2.6f * S, 5.2f * S);
            Save(scene);
        }

        /// <summary>
        /// A ring of pointed timber stakes round the marsh (Vili 2026-10-29: wooden walls to fence the level in and stop
        /// the hero falling off), following the ground, with a gate gap in the south side where the path leaves for the
        /// woods. Wing walls run from the gate posts to the zone's edge, so the strip outside the ring stays closed.
        /// One combined mesh per side with the village pack's fence wood; the colliders are boxes on layer 2 (no clicks).
        /// </summary>
        private static void Palisade(Transform root, float half, float gapMinX, float gapMaxX)
        {
            Material wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/LowPolyVillageAll/Omat Materials/M_Fence.mat");
            var g = new GameObject("Marsh_Palisade");
            g.transform.SetParent(root, false);
            float edge = 29.5f * S;
            var runs = new List<(Vector3 a, Vector3 b)>
            {
                (new Vector3(-half, 0f, half), new Vector3(half, 0f, half)),
                (new Vector3(half, 0f, half), new Vector3(half, 0f, -half)),
                (new Vector3(-half, 0f, -half), new Vector3(-half, 0f, half)),
                (new Vector3(-half, 0f, -half), new Vector3(gapMinX, 0f, -half)),
                (new Vector3(gapMaxX, 0f, -half), new Vector3(half, 0f, -half)),
                (new Vector3(gapMinX, 0f, -half), new Vector3(gapMinX, 0f, -edge)),
                (new Vector3(gapMaxX, 0f, -half), new Vector3(gapMaxX, 0f, -edge)),
            };
            for (int i = 0; i < runs.Count; i++) StakeRun(g.transform, "Palisade_" + i, runs[i].a, runs[i].b, wood);
            // taller gate posts either side of the path
            foreach (float x in new[] { gapMinX, gapMaxX })
            {
                var at = new Vector3(x, 0f, -half);
                at.y = Ground(at, 40f);
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = "Palisade_GatePost";
                post.layer = 2;
                post.transform.SetParent(g.transform, false);
                post.transform.position = at + Vector3.up * 2.4f;
                post.transform.localScale = new Vector3(0.75f, 5.6f, 0.75f);
                post.GetComponent<Renderer>().sharedMaterial = wood;
            }
        }

        private static void StakeRun(Transform parent, string name, Vector3 a, Vector3 b, Material wood)
        {
            const float Spacing = 0.62f, Radius = 0.34f, ChunkLength = 4f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var go = new GameObject(name);
            go.layer = 2;
            go.transform.SetParent(parent, false);
            float length = Vector3.Distance(a, b);
            Vector3 dir = (b - a).normalized;
            int count = Mathf.Max(2, Mathf.CeilToInt(length / Spacing));
            var rng = new System.Random(name.Length * 7919 + (int)(a.x * 13f + a.z * 31f));
            for (int i = 0; i <= count; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)count);
                p.y = Ground(p, 40f) - 0.4f;
                float h = 3.6f + (float)rng.NextDouble() * 0.8f;
                float r = Radius * (0.85f + (float)rng.NextDouble() * 0.3f);
                float lean = ((float)rng.NextDouble() - 0.5f) * 0.12f;
                AddStake(verts, uvs, tris, p, h, r, lean, (float)rng.NextDouble() * 60f);
            }
            // two rails on each face tie the stakes together
            Vector3 inward = Vector3.Cross(Vector3.up, dir);
            for (int i = 0; i < count; i++)
            {
                Vector3 p0 = Vector3.Lerp(a, b, i / (float)count), p1 = Vector3.Lerp(a, b, (i + 1) / (float)count);
                p0.y = Ground(p0, 40f);
                p1.y = Ground(p1, 40f);
                foreach (float y in new[] { 0.9f, 2.4f })
                {
                    AddRail(verts, uvs, tris, p0 + Vector3.up * y + inward * 0.38f, p1 + Vector3.up * y + inward * 0.38f, inward);
                    AddRail(verts, uvs, tris, p0 + Vector3.up * y - inward * 0.38f, p1 + Vector3.up * y - inward * 0.38f, inward);
                }
            }
            var mesh = new Mesh { name = name + "_Mesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            const string Folder = "Assets/Models/NewZones/Palisade";
            Directory.CreateDirectory(Folder);
            string path = Folder + "/" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = wood;

            // colliders: a 6 m tall box per 4 m chunk, standing on the chunk's lowest ground
            int chunks = Mathf.Max(1, Mathf.CeilToInt(length / ChunkLength));
            for (int c = 0; c < chunks; c++)
            {
                Vector3 c0 = Vector3.Lerp(a, b, c / (float)chunks), c1 = Vector3.Lerp(a, b, (c + 1) / (float)chunks);
                Vector3 mid = (c0 + c1) * 0.5f;
                float low = Mathf.Min(Ground(c0, 40f), Mathf.Min(Ground(c1, 40f), Ground(mid, 40f)));
                var col = new GameObject("Palisade_Collider");
                col.layer = 2;
                col.transform.SetParent(go.transform, false);
                col.transform.SetPositionAndRotation(new Vector3(mid.x, low + 2.5f, mid.z), Quaternion.LookRotation(dir));
                col.AddComponent<BoxCollider>().size = new Vector3(0.9f, 7f, Vector3.Distance(c0, c1) + 0.4f);
            }
        }

        /// <summary>A six-sided stake with a pointed top, UVs wrapped round it in metres (the fence wood tiles evenly).</summary>
        private static void AddStake(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 foot, float height, float radius, float lean, float turn)
        {
            const int Sides = 6;
            float shaft = height - radius * 1.8f;
            var tilt = new Vector3(lean, 0f, lean * 0.5f);
            Vector3 top = foot + tilt + Vector3.up * height;
            for (int i = 0; i < Sides; i++)
            {
                float a0 = (turn + i * 60f) * Mathf.Deg2Rad, a1 = (turn + (i + 1) * 60f) * Mathf.Deg2Rad;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius, d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
                Vector3 sh = tilt * (shaft / height) + Vector3.up * shaft;
                Vector3 b0 = foot + d0, b1 = foot + d1, u0 = foot + sh + d0, u1 = foot + sh + d1;
                float w = radius;
                int k = v.Count;
                v.Add(b0); v.Add(b1); v.Add(u1); v.Add(u0);
                uv.Add(new Vector2(i * w, 0f)); uv.Add(new Vector2((i + 1) * w, 0f));
                uv.Add(new Vector2((i + 1) * w, shaft * 0.5f)); uv.Add(new Vector2(i * w, shaft * 0.5f));
                t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k); t.Add(k + 3); t.Add(k + 2);
                k = v.Count;
                v.Add(u0); v.Add(u1); v.Add(top);
                uv.Add(new Vector2(i * w, shaft * 0.5f)); uv.Add(new Vector2((i + 1) * w, shaft * 0.5f)); uv.Add(new Vector2((i + 0.5f) * w, height * 0.5f));
                t.Add(k); t.Add(k + 2); t.Add(k + 1);
            }
        }

        /// <summary>A square rail between two points.</summary>
        private static void AddRail(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 p0, Vector3 p1, Vector3 inward)
        {
            Vector3 up = Vector3.up * 0.14f, side = inward * 0.12f;
            float len = Vector3.Distance(p0, p1) * 0.5f;
            var corners = new[] { -up - side, -up + side, up + side, up - side };
            for (int i = 0; i < 4; i++)
            {
                Vector3 c0 = corners[i], c1 = corners[(i + 1) % 4];
                int k = v.Count;
                v.Add(p0 + c0); v.Add(p1 + c0); v.Add(p1 + c1); v.Add(p0 + c1);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(len, 0f)); uv.Add(new Vector2(len, 0.14f)); uv.Add(new Vector2(0f, 0.14f));
                t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k); t.Add(k + 3); t.Add(k + 2);
            }
        }

        private static void Boat(Transform root, Vector3 at)
        {
            Material wood = AssetDatabase.LoadAssetAtPath<Material>(NewZonesSceneSetup.MaterialFolder + "/M_Manor_Timber.mat");
            var boat = new GameObject("Ferry_Boat");
            boat.transform.SetParent(root, false);
            boat.transform.SetPositionAndRotation(at, Yaw(90f));
            foreach (var (pos, size) in new[]
            {
                (new Vector3(0f, 0.25f, 0f), new Vector3(1.5f, 0.3f, 4.2f)),
                (new Vector3(0.7f, 0.55f, 0f), new Vector3(0.12f, 0.5f, 4.2f)),
                (new Vector3(-0.7f, 0.55f, 0f), new Vector3(0.12f, 0.5f, 4.2f)),
                (new Vector3(0f, 1.6f, 1.6f), new Vector3(0.12f, 2.6f, 0.12f)),
            })
            {
                GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(p.GetComponent<Collider>());
                p.transform.SetParent(boat.transform, false);
                p.transform.localPosition = pos;
                p.transform.localScale = size;
                if (wood != null) p.GetComponent<Renderer>().sharedMaterial = wood;
            }
            var lamp = new GameObject("Ferry_Lantern");
            lamp.transform.SetParent(boat.transform, false);
            lamp.transform.localPosition = new Vector3(0f, 3f, 1.6f);
            Light l = lamp.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.7f, 0.35f); l.range = 7f; l.intensity = 2.2f;
            lamp.AddComponent<LightFlicker>().Amount = 0.1f;
        }

        #endregion

        #region Vargrave Manor

        private static void BuildManor()
        {
            Scene scene = Open(VargraveZones.ManorScene, out Transform root);
            Vector3 arrive = W(11.6f, 2.0f, 4f);
            Spawn(root, VargraveZones.SpawnManorFromMarsh, arrive, Yaw(0f)).AddComponent<StartSpawnPoint>();
            DoorTeleporter manorExit = Door(root, "Door_Manor_Marsh", W(11.6f, 0.6f, 4f), Yaw(180f), new Vector3(3f, 4f, 1.2f), VargraveZones.SwampScene,
                VargraveZones.SpawnMarshFromManor, "Swamp", "Take the ferry back to " + VargraveZones.SwampName);
            // the sign hangs flat on the front wall over the door, not in the middle of the hall
            var anchor = new GameObject(ZoneExitSign.SignAnchorName);
            anchor.transform.SetParent(manorExit.transform, false);
            anchor.transform.localPosition = new Vector3(0f, 2.6f, 0.45f);
            Spawn(root, VargraveZones.SpawnManorFromUndercroft, W(8.6f, 2.4f, 4f), Yaw(0f));

            Vector3 casimir = W(7.2f, 4.2f, 4f);
            Npc(root, VargraveNpc.Kind.CasimirManor, VargraveDialogues.CasimirName, casimir, Facing(casimir, arrive),
                Person("Casimir", VargraveDialogues.CasimirName));
            Note(root, "manor_casimir_diary", W(23.5f, 15.0f, 4f) + Vector3.up * 0.05f, 0f);
            Note(root, "manor_elowen_letter", W(6.2f, 15.25f, 4f) + Vector3.up * 0.05f, 180f);
            Save(scene);
        }

        #endregion

        #region Elowen's Tower

        private static void BuildTower()
        {
            Scene scene = Open(VargraveZones.TowerScene, out Transform root);
            Transform model = GameObject.Find("AlchemistTower_Model").transform;
            // the cult broke the door down before the hero came
            Transform door = Find(model, "Door_Front");
            if (door != null) door.gameObject.SetActive(false);
            Physics.SyncTransforms();

            Vector3 doorPos = W(3.5f, -5.8f, 3f);
            Vector3 arrive = W(6.2f, -12.5f, 3f);
            Spawn(root, VargraveZones.SpawnTowerFromMarsh, arrive, Facing(arrive, doorPos)).AddComponent<StartSpawnPoint>();
            Door(root, "Door_Tower_Marsh", W(6.2f, -15.6f, 3f), Yaw(180f), new Vector3(5f, 4f, 2f), VargraveZones.SwampScene,
                VargraveZones.SpawnMarshFromTower, "Swamp", "Return to " + VargraveZones.SwampName);

            var enemies = new List<GameObject>
            {
                Enemy(Foe.Reaper, "Tower_Reaper", W(2.2f, -8.6f, 3f), Facing(W(2.2f, -8.6f, 3f), arrive)),
                Enemy(Foe.Acolyte, "Tower_Acolyte", W(5.4f, -9.4f, 3f), Facing(W(5.4f, -9.4f, 3f), arrive)),
                Enemy(Foe.BombGourd, "Tower_BombGourd", W(0.2f, -10.4f, 3f), Facing(W(0.2f, -10.4f, 3f), arrive)),
            };
            Fight(root, VargraveQuest.TowerRoomKey, "AlchemistTower", W(5.6f, -10.6f, 3f), new Vector3(9f, 6f, 3f),
                new Rect(-6f * S, -17f * S, 18f * S, 10.5f * S), 12, enemies, true, true);

            // the spiral stairs: an upper floor the camera hides while the hero is downstairs
            float upper = 4.3f * S;
            Transform upTarget = Spawn(root, "Spot_Tower_Upstairs", W(0.6f, -2.6f, upper + 2f), Yaw(90f)).transform;
            Transform downTarget = Spawn(root, "Spot_Tower_Downstairs", W(-0.4f, -4.4f, 3f), Yaw(0f)).transform;
            VargraveNpc up = Npc(root, VargraveNpc.Kind.StairsUp, "Spiral Stairs", W(-1.4f, -3.4f, 3f), Yaw(0f), null, 0.9f, 2.4f);
            SetRef(up, "destination", upTarget);
            VargraveNpc down = Npc(root, VargraveNpc.Kind.StairsDown, "Spiral Stairs", W(-1.1f, -1.0f, upper + 2f), Yaw(0f), null, 0.9f, 2.4f);
            SetRef(down, "destination", downTarget);

            Vector3 elowen = W(-2.6f, 2.6f, upper + 2f);
            Npc(root, VargraveNpc.Kind.Elowen, VargraveDialogues.ElowenName, elowen, Facing(elowen, W(1f, -1f, upper + 2f)),
                Ghost(Person("Elowen", VargraveDialogues.ElowenName)));
            Note(root, "elowen_tower_notes", W(-4.9f, 3.3f, upper + 2f) + Vector3.up * 0.05f, 30f);

            // the cult's note waits on the study table after Elowen has spoken
            Vector3 table = W(0.9f, 1.3f, 3f);
            var noteBody = new GameObject("Note_With_Rose");
            GameObject paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(paper.GetComponent<Collider>());
            paper.transform.SetParent(noteBody.transform, false);
            paper.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            paper.transform.localScale = new Vector3(0.5f, 0.04f, 0.65f);
            paper.GetComponent<Renderer>().sharedMaterial = Lit("HH_NoteParchment", new Color(0.86f, 0.78f, 0.6f));
            GameObject rose = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(rose.GetComponent<Collider>());
            rose.transform.SetParent(noteBody.transform, false);
            rose.transform.localPosition = new Vector3(0.12f, 0.1f, 0.1f);
            rose.transform.localScale = Vector3.one * 0.16f;
            rose.GetComponent<Renderer>().sharedMaterial = Lit("HH_BlackRose", new Color(0.06f, 0.02f, 0.04f));
            Npc(root, VargraveNpc.Kind.CultNote, "Note", table, Yaw(15f), noteBody, 0.6f, 1f);

            // upper floor: renderers and colliders above the beams; the roof only ever casts shadows
            var uppers = new List<Renderer>();
            var upperCols = new List<Collider>();
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("Spiral_Stair") || r.name.StartsWith("Roof_")) continue;
                if (r.bounds.min.y < 3.7f * S) continue;
                uppers.Add(r);
                foreach (Collider c in r.GetComponents<Collider>()) upperCols.Add(c);
            }
            foreach (string n in new[] { "Floor_Upper", "Wall_Beam_Floor", "Ceiling_Joists" })
            {
                Transform t = Find(model, n);
                if (t == null) continue;
                Renderer r = t.GetComponent<Renderer>();
                if (r != null && !uppers.Contains(r)) uppers.Add(r);
                foreach (Collider c in t.GetComponents<Collider>()) if (!upperCols.Contains(c)) upperCols.Add(c);
            }
            var cut = new GameObject("Tower_StoreyCutaway").AddComponent<StoreyCutaway>();
            cut.transform.SetParent(root, false);
            cut.Configure(uppers.ToArray(), upperCols.ToArray(), 3.0f * S);
            Bounds(root, 17f * S);
            Save(scene);
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        #endregion

        #region The Skull Gate (Skull_Cave_Entrance_area, built 2026-10-13; only the content root is added)

        private static void BuildSkullGate()
        {
            // The skull cave's colliders feed the runtime NavMesh too: player builds need its meshes readable
            if (AssetImporter.GetAtPath("Assets/Models/SkullCave/SkullCave_Entrance.fbx") is ModelImporter skullImporter && !skullImporter.isReadable)
            {
                skullImporter.isReadable = true;
                skullImporter.SaveAndReimport();
            }
            Scene scene = Open(VargraveZones.SkullScene, out Transform root);
            Vector3 W1(float x, float z) => W(x, z, 2.5f, 1f); // below the skull's teeth and brow

            Vector3 arrive = W1(0.9f, -67.5f);
            Door(root, "Door_Skull_Marsh", W1(0.9f, -70.8f), Yaw(180f), new Vector3(4f, 4f, 2f), VargraveZones.SwampScene,
                VargraveZones.SpawnMarshFromSkull, "Swamp", "Return to " + VargraveZones.SwampName);
            Spawn(root, VargraveZones.SpawnSkullFromUndercroft, W1(0f, -7f), Yaw(180f));

            var cult = new List<GameObject>
            {
                Enemy(Foe.Reaper, "Skull_Reaper_A", W1(-3.2f, -12f), Facing(W1(-3.2f, -12f), arrive)),
                Enemy(Foe.Reaper, "Skull_Reaper_B", W1(3.2f, -12.5f), Facing(W1(3.2f, -12.5f), arrive)),
                Enemy(Foe.BombGourd, "Skull_BombGourd_A", W1(-1.4f, -15f), Facing(W1(-1.4f, -15f), arrive)),
                Enemy(Foe.BombGourd, "Skull_BombGourd_B", W1(1.8f, -15.6f), Facing(W1(1.8f, -15.6f), arrive)),
            };
            Fight(root, VargraveQuest.SkullMouthRoomKey, "SkullCave", W1(0.4f, -23f), new Vector3(14f, 6f, 4f),
                new Rect(-12f, -32f, 24f, 26f), 12, cult, true, true);

            Vector3 tomb = W1(-5.2f, -8.5f);
            GameObject sarc = Prop("Sarcophagus_Base", 1.5f);
            if (sarc != null) { sarc.transform.SetParent(root, false); sarc.transform.SetPositionAndRotation(tomb + new Vector3(-2.2f, 0f, 0f), Yaw(90f) * sarc.transform.rotation); }
            GameObject lid = Prop("Sarcophagus_Lid", 1.5f);
            if (lid != null) { lid.transform.SetParent(root, false); lid.transform.SetPositionAndRotation(tomb + new Vector3(-3.8f, 0.05f, 1.6f), Yaw(60f) * Quaternion.Euler(0f, 0f, 8f) * lid.transform.rotation); }
            Note(root, "skull_epitaph", tomb + new Vector3(-0.6f, 0.05f, -1.8f), 90f);

            GameObject mummyFoe = Enemy(Foe.Aldous, "Skull_Aldous", tomb, Facing(tomb, arrive));
            DungeonRoomController aldousRoom = Fight(root, VargraveQuest.AldousRoomKey, "SkullCave", tomb, new Vector3(2f, 4f, 2f),
                new Rect(-14f, -20f, 24f, 18f), 12, new List<GameObject> { mummyFoe }, false, false);
            GameObject mummyTalk = CreatureVisual("Mummy");
            Label(mummyTalk.transform, VargraveDialogues.AldousName, 3.1f);
            VargraveNpc aldous = Npc(root, VargraveNpc.Kind.Aldous, VargraveDialogues.AldousName, tomb, Facing(tomb, arrive), mummyTalk);
            SetRef(aldous, "fightRoom", aldousRoom);

            Door(root, "Door_Skull_Undercroft", W1(0f, 0.6f), Yaw(0f), new Vector3(3.5f, 4f, 2.5f), VargraveZones.UndercroftScene,
                VargraveZones.SpawnUndercroftFromSkull, "Undercroft", "Descend into " + VargraveZones.UndercroftName, VargraveQuest.FamilyKeyFlag,
                "An iron door bars the skull's throat. It bears the grey wolf of House Vargrave, and a keyhole.");
            Save(scene);
        }

        private static GameObject Prop(string key, float scale)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyModelFolder + "/" + key + ".fbx");
            if (asset == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.transform.localScale = Vector3.one * scale;
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            return go;
        }

        private static void Label(Transform parent, string text, float height)
        {
            var label = new GameObject("Name_Label");
            label.layer = 2;
            label.transform.SetParent(parent, false);
            label.transform.localPosition = new Vector3(0f, height, 0f);
            label.AddComponent<NameLabel>().SetText(text);
        }

        #endregion

        #region Vargrave Undercroft

        private static void BuildUndercroft()
        {
            Scene scene = Open(VargraveZones.UndercroftScene, out Transform root);
            Vector3 arrive = W(0f, -32.5f, 6f);
            Spawn(root, VargraveZones.SpawnUndercroftFromSkull, arrive, Yaw(0f)).AddComponent<StartSpawnPoint>();
            Door(root, "Door_Undercroft_Skull", W(0f, -35.6f, 6f), Yaw(180f), new Vector3(6f, 4f, 2f), VargraveZones.SkullScene,
                VargraveZones.SpawnSkullFromUndercroft, "SkullCave", "Climb back up to " + VargraveZones.SkullName);

            // Barracks: three cultists
            Vector3 barracksDoor = W(12.2f, -4f, 6f);
            var barracks = new List<GameObject>
            {
                Enemy(Foe.Reaper, "Barracks_Reaper_A", W(17.5f, -6f, 6f), Facing(W(17.5f, -6f, 6f), barracksDoor)),
                Enemy(Foe.Reaper, "Barracks_Reaper_B", W(19.5f, -2.5f, 6f), Facing(W(19.5f, -2.5f, 6f), barracksDoor)),
                Enemy(Foe.Acolyte, "Barracks_Acolyte", W(22.5f, -7.5f, 6f), Facing(W(22.5f, -7.5f, 6f), barracksDoor)),
            };
            Fight(root, VargraveQuest.BarracksRoomKey, "Undercroft", barracksDoor, new Vector3(4f, 6f, 6f),
                new Rect(10.7f * S, -10.3f * S, 14.6f * S, 12.6f * S), 12, barracks, true, true);

            // Kitchen: the brute and two gourdlings among the carving tables
            Vector3 kitchenDoor = W(29.2f, 13f, 6f);
            var kitchen = new List<GameObject>
            {
                Enemy(Foe.PumpkinBrute, "Kitchen_PumpkinBrute", W(36.5f, 13.8f, 6f), Facing(W(36.5f, 13.8f, 6f), kitchenDoor)),
                Enemy(Foe.Gourdling, "Kitchen_Gourdling_A", W(33f, 16.4f, 6f), Facing(W(33f, 16.4f, 6f), kitchenDoor)),
                Enemy(Foe.Gourdling, "Kitchen_Gourdling_B", W(33.4f, 9.6f, 6f), Facing(W(33.4f, 9.6f, 6f), kitchenDoor)),
            };
            Fight(root, VargraveQuest.KitchenRoomKey, "Undercroft", kitchenDoor, new Vector3(3f, 6f, 5f),
                new Rect(27.7f * S, 7.7f * S, 12.6f * S, 10.6f * S), 10, kitchen, true, true);

            Note(root, "undercroft_ledger", W(18.5f, 9.3f, 6f) + Vector3.up * 0.05f, 0f);
            Note(root, "undercroft_sabine_diary", W(-12.8f, -5.4f, 6f) + Vector3.up * 0.05f, 90f);

            // Laboratory: the shelves of stolen lights
            var shelf = new GameObject("Lantern_Stack");
            for (int i = 0; i < 3; i++)
            {
                GameObject p = CreatureVisual("Pumpkin_Grin", 0.45f);
                Animator a = p.GetComponentInChildren<Animator>();
                if (a != null) UnityEngine.Object.DestroyImmediate(a);
                p.transform.SetParent(shelf.transform, false);
                p.transform.localPosition = new Vector3((i - 1) * 0.75f, i == 1 ? 0.55f : 0f, 0f);
                p.transform.localRotation = Yaw(170f + i * 25f);
            }
            var glow = new GameObject("Lantern_Glow");
            glow.transform.SetParent(shelf.transform, false);
            glow.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            Light gl = glow.AddComponent<Light>();
            gl.type = LightType.Point; gl.color = new Color(1f, 0.6f, 0.2f); gl.range = 6f; gl.intensity = 2.4f;
            glow.AddComponent<LightFlicker>().Amount = 0.15f;
            Vector3 lab = W(-13.4f, 14.8f, 6f);
            Npc(root, VargraveNpc.Kind.LanternShelf, "Lantern Shelves", lab, Yaw(200f), shelf, 1.1f, 1.6f);

            // Prison: Casimir in the hanging cage, villagers in the cells
            Vector3 cage = new Vector3(-23.6f * S, 1.25f * S, -21.4f * S);
            Npc(root, VargraveNpc.Kind.CasimirCage, VargraveDialogues.CasimirName, cage, Yaw(90f),
                Person("Casimir", VargraveDialogues.CasimirName, 0.82f), 1.6f, 3f);
            Npc(root, VargraveNpc.Kind.Prisoner, "Prisoner", W(-18f, -27.6f, 6f), Yaw(0f),
                Person("PrisonerA", "Prisoner"));
            Npc(root, VargraveNpc.Kind.Prisoner, "Prisoner", W(-8f, -27.4f, 6f), Yaw(0f),
                Person("PrisonerB", "Prisoner"));

            // Great hall: Mother Hollow before the throne, a gourdling at her side
            Vector3 hollow = W(0f, 11.6f, 6f);
            Vector3 hallMid = W(0f, 2f, 6f);
            GameObject boss = Enemy(Foe.MotherHollow, "Hall_MotherHollow", hollow, Facing(hollow, hallMid));
            GameObject helper = Enemy(Foe.Gourdling, "Hall_Gourdling", W(2.6f, 10.4f, 6f), Facing(hollow, hallMid));
            DungeonRoomController hall = Fight(root, VargraveQuest.HollowRoomKey, "Undercroft", hollow, new Vector3(2f, 4f, 2f),
                new Rect(-10f * S, -2f * S, 20f * S, 14.6f * S), 12, new List<GameObject> { boss, helper }, false, false, "MotherHollow");
            GameObject talk = Person("MotherHollow", VargraveDialogues.HollowName);
            VargraveNpc hollowNpc = Npc(root, VargraveNpc.Kind.MotherHollow, VargraveDialogues.HollowName, hollow, Facing(hollow, hallMid), talk);
            SetRef(hollowNpc, "fightRoom", hall);

            Door(root, "Door_Undercroft_Manor", W(8.2f, 13.6f, 6f), Yaw(90f), new Vector3(2.5f, 4f, 3f), VargraveZones.ManorScene,
                VargraveZones.SpawnManorFromUndercroft, "Manor", "Climb the narrow stair to " + VargraveZones.ManorName,
                VargraveQuest.HollowDefeatedFlag, "A narrow stair behind the throne is sealed with the cult's black wax.");
            Save(scene);
        }

        #endregion
    }
}
