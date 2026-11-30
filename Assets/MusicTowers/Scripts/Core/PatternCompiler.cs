using System;
using System.Collections.Generic;
using System.Text;

namespace MusicTowers
{
    /// <summary>One sound at one step: which sample, how far to pitch it, how loud and how long.</summary>
    public sealed class NoteEvent
    {
        public string Sample;
        /// <summary>Semitones to shift the recording (0 for drums). Pitch ratio = 2^(n/12).</summary>
        public int Semitones;
        /// <summary>The note played, or -1 for unpitched samples.</summary>
        public int Midi = -1;
        public float Velocity;
        public bool Accent;
        /// <summary>Length in 16ths: 1 plus the holds that follow it.</summary>
        public int DurationSteps = 1;
    }

    /// <summary>
    /// Everything a tower plays on one step. A tower fires once per hit, however many notes the hit holds:
    /// a guitar chord is one hit of three notes (a three-target burst), not three separate shots.
    /// </summary>
    public sealed class StepHit
    {
        public int Step;
        public readonly List<NoteEvent> Notes = new();
        public bool Accent;
        public int ChordSize => Notes.Count;
        /// <summary>Longest note in the hit, in 16ths (the synth lead stuns for this long).</summary>
        public int HoldSteps;
    }

    /// <summary>A segment at one tier, resolved into the level's key: a loop of <see cref="LengthSteps"/> 16ths.</summary>
    public sealed class CompiledPattern
    {
        public string SegmentId;
        public Instrument Instrument;
        public int Tier;
        public int LengthSteps;
        readonly StepHit[] _hits;

        public CompiledPattern(string segmentId, Instrument instrument, int tier, int lengthSteps, StepHit[] hits)
        {
            SegmentId = segmentId;
            Instrument = instrument;
            Tier = tier;
            LengthSteps = lengthSteps;
            _hits = hits;
        }

        /// <summary>The hit at an absolute song step (the loop repeats from step 0), or null for a rest.</summary>
        public StepHit HitAt(long songStep)
        {
            if (songStep < 0 || LengthSteps <= 0) return null;
            return _hits[(int)(songStep % LengthSteps)];
        }

        public int HitCount
        {
            get
            {
                var n = 0;
                foreach (var h in _hits) if (h != null) n++;
                return n;
            }
        }

        /// <summary>The loop as one row per step that has a hit, for logs and the beat-track bar.</summary>
        public IEnumerable<StepHit> Hits
        {
            get
            {
                foreach (var h in _hits) if (h != null) yield return h;
            }
        }
    }

    /// <summary>
    /// Turns a <see cref="SegmentDef"/> (lanes of step strings in scale degrees) into a <see cref="CompiledPattern"/>
    /// for a key, scale and tier. Pure, so the same pattern drives both the sound and the tower's fire.
    /// </summary>
    public static class PatternCompiler
    {
        public const float DefaultVelocity = 0.8f;

