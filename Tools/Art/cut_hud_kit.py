"""Cut the rune-frame HUD kit sheets (Design/Art/HUD/kit/*.png, flat grey background) into separate transparent
PNGs in Assets/MusicTowers/Resources/HUD. The grey is keyed out softly and un-mixed so glows keep their colour.
Boxes are (top, left, bottom, right) in sheet pixels; regenerate them if a sheet is regenerated.
    python Tools/Art/cut_hud_kit.py"""
import os
import numpy as np
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
KIT = os.path.join(ROOT, "Design", "Art", "HUD", "kit")
OUT = os.path.join(ROOT, "Assets", "MusicTowers", "Resources", "HUD")

CUTS = {
    "frames": {
        "plaque": (21, 31, 118, 409), "plaque_meter": (16, 443, 124, 1240), "meter_fill": (58, 1295, 88, 1622),
        "panel_side": (130, 57, 641, 287), "panel_upgrade": (131, 336, 644, 960), "meter_frame": (178, 1000, 271, 1611),
        "slot_frame": (339, 1009, 584, 1253), "card_frame": (322, 1304, 596, 1616), "panel_beat": (656, 25, 909, 1646),
    },
    "buttons": {
        **{f"btn_accept_{s}": (17 if i != 1 else 14, x0, 117, x1) for i, (s, x0, x1) in enumerate(
            [("normal", 104, 441), ("hover", 480, 818), ("pressed", 855, 1191), ("disabled", 1231, 1565)])},
        **{f"btn_cancel_{s}": (132, x0, 237, x1) for s, x0, x1 in
           [("normal", 104, 442), ("hover", 479, 819), ("pressed", 855, 1192), ("disabled", 1230, 1566)]},
        **{f"btn_next_{s}": (252, x0, 346, x1) for s, x0, x1 in
           [("normal", 121, 425), ("hover", 493, 802), ("pressed", 870, 1175), ("disabled", 1245, 1550)]},
        **{f"btn_preview_{s}": (354, x0, 490, x1) for s, x0, x1 in
           [("normal", 203, 338), ("hover", 576, 714), ("pressed", 954, 1087), ("disabled", 1329, 1461)]},
        **{f"btn_slot_{s}": (490, x0, 673, x1) for s, x0, x1 in
           [("normal", 175, 370), ("hover", 550, 745), ("pressed", 923, 1119), ("disabled", 1298, 1493)]},
        "card_normal": (689, 305, 923, 575), "card_selected": (685, 691, 923, 985), "card_disabled": (689, 1097, 923, 1368),
    },
    "icons": {
        "icon_groove": (21, 147, 213, 346), "icon_fans": (17, 456, 215, 783), "icon_fan": (17, 906, 215, 1112),
        "icon_wave": (19, 1211, 216, 1576), "icon_lock": (247, 157, 447, 337), "icon_speaker": (252, 463, 450, 780),
        "icon_chord": (254, 865, 446, 1154), "icon_arpeggio": (259, 1269, 436, 1524), "icon_harmony": (485, 141, 678, 353),
        "note_drums": (485, 513, 678, 722), "note_bass": (480, 894, 677, 1105), "note_guitar": (482, 1287, 677, 1503),
        "note_keys": (707, 146, 905, 346), "note_synth": (707, 507, 904, 732), "playhead": (696, 972, 920, 1027),
        "select_ring": (739, 1238, 890, 1549),
    },
}
PAD = 6

def main():
    os.makedirs(OUT, exist_ok=True)
    for sheet, boxes in CUTS.items():
        im = np.array(Image.open(os.path.join(KIT, sheet + ".png")).convert("RGB")).astype(np.float32)
        bg = np.median(im[:6, :6].reshape(-1, 3), axis=0)
        h, w, _ = im.shape
        for name, (t, l, b, r) in boxes.items():
            t, l, b, r = max(0, t - PAD), max(0, l - PAD), min(h, b + PAD), min(w, r + PAD)
            c = im[t:b, l:r]
            d = np.abs(c - bg).sum(2)
            a = np.clip((d - 12) / 60, 0, 1)
            safe = np.maximum(a, 1e-3)[..., None]
            rgb = np.clip((c - bg * (1 - a[..., None])) / safe, 0, 255)
            Image.fromarray(np.dstack([rgb, a * 255]).astype(np.uint8), "RGBA").save(os.path.join(OUT, name + ".png"))
    print("cut", sum(len(v) for v in CUTS.values()), "pieces into", OUT)

if __name__ == "__main__":
    main()


def portraits():
    """Tower slot portraits from the family B base concepts: the off-white background flood-filled away from the
    edges (so pale rune stone inside the tower stays), cropped and scaled to 256 px."""
    from scipy import ndimage
    for t in ["drums", "bass", "guitar", "keys", "synth"]:
        im = Image.open(os.path.join(ROOT, "Design", "Art", "Towers", f"{t}_b.png")).convert("RGB")
        a = np.array(im).astype(np.float32)
        bg = np.median(a[:8, :8].reshape(-1, 3), axis=0)
        near = np.abs(a - bg).sum(2) < 30
        lab, _ = ndimage.label(near)
        edge = set(np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))) - {0}
        outside = np.isin(lab, list(edge))
        outside = ndimage.binary_erosion(outside, iterations=1)
        alpha = ndimage.gaussian_filter((~outside).astype(np.float32), 1.0)
        rgba = np.dstack([a, alpha * 255]).astype(np.uint8)
        ys, xs = np.where(alpha > 0.05)
        out = Image.fromarray(rgba, "RGBA").crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
        out.thumbnail((256, 256), Image.LANCZOS)
        out.save(os.path.join(OUT, f"portrait_{t}.png"))
    print("portraits done")


if __name__ == "__main__":
    portraits()
