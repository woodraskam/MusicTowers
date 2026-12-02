using System;

// Plain data that mirrors the JSON in Design/ (see Design/README.md). Public fields only, so Unity's
// JsonUtility can read them; this assembly has no engine references and the classes are also built by tests.
namespace MusicTowers
{
    public enum Instrument
    {
        Drums,
        Bass,
        Guitar,
        Keys,
        Synth,
    }

    // ---------------------------------------------------------------- segments

    /// <summary>Design/Segments/*.segments.json</summary>
    [Serializable]
    public class SegmentFile
    {
        public SegmentDef[] segments = Array.Empty<SegmentDef>();
        /// <summary>Shared upgrade combos: a tier names a pool instead of listing its own options.</summary>
        public PoolDef[] pools = Array.Empty<PoolDef>();

        /// <summary>Fills every tier that names a <see cref="TierDef.pool"/> with that pool's options. Call once after loading.</summary>
        public SegmentFile Resolve()
        {
            foreach (var s in segments)
                foreach (var t in s.tiers ?? Array.Empty<TierDef>())
                {
                    if (string.IsNullOrEmpty(t.pool)) continue;
                    var pool = Array.Find(pools ?? Array.Empty<PoolDef>(), p => p.id == t.pool)
                        ?? throw new FormatException($"Segment {s.id}: unknown pool '{t.pool}'");
                    t.options = pool.options;
                }
            return this;
        }
    }

    /// <summary>A named list of upgrade combos several segments share (all chord-relative, so they fit any of them).</summary>
    [Serializable]
    public class PoolDef
    {
        public string id = "";
        public OptionDef[] options = Array.Empty<OptionDef>();
    }

    /// <summary>A loop of chords, as scale degrees of the key (0 = i, 5 = VI, 2 = III, 6 = VII), one per bar.</summary>
    [Serializable]
    public class ProgressionDef
    {
        public string name = "";
        public int[] chords = Array.Empty<int>();
    }

    /// <summary>
    /// One loop a tower can play. Its tiers are cumulative: tier 2 plays tier 1's lanes plus its own, and so on,
    /// so each upgrade adds notes (more hits and a fuller sound) without changing what was already there.
    /// </summary>
    [Serializable]
    public class SegmentDef
    {
        public string id = "";
        public string name = "";
        /// <summary>Drums, Bass, Guitar, Keys or Synth (matches <see cref="Instrument"/>).</summary>
        public string instrument = "";
        public string description = "";
        /// <summary>
        /// Pitched lanes follow the level's chord progression: <c>degree</c> counts scale steps from the current bar's chord
        /// root instead of the key root, so one pattern fits every progression and stays in key.
        /// </summary>
        public bool chords;
        /// <summary>Loop length in bars. Every lane string is bars * stepsPerBar characters (spaces and | ignored).</summary>
        public int bars = 1;
        /// <summary>Groove to buy (tier 1) when placing a tower with this segment.</summary>
        public int cost = 100;
        public TierDef[] tiers = Array.Empty<TierDef>();

        public Instrument Instrument => (Instrument)Enum.Parse(typeof(Instrument), instrument, true);
    }

    [Serializable]
    public class TierDef
    {
        /// <summary>Groove to upgrade to this tier (ignored for tier 1, whose price is the segment's cost).</summary>
        public int cost;
        /// <summary>Tier 1's lanes. Upgrade tiers use <see cref="options"/> instead (lanes still works for a single choice).</summary>
        public LaneDef[] lanes = Array.Empty<LaneDef>();
        /// <summary>The combos an upgrade offers (three in the rock set): the player previews them in the mix and picks one.</summary>
        public OptionDef[] options = Array.Empty<OptionDef>();
        /// <summary>Takes its options from <see cref="SegmentFile.pools"/> (filled in by <see cref="SegmentFile.Resolve"/>).</summary>
        public string pool = "";

        public int OptionCount => options != null && options.Length > 0 ? options.Length : 1;

        /// <summary>The lanes this tier adds for a choice (clamped), or <see cref="lanes"/> if it has no options.</summary>
        public LaneDef[] LanesFor(int choice) =>
            options != null && options.Length > 0 ? options[Math.Max(0, Math.Min(choice, options.Length - 1))].lanes ?? Array.Empty<LaneDef>()
                : lanes ?? Array.Empty<LaneDef>();

        public string OptionName(int choice) =>
            options != null && options.Length > 0 ? options[Math.Max(0, Math.Min(choice, options.Length - 1))].name : "";
    }

    /// <summary>One upgrade combo: a named set of lanes added on top of the tiers below it.</summary>
    [Serializable]
    public class OptionDef
    {
        public string name = "";
        public string description = "";
        public LaneDef[] lanes = Array.Empty<LaneDef>();
    }

    /// <summary>
    /// One sample (or one pitch of a pitched sample) on a 16th-note grid.
    /// Step characters: <c>x</c> hit, <c>X</c> accent, <c>-</c> hold the previous note, <c>.</c> rest.
    /// </summary>
    [Serializable]
    public class LaneDef
    {
        /// <summary>Sample name inside the instrument (Design/Instruments.json), e.g. kick, snare, pluck.</summary>
        public string sample = "";
        /// <summary>Scale degree from the key root (pitched instruments only). 0 root, 2 third, 4 fifth, 7 octave.</summary>
        public int degree;
        /// <summary>Extra octaves on top of the instrument's register.</summary>
        public int octave;
        public string steps = "";
        /// <summary>0-1, scales the hit's loudness. 0 means the default (0.8).</summary>
        public float velocity;
    }

