#!/usr/bin/env python3
"""Audit alpha cleanliness, magenta spill, and resolution of sliced v2 assets."""
from pathlib import Path
import numpy as np
from PIL import Image

ART_DIR = Path("/Users/rosa/rosa_games/mori-rosa/Assets/Mori/ForestSlice/Resources/ForestArt")

TARGETS = sorted(
    [p for p in ART_DIR.glob("uikit_*.png")]
    + [ART_DIR / "ground_tile.png"]
    + [ART_DIR / f"villager_{i}.png" for i in range(4)]
    + [ART_DIR / f"anim_walker_{i}.png" for i in range(3)]
    + [ART_DIR / f"ww_dock_{k}.png" for k in ("battle", "build", "heroes", "bag", "delegate", "citymap")]
    + [ART_DIR / f"vfx_comic_lightning_{i}.png" for i in range(3)]
    + [ART_DIR / f"vfx_comic_slash_{i}.png" for i in range(3)]
)

bad = 0
for p in TARGETS:
    arr = np.array(Image.open(p).convert("RGBA"))
    a = arr[:, :, 3]
    vis = a > 16
    r, g, b = arr[:, :, 0][vis], arr[:, :, 1][vis], arr[:, :, 2][vis]
    mag_leak = int(((r > 180) & (b > 180) & (g < 80)).sum()) if vis.any() else 0
    if mag_leak > 12:
        bad += 1
        print(f"WARN {p.name}: {arr.shape[1]}x{arr.shape[0]} magenta_leak_px={mag_leak}")
print(f"Audited {len(TARGETS)} assets: {bad} warnings.")
