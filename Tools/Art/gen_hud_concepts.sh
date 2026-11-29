#!/bin/bash
# Mockup concepts for the Music Towers main gameplay HUD, made with Codex on the current user's ChatGPT login
# (same flags as gen_tower_concepts.sh, never a paid image API). One full 16:9 gameplay screenshot mockup per
# image. Style reference: the Secret of Woodana title screen (style only), towers: family B "living instrument".
# Output: Design/Art/HUD/hud_<id>.png
#     bash gen_hud_concepts.sh            # all directions
#     bash gen_hud_concepts.sh rune vinyl # single ids
# Existing images are skipped, so delete one to regenerate it.
# WOODANA_TITLE can point at another style reference (defaults to the Woodana title capture next door).
S="${TMPDIR:-/tmp}/musictowers-codex"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="$ROOT/Design/Art/HUD"
TITLE_REF="${WOODANA_TITLE:-$ROOT/../SecretOfWoodana/Captures/title_ui/01_title.png}"
TOWER_REF="$ROOT/Design/Art/Towers/sheets/family_b.jpg"
mkdir -p "$S/codexwork" "$S/hud" "$OUT"
unset OPENAI_API_KEY OPENAI_BASE_URL CODEX_API_KEY CODEX_ACCESS_TOKEN

STYLE="Style: the same look as the FIRST attached image (a bright mystical fantasy anime title screen): anime cel-shaded art, clean dark ink outlines, flat two-tone cel shading, saturated but readable colours, ornate gold-and-rune fantasy UI trim with glowing angular geometric runes. Use that image for STYLE ONLY: no characters from it, no logo, no title text from it. The towers must look like the SECOND attached image: cute 'living instrument' creature towers with two round glowing eyes and stubby brass feet on round rune-stone bases (a drum creature with ember orange glow, a speaker-cabinet bass creature with violet glow, an electric-guitar creature with gold-amber glow, a little piano creature with teal glow, a boxy synth creature with magenta glow)."

SCENE="Content: a single in-game screenshot mockup of a tower defence game called Music Towers, 16:9 widescreen landscape, 1920x1080 feel. The game world fills the screen, seen from a fixed high three-quarter top-down camera (about 50 degrees down): a moonlit forest concert meadow with a winding glowing dirt path that enemies march along (small cute-grim shadowy noise-goblin creatures), four or five instrument creature towers placed beside the path firing coloured sound-wave shots, and near the path's end a mosh-pit crowd of tiny cheering fans in front of a small stage. The HUD is laid over it and must clearly show ALL of these, each easy to find:
1) Groove currency: a counter with a music-note coin icon, e.g. 'GROOVE 340'.
2) Health as the crowd: a 'FANS' meter showing how many fans are left in the mosh pit, e.g. little fan head icons or a crowd bar reading '18 / 20'.
3) Wave counter: 'WAVE 3 / 8' with a small next-wave button.
4) The beat track bar along the WHOLE bottom edge of the screen: one thin horizontal lane per tower type (drums, bass, guitar, keys), each lane in that tower's glow colour, with note markers scrolling toward a glowing vertical 'now' playhead line, showing each tower's upcoming hits like a rhythm game.
5) A tower build palette: five tower slot buttons with small portraits of the creature towers (drums, bass, guitar, keys) and a fifth LOCKED synth slot shown greyed out with a padlock, each with a small Groove price.
6) An open upgrade panel beside one selected tower (a selection ring on it): a title like 'UPGRADE: GUITAR  TIER 2', exactly three combo choice cards side by side (e.g. 'POWER CHORDS', 'ARPEGGIO', 'HARMONY'), each with a tiny icon and a mini waveform, a highlighted card with a 'PREVIEW' speaker button playing, and two big buttons 'ACCEPT' and 'CANCEL' with the price.
Keep the HUD clean and readable at a glance: text short, large and spelled correctly, the gameplay area in the middle mostly unobstructed."

