"""Trims, levels and converts ..\\raw\\*.mp3 into the folders Unity imports (ogg), mirroring Assets/Resources/Audio.

  raw/sfx/X.mp3            -> SFX/X.ogg           (Amb_* -> Ambience/, stereo, untrimmed so the loop stays seamless)
  raw/barks/who/ev_n.mp3   -> Voice/Barks/who/ev_n.ogg
  raw/dialogue/<key>.mp3   -> Voice/Dialogue/<key>.ogg
usage: python postprocess.py [--force]
"""
import os, re, subprocess, sys
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
RAW = os.path.join(ROOT, "raw")
FORCE = "--force" in sys.argv

TRIM_SFX = ("silenceremove=start_periods=1:start_threshold=-50dB:start_silence=0.01,areverse,"
            "silenceremove=start_periods=1:start_threshold=-55dB:start_silence=0.03,afade=t=in:d=0.04,areverse,afade=t=in:d=0.004")
TRIM_VOICE = ("silenceremove=start_periods=1:start_threshold=-45dB:start_silence=0.03,areverse,"
              "silenceremove=start_periods=1:start_threshold=-45dB:start_silence=0.08,afade=t=in:d=0.05,areverse,afade=t=in:d=0.01")


def measure(src, chain):
    p = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", src, "-af", chain + ",volumedetect", "-f", "null", "-"],
                       capture_output=True, text=True, encoding="utf-8", errors="replace")
    mean = re.search(r"mean_volume:\s*(-?[\d.]+) dB", p.stderr)
    peak = re.search(r"max_volume:\s*(-?[\d.]+) dB", p.stderr)
    return (float(mean.group(1)) if mean else -30.0, float(peak.group(1)) if peak else -6.0)


def convert(job):
    src, dst, kind = job
    if os.path.exists(dst) and not FORCE:
        return dst, "exists"
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    if kind == "amb":
        chain, channels, q = "anull", "2", "4"
        mean, peak = measure(src, chain)
        gain = min(-24.0 - mean, -3.0 - peak)
    elif kind == "voice":
        chain, channels, q = TRIM_VOICE, "1", "5"
        mean, peak = measure(src, chain)
        gain = min(-20.0 - mean, -1.0 - peak)
    else:
        chain, channels, q = TRIM_SFX, "1", "5"
        mean, peak = measure(src, chain)
        gain = -2.0 - peak
    gain = max(-20.0, min(20.0, gain))
    p = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-y", "-i", src, "-af", "%s,volume=%.2fdB" % (chain, gain),
                        "-ac", channels, "-ar", "44100", "-c:a", "libvorbis", "-q:a", q, dst],
                       capture_output=True, text=True, encoding="utf-8", errors="replace")
    if p.returncode != 0 or not os.path.exists(dst) or os.path.getsize(dst) < 500:
        return dst, "FAILED " + p.stderr[-200:]
    return dst, "ok %.1fdB" % gain


jobs = []
for dirpath, _, files in os.walk(RAW):
    for f in files:
        if not f.endswith(".mp3"):
            continue
        src = os.path.join(dirpath, f)
        rel = os.path.relpath(src, RAW).replace("\\", "/")
        name = os.path.splitext(f)[0]
        if rel.startswith("sfx/"):
            if name.startswith("Amb_"):
                jobs.append((src, os.path.join(ROOT, "Ambience", name + ".ogg"), "amb"))
            else:
                jobs.append((src, os.path.join(ROOT, "SFX", name + ".ogg"), "sfx"))
        elif rel.startswith("barks/"):
            jobs.append((src, os.path.join(ROOT, "Voice", "Barks", os.path.splitext(rel[6:])[0].replace("/", os.sep) + ".ogg"), "voice"))
        elif rel.startswith("dialogue/"):
            jobs.append((src, os.path.join(ROOT, "Voice", "Dialogue", name + ".ogg"), "voice"))

bad = 0
with ThreadPoolExecutor(6) as ex:
    for dst, msg in ex.map(convert, jobs):
        if msg.startswith("FAILED"):
            bad += 1
            print(dst, msg)
print(len(jobs), "files,", bad, "failed")
