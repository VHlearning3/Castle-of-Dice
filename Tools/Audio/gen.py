"""Generates the audio through fal.ai (key from FAL_KEY) into ..\\raw, resumable; keeps a cost ledger.

usage: python gen.py dialogue|barks|sfx|music [--limit N] [--only substring]
"""
import json, os, sys, time, shutil, threading, urllib.request, urllib.error
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
RAW = os.path.join(ROOT, "raw")
LEDGER = os.path.join(HERE, "ledger.json")
KEY = os.environ.get("FAL_KEY", "")
TTS = "fal-ai/elevenlabs/tts/eleven-v3"
SFXM = "fal-ai/elevenlabs/sound-effects/v2"
MUSIC = "fal-ai/elevenlabs/music"
lock = threading.Lock()


def ledger_add(kind, jid, units, cost):
    with lock:
        data = json.load(open(LEDGER)) if os.path.exists(LEDGER) else {"total": 0.0, "items": []}
        data["items"].append({"kind": kind, "id": jid, "units": units, "cost": round(cost, 5)})
        data["total"] = round(sum(i["cost"] for i in data["items"]), 4)
        json.dump(data, open(LEDGER, "w"), indent=0)


def call(model, payload, tries=4):
    req = urllib.request.Request("https://fal.run/" + model, data=json.dumps(payload).encode("utf-8"),
                                 headers={"Authorization": "Key " + KEY, "Content-Type": "application/json"})
    for attempt in range(tries):
        try:
            with urllib.request.urlopen(req, timeout=300) as r:
                return json.load(r)
        except urllib.error.HTTPError as e:
            body = e.read().decode("utf-8", "replace")[:400]
            if e.code in (429, 500, 502, 503, 504) and attempt < tries - 1:
                time.sleep(3 * (attempt + 1))
                continue
            raise RuntimeError("HTTP %d: %s" % (e.code, body))
        except Exception as e:
            if attempt < tries - 1:
                time.sleep(3 * (attempt + 1))
                continue
            raise


def download(url, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    tmp = path + ".part"
    with urllib.request.urlopen(url, timeout=300) as r, open(tmp, "wb") as f:
        shutil.copyfileobj(r, f)
    os.replace(tmp, path)


def run(jobs, worker, threads=4):
    done = fail = 0
    with ThreadPoolExecutor(threads) as ex:
        for ok, jid, msg in ex.map(worker, jobs):
            if ok:
                done += 1
            else:
                fail += 1
                print("FAIL", jid, msg, flush=True)
    print("done", done, "failed", fail, flush=True)


def tts_worker(folder):
    def w(job):
        path = os.path.join(RAW, folder, job["id"].replace("/", os.sep) + ".mp3")
        if os.path.exists(path):
            return True, job["id"], "exists"
        try:
            res = call(TTS, {"text": job["spoken"], "voice": job["voice"], "stability": job.get("stability", 0.5)})
            download(res["audio"]["url"], path)
            ledger_add("tts", folder + "/" + job["id"], len(job["spoken"]), len(job["spoken"]) * 0.0001)
            return True, job["id"], ""
        except Exception as e:
            return False, job["id"], str(e)
    return w


def sfx_worker(job):
    path = os.path.join(RAW, "sfx", job["id"] + ".mp3")
    if os.path.exists(path):
        return True, job["id"], "exists"
    try:
        res = call(SFXM, {"text": job["prompt"], "duration_seconds": job["seconds"], "loop": job["loop"],
                          "prompt_influence": 0.45})
        download(res["audio"]["url"], path)
        ledger_add("sfx", job["id"], job["seconds"], job["seconds"] * 0.002)
        return True, job["id"], ""
    except Exception as e:
        return False, job["id"], str(e)


def music_worker(job):
    path = os.path.join(RAW, "music", job["id"] + ".mp3")
    if os.path.exists(path):
        return True, job["id"], "exists"
    try:
        res = call(MUSIC, {"prompt": job["prompt"], "music_length_ms": int(job["seconds"] * 1000), "force_instrumental": True})
        download(res["audio"]["url"], path)
        ledger_add("music", job["id"], job["seconds"], job["seconds"] / 60.0 * 0.6)
        return True, job["id"], ""
    except Exception as e:
        return False, job["id"], str(e)


def main():
    if not KEY:
        sys.exit("FAL_KEY missing")
    what = sys.argv[1]
    limit = int(sys.argv[sys.argv.index("--limit") + 1]) if "--limit" in sys.argv else None
    only = sys.argv[sys.argv.index("--only") + 1] if "--only" in sys.argv else None
    sys.path.insert(0, HERE)
    if what == "dialogue":
        lines = json.load(open(os.path.join(HERE, "dialogue_lines.json"), encoding="utf-8"))
        # identical (voice, spoken) pairs are generated once and copied
        first, jobs, copies = {}, [], []
        for l in lines:
            k = (l["voice"], l["spoken"])
            if k in first:
                copies.append((first[k], l["key"]))
            else:
                first[k] = l["key"]
                jobs.append({"id": l["key"], "voice": l["voice"], "spoken": l["spoken"]})
        if only: jobs = [j for j in jobs if only in j["id"]]
        if limit: jobs = jobs[:limit]
        run(jobs, tts_worker("dialogue"))
        for src, dst in copies:
            s, d = os.path.join(RAW, "dialogue", src + ".mp3"), os.path.join(RAW, "dialogue", dst + ".mp3")
            if os.path.exists(s) and not os.path.exists(d):
                shutil.copyfile(s, d)
    elif what == "barks":
        from barks import bark_jobs
        jobs = bark_jobs()
        if only: jobs = [j for j in jobs if only in j["id"]]
        if limit: jobs = jobs[:limit]
        run(jobs, tts_worker("barks"))
    elif what == "sfx":
        from sfx import sfx_jobs
        jobs = sfx_jobs()
        if only: jobs = [j for j in jobs if only in j["id"]]
        if limit: jobs = jobs[:limit]
        run(jobs, sfx_worker)
    elif what == "music":
        from music import music_jobs
        jobs = music_jobs()
        if only: jobs = [j for j in jobs if only in j["id"]]
        run(jobs, music_worker, threads=2)
    if os.path.exists(LEDGER):
        print("ledger total $", json.load(open(LEDGER))["total"])


if __name__ == "__main__":
    main()
