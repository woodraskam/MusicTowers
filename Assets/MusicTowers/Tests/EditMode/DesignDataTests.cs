using System.Linq;
using NUnit.Framework;

namespace MusicTowers.Tests
{
    /// <summary>Loads the real Design/ files through JsonUtility, exactly as the game does.</summary>
    public class DesignDataTests
    {
        [Test]
        public void PrototypeLevel_LoadsAndEverySegmentCompilesAtEveryTier()
        {
            var data = DesignData.Load("rock_01");
            Assert.That(data.Level.waves.Length, Is.InRange(8, 16), "a level has 8 to 16 waves");
            Assert.Greater(data.Level.pads.Length, 0);
            Assert.GreaterOrEqual(data.Level.path.Length, 4);

            foreach (var inst in new[] { Instrument.Drums, Instrument.Bass, Instrument.Guitar, Instrument.Keys })
                Assert.GreaterOrEqual(data.SegmentsByInstrument[inst].Count, 5, $"{inst} needs a library to draw offers from");
            Assert.GreaterOrEqual(data.Level.progressions.Length, 2, "a level offers several chord progressions");

            foreach (var seg in data.Segments.Values)
            {
                // Every combo of upgrade options adds notes on top of the tier below it, in every progression.
                var maxOptions = seg.tiers.Max(t => t.OptionCount);
                foreach (var prog in data.Level.progressions)
                {
                    data.Progression = prog;
                    for (var option = 0; option < maxOptions; option++)
                    {
                        var choices = Enumerable.Repeat(option, seg.tiers.Length).ToArray();
                        var previous = 0;
                        for (var tier = 1; tier <= seg.tiers.Length; tier++)
                        {
                            var p = data.Compile(seg, tier, choices);
                            var notes = p.Hits.Sum(h => h.ChordSize);
                            Assert.Greater(notes, previous, $"{seg.id} tier {tier} option {option} should add notes");
                            previous = notes;
                        }
                    }
                }
                data.Progression = null;
                foreach (var tier in seg.tiers.Skip(1))
                    Assert.GreaterOrEqual(tier.OptionCount, Tower.OffersPerUpgrade, $"{seg.id}: each upgrade offers three combos");
            }
        }

        [Test]
        public void Waves_OnlyUseKnownEnemies()
        {
            var data = DesignData.Load("rock_01");
            foreach (var w in data.Level.waves)
                foreach (var s in w.spawns)
                    Assert.IsTrue(data.Enemies.ContainsKey(s.enemy), "unknown enemy " + s.enemy);
        }
    }
}
