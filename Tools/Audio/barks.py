"""Combat and exploration barks: BARKS[slug] = (voice, {event: [lines]}). File id = <slug>/<event>_<n>."""

BARKS = {
    "roland": ("George", {
        "combat_start": ["For Oakhaven! Steel yourselves!", "Stand and face me!"],
        "warrior_sword_slash": ["[shouting] Taste steel!", "[shouting] Hyaah!", "[shouting] For the order!"],
        "warrior_shield_block": ["Shield up. Come on, then!", "Break yourselves on this!"],
        "warrior_war_cry": ["[shouting] BACK, you wretches! RAAAH!"],
        "warrior_iron_will": ["I do not yield. Not today."],
        "warrior_retaliation": ["You strike me, I strike back!"],
        "hurt": ["[grunts in pain] Argh!", "[grunts] Hngh! Is that all?", "[pained] Gah!"],
        "crit": ["A knight's blow! Ha!", "That one was for the fallen!"],
        "miss": ["Blast! Hold still!", "Curse this rust..."],
        "deaths_door": ["[strained] Not... yet. I still stand."],
        "kill": ["Rest now.", "One less shadow on the road."],
        "victory": ["The field is ours.", "Oakhaven is safer tonight."],
        "levelup": ["I feel stronger. The old oath burns brighter."],
        "potion": ["Ahh. Bitter, but it works."],
        "chest": ["Well now. What have we here?"],
        "defeat": ["[weak, fading] Forgive me... I have failed."],
    }),
    "elisa": ("Lily", {
        "combat_start": ["Fascinating. And hostile. Very well.", "By star and ink, stand back!"],
        "mage_frostbite": ["Frostbite!", "Feel winter's teeth!"],
        "mage_fireball": ["[shouting] Fireball!", "[shouting] Burn, all of you!"],
        "mage_mana_shield": ["Mana, shield me."],
        "mage_blink": ["Blink!", "Now you see me..."],
        "mage_arcane_chains": ["Chains of the arcane, bind!"],
        "hurt": ["[gasps in pain] Ah!", "[pained] Ow! That robe was new!", "[grunts] Nngh!"],
        "crit": ["Precisely as calculated.", "Ha! A perfect cast!"],
        "miss": ["Drat. I misjudged the angle.", "The theory was sound!"],
        "deaths_door": ["[strained] No... my work isn't finished."],
        "kill": ["Lesson concluded.", "Noted, and filed."],
        "victory": ["A most educational encounter.", "I should write this down."],
        "levelup": ["Oh! I understand it now. The pattern is so clear!"],
        "potion": ["Ugh. Needs honey."],
        "chest": ["Ooh. Let's see what the centuries left us."],
        "defeat": ["[weak, fading] The stars... are going dark..."],
    }),
    "sylvaine": ("Charlotte", {
        "combat_start": ["Quietly, then. Or not.", "You didn't see me coming. Pity for you."],
        "rogue_poison_dagger": ["A little sting.", "Sweet dreams."],
        "rogue_backstab": ["Behind you.", "[whispers] Surprise."],
        "rogue_smoke_bomb": ["Mind your eyes!"],
        "rogue_shadow_step": ["[whispers] Into the dark.", "Catch me."],
        "rogue_poison_cloud": ["Breathe deep."],
        "hurt": ["[hisses in pain] Tch!", "[pained] Ah! Lucky hit.", "[grunts] Ngh!"],
        "crit": ["Right between the ribs.", "Did that hurt? Good."],
        "miss": ["Slippery one.", "Hm. Sloppy of me."],
        "deaths_door": ["[strained] Not like this. Not in the mud."],
        "kill": ["Nothing personal.", "Shh. It's over."],
        "victory": ["And nobody heard a thing.", "Check their pockets."],
        "levelup": ["Sharper. Quicker. I like it."],
        "potion": ["I've stolen better."],
        "chest": ["Hello, beautiful."],
        "lockpick_ok": ["[soft laugh] Too easy."],
        "lockpick_fail": ["Stubborn little lock."],
        "defeat": ["[weak, fading] So this... is how the veil falls."],
    }),
    "commander": ("Callum", {
        "combat_start": ["[shouting] Guard the gate! None shall pass!"],
        "attack": ["For the gate!", "[growls] Fall, intruder!"],
        "summon": ["Rise, soldier! To your commander!"],
        "hurt": ["[growls] You scratch old iron.", "[grunts] Hrrgh!"],
        "death": ["[weak, fading] The gate... is yours. At last... I rest."],
    }),
    "witch": ("Rachel", {
        "combat_start": ["Which of me will you strike, little hero?"],
        "attack": ["Shadows, bite!", "[laughs softly] Hold still."],
        "teleport": ["[laughs softly] Too slow.", "Over here."],
        "illusion": ["Mirrors, wake!"],
        "hurt": ["[hisses] You will pay for that.", "[gasps] Ah!"],
        "yield": ["[breathless] Enough! I yield!"],
        "death": ["[weak, fading] The binding... breaks... with me."],
    }),
    "king": ("Brian", {
        "combat_start": ["[shouting] KNEEL before the Lord of Stone!"],
        "attack": ["[growls] Crumble!", "Be dust!"],
        "stone_form": ["[roaring] Stone, cover me! I will not fall!"],
        "quake": ["The mountain answers its king!"],
        "gaze": ["Look at me... and be still."],
        "ring": ["[shaken, quiet] Isolde... my queen?"],
        "hurt": ["[growls] You chip at a mountain.", "[grunts] Rrrgh!"],
        "death": ["[weak, fading] The stone... lets go... Isolde..."],
    }),
    "twin": ("Aria", {
        "combat_start": ["[mocking] Come, traveler. Let's see your reflection bleed."],
        "attack": ["[laughs] Dance for me!", "Stay still, little echo."],
        "lightning": ["Storm, to my trident!"],
        "hurt": ["[hisses] You'll crack before I do.", "[gasps] Ah!"],
        "death": ["[screaming] No! The mirror... the mirror!"],
    }),
    "hollow": ("River", {
        "combat_start": ["Light the lanterns. This one burns bright."],
        "attack": ["Give me your light!"],
        "hurt": ["[hisses] Careful. I bruise for decades."],
        "death": ["[weak, fading] My lanterns... all my lovely years..."],
    }),
    "aldous": ("Eric", {
        "combat_start": ["[shouting] House Vargrave does not receive visitors!"],
        "attack": ["[shouting] Back in my day, we knocked!"],
        "hurt": ["[grunts] Mind the wrappings!"],
        "death": ["[weak, fading] Finally... a proper nap."],
    }),
    "cultist": ("Liam", {
        "combat_start": ["For the curse! Stop the trespasser!"],
        "attack": ["The stone hungers!", "[shouting] For the curse!"],
        "hurt": ["[pained] Agh!", "[gasps] Ow!"],
        "death": ["[weak, fading] The stone... take me..."],
    }),
    "narrator": ("Roger", {
        "new_adventure": ["Oakhaven lies in the shadow of a castle of living stone. Tonight, a stranger walks in from the road, and the dice begin to roll."],
        "victory_ending": ["The stone lets go. Dawn finds the castle quiet, and Oakhaven wakes without fear."],
        "defeat": ["The dice fall silent. But every tale may be told again."],
        "nat20": ["[excited] Natural twenty!", "A critical success!"],
        "nat1": ["[flat] A natural one.", "Critical failure."],
    }),
}

from barks_heroes import HERO_BARKS  # the heroes added on 2026-11-30
BARKS.update(HERO_BARKS)


def bark_jobs():
    jobs = []
    for slug, (voice, events) in BARKS.items():
        for event, lines in events.items():
            for n, text in enumerate(lines, 1):
                jobs.append({"id": "%s/%s_%d" % (slug, event, n), "voice": voice, "spoken": text})
    return jobs


if __name__ == "__main__":
    j = bark_jobs()
    print(len(j), "barks,", sum(len(x["spoken"]) for x in j), "chars")