        /// <param name="choices">The option picked at each tier (index by tier - 1; tier 1 has none). Missing entries pick option 0.</param>
        /// <param name="progression">
        /// The song's chords, one per bar, as scale degrees of the key. A segment with <see cref="SegmentDef.chords"/> plays
        /// its pitched lanes relative to each bar's chord root, and its loop is stretched to cover the whole progression.
        /// </param>
        public static CompiledPattern Compile(SegmentDef segment, int tier, InstrumentDef instrument, string key, string scale,
            IReadOnlyList<int> choices = null, IReadOnlyList<int> progression = null)
        {
            if (segment == null) throw new ArgumentNullException(nameof(segment));
            if (instrument == null) throw new ArgumentNullException(nameof(instrument));
            if (segment.tiers == null || segment.tiers.Length == 0)
                throw new ArgumentException($"Segment {segment.id} has no tiers");
            tier = Math.Max(1, Math.Min(tier, segment.tiers.Length));

            // The loop is as long as its longest part: the segment, any lane (a one-bar lane repeats under a four-bar
            // fill), and the chord progression when the segment follows it. Lanes must be whole bars.
            var segLength = Math.Max(1, segment.bars) * BeatClock.StepsPerBar;
            var follow = segment.chords && instrument.pitched && progression != null && progression.Count > 0;
            var length = follow ? Lcm(segLength, progression.Count * BeatClock.StepsPerBar) : segLength;
            var lanes = new List<(int tier, LaneDef lane, string steps)>();
            for (var t = 0; t < tier; t++)
            {
                var choice = choices != null && t < choices.Count ? choices[t] : 0;
                foreach (var lane in segment.tiers[t].LanesFor(choice))
                {
                    var steps = Clean(lane.steps);
                    if (steps.Length == 0 || steps.Length % BeatClock.StepsPerBar != 0)
                        throw new FormatException(
                            $"Segment {segment.id} tier {t + 1} lane '{lane.sample}' has {steps.Length} steps, expected whole bars of {BeatClock.StepsPerBar}");
                    lanes.Add((t, lane, steps));
                    length = Lcm(length, steps.Length);
                }
            }
            var hits = new StepHit[length];
            var scaleSteps = MusicTheory.Scale(scale);
            var root = MusicTheory.RootMidi(MusicTheory.PitchClass(key), instrument.octave);

            foreach (var (t, lane, steps) in lanes)
            {
                {
                    var laneLength = steps.Length;

                    var sample = instrument.Sample(lane.sample)
                        ?? throw new FormatException($"Segment {segment.id}: {instrument.instrument} has no sample '{lane.sample}'");

                    for (var i = 0; i < length; i++)
                    {
                        var si = i % laneLength;
                        var c = steps[si];
                        if (c != 'x' && c != 'X') continue;
                        var hold = 1;
                        while (si + hold < laneLength && steps[si + hold] == '-') hold++;

                        int midi = -1, semis = 0;
                        if (instrument.pitched)
                        {
                            var degree = lane.degree + (follow ? ChordRoot(progression[i / BeatClock.StepsPerBar % progression.Count]) : 0);
                            midi = root + MusicTheory.DegreeToSemitones(degree, scaleSteps) + 12 * lane.octave;
                            semis = midi - sample.rootMidi;
                        }

                        var accent = c == 'X';
                        var v = lane.velocity > 0 ? lane.velocity : DefaultVelocity;
                        if (accent) v = Math.Min(1f, v * 1.25f);

                        var hit = hits[i] ??= new StepHit { Step = i };
                        hit.Notes.Add(new NoteEvent
                        {
                            Sample = sample.name,
                            Midi = midi,
                            Semitones = semis,
                            Velocity = v,
                            Accent = accent,
                            DurationSteps = hold,
                        });
                        hit.Accent |= accent;
                        hit.HoldSteps = Math.Max(hit.HoldSteps, hold);
                    }
                }
            }

            return new CompiledPattern(segment.id, segment.Instrument, tier, length, hits);
        }

        /// <summary>A chord's root kept near the key root (VI and VII sit below it, III and iv above) so lines don't jump an octave.</summary>
        public static int ChordRoot(int degree)
        {
            var d = ((degree % 7) + 7) % 7;
            return d > 3 ? d - 7 : d;
        }

        static int Lcm(int a, int b)
        {
            int x = a, y = b;
            while (y != 0) (x, y) = (y, x % y);
            return a / x * b;
        }

        /// <summary>Drops the spaces and bar lines that make step strings readable ("x... x... | x... x...").</summary>
        public static string Clean(string steps)
        {
            if (string.IsNullOrEmpty(steps)) return "";
            var sb = new StringBuilder(steps.Length);
            foreach (var c in steps)
            {
                if (c == ' ' || c == '|') continue;
                if (c != 'x' && c != 'X' && c != '-' && c != '.')
                    throw new FormatException($"Unknown step character '{c}' in \"{steps}\" (use x X - .)");
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
