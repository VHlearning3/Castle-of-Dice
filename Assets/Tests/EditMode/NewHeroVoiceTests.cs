using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Audio;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Barks and ability sounds of the heroes added on 2026-11-30 (Bram, Maren, Kestrel, Grisa, Fennick, Wren, Vesper):
    /// each class name maps to a bark folder, and every hero has the common events plus one bark and one sound per ability.
    /// </summary>
    public class NewHeroVoiceTests
    {
        private static readonly string[] CommonEvents =
            { "combat_start", "hurt", "crit", "miss", "deaths_door", "kill", "victory", "levelup", "potion", "chest", "defeat" };

        private static readonly (string cls, string slug, string[] abilities)[] Heroes =
        {
            ("Pirate", "bram", new[] { "pirate_blunderbuss_blast", "pirate_grapeshot", "pirate_dirty_trick", "pirate_rum_swig", "pirate_powder_keg" }),
            ("Cleric", "maren", new[] { "cleric_mace_of_dawn", "cleric_sacred_flame", "cleric_healing_word", "cleric_shield_of_faith", "cleric_radiant_burst" }),
            ("Ranger", "kestrel", new[] { "ranger_aimed_shot", "ranger_ensnaring_arrow", "ranger_volley", "ranger_camouflage", "ranger_piercing_shot" }),
            ("Barbarian", "grisa", new[] { "barbarian_cleaving_axe", "barbarian_rage", "barbarian_ground_slam", "barbarian_reckless_attack", "barbarian_skull_splitter" }),
            ("Bard", "fennick", new[] { "bard_vicious_mockery", "bard_song_of_healing", "bard_bardic_inspiration", "bard_thunderwave", "bard_hypnotic_lullaby" }),
            ("Druid", "wren", new[] { "druid_thorn_whip", "druid_entangle", "druid_swamp_mend", "druid_barkskin", "druid_call_lightning" }),
            ("Warlock", "vesper", new[] { "warlock_eldritch_blast", "warlock_hex", "warlock_armor_of_shadows", "warlock_misty_step", "warlock_hunger_of_hadar" }),
        };

        [Test]
        public void ClassNames_MapToBarkFolders()
        {
            foreach (var h in Heroes) Assert.AreEqual(h.slug, VoiceLines.SlugForClassName(h.cls), h.cls);
            Assert.IsNull(VoiceLines.SlugForClassName("Warrior"));
        }

        [Test]
        public void EveryNewHero_HasBarksAndAbilitySounds()
        {
            foreach (var h in Heroes)
            {
                foreach (string ev in CommonEvents)
                    Assert.IsNotNull(Resources.Load<AudioClip>(AudioLibrary.BarkRoot + h.slug + "/" + ev + "_1"), h.slug + "/" + ev);
                foreach (string id in h.abilities)
                {
                    Assert.IsNotNull(Resources.Load<AudioClip>(AudioLibrary.BarkRoot + h.slug + "/" + id + "_1"), h.slug + "/" + id);
                    Assert.IsNotNull(Resources.Load<AudioClip>(AudioLibrary.SfxRoot + "Ability_" + id), "SFX Ability_" + id);
                }
            }
        }
    }
}
