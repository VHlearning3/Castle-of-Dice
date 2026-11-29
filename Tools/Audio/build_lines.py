"""Turns candidates.json into dialogue_lines.json: one entry per spoken dialogue node (key hash, voice, spoken text)."""
import json, os, re, sys

HERE = os.path.dirname(__file__)
cand = json.load(open(os.path.join(HERE, "candidates.json"), encoding="utf-8"))

# speaker display name -> (slug, ElevenLabs voice)
CAST = {
    "Baldur the Smith": ("baldur", "Bill"),
    "Innkeeper Barnaby": ("barnaby", "Charlie"),
    "Elder Othelia": ("othelia", "Matilda"),
    "Mirabel the Herbalist": ("mirabel", "Sarah"),
    "Pip the Peddler": ("pip", "Will"),
    "Ghost of Sir Aldric": ("aldric", "Chris"),
    "Blonde Elf": ("elf", "Aria"),
    "Mirror Twin": ("twin", "Aria"),
    "Lord Casimir Vargrave": ("casimir", "Daniel"),
    "Elowen": ("elowen", "Alice"),
    "Granny Bramble": ("granny", "Laura"),
    "Lord Aldous Vargrave": ("aldous", "Eric"),
    "Mother Hollow": ("hollow", "River"),
    "Tilda": ("tilda", "Jessica"),
    "Prisoner": ("prisoner", "Liam"),
    "Cursed Commander": ("commander", "Callum"),
    "Shadow Witch": ("witch", "Rachel"),
    "The Gargoyle King": ("king", "Brian"),
    "Curse Cultist": ("cultist", "Liam"),
    "Villager": ("villager", "Roger"),
    "Old Hermit": ("hermit", "Bill"),
    "Narrator": ("narrator", "Roger"),
}

IDENT = {
    "CasimirName": "Lord Casimir Vargrave", "GrannyName": "Granny Bramble", "ElowenName": "Elowen",
    "AldousName": "Lord Aldous Vargrave", "HollowName": "Mother Hollow", "MirabelName": "Mirabel the Herbalist",
    "TildaName": "Tilda", "MerchantName": "Pip the Peddler", "GhostName": "Ghost of Sir Aldric",
    "WitchSpeaker": "Shadow Witch", "speaker": "Curse Cultist",
}

SKIP_PREFIX = ("[", "ACTION", "Talk to", "Speak with", "Trade with")


def fnv(text):
    h = 0x811C9DC5
    for ch in text.encode("utf-16-le"):
        h ^= ch
        h = (h * 0x01000193) & 0xFFFFFFFF
    return "%08x" % h


def norm(text):
    text = re.sub(r"<[^>]+>", "", text)
    return re.sub(r"\s+", " ", text).strip()


def paren_to_tag(m):
    inner = m.group(1).lower()
    if "sigh" in inner:
        return " [sighs] "
    if "laugh" in inner:
        return " [laughs] "
    return " "


def spoken_of(text, mode):
    """mode: all (everything outside parentheses), quoted (only "quoted" parts), narrate (read it as the narrator)."""
    t = re.sub(r"<[^>]+>", "", text)
    if mode == "narrate":
        t = t.replace("(", "").replace(")", "").replace('"', "")
        return norm(t)
    t = re.sub(r"\(([^)]*)\)", paren_to_tag, t)
    if mode == "quoted":
        parts = re.findall(r'"([^"]+)"', t)
        t = " ".join(parts)
    else:
        t = t.replace('"', "")
        t = re.sub(r"^'(.*)'$", r"\1", t.strip(), flags=re.S)
    t = re.sub(r"\s*-\s*M\. H\.\s*", " ", t)
    return norm(t)


def auto_mode(text):
    stripped = re.sub(r"\([^)]*\)", "", text).strip()
    if not re.search(r"[A-Za-z]", stripped):
        return "narrate"
    if text.lstrip().startswith('"') and text.count('"') >= 2 and not text.rstrip().endswith('"'):
        return "quoted"
    return "all"


lines = {}
review = []


def add(speaker, text, src, mode=None, spoken=None):
    text = text.strip("\n")
    if not text.strip():
        return
    key = fnv(norm(text))
    mode = mode or auto_mode(text)
    voice_speaker = "Narrator" if mode == "narrate" else speaker
    if voice_speaker not in CAST:
        review.append(("NOCAST", speaker, src, text[:80]))
        return
    sp = spoken if spoken is not None else spoken_of(text, mode)
    if not re.search(r"[A-Za-z]", sp):
        return
    slug, voice = CAST[voice_speaker]
    lines[key] = {"key": key, "speaker": speaker, "slug": slug, "voice": voice, "mode": mode,
                  "spoken": sp, "text": text, "src": src}


