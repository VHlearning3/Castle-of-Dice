using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// Vili 2026-10-12: the tavern's blonde elf warns of her twin and teaches a two-part magic word. In the Tower,
    /// after the rune challenge and the Giant's Elixir (whose vial disappears when drunk), the north wall asks for
    /// the word among three, one try only. The right one opens the mirror room; a wrong one keeps it shut for the
    /// adventure, also after coming back. With MIRRORWORD_SHOTS_DIR set, saves screenshots with the UI.
    /// </summary>
    public class MirrorWordPlayTests
    {
        private static readonly string[] SavedKeys = { "CastleOfDice_SaveData", "CastleOfDice_MusicVolume", "CastleOfDice_SfxVolume" };
        private readonly string[] backup = new string[3];
        private readonly bool[] had = new bool[3];
        private string shots;

        [SetUp]
        public void BackupSave()
        {
            for (int i = 0; i < SavedKeys.Length; i++)
            {
                had[i] = PlayerPrefs.HasKey(SavedKeys[i]);
                if (!had[i]) continue;
                backup[i] = i == 0 ? PlayerPrefs.GetString(SavedKeys[i]) : PlayerPrefs.GetFloat(SavedKeys[i]).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }
            shots = Environment.GetEnvironmentVariable("MIRRORWORD_SHOTS_DIR");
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

        [UnityTest, Timeout(400000)]
        public IEnumerator ElfTeachesTheWord_AndTheRightWordOpensTheWall()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return StartAdventure();

            // The tavern: the warning, then the word
            yield return Travel(TavernEntrance.SceneName, TavernEntrance.SpawnInTavern);
            GameObject elf = GameObject.Find(TavernElfWarning.ElfObjectName);
            Assert.IsNotNull(elf, "the blonde elf is in the tavern");
            TavernElfWarning warning = elf.GetComponent<TavernElfWarning>();
            Assert.IsNotNull(warning);
            warning.Interact(Hero());
            yield return Frames(3);
            DialogueController dialogue = DialogueController.Instance;
            Assert.IsTrue(dialogue.IsInDialogue);
            Assert.AreEqual(MirrorTwinQuest.WarningLine, dialogue.CurrentNode.DialogueText, "her warning comes first");
            Vector3 elfEye = elf.transform.position + elf.transform.forward * 2.6f + Vector3.up * 2.3f;
            Vector3 elfLook = elf.transform.position + Vector3.up * 0.9f;
            yield return WaitSeconds(2f);
            yield return Shot("elf_warning.png", elfEye, elfLook);
            dialogue.SelectOption(dialogue.CurrentNode.Options[0]);
            yield return Frames(3);
            Assert.AreEqual(MirrorTwinQuest.WordLine, dialogue.CurrentNode.DialogueText, "then she teaches the word");
            StringAssert.Contains(MirrorTwinQuest.MagicWord, dialogue.CurrentNode.DialogueText);
            yield return WaitSeconds(6f);
            yield return Shot("elf_word.png", elfEye, elfLook);
            dialogue.SelectOption(dialogue.CurrentNode.Options[0]);
            yield return Frames(3);
            Assert.IsFalse(dialogue.IsInDialogue, "the hero leaves");

            // The Tower: runes done, the wall still stands
            yield return Travel("Zone_6_Tower", "Spawn_From_Hall");
            TowerMirrorRoom opener = UnityEngine.Object.FindAnyObjectByType<TowerMirrorRoom>();
            TowerChallenge challenge = UnityEngine.Object.FindAnyObjectByType<TowerChallenge>();
            StoryFlags.Set(TowerChallenge.RunesSolvedFlag);
            int xpBefore = PlayerProgressionManager.Instance.Experience;
            challenge.TryComplete();
            yield return Frames(10);
            CloseLevelUp();
            // The challenge pays experience, not a level of its own
            Assert.AreEqual(xpBefore + ExperienceTable.TowerChallengeXP, PlayerProgressionManager.Instance.Experience, "the Tower challenge gives 200 XP");
            Assert.LessOrEqual(PlayerProgressionManager.Instance.CurrentLevel, ExperienceTable.LevelForXp(PlayerProgressionManager.Instance.Experience), "no level beyond what the XP reaches");
            yield return WaitSeconds(1f);
            Assert.IsFalse(opener.IsRevealed, "the runes alone do not open the wall");
            Assert.IsFalse(DialogueController.Instance.IsInDialogue, "the wall is silent before the elixir");

            // The elixir: the vial disappears, then the wall speaks
            GiantElixirInteraction elixir = UnityEngine.Object.FindAnyObjectByType<GiantElixirInteraction>();
            Assert.IsNotNull(elixir.VisualBottle, "the vial is found under the pedestal");
            Assert.IsTrue(elixir.VisualBottle.activeInHierarchy, "the vial stands on the pedestal");
            Transform glow = elixir.transform.Find(GiantElixirInteraction.GlowName);
            Teleport(elixir.transform.position + new Vector3(0f, 0f, -2.2f), Quaternion.identity);
            yield return Frames(30);
            Vector3 pedestalEye = elixir.transform.position + new Vector3(2.6f, 2.4f, 2.2f);
            Vector3 pedestalLook = elixir.transform.position + Vector3.up * 0.9f;
            yield return Shot("elixir_before.png", pedestalEye, pedestalLook);
            int maxBefore = Hero().MaxHP;
            elixir.Interact(Hero());
            Assert.AreEqual(maxBefore + GiantElixirInteraction.ElixirMaxHPBonus, Hero().MaxHP, "+15 Max HP");
            Assert.IsFalse(elixir.VisualBottle.activeInHierarchy, "the vial is gone once drunk");
            if (glow != null) Assert.IsFalse(glow.gameObject.activeInHierarchy, "and its glow");
            Assert.IsTrue(elixir.IsConsumed);
            yield return Frames(5);
            yield return Shot("elixir_after.png", pedestalEye, pedestalLook);

            // Each zone has its own dialogue controller: look it up again in the Tower
            float until = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < until)
            {
                dialogue = DialogueController.Instance;
                if (dialogue.IsInDialogue && dialogue.CurrentNode != null && dialogue.CurrentNode.DialogueText == MirrorWordGate.AskLine) break;
                CloseLevelUp();
                yield return null;
            }
            Assert.IsTrue(dialogue.IsInDialogue, "the north wall asks for the word after the elixir");
            Assert.AreEqual(MirrorWordGate.SpeakerName, dialogue.CurrentNode.SpeakerName);
            Assert.AreEqual(4, dialogue.CurrentNode.Options.Count);
            Vector3 wallEye = new Vector3(0f, 6.5f, -6f);
            Vector3 wallLook = opener.BlockingWall.position + Vector3.down * 1.5f;
            yield return WaitSeconds(6f);
            yield return Shot("tower_word_choice.png", wallEye, wallLook);

            DialogueOption right = null;
            foreach (DialogueOption o in dialogue.CurrentNode.Options)
            {
                if (o.OptionText.Contains(MirrorTwinQuest.MagicWord)) right = o;
            }
            Assert.IsNotNull(right, "the elf's word is one of the choices");
            dialogue.SelectOption(right);
            yield return Frames(3);
            Assert.AreEqual(MirrorWordGate.RightLine, dialogue.CurrentNode.DialogueText);
            Assert.IsTrue(StoryFlags.Has(MirrorTwinQuest.WordSpokenFlag));
            yield return WaitSeconds(2f);
            yield return Shot("tower_word_right.png", wallEye, wallLook);
            dialogue.SelectOption(dialogue.CurrentNode.Options[0]);
            yield return Frames(3);
            Assert.IsFalse(dialogue.IsInDialogue);
            Assert.IsTrue(opener.IsRevealed, "the room appears as the wall goes");
            yield return WaitSeconds(4.5f);
            Assert.IsFalse(opener.BlockingWall.gameObject.activeInHierarchy, "the wall has sunk away");
            Assert.IsTrue(TowerMirrorRoom.IsOpen);
            yield return Shot("tower_opened.png", wallEye, wallLook);

            // Back again: still open, the vial still gone, the wall asks nothing
            yield return Travel("Zone_6_Tower", "Spawn_From_Hall");
            opener = UnityEngine.Object.FindAnyObjectByType<TowerMirrorRoom>();
            Assert.IsTrue(opener.IsRevealed, "the room stays open");
            elixir = UnityEngine.Object.FindAnyObjectByType<GiantElixirInteraction>();
            Assert.IsTrue(elixir.IsConsumed);
            Assert.IsFalse(elixir.VisualBottle.activeInHierarchy, "the vial stays gone");
            yield return WaitSeconds(2f);
            Assert.IsFalse(DialogueController.Instance.IsInDialogue, "the wall asks nothing after it opened");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator WrongWord_KeepsTheWallShut()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return StartAdventure();
            StoryFlags.Set(TowerChallenge.RunesSolvedFlag);
            StoryFlags.Set(TowerChallenge.CompletedFlag);
            yield return Travel("Zone_6_Tower", "Spawn_From_Hall");

            TowerMirrorRoom opener = UnityEngine.Object.FindAnyObjectByType<TowerMirrorRoom>();
            MirrorWordGate gate = opener.BlockingWall.GetComponent<MirrorWordGate>();
            Assert.IsNotNull(gate);
            Assert.IsFalse(gate.IsInteractable, "silent before the elixir");

            GiantElixirInteraction elixir = UnityEngine.Object.FindAnyObjectByType<GiantElixirInteraction>();
            elixir.Interact(Hero());
            Assert.IsTrue(gate.IsInteractable, "the wall can be spoken to");
            DialogueController dialogue = DialogueController.Instance;
            float until = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < until && !dialogue.IsInDialogue)
            {
                CloseLevelUp();
                yield return null;
            }
            Assert.IsTrue(dialogue.IsInDialogue, "the wall asks");

            // Saying nothing keeps the try, and the wall asks again when spoken to
            DialogueOption quiet = dialogue.CurrentNode.Options[dialogue.CurrentNode.Options.Count - 1];
            dialogue.SelectOption(quiet);
            yield return Frames(3);
            Assert.IsFalse(dialogue.IsInDialogue);
            Assert.IsTrue(MirrorWordGate.IsReady);
            gate.Interact(Hero());
            yield return Frames(3);
            Assert.AreEqual(MirrorWordGate.AskLine, dialogue.CurrentNode.DialogueText, "asked again");

            DialogueOption wrong = null;
            foreach (DialogueOption o in dialogue.CurrentNode.Options)
            {
                if (gate.WordOf(o) != null && gate.WordOf(o) != MirrorTwinQuest.MagicWord) { wrong = o; break; }
            }
            dialogue.SelectOption(wrong);
            yield return Frames(3);
            Assert.AreEqual(MirrorWordGate.WrongLine, dialogue.CurrentNode.DialogueText);
            yield return WaitSeconds(5f);
            yield return Shot("tower_word_wrong.png", new Vector3(0f, 6.5f, -6f), opener.BlockingWall.position + Vector3.down * 1.5f);
            dialogue.SelectOption(dialogue.CurrentNode.Options[0]);
            yield return WaitSeconds(4f);
            Assert.IsFalse(opener.IsRevealed, "the mirror room stays hidden");
            Assert.IsTrue(opener.BlockingWall.gameObject.activeInHierarchy, "the wall stands");
            Assert.IsFalse(gate.IsInteractable, "no second try");

            yield return Travel("Zone_6_Tower", "Spawn_From_Hall");
            opener = UnityEngine.Object.FindAnyObjectByType<TowerMirrorRoom>();
            Assert.IsFalse(opener.IsRevealed, "still shut after coming back");
            Assert.IsFalse(MirrorWordGate.IsReady);
        }

        private IEnumerator StartAdventure()
        {
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            yield return Frames(10);
            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            Assert.IsNotNull(menu, "main menu");
#if UNITY_EDITOR
            CharacterClassSO cls = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>("Assets/Data/Character_Warrior_SirRoland.asset");
#else
            CharacterClassSO cls = null;
#endif
            menu.SelectCharacterClass(cls);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
        }

        private static IEnumerator Travel(string scene, string spawn)
        {
            SceneLoader.Instance.LoadScene(scene, spawn);
            yield return Frames(2);
            yield return WaitForLoad();
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
            StoryPanelUI.CloseIfOpen();
        }

        private static void CloseLevelUp()
        {
            LevelUpUIController levelUp = LevelUpUIController.Instance;
            for (int i = 0; i < 5 && levelUp != null && levelUp.IsModalOpen; i++) levelUp.CloseLevelUpModal();
        }

        private static PlayerUnit Hero() => UnityEngine.Object.FindAnyObjectByType<PlayerUnit>();

        private static void Teleport(Vector3 position, Quaternion rotation)
        {
            PlayerExplorationMovement move = Hero().GetComponent<PlayerExplorationMovement>();
            if (move != null) move.TeleportTo(position, rotation);
            else Hero().transform.position = position;
        }

        // Renders the main camera from the given eye with the overlay canvases moved onto it for one frame
        private IEnumerator Shot(string file, Vector3 eye, Vector3 target)
        {
            if (string.IsNullOrEmpty(shots)) yield break;
            yield return null;
            Camera cam = Camera.main;
            if (cam == null) yield break;
            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));

            var moved = new List<Canvas>();
            foreach (Canvas c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.1f;
                moved.Add(c);
            }
            Canvas.ForceUpdateCanvases();

            const int w = 1600, h = 900;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            RenderTexture previous = cam.targetTexture;
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(shots, file), tex.EncodeToPNG());
            cam.targetTexture = previous;
            RenderTexture.active = null;
            cam.transform.SetPositionAndRotation(oldPos, oldRot);
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);

            foreach (Canvas c in moved)
            {
                if (c != null) c.renderMode = RenderMode.ScreenSpaceOverlay;
            }
        }

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 30f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            yield return Frames(10);
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }
    }
}
