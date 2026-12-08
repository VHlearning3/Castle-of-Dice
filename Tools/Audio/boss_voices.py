"""Boss voices (2026-12-08): the missing boss lines, a seductive Shadow Witch, and a sound of its own for every boss.

What it does
  gen   : generates through fal (ElevenLabs eleven-v3, key in FAL_KEY) only the lines listed below that have no raw mp3
          yet, into ..\\raw\\bosses\\<slug>\\<event>_<n>.mp3 and ..\\raw\\bosses\\dialogue\\<key>.mp3
  post  : runs every boss clip (the old raw barks/dialogue and the new ones) through the boss's effect chain into
          ..\\Voice_Bosses\\Barks\\<slug>\\*.ogg and ..\\Voice_Bosses\\Dialogue\\<key>.ogg, for copying into
          Assets/Resources/Audio/Voice
Voices (same speakers as before, so old and new lines match)
  commander  Callum  dry and rattling: a semitone down, thin band, fast tremolo + a little bit-crush (old bones), no room
  witch      Rachel  every line re-spoken with seductive delivery tags, a soft close room
  king       Brian   four semitones down, bass boost and a stone-hall echo
  twin       Aria    (the Blonde Elf's voice: they are sisters) chorus doubling + a long mirror echo
usage: copy next to gen.py (D:\\Unity\\Audio_Inbox\\_tools) and run   python boss_voices.py gen|post [--force]
"""
import os, re, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
RAW = os.path.join(ROOT, "raw")
OUT = os.path.join(ROOT, "Voice_Bosses")
sys.path.insert(0, HERE)

VOICE = {"commander": "Callum", "witch": "Rachel", "king": "Brian", "twin": "Aria"}

# ---- new barks (event ids GameAudioHooks fires; gaze / ring / lightning are wired on this branch)
NEW_BARKS = {
    "commander": {
        "combat_start_2": "[rasping] Another one at my gate. These old bones remember how to fight.",
        "attack_3": "[rasping] Steel and bone!",
        "hurt_3": "[dry laugh] Hah. There is nothing left in me to bleed.",
    },
    "king": {
        "combat_start_2": "[rumbling] You climb my mountain, and think it will not notice you?",
        "attack_3": "[roaring] Under the stone you go!",
        "hurt_3": "[growls] Pebbles. You throw pebbles at a mountain.",
        "gaze_2": "[low, slow] Stone in your veins. Stillness in your heart.",
    },
    "twin": {
        "combat_start_2": "[mocking] Look closer, traveler. Your reflection never liked you.",
        "attack_3": "[laughs] Too slow, little echo!",
        "hurt_3": "[hisses] Glass mends. You won't.",
        "lightning_2": "[shouting] Storm, answer me!",
    },
    # the Witch is re-spoken whole, so her old events are listed here as well
    "witch": {
        "combat_start_1": "[seductively] Which of me will you strike, little hero?",
        "combat_start_2": "[softly] Come closer, darling. My mirrors want a better look at you.",
        "attack_1": "[whispers] Shadows... bite.",
        "attack_2": "[laughs softly] Hold still, sweet thing.",
        "attack_3": "[teasing] Did that sting? Good.",
        "teleport_1": "[laughs softly] Too slow, darling.",
        "teleport_2": "[whispers] Over here.",
        "illusion_1": "[seductively] Mirrors, wake. Show them what they want to see.",
        "hurt_1": "[hisses] You will pay for that.",
        "hurt_2": "[gasps] Ah! How rude.",
        "hurt_3": "[softly] Mm. So you do bite back.",
        "yield_1": "[breathless] Enough... I yield.",
        "death_1": "[weak, fading] The binding... breaks... with me.",
    },
}

