using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace MusicTowers.Tests
{
    /// <summary>
    /// The real Design/ files through the core compiler (System.Text.Json here; the Unity test
    /// DesignDataTests does the same through JsonUtility). Prints every segment's notes per tier.
    /// </summary>
    public class DesignFileTests
    {
        static readonly string Design = Path.GetFullPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "../../../../../Design"));

        static T Load<T>(string relative) =>
            JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(Design, relative)), new JsonSerializerOptions { IncludeFields = true });

        [Test]
        public void EverySegmentCompilesInEveryLevelKey()
        {
            var instruments = Load<InstrumentFile>("Instruments.json").instruments;
            foreach (var levelPath in Directory.GetFiles(Path.Combine(Design, "Levels"), "*.level.json"))
            {
                var level = Load<LevelDef>(Path.Combine("Levels", Path.GetFileName(levelPath)));
                var segments = Load<SegmentFile>(Path.Combine("Segments", level.segments + ".segments.json")).Resolve().segments;
                Assert.IsNotEmpty(segments);
                foreach (var s in segments)
                {
                    var inst = instruments.Single(i => i.Instrument == s.Instrument);
                    var progressions = level.progressions.Length > 0 ? level.progressions : new[] { new ProgressionDef { name = "none" } };
                    foreach (var prog in progressions)
                    for (var tier = 1; tier <= s.tiers.Length; tier++)
                    for (var option = 0; option < s.tiers[tier - 1].OptionCount; option++)
                    {
                        var choices = Enumerable.Repeat(option, s.tiers.Length).ToArray();
                        var p = PatternCompiler.Compile(s, tier, inst, level.key, level.scale, choices, prog.chords);
                        Assert.LessOrEqual(p.LengthSteps, 4 * BeatClock.StepsPerBar, $"{s.id}: loops are at most four bars");
                        if (prog != progressions[0]) continue;
                        TestContext.WriteLine($"{s.id} t{tier} o{option}: " + string.Join(" ", p.Hits.Select(h =>
                            h.Step + ":" + string.Join("/", h.Notes.Select(n => n.Midi >= 0 ? MusicTheory.NoteName(n.Midi) : n.Sample)))));
                    }
                }
                long step = 0;
                foreach (var w in level.waves)
                {
                    step += level.breakBars * BeatClock.StepsPerBar;
                    Assert.IsNotEmpty(WavePlan.Spawns(w, step));
                    step += WavePlan.LengthSteps(w);
                }
            }
        }
    }
}
