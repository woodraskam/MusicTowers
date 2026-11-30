using System;
using System.Linq;
using NUnit.Framework;

namespace MusicTowers.Tests
{
    public class MusicTheoryTests
    {
        [TestCase("C", 0)]
        [TestCase("E", 4)]
        [TestCase("F#", 6)]
        [TestCase("Bb", 10)]
        [TestCase("Cb", 11)]
        public void PitchClass_ParsesSharpsAndFlats(string name, int pc) => Assert.AreEqual(pc, MusicTheory.PitchClass(name));

        [Test]
        public void Degrees_WrapIntoOctaves()
        {
            var minor = MusicTheory.Minor;
            Assert.AreEqual(0, MusicTheory.DegreeToSemitones(0, minor));
            Assert.AreEqual(3, MusicTheory.DegreeToSemitones(2, minor)); // minor third
            Assert.AreEqual(7, MusicTheory.DegreeToSemitones(4, minor)); // fifth
            Assert.AreEqual(12, MusicTheory.DegreeToSemitones(7, minor)); // octave
            Assert.AreEqual(19, MusicTheory.DegreeToSemitones(11, minor)); // fifth an octave up
            Assert.AreEqual(-2, MusicTheory.DegreeToSemitones(-1, minor)); // flat seventh below
        }

        [Test]
        public void RootMidi_UsesScientificPitch()
        {
            Assert.AreEqual(60, MusicTheory.RootMidi(0, 4));
            Assert.AreEqual(40, MusicTheory.RootMidi(4, 2)); // E2, the bass's low E
            Assert.AreEqual("E2", MusicTheory.NoteName(40));
        }
    }

    public class BeatClockTests
    {
        [Test]
        public void StepTimes_FollowTempo()
        {
            var clock = new BeatClock(120, 10.0);
            Assert.AreEqual(0.125, clock.SecondsPerStep, 1e-12);
            Assert.AreEqual(10.0, clock.TimeOfStep(0), 1e-12);
            Assert.AreEqual(12.0, clock.TimeOfStep(16), 1e-12); // one bar at 120 BPM is 2 s
            Assert.AreEqual(16, clock.StepIndexAt(12.0));
            Assert.AreEqual(15, clock.StepIndexAt(11.999));
            Assert.AreEqual(-1, clock.StepIndexAt(9.95));
        }

        [Test]
        public void StepIndex_IsStableOnBoundaries()
        {
            var clock = new BeatClock(112, 3.3);
            for (long s = 0; s < 10_000; s += 37)
                Assert.AreEqual(s, clock.StepIndexAt(clock.TimeOfStep(s)), $"step {s}");
        }

        [TestCase(0, 0)]
        [TestCase(1, 16)]
        [TestCase(16, 16)]
        [TestCase(17, 32)]
        public void NextBarStart_RoundsUp(long step, long expected) => Assert.AreEqual(expected, BeatClock.NextBarStart(step));

        [Test]
        public void Offbeats_AreTheAndCounts()
        {
            var off = Enumerable.Range(0, 16).Where(s => BeatClock.IsOffbeat8th(s)).ToArray();
            CollectionAssert.AreEqual(new[] { 2, 6, 10, 14 }, off);
        }
    }

    public class PatternCompilerTests
    {
        static InstrumentDef Drums() => new()
        {
            instrument = "Drums",
            pitched = false,
            samples = new[] { new SampleDef { name = "kick" }, new SampleDef { name = "snare" }, new SampleDef { name = "hat" } },
        };

        static InstrumentDef Bass() => new()
        {
            instrument = "Bass",
            pitched = true,
            octave = 2,
            samples = new[] { new SampleDef { name = "bass", rootMidi = 40 } },
        };

        static SegmentDef Backbeat() => new()
        {
            id = "drums_backbeat",
            instrument = "Drums",
            bars = 1,
            tiers = new[]
            {
                new TierDef { lanes = new[]
                {
                    new LaneDef { sample = "kick", steps = "x... .... x... ...." },
                    new LaneDef { sample = "snare", steps = ".... X... .... X..." },
                } },
                new TierDef { lanes = new[] { new LaneDef { sample = "hat", steps = "x.x. x.x. x.x. x.x." } } },
            },
        };

        [Test]
        public void Tier1_HasOnlyItsOwnLanes()
        {
            var p = PatternCompiler.Compile(Backbeat(), 1, Drums(), "E", "minor");
            Assert.AreEqual(16, p.LengthSteps);
            Assert.AreEqual(4, p.HitCount);
            CollectionAssert.AreEqual(new[] { 0, 4, 8, 12 }, p.Hits.Select(h => h.Step).ToArray());
            Assert.IsTrue(p.HitAt(4).Accent);
            Assert.IsFalse(p.HitAt(0).Accent);
            Assert.IsNull(p.HitAt(1));
        }

        [Test]
        public void Tiers_AreCumulative()
        {
            var p = PatternCompiler.Compile(Backbeat(), 2, Drums(), "E", "minor");
            Assert.AreEqual(8, p.HitCount);
            Assert.AreEqual(2, p.HitAt(0).ChordSize); // kick + hat
            Assert.AreEqual(1, p.HitAt(2).ChordSize);
        }

        [Test]
        public void TierAboveMax_Clamps()
        {
            var p = PatternCompiler.Compile(Backbeat(), 9, Drums(), "E", "minor");
            Assert.AreEqual(2, p.Tier);
        }

