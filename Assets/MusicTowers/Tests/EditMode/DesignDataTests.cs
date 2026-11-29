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
            Assert.AreEqual(8, data.Level.waves.Length, "the design calls for 8 waves");
            Assert.Greater(data.Level.pads.Length, 0);
            Assert.GreaterOrEqual(data.Level.path.Length, 4);

            foreach (var inst in new[] { Instrument.Drums, Instrument.Bass, Instrument.Guitar, Instrument.Keys })
                Assert.GreaterOrEqual(data.SegmentsByInstrument[inst].Count, 2, $"{inst} needs two segments for the prototype");

            foreach (var seg in data.Segments.Values)
            {
                var previous = 0;
                for (var tier = 1; tier <= seg.tiers.Length; tier++)
                {
                    var p = data.Compile(seg, tier);
                    Assert.Greater(p.HitCount + p.Hits.Sum(h => h.ChordSize), previous, $"{seg.id} tier {tier} should add notes");
                    previous = p.HitCount + p.Hits.Sum(h => h.ChordSize);
                }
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