declare -A P
P[rune]="HUD direction 'Carved rune frame': every HUD panel is carved dark-stained timber with pale rune-stone inlays and warm brass corner fittings, glowing angular runes along the edges, parchment-coloured labels; the beat track is a long carved wooden fretboard-like plank with brass frets as beat lines; the upgrade panel is a carved wooden shrine board with three rune-stone tablets as the combo cards. Feels like an ancient enchanted songbook, the closest to the Woodana title UI."
P[desk]="HUD direction 'Stage mixing desk': the HUD is a fantasy concert mixing console: the bottom of the screen is a chunky brass-and-timber mixing desk whose channel strips are the tower lanes of the beat track, with faders, knobs and VU meters; the build palette is a row of chunky illuminated desk buttons; Groove shows on a nixie-tube style counter; the fans meter is a VU meter; the upgrade panel looks like a rack-mounted effects unit with three patch slots as the combo cards and big lit ACCEPT and CANCEL push buttons. Warm stage lights, gig poster energy."
P[neon]="HUD direction 'Minimal neon overlay': almost no frames: thin glowing neon lines and translucent dark glass panels with rounded corners, each element tinted in the tower glow colours, generous empty space, small clean icons, the beat track a slim translucent strip of glowing lanes with dots for notes; the upgrade panel is a compact floating glass card anchored to the tower with a thin leader line, three slim combo cards in it. Modern, sleek, the game world takes centre stage; keep the anime fantasy rune touches only in small accent icons."
P[vinyl]="HUD direction 'Vinyl record player': the HUD is built from turntable and record parts: the wave counter is a spinning vinyl record in a top corner with the wave number on its label and 8 groove rings for the 8 waves, a brass tonearm pointing at the current wave; Groove is a gold record medallion; the fans meter is a ticket-stub strip; the build palette is a row of record sleeves with the creature towers printed on them (the synth sleeve still sealed in plastic with a padlock sticker); the beat track runs along the bottom like the edge of a record platter with lanes; the upgrade panel is a fanned-out set of three record sleeves as the combo cards with a little needle for PREVIEW. Retro record shop meets fantasy."

COMP="Composition: one finished, polished game screenshot mockup, landscape 16:9, no device frame, no annotations or callout arrows, no watermark."

gen() {   # gen <id> <prompt>
  local id="$1" prompt="$2"
  printf 'Generate exactly one image with your image generation tool, then stop. Do not reply with text.\n\n%s\n\n%s\n\n%s\n\n%s\n' "$prompt" "$SCENE" "$STYLE" "$COMP" | \
  codex exec --json --ephemeral --skip-git-repo-check --ignore-rules -C "$S/codexwork" -s read-only \
    -c 'forced_login_method="chatgpt"' -c 'mcp_servers={}' -c 'web_search="disabled"' -c project_doc_max_bytes=0 \
    -c skills.include_instructions=false -c skills.bundled.enabled=false \
    --disable shell_tool --disable view_image --disable multi_agent --disable multi_agent_v2 \
    --disable apps --disable plugins --disable goals --disable tool_suggest \
    --image "$TITLE_REF" --image "$TOWER_REF" --enable image_generation - > "$S/hud/$id.jsonl" 2> "$S/hud/$id.err"
  local thread f
  thread=$(grep -o '"thread_id":"[^"]*"' "$S/hud/$id.jsonl" | head -1 | cut -d'"' -f4)
  f=$(ls -t "$HOME/.codex/generated_images/$thread/"*.png 2>/dev/null | head -1)
  if [ -n "$thread" ] && [ -n "$f" ]; then cp "$f" "$OUT/hud_$id.png"; echo "$id ok"; else echo "$id FAILED (see $S/hud/$id.err)"; return 1; fi
}