# ---- dialogue: (slug, the node text exactly as the game shows it, spoken text with delivery tags)
# fal's content checker refuses some of the on-screen wording ("worm", "kill me", "taste your blood"): those five
# lines are spoken a little softer than the subtitle says, which is why they never had a voice before
NEW_DIALOGUE = [
    ("commander", "Honor is dead, as am I! My blade shall taste your blood!",
     "[rasping] Honor is dead, as am I! My blade is waiting for you!"),
    ("king", "Insolent worm! The mountain stone and rockslides will crush you to dust!",
     "[roaring] Insolent! The mountain stone and its rockslides will bury you in dust!"),
    ("king", "My CROWN! Thief! Without it the stone listens to me less... no matter, you will die all the same!",
     "[roaring] My CROWN! Thief! Without it the stone listens to me less... [growls] no matter. You will die all the same!"),
    ("king", "Your fingers are clumsy, little thief. Kneel!",
     "[rumbling] Clumsy fingers. Bow before the Lord of Stone!"),
    ("king", "\"My crown... is in your pack, thief. Put it on. The stone will answer to you as it answered to me. "
             "You will never grow old. You will never die. Isn't that what every hero wants?\"",
     "[weak, rumbling] My crown... is in your pack, thief. Put it on. The stone will answer to you as it answered to me. "
     "You will never grow old. You will never die. Isn't that what every hero wants?"),
    ("king", "His crown rolls to your feet. \"Take it. The stone will answer to you as it answered to me. "
             "You will never grow old. You will never die. Isn't that what every hero wants?\"",
     "[weak, rumbling] Take it. The stone will answer to you as it answered to me. "
     "You will never grow old. You will never die. Isn't that what every hero wants?"),
    # the Witch, every node (old ones re-spoken with the new delivery)
    ("witch", "Blind fool! You shall never discern shadow from truth in my hall of mirrors!",
     "[laughs softly] Poor blind thing. You shall never tell shadow from truth in my hall of mirrors."),
    ("witch", "What?! How do you know the dispel formula for that incantation?! The phantom reflection shatters!",
     "[gasps] What?! How do you know the dispel formula for that incantation? The phantom reflection shatters!"),
    ("witch", "Welcome to my arcane sanctum, mortal. Do you seek ancient secrets? Or merely your doom within my labyrinth of mirrors?",
     "[seductively] Welcome to my arcane sanctum, mortal. Do you seek ancient secrets? [whispers] Or merely your doom within my labyrinth of mirrors?"),
    ("witch", "You... see the flaw? Then my mirrors are useless against you. Fight me as I am!",
     "[surprised] You... see the flaw? [softly] Then my mirrors are useless against you. Fight me as I am."),
    ("witch", "Mercy... from you? Very well. I will be there when you face him. Whether I help you... we shall both find out.",
     "[softly] Mercy... from you? Very well. I will be there when you face him. [teasing] Whether I help you... we shall both find out."),
    ("witch", "Mercy is a word for the weak. Burn!",
     "[laughs softly] Mercy is a word for the weak. Burn!"),
    ("witch", "\"I swear it on her ring: when you face him, I will be there, and I will finish what I should have finished long ago.\" She folds into the shadows.",
     "[softly] I swear it on her ring: when you face him, I will be there, and I will finish what I should have finished long ago."),
    ("witch", "\"Then I will be there when you face him. Whether I help you... we shall both find out.\" She folds into the shadows.",
     "[seductively] Then I will be there when you face him. Whether I help you... we shall both find out."),
    ("witch", "\"That ring... Isolde's ring. Put it away. I yield. She trusted me once, and I wrote the curse that took her king. Do what you came to do, or let me help undo it.\"",
     "[shaken, quiet] That ring... Isolde's ring. Put it away. I yield. She trusted me once, and I wrote the curse that took her king. Do what you came to do... or let me help undo it."),
    ("witch", "\"Enough... I yield. Kill me if you must, but I wrote the binding, and I am the only one who can loosen it.\"",
     "[breathless] Enough... I yield. Do with me what you will, but I wrote the binding... [softly] and I am the only one who can loosen it."),
]

# boss dialogue that keeps its old recording and only gets the boss's effect chain
OLD_DIALOGUE = {
    "commander": ["33fae0f2", "c3556f42", "771b4f4d", "0f2496a5", "485bd3fd"],
    "king": ["b415747d", "f1a2e2bf"],
    "twin": ["5330233c", "1fc73d52"],
}

SEMITONE = 2 ** (1 / 12.0)
FX = {
    "commander": "rubberband=pitch=%.4f,highpass=f=220,lowpass=f=5200,tremolo=f=24:d=0.25,acrusher=bits=11:mix=0.3:mode=log"
                 % (SEMITONE ** -1),
    "witch": "aecho=0.8:0.45:35|70:0.14|0.07",
    "king": "rubberband=pitch=%.4f,bass=g=5:f=120,aecho=0.85:0.5:45|90:0.3|0.18" % (SEMITONE ** -4),
    "twin": "chorus=0.6:0.9:45|70:0.35|0.3:0.25|0.35:2|1.5,aecho=0.8:0.7:220|440:0.35|0.2",
}
TRIM_HEAD = ("silenceremove=start_periods=1:start_threshold=-45dB:start_silence=0.03,areverse,"
             "silenceremove=start_periods=1:start_threshold=-45dB:start_silence=0.08,areverse")
