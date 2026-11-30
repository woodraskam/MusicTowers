using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MusicTowers
{
    /// <summary>
    /// Reads the JSON in the repo's Design/ folder. In the editor it reads Design/ straight from the project
    /// root, so a saved edit shows up on the next Play. Player builds read a copy in StreamingAssets/Design that
    /// <c>DesignDataBuildStep</c> makes just before the build and removes afterwards.
    /// </summary>
    public sealed class DesignData
    {
        public LevelDef Level;
        public readonly Dictionary<string, SegmentDef> Segments = new();
        /// <summary>Segment ids in file order, per instrument (the HUD lists them in this order).</summary>
        public readonly Dictionary<Instrument, List<SegmentDef>> SegmentsByInstrument = new();
        public readonly Dictionary<Instrument, InstrumentDef> Instruments = new();
        public readonly Dictionary<string, EnemyDef> Enemies = new();

        public static string Root =>
#if UNITY_EDITOR
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Design"));
#else
            Path.Combine(Application.streamingAssetsPath, "Design");
#endif

        public static DesignData Load(string levelId)
        {
            var d = new DesignData();
            d.Level = Read<LevelDef>(Path.Combine("Levels", levelId + ".level.json"));

            foreach (var inst in Read<InstrumentFile>("Instruments.json").instruments)
                d.Instruments[inst.Instrument] = inst;

            foreach (var e in Read<EnemyFile>("Enemies.json").enemies)
                d.Enemies[e.id] = e;

            var segFile = string.IsNullOrEmpty(d.Level.segments) ? d.Level.world : d.Level.segments;
            foreach (var s in Read<SegmentFile>(Path.Combine("Segments", segFile + ".segments.json")).Resolve().segments)
            {
                d.Segments[s.id] = s;
                if (!d.SegmentsByInstrument.TryGetValue(s.Instrument, out var list))
                    d.SegmentsByInstrument[s.Instrument] = list = new List<SegmentDef>();
                list.Add(s);
            }
            return d;
        }

        /// <summary>The chord loop this play uses (picked by the level runner), or null for the key root only.</summary>
        public ProgressionDef Progression;

        public CompiledPattern Compile(SegmentDef segment, int tier, IReadOnlyList<int> choices = null) =>
            PatternCompiler.Compile(segment, tier, Instruments[segment.Instrument], Level.key, Level.scale, choices, Progression?.chords);

        static T Read<T>(string relative)
        {
            var path = Path.Combine(Root, relative);
            if (!File.Exists(path))
                throw new FileNotFoundException($"Design file missing: {path}");
            try
            {
                return JsonUtility.FromJson<T>(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                throw new FormatException($"Couldn't read {relative}: {e.Message}", e);
            }
        }

        public static Color ParseColor(string hex, Color fallback) =>
            ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;
    }
}
