using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MusicTowers
{
    /// <summary>A tower spot. Pads next to a speaker stone give their tower the harmony boost.</summary>
    public sealed class Pad : MonoBehaviour
    {
        public int Index;
        public PadDef Def;
        public Tower Tower;
    }

    public enum LevelState
    {
        Build,
        Wave,
        Won,
        Lost,
    }

    /// <summary>
    /// One level: waves on the song clock, Groove (in-level money), the fans (lives), and the towers. The song
    /// never stops between waves: build breaks are bars of the same loop, and waves start on bar lines.
    /// </summary>
    public sealed class LevelRunner : MonoBehaviour
    {
        public DesignData Data { get; private set; }
        public Conductor Conductor { get; private set; }
        public PathLine Path { get; private set; }
        public MoshCrowd Crowd { get; private set; }
        public LevelState State { get; private set; } = LevelState.Build;
        public int Groove { get; private set; }
        public int Fans { get; private set; }
        public int StartFans { get; private set; }
        /// <summary>The wave playing, or the next one during a build break (0-based).</summary>
        public int WaveIndex { get; private set; }
        public long NextWaveStep { get; private set; }
        public long WaveEndStep { get; private set; }
        public int Kills { get; private set; }
        public int Leaks { get; private set; }
        public bool Hard { get; private set; }
        public string Message;

        public readonly List<Tower> Towers = new();
        public readonly List<Enemy> Enemies = new();
        public readonly List<Pad> Pads = new();

        readonly List<SpawnAt> _spawns = new();
        int _nextSpawn;
        Transform _enemyRoot;

        public int WaveCount => Data.Level.waves.Length;

        public void Init(DesignData data, Conductor conductor, PathLine path, MoshCrowd crowd, bool hard)
        {
            Data = data;
            Conductor = conductor;
            Path = path;
            Crowd = crowd;
            Hard = hard;
            Rng = new System.Random(Seed());
            if (data.Level.progressions is { Length: > 0 } progs)
                data.Progression = progs[Rng.Next(progs.Length)];
            Debug.Log($"[MusicTowers] Seed {_seed}, progression {data.Progression?.name ?? "none"}");
            Groove = data.Level.startGroove;
            StartFans = Fans = hard ? data.Level.fansHard : data.Level.fans;
            crowd.SetFans(Fans);
            _enemyRoot = new GameObject("Enemies").transform;
            NextWaveStep = (long)data.Level.breakBars * BeatClock.StepsPerBar;
            conductor.StepStarted += OnStep;
        }

        void OnDestroy()
        {
            if (Conductor) Conductor.StepStarted -= OnStep;
        }

        // ------------------------------------------------------------------ waves

        void OnStep(long step)
        {
            if (State == LevelState.Lost || State == LevelState.Won) return;

            // The song pays as it plays: Groove on every bar line, more for every tower in the band.
            if (step > 0 && BeatClock.IsBar(step))
                Groove += Data.Level.groovePerBar + Data.Level.groovePerTowerBar * Towers.Count;

            if (State == LevelState.Build && WaveIndex < WaveCount && step >= NextWaveStep)
                StartWave(step);

            while (_nextSpawn < _spawns.Count && _spawns[_nextSpawn].Step <= step)
                Spawn(_spawns[_nextSpawn++].Enemy);

            if (State == LevelState.Wave && step >= WaveEndStep)
                EndWave(step);

            if (State == LevelState.Build && WaveIndex >= WaveCount && Enemies.Count == 0)
                Finish(true);

            Conductor.Metronome = Towers.Count == 0;
        }

        void StartWave(long step)
        {
            var wave = Data.Level.waves[WaveIndex];
            _spawns.Clear();
            _spawns.AddRange(WavePlan.Spawns(wave, step));
            _nextSpawn = 0;
            WaveEndStep = step + WavePlan.LengthSteps(wave);
            State = LevelState.Wave;
            Message = WaveIndex == WaveCount - 1 ? "Final wave: the headliner is here!" : $"Wave {WaveIndex + 1}";
        }

        void EndWave(long step)
        {
            // Anything not spawned yet (the plan clips spawns to the wave) is dropped.
            _nextSpawn = _spawns.Count;
            WaveIndex++;
            State = LevelState.Build;
            var unlockedNow = Data.Level.synthUnlockWave > 0 && WaveIndex == Data.Level.synthUnlockWave;
            NextWaveStep = step + (long)Data.Level.breakBars * BeatClock.StepsPerBar;
            Message = WaveIndex < WaveCount ? $"Build break: wave {WaveIndex + 1} in {Data.Level.breakBars} bars" : "Clear the stage!";
            if (unlockedNow)
            {
                Message = "Synth unlocked! Its held notes stun and knock enemies back.";
                Unlocked?.Invoke(Instrument.Synth);
                Debug.Log("[MusicTowers] Synth unlocked after wave " + WaveIndex);
            }
        }

        /// <summary>Raised when an instrument unlocks mid-level (the HUD plays a fanfare).</summary>
        public event System.Action<Instrument> Unlocked;

        /// <summary>Drums, bass, guitar and keys are always open; the synth opens after the level's unlock wave.</summary>
        public bool IsUnlocked(Instrument instrument) => instrument != Instrument.Synth
            || Data.Level.synthUnlockWave == 0
            || Data.Level.synthUnlockWave > 0 && WaveIndex >= Data.Level.synthUnlockWave;

        /// <summary>Skip the rest of the build break: the next wave starts on the next bar line.</summary>
        public void CallWaveNow()
        {
            if (State != LevelState.Build || WaveIndex >= WaveCount) return;
            NextWaveStep = BeatClock.NextBarStart(Conductor.CurrentStep + 1);
        }

        void Spawn(string id)
        {
            if (!Data.Enemies.TryGetValue(id, out var def))
            {
                Debug.LogWarning("[MusicTowers] Unknown enemy " + id);
                return;
            }
            var go = new GameObject(id);
            go.transform.SetParent(_enemyRoot, false);
            var e = go.AddComponent<Enemy>();
            e.Init(def, Path, this, (Hard ? 1.25f : 1f) * (1f + Data.Level.healthPerWave * WaveIndex));
            Enemies.Add(e);
        }

        public void OnKilled(Enemy e)
        {
            Enemies.Remove(e);
            Groove += e.Def.reward;
            Kills++;
        }

        public void OnLeaked(Enemy e)
        {
            Enemies.Remove(e);
            if (State == LevelState.Lost) return;
            Leaks++;
            var lost = Mathf.Min(Fans, e.Def.leak);
            Fans -= lost;
            Crowd.ScareOff(lost);
            if (Fans <= 0) Finish(false);
        }

        void Finish(bool won)
        {
            State = won ? LevelState.Won : LevelState.Lost;
            Message = won ? $"Encore! {Stars} star{(Stars == 1 ? "" : "s")}" : "The crowd went home.";
            if (!won)
            {
                foreach (var t in Towers) Conductor.Unregister(t);
                Conductor.Metronome = false;
            }
        }

        /// <summary>Stars from fans kept (harmony bonuses join this later): 3 at 90%+, 2 at 50%+, else 1.</summary>
        public int Stars
        {
            get
            {
                if (State != LevelState.Won) return 0;
                var kept = Fans / (float)StartFans;
                return kept >= 0.9f ? 3 : kept >= 0.5f ? 2 : 1;
            }
        }

        // ------------------------------------------------------------------ towers

        /// <summary>The first bar line far enough ahead that its sounds haven't been scheduled yet.</summary>
        public long NextBarForChanges()
        {
            var clock = Conductor.Clock;
            var scheduledUpTo = clock.StepIndexAt(AudioSettings.dspTime + Conductor.LookAhead) + 1;
            return BeatClock.NextBarStart(System.Math.Max(0, scheduledUpTo));
        }

        /// <summary>The first beat far enough ahead that its sounds haven't been scheduled yet (for previews).</summary>
        public long NextBeatForChanges()
        {
            var scheduledUpTo = System.Math.Max(0, Conductor.Clock.StepIndexAt(AudioSettings.dspTime + Conductor.LookAhead) + 1);
            return (scheduledUpTo + BeatClock.StepsPerBeat - 1) / BeatClock.StepsPerBeat * BeatClock.StepsPerBeat;
        }

        public bool CanAfford(int cost) => Groove >= cost;

        // ------------------------------------------------------------------ build preview

        BuildPreviewPlayer _buildPreview;

        /// <summary>
        /// Plays a segment's first tier in the live mix from the next beat, sound only, so the player hears a new tower
        /// before buying it. Pass null to stop. Placing a tower stops it too (the tower itself then joins on the next beat).
        /// </summary>
        public void PreviewBuild(SegmentDef segment)
        {
            if (segment == _buildPreview?.Segment) return;
            if (_buildPreview != null) Conductor.Unregister(_buildPreview);
            _buildPreview = null;
            if (segment == null || State is LevelState.Won or LevelState.Lost) return;
            _buildPreview = new BuildPreviewPlayer(segment, Data.Compile(segment, 1), NextBeatForChanges());
            Conductor.Register(_buildPreview);
            Debug.Log($"[MusicTowers] Build preview: {segment.Instrument} {segment.name} from step {_buildPreview.From}");
        }

        sealed class BuildPreviewPlayer : IBeatPlayer
        {
            public readonly SegmentDef Segment;
            readonly CompiledPattern _pattern;
            readonly long _from;
            public long From => _from;

            public BuildPreviewPlayer(SegmentDef segment, CompiledPattern pattern, long from)
            {
                Segment = segment;
                _pattern = pattern;
                _from = from;
            }

            public Instrument Instrument => Segment.Instrument;
            public CompiledPattern PatternAt(long step) => step >= _from ? _pattern : null;
            public void OnHit(StepHit hit, long step) { } // heard, never fired
        }

        // ------------------------------------------------------------------ variety

        /// <summary>This play's randomness: the chord progression, build offers and upgrade combos. <c>-seed N</c> repeats a play.</summary>
        public System.Random Rng { get; private set; }
        int _seed;

        int Seed()
        {
            var args = System.Environment.GetCommandLineArgs();
            var i = System.Array.IndexOf(args, "-seed");
            _seed = i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var s) ? s : System.Environment.TickCount & 0x7fffffff;
            return _seed;
        }

        public const int BuildOffers = 3;
        readonly Dictionary<Instrument, List<SegmentDef>> _offers = new();

        /// <summary>
        /// The segments a new tower of this instrument can start with: three drawn at random from the library, redrawn
        /// after each one is placed, so every band (and every play) comes out different.
        /// </summary>
        public IReadOnlyList<SegmentDef> BuildOffer(Instrument instrument)
        {
            if (_offers.TryGetValue(instrument, out var offer)) return offer;
            offer = Data.SegmentsByInstrument.TryGetValue(instrument, out var all) ? all.OrderBy(_ => Rng.Next()).Take(BuildOffers).ToList() : new List<SegmentDef>();
            _offers[instrument] = offer;
            return offer;
        }
        public bool CanSwap => State == LevelState.Build;

        public static int UpgradeCost(Tower t) => t.Tier >= Mathf.Min(Tower.MaxTier, t.Segment.tiers.Length) ? -1 : t.Segment.tiers[t.Tier].cost;

        public Tower Place(Pad pad, SegmentDef segment)
        {
            if (pad.Tower != null || !CanAfford(segment.cost) || State is LevelState.Lost or LevelState.Won) return null;
            PreviewBuild(null);
            Groove -= segment.cost;
            var go = new GameObject("Tower");
            go.transform.position = pad.transform.position;
            var t = go.AddComponent<Tower>();
            t.Init(this, pad, segment);
            t.Spent = segment.cost;
            pad.Tower = t;
            Towers.Add(t);
            _offers.Remove(segment.Instrument); // the next tower of this kind gets a fresh pick
            Conductor.Metronome = false;
            return t;
        }

        /// <summary>
        /// Buy the next tier with one of its combos. A previewed option is already in the mix, so it stays from the next
        /// beat, like a new tower or a swap. Loops index the song step, so joining mid-loop stays in time.
        /// </summary>
        public bool Upgrade(Tower t, int option = 0)
        {
            var cost = UpgradeCost(t);
            if (cost < 0 || !CanAfford(cost)) return false;
            Groove -= cost;
            t.Spent += cost;
            t.SetPattern(t.Segment, t.Tier + 1, NextBeatForChanges(), t.OfferedOption(option));
            return true;
        }

        /// <summary>Swap to another segment of the same instrument, keeping the tier. Build breaks only.</summary>
        public bool Swap(Tower t, SegmentDef segment)
        {
            if (!CanSwap || segment == t.Segment || segment.Instrument != t.Instrument || !CanAfford(Data.Level.swapFee)) return false;
            Groove -= Data.Level.swapFee;
            t.Spent += Data.Level.swapFee;
            t.SetPattern(segment, t.Tier, NextBeatForChanges());
            return true;
        }

        // ------------------------------------------------------------------ targeting

        public Enemy FirstInRange(Vector3 from, float range, long step)
        {
            Enemy best = null;
            foreach (var e in Enemies)
            {
                if (!e.CanBeHit(step) || Flat(e.transform.position - from) > range) continue;
                if (best == null || e.Distance > best.Distance) best = e;
            }
            return best;
        }

        public List<Enemy> FirstNInRange(Vector3 from, float range, long step, int n) =>
            Enemies.Where(e => e.CanBeHit(step) && Flat(e.transform.position - from) <= range)
                .OrderByDescending(e => e.Distance).Take(n).ToList();

        public List<Enemy> InRadius(Vector3 center, float radius) =>
            Enemies.Where(e => Flat(e.transform.position - center) <= radius).ToList();

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        /// <summary>0-1: how full the song is (towers and tiers), which makes the crowd rowdier.</summary>
        public float SongFullness => Mathf.Clamp01(Towers.Sum(t => t.Tier) / 18f);
    }
}