TRIM_TAIL = "areverse,silenceremove=start_periods=1:start_threshold=-50dB:start_silence=0.05,afade=t=in:d=0.05,areverse,afade=t=in:d=0.01"


def norm(text):
    return re.sub(r"\s+", " ", re.sub(r"<[^>]+>", "", text)).strip()


def key(text):
    """VoiceLines.Key: 32-bit FNV-1a over the normalized text's UTF-16 code units."""
    h = 0x811C9DC5
    for b in norm(text).encode("utf-16-le"):
        h = ((h ^ b) * 0x01000193) & 0xFFFFFFFF
    return "%08x" % h


def jobs():
    out = []
    for slug, events in NEW_BARKS.items():
        for event, spoken in events.items():
            out.append({"id": "%s/%s" % (slug, event), "voice": VOICE[slug], "spoken": spoken})
    for slug, text, spoken in NEW_DIALOGUE:
        out.append({"id": "dialogue/%s" % key(text), "voice": VOICE[slug], "spoken": spoken})
    return out


def ff(args):
    return subprocess.run(["ffmpeg", "-hide_banner", "-nostats"] + args, capture_output=True, text=True,
                          encoding="utf-8", errors="replace")


def convert(src, dst, slug):
    if os.path.exists(dst) and "--force" not in sys.argv:
        return "exists"
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    chain = "%s,apad=pad_dur=0.8,%s,%s" % (TRIM_HEAD, FX[slug], TRIM_TAIL)
    p = ff(["-i", src, "-af", chain + ",volumedetect", "-f", "null", "-"])
    mean = float(re.search(r"mean_volume:\s*(-?[\d.]+) dB", p.stderr).group(1))
    peak = float(re.search(r"max_volume:\s*(-?[\d.]+) dB", p.stderr).group(1))
    gain = max(-20.0, min(20.0, min(-20.0 - mean, -1.0 - peak)))
    p = ff(["-y", "-i", src, "-af", "%s,volume=%.2fdB" % (chain, gain), "-ac", "1", "-ar", "44100",
            "-c:a", "libvorbis", "-q:a", "5", dst])
    if p.returncode != 0 or not os.path.exists(dst) or os.path.getsize(dst) < 500:
        return "FAILED " + p.stderr[-300:]
    return "ok %+.1fdB" % gain


def post():
    todo = []
    for slug in VOICE:
        # barks: the new take wins over the old one of the same name
        found = {}
        for folder in (os.path.join(RAW, "barks", slug), os.path.join(RAW, "bosses", slug)):
            if os.path.isdir(folder):
                for f in os.listdir(folder):
                    if f.endswith(".mp3"):
                        found[f[:-4]] = os.path.join(folder, f)
        for name, src in sorted(found.items()):
            todo.append((src, os.path.join(OUT, "Barks", slug, name + ".ogg"), slug))
        keys = list(OLD_DIALOGUE.get(slug, [])) + [key(t) for s, t, _ in NEW_DIALOGUE if s == slug]
        for k in keys:
            src = os.path.join(RAW, "bosses", "dialogue", k + ".mp3")
            if not os.path.exists(src):
                src = os.path.join(RAW, "dialogue", k + ".mp3")
            if not os.path.exists(src):
                print("MISSING raw", slug, k)
                continue
            todo.append((src, os.path.join(OUT, "Dialogue", k + ".ogg"), slug))
    bad = 0
    for src, dst, slug in todo:
        msg = convert(src, dst, slug)
        bad += msg.startswith("FAILED")
        print("%-9s %-40s %s" % (slug, os.path.relpath(dst, OUT), msg))
    print(len(todo), "clips,", bad, "failed")


if __name__ == "__main__":
    what = sys.argv[1] if len(sys.argv) > 1 else ""
    if what == "gen":
        from gen import KEY, run, tts_worker
        if not KEY:
            sys.exit("FAL_KEY missing")
        j = [x for x in jobs() if not os.path.exists(os.path.join(RAW, "bosses", x["id"].replace("/", os.sep) + ".mp3"))]
        print(len(j), "lines to generate,", sum(len(x["spoken"]) for x in j), "characters")
        if "--dry" not in sys.argv:
            run(j, tts_worker("bosses"), threads=4)
    elif what == "post":
        post()
    elif what == "keys":
        for s, t, _ in NEW_DIALOGUE:
            print(s, key(t), t[:70])
    else:
        sys.exit(__doc__)
