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
