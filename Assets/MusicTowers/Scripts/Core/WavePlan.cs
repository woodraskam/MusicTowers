using System;
using System.Collections.Generic;

namespace MusicTowers
{
    public readonly struct SpawnAt
    {
        public readonly long Step;
        public readonly string Enemy;

        public SpawnAt(long step, string enemy)
        {
            Step = step;
            Enemy = enemy;
        }

        public override string ToString() => $"{Enemy}@{Step}";
    }

    /// <summary>
    /// When each enemy of a wave enters the path, in song steps. A wave always starts on a bar line and lasts
    /// a fixed number of bars, so waves line up with the song's phrases.
    /// </summary>
    public static class WavePlan
    {
        public static List<SpawnAt> Spawns(WaveDef wave, long waveStartStep)
        {
            if (!BeatClock.IsBar(waveStartStep))
                throw new ArgumentException("Waves start on a bar line", nameof(waveStartStep));
            var list = new List<SpawnAt>();
            var waveEnd = waveStartStep + (long)wave.bars * BeatClock.StepsPerBar;
            foreach (var s in wave.spawns ?? Array.Empty<SpawnDef>())
            {
                var first = waveStartStep + (long)s.bar * BeatClock.StepsPerBar;
                var every = Math.Max(1, s.every);
                for (var i = 0; i < s.count; i++)
                {
                    var step = first + (long)i * every;
                    if (step >= waveEnd) break; // spawns never spill into the next build break
                    list.Add(new SpawnAt(step, s.enemy));
                }
            }
            list.Sort((a, b) => a.Step.CompareTo(b.Step));
            return list;
        }

        public static int LengthSteps(WaveDef wave) => wave.bars * BeatClock.StepsPerBar;

        /// <summary>The level's length if every break runs its full length: breaks before each wave, then the waves.</summary>
        public static long PlannedLengthSteps(LevelDef level)
        {
            long total = 0;
            foreach (var w in level.waves)
                total += (long)(level.breakBars + w.bars) * BeatClock.StepsPerBar;
            return total;
        }
    }
}
