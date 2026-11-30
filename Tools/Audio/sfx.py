"""Sound effects: (name, seconds, takes, prompt). Ambience entries loop. File id = <name>[_<n>]."""

STYLE = " Clean, punchy game sound effect, no music, no voice."

SFX = [
    # --- the 13 SFXManager types (replace the synthesized beeps)
    ("LevelUp", 2.5, 1, "Triumphant fantasy RPG level-up flourish: bright harp glissando, warm brass swell and a magical shimmer."),
    ("DiceRoll", 1.3, 3, "A single heavy polyhedral d20 die thrown on a wooden tavern table, rolling, clattering and settling."),
    ("CriticalSuccess", 1.6, 1, "Bright magical success chime, sparkling bell hit with a rising shimmer, fantasy game."),
    ("CriticalFailure", 1.3, 1, "Dull low failure thud with a short descending sour pluck, fantasy game fail sound."),
    ("SwordHit", 0.8, 3, "Medieval sword slash hitting armor and flesh, sharp metallic impact."),
    ("SpellCast", 1.2, 2, "Arcane spell cast, magical whoosh with sparkling shimmer, fantasy."),
    ("DamageTaken", 0.6, 2, "Blunt body hit, heavy punch thud on leather armor."),
    ("PotionDrink", 1.4, 1, "Uncorking a small glass potion bottle with a pop, then two quick gulps."),
    ("ButtonClick", 0.5, 1, "Soft short wooden click, subtle fantasy game menu button tick."),
    ("QuestComplete", 2.5, 1, "Short warm medieval quest-complete jingle played on lute and small bells."),
    ("DoorOpen", 1.8, 2, "Heavy old wooden castle door creaking open on rusty iron hinges."),
    ("Victory", 3.5, 1, "Short victorious medieval fanfare with brass and a drum hit, battle won."),
    ("Defeat", 3.5, 1, "Somber defeat sting: low mournful strings and one tolling bell."),
    # --- combat
    ("Whoosh", 0.5, 2, "Fast sword swing whoosh cutting through air, a miss."),
    ("CombatStart", 1.6, 1, "A deep war drum hit followed by a sword being drawn from its scabbard."),
    ("TurnStart", 0.6, 1, "Single soft hand drum tap with a faint chime, your-turn notification."),
    ("Heal", 1.4, 1, "Gentle holy healing shimmer, warm rising chimes."),
    ("EnemyDeath", 1.0, 2, "A creature's short dying grunt followed by a body collapsing on stone floor."),
    ("Ability_warrior_sword_slash", 0.9, 2, "Heavy two-handed greatsword swing and brutal metal impact."),
    ("Ability_warrior_shield_block", 0.8, 1, "A steel shield raised and struck hard, ringing clang."),
    ("Ability_warrior_war_cry", 1.3, 1, "A booming shockwave blast that pushes air outward, deep impact boom."),
    ("Ability_warrior_iron_will", 1.5, 1, "Resolute warm power-up swell, low drum and bright metallic ring."),
    ("Ability_warrior_retaliation", 0.8, 1, "Quick sword parry clang followed by a fast counter slash."),
    ("Ability_mage_fireball", 1.2, 1, "A fireball launched, roaring flame whoosh flying away."),
    ("Explosion", 1.8, 2, "Fiery magical explosion blast with crackling embers."),
    ("Ability_mage_frostbite", 1.3, 1, "Ice spell: frost crackling and sharp ice shards freezing on impact."),
    ("Ability_mage_mana_shield", 1.3, 1, "A magical energy shield forming, glassy rising hum."),
    ("ManaShieldAbsorb", 0.8, 1, "An energy shield deflecting a blow, glassy resonant ping."),
    ("Ability_mage_blink", 0.9, 1, "Quick teleport: a short pop, sparkle and airy whoosh."),
    ("Ability_mage_arcane_chains", 1.4, 1, "Magical chains rattling out and snapping tight with an arcane hum."),
    ("Ability_rogue_poison_dagger", 0.7, 1, "Quick dagger stab followed by a short wet poison sizzle."),
    ("Ability_rogue_backstab", 0.7, 1, "Two very fast sharp dagger stabs."),
    ("Ability_rogue_smoke_bomb", 1.5, 1, "A smoke bomb popping and hissing out a thick cloud of smoke."),
    ("Ability_rogue_shadow_step", 0.9, 1, "Dark shadowy whoosh, a stealthy vanish and reappear."),
    ("Ability_rogue_poison_cloud", 1.8, 1, "A hissing toxic gas cloud spreading with soft bubbling."),
    ("ArrowShot", 0.8, 2, "A bowstring released and an arrow whizzing through the air."),
    ("ShadowBolt", 1.0, 1, "A dark magic bolt cast, ominous hissing whoosh."),
    ("Thunder", 1.8, 1, "A lightning strike: sharp electric crack followed by thunder."),
    ("Earthquake", 2.5, 1, "The ground rumbling in an earthquake with cracking stone and falling rubble."),
    ("StoneForm", 1.8, 1, "Stone grinding and hardening, rock armor forming over a body."),
    ("MirrorShatter", 1.5, 1, "A large mirror shattering into falling glass shards."),
    ("Punch", 0.5, 2, "A bare fist punch landing on a jaw, tavern brawl."),
    # --- creatures
    ("RatSqueak", 0.7, 2, "An angry giant rat squeaking and hissing."),
    ("WolfGrowl", 1.2, 2, "A wolf snarling and growling aggressively."),
    ("WolfHowl", 3.0, 1, "A lone wolf howling in a distant night forest."),
    ("ZombieGroan", 1.5, 2, "A rotting zombie groaning, wet and guttural."),
    ("SkeletonRattle", 0.9, 2, "Dry skeleton bones rattling and clacking as it moves."),
    ("BoneCollapse", 1.1, 1, "A skeleton collapsing into a pile of dry clattering bones."),
    ("PumpkinSquash", 0.8, 1, "A pumpkin smashed open, wet hollow splat."),
    ("GhostWail", 2.0, 1, "A soft sorrowful ghostly wail, airy and distant."),
    ("StoneGuard", 1.0, 1, "A stone statue creature moving, heavy rock scraping and a low growl."),
    ("MimicBite", 0.9, 1, "A wooden chest monster snapping its lid shut with a wet growl."),
    ("CatMeow", 0.8, 2, "A friendly village cat meowing once."),
    # --- world and UI
    ("ChestOpen", 1.5, 1, "A wooden treasure chest lid creaking open with a soft magical glitter."),
    ("CoinPickup", 0.6, 2, "A few gold coins clinking together as they are picked up."),
    ("CoinPurse", 1.0, 1, "A heavy purse of gold coins jingling as it is set on a counter."),
    ("ItemPickup", 0.6, 1, "A soft pickup pop with a leather pouch rustle."),
    ("LockpickClick", 0.5, 2, "A tiny metal lockpick click inside a lock."),
    ("LockOpen", 0.8, 1, "An old iron lock clicking open, satisfying clunk."),
    ("LockFail", 0.6, 1, "A thin metal lockpick snapping."),
    ("CrateBreak", 1.2, 1, "A wooden crate smashed apart, splintering planks."),
    ("SaveRune", 2.5, 1, "A mystical rune stone humming and chiming softly, a blessing."),
    ("Portal", 1.8, 1, "A magic portal whooshing open and swallowing a traveler."),
    ("BookPlace", 0.7, 1, "A heavy leather book sliding into place on a wooden shelf."),
    ("SecretDoor", 2.5, 1, "A hidden stone wall slowly grinding open, heavy rock on rock."),
    ("PageTurn", 0.5, 1, "A parchment page turning."),
    ("Anvil", 1.0, 1, "A blacksmith hammer striking hot steel on an anvil, bright ring."),
    ("PressurePlate", 0.8, 1, "A stone pressure plate sinking with a click and a dart trap firing."),
    ("RuneActivate", 1.2, 1, "A magic rune lighting up with a rising resonant tone."),
    ("QuestAccept", 1.4, 1, "A quill scratching a line on parchment followed by a soft bell."),
    ("Footstep", 0.5, 1, "A single boot footstep on stone floor."),
    # --- abilities of the heroes added on 2026-11-30 (Ability_<BaseAbilityID>; pirate ids are a proposal)
    ("Ability_cleric_mace_of_dawn", 0.9, 1, "A heavy flanged mace smashing into armor with a bright holy chime ringing on impact."),
    ("Ability_cleric_sacred_flame", 1.4, 1, "A pillar of holy fire falling from the sky with a whoosh, roaring flame and a bright choral shimmer."),
    ("Ability_cleric_healing_word", 1.2, 1, "A soft spoken-blessing healing shimmer: warm rising bell tones and a gentle glow hum."),
    ("Ability_cleric_shield_of_faith", 1.3, 1, "A shimmering holy ward forming around a person, glassy rising chime with a soft choir pad."),
    ("Ability_cleric_radiant_burst", 1.8, 1, "A burst of radiant dawnlight exploding outward, bright bell crash and a whoosh of light."),
    ("Ability_ranger_aimed_shot", 1.0, 1, "Loud longbow shot: sharp bowstring twang, arrow whooshing past and a hard thunk into a wooden target."),
    ("Ability_ranger_ensnaring_arrow", 1.2, 1, "An arrow hitting a target and vines quickly wrapping and creaking tight around it."),
    ("Ability_ranger_volley", 1.8, 1, "Many arrows released at once whistling through the air and raining down with rapid thuds."),
    ("Ability_ranger_camouflage", 1.0, 1, "Rustling leaves and grass as someone melts into the undergrowth, soft and stealthy."),
    ("Ability_ranger_piercing_shot", 1.1, 1, "A powerful full-draw bow shot, loud twang, arrow punching through a metal plate."),
    ("Ability_barbarian_cleaving_axe", 1.0, 1, "A huge two-handed axe swing with a heavy whoosh and a brutal chopping impact."),
    ("Ability_barbarian_rage", 1.5, 1, "A primal rage power-up: deep pounding heartbeat drum and a low roaring rumble."),
    ("Ability_barbarian_ground_slam", 1.6, 1, "A massive weapon slammed into the ground, heavy boom, cracking earth and scattering rubble."),
    ("Ability_barbarian_reckless_attack", 0.8, 1, "A wild fast axe swing whoosh with a grunt-free aggressive metal scrape."),
    ("Ability_barbarian_skull_splitter", 1.0, 1, "A heavy overhead axe chop slamming down onto a steel helmet, loud metallic clang."),
    ("Ability_bard_vicious_mockery", 1.0, 1, "A quick mocking lute twang followed by a sour detuned magical sting."),
    ("Ability_bard_song_of_healing", 1.8, 1, "A gentle lute arpeggio with a soft magical healing sparkle, short and warm."),
    ("Ability_bard_bardic_inspiration", 1.4, 1, "A bright rousing lute strum with a rising magical shimmer, heroic and short."),
    ("Ability_bard_thunderwave", 1.5, 1, "A booming thunderclap shockwave bursting outward, deep and percussive."),
    ("Ability_bard_hypnotic_lullaby", 2.0, 1, "A drowsy dreamy lute lullaby phrase with a soft magical swirl, slow and hypnotic."),
    ("Ability_druid_thorn_whip", 0.9, 1, "A thorny vine whip cracking through the air and lashing a target."),
    ("Ability_druid_entangle", 1.6, 1, "Roots bursting out of wet swamp mud and wrapping tight, creaking wood and squelching."),
    ("Ability_druid_swamp_mend", 1.4, 1, "Gentle nature healing: soft rustling leaves, water trickle and a warm green shimmer."),
    ("Ability_druid_barkskin", 1.2, 1, "Wood creaking and hardening as bark grows over skin, deep woody crackle."),
    ("Ability_druid_call_lightning", 1.8, 1, "A storm cloud gathering then a lightning bolt striking down with a sharp crack and thunder."),
    ("Ability_warlock_eldritch_blast", 1.0, 1, "A crackling beam of eldritch force energy firing, dark electric zap and whoosh."),
    ("Ability_warlock_hex", 1.2, 1, "A dark curse being cast: ominous whispering swirl and a low sinister sting."),
    ("Ability_warlock_armor_of_shadows", 1.4, 1, "Dark shadows swirling and wrapping around a body, deep whooshing hum."),
    ("Ability_warlock_misty_step", 1.0, 1, "A quick teleport in violet mist: airy hiss, soft pop and a magical whoosh."),
    ("Ability_warlock_hunger_of_hadar", 2.2, 1, "A rift of hungry darkness opening: deep void rumble, eerie whispers and a cold wind."),
    ("Ability_pirate_blunderbuss_blast", 1.3, 1, "A flintlock blunderbuss firing: flint click, loud booming gunshot and a scatter of shot."),
    ("Ability_pirate_grapeshot", 1.4, 1, "A wide blast of grapeshot from an old black powder gun, boom and metal pellets rattling everywhere."),
    ("Ability_pirate_dirty_trick", 0.8, 1, "A handful of sand thrown in the air with a quick whoosh and a playful scuffle."),
    ("Ability_pirate_rum_swig", 1.5, 1, "Uncorking a rum bottle with a pop, a long glugging swig and a satisfied glass clink."),
    ("Ability_pirate_powder_keg", 2.2, 1, "A fuse hissing and sparking, then a big black powder keg explosion with splintering wood."),
    ("GunShot", 1.2, 2, "A single antique flintlock pistol shot: flint click and a sharp booming report with smoke hiss."),
    ("LuteStrum", 1.2, 1, "A single cheerful strum on a medieval lute."),
]

