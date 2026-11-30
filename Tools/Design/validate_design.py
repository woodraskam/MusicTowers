#!/usr/bin/env python3
"""Checks the JSON in Design/ against the rules the game assumes (see Design/README.md).

    python3 Tools/Design/validate_design.py            # from the repo root
    python3 Tools/Design/validate_design.py --print    # also print each segment's steps per tier

Exit code 1 if anything is wrong, so it can run in CI or a pre-commit hook.
"""
import glob
import json
import math
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DESIGN = os.path.join(ROOT, "Design")
STEPS_PER_BAR = 16
INSTRUMENTS = {"Drums", "Bass", "Guitar", "Keys", "Synth"}
PAD_CLEARANCE = 1.8  # metres from a pad centre to the path centre line (the path is 2 m wide)

errors = []


def err(where, msg):
    errors.append(f"{where}: {msg}")


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def clean(steps):
    return steps.replace(" ", "").replace("|", "")


def check_instruments():
    data = load(os.path.join(DESIGN, "Instruments.json"))
    out = {}
    for inst in data["instruments"]:
        name = inst["instrument"]
        if name not in INSTRUMENTS:
            err("Instruments.json", f"unknown instrument {name}")
        out[name] = {s["name"] for s in inst["samples"]}
    return out


def check_segments(samples, show):
    segs = {}
    for path in sorted(glob.glob(os.path.join(DESIGN, "Segments", "*.segments.json"))):
        where = os.path.relpath(path, ROOT)
        data = load(path)
        pools = {p["id"]: p["options"] for p in data.get("pools", [])}
        used = set()
        for seg in data["segments"]:
            sid = seg["id"]
            if sid in segs:
                err(where, f"duplicate segment id {sid}")
            segs[sid] = seg
            inst = seg["instrument"]
            if inst not in samples:
                err(where, f"{sid}: unknown instrument {inst}")
                continue
            if not seg.get("tiers"):
                err(where, f"{sid}: no tiers")
            if len(seg.get("tiers", [])) != 3:
                err(where, f"{sid}: expected 3 tiers, found {len(seg.get('tiers', []))}")
            for t, tier in enumerate(seg.get("tiers", []), 1):
                # Tier 1 is plain lanes; upgrade tiers offer combos, their own or a shared pool's.
                options = tier.get("options", [])
                if tier.get("pool"):
                    if tier["pool"] not in pools:
                        err(where, f"{sid} tier {t}: unknown pool {tier['pool']}")
                        continue
                    used.add(tier["pool"])
                    options = pools[tier["pool"]]
                    if not tier["pool"].startswith(inst.lower()):
                        err(where, f"{sid} tier {t}: pool {tier['pool']} is for another instrument")
                choices = [(o.get("name", "?"), o.get("lanes", [])) for o in options] or [("", tier.get("lanes", []))]
                if t == 1 and options:
                    err(where, f"{sid} tier 1: options are for upgrade tiers only")
                if t > 1 and options and tier.get("lanes"):
                    err(where, f"{sid} tier {t}: has both lanes and options")
                if t > 1 and 0 < len(options) < 3:
                    err(where, f"{sid} tier {t}: an upgrade offers 3 combos, the pool has {len(options)}")
                names = [n for n, _ in choices]
                if len(set(names)) != len(names):
                    err(where, f"{sid} tier {t}: duplicate option names")
                for oname, lanes in choices:
                    label = f"{sid} tier {t}" + (f" '{oname}'" if oname else "")
                    hits = 0
                    for lane in lanes:
                        steps = clean(lane["steps"])
                        if len(steps) == 0 or len(steps) % STEPS_PER_BAR or len(steps) // STEPS_PER_BAR not in (1, 2, 4):
                            err(where, f"{label} lane {lane['sample']}: {len(steps)} steps, expected 1, 2 or 4 bars")
                        if t == 1 and steps and (seg.get("bars", 1) * STEPS_PER_BAR) % len(steps):
                            err(where, f"{label} lane {lane['sample']}: tier 1 lanes must fit the segment's {seg.get('bars', 1)} bars")
                        bad = set(steps) - set("xX-.")
                        if bad:
                            err(where, f"{label}: bad step characters {''.join(sorted(bad))}")
                        if steps and steps[0] == "-":
                            err(where, f"{label} lane {lane['sample']}: starts with a hold")
                        if lane["sample"] not in samples[inst]:
                            err(where, f"{label}: {inst} has no sample {lane['sample']}")
                        hits += sum(c in "xX" for c in steps)
                        if show:
                            print(f"  {sid:22} t{t} {oname[:14]:14} {lane['sample']:12} d{lane.get('degree', 0):>3} {lane['steps']}")
                    if hits == 0:
                        err(where, f"{label}: adds no notes")
        for pid in pools:
            if pid not in used:
                err(where, f"pool {pid} is not used by any segment")
    return segs


def check_enemies():
    data = load(os.path.join(DESIGN, "Enemies.json"))
    return {e["id"]: e for e in data["enemies"]}


def dist_to_segment(px, pz, ax, az, bx, bz):
    dx, dz = bx - ax, bz - az
    l2 = dx * dx + dz * dz
    t = 0 if l2 == 0 else max(0, min(1, ((px - ax) * dx + (pz - az) * dz) / l2))
    return math.hypot(px - (ax + t * dx), pz - (az + t * dz))


def check_levels(segs, enemies):
    for path in sorted(glob.glob(os.path.join(DESIGN, "Levels", "*.level.json"))):
        where = os.path.relpath(path, ROOT)
        lv = load(path)
        if not any(s for s in segs.values()):
            err(where, "no segments loaded")
        pts = lv["path"]
        if len(pts) % 2 or len(pts) < 4:
            err(where, "path must be [x, z] pairs, at least two points")
        wp = list(zip(pts[0::2], pts[1::2]))
        for i, pad in enumerate(lv["pads"]):
            d = min(dist_to_segment(pad["x"], pad["z"], *wp[j], *wp[j + 1]) for j in range(len(wp) - 1))
            if d < PAD_CLEARANCE:
                err(where, f"pad {i} at ({pad['x']}, {pad['z']}) is {d:.2f} m from the path")
        for p in lv.get("progressions", []):
            if len(p["chords"]) not in (1, 2, 4) or any(not 0 <= c <= 6 for c in p["chords"]):
                err(where, f"progression {p['name']}: 1, 2 or 4 chords, each a scale degree 0-6")
        if not 8 <= len(lv["waves"]) <= 16:
            err(where, f"{len(lv['waves'])} waves, expected 8 to 16")
        for w, wave in enumerate(lv["waves"], 1):
            for s in wave["spawns"]:
                if s["enemy"] not in enemies:
                    err(where, f"wave {w}: unknown enemy {s['enemy']}")
                if s.get("bar", 0) >= wave["bars"]:
                    err(where, f"wave {w}: spawn starts after the wave ends")
        bar_s = 4 * 60 / lv["bpm"]
        total = sum(lv["breakBars"] + w["bars"] for w in lv["waves"]) * bar_s
        print(f"{where}: {lv['name']} in {lv['key']} {lv['scale']} at {lv['bpm']} BPM, "
              f"{len(lv['pads'])} pads, about {total / 60:.1f} min with full breaks")


def main():
    show = "--print" in sys.argv
    samples = check_instruments()
    segs = check_segments(samples, show)
    enemies = check_enemies()
    check_levels(segs, enemies)
    print(f"{len(segs)} segments, {len(enemies)} enemies")
    for e in errors:
        print("ERROR", e)
    sys.exit(1 if errors else 0)


if __name__ == "__main__":
    main()
