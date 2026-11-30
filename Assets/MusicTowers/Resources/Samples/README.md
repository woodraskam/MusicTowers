# Instrument samples

Put recordings here as `<Instrument>/<sample>.wav` (for example `Drums/kick.wav`, `Bass/bass.wav`), named as in
`Design/Instruments.json`. Anything missing plays a synthesised placeholder. See `Tools/Audio/README.md`.

## Current recordings

First set, recorded from the FM-1 (SLOOP 2.8.5) over its USB audio, mono 48 kHz 24-bit, attack on sample 0, peak -1 dBFS.

| Sample | SLOOP sound | Note |
|---|---|---|
| `Drums/kick` | drum kit, kick (GM 36) | |
| `Drums/snare` | drum kit, snare (GM 38) | |
| `Drums/hat` | drum kit, closed hat (GM 42) | |
| `Drums/tom` | drum kit, low tom (GM 43) | |
| `Drums/crash` | drum kit, crash (GM 49) | |
| `Bass/bass` | DIGITAL / BASS GTR | E2 (40) |
| `Guitar/guitar` | PHYS / STEEL GTR | E3 (52) |
| `Keys/keys` | DIGITAL / RHODES | E4 (64) |
| `Synth/lead` | ANALOG / FAT LEAD | E4 (64) |

Second set, from the full FM-1 library (same processing):

| Sample | SLOOP sound | Note |
|---|---|---|
| `Drums/clap`, `rim`, `shaker`, `ride`, `cowbell` | drum kit, GM 39 / 37 / 70 / 51 / 56 | |
| `Bass/bass_synth` | ANALOG / MONO BASS | E2 (40) |
| `Bass/bass_pluck` | PHYS / PLUCK BASS | E2 (40) |
| `Guitar/guitar_clean` | PHYS / NYLON GTR | E3 (52) |
| `Guitar/guitar_lead` | TRIO / SYNC LEAD | E3 (52) |
| `Keys/organ` | WHEEL / ROCK ORGAN | E4 (64) |
| `Keys/epiano` | FM6 / TINE EP | E4 (64) |
| `Keys/bells` | FM6 / GLASS BELL | E4 (64) |
| `Synth/pad` | ANALOG / WARM PAD | E4 (64) |

Third set, named for the larger segment library (same processing). Where the FM-1 has no real match, the last column says what stands in.

| Sample | SLOOP sound | Note | Match |
|---|---|---|---|
| `Drums/kick_808` | ANALOG / 808 BOOM at E2 |  |  |
| `Drums/snare_brush` | drum kit snare 2, soft hit |  | no brush kit on the FM-1: closest is a soft snare 2 |
| `Drums/hat_open` | drum kit open hat (GM 46) |  |  |
| `Drums/tambourine` | drum kit shaker, soft hit |  | no tambourine on the FM-1: a soft shaker stands in |
| `Drums/conga` | drum kit conga (GM 63) |  |  |
| `Drums/bongo` | PHYS / HAND DRUM at E4 |  | no bongo preset: a high hand drum |
| `Drums/clave` | PHYS / WOOD BLOCK at E4 |  | no clave preset: a wood block |
| `Drums/splash` | drum kit crash, soft hit |  | no splash cymbal: a soft crash |
| `Bass/bass_fretless` | FM6 / ROUND BASS | E2 (40) | no fretless preset: the smoothest round bass |
| `Bass/bass_fm` | DIGITAL / FM BASS | E2 (40) |  |
| `Bass/bass_acid` | ANALOG / ACID 303 | E2 (40) |  |
| `Guitar/guitar_muted` | PHYS / MUTED GTR | E3 (52) |  |
| `Guitar/guitar_12string` | PHYS / STEEL GTR, E3 plus E4 octave at -6 dB | E3 (52) | no 12-string preset: steel guitar doubled an octave up |
| `Guitar/guitar_fuzz` | PHYS / STEEL GTR through tanh drive | E3 (52) | no distorted guitar preset: steel guitar with fuzz added after recording |
| `Keys/piano` | SAMPLE / GRAND PNO | E4 (64) |  |
| `Keys/clav` | DIGITAL / CLAV | E4 (64) |  |
| `Keys/harpsichord` | DIGITAL / HARP | E4 (64) | no harpsichord preset: the bright plucked FM harp |
| `Keys/vibes` | SAMPLE / VIBES | E4 (64) |  |
| `Keys/marimba` | DIGITAL / MARIMBA | E4 (64) |  |
| `Synth/lead_saw` | ANALOG / SUPERSAW | E4 (64) |  |
| `Synth/arp_pluck` | ANALOG / TRAP PLUCK | E4 (64) |  |
| `Synth/choir` | VOICE / CHOIR AAH | E4 (64) |  |
