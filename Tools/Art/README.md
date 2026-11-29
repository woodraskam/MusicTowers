# Art pipeline

Same flow as Secret of Woodana (see the Woodana workflow write-up): Codex concepts, Mark picks, re-prompt as
parts, Meshy image-to-3D, a Blender fix script, then a Unity rebuild script that makes the prefab and a review render.

1. `Tools/Art/gen_tower_concepts.sh` (added by the tower concept art work): four looks per tower in
   `Design/Art/Towers/`, all sharing one STYLE and COMP prompt block, like Woodana's `gen_*_concepts.sh`.
2. Mark picks a look per tower. Add `<tower>_<look>_<part>` prompts (base pad, body, the part that moves on each
   hit: drum heads, speaker cone, guitar neck, keys) with the picked image attached as a reference, like Woodana's
   `hushbell_d_*` parts.
3. Meshy image-to-3D per part. Log task ids and credits in
   `Assets/MusicTowers/Towers/<Name>/Meshy/README.md`.
4. `Tools/Art/fix_<name>.py` in Blender: scale to the 1.6 m pad, pivots at each part's hinge, `parts.json`.
5. `Assets/MusicTowers/Editor/<Name>Setup.cs`, menu **Music Towers > Towers > Rebuild &lt;Name&gt;**: imports
   the parts, builds the toon materials and the prefab, renders a review image.

Towers are unrigged, like Woodana's Hushbell and Shardling: `Tower.cs` animates the parts in code (the head pulses
and glows on each hit). Until the models exist, `Tower.BuildLook` draws placeholder shapes in each instrument's
colour (drums red, bass blue, guitar yellow, keys green).

Concept PNGs and Meshy exports are LFS files: generate and commit them on the PC.
