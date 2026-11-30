"""Voice auditions for new heroes: python audition.py Voice:line ... -> _samples/audition."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen import call, download, ledger_add, ROOT
out = os.path.join(ROOT, "_samples", "audition")
for i, arg in enumerate(sys.argv[1:]):
    voice, text = arg.split(":", 1)
    label = voice
    if "@" in voice: label, voice = voice.split("@")
    path = os.path.join(out, "%s.mp3" % label)
    try:
        res = call("fal-ai/elevenlabs/tts/eleven-v3", {"text": text, "voice": voice, "stability": 0.5}, tries=1)
        download(res["audio"]["url"], path)
        ledger_add("tts", "audition/" + voice, len(text), len(text) * 0.0001)
        print("ok", voice)
    except Exception as e:
        print("FAIL", voice, str(e)[:200])
