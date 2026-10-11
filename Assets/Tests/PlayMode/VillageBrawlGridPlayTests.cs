using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// Village brawls (Vili, 2026-10-11): heroes next to the villagers, and the brawl grid lying on the ground
    /// where the villager stands, also on the tavern terrace. Set BRAWL_SHOTS to a folder to save screenshots
    /// and a measurement report.
    /// </summary>
    public class VillageBrawlGridPlayTests
    {
        private static readonly string[] SavedKeys = { "CastleOfDice_SaveData", PauseMenuUI.MusicVolumeKey, PauseMenuUI.SfxVolumeKey };
        private readonly string[] backup = new string[3];
        private readonly bool[] had = new bool[3];

        private static readonly string[] BrawlNpcs = { "Baldur", "Othelia", "Barnaby", "Mirabel" };

        private static string OnlyNpc => Environment.GetEnvironmentVariable("BRAWL_NPC");

        public static readonly string[] Heroes = { "Character_Warrior_SirRoland", "Character_Mage_Elira", "Character_Rogue_Corvo" };

        [SetUp]
        public void BackupSave()
        {
            for (int i = 0; i < SavedKeys.Length; i++)
            {
                had[i] = PlayerPrefs.HasKey(SavedKeys[i]);
                if (!had[i]) continue;
                backup[i] = i == 0 ? PlayerPrefs.GetString(SavedKeys[i]) : PlayerPrefs.GetFloat(SavedKeys[i]).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        [TearDown]
        public void RestoreSave()
        {
            Time.timeScale = 1f;
            for (int i = 0; i < SavedKeys.Length; i++)
            {
                if (!had[i]) PlayerPrefs.DeleteKey(SavedKeys[i]);
                else if (i == 0) PlayerPrefs.SetString(SavedKeys[i], backup[i]);
                else PlayerPrefs.SetFloat(SavedKeys[i], float.Parse(backup[i], System.Globalization.CultureInfo.InvariantCulture));
            }
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Side-by-side shots of the hero next to each villager, at the current size and at the sizes given in
        /// HERO_SCALES ("1,0.92,0.9" = model scale factors). Runs only when HERO_LINEUP names a folder.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator HeroHeight_Lineup([ValueSource(nameof(Heroes))] string hero)
        {
            string dir = Environment.GetEnvironmentVariable("HERO_LINEUP");
            if (string.IsNullOrEmpty(dir)) yield break;
            LogAssert.ignoreFailingMessages = true;
            Directory.CreateDirectory(dir);
            string[] factors = (Environment.GetEnvironmentVariable("HERO_SCALES") ?? "1").Split(';');

            yield return StartAdventure(hero);
            PlayerUnit player = Hero();
            Transform model = null;
            foreach (Animator a in player.GetComponentsInChildren<Animator>())
                if (a.gameObject.activeInHierarchy && a.transform != player.transform) { model = a.transform; break; }
            Assert.IsNotNull(model, "the shown hero model");
            Vector3 baseScale = model.localScale;

            var camObj = new GameObject("LineupCamera");
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 30f;
            var report = new StringBuilder();

            foreach (string f in factors)
            {
                float factor = float.Parse(f, System.Globalization.CultureInfo.InvariantCulture);
                model.localScale = baseScale * factor;
                foreach (VillageNPC npc in UnityEngine.Object.FindObjectsByType<VillageNPC>(FindObjectsSortMode.None))
                {
                    if (npc.transform.position.y < -10f || Array.IndexOf(BrawlNpcs, Key(npc.NpcName)) < 0) continue;
                    Vector3 fwd = npc.transform.forward;
                    Vector3 side = Vector3.Cross(Vector3.up, fwd).normalized;
                    Teleport(npc.transform.position + side * 1.3f, npc.transform.rotation);
                    yield return Frames(15);
                    Vector3 mid = (npc.transform.position + player.transform.position) * 0.5f;
                    camObj.transform.position = mid + fwd * 7.5f + Vector3.up * 1.6f;
                    camObj.transform.LookAt(mid + Vector3.up * 1.4f);
                    report.AppendLine($"{Short(hero)} x{f}: head {HeadY(player.gameObject) - FeetY(player.gameObject):F2} vs {npc.NpcName} {HeadY(npc.gameObject) - FeetY(npc.gameObject):F2}");
                    yield return Shot(cam, Path.Combine(dir, $"{Short(hero)}_x{f}_{Key(npc.NpcName)}.png"));
                }
            }
            model.localScale = baseScale;
            UnityEngine.Object.Destroy(camObj);
            File.AppendAllText(Path.Combine(dir, "lineup.txt"), report.ToString());
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Brawl_GridLiesOnTheGround_NextToEveryVillager([ValueSource(nameof(Heroes))] string hero)
        {
            LogAssert.ignoreFailingMessages = true;
            string only = Environment.GetEnvironmentVariable("BRAWL_ONLY");
            if (!string.IsNullOrEmpty(only) && !hero.Contains(only)) yield break;
            string shots = Environment.GetEnvironmentVariable("BRAWL_SHOTS");
            bool takeShots = !string.IsNullOrEmpty(shots);
            if (takeShots) Directory.CreateDirectory(shots);
            var report = new StringBuilder();

            yield return StartAdventure(hero);
            PlayerUnit player = Hero();
            float heroHeight = MeshHeight(player.gameObject, out _);
            report.AppendLine($"HERO {hero} height {heroHeight:F2} head {HeadY(player.gameObject) - FeetY(player.gameObject):F2} scale {player.transform.lossyScale.y:F3}");

            List<string> names = new List<string>();
            foreach (VillageNPC npc in UnityEngine.Object.FindObjectsByType<VillageNPC>(FindObjectsSortMode.None))
            {
                if (npc.transform.position.y < -10f) continue;
                float h = MeshHeight(npc.gameObject, out float feet);
                report.AppendLine($"NPC '{npc.NpcName}' ({npc.name}) height {h:F2} head {HeadY(npc.gameObject) - feet:F2} scale {npc.transform.lossyScale.y:F3} feet {feet:F2} at {npc.transform.position}");
                if (Array.IndexOf(BrawlNpcs, Key(npc.NpcName)) >= 0 && (string.IsNullOrEmpty(OnlyNpc) || npc.NpcName.Contains(OnlyNpc))) names.Add(npc.name);
            }
            names.Sort();

            var failures = new List<string>();
            for (int n = 0; n < names.Count; n++)
            {
                if (n > 0) yield return StartAdventure(hero);
                player = Hero();
                VillageNPC npc = FindNpc(names[n]);
                Vector3 spot = npc.transform.position + npc.transform.forward * 2.2f;
                Teleport(spot, Quaternion.LookRotation(-npc.transform.forward));
                yield return Frames(20);

                if (takeShots) yield return Shot(GameCamera(), Path.Combine(shots, $"{Short(hero)}_{npc.name}_side.png"));
                NpcBrawlerUnit brawl = npc.StartFight(player);
                Assert.IsNotNull(brawl, "the brawl starts");
                yield return Frames(30);

                GridManager grid = GridManager.Instance;
                report.AppendLine($"-- BRAWL {npc.NpcName}: grid y {grid.transform.position.y:F3}");
                int open = 0, shut = 0, sunk = 0, raised = 0;
                foreach (GridTile tile in grid.GetComponentsInChildren<GridTile>())
                {
                    Vector3 p = tile.transform.position;
                    string what = Ground(p, out float groundY);
                    float dy = p.y - groundY;
                    if (tile.IsWalkable) open++; else shut++;
                    if (tile.IsWalkable && dy < -0.03f) sunk++;
                    if (tile.IsWalkable && dy > 0.3f) raised++;
                    if (!tile.IsWalkable || Mathf.Abs(dy) > 0.15f)
                        report.AppendLine($"   tile {tile.GridPosition} walk {tile.IsWalkable} y {p.y:F2} ground {groundY:F2} ({what}) dy {dy:F2} blockers {Blockers(p)}");
                }
                float heroFeet = FeetY(player.gameObject);
                GridTile heroTile = player.CurrentTile;
                float tileY = heroTile != null ? heroTile.transform.position.y : float.NaN;
                Ground(player.transform.position, out float underHero);
                report.AppendLine($"   tiles open {open} shut {shut} sunk {sunk} raised {raised}; hero feet {heroFeet:F2} tile {tileY:F2} ground {underHero:F2} pivot {player.transform.position.y:F2}");
                float npcFeet = FeetY(npc.gameObject);
                report.AppendLine($"   npc feet {npcFeet:F2} pivot {npc.transform.position.y:F2}");

                if (takeShots) yield return Shot(GameCamera(), Path.Combine(shots, $"{Short(hero)}_{npc.name}_grid.png"));
                if (Mathf.Abs(heroFeet - underHero) > 0.15f) failures.Add($"{npc.NpcName}: hero feet {heroFeet:F2} vs ground {underHero:F2}");
                if (sunk > 10) failures.Add($"{npc.NpcName}: {sunk} open tiles under the ground");
                GridTile npcTile = brawl.CurrentTile;
                Ground(brawl.transform.position, out float underNpc);
                if (npcTile == null || npcTile.transform.position.y < underNpc - 0.03f)
                    failures.Add($"{npc.NpcName}: their tile {(npcTile != null ? npcTile.transform.position.y : -99f):F2} is under the floor {underNpc:F2}");
            }

            if (takeShots) File.AppendAllText(Path.Combine(shots, "report.txt"), report.ToString());
            Debug.Log(report.ToString());
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        private static string Key(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            foreach (string k in BrawlNpcs)
                if (name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return k;
            return name;
        }

        /// <summary>What the grid's obstacle scan finds over a tile, with each collider's height span.</summary>
        private static string Blockers(Vector3 p)
        {
            var sb = new StringBuilder();
            foreach (Collider h in Physics.OverlapBox(p + Vector3.up, new Vector3(0.56f, 0.9f, 0.56f)))
            {
                if (h.isTrigger || h.GetComponentInParent<GridTile>() != null || h.GetComponentInParent<CombatUnit>() != null) continue;
                sb.Append(h.name).Append('/').Append(h.GetType().Name).Append('@').Append(h.bounds.min.y.ToString("F2")).Append("..").Append(h.bounds.max.y.ToString("F2")).Append(' ');
            }
            return sb.ToString();
        }

        private static string Short(string hero) => hero.Substring(hero.LastIndexOf('_') + 1);

        private static VillageNPC FindNpc(string objectName)
        {
            foreach (VillageNPC npc in UnityEngine.Object.FindObjectsByType<VillageNPC>(FindObjectsSortMode.None))
                if (npc.name == objectName && npc.transform.position.y > -10f) return npc;
            return null;
        }

        /// <summary>Highest solid ground under <paramref name="p"/>: skips triggers, units, grid tiles and plants.</summary>
        private static string Ground(Vector3 p, out float y)
        {
            RaycastHit[] hits = Physics.RaycastAll(p + Vector3.up * 4f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit h in hits)
            {
                if (h.collider.GetComponentInParent<CombatUnit>() != null) continue;
                if (h.collider.GetComponentInParent<PlayerUnit>() != null) continue;
                if (h.collider.GetComponentInParent<VillageNPC>() != null) continue;
                if (h.collider.GetComponentInParent<GridTile>() != null) continue;
                if (h.collider.GetComponent<ClickThrough>() != null) continue;
                y = h.point.y;
                return h.collider.name;
            }
            y = float.NaN;
            return "none";
        }

        private static float MeshHeight(GameObject root, out float feet)
        {
            Bounds b = BakedBounds(root);
            feet = b.min.y;
            return b.size.y;
        }

        private static float FeetY(GameObject root) => BakedBounds(root).min.y;

        /// <summary>World height of the highest active bone named like a head (the base of the skull).</summary>
        private static float HeadY(GameObject root)
        {
            float best = float.NaN;
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLowerInvariant();
                if (!n.EndsWith("head") || n.Contains("end") || n.Contains("top")) continue;
                if (float.IsNaN(best) || t.position.y > best) best = t.position.y;
            }
            return best;
        }

        private static Bounds BakedBounds(GameObject root)
        {
            bool any = false;
            Bounds b = default;
            var mesh = new Mesh();
            var verts = new List<Vector3>();
            foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                smr.BakeMesh(mesh, true);
                mesh.GetVertices(verts);
                Matrix4x4 m = smr.transform.localToWorldMatrix;
                foreach (Vector3 v in verts)
                {
                    Vector3 w = m.MultiplyPoint3x4(v);
                    if (!any) { b = new Bounds(w, Vector3.zero); any = true; }
                    else b.Encapsulate(w);
                }
            }
            if (!any)
            {
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                {
                    if (r is ParticleSystemRenderer || !r.enabled) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
            }
            UnityEngine.Object.Destroy(mesh);
            return b;
        }

        private static IEnumerator StartAdventure(string hero)
        {
            SceneManager.LoadScene(TavernEntrance.VillageSceneName);
            yield return Frames(10);
            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            Assert.IsNotNull(menu, "main menu");
#if UNITY_EDITOR
            CharacterClassSO cls = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>($"Assets/Data/{hero}.asset");
#else
            CharacterClassSO cls = null;
#endif
            menu.SelectCharacterClass(cls);
            float until = Time.realtimeSinceStartup + 30f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            yield return Frames(10);
            StoryPanelUI.CloseIfOpen();
            yield return null;
        }

        private static PlayerUnit Hero() => UnityEngine.Object.FindAnyObjectByType<PlayerUnit>();

        private static Camera GameCamera()
        {
            CameraFollow follow = UnityEngine.Object.FindAnyObjectByType<CameraFollow>();
            return follow != null ? follow.GetComponent<Camera>() : Camera.main;
        }

        private static void Teleport(Vector3 position, Quaternion rotation)
        {
            PlayerExplorationMovement move = Hero().GetComponent<PlayerExplorationMovement>();
            if (move != null) move.TeleportTo(position, rotation);
            else Hero().transform.position = position;
        }

        private static IEnumerator Shot(Camera cam, string file)
        {
            yield return null;
            const int w = 1600, h = 900;
            RenderTexture rt = new RenderTexture(w, h, 24);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            cam.targetTexture = prev;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }
    }
}
