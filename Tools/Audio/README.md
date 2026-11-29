# Recording instrument samples (FM-1)

The game sequences one-shot samples itself, so each instrument needs only a few short recordings. Until a sample
exists, `PlaceholderSynth` makes a stand-in voice, so recordings can arrive one at a time.

## Where they go

`Assets/MusicTowers/Resources/Samples/<Instrument>/<sample>.wav`, named exactly as in `Design/Instruments.json`:

| Instrument | Samples | Record at (`rootMidi`) |
|---|---|---|
| Drums | `kick`, `snare`, `hat`, `tom`, `crash` | any pitch (not shifted) |
| Bass | `bass` | E2 (MIDI 40) |
| Guitar | `guitar` | E3 (MIDI 52) |
| Keys | `keys` | E4 (MIDI 64) |
| Synth | `lead` | E4 (MIDI 64) |

Recording at a different note is fine: change that sample's `rootMidi` to match. Unity picks the file up by name
(wav, ogg or aiff), no other step.

## How to record

- Mono, 48 kHz, 16- or 24-bit wav. Trim silence at the start so the attack is on sample 0 (the game schedules
  notes sample-accurately; leading silence shows up as lateness).
- Drums: one hit each, let it ring out, about 0.3-1.5 s.
- Pitched instruments: one sustained note of about 2-3 s with a natural decay. The game cuts the note at the end
  of its hold, so a longer recording only means longer possible holds.
- Normalise to about -1 dBFS peak. Relative instrument levels live in `Instruments.json` (`volume`).
- Commit wav files from the PC: `*.wav` is in Git LFS and cloud sessions can't push LFS.

The pitch shift is plain resampling (2^(n/12) playback rate), so keep notes within about an octave of the
recording. If a range sounds thin, record a second sample (`bass_hi`, rootMidi 52) and point lanes at it.
