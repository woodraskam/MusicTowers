using System;

namespace MusicTowers
{
    /// <summary>
    /// Keys and scales. Every segment is written in scale degrees, never in absolute notes, so any segment
    /// played in any level lands in that level's key ("auto-locked to key": nothing can clash).
    /// </summary>
    public static class MusicTheory
    {
        static readonly string[] SharpNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

        public static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11 };
        public static readonly int[] Minor = { 0, 2, 3, 5, 7, 8, 10 };
        public static readonly int[] Dorian = { 0, 2, 3, 5, 7, 9, 10 };
        public static readonly int[] Mixolydian = { 0, 2, 4, 5, 7, 9, 10 };
        public static readonly int[] MinorPentatonic = { 0, 3, 5, 7, 10 };
        public static readonly int[] MajorPentatonic = { 0, 2, 4, 7, 9 };

        /// <summary>"C".."B", sharps or flats ("Eb", "F#"). Returns the pitch class 0-11.</summary>
        public static int PitchClass(string note)
        {
            if (string.IsNullOrWhiteSpace(note))
                throw new ArgumentException("Empty note name");
            note = note.Trim();
            var letter = char.ToUpperInvariant(note[0]);
            var pc = letter switch
            {
                'C' => 0, 'D' => 2, 'E' => 4, 'F' => 5, 'G' => 7, 'A' => 9, 'B' => 11,
                _ => throw new ArgumentException("Unknown note name: " + note),
            };
            for (var i = 1; i < note.Length; i++)
            {
                if (note[i] == '#') pc++;
                else if (note[i] == 'b') pc--;
                else throw new ArgumentException("Unknown note name: " + note);
            }
            return ((pc % 12) + 12) % 12;
        }

        public static string NoteName(int midi) => SharpNames[((midi % 12) + 12) % 12] + (FloorDiv(midi, 12) - 1);

        public static int[] Scale(string name) => (name ?? "").Trim().ToLowerInvariant() switch
        {
            "major" or "ionian" => Major,
            "minor" or "aeolian" or "" => Minor,
            "dorian" => Dorian,
            "mixolydian" => Mixolydian,
            "minorpentatonic" or "minor pentatonic" => MinorPentatonic,
            "majorpentatonic" or "major pentatonic" => MajorPentatonic,
            _ => throw new ArgumentException("Unknown scale: " + name),
        };

        /// <summary>
        /// Semitones above the key root for a scale degree. Degree 0 is the root; degrees wrap into the next
        /// (or previous) octave, so degree 7 in a 7-note scale is the octave and -1 is the leading tone below.
        /// </summary>
        public static int DegreeToSemitones(int degree, int[] scale)
        {
            var n = scale.Length;
            var octave = FloorDiv(degree, n);
            var index = degree - octave * n;
            return octave * 12 + scale[index];
        }

        /// <summary>The MIDI note of the key root in an octave (scientific pitch: C4 = 60, E2 = 40).</summary>
        public static int RootMidi(int pitchClass, int octave) => (octave + 1) * 12 + pitchClass;

        public static float PitchRatio(int semitones) => (float)Math.Pow(2.0, semitones / 12.0);

        public static int FloorDiv(int a, int b) => (int)Math.Floor(a / (double)b);
    }
}
