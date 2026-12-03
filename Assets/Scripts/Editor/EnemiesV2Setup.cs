using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using CastleOfTheD20.Combat;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Builds one ready enemy prefab per enemy in <c>Assets/Resources/Enemies</c> (2026-12-03): the unit with its stats,
    /// a capsule collider and the visual prefab nested under it. Runtime code loads them from there for waves, boss
    /// summons and the fights that are made in code (EnemyTactics.Summon, VargraveEncounters), and
    /// MapExpansionEncounters places them in the new zones. No scene is saved.
    /// Batch: <c>-executeMethod CastleOfTheD20.Editor.EnemiesV2Setup.Batch</c> (prefabs + review shots + marsh probe).
    /// Not a CastleOfDice menu builder: it only writes its own prefabs and is safe to rerun.
    /// </summary>
    public static class EnemiesV2Setup
    {
        public const string OutDir = "Assets/Resources/Enemies";
        private const string VU = "Assets/PREFABS/Characters/NPC_UBC/";
        private const string VN = "Assets/PREFABS/Characters/NewZones/";
        private const string V2 = "Assets/PREFABS/Characters/EnemiesV2/";
        private const string ShotsDir = @"D:\Unity\_shots\2026-12-03_enemies\prefabs";

        public class Spec
        {
            public string Prefab;
            public Type Unit;
            public string Visual;
            public string Name;
            public int HP, AC, Move, Bonus, Range = 1, Dice, Sides, DmgBonus, Init;
            public float VisualScale = 1f;
            /// <summary>Raises the visual so its lowest point floats this high (bats, wisps, tomes, the crown).</summary>
            public float Hover = -1f;
            public float Radius = 0.5f;
            public Color Light = Color.clear;
            public bool Bob;
            public bool NoAnimator;
        }

        public static readonly Spec[] Specs =
        {
            // A Rose for Vargrave
            new Spec { Prefab = EnemyTactics.Gourdling, Unit = typeof(EnemyUnit), Visual = VU + "Visual_Gourdling.prefab", Name = "Gourdling", HP = 12, AC = 11, Move = 5, Bonus = 3, Dice = 1, Sides = 6 },
            new Spec { Prefab = EnemyTactics.BombGourd, Unit = typeof(BombGourdUnit), Visual = VN + "Visual_Pumpkin_Tall.prefab", Name = "Bomb Gourd", HP = 10, AC = 10, Move = 4, Bonus = 3, Dice = 2, Sides = 6 },
            new Spec { Prefab = EnemyTactics.HollowReaper, Unit = typeof(EnemyUnit), Visual = VU + "Visual_HollowReaper.prefab", Name = "Hollow Reaper", HP = 22, AC = 13, Move = 3, Bonus = 4, Dice = 1, Sides = 8, DmgBonus = 2 },
            new Spec { Prefab = EnemyTactics.LanternAcolyte, Unit = typeof(LanternAcolyteUnit), Visual = VU + "Visual_LanternAcolyte.prefab", Name = "Lantern Acolyte", HP = 18, AC = 12, Move = 3, Bonus = 4, Range = 5, Dice = 1, Sides = 6, DmgBonus = 2 },
            new Spec { Prefab = EnemyTactics.BatSwarm, Unit = typeof(BatSwarmUnit), Visual = V2 + "Visual_Enemy_BatSwarm.prefab", Name = "Bat Swarm", HP = 10, AC = 12, Move = 6, Bonus = 3, Dice = 1, Sides = 4, Init = 2, Hover = 0.9f, Radius = 0.7f },
            new Spec { Prefab = EnemyTactics.BogWisp, Unit = typeof(BogWispUnit), Visual = V2 + "Visual_Enemy_BogWisp.prefab", Name = "Bog Wisp", HP = 8, AC = 15, Move = 0, Bonus = 4, Range = 5, Dice = 1, Sides = 4, Init = 3, Hover = 1.0f, Light = new Color(0.55f, 1f, 0.6f, 1f) },
            new Spec { Prefab = EnemyTactics.Casimir, Unit = typeof(CasimirBoss), Visual = VN + "Visual_Casimir.prefab", Name = "Lord Casimir Vargrave", HP = 60, AC = 15, Move = 4, Bonus = 6, Dice = 1, Sides = 8, DmgBonus = 3, Init = 3 },
            new Spec { Prefab = EnemyTactics.CrownLantern, Unit = typeof(CrownLanternUnit), Visual = VN + "Visual_Pumpkin_Grin.prefab", Name = "Crown-Lantern", HP = 10, AC = 12, Move = 0, Bonus = 0, Dice = 0, Sides = 0, VisualScale = 0.42f, Hover = 1.5f, Light = new Color(1f, 0.62f, 0.2f, 1f), Bob = true, NoAnimator = true },
            // Map expansion: Elderwood, Ironridge Mine, Archive Cellars, Smugglers' Grotto
            new Spec { Prefab = EnemyTactics.MoonfangWolf, Unit = typeof(MoonfangWolf), Visual = V2 + "Visual_Enemy_MoonfangWolf.prefab", Name = "Moonfang Wolf", HP = 34, AC = 13, Move = 6, Bonus = 5, Dice = 2, Sides = 6, DmgBonus = 2, Init = 3, Radius = 0.7f, Light = new Color(0.7f, 0.85f, 1f, 0.6f) },
            new Spec { Prefab = EnemyTactics.Thornling, Unit = typeof(ThornlingUnit), Visual = V2 + "Visual_Enemy_Thornling.prefab", Name = "Thornling", HP = 14, AC = 12, Move = 4, Bonus = 4, Dice = 1, Sides = 6, DmgBonus = 1 },
            new Spec { Prefab = EnemyTactics.DeadMiner, Unit = typeof(DeadMinerUnit), Visual = V2 + "Visual_Enemy_DeadMiner.prefab", Name = "Dead Miner", HP = 26, AC = 11, Move = 3, Bonus = 4, Dice = 1, Sides = 10, DmgBonus = 2, Init = -1 },
            new Spec { Prefab = EnemyTactics.CaveBatSwarm, Unit = typeof(BatSwarmUnit), Visual = V2 + "Visual_Enemy_CaveBatSwarm.prefab", Name = "Cave Bat Swarm", HP = 10, AC = 12, Move = 6, Bonus = 3, Dice = 1, Sides = 4, Init = 2, Hover = 0.9f, Radius = 0.7f },
            new Spec { Prefab = EnemyTactics.PactAcolyte, Unit = typeof(CultistCaster), Visual = V2 + "Visual_Enemy_PactAcolyte.prefab", Name = "Pact Acolyte", HP = 18, AC = 11, Move = 3, Bonus = 3, Range = 4, Dice = 1, Sides = 4 },
            new Spec { Prefab = EnemyTactics.BoundTome, Unit = typeof(BoundTomeUnit), Visual = V2 + "Visual_Enemy_BoundTome.prefab", Name = "Bound Tome", HP = 16, AC = 14, Move = 3, Bonus = 5, Range = 5, Dice = 1, Sides = 8, Init = 1, Hover = 1.1f },
            new Spec { Prefab = EnemyTactics.SmugglerCutthroat, Unit = typeof(SmugglerCutthroat), Visual = V2 + "Visual_Enemy_SmugglerCutthroat.prefab", Name = "Smuggler Cutthroat", HP = 22, AC = 13, Move = 4, Bonus = 4, Dice = 1, Sides = 8, DmgBonus = 2, Init = 2 },
            new Spec { Prefab = EnemyTactics.SmugglerPowderman, Unit = typeof(SmugglerPowderman), Visual = V2 + "Visual_Enemy_SmugglerPowderman.prefab", Name = "Smuggler Powderman", HP = 18, AC = 12, Move = 3, Bonus = 4, Range = 4, Dice = 1, Sides = 4, DmgBonus = 2 },
        };

        public static string PathOf(string prefabName) => OutDir + "/" + prefabName + ".prefab";

        public static void Batch()
        {
            bool ok = true;
            try
            {
                BuildAll();
                CaptureShots();
                MarshProbe();
            }
            catch (Exception ex)
            {
                ok = false;
                Debug.LogException(ex);
            }
            finally
            {
                if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
            }
        }

        public static void BuildAll()
        {
            Directory.CreateDirectory(OutDir);
            AssetDatabase.Refresh();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (Spec s in Specs) Build(s);
            AssetDatabase.SaveAssets();
            Debug.Log($"[EnemiesV2Setup] {Specs.Length} enemy prefabs in {OutDir}");
        }

        private static void Build(Spec s)
        {
            var visualAsset = AssetDatabase.LoadAssetAtPath<GameObject>(s.Visual);
            if (visualAsset == null) throw new Exception("Missing visual " + s.Visual);

            var root = new GameObject(s.Prefab) { tag = "Enemy" };
            try
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(visualAsset, root.transform);
                visual.name = "Visuals";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = visualAsset.transform.localScale * s.VisualScale;

                Bounds b = EnemyVisualAudit.VisualBounds(root, out bool any);
                if (!any || b.size.y < 0.05f) b = RendererBounds(root);
                float lift = s.Hover >= 0f ? s.Hover - b.min.y : 0f;
                float top = Mathf.Max(0.6f, b.max.y + lift);
                float height = Mathf.Clamp(top, 1.2f, 3.6f);

                var col = root.AddComponent<CapsuleCollider>();
                col.height = height;
                col.radius = Mathf.Min(s.Radius, height * 0.35f);
                // the unit's pivot is the middle of its collider (CombatUnit.SnapToTile stands it on the tile by the collider's half height)
                visual.transform.localPosition = new Vector3(0f, -height * 0.5f + lift, 0f);

                var unit = (EnemyUnit)root.AddComponent(s.Unit);
                var so = new SerializedObject(unit);
                so.FindProperty("unitName").stringValue = s.Name;
                so.FindProperty("maxHP").intValue = s.HP;
                so.FindProperty("currentHP").intValue = s.HP;
                so.FindProperty("armorClass").intValue = s.AC;
                so.FindProperty("movementRange").intValue = s.Move;
                so.FindProperty("attackBonus").intValue = s.Bonus;
                so.FindProperty("attackRange").intValue = s.Range;
                so.FindProperty("damageDiceCount").intValue = s.Dice;
                so.FindProperty("damageDiceSides").intValue = s.Sides;
                so.FindProperty("damageDiceBonus").intValue = s.DmgBonus;
                so.FindProperty("attackDamage").intValue = Mathf.RoundToInt(s.Dice * (s.Sides + 1) * 0.5f) + s.DmgBonus;
                so.FindProperty("initiativeBonus").intValue = s.Init;
                SerializedProperty dn = so.FindProperty("displayName");
                if (dn != null) dn.stringValue = s.Name;
                Animator anim = visual.GetComponentInChildren<Animator>(true);
                if (anim != null && s.NoAnimator) anim.enabled = false;
                so.FindProperty("unitAnimator").objectReferenceValue = s.NoAnimator ? null : anim;
                so.ApplyModifiedPropertiesWithoutUndo();

                if (s.Light.a > 0f)
                {
                    var lightGo = new GameObject("Glow");
                    lightGo.layer = 2;
                    lightGo.transform.SetParent(root.transform, false);
                    lightGo.transform.localPosition = new Vector3(0f, -height * 0.5f + lift + b.size.y * 0.6f, 0f);
                    Light l = lightGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(s.Light.r, s.Light.g, s.Light.b);
                    l.range = 5f;
                    l.intensity = 2.4f * s.Light.a;
                    l.shadows = LightShadows.None;
                }
                if (s.Bob) visual.AddComponent<FloatBob>();

                PrefabUtility.SaveAsPrefabAsset(root, PathOf(s.Prefab));
                Debug.Log($"[EnemiesV2Setup] {s.Prefab}: {s.Unit.Name} '{s.Name}' HP {s.HP} AC {s.AC}, visual height {b.size.y:0.00} (top {top:0.00}), collider {height:0.00} x r{col.radius:0.00}, lift {lift:0.00}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Bounds RendererBounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(Vector3.up, Vector3.one * 2f);
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        #region Review shots

        /// <summary>Two line-ups at game scale beside a hero-high post (3.2 units), and one close shot per prefab.</summary>
        public static void CaptureShots()
        {
            Directory.CreateDirectory(ShotsDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.60f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.38f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.18f, 0.22f);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 12f;
            var fMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            fMat.SetColor("_BaseColor", new Color(0.24f, 0.27f, 0.25f));
            floor.GetComponent<Renderer>().sharedMaterial = fMat;

            Light key = new GameObject("KeyLight").AddComponent<Light>();
            key.type = LightType.Directional; key.intensity = 1.5f; key.color = new Color(1f, 0.96f, 0.90f);
            key.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            Light fill = new GameObject("FillLight").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.7f; fill.color = new Color(0.62f, 0.74f, 0.95f);
            fill.transform.rotation = Quaternion.Euler(20f, 140f, 0f);

            Camera cam = new GameObject("ShotCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.18f, 0.22f, 1f);
            cam.fieldOfView = 30f;

            var rows = new List<List<GameObject>> { new List<GameObject>(), new List<GameObject>() };
            for (int i = 0; i < Specs.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(Specs[i].Prefab));
                if (prefab == null) continue;
                int row = i < 8 ? 0 : 1;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                CapsuleCollider col = inst.GetComponent<CapsuleCollider>();
                float x = rows[row].Count * 3.4f;
                inst.transform.position = new Vector3(x, col != null ? col.height * 0.5f : 1f, row * 40f);
                EnemyVisualAudit.SampleIdle(inst);
                rows[row].Add(inst);
            }

            for (int row = 0; row < rows.Count; row++)
            {
                if (rows[row].Count == 0) continue;
                // a post as tall as a hero, for scale
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.transform.position = new Vector3(-2.6f, 1.6f, row * 40f);
                post.transform.localScale = new Vector3(0.25f, 3.2f, 0.25f);
                float width = (rows[row].Count - 1) * 3.4f;
                Vector3 centre = new Vector3(width * 0.5f - 1.3f, 1.5f, row * 40f);
                Save(Render(cam, centre, 180f, 10f, width * 0.72f + 7f, 2000, 620), row == 0 ? "_lineup_vargrave.png" : "_lineup_expansion.png");
            }

            foreach (List<GameObject> row in rows)
            {
                foreach (GameObject inst in row)
                {
                    Bounds b = RendererBounds(inst);
                    float dist = Mathf.Max(4.5f, b.size.magnitude * 2.1f);
                    Texture2D front = Render(cam, b.center, 180f, 8f, dist, 560, 560);
                    Texture2D iso = Render(cam, b.center, 215f, 38f, dist * 1.25f, 560, 560);
                    var combo = new Texture2D(1120, 560, TextureFormat.RGB24, false);
                    combo.SetPixels(0, 0, 560, 560, front.GetPixels());
                    combo.SetPixels(560, 0, 560, 560, iso.GetPixels());
                    combo.Apply();
                    Save(combo, inst.name + ".png");
                    UnityEngine.Object.DestroyImmediate(front);
                    UnityEngine.Object.DestroyImmediate(iso);
                }
            }
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            Debug.Log("[EnemiesV2Setup] Shots in " + ShotsDir);
        }

        private static void Save(Texture2D tex, string file)
        {
            File.WriteAllBytes(Path.Combine(ShotsDir, file), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static Texture2D Render(Camera cam, Vector3 target, float yaw, float pitch, float dist, int w, int h)
        {
            Vector3 dir = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back;
            cam.transform.position = target + dir * dist;
            cam.transform.LookAt(target);
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            RenderTexture.active = null; cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            return t;
        }

        #endregion

        #region Marsh probe

        /// <summary>
        /// Opens Blackfen Marsh (nothing is saved), stands the wisp fight where VargraveEncounters will build it and
        /// renders it from above and from the game camera's angle, with the ground heights in the log.
        /// </summary>
        public static void MarshProbe()
        {
            string path = "Assets/Scenes/" + VargraveZones.SwampScene + ".unity";
            if (!File.Exists(path)) return;
            Directory.CreateDirectory(ShotsDir);
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Physics.SyncTransforms();

            Vector3 c = VargraveEncounters.WispFightCentre;
            for (int dx = -2; dx <= 2; dx++)
            {
                string line = "";
                for (int dz = -2; dz <= 2; dz++)
                {
                    Vector3 p = c + new Vector3(dx * 4f, 0f, dz * 4f);
                    line += $"({p.x:0},{p.z:0})={VargraveEncounters.GroundHeight(p):0.0}:{TopCollider(p)}  ";
                }
                Debug.Log("[EnemiesV2Setup] marsh ground " + line);
            }

            DungeonRoomController room = VargraveEncounters.BuildWispFight();
            if (room == null)
            {
                Debug.LogWarning("[EnemiesV2Setup] The wisp fight could not be built (prefabs missing?)");
                return;
            }
            foreach (GameObject e in room.roomEnemies) e.SetActive(true);
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.transform.position = room.transform.position + Vector3.up * 6f;
            marker.transform.localScale = new Vector3(0.3f, 4f, 0.3f);

            Camera cam = new GameObject("ProbeCam").AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.farClipPlane = 400f;
            Vector3 centre = room.transform.position;
            Save(Render(cam, centre, 0f, 55f, 34f, 1400, 900), "_marsh_wisp_fight.png");
            Save(Render(cam, centre, 0f, 89f, 95f, 1400, 1400), "_marsh_wisp_top.png");
            Save(Render(cam, centre + Vector3.up, 20f, 30f, 12f, 1400, 900), "_marsh_wisp_close.png");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static string TopCollider(Vector3 at)
        {
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(at.x, 40f, at.z), Vector3.down, 90f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            string name = "-";
            foreach (RaycastHit h in hits)
            {
                if (h.point.y > best) { best = h.point.y; name = h.collider.name; }
            }
            return name;
        }

        #endregion
    }
}