        [Test]
        public void Loop_RepeatsFromSongStart()
        {
            var p = PatternCompiler.Compile(Backbeat(), 1, Drums(), "E", "minor");
            Assert.AreSame(p.HitAt(4), p.HitAt(16 * 7 + 4));
            Assert.IsNull(p.HitAt(-4));
        }

        [Test]
        public void PitchedLanes_LockToTheKey()
        {
            var seg = new SegmentDef
            {
                id = "bass_test",
                instrument = "Bass",
                tiers = new[]
                {
                    new TierDef { lanes = new[]
                    {
                        new LaneDef { sample = "bass", degree = 0, steps = "x--- .... .... ...." },
                        new LaneDef { sample = "bass", degree = 2, steps = ".... x... .... ...." },
                        new LaneDef { sample = "bass", degree = 0, octave = 1, steps = ".... .... x... ...." },
                    } },
                },
            };
            var e = PatternCompiler.Compile(seg, 1, Bass(), "E", "minor");
            Assert.AreEqual(40, e.HitAt(0).Notes[0].Midi); // E2
            Assert.AreEqual(0, e.HitAt(0).Notes[0].Semitones);
            Assert.AreEqual(4, e.HitAt(0).HoldSteps);
            Assert.AreEqual(43, e.HitAt(4).Notes[0].Midi); // G2, the minor third
            Assert.AreEqual(52, e.HitAt(8).Notes[0].Midi); // E3

            // Same segment in G major: the root moves and the third becomes major.
            var g = PatternCompiler.Compile(seg, 1, Bass(), "G", "major");
            Assert.AreEqual(43, g.HitAt(0).Notes[0].Midi);
            Assert.AreEqual(3, g.HitAt(0).Notes[0].Semitones);
            Assert.AreEqual(47, g.HitAt(4).Notes[0].Midi); // B2
        }

        [Test]
        public void WrongLaneLength_Throws()
        {
            var seg = Backbeat();
            seg.tiers[0].lanes[0].steps = "x...";
            Assert.Throws<FormatException>(() => PatternCompiler.Compile(seg, 1, Drums(), "E", "minor"));
        }

        [Test]
        public void UnknownSample_Throws()
        {
            var seg = Backbeat();
            seg.tiers[0].lanes[0].sample = "cowbell";
            Assert.Throws<FormatException>(() => PatternCompiler.Compile(seg, 1, Drums(), "E", "minor"));
        }

        [Test]
        public void ChordSegments_FollowTheProgression()
        {
            var seg = new SegmentDef
            {
                id = "bass_follow", instrument = "Bass", chords = true, bars = 1,
                tiers = new[] { new TierDef { lanes = new[] { new LaneDef { sample = "bass", degree = 0, steps = "x... .... .... ...." } } } },
            };
            // E minor, i VI III VII: roots E2, C2 (VI sits below the key root), G2, D2; the one-bar loop spans all four bars.
            var p = PatternCompiler.Compile(seg, 1, Bass(), "E", "minor", null, new[] { 0, 5, 2, 6 });
            Assert.AreEqual(64, p.LengthSteps);
            Assert.AreEqual(40, p.HitAt(0).Notes[0].Midi);
            Assert.AreEqual(36, p.HitAt(16).Notes[0].Midi);
            Assert.AreEqual(43, p.HitAt(32).Notes[0].Midi);
            Assert.AreEqual(38, p.HitAt(48).Notes[0].Midi);

            // Without a progression it stays on the key root, a one-bar loop.
            Assert.AreEqual(16, PatternCompiler.Compile(seg, 1, Bass(), "E", "minor").LengthSteps);
        }

        [Test]
        public void LongerLanes_StretchTheLoop()
        {
            var seg = Backbeat();
            seg.tiers[1].lanes[0].steps = ".... .... .... .... | .... .... .... ...x";
            var p = PatternCompiler.Compile(seg, 2, Drums(), "E", "minor");
            Assert.AreEqual(32, p.LengthSteps);
            Assert.IsNotNull(p.HitAt(16)); // the one-bar kick repeats in bar 2
            Assert.IsNotNull(p.HitAt(31));
            Assert.IsNull(p.HitAt(15)?.Notes.Find(n => n.Sample == "hat"));
        }
    }

    public class WavePlanTests
    {
        [Test]
        public void Spawns_AreSpacedAndSorted()
        {
            var wave = new WaveDef
            {
                bars = 2,
                spawns = new[]
                {
                    new SpawnDef { enemy = "a", count = 3, bar = 0, every = 8 },
                    new SpawnDef { enemy = "b", count = 1, bar = 1, every = 1 },
                },
            };
            var s = WavePlan.Spawns(wave, 64);
            CollectionAssert.AreEqual(new long[] { 64, 72, 80, 80 }, s.Select(x => x.Step).ToArray());
        }

        [Test]
        public void Spawns_StopAtTheEndOfTheWave()
        {
            var wave = new WaveDef { bars = 1, spawns = new[] { new SpawnDef { enemy = "a", count = 10, every = 4 } } };
            Assert.AreEqual(4, WavePlan.Spawns(wave, 0).Count);
        }

        [Test]
        public void Waves_MustStartOnABar() =>
            Assert.Throws<ArgumentException>(() => WavePlan.Spawns(new WaveDef(), 3));
    }
}