# ---- dialogue assets
for a in cand["dialogues"]:
    f = a["fields"]
    add(f.get("speakerName", ""), f.get("dialogueText", ""), a["file"])

# ---- quest assets (the giver's ready / thanks / completed / in-progress lines)
QUEST_GIVER = {"quest_cellar_pests": "Innkeeper Barnaby", "quest_lost_signet_ring": "Elder Othelia",
               "quest_scrap_metal": "Baldur the Smith", "quest_swamp_herbs": "Mirabel the Herbalist"}
for q in cand["quests"]:
    f = q["fields"]
    giver = QUEST_GIVER.get(f.get("questID", ""))
    for k in ("readyText", "thanksText", "completedText", "inProgressText"):
        if giver and f.get(k):
            add(giver, f[k], q["file"] + ":" + k)

# ---- code strings
overrides = json.load(open(os.path.join(HERE, "overrides.json"), encoding="utf-8")) if os.path.exists(os.path.join(HERE, "overrides.json")) else {}
last_speaker = {}
class_quest_order = ["Baldur the Smith", "Elder Othelia", "Innkeeper Barnaby"]
cq_answers = cq_farewells = 0
for c in cand["code"]:
    text, before, f = c["text"], c["before"], c["file"]
    src = "%s:%d" % (f, c["line"])
    ov = overrides.get(src)
    if ov is not None:
        if ov.get("skip"):
            continue
        add(ov.get("speaker") or last_speaker.get(f, ""), ov.get("text", text), src, ov.get("mode"), ov.get("spoken"))
        if ov.get("speaker"):
            last_speaker[f] = ov["speaker"]
        continue
    speaker = None
    m = re.search(r"\b(?:N|Single|Node|Line)\(\s*(\w+),\s*(?:\(\s*)?$", before)
    if m:
        speaker = IDENT.get(m.group(1))
    m2 = re.search(r'\b(?:N|Single|Node|Line|Exit)\(\s*"([^"]+)",\s*$', before)
    if m2:
        speaker = m2.group(1)
        if speaker in ("Lantern Shelves", "Note pinned with a black rose"):
            speaker = "Mother Hollow" if "Note" in speaker else "Narrator"
    if f == "ClassQuestDialogues.cs":
        if before.rstrip().endswith("Answer ="):
            speaker = class_quest_order[cq_answers]; cq_answers += 1
        elif before.rstrip().endswith("Farewell ="):
            speaker = class_quest_order[cq_farewells]; cq_farewells += 1
    if f in ("TavernElfWarning.cs", "MirrorTwinQuest.cs") and re.search(r"(NewNode\(|WarningLine =|TridentGreeting =)\s*$", before):
        speaker = "Blonde Elf"
    if f == "MirrorTwinEncounter.cs" and re.search(r"[?:]\s*$", before) and len(text) > 60:
        speaker = "Mirror Twin"
    if f == "VillageNPC.cs" and before.rstrip().endswith("text:"):
        speaker = "Villager" if text.startswith("Greetings, traveler! Welcome") else "Baldur the Smith"
    if f == "ForestHermit.cs" and before.rstrip().endswith("Line ="):
        speaker = "Old Hermit"
    if f == "QuestDialogueBuilder.cs":
        continue
    # ternary branches and plain assignments inherit the speaker of the node being built
    if speaker is None and re.search(r"(\?|:|return|=>|\+)\s*$", before) and len(text) >= 25 and not text.startswith(SKIP_PREFIX):
        if f in ("VargraveDialogues.cs", "SurrenderDialogues.cs"):
            review.append(("INHERIT", last_speaker.get(f), src, text[:90]))
            continue
    if speaker is None:
        continue
    if c["partial"]:
        review.append(("PARTIAL", speaker, src, text[:90]))
        continue
    last_speaker[f] = speaker
    add(speaker, text, src)

# ---- hand-built texts (strings the code puts together from several parts)
extra = json.load(open(os.path.join(HERE, "extra_lines.json"), encoding="utf-8")) if os.path.exists(os.path.join(HERE, "extra_lines.json")) else []
for e in extra:
    add(e["speaker"], e["text"], e.get("src", "extra"), e.get("mode"), e.get("spoken"))

json.dump(list(lines.values()), open(os.path.join(HERE, "dialogue_lines.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
total = sum(len(l["spoken"]) for l in lines.values())
print(len(lines), "lines,", total, "chars")
if "-v" in sys.argv:
    for l in lines.values():
        print("%-9s %-7s %-28s %s" % (l["slug"], l["mode"], l["src"], l["spoken"]))
print("--- review")
for r in review:
    print(r)
