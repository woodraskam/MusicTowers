#!/bin/bash
# Concept images for Music Towers instrument towers (Codex -> Meshy pipeline), made with Codex on the current
# user's ChatGPT login (same flags as Woodana's gen_scenery_concepts.sh). One isolated tower per image, ready
# for image-to-3D. Art style: the Secret of Woodana title art (anime cel-shaded, ink outlines), style only.
# Output: Design/Art/Towers/<id>.png
#
# Step 1, base looks (tier 0, the tower as first placed): 4 looks per tower, one design family per letter, so
#   drums_a, bass_a, guitar_a, keys_a, synth_a all belong together as a set.
#     bash gen_tower_concepts.sh base            # all 5 towers x 4 looks = 20 images
#     bash gen_tower_concepts.sh drums           # one tower, 4 looks
#     bash gen_tower_concepts.sh drums_b keys_c  # single ids
# Step 2, upgrade tiers for the picked look: tier 1, 2, 3 each keep the previous model exactly and only ADD parts,
#   so Meshy models can share the base mesh. Each tier gets the previous tier's image attached as a reference.
#     bash gen_tower_concepts.sh tiers drums b   # drums_b -> drums_b_t1 -> drums_b_t2 -> drums_b_t3 (in order)
#     bash gen_tower_concepts.sh tiers all b     # every tower, look b
# Existing images are skipped, so delete one to regenerate it.
S="${TMPDIR:-/tmp}/musictowers-codex"
OUT="$(cd "$(dirname "$0")/../.." && pwd)/Design/Art/Towers"
mkdir -p "$S/codexwork" "$S/towers" "$OUT"
unset OPENAI_API_KEY OPENAI_BASE_URL CODEX_API_KEY CODEX_ACCESS_TOKEN

STYLE="Style: anime cel-shaded 3D game prop concept art in the same look as a bright mystical fantasy anime key art: clean dark ink outlines, flat two-tone cel shading with crisp shadow shapes, saturated but readable colours, soft light from the upper left. Music Towers look shared by every tower in this set: pale grey weathered rune stone, warm brass, dark-stained timber and dull black iron, with glowing angular geometric rune accents and soft glowing sound-wave rings in the tower's own signature colour. Each tower is a magical musical instrument turned into a defence tower for a moonlit forest concert stage. Chunky, readable, slightly stylised proportions with a clear silhouette that holds up from a high three-quarter overhead game camera. Charming and a little whimsical, not realistic, not grim. No people, no hands, no musicians."
COMP="Composition: exactly ONE tower, complete and fully visible, shown in a three-quarter view from the front-left and above (about 35 degrees down), centred, filling about 80% of the image, on a plain flat off-white background (#F4F1EA) with no gradient, no cast shadow, no ground plane, no scenery, no text, no letters, no labels, no logo. The tower stands on its own round base about 2 metres across. Square image. This is a reference image for image-to-3D modelling, so keep the silhouette clear and every side that faces the viewer fully visible; glow is kept close to the object, no big light bloom or particles filling the background."

# Signature colour and job per tower (from the design doc), shared by every look.
declare -A ROLE
ROLE[drums]="Game tower, 'Drum Tower': fires a steady single-target shot on every kick and snare hit. Signature colour: ember orange-red glow. Base tier is SIMPLE: one big bass drum and one snare, about 2.5 metres tall overall."
ROLE[bass]="Game tower, 'Bass Tower': fires a heavy splash shockwave that slows enemies on each bass note. Signature colour: deep violet glow. Base tier is SIMPLE: one big speaker-like resonator and four thick bass strings, about 2.5 metres tall overall, low and heavy."
ROLE[guitar]="Game tower, 'Guitar Tower': fires a burst of bolts on every chord strum. Signature colour: electric gold-amber glow. Base tier is SIMPLE: one electric-guitar body standing upright, neck pointing up, about 3 metres tall overall."
ROLE[keys]="Game tower, 'Keys Tower': a support tower that pulses a buff aura to nearby towers on each chord. Signature colour: pale teal-cyan glow. Base tier is SIMPLE: one short curved keyboard of about two octaves of black and white keys, about 2.5 metres tall overall."
ROLE[synth]="Game tower, 'Synth Lead Tower': fires crowd-control waves that stun and knock enemies back on long held notes. Signature colour: bright magenta-pink glow. Base tier is SIMPLE: one compact synthesizer panel of knobs and a small keyboard with a single antenna-like oscillator crystal, about 2.5 metres tall overall."

