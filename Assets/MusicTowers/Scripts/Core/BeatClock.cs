using System;

namespace MusicTowers
{
    /// <summary>
    /// Song time in 16th-note steps at a fixed tempo. Step 0 starts at <see cref="StartTime"/> (an
    /// AudioSettings.dspTime value in the game, any double in tests). Everything musical (sample playback,
    /// tower fire, wave spawns, the crowd's moshing) is placed on these steps, so it all stays in sync.
    /// </summary>
    public readonly struct BeatClock
    {
        public const int StepsPerBeat = 4;
        public const int BeatsPerBar = 4;
        public const int StepsPerBar = StepsPerBeat * BeatsPerBar;

        public readonly double Bpm;
        public readonly double StartTime;

        public BeatClock(double bpm, double startTime)
        {
            if (bpm <= 0) throw new ArgumentOutOfRangeException(nameof(bpm));
            Bpm = bpm;
            StartTime = startTime;
        }

        public double SecondsPerBeat => 60.0 / Bpm;
        public double SecondsPerStep => SecondsPerBeat / StepsPerBeat;
        public double SecondsPerBar => SecondsPerBeat * BeatsPerBar;

        public double TimeOfStep(long step) => StartTime + step * SecondsPerStep;

        /// <summary>Fractional step at a time (negative before the song starts).</summary>
        public double StepAt(double time) => (time - StartTime) / SecondsPerStep;

        /// <summary>The step playing at a time: the last step whose start is at or before it.</summary>
        public long StepIndexAt(double time) => (long)Math.Floor(StepAt(time) + 1e-9);

        /// <summary>First step of the next bar after a step (a step on a bar line returns itself).</summary>
        public static long NextBarStart(long step)
        {
            if (step <= 0) return 0;
            return (step + StepsPerBar - 1) / StepsPerBar * StepsPerBar;
        }

        public static bool IsBeat(long step) => step % StepsPerBeat == 0;
        public static bool IsBar(long step) => step % StepsPerBar == 0;

        /// <summary>The "and" of each beat (8th-note off-beats), where dodgers phase out.</summary>
        public static bool IsOffbeat8th(long step) => ((step % StepsPerBeat) + StepsPerBeat) % StepsPerBeat == 2;
    }
}
