# Shardling (look A, "droplet shard"): Meshy model

Generated 2026-11-25 straight from the concept `Design/Art/Enemies/shardling_a.png` (Codex; a clean single object, so no
part images). Meshy image-to-3D, smart topology `meshy-t2` (target 4000) + texture model `meshy-n1` (2K base colour, no
PBR, no rig), the same settings as the other enemies. 15 credits. No retries.

| model | Meshy task id | triangles | fixed size (m, Blender x/y/z) | pivot |
|---|---|---|---|---|
| tide | 01a21520-0346-7563-bbd4-56a96ed6503a | 3844 | 0.50 x 0.28 x 0.50 (wing tip to wing tip x height) | centre (it hovers) |

`tide/` holds `shardling_tide_meshy.glb` / `.fbx` and `shardling_tide_meshy_base_color.png` as Meshy made them, and
`shardling_tide_fixed.fbx` / `.glb` from `Tools/Art/fix_shardling.py` (Blender 4.5: real size, centre pivot), plus
`shardling_parts.json` with the eye point (the prefab's `Muzzle`).

Element tints (`../Tints/`, made by `python -I Tools/Art/fix_shardling.py tints ...`): `shardling_<element>.png` for Ember,
Tide, Stone, Gale, Radiance, Root, Frost and Storm, 1024 px. The saturated crystal (and its eye and cracks) is hue-shifted
from the Tide teal to the element's colour, with a per-element saturation and brightness; the slate stone pieces have
almost no saturation and stay grey. `shardling_glow_mask.png` (the brightest crystal: core, eye, cracks) drives the toon
material's emission, tinted per element. One toon material per element: `../Tints/Shardling_<Element>_Toon.mat`.

Prefab (`Assets/Woodana/Editor/ShardlingSetup.cs`, menu Woodana > Enemies > Rebuild Shardling): `../Shardling.prefab`,
root on the ground > `Body` hovering 0.7 m up > `Model`, `Muzzle` (just in front of the eye, for bolts).
`ShardlingElement` on the root picks the element (Inspector, or `Apply(TempleElement)` from a spawner) and exposes the
element's `GlowColor` for bolts and hit flashes. No rig and no gameplay components: the hover, hop and wing flutter are
for code.
