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