# Parts kit for the picked direction (Mark picked 'rune'): sheets of separate UI pieces in the exact style of the
# picked mockup, for slicing into Unity sprites.   bash gen_hud_concepts.sh kit [frames buttons icons]
KITSTYLE="Match EXACTLY the HUD art style of the attached reference image (a game HUD mockup in the 'carved rune frame' style: dark-stained carved timber panels, pale rune-stone inlays, warm brass corner fittings and rivets, glowing angular gold runes, parchment labels, anime cel-shaded with clean dark ink outlines). Same materials, colours, line weight and lighting as the reference. Do not draw the game world or any scenery."
KITCOMP="Composition: a game UI asset sheet, landscape 16:9, every piece separate with generous empty space between pieces so each can be cut out, laid out in a tidy grid, flat front-on view (not perspective), on a plain flat solid mid grey background (#808080) with no gradient, no shadows on the background, no labels or captions outside the pieces, no watermark."
declare -A K
K[frames]="UI kit sheet 1, EMPTY panel frames with no text and no content inside, designed for 9-slice scaling (plain repeatable straight edges, all ornament in the corners and at the centre of the top edge): a long thin top-bar plaque for a currency counter, a wide top-centre plaque with a meter slot, a tall narrow vertical side panel for a build palette, a large square-ish upgrade panel with a carved crest at the top centre, a very wide short bottom panel for a rhythm beat track, a small square slot frame for a tower portrait, a parchment card frame for a choice card, and an empty long meter bar (frame only) plus a separate teal glowing fill bar."
K[buttons]="UI kit sheet 2, buttons with NO text on them (blank faces so text can be added in game), each shown in four states in a row: normal, hover (brighter gold glow), pressed (darker, inset), disabled (greyed, desaturated). Buttons: a wide green 'accept' button, a wide red 'cancel' button, a gold 'next wave' button with a double-arrow chevron, a small round brass speaker 'preview' button, a square tower slot button, and a carved parchment choice card in normal, selected (glowing gold border) and disabled states."
K[icons]="UI kit sheet 3, separate icons, each about the same size, no text: a gold music-note Groove coin, a small group of three cheering fan heads (cute anime chibi faces), a crowd fan single head, a wave banner icon, a brass padlock, a speaker icon with sound waves, lightning chord icon, arpeggio note-steps icon, harmony stacked notes icon, a drum note marker (orange round gem), a bass note marker (violet diamond gem), a guitar note marker (gold diamond gem), a keys note marker (teal music note), a synth note marker (magenta star gem), a glowing gold vertical playhead line with diamond ends, and a glowing selection ring for under a tower seen from above at an angle."

if [ "$1" = kit ]; then
  shift; ids=("$@"); [ ${#ids[@]} -eq 0 ] && ids=(frames buttons icons)
  mkdir -p "$OUT/kit"; REF="$OUT/hud_rune.png"
  for id in "${ids[@]}"; do
    [ -f "$OUT/kit/$id.png" ] && { echo "$id already there, skipping"; continue; }
    echo "== kit $id"
    (
      printf 'Generate exactly one image with your image generation tool, then stop. Do not reply with text.\n\n%s\n\n%s\n\n%s\n' "${K[$id]}" "$KITSTYLE" "$KITCOMP" | \
      codex exec --json --ephemeral --skip-git-repo-check --ignore-rules -C "$S/codexwork" -s read-only \
        -c 'forced_login_method="chatgpt"' -c 'mcp_servers={}' -c 'web_search="disabled"' -c project_doc_max_bytes=0 \
        -c skills.include_instructions=false -c skills.bundled.enabled=false \
        --disable shell_tool --disable view_image --disable multi_agent --disable multi_agent_v2 \
        --disable apps --disable plugins --disable goals --disable tool_suggest \
        --image "$REF" --enable image_generation - > "$S/hud/kit_$id.jsonl" 2> "$S/hud/kit_$id.err"
      thread=$(grep -o '"thread_id":"[^"]*"' "$S/hud/kit_$id.jsonl" | head -1 | cut -d'"' -f4)
      f=$(ls -t "$HOME/.codex/generated_images/$thread/"*.png 2>/dev/null | head -1)
      if [ -n "$thread" ] && [ -n "$f" ]; then cp "$f" "$OUT/kit/$id.png"; echo "kit $id ok"; else echo "kit $id FAILED (see $S/hud/kit_$id.err)"; fi
    ) &
  done
  wait; echo done; exit 0
fi

[ -f "$TITLE_REF" ] || { echo "style reference missing: $TITLE_REF (set WOODANA_TITLE)"; exit 1; }
ids=("$@"); [ ${#ids[@]} -eq 0 ] && ids=(rune desk neon vinyl)
for id in "${ids[@]}"; do
  if [ -f "$OUT/hud_$id.png" ]; then echo "$id already there, skipping"; continue; fi
  [ -z "${P[$id]}" ] && { echo "$id: no prompt defined"; continue; }
  echo "== $id"
  gen "$id" "${P[$id]}" &
  while [ "$(jobs -rp | wc -l)" -ge 4 ]; do sleep 2; done
done
wait
echo done
