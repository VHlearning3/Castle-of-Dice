using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>Temporary probe for the playtest fix plan (2026-12-01): paths, blockers, the bag, unit names.</summary>
    [Category("Slow")]
    [Category("Playtest")]
    public class PlaytestProbe
    {
        private readonly StringBuilder sb = new StringBuilder();
        private string saveBackup;

        [SetUp] public void Up() { saveBackup = PlayerPrefs.HasKey(TestSaveIsolation.Key) ? PlayerPrefs.GetString(TestSaveIsolation.Key) : null; PartySpawner.Enabled = true; }
        [TearDown] public void Down()
        {
            Time.timeScale = 1f;
            PlayerPrefs.DeleteKey(SaveSystem.AutosaveKey);
            if (saveBackup != null) PlayerPrefs.SetString(TestSaveIsolation.Key, saveBackup); else PlayerPrefs.DeleteKey(TestSaveIsolation.Key);
            PlayerPrefs.Save();
            PartySpawner.ClearChosenCrew();
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator Probe()
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 15; i++) yield return null;
            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            menu.OpenClassSelection();
            yield return null;
            HeroRosterSO roster = HeroRosterSO.Instance;
            menu.PickHero(roster.ClassFor(CharacterClassType.Mage));
            menu.PickHero(roster.ClassFor(CharacterClassType.Bard));
            menu.PickHero(roster.ClassFor(CharacterClassType.Druid));
            menu.BeginPickedAdventure();
            yield return Load();
            StoryPanelUI.CloseIfOpen();
            yield return Wait(1f);

            // Vargrave act 4 with click-to-move: stairs, Elowen, back down, the cult's note
            StoryFlags.Set(VargraveQuest.AcceptedFlag);
            StoryFlags.Set(VargraveQuest.MarshFightWonFlag);
            StoryFlags.Set(VargraveQuest.MetCasimirFlag);
            StoryFlags.Set(VargraveQuest.SupperFlag);
            yield return Go("Zone_10_ElowensTower", "");
            VargraveNpc up = Npc(VargraveNpc.Kind.StairsUp), down = Npc(VargraveNpc.Kind.StairsDown), elowen = Npc(VargraveNpc.Kind.Elowen), note = Npc(VargraveNpc.Kind.CultNote);
            foreach (DungeonRoomController r in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (r.IsCleared) continue;
                r.TriggerEncounter();
                yield return Wait(2f);
                if (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive)
                {
                    var foes = new List<EnemyUnit>();
                    foreach (CombatUnit u in TurnManager.Instance.ActiveUnits) if (u is EnemyUnit e) foes.Add(e);
                    foreach (EnemyUnit e in foes) e.TakeDamage(999);
                }
                float t = Time.realtimeSinceStartup + 15f;
                while (Time.realtimeSinceStartup < t && TurnManager.Instance != null && TurnManager.Instance.IsCombatActive) yield return null;
                yield return Wait(3f);
                StoryPanelUI.CloseIfOpen();
                if (LevelUpUIController.Instance != null) LevelUpUIController.Instance.DiscardPendingLevelUps();
                if (CastleOfTheD20.Dialogue.DialogueController.Instance.IsInDialogue) CastleOfTheD20.Dialogue.DialogueController.Instance.EndDialogue();
                sb.AppendLine($"  fight {r.roomKey} cleared {r.IsCleared}");
            }
            yield return Wait(1f);
            yield return Walk("arrival -> stairs up", up.transform);
            sb.AppendLine($"  at stairs: dist {Flat(Party.Leader.transform.position, up.transform.position):0.0} (radius {up.InteractionRadius}) canInteract {up.CanInteract(Party.Leader)}");
            if (Party.Leader.transform.position.y < 3f) { sb.AppendLine("  (stairs not used by the click: forcing)"); up.Interact(Party.Leader); }
            yield return Wait(1f);
            sb.AppendLine($"  after stairs up: leader at {Party.Leader.transform.position}");
            yield return Walk("upstairs -> Elowen", elowen.transform);
            sb.AppendLine($"  at Elowen: dist {Flat(Party.Leader.transform.position, elowen.transform.position):0.0} canInteract {elowen.CanInteract(Party.Leader)}");
            yield return Wait(0.5f);
            if (!CastleOfTheD20.Dialogue.DialogueController.Instance.IsInDialogue) { sb.AppendLine("  (Elowen did not talk from the click: forcing)"); elowen.Interact(Party.Leader); }
            yield return Wait(0.5f);
            var dc = CastleOfTheD20.Dialogue.DialogueController.Instance;
            for (int i = 0; i < 6 && dc.IsInDialogue; i++)
            {
                var opts = dc.GetVisibleOptions(dc.CurrentNode);
                sb.AppendLine("  Elowen choices: " + string.Join(" | ", opts.ConvertAll(o => o.OptionText)));
                CastleOfTheD20.Dialogue.DialogueOption pick = opts[opts.Count - 1];
                foreach (var o in opts) if (o.OptionText.Contains("formula")) pick = o;
                dc.SelectOption(pick);
                yield return Wait(0.5f);
            }
            if (dc.IsInDialogue) dc.EndDialogue();
            yield return Wait(0.5f);
            sb.AppendLine($"  formula flag {StoryFlags.Has(VargraveQuest.FormulaHalfTowerFlag)}, note interactable {note.IsInteractable}, note visible {note.gameObject.activeInHierarchy}");
            yield return Walk("Elowen -> stairs down", down.transform);
            yield return Wait(1f);
            if (Party.Leader.transform.position.y > 3f) { sb.AppendLine("  (stairs down not used by the click: forcing)"); down.Interact(Party.Leader); }
            yield return Wait(1f);
            sb.AppendLine($"  after stairs down: leader at {Party.Leader.transform.position}");
            yield return Walk("downstairs -> cult note", note.transform);
            sb.AppendLine($"  at note: dist {Flat(Party.Leader.transform.position, note.transform.position):0.0} (radius {note.InteractionRadius}) canInteract {note.CanInteract(Party.Leader)}");
            yield return Wait(0.5f);
            if (!dc.IsInDialogue) { sb.AppendLine("  (note did not open from the click: forcing)"); note.Interact(Party.Leader); }
            yield return Wait(0.5f);
            if (dc.IsInDialogue) { sb.AppendLine("  note says: " + dc.CurrentNode.DialogueText.Replace((char)10, ' ')); dc.SelectOption(dc.GetVisibleOptions(dc.CurrentNode)[0]); }
            yield return Wait(0.5f);
            if (dc.IsInDialogue) dc.EndDialogue();
            sb.AppendLine($"  CasimirTaken {StoryFlags.Has(VargraveQuest.CasimirTakenFlag)}; quest objective: {VargraveQuest.GetObjective(3)}");
            yield return Go("Zone_8_BlackfenMarsh", "");
            foreach (DoorTeleporter d in UnityEngine.Object.FindObjectsByType<DoorTeleporter>(FindObjectsSortMode.None))
                sb.AppendLine($"  marsh door {d.name} -> {d.TargetSceneName} locked {d.IsStoryLocked}");

            string dir = Environment.GetEnvironmentVariable("PLAYTEST_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "Logs";
            File.WriteAllText(System.IO.Path.Combine(dir, "probe.txt"), sb.ToString());
        }

        private IEnumerator PathProbe(string label, Transform target)
        {
            sb.AppendLine("== " + label);
            PlayerUnit hero = Party.Leader;
            if (target == null || hero == null) { sb.AppendLine("  target or hero missing"); yield break; }
            Vector3 from = hero.transform.position, to = target.position;
            bool built = RuntimeNavMesh.EnsureCovers(from, to, hero.transform);
            yield return null;
            bool fromOk = NavMesh.SamplePosition(from, out NavMeshHit fh, 2.5f, NavMesh.AllAreas);
            bool toOk = NavMesh.SamplePosition(to, out NavMeshHit th, 3f, NavMesh.AllAreas);
            sb.AppendLine($"  from {from} (on mesh {fromOk}) to {target.name} {to} (on mesh {toOk}{(toOk ? " at " + th.position : "")}), built {built}");
            if (!fromOk || !toOk) yield break;
            var path = new NavMeshPath();
            NavMesh.CalculatePath(fh.position, th.position, NavMesh.AllAreas, path);
            Vector3 end = path.corners.Length > 0 ? path.corners[path.corners.Length - 1] : fh.position;
            sb.AppendLine($"  path {path.status}, {path.corners.Length} corners, ends at {end} ({Vector3.Distance(end, th.position):0.0} m short)");
            if (path.status != NavMeshPathStatus.PathComplete)
            {
                // What stands between where the path gives up and the goal
                Vector3 a = end + Vector3.up * 1f, b = th.position + Vector3.up * 1f;
                var seen = new HashSet<string>();
                foreach (RaycastHit h in Physics.SphereCastAll(a, 0.45f, (b - a).normalized, Vector3.Distance(a, b), ~((1 << 2) | (1 << 8) | (1 << 9)), QueryTriggerInteraction.Ignore))
                    if (seen.Add(Path(h.collider.transform))) sb.AppendLine($"    blocker {Path(h.collider.transform)} ({h.collider.GetType().Name}) at {h.point}");
            }
        }

        private static VargraveNpc Npc(VargraveNpc.Kind kind)
        {
            foreach (VargraveNpc n in UnityEngine.Object.FindObjectsByType<VargraveNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (n.NpcKind == kind) return n;
            return null;
        }

        private static float Flat(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

        /// <summary>Click-to-move to a target, the way a click on it does; reports where the hero ends up.</summary>
        private IEnumerator Walk(string label, Transform target)
        {
            PlayerUnit hero = Party.Leader;
            PlayerExplorationMovement mover = hero.GetComponent<PlayerExplorationMovement>();
            sb.AppendLine($"  before {label}: mode {GameManager.Instance?.CurrentMode}, explorationInput {GameInput.IsExplorationInputEnabled}");
            Interactable it = target.GetComponent<Interactable>();
            bool started = it != null ? mover.WalkToInteract(it) : mover.MoveTo(target.position, false);
            float until = Time.realtimeSinceStartup + 20f;
            Vector3 last = hero.transform.position; float still = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup < until)
            {
                if ((hero.transform.position - last).sqrMagnitude > 0.01f) { last = hero.transform.position; still = Time.realtimeSinceStartup; }
                if (!mover.IsMoving && Time.realtimeSinceStartup - still > 1f) break;
                yield return null;
            }
            sb.AppendLine($"== walk {label}: started {started}, ended {Flat(hero.transform.position, target.position):0.0} m from {target.name} at {hero.transform.position}");
        }

        private static Transform Door(string scene)
        {
            foreach (DoorTeleporter d in UnityEngine.Object.FindObjectsByType<DoorTeleporter>(FindObjectsSortMode.None)) if (d.TargetSceneName == scene) return d.transform;
            return null;
        }

        private static Transform Find(string name)
        {
            GameObject go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }

        private IEnumerator Go(string scene, string spawn)
        {
            SceneLoader.Instance.LoadScene(scene, spawn);
            yield return null; yield return null;
            yield return Load();
            StoryPanelUI.CloseIfOpen();
            yield return Wait(2f);
            sb.AppendLine($"-- in {SceneManager.GetActiveScene().name}, leader at {(Party.Leader != null ? Party.Leader.transform.position.ToString() : "none")}");
        }

        private static IEnumerator Load()
        {
            float until = Time.realtimeSinceStartup + 60f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < 5; i++) yield return null;
        }

        private static IEnumerator Wait(float s) { float u = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < u) yield return null; }

        private static string Path(Transform t)
        {
            string p = t.name;
            for (Transform x = t.parent; x != null; x = x.parent) p = x.name + "/" + p;
            return p;
        }
    }
}
