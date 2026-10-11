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
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// Vili 2026-10-12: things the hero picks up (the signet ring, scrap, other items) stayed on the ground. Goes
    /// through every zone, takes every loose pickup there and checks nothing of it is still drawn, neither its
    /// own model nor a separate model standing on the same spot. Coming back to the zone must not bring them back.
    /// With PICKUP_SHOTS_DIR set, saves a before/after screenshot of each pickup.
    /// </summary>
    public class PickupVanishPlayTests
    {
        private static readonly string[] SavedKeys = { "CastleOfDice_SaveData", "CastleOfDice_MusicVolume", "CastleOfDice_SfxVolume" };
        private readonly string[] backup = new string[3];
        private readonly bool[] had = new bool[3];
        private string shots;

        private static readonly string[] Zones =
        {
            "Zone_1_VillageAndCellar", "Zone_Tavern", "Zone_2_ForestPath", "Zone_2.5_SecretForestPath", "Zone_3_CastleCourtyard",
            "Zone_4_Library", "Zone_5_CastleHall", "Zone_6_Tower", "Zone_7_ThroneRoom"
        };

        [SetUp]
        public void BackupSave()
        {
            for (int i = 0; i < SavedKeys.Length; i++)
            {
                had[i] = PlayerPrefs.HasKey(SavedKeys[i]);
                if (!had[i]) continue;
                backup[i] = i == 0 ? PlayerPrefs.GetString(SavedKeys[i]) : PlayerPrefs.GetFloat(SavedKeys[i]).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }
            shots = Environment.GetEnvironmentVariable("PICKUP_SHOTS_DIR");
            if (!string.IsNullOrEmpty(shots)) Directory.CreateDirectory(shots);
            DevTools.EncounterDebugOverlay.Visible = false;
        }

        [TearDown]
        public void RestoreSave()
        {
            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) DialogueController.Instance.EndDialogue();
            Time.timeScale = 1f;
            for (int i = 0; i < SavedKeys.Length; i++)
            {
                if (!had[i]) PlayerPrefs.DeleteKey(SavedKeys[i]);
                else if (i == 0) PlayerPrefs.SetString(SavedKeys[i], backup[i]);
                else PlayerPrefs.SetFloat(SavedKeys[i], float.Parse(backup[i], System.Globalization.CultureInfo.InvariantCulture));
            }
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryPickup_DisappearsWhenTaken_AndStaysGone()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return StartAdventure();
            // The Tower's treasure is unsealed, so the ring and the elixir can be taken
            StoryFlags.Set(TowerChallenge.RunesSolvedFlag);
            StoryFlags.Set(TowerChallenge.CompletedFlag);

            var problems = new List<string>();
            var report = new StringBuilder();
            int taken = 0;
            foreach (string zone in Zones)
            {
                yield return Travel(zone);
                yield return Frames(20);

                List<Interactable> pickups = FindPickups();
                report.AppendLine($"{zone}: {pickups.Count} pickups");
                for (int p = 0; p < pickups.Count; p++)
                {
                    Interactable pickup = pickups[p];
                    if (pickup == null || !pickup.gameObject.activeInHierarchy) continue;
                    string label = $"{zone}/{Path(pickup.transform)}";

                    List<Renderer> own = VisibleRenderers(pickup.transform);
                    if (own.Count == 0)
                    {
                        report.AppendLine($"  {label}: nothing drawn before taking it (already gone?)");
                        continue;
                    }
                    Bounds b = own[0].bounds;
                    for (int i = 1; i < own.Count; i++) b.Encapsulate(own[i].bounds);
                    List<Renderer> nearby = Neighbours(pickup.transform, b);

                    var before = new HashSet<WorldPickup>(UnityEngine.Object.FindObjectsByType<WorldPickup>(FindObjectsSortMode.None));

                    string file = $"{zone}_{p:00}_{pickup.name}";
                    yield return Shot(file + "_a.png", b.center);
                    pickup.Interact(Hero());
                    taken++;
                    yield return Frames(15);
                    CloseModals();
                    yield return Shot(file + "_b.png", b.center);

                    var left = new List<string>();
                    // Nothing new pops out where a loose pickup lay (a potion there looked like the pickup had stayed)
                    foreach (WorldPickup popped in UnityEngine.Object.FindObjectsByType<WorldPickup>(FindObjectsSortMode.None))
                    {
                        if (!before.Contains(popped)) left.Add("(popped out) " + popped.name);
                    }
                    foreach (Renderer r in own)
                    {
                        if (r != null && r.enabled && r.gameObject.activeInHierarchy) left.Add(Path(r.transform));
                    }
                    foreach (Renderer r in nearby)
                    {
                        if (r != null && r.enabled && r.gameObject.activeInHierarchy) left.Add("(beside it) " + Path(r.transform));
                    }
                    report.AppendLine($"  {label} [{pickup.GetType().Name}] {(left.Count == 0 ? "gone" : "LEFT: " + string.Join(", ", left))}");
                    if (left.Count > 0) problems.Add($"{label} still shows {string.Join(", ", left)}");
                }

                // Coming back: nothing taken reappears
                yield return Travel(zone);
                yield return Frames(20);
                foreach (Interactable pickup in FindPickups())
                {
                    if (pickup is WorldPickup || pickup is MagicItemPickup || pickup is HeroFindPickup)
                    {
                        if (VisibleRenderers(pickup.transform).Count > 0) problems.Add($"{zone}/{Path(pickup.transform)} is back after returning");
                    }
                    else if (pickup is GiantElixirInteraction elixir && elixir.IsConsumed && elixir.VisualBottle != null && elixir.VisualBottle.activeInHierarchy)
                    {
                        problems.Add($"{zone}: the elixir's vial is back");
                    }
                    else if (pickup is ChestRewardInteraction chest && chest.HideWhenLooted && chest.IsOpen && VisibleRenderers(chest.transform).Count > 0)
                    {
                        problems.Add($"{zone}/{Path(chest.transform)} is back after returning");
                    }
                }
            }

            Debug.Log("[PickupVanishPlayTests] Took " + taken + " pickups\n" + report);
            if (!string.IsNullOrEmpty(shots)) File.WriteAllText(System.IO.Path.Combine(shots, "report.txt"), report.ToString());
            Assert.Greater(taken, 5, "the zones hold pickups");
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>
        /// The Tower's pedestal holds the elixir and the ring side by side: a click on either must use that one,
        /// from every side and also after the other is taken.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TowerPedestal_ClicksReachTheRingAndTheElixir()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return StartAdventure();
            StoryFlags.Set(TowerChallenge.RunesSolvedFlag);
            StoryFlags.Set(TowerChallenge.CompletedFlag);
            yield return Travel("Zone_6_Tower");
            yield return Frames(20);

            GiantElixirInteraction elixir = UnityEngine.Object.FindAnyObjectByType<GiantElixirInteraction>();
            ChestRewardInteraction ring = GameObject.Find("SignetRing_Pickup").GetComponent<ChestRewardInteraction>();
            PlayerInteractionRaycaster clicks = UnityEngine.Object.FindAnyObjectByType<PlayerInteractionRaycaster>();
            Assert.IsNotNull(clicks, "the hero's click handler");
            Vector3 vialAt = Centre(elixir.VisualBottle.transform);
            Vector3 ringAt = Centre(ring.transform);
            Vector3 pedestal = elixir.transform.position;

            var report = new StringBuilder();
            var problems = new List<string>();
            Vector3[] sides = { new Vector3(0f, 0f, -3f), new Vector3(3f, 0f, 0f), new Vector3(-3f, 0f, 0f), new Vector3(0f, 0f, 3f), new Vector3(-2.2f, 0f, -2.2f) };
            foreach (Vector3 side in sides)
            {
                Teleport(pedestal + side, Quaternion.LookRotation(-side));
                yield return Frames(60);
                string onRing = NameOf(Pick(clicks, ringAt)), onVial = NameOf(Pick(clicks, vialAt));
                report.AppendLine($"hero at {side}: ring click -> {onRing}, vial click -> {onVial}");
                if (onRing != ring.name) problems.Add($"from {side} a click on the ring uses {onRing}");
                if (onVial != elixir.name) problems.Add($"from {side} a click on the vial uses {onVial}");
            }

            // Drink first: the empty pedestal must not keep catching clicks meant for the ring
            Teleport(pedestal + sides[0], Quaternion.identity);
            yield return Frames(60);
            Pick(clicks, vialAt)?.TriggerInteraction(Hero());
            yield return Frames(10);
            Assert.IsTrue(elixir.IsConsumed, "the click drank the elixir");
            yield return WaitSeconds(2.5f);
            CloseModals();
            foreach (Vector3 side in sides)
            {
                Teleport(pedestal + side, Quaternion.LookRotation(-side));
                yield return Frames(60);
                string onRing = NameOf(Pick(clicks, ringAt));
                report.AppendLine($"after drinking, hero at {side}: ring click -> {onRing}");
                if (onRing != ring.name) problems.Add($"after drinking, from {side} a click on the ring uses {onRing}");
            }

            Teleport(pedestal + sides[0], Quaternion.identity);
            yield return Frames(60);
            Interactable picked = Pick(clicks, ringAt);
            if (picked != null) picked.TriggerInteraction(Hero());
            yield return Frames(10);
            Assert.IsTrue(ring.IsOpen, "a click took the ring");
            Assert.AreEqual(0, VisibleRenderers(ring.transform).Count, "and it is gone");
            Interactable after = Pick(clicks, ringAt);
            report.AppendLine("after taking the ring, its spot -> " + NameOf(after));
            Assert.IsNull(after, "nothing is left to click where the ring lay (no potion pops out of it)");

            Debug.Log("[PickupVanishPlayTests] Pedestal clicks\n" + report);
            if (!string.IsNullOrEmpty(shots)) File.WriteAllText(System.IO.Path.Combine(shots, "pedestal_clicks.txt"), report.ToString());
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>The scrap heap a won fight leaves (its scrap already paid) shrinks away instead of staying.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator FightScrapHeap_VanishesAfterAMoment()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return StartAdventure();
            ScrapRemains heap = LootDrops.LeaveScrapRemainsAt(Hero().transform.position + new Vector3(2f, 0f, 0f));
            Assert.IsNotNull(heap, "the loot table has its scrap heap");
            GameObject go = heap.gameObject;
            yield return Frames(5);
            Assert.IsTrue(go != null && VisibleRenderers(go.transform).Count > 0, "the heap shows where the enemy fell");
            yield return WaitSeconds(ScrapRemains.LingerSeconds + ScrapRemains.VanishSeconds + 0.5f);
            Assert.IsTrue(go == null, "then it is gone");
        }

        private static Interactable Pick(PlayerInteractionRaycaster clicks, Vector3 world)
        {
            Camera cam = Camera.main;
            Vector3 screen = cam.WorldToScreenPoint(world);
            return clicks.PickInteractableAt(new Vector2(screen.x, screen.y));
        }

        private static string NameOf(Interactable i) => i != null ? i.name : "(nothing)";

        private static Vector3 Centre(Transform root)
        {
            List<Renderer> own = VisibleRenderers(root);
            if (own.Count == 0) return root.position;
            Bounds b = own[0].bounds;
            for (int i = 1; i < own.Count; i++) b.Encapsulate(own[i].bounds);
            return b.center;
        }

        private static void Teleport(Vector3 position, Quaternion rotation)
        {
            PlayerExplorationMovement move = Hero().GetComponent<PlayerExplorationMovement>();
            position.y = Hero().transform.position.y;
            if (move != null) move.TeleportTo(position, rotation);
            else Hero().transform.position = position;
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>Loose things to take: field pickups, magic items, hero finds, the elixir and the ring/herbs.</summary>
        private static List<Interactable> FindPickups()
        {
            var list = new List<Interactable>();
            foreach (Interactable i in UnityEngine.Object.FindObjectsByType<Interactable>(FindObjectsSortMode.InstanceID))
            {
                if (!i.gameObject.activeInHierarchy) continue;
                if (i is WorldPickup || i is MagicItemPickup || i is HeroFindPickup || i is GiantElixirInteraction) list.Add(i);
                else if (i is ChestRewardInteraction chest && chest.HideWhenLooted && !chest.IsOpen) list.Add(i);
            }
            return list;
        }

        /// <summary>Renderers drawing the pickup itself (its glow beacon hides on its own and is left out).</summary>
        private static List<Renderer> VisibleRenderers(Transform root)
        {
            var list = new List<Renderer>();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.GetComponentInParent<PickupBeacon>() != null) continue;
                if (root.GetComponent<GiantElixirInteraction>() != null && r.transform == root) continue; // the pedestal stays
                list.Add(r);
            }
            return list;
        }

        /// <summary>Small models outside the pickup that sit right where it is drawn (a stray copy of its model).</summary>
        private static List<Renderer> Neighbours(Transform root, Bounds b)
        {
            var list = new List<Renderer>();
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.transform.IsChildOf(root) || r.GetComponentInParent<PickupBeacon>() != null) continue;
                if (r.GetComponentInParent<CombatUnit>() != null || r is ParticleSystemRenderer) continue;
                Bounds rb = r.bounds;
                if (rb.size.magnitude > Mathf.Max(2.5f, b.size.magnitude * 2f)) continue;
                if (Vector3.Distance(rb.center, b.center) > Mathf.Max(0.35f, b.extents.magnitude * 0.6f)) continue;
                list.Add(r);
            }
            return list;
        }

        private static string Path(Transform t)
        {
            string p = t.name;
            for (Transform parent = t.parent; parent != null; parent = parent.parent) p = parent.name + "/" + p;
            return p;
        }

        private IEnumerator StartAdventure()
        {
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            yield return Frames(10);
            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            Assert.IsNotNull(menu, "main menu");
#if UNITY_EDITOR
            CharacterClassSO cls = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>("Assets/Data/Character_Rogue_Corvo.asset");
#else
            CharacterClassSO cls = null;
#endif
            menu.SelectCharacterClass(cls);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
        }

        private static IEnumerator Travel(string scene)
        {
            StoryPanelUI.CloseIfOpen();
            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) DialogueController.Instance.EndDialogue();
            GameManager.Instance?.SetMode(GamePlayMode.Exploration);
            SceneLoader.Instance.LoadScene(scene);
            yield return Frames(2);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
        }

        private static void CloseModals()
        {
            LevelUpUIController levelUp = LevelUpUIController.Instance;
            for (int i = 0; i < 5 && levelUp != null && levelUp.IsModalOpen; i++) levelUp.CloseLevelUpModal();
            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) DialogueController.Instance.EndDialogue();
            StoryPanelUI.CloseIfOpen();
        }

        private static PlayerUnit Hero() => UnityEngine.Object.FindAnyObjectByType<PlayerUnit>();

        private IEnumerator Shot(string file, Vector3 target)
        {
            if (string.IsNullOrEmpty(shots)) yield break;
            yield return null;
            Camera cam = Camera.main;
            if (cam == null) yield break;
            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            Vector3 eye = target + new Vector3(1.8f, 2.2f, -2.6f);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
            const int w = 800, h = 450;
            RenderTexture rt = new RenderTexture(w, h, 24);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(System.IO.Path.Combine(shots, file), tex.EncodeToPNG());
            cam.targetTexture = prev;
            RenderTexture.active = null;
            cam.transform.SetPositionAndRotation(oldPos, oldRot);
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);
        }

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 30f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            yield return Frames(10);
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }
    }
}