AMBIENCE = [
    ("Amb_Village", "Peaceful medieval village daytime ambience: birdsong, gentle breeze, distant chatter and a far-off blacksmith hammer."),
    ("Amb_Cellar", "Damp wine cellar ambience: slow water drips, faint rat scurrying, low room tone."),
    ("Amb_Forest", "Whispering old forest ambience: wind in leaves, sparse birds, a distant crow, creaking branches."),
    ("Amb_Courtyard", "Abandoned castle courtyard ambience: cold wind, distant crows, faint creaking chains."),
    ("Amb_Library", "Vast silent old library ambience: candle flames crackling softly, faint paper rustle, distant eerie whisper."),
    ("Amb_CastleHall", "Great stone castle hall ambience: large reverberant room tone, torches burning, distant wind."),
    ("Amb_Tower", "High stone tower ambience: wind howling through narrow windows, faint magical hum."),
    ("Amb_Throne", "Dark throne room ambience: deep ominous rumbling drone, slow stone creaks."),
    ("Amb_Tavern", "Cozy fantasy tavern ambience: crackling fireplace, low crowd murmur, clinking mugs, no music."),
    ("Amb_Marsh", "Foggy swamp night ambience: frogs, insects, slow bubbling water."),
    ("Amb_Crypt", "Underground crypt ambience: echoing drips, low eerie wind, faint flickering candles."),
]


def sfx_jobs():
    jobs = []
    for name, sec, takes, prompt in SFX:
        for n in range(1, takes + 1):
            jid = name if takes == 1 else "%s_%d" % (name, n)
            jobs.append({"id": jid, "seconds": sec, "prompt": prompt + STYLE, "loop": False})
    for name, prompt in AMBIENCE:
        jobs.append({"id": name, "seconds": 20.0, "prompt": prompt + " Seamless loop, no music, no voice.", "loop": True})
    return jobs


if __name__ == "__main__":
    j = sfx_jobs()
    s = sum(x["seconds"] for x in j)
    print(len(j), "clips,", s, "s, $%.2f" % (s * 0.002))
