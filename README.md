# Music Towers

A 3D tower defence where every tower is a track in the stage song. Drums, bass, guitar and keys towers each play
a looping segment, and they fire only on their own notes. Upgrades add notes to the segment, so the defence and
the song fill out together. Built in Unity 6 (6000.5.9f1) with URP 17.5 and the Secret of Woodana toon shaders.

## Develop

Open the folder in Unity Hub with **Unity 6000.5.9f1**. Install Git LFS once (`git lfs install`) before cloning:
models, textures, audio and fonts are stored in LFS (see `.gitattributes`).

Open `Assets/Scenes/Prototype.unity` and press Play. The scene holds a single `PrototypeBootstrap`, which builds the
whole level from `Design/Levels/rock_01.level.json`: path, pads, speaker stones, mosh pit, camera and HUD.

- Click a pad to place a tower. It joins the song on the next beat.
- Click a tower (or its pad) to upgrade it. Each upgrade offers three combos to add to the tower's track: click one
  to hear it in the live mix from the next beat (sound only, it doesn't shoot yet), then **Accept** to buy it or
  **Cancel**. During a build break you can also swap the tower's segment.
- Scroll to zoom, Q/E to rotate a little, H to hide the help.

Until FM-1 samples are recorded, every instrument plays a small synthesised placeholder voice (see
`Tools/Audio/README.md`). Until the Woodana enemy art is imported, enemies are coloured shapes (see below).

### Tower art

The towers are the Meshy family B "living instrument" models (`Art/Models/Towers`, copied as FBX + base colour into
`Assets/MusicTowers/Towers/Models`). **Music Towers > Rebuild Tower Prefabs** (`TowerSetup`, the same pattern as
Woodana's "Rebuild &lt;Name&gt;" scripts) bakes each model into a mesh that stands on the pad facing the camera,
gives it a Woodana/Toon material and saves `Resources/Towers/<tower>_<base|t1|t2|t3>.prefab`, plus a review sheet at
`Design/Art/Towers/review/tower_prefabs_review.png`. `TowerArt` picks the model per tier: tier 1 shows the base
model, tier 2 the t1 model, tier 3 the maxed t3 model. Synth models are built too; the synth tower stays locked.

### HUD

The gameplay HUD is `RuneHud`, the "carved rune frame" direction (`Design/Art/HUD/hud_rune.png`; the other
directions are in `Design/Art/HUD/sheets`). It is drawn in IMGUI from kit pieces in `Resources/HUD`: concept and kit
sheets come from `Tools/Art/gen_hud_concepts.sh` (local Codex), and `python Tools/Art/cut_hud_kit.py` cuts the kit
sheets and the tower portraits into transparent PNGs (`HudTextureImport` keeps them unscaled and uncompressed).
Fonts are Cinzel and Nunito from Secret of Woodana (OFL). `PrototypeHud` stays only to show level load errors.

### Woodana enemy art

Enemies reuse Secret of Woodana's art only, with new path-following brains. With a SecretOfWoodana checkout next
to this one (`..\SecretOfWoodana`), run **Music Towers > Import Woodana Enemy Art (prototype three)**. It copies
Shardling, RunestoneRam and Hushbell into `Assets/MusicTowers/Enemies/`, strips Woodana's gameplay scripts and
saves art-only prefabs in `Assets/MusicTowers/Resources/Enemies/`. **Music Towers > Set SecretOfWoodana Folder...**
points it somewhere else. The copied meshes and textures are LFS files, so commit them from the PC.

### Autoplay smoke test

Start a player build with `-autoplay` (and optionally `-autoplay-shots <folder>`): `PrototypeAutopilot` places and
upgrades towers by itself, logs every wave to the player log, saves a few screenshots and quits when the level is won
or lost. Normal play is unaffected.

```
Builds\Windows\MusicTowers.exe -autoplay -autoplay-shots shots -logFile autoplay.log
```

## Layout

| Path | What |
|---|---|
| `Assets/MusicTowers/Scripts/Core/` | Engine-free beat core: keys and scales, the 16th-note `BeatClock`, `PatternCompiler` (segment + tier + key → notes), `WavePlan`. No `UnityEngine`, so it also runs under plain .NET |
| `Assets/MusicTowers/Scripts/Runtime/` | `Conductor` (dspTime scheduling), `SampleBank` + `PlaceholderSynth`, `Tower`, `Enemy`, `LevelRunner`, `MoshCrowd`, `PrototypeBootstrap`, `RuneHud` (the HUD), `PrototypeHud` |
| `Assets/MusicTowers/Editor/` | Woodana enemy importer, the build step that ships `Design/` in StreamingAssets |
| `Assets/MusicTowers/Resources/` | Shaders (Woodana/Toon, Woodana/Fx), recorded samples, imported enemy prefabs |
| `Assets/MusicTowers/Tests/EditMode/` | Unity Test Runner tests (beat core + the real design files) |
| `Design/` | Level, segment, instrument and enemy data (JSON). The source of truth; see `Design/README.md` |
| `Tools/Art/` | Art pipeline notes (Woodana's Codex → Meshy → Blender → Unity flow) |
| `Tools/Audio/` | How to record and name the FM-1 samples |
| `Tools/Design/validate_design.py` | Checks `Design/` |
| `Tools/CoreTests/` | Runs the beat core tests with `dotnet test`, no Unity needed |
| `Tools/Build/` | Local build and publish scripts (from Woodana) |

## How the beat system works

1. **Data.** A segment (`Design/Segments/*.segments.json`) is a loop of lanes on a 16th-note grid, written in
   scale degrees, with three cumulative tiers. `PatternCompiler` resolves it into the level's key, so any segment
   fits any level and nothing can clash.
2. **Clock.** `Conductor` starts the song at a `AudioSettings.dspTime` and counts 16ths at the level's fixed BPM.
   Every frame it schedules the next 120 ms of notes with `AudioSource.PlayScheduled` (sample-accurate, pitch
   shifted from each sample's root note).
3. **Fire.** For every hit it schedules, it queues the same `StepHit` for its tower. When dspTime reaches the
   hit, the tower fires: drums hit one enemy, bass splashes and slows, guitar chords burst at one target per
   note, keys buff nearby towers while the chord rings. Sound and gameplay come from one pattern, so they agree.
4. **Song structure.** Waves start on bar lines and last a fixed number of bars; build breaks are bars of the same
   loop. New towers, upgrades and swaps take over on the next beat (loops index the song step, so they stay in time).

## Tests

- In Unity: **Window > General > Test Runner > EditMode**.
- Without Unity: `dotnet test Tools/CoreTests` and `python3 Tools/Design/validate_design.py`. The **Checks**
  workflow runs both on pull requests that touch `Design/` or the core.

## CI

`.github/workflows/build.yml` is Secret of Woodana's build: Windows (and optionally macOS) players with
[game-ci/unity-builder](https://game.ci), only on `v*` tags or a manual run, on a self-hosted runner labelled
`unity`. Self-hosted runners belong to one repository on a personal account, so the home server's runner needs
registering for this repository too (Settings > Actions > Runners), and the repository needs the same three
secrets: `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`.

Local build: `Tools\Build\build-local.ps1`, or `BuildCommands.BuildWindows` in batch mode as in Woodana.