# The four design families. Same letter = same family across all towers.
declare -A LOOK
LOOK[a]="Look A, 'rune shrine': the instrument is carved from and mounted on a squat pale grey rune-stone plinth with chamfered corners, brass fittings and trim, angular rune grooves glowing in the signature colour, like an ancient monument that plays music."
LOOK[b]="Look B, 'living instrument': the instrument itself is a cute living creature-like object, like an animated bell or lantern in a fantasy RPG: two round glowing eyes in the signature colour set into its body, a few small stubby brass feet it stands on, a little personality in its pose, but still clearly the instrument."
LOOK[c]="Look C, 'festival stage rig': the instrument sits on a small dark-timber stage platform with iron bolts, a little wooden speaker cabinet with a brass grille, a hanging iron lantern glowing in the signature colour, highland village carpentry meets a rock concert."
LOOK[d]="Look D, 'crystal resonator': the instrument parts float a little above a round pale rune-stone base, held in place by glowing crystal shards and thin rings of light in the signature colour, separate hovering pieces with small gaps between them (each piece will be animated separately in the game)."

# What each tower looks like in that family (kept short, the family text does the styling).
declare -A P
P[drums_a]="${ROLE[drums]} ${LOOK[a]} The bass drum lies on its side in a carved stone cradle with its brass-rimmed drum head facing forward, the snare on a short stone pillar beside it, a glowing rune circle painted on the bass drum head."
P[drums_b]="${ROLE[drums]} ${LOOK[b]} The bass drum is the body with the eyes on its shell above the drum head, the snare sits on its head like a little hat, two drumstick-shaped brass antennae on top."
P[drums_c]="${ROLE[drums]} ${LOOK[c]} A bass drum on its side and a snare on a short iron stand, on the timber platform, the drum head painted with a simple glowing rune circle."
P[drums_d]="${ROLE[drums]} ${LOOK[d]} A bass drum hovers on its side above the base with a snare hovering above it, a pair of drumsticks floating crossed above the snare."
P[bass_a]="${ROLE[bass]} ${LOOK[a]} A heavy stone slab carved like a giant bass guitar body lying back at an angle, a big round brass speaker cone set into the stone front, four thick strings running up a short stone neck."
P[bass_b]="${ROLE[bass]} ${LOOK[b]} A squat round speaker-cabinet creature with a big brass-rimmed speaker cone as its mouth, the eyes above it, a short bass-guitar neck with four thick strings sticking up from its back like a tail."
P[bass_c]="${ROLE[bass]} ${LOOK[c]} A big timber bass speaker cabinet with one huge brass-grilled speaker cone, an upright bass-guitar neck with four thick strings bolted to its side."
P[bass_d]="${ROLE[bass]} ${LOOK[d]} A large round brass speaker cone hovers facing forward above the base, with four thick glowing strings stretched between two floating stone bridge pieces in front of it."
P[guitar_a]="${ROLE[guitar]} ${LOOK[a]} A stone-and-brass electric guitar standing upright, its body sunk into a carved stone plinth, glowing rune pickups, the headstock carved with angular rune notches."
P[guitar_b]="${ROLE[guitar]} ${LOOK[b]} An electric guitar body creature standing upright on stubby feet, the eyes on the body between the pickups, the headstock tuning pegs like a little crown."
P[guitar_c]="${ROLE[guitar]} ${LOOK[c]} An electric guitar standing upright in an iron guitar stand on the timber platform, plugged by a thick cable into a small timber amp with a brass grille."
P[guitar_d]="${ROLE[guitar]} ${LOOK[d]} An electric guitar hovers upright above the base, its body and neck as two separate floating pieces with a small gap, six glowing strings bridging the gap, a guitar pick shaped crystal floating in front."
P[keys_a]="${ROLE[keys]} ${LOOK[a]} A curved stone keyboard desk like an old church organ console, the keys ivory and dark stone, two short brass organ pipes rising behind it."
P[keys_b]="${ROLE[keys]} ${LOOK[b]} A small upright piano creature, its lid open like a mouth showing the keys as teeth, the eyes on its front panel, standing on little brass caster feet."
P[keys_c]="${ROLE[keys]} ${LOOK[c]} A keyboard on an X-shaped iron stand on the timber platform, a small timber speaker cabinet beside it, a hanging lantern above."
P[keys_d]="${ROLE[keys]} ${LOOK[d]} A curved row of separate floating piano keys hovers in an arc above the base like a crescent, each key a separate piece with small gaps, a glowing teal ring of light under them."
P[synth_a]="${ROLE[synth]} ${LOOK[a]} A slanted stone console with glowing magenta knobs and a short keyboard, a tall pointed oscillator crystal rising from the back of the stone."
P[synth_b]="${ROLE[synth]} ${LOOK[b]} A boxy synthesizer creature with its keyboard as a grinning mouth, the eyes on the knob panel above, the oscillator crystal on its head like an antenna."
P[synth_c]="${ROLE[synth]} ${LOOK[c]} A synthesizer on a slanted iron stand on the timber platform, patch cables looping to a small speaker cabinet, the oscillator crystal on a short iron mast."
P[synth_d]="${ROLE[synth]} ${LOOK[d]} A synthesizer panel hovers tilted above the base, its keyboard as a separate floating piece in front, the oscillator crystal spinning slowly above with small orbiting light rings."

