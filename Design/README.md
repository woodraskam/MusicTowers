# Design data

JSON here is the source of truth for levels and music. In the editor the game reads these files directly (save,
press Play); player builds get a copy in StreamingAssets made just before the build. Check edits with
`python3 Tools/Design/validate_design.py` (add `--print` to list every lane).

| File | What |
|---|---|
| `Instruments.json` | Each instrument's samples, whether it is pitched, and its register |
| `Segments/<world>.segments.json` | Every segment a tower can play in that world |
| `Levels/<id>.level.json` | Tempo, key, path, pads, waves, money and lives for one level |
| `Enemies.json` | Enemy stats, which Woodana art each one uses and how tall it is drawn (`height` in metres, then `scale`) |
| `Art/` | Concept images from `Tools/Art/` (LFS) |

## Time

Everything is on a grid of 16th notes: 4 steps per beat, 16 per bar, at the level's fixed `bpm`. Waves start on
bar lines. The song starts at step 0 and loops every placed segment from there, so all loops stay aligned.

## Segments

```json
{
  "id": "drums_backbeat", "name": "Backbeat", "instrument": "Drums", "bars": 1, "cost": 100,
  "tiers": [
    { "lanes": [ { "sample": "kick", "steps": "x... .... x... ...." },
                 { "sample": "snare", "steps": ".... X... .... X..." } ] },
    { "cost": 80,  "lanes": [ { "sample": "hat", "steps": "x.x. x.x. x.x. x.x.", "velocity": 0.45 } ] },
    { "cost": 140, "lanes": [ ... ] }
  ]
}
```

- `steps` is one character per 16th, a whole number of bars (1, 2 or 4). Spaces and `|` are ignored, so group by
  beat and bar. A shorter lane repeats: a one-bar hat lane under a four-bar fill plays four times. The loop is as long
  as its longest lane (at most four bars).
  `x` hit, `X` accent (louder, and towers hit harder), `-` hold the previous note, `.` rest.
- **Upgrade tiers offer combos.** Tier 1 has `lanes`. Tiers 2 and 3 have `options`, or name a shared `pool` from the
  file's `pools` list (`drums_t2`, `bass_t3`, ...). Each upgrade shows three combos drawn at random from the list, the
  player previews them in the live mix and picks one. Picks are stored per tier, so tier 3 plays on top of the tier 2
  combo. Pools hold six or seven combos per instrument and tier.
- **Building offers three segments.** A new tower of an instrument offers three segments drawn at random from the
  library, redrawn after each one is placed, so every band comes out different.
- **Tiers are cumulative.** Tier 2 plays tier 1's lanes plus its own, so an upgrade only ever adds notes. Tier 1's
  price is the segment's `cost`; each later tier has its own `cost`. Three tiers per segment.
- **`"chords": true` segments follow the chord progression.** The level lists `progressions` (four chords, one per
  bar, as scale degrees: 0 i, 2 III, 3 iv, 4 v, 5 VI, 6 VII) and each play picks one at random. In a chord segment a
  lane's `degree` counts from the current bar's chord root, so `degree` 0/2/4 is that chord's triad and the line moves
  with the progression. VI and VII sit just below the key root, III and iv just above. Drums ignore it.
- **Pitched lanes use scale degrees**, never note names: `degree` 0 is the key root, 2 the third, 4 the fifth,
  7 the octave, -1 the step below the root. `octave` adds whole octaves. The level's `key` and `scale` turn
  degrees into notes, so every segment is in key in every level. A power chord is three lanes with the same steps
  at degrees 0, 4 and 7.
- A **hit** is everything on one step. A tower fires once per hit: a three-note chord is one hit of three notes,
  which is what makes guitar burst (one target per note) and keys give the bigger buff.
- `velocity` (0-1) scales loudness, default 0.8.
- `instrument` is `Drums`, `Bass`, `Guitar`, `Keys` or `Synth` (open from the start in rock_01; `synthUnlockWave` can lock it until a wave).

## Instruments

`pitched: false` (drums) plays samples at their recorded pitch and ignores degrees. For pitched instruments,
`octave` is where degree 0 lands (bass 2 puts an E-minor root on E2, MIDI 40), and each sample's `rootMidi` is the
note it was recorded at; the game pitch-shifts from there. `placeholder` is the synthesised voice used until a
recording exists in `Assets/MusicTowers/Resources/Samples/<Instrument>/<sample>`.

## Levels

| field | meaning |
|---|---|
| `bpm`, `key`, `scale` | Fixed tempo and key for the whole level. Scales: major, minor, dorian, mixolydian, minor/major pentatonic |
| `segments` | Which `Segments/<name>.segments.json` the level offers |
| `startGroove` | Groove (in-level money) at the start; kills pay more |
| `healthPerWave` | Enemy health grows by this fraction each wave |
| `synthUnlockWave` | The synth tower unlocks after this many waves are cleared (0 from the start, -1 never) |
| `progressions` | Chord loops `{ name, chords }` the song can use; one is picked at random each play (`-seed N` repeats a play) |
| `groovePerBar`, `groovePerTowerBar` | Groove paid on every bar line while the song plays, plus this much per tower, so building never stalls |
| `fans`, `fansHard` | Lives: fans in the mosh pit on Normal and Hard |
| `breakBars` | Bars of build break before wave 1 and between waves. The player can start the next wave early |
| `swapFee` | Groove to swap a tower's segment (build breaks only; the tier is kept) |
| `path` | Waypoints as flat `[x0, z0, x1, z1, ...]` in metres on the ground; the mosh pit sits past the last one |
| `pads` | Tower spots `{x, z}`; `speaker: true` puts a speaker stone beside it (+15% for now, harmony bonus later) |
| `waves` | 8 to 16 waves (rock_01 has 10), each `{bars, spawns}`; a spawn is `{enemy, count, bar, every}`: the first at `bar` (0-based in the wave), then one every `every` 16ths. Spawns past the wave's end are dropped |

Pads must sit at least 1.8 m from the path's centre line (the path is 2 m wide); the validator checks it.

## Enemies

`role` is `swarm`, `tank`, `dodger` or `boss`. `art` names a Woodana enemy imported into
`Resources/Enemies/` (placeholder shape until then); `scale` resizes it (the boss is a 2.2x Runestone Ram).
`speed` is m/s along the path, `leak` is fans scared off at the end, `reward` is Groove per kill.
`dodgesOffbeats: true` makes the enemy untouchable on the "and" of each beat (8th-note off-beats), so towers
whose notes land on the beat are the ones that hit it.
