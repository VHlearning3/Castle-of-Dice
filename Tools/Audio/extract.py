"""Collects the game's dialogue texts (C# string literal chains and dialogue/quest assets) into candidates.json."""
import json, os, re, sys

REPO = sys.argv[1] if len(sys.argv) > 1 else r"D:\Unity\3D DnD selainpeli"
OUT = os.path.join(os.path.dirname(__file__), "candidates.json")

CS_FILES = [
    r"Assets\Scripts\Dialogue\VargraveDialogues.cs",
    r"Assets\Scripts\Dialogue\BossChoices.cs",
    r"Assets\Scripts\Dialogue\SurrenderDialogues.cs",
    r"Assets\Scripts\Dialogue\ClassQuestDialogues.cs",
    r"Assets\Scripts\Dialogue\QuestDialogueBuilder.cs",
    r"Assets\Scripts\World\ScriptedNpc.cs",
    r"Assets\Scripts\World\TavernElfWarning.cs",
    r"Assets\Scripts\World\MirrorTwinEncounter.cs",
    r"Assets\Scripts\World\VillageNPC.cs",
    r"Assets\Scripts\World\ForestHermit.cs",
    r"Assets\Scripts\Economy\MirrorTwinQuest.cs",
]

ESC = {"n": "\n", "t": "\t", '"': '"', "\\": "\\", "'": "'", "r": "\r", "0": "\0"}


def unescape(s):
    out, i = [], 0
    while i < len(s):
        c = s[i]
        if c == "\\" and i + 1 < len(s):
            n = s[i + 1]
            if n == "u":
                out.append(chr(int(s[i + 2:i + 6], 16)))
                i += 6
                continue
            out.append(ESC.get(n, n))
            i += 2
            continue
        out.append(c)
        i += 1
    return "".join(out)


def tokens(src):
    """Yields (kind, value, pos): 'str' for plain literals, 'istr' for interpolated/verbatim, 'op' for other chars."""
    i, n = 0, len(src)
    while i < n:
        c = src[i]
        if src.startswith("//", i):
            j = src.find("\n", i)
            i = n if j < 0 else j
            continue
        if src.startswith("/*", i):
            j = src.find("*/", i)
            i = n if j < 0 else j + 2
            continue
        if c in " \t\r\n":
            i += 1
            continue
        if c == "#" and src[:i].rstrip(" \t").endswith(("\n", "")) and (i == 0 or src[:i].rstrip(" \t")[-1:] in ("\n", "")):
            j = src.find("\n", i)  # preprocessor line (#region Elowen's Tower)
            i = n if j < 0 else j
            continue
        if c == "'":
            m = re.match(r"'(\\.[0-9a-fA-F]*|[^'\\])'", src[i:i + 10])
            j = i + (len(m.group(0)) if m else 1)
            yield ("op", src[i:j], i)
            i = j
            continue
        special = False
        j = i
        while j < n and src[j] in "$@":
            special = True
            j += 1
        if j < n and src[j] == '"' and (special or c == '"'):
            verbatim = "@" in src[i:j]
            k = j + 1
            while k < n:
                if verbatim:
                    if src[k] == '"':
                        if k + 1 < n and src[k + 1] == '"':
                            k += 2
                            continue
                        break
                    k += 1
                else:
                    if src[k] == "\\":
                        k += 2
                        continue
                    if src[k] == '"':
                        break
                    k += 1
            raw = src[j + 1:k]
            yield ("istr" if special else "str", raw if special else unescape(raw), i)
            i = k + 1
            continue
        yield ("op", c, i)
        i += 1


def chains(path):
    src = open(path, encoding="utf-8-sig").read()
    toks = list(tokens(src))
    res, i = [], 0
    while i < len(toks):
        if toks[i][0] == "str":
            start = toks[i][2]
            parts = [toks[i][1]]
            j = i + 1
            while j + 1 < len(toks) and toks[j] [0] == "op" and toks[j][1] == "+" and toks[j + 1][0] == "str":
                parts.append(toks[j + 1][1])
                j += 2
            line = src.count("\n", 0, start) + 1
            before = re.sub(r"\s+", " ", src[max(0, start - 70):start])
            after = re.sub(r"\s+", " ", src[toks[j - 1][2]:toks[j - 1][2] + 0])
            trailing_plus = j < len(toks) and toks[j][1] == "+"
            leading_plus = i > 0 and toks[i - 1][1] == "+"
            res.append({"file": os.path.basename(path), "line": line, "before": before,
                        "text": "".join(parts), "partial": bool(trailing_plus or leading_plus)})
            i = j
        else:
            i += 1
    return res


def yaml_scalar(lines, idx, key):
    """Reads a Unity YAML scalar that starts on lines[idx] after 'key: ' (plain, single or double quoted, folded)."""
    first = lines[idx].split(key + ":", 1)[1].strip()
    indent = len(lines[idx]) - len(lines[idx].lstrip())
    buf = [first]
    j = idx + 1
    quote = first[:1] if first[:1] in "'\"" else ""

    def closed(text):
        if not quote:
            return False
        body = text[1:]
        if quote == "'":
            body = body.replace("''", "")
            return body.endswith("'")
        k, esc = 0, False
        last_unescaped = False
        while k < len(body):
            if body[k] == "\\":
                k += 2
                last_unescaped = False
                continue
            last_unescaped = body[k] == '"' and k == len(body) - 1
            k += 1
        return last_unescaped

    joined = first
    while j < len(lines):
        if quote:
            if closed(joined):
                break
        else:
            nxt = lines[j]
            if nxt.strip() and (len(nxt) - len(nxt.lstrip())) <= indent:
                break
        buf.append(lines[j].strip())
        # folding: a single line break is a space, an empty line is a newline
        joined = ""
        for bi, b in enumerate(buf):
            if bi == 0:
                joined = b
            elif b == "":
                joined += "\n"
            elif joined.endswith("\n") or joined.endswith("\\"):
                joined = (joined[:-1] if joined.endswith("\\") else joined) + b
            else:
                joined += " " + b
        j += 1
    text = joined
    if quote == "'":
        text = text[1:-1].replace("''", "'")
    elif quote == '"':
        text = unescape(text[1:-1])
    return text.strip() if not quote else text


def assets(folder, keys):
    res = []
    for name in sorted(os.listdir(folder)):
        if not name.endswith(".asset"):
            continue
        lines = open(os.path.join(folder, name), encoding="utf-8").read().split("\n")
        lines = [l.rstrip("\r") for l in lines]
        fields = {}
        for idx, l in enumerate(lines):
            s = l.strip()
            for k in keys:
                if s.startswith(k + ":") and l.startswith("  ") and not l.startswith("   "):
                    fields[k] = yaml_scalar(lines, idx, k)
        res.append({"file": name, "fields": fields})
    return res


out = {"code": [], "dialogues": [], "quests": []}
for f in CS_FILES:
    p = os.path.join(REPO, f)
    if os.path.exists(p):
        out["code"] += [c for c in chains(p) if len(c["text"]) >= 14]
out["dialogues"] = assets(os.path.join(REPO, r"Assets\Data\Dialogues"), ["speakerName", "dialogueText"])
qkeys = ["questID", "questName", "questGiverName", "inProgressText", "completedText", "thanksText", "readyText", "objectiveLocation", "description", "objectiveText"]
out["quests"] = assets(os.path.join(REPO, r"Assets\Data\Quests"), qkeys)
json.dump(out, open(OUT, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(len(out["code"]), "code strings,", len(out["dialogues"]), "dialogue assets,", len(out["quests"]), "quest assets")