# Upgrade tiers: additive only. Tier 3 is the maxed tower.
KEEP="This is an UPGRADE of the tower in the attached reference image. Keep every existing part exactly the same: same base, same shapes, same colours, same materials, same line style, same camera angle, same position in the frame. Only ADD the new parts described, attached to or around the existing tower, so it reads as the same tower grown bigger and fancier. The glow is a little brighter than in the reference."
declare -A T
T[drums_1]="Tier 1 upgrade, a clearly visible change: add two big brass crash cymbals on tall curved stands rising on the left and right, and a floor tom drum on each side of the bass drum. The tower is noticeably wider than before."
T[drums_2]="Tier 2 upgrade, a clearly visible change: add a second, matching bass drum beside the first (a double kick), a tall dark-iron drum rack arching over the top holding three small toms, and a ring of glowing ember-orange rune stones floating around the base. Noticeably taller and wider than before."
T[drums_3]="Tier 3 upgrade, the maxed tower, dramatically bigger: the whole kit stands on a raised round war-drum platform made of one giant drum, a huge brass gong hangs in a tall iron frame behind it, and a crown of floating glowing cymbals and ember shockwave rings circles the top. Clearly the biggest, most imposing drum tower, about 1.6 times as tall as the base tower."
T[bass_1]="Tier 1 upgrade, a clearly visible change: add two big brass-rimmed side speaker pods bolted onto the left and right of the body like shoulders, each with its own glowing violet cone, and a tall brass tuning-peg crest on the headstock. The tower is noticeably wider than before."
T[bass_2]="Tier 2 upgrade, a clearly visible change: add a large upright brass horn (like a tuba bell) rising from the back and curving forward over the top, a heavy dark-iron armour plate band wrapped around the body, and a ring of six small floating violet speaker cones circling the tower at mid height. Noticeably taller and wider than before."
T[bass_3]="Tier 3 upgrade, the maxed tower, dramatically bigger: the tower stands on a huge stacked speaker throne of two big timber-and-brass cabinets full of glowing violet cones, two curving brass horns rising like a crown, and thick violet shockwave rings pulsing outward around it. Clearly the biggest, most imposing bass tower, about 1.6 times as tall as the base tower."
T[guitar_1]="Tier 1 upgrade, a clearly visible change: add a chunky brass-and-timber guitar amp beside it with a glowing gold grille, and two big glowing gold pick-shaped crystals floating on either side of the neck. The tower is noticeably wider than before."
T[guitar_2]="Tier 2 upgrade, a clearly visible change: make it a double-neck guitar by adding a second full neck and headstock beside the first, add a tall amp stack of two cabinets behind it, and crackling golden lightning arcs between the two headstocks. Noticeably taller and wider than before."
T[guitar_3]="Tier 3 upgrade, the maxed tower, dramatically bigger: the guitar stands on a raised stage riser in front of a towering wall of four stacked amps, a pair of brass flame-cannon pillars on each side, and a large floating golden lightning halo above the headstocks. Clearly the biggest, most imposing guitar tower, about 1.6 times as tall as the base tower."
T[keys_1]="Tier 1 upgrade, a clearly visible change: add a second keyboard tier stacked above the first and a pair of short brass organ pipes rising on each side. The tower is noticeably taller than before."
T[keys_2]="Tier 2 upgrade, a clearly visible change: add a full row of tall brass organ pipes rising behind it, a pair of brass bell-shaped speaker horns on the sides, and a glowing teal rune ring floating around the base. Noticeably taller and wider than before."
T[keys_3]="Tier 3 upgrade, the maxed tower, dramatically bigger: add a towering cathedral fan of brass organ pipes behind it reaching high above, a third keyboard tier, stained-glass-like teal crystal panels between the pipes, and a large floating teal halo ring above. Clearly the biggest, most imposing keys tower, about 1.6 times as tall as the base tower."
T[synth_1]="Tier 1 upgrade, a clearly visible change: add a second, taller oscillator crystal beside the first and a big round brass speaker dish on each side of the panel. The tower is noticeably wider than before."
T[synth_2]="Tier 2 upgrade, a clearly visible change: add a tall modular rack of patch-cable panels on each side joined by looping glowing magenta cables, and a ring of small magenta crystals floating around the base. Noticeably taller and wider than before."
T[synth_3]="Tier 3 upgrade, the maxed tower, dramatically bigger: the tower stands on a raised round console platform, a tall triple oscillator crystal array rises above it on a brass mast with large orbiting magenta light rings, and a second keyboard wraps around the front. Clearly the biggest, most imposing synth tower, about 1.6 times as tall as the base tower."

