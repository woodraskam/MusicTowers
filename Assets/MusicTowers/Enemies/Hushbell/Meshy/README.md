# Hushbell (look D): Meshy parts

Generated 2026-11-25 from the part concepts `Design/Art/Enemies/hushbell_d_body.png`, `hushbell_d_lid.png` and
`hushbell_d_chime.png` (Codex, with `hushbell_d.png` attached as the reference; `Tools/Art/gen_enemy_concepts.sh hushbell_parts`).
Meshy image-to-3D, smart topology `meshy-t2` + texture model `meshy-n1` (2K base colour, no PBR, no rig), the same settings
as the Malgoran scenery. 15 credits each, 45 total; balance 230 -> 185. No retries, remeshes or retextures.

| part | Meshy task id | target polys | triangles | fixed size (m, Blender x/y/z) | pivot |
|---|---|---|---|---|---|
| body | 01a2143b-c9c7-70ca-8eb8-f77ec23e992e | 6000 | 6634 | 0.50 x 0.50 x 0.38 (+0.04 hook rings below) | base centre of the bell (bottom of the glow dome) |
| lid | 01a2143b-d183-760a-a676-300b5c489929 | 3000 | 3084 | 0.55 x 0.56 x 0.28 (with its ring) | hinge pin axis at the back edge |
| chime | 01a2143b-d7c2-7484-81c5-26253270ebd9 | 2000 | 2168 | 0.08 x 0.08 x 0.12 | top of the hanging ring |

Each folder holds `hushbell_<part>_meshy.glb` / `.fbx` and `hushbell_<part>_meshy_base_color.png` as Meshy made them, and
`hushbell_<part>_fixed.fbx` / `.glb` from `Tools/Art/fix_hushbell.py` (Blender 4.5, headless: UV-seam welds, uniform scale to
real size, pivots as above). `hushbell_parts.json` holds the attach points it measured (lid seat and hinge, the left and right
hook rings), which `Assets/Woodana/Editor/HushbellSetup.cs` uses to assemble `../Hushbell.prefab`.

Notes:
- Lid: centred on the body and set down until its underside touches the body's top (a 1 cm height map of the body), scaled
  evenly to 0.495 m wide (0.9 of the concept width). The eyeball shows in full from the front three-quarter view; the top
  edge of the eyelid meets the lid's rim. The lid also has hinge knuckles on its front edge (decoration, unused).
- Chimes: Meshy's hook rings under the body's rim were loose floating bits (left, right and back), so `fix_hushbell.py`
  deletes them; each chime's own ring hooks over the rim lip at the far left and right, both at the lip's top
  (0.09 m above the base), so the chimes hang 0.12 m from there, 0.03 m below the bell.
- The body is 0.34 m tall without the lid (0.5 m wide, uniform scale from the concept's proportions); about 0.53 m with it.
- No rig: the hop, the lid flap (`Body/LidHinge`, rotate about local X; it opens from the back hinge) and the chime swing
  (`Body/ChimeL`, `Body/ChimeR`) are for code to animate.