    // ---------------------------------------------------------------- instruments

    /// <summary>Design/Instruments.json</summary>
    [Serializable]
    public class InstrumentFile
    {
        public InstrumentDef[] instruments = Array.Empty<InstrumentDef>();
    }

    [Serializable]
    public class InstrumentDef
    {
        public string instrument = "";
        /// <summary>Drums are not pitched: lane degrees are ignored and samples play at their recorded pitch.</summary>
        public bool pitched;
        /// <summary>Octave (scientific pitch) that degree 0 lands in: bass 2 puts an E-minor root on E2.</summary>
        public int octave = 3;
        public float volume = 1f;
        public SampleDef[] samples = Array.Empty<SampleDef>();

        public Instrument Instrument => (Instrument)Enum.Parse(typeof(Instrument), instrument, true);

        public SampleDef Sample(string name)
        {
            foreach (var s in samples)
                if (string.Equals(s.name, name, StringComparison.OrdinalIgnoreCase))
                    return s;
            return null;
        }
    }

    [Serializable]
    public class SampleDef
    {
        public string name = "";
        /// <summary>The MIDI note the recording was played at (pitched instruments), e.g. 40 for E2.</summary>
        public int rootMidi = 60;
        /// <summary>Placeholder voice used until a recording exists in Resources/Samples/&lt;Instrument&gt;/&lt;name&gt;.</summary>
        public string placeholder = "";
    }

    // ---------------------------------------------------------------- enemies

    /// <summary>Design/Enemies.json</summary>
    [Serializable]
    public class EnemyFile
    {
        public EnemyDef[] enemies = Array.Empty<EnemyDef>();
    }

    [Serializable]
    public class EnemyDef
    {
        public string id = "";
        /// <summary>swarm, tank, dodger or boss.</summary>
        public string role = "";
        /// <summary>Woodana enemy whose art this uses (Resources/Enemies/&lt;art&gt;), placeholder shape if not imported.</summary>
        public string art = "";
        /// <summary>Metres tall the art is scaled to (before <see cref="scale"/>); 0 keeps the Woodana size.</summary>
        public float height;
        public float scale = 1f;
        public float health = 10f;
        /// <summary>Metres per second along the path.</summary>
        public float speed = 2f;
        /// <summary>Fans scared off when it reaches the crowd.</summary>
        public int leak = 1;
        /// <summary>Groove paid on a kill.</summary>
        public int reward = 5;
        /// <summary>Dodgers phase out on the off-beat 8ths ("and" counts), so only on-beat hits land.</summary>
        public bool dodgesOffbeats;
        public string color = "#ffffff";
    }

    // ---------------------------------------------------------------- levels

    /// <summary>Design/Levels/*.level.json</summary>
    [Serializable]
    public class LevelDef
    {
        public string id = "";
        public string name = "";
        public string world = "";
        public int bpm = 120;
        /// <summary>Key root, e.g. "E", "F#", "Bb".</summary>
        public string key = "C";
        public string scale = "minor";
        public string segments = "";
        public int startGroove = 250;
        /// <summary>Groove earned on every bar line while the song plays, so the player can keep adding to the track.</summary>
        public int groovePerBar;
        /// <summary>Extra Groove per bar for each tower playing: a fuller song pays more.</summary>
        public int groovePerTowerBar;
        /// <summary>Enemy health grows by this fraction each wave (0.3: wave 12 has 4.3x health).</summary>
        public float healthPerWave;
        /// <summary>Chord loops the song can use; one is picked at random each play.</summary>
        public ProgressionDef[] progressions = Array.Empty<ProgressionDef>();
        /// <summary>
        /// The synth tower unlocks when this many waves have been cleared (0: from the start, -1: never in this level).
        /// </summary>
        public int synthUnlockWave = -1;
        public int fans = 20;
        public int fansHard = 10;
        /// <summary>Bars of build time before wave 1 and between waves (the song keeps looping through them).</summary>
        public int breakBars = 4;
        /// <summary>Groove charged to swap a tower's segment during a build break.</summary>
        public int swapFee = 25;
        /// <summary>Path waypoints on the ground plane, metres, [x, z] pairs flattened: x0, z0, x1, z1 ...</summary>
        public float[] path = Array.Empty<float>();
        public PadDef[] pads = Array.Empty<PadDef>();
        public WaveDef[] waves = Array.Empty<WaveDef>();
    }

    [Serializable]
    public class PadDef
    {
        public float x;
        public float z;
        /// <summary>Next to a speaker stone: towers here get the harmony boost.</summary>
        public bool speaker;
    }

    [Serializable]
    public class WaveDef
    {
        public int bars = 16;
        public SpawnDef[] spawns = Array.Empty<SpawnDef>();
    }

    /// <summary><c>count</c> enemies of <c>enemy</c>, the first at <c>bar</c> (0-based inside the wave), then one every <c>every</c> 16ths.</summary>
    [Serializable]
    public class SpawnDef
    {
        public string enemy = "";
        public int count = 1;
        public int bar;
        public int every = 8;
    }
}