TOWERS=(drums bass guitar keys synth)
LOOKS=(a b c d)

gen() {   # gen <id> <prompt> [reference image]
  local id="$1" prompt="$2" ref="$3" imgargs=()
  [ -n "$ref" ] && imgargs=(--image "$ref")
  printf 'Generate exactly one image with your image generation tool, then stop. Do not reply with text.\n\n%s\n\n%s\n\n%s\n' "$prompt" "$STYLE" "$COMP" | \
  codex exec --json --ephemeral --skip-git-repo-check --ignore-rules -C "$S/codexwork" -s read-only \
    -c 'forced_login_method="chatgpt"' -c 'mcp_servers={}' -c 'web_search="disabled"' -c project_doc_max_bytes=0 \
    -c skills.include_instructions=false -c skills.bundled.enabled=false \
    --disable shell_tool --disable view_image --disable multi_agent --disable multi_agent_v2 \
    --disable apps --disable plugins --disable goals --disable tool_suggest \
    "${imgargs[@]}" --enable image_generation - > "$S/towers/$id.jsonl" 2> "$S/towers/$id.err"
  local thread f
  thread=$(grep -o '"thread_id":"[^"]*"' "$S/towers/$id.jsonl" | head -1 | cut -d'"' -f4)
  f=$(ls -t "$HOME/.codex/generated_images/$thread/"*.png 2>/dev/null | head -1)
  if [ -n "$thread" ] && [ -n "$f" ]; then cp "$f" "$OUT/$id.png"; echo "$id ok"; else echo "$id FAILED (see $S/towers/$id.err)"; return 1; fi
}

if [ "$1" = tiers ]; then
  tw="$2"; lk="${3:-a}"
  [ -z "$tw" ] && { echo "usage: $0 tiers <tower|all> <look a-d>"; exit 1; }
  list=("$tw"); [ "$tw" = all ] && list=("${TOWERS[@]}")
  for t in "${list[@]}"; do
    (
      prev="$OUT/${t}_${lk}.png"
      [ -f "$prev" ] || { echo "${t}_${lk}.png missing, generate the base look first"; exit 1; }
      for n in 1 2 3; do
        id="${t}_${lk}_t$n"
        if [ ! -f "$OUT/$id.png" ]; then
          echo "== $id"
          gen "$id" "$KEEP ${T[${t}_$n]} The tower: ${P[${t}_${lk}]}" "$prev" || exit 1
        else echo "$id already there, skipping"; fi
        prev="$OUT/$id.png"
      done
    ) &
  done
  wait; echo done; exit 0
fi

ids=("$@"); [ ${#ids[@]} -eq 0 ] && ids=(drums)
[ "${ids[0]}" = base ] && { ids=(); for t in "${TOWERS[@]}"; do for l in "${LOOKS[@]}"; do ids+=("${t}_$l"); done; done; }
case "${ids[0]}" in drums|bass|guitar|keys|synth) t="${ids[0]}"; ids=(); for l in "${LOOKS[@]}"; do ids+=("${t}_$l"); done;; esac
for id in "${ids[@]}"; do
  if [ -f "$OUT/$id.png" ]; then echo "$id already there, skipping"; continue; fi
  if [ -z "${P[$id]}" ]; then echo "$id: no prompt defined"; continue; fi
  echo "== $id"
  gen "$id" "${P[$id]}" &
  # a few at a time, so the ChatGPT image quota is not hammered
  while [ "$(jobs -rp | wc -l)" -ge 4 ]; do sleep 2; done
done
wait
echo done
