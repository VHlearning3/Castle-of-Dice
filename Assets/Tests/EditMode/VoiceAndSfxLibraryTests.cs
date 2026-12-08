using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Core;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// The recorded audio under Resources/Audio: dialogue clips are found by a hash of the line's text, so these
    /// tests catch a line whose text changed without a new clip, and a sound type that lost its recording.
    /// </summary>
    public class VoiceAndSfxLibraryTests
    {
        [Test]
        public void Key_MatchesTheGeneratorsHash()
        {
            // Same values as Tools/Audio/build_lines.py (FNV-1a over the normalized UTF-16 text)
            Assert.AreEqual("0d294f60", VoiceLines.Key(MirrorTwinQuest.WarningLine));
            Assert.AreEqual("67a8c345", VoiceLines.Key(MirrorTwinQuest.WordLine));
            Assert.AreEqual("5efbde98", VoiceLines.Key(ForestHermit.Line));
        }

        [Test]
        public void Key_IgnoresRichTextAndWhitespaceRuns()
        {
            Assert.AreEqual(VoiceLines.Key("Stay a while."), VoiceLines.Key("  Stay   a\n<color=#fff>while.</color> "));
            Assert.AreNotEqual(VoiceLines.Key("Stay a while."), VoiceLines.Key("Stay a while!"));
        }

        [Test]
        public void EveryDialogueAsset_HasAVoiceClip()
        {
            string[] guids = AssetDatabase.FindAssets("t:DialogueNodeSO", new[] { "Assets/Data/Dialogues" });
            Assert.Greater(guids.Length, 0);
            var missing = new List<string>();
            foreach (string guid in guids)
            {
                DialogueNodeSO node = AssetDatabase.LoadAssetAtPath<DialogueNodeSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (node == null || string.IsNullOrWhiteSpace(node.DialogueText)) continue;
                if (VoiceLines.FindDialogueClip(node.DialogueText) == null) missing.Add(node.name);
            }
            Assert.IsEmpty(missing, "Dialogue nodes without a clip: " + string.Join(", ", missing));
        }

        [Test]
        public void CodeBuiltLines_HaveVoiceClips()
        {
            Assert.IsNotNull(VoiceLines.FindDialogueClip(MirrorTwinQuest.WarningLine), "the elf's warning");
            Assert.IsNotNull(VoiceLines.FindDialogueClip(MirrorTwinQuest.WordLine), "Silvar Nethune");
            Assert.IsNotNull(VoiceLines.FindDialogueClip(TavernElfWarning.TridentGreeting), "the trident hand-in");
            Assert.IsNotNull(VoiceLines.FindDialogueClip(ForestHermit.Line), "the hermit");

            DialogueNodeSO cultist = SurrenderDialogues.BuildCultistTalk(SurrenderDialogues.CultistSpeaker);
            Assert.IsNotNull(VoiceLines.FindDialogueClip(cultist.DialogueText), "the cultist's surrender");
        }

        [Test]
        public void BossLines_AreAllVoiced()
        {
            // 2026-12-08: the boss lines fal's content checker once refused are spoken in a softer wording now
            foreach (string text in new[]
            {
                "Honor is dead, as am I! My blade shall taste your blood!",
                "Insolent worm! The mountain stone and rockslides will crush you to dust!",
                "Blind fool! You shall never discern shadow from truth in my hall of mirrors!",
                "My CROWN! Thief! Without it the stone listens to me less... no matter, you will die all the same!",
                "Your fingers are clumsy, little thief. Kneel!",
                "\"Enough... I yield. Kill me if you must, but I wrote the binding, and I am the only one who can loosen it.\""
            })
            {
                Assert.IsNotNull(VoiceLines.FindDialogueClip(text), text);
            }

            DialogueNodeSO offer = ThroneRoomEnding.BuildCrownChoice(null, out DialogueNodeSO take);
            Assert.IsNotNull(VoiceLines.FindDialogueClip(offer.DialogueText), "the King's crown offer");
            UnityEngine.Object.DestroyImmediate(take);
            UnityEngine.Object.DestroyImmediate(offer);
        }

        [Test]
        public void Bosses_HaveEveryBarkTheirFightPlays()
        {
            foreach (string boss in new[] { "commander", "witch", "king", "twin" })
            {
                foreach (string what in new[] { "combat_start", "attack", "hurt", "death" })
                {
                    Assert.IsTrue(VoiceLines.HasBark(boss, what), boss + "/" + what);
                }
            }
            Assert.IsTrue(VoiceLines.HasBark("commander", "summon"));
            Assert.IsTrue(VoiceLines.HasBark("witch", "teleport"));
            Assert.IsTrue(VoiceLines.HasBark("witch", "illusion"));
            Assert.IsTrue(VoiceLines.HasBark("witch", "yield"));
            Assert.IsTrue(VoiceLines.HasBark("king", "stone_form"));
            Assert.IsTrue(VoiceLines.HasBark("king", "quake"));
            Assert.IsTrue(VoiceLines.HasBark("king", "gaze"));
            Assert.IsTrue(VoiceLines.HasBark("king", "ring"));
            Assert.IsTrue(VoiceLines.HasBark("twin", "lightning"));
        }

        [Test]
        public void FindDialogueClip_FallsBackToTheFirstParagraph()
        {
            // Quest reminders and reward lines get a second paragraph added at runtime
            string line = MirrorTwinQuest.WarningLine + "\n\n(She presses a purse of 100 gold into your hands.)";
            Assert.IsNotNull(VoiceLines.FindDialogueClip(line));
            Assert.IsNull(VoiceLines.FindDialogueClip("A line nobody recorded."));
        }

        [Test]
        public void EverySfxType_HasARecording()
        {
            foreach (SFXClipType type in (SFXClipType[])Enum.GetValues(typeof(SFXClipType)))
            {
                Assert.IsTrue(AudioLibrary.HasSfx(type.ToString()), "No recording for " + type);
            }
        }

        [Test]
        public void Takes_AreFoundAndRotated()
        {
            AudioClip[] takes = AudioLibrary.Takes(AudioLibrary.SfxRoot + "SwordHit");
            Assert.GreaterOrEqual(takes.Length, 2, "SwordHit should have several takes");
            AudioClip first = AudioLibrary.Sfx("SwordHit");
            AudioClip second = AudioLibrary.Sfx("SwordHit");
            Assert.AreNotSame(first, second, "The same take is not played twice in a row");
            Assert.IsNull(AudioLibrary.Sfx("NoSuchSound"));
        }

        [Test]
        public void EveryZone_HasItsAmbienceLoop()
        {
            foreach (GameLocation location in (GameLocation[])Enum.GetValues(typeof(GameLocation)))
            {
                string loop = AmbiencePlayer.LoopFor(location);
                Assert.IsNotNull(loop, "No ambience for " + location);
                Assert.IsNotNull(Resources.Load<AudioClip>(AudioLibrary.AmbienceRoot + loop), "Missing loop " + loop);
            }
        }

        [Test]
        public void Heroes_HaveTheirBarks()
        {
            string[] heroes = { VoiceLines.Roland, VoiceLines.Elisa, VoiceLines.Sylvaine };
            string[] events = { "combat_start", "hurt", "crit", "miss", "kill", "victory", "levelup", "deaths_door", "defeat", "chest" };
            foreach (string hero in heroes)
                foreach (string what in events)
                    Assert.IsTrue(VoiceLines.HasBark(hero, what), hero + " has no '" + what + "' bark");

            Assert.IsTrue(VoiceLines.HasBark(VoiceLines.Roland, "warrior_sword_slash"));
            Assert.IsTrue(VoiceLines.HasBark(VoiceLines.Elisa, "mage_fireball"));
            Assert.IsTrue(VoiceLines.HasBark(VoiceLines.Sylvaine, "rogue_backstab"));
            Assert.IsTrue(VoiceLines.HasBark("king", "stone_form"));
        }
    }
}
