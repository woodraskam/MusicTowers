using System;
using System.Collections.Generic;
using UnityEngine;

namespace MusicTowers
{
    /// <summary>
    /// A tower plays one segment (at one tier) and fires only on that segment's notes. The conductor schedules the
    /// sound and calls <see cref="OnHit"/> when it plays, so every shot lands on a note you hear. Roles:
    /// Drums steady single-target hits; Bass splash plus slow; Guitar bursts on chords (one target per chord note);
    /// Keys buff nearby towers while their chords ring; Synth stuns and knocks back on held notes.
    /// </summary>
    public sealed class Tower : MonoBehaviour, IBeatPlayer
    {
        public Instrument Instrument { get; private set; }
        public SegmentDef Segment { get; private set; }
        public int Tier { get; private set; }
        public Pad Pad { get; private set; }
        public float Range { get; private set; }
        /// <summary>Groove spent on this tower so far (placement, upgrades, swaps).</summary>
        public int Spent;

        LevelRunner _runner;
        CompiledPattern _pattern, _pending, _committed;
        readonly int[] _choices = new int[MaxTier];
        long _activeFrom, _pendingFrom;
        float _buffMult = 1, _buffUntil, _pulse;
        Transform _head;
        Renderer[] _renderers;
        MaterialPropertyBlock _mpb;
        Color _color;

        public const int MaxTier = 3;
        /// <summary>The Meshy towers are built at real size (2-3 m); drawn a little larger to read from the tower camera.</summary>
        public const float ModelScale = 1.4f;

        /// <summary>The upgrade combo picked at each tier (index tier - 1; tier 1 has no choice).</summary>
        public IReadOnlyList<int> Choices => _choices;

        /// <summary>The upgrade option playing as a preview (sound only), or -1.</summary>
        public int PreviewOption { get; private set; } = -1;

        public int MaxTierForSegment => Mathf.Min(MaxTier, Segment.tiers.Length);

        /// <summary>
        /// The combos the next upgrade offers (three drawn at random from the tier's pool each time the tower changes), or
        /// null at max tier. Indices into this array are what <see cref="Preview"/> and <see cref="LevelRunner.Upgrade"/> take.
        /// </summary>
        public OptionDef[] NextOptions { get; private set; }
        int[] _offer = Array.Empty<int>();

        /// <summary>The tier's real option index for an offered card.</summary>
        public int OfferedOption(int offerIndex) => offerIndex >= 0 && offerIndex < _offer.Length ? _offer[offerIndex] : 0;

        public const int OffersPerUpgrade = 3;

        void RollOffer()
        {
            if (Tier >= MaxTierForSegment)
            {
                NextOptions = null;
                _offer = Array.Empty<int>();
                return;
            }
            var next = Segment.tiers[Tier];
            if (next.options is not { Length: > 0 } all)
            {
                NextOptions = new[] { new OptionDef { name = "Add notes", lanes = next.lanes } };
                _offer = new[] { 0 };
                return;
            }
            var idx = new List<int>();
            for (var i = 0; i < all.Length; i++) idx.Add(i);
            for (var i = idx.Count - 1; i > 0; i--)
            {
                var j = _runner.Rng.Next(i + 1);
                (idx[i], idx[j]) = (idx[j], idx[i]);
            }
            _offer = idx.GetRange(0, Math.Min(OffersPerUpgrade, idx.Count)).ToArray();
            NextOptions = Array.ConvertAll(_offer, i => all[i]);
        }
        public const float SpeakerBoost = 1.15f;

        /// <summary>The pattern currently heard (null until the tower's first bar starts).</summary>
        public CompiledPattern Pattern => _pattern;

        /// <summary>The pattern that will be playing at a step (looks past a pending swap), for the beat-track bar.</summary>
        public CompiledPattern PatternFor(long step)
        {
            if (step < _activeFrom) return null;
            if (_pending != null && step >= _pendingFrom) return _pending;
            return _pattern;
        }

        public bool Buffed => Time.time < _buffUntil;
        public float DamageMultiplier => (Buffed ? _buffMult : 1f) * (Pad.Def.speaker ? SpeakerBoost : 1f);

        public void Init(LevelRunner runner, Pad pad, SegmentDef segment)
        {
            _runner = runner;
            Pad = pad;
            Instrument = segment.Instrument;
            _color = Look.InstrumentColor(Instrument);
            Range = Instrument switch
            {
                Instrument.Drums => 6f,
                Instrument.Bass => 5f,
                Instrument.Guitar => 6.5f,
                Instrument.Keys => 5f,
                _ => 5.5f,
            };
            name = $"{Instrument} tower";
            BuildLook();
            var from = runner.NextBeatForChanges();
            _activeFrom = from;
            SetPattern(segment, 1, from);
            runner.Conductor.Register(this);
        }

        void OnDestroy()
        {
            if (_runner && _runner.Conductor) _runner.Conductor.Unregister(this);
        }

        /// <summary>New segment or tier from <paramref name="fromStep"/> (a beat line); loops stay aligned to the song.</summary>
        /// <param name="choice">For an upgrade: which of the new tier's options to add (kept for later swaps).</param>
        public void SetPattern(SegmentDef segment, int tier, long fromStep, int choice = -1)
        {
            Segment = segment;
            Tier = Mathf.Clamp(tier, 1, Mathf.Min(MaxTier, segment.tiers.Length));
            if (choice >= 0) _choices[Tier - 1] = choice;
            _committed = _runner.Data.Compile(segment, Tier, _choices);
            _pending = _committed;
            _pendingFrom = fromStep;
            PreviewOption = -1;
            RollOffer();
            UpdateTierLook();
        }

        /// <summary>
        /// Hear an upgrade option in the live mix from the next beat, before paying for it. Sound only: the tower keeps
        /// firing on its current notes until the upgrade is accepted.
        /// </summary>
        public void Preview(int option)
        {
            if (Tier >= MaxTierForSegment) return;
            var choices = (int[])_choices.Clone();
            choices[Tier] = OfferedOption(option);
            _pending = _runner.Data.Compile(Segment, Tier + 1, choices);
            _pendingFrom = Math.Max(_runner.NextBeatForChanges(), _activeFrom);
            PreviewOption = option;
        }

        /// <summary>Back to the current track from the next beat.</summary>
        public void EndPreview()
        {
            if (PreviewOption < 0) return;
            _pending = _committed;
            _pendingFrom = Math.Max(_runner.NextBeatForChanges(), _activeFrom);
            PreviewOption = -1;
        }

        public CompiledPattern PatternAt(long step)
        {
            if (step < _activeFrom) return null;
            if (_pending != null && step >= _pendingFrom)
            {
                _pattern = _pending;
                _pending = null;
            }
            return _pattern;
        }

        public void OnHit(StepHit hit, long step)
        {
            // While previewing, the preview's extra notes are heard but don't shoot.
            if (PreviewOption >= 0 && (hit = _committed?.HitAt(step)) == null) return;
            _pulse = hit.Accent ? 1.3f : 1f;
            var mult = DamageMultiplier;
            switch (Instrument)
            {
                case Instrument.Drums: FireDrums(hit, step, mult); break;
                case Instrument.Bass: FireBass(hit, step, mult); break;
                case Instrument.Guitar: FireGuitar(hit, step, mult); break;
                case Instrument.Keys: FireKeys(hit); break;
                case Instrument.Synth: FireSynth(hit, step, mult); break;
            }
        }

        // ------------------------------------------------------------------ roles

        static float DrumWeight(string sample) => sample switch
        {
            "kick" => 4f,
            "snare" => 5f,
            "tom" => 3f,
            "crash" => 6f,
            "hat" => 1.5f,
            _ => 2f,
        };

        void FireDrums(StepHit hit, long step, float mult)
        {
            var target = _runner.FirstInRange(transform.position, Range, step);
            if (target == null) return;
            float dmg = 0;
            foreach (var n in hit.Notes) dmg += DrumWeight(n.Sample) * (n.Accent ? 1.5f : 1f);
            Beam(target.transform.position, 0.06f);
            target.Damage(dmg * mult, step);
        }

        void FireBass(StepHit hit, long step, float mult)
        {
            var target = _runner.FirstInRange(transform.position, Range, step);
            if (target == null) return;
            const float splash = 1.8f;
            var dmg = 3.2f * hit.ChordSize * (hit.Accent ? 1.4f : 1f) * mult;
            var slowFor = hit.HoldSteps * (float)_runner.Conductor.Clock.SecondsPerStep + 0.3f;
            var center = target.transform.position;
            Beam(center, 0.12f);
            Ring(center, splash, 0.18f);
            foreach (var e in _runner.InRadius(center, splash))
            {
                if (e.Damage(dmg, step)) e.Slow(0.55f, slowFor);
            }
        }

        void FireGuitar(StepHit hit, long step, float mult)
        {
            // One target per note in the hit: a power chord is a three-way burst, a single chug one weak shot.
            var chord = hit.ChordSize >= 3;
            var targets = _runner.FirstNInRange(transform.position, Range, step, hit.ChordSize);
            var dmg = (chord ? 4.5f : 2.2f) * (hit.Accent ? 1.3f : 1f) * mult;
            foreach (var t in targets)
            {
                Beam(t.transform.position, chord ? 0.1f : 0.05f);
                t.Damage(dmg, step);
            }
        }

        void FireKeys(StepHit hit)
        {
            // Support: buff every other tower in the aura while the chord rings.
            var seconds = hit.HoldSteps * (float)_runner.Conductor.Clock.SecondsPerStep + 0.15f;
            var amount = hit.ChordSize >= 3 ? 1.3f : 1.12f;
            Ring(transform.position, Range, 0.35f);
            foreach (var t in _runner.Towers)
                if (t != this && Vector3.Distance(t.transform.position, transform.position) <= Range)
                    t.Buff(amount, seconds);
        }

        void FireSynth(StepHit hit, long step, float mult)
        {
            // Crowd control: every note zaps the lead enemy; a held note sends out a wave that stuns everything in a
            // small radius for as long as it rings and knocks it back down the path (more notes in the chord, bigger push).
            var target = _runner.FirstInRange(transform.position, Range, step);
            if (target == null) return;
            Beam(target.transform.position, 0.1f);
            if (hit.HoldSteps <= 1)
            {
                target.Damage(2.5f * mult, step);
                return;
            }
            const float radius = 2.2f;
            var seconds = Mathf.Min(1.6f, hit.HoldSteps * (float)_runner.Conductor.Clock.SecondsPerStep);
            var push = 0.5f + 0.25f * hit.ChordSize;
            var center = target.transform.position;
            Ring(center, radius, 0.3f);
            foreach (var e in _runner.InRadius(center, radius))
            {
                if (!e.Damage(1.5f * mult, step)) continue;
                e.Stun(seconds);
                e.Knockback(push);
            }
        }

        public void Buff(float mult, float seconds)
        {
            if (!Buffed || mult >= _buffMult) _buffMult = mult;
            _buffUntil = Mathf.Max(_buffUntil, Time.time + seconds);
        }

        // ------------------------------------------------------------------ look

        void BuildLook()
        {
            // Clicks on the tower body select its pad (the pad's own collider is a flat disc under it).
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 1.5f, 0);
            col.height = 3f;
            col.radius = 1f;
            _mpb = new MaterialPropertyBlock();

            // The Meshy model for the tier, swapped by UpdateTierLook; primitives if the prefabs aren't built yet.
            if (TowerArt.Load(Instrument, 1) != null)
            {
                _usesModels = true;
                _head = new GameObject("Head").transform;
                _head.SetParent(transform, false);
                _head.localPosition = new Vector3(0, 0.12f, 0);
                _renderers = new Renderer[0];
                return;
            }

            Look.Shape(PrimitiveType.Cylinder, transform, new Vector3(0, 0.25f, 0), new Vector3(1.3f, 0.25f, 1.3f), new Color(0.22f, 0.2f, 0.24f));
            _head = new GameObject("Head").transform;
            _head.SetParent(transform, false);
            _head.localPosition = new Vector3(0, 0.5f, 0);
            switch (Instrument)
            {
                case Instrument.Drums:
                    Look.Shape(PrimitiveType.Cylinder, _head, new Vector3(0, 0.35f, 0), new Vector3(1.0f, 0.35f, 1.0f), _color);
                    Look.Shape(PrimitiveType.Cylinder, _head, new Vector3(0, 0.71f, 0), new Vector3(0.95f, 0.02f, 0.95f), Color.white);
                    break;
                case Instrument.Bass:
                    Look.Shape(PrimitiveType.Cube, _head, new Vector3(0, 0.6f, 0), new Vector3(0.9f, 1.2f, 0.7f), _color);
                    Look.Shape(PrimitiveType.Cylinder, _head, new Vector3(0, 0.6f, -0.36f), new Vector3(0.6f, 0.02f, 0.6f), new Color(0.1f, 0.1f, 0.12f))
                        .transform.localRotation = Quaternion.Euler(90, 0, 0);
                    break;
                case Instrument.Guitar:
                    Look.Shape(PrimitiveType.Cube, _head, new Vector3(0, 0.35f, 0), new Vector3(0.8f, 0.7f, 0.25f), _color);
                    Look.Shape(PrimitiveType.Cube, _head, new Vector3(0, 1.0f, 0), new Vector3(0.12f, 0.8f, 0.12f), new Color(0.35f, 0.22f, 0.12f));
                    break;
                case Instrument.Keys:
                    Look.Shape(PrimitiveType.Cube, _head, new Vector3(0, 0.3f, 0), new Vector3(1.3f, 0.25f, 0.6f), _color);
                    Look.Shape(PrimitiveType.Cube, _head, new Vector3(0, 0.44f, -0.08f), new Vector3(1.15f, 0.04f, 0.3f), Color.white);
                    break;
                default:
                    Look.Shape(PrimitiveType.Sphere, _head, new Vector3(0, 0.5f, 0), Vector3.one * 0.8f, _color);
                    break;
            }
            _renderers = _head.GetComponentsInChildren<Renderer>();
        }

        readonly List<GameObject> _tierPips = new();
        bool _usesModels;
        int _modelStage = -1;
        GameObject _model;
        float _modelHeight = 2f;

        float PipRadius => _usesModels ? 1.35f : 0.75f;

        void UpdateTierLook()
        {
            if (_usesModels && TowerArt.StageForTier(Tier) != _modelStage && TowerArt.Load(Instrument, Tier) is { } prefab)
            {
                if (_model) Destroy(_model);
                _modelStage = TowerArt.StageForTier(Tier);
                _model = Instantiate(prefab, _head, false);
                _model.transform.localPosition = Vector3.zero;
                _model.transform.localRotation = Quaternion.identity;
                _model.transform.localScale = Vector3.one * ModelScale;
                _renderers = _model.GetComponentsInChildren<Renderer>();
                var bounds = new Bounds(transform.position, Vector3.zero);
                foreach (var r in _renderers) bounds.Encapsulate(r.bounds);
                _modelHeight = Mathf.Max(1f, bounds.max.y - transform.position.y);
                _pulse = 1.5f; // a pop when the upgrade lands
            }

            foreach (var p in _tierPips) Destroy(p);
            _tierPips.Clear();
            for (var i = 0; i < Tier; i++)
            {
                var angle = (i - (Tier - 1) / 2f) * 0.5f;
                var pos = new Vector3(Mathf.Sin(angle) * PipRadius, _usesModels ? 0.2f : 0.52f, -Mathf.Cos(angle) * PipRadius);
                _tierPips.Add(Look.Shape(PrimitiveType.Sphere, transform, pos, Vector3.one * 0.16f, Look.Hex("#fff3b0")));
            }
        }

        void Update()
        {
            // Pulse and glow on each hit; a soft green glow while buffed by keys.
            _pulse = Mathf.MoveTowards(_pulse, 0, Time.deltaTime * 6);
            var s = 1 + (_usesModels ? 0.06f : 0.18f) * _pulse;
            _head.localScale = new Vector3(s, 1 + (_usesModels ? 0.1f : 0.25f) * _pulse, s);
            var glow = _color * (_pulse * (_usesModels ? 0.35f : 1.2f)) + (Buffed ? new Color(0.1f, 0.35f, 0.15f) : Color.clear);
            foreach (var r in _renderers)
            {
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(Look.EmissionId, glow);
                r.SetPropertyBlock(_mpb);
            }
        }

        void Beam(Vector3 to, float width)
        {
            var go = new GameObject("Beam");
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = Look.GlowMaterial(_color);
            lr.positionCount = 2;
            lr.SetPosition(0, transform.position + Vector3.up * (_usesModels ? _modelHeight * 0.6f : 1.2f));
            lr.SetPosition(1, to + Vector3.up * 0.4f);
            lr.startWidth = width;
            lr.endWidth = width * 0.6f;
            lr.startColor = lr.endColor = _color;
            Destroy(go, 0.09f);
        }

        void Ring(Vector3 center, float radius, float seconds)
        {
            var go = Look.Shape(PrimitiveType.Cylinder, null, center + Vector3.up * 0.05f, new Vector3(0.2f, 0.01f, 0.2f), _color, name: "Ring");
            go.GetComponent<Renderer>().sharedMaterial = Look.GlowMaterial(_color * 0.5f);
            go.AddComponent<RingFx>().Play(radius * 2, seconds);
        }
    }

    /// <summary>Expanding flat disc for splashes and auras.</summary>
    public sealed class RingFx : MonoBehaviour
    {
        float _size, _seconds, _t;

        public void Play(float size, float seconds)
        {
            _size = size;
            _seconds = Mathf.Max(0.05f, seconds);
        }

        void Update()
        {
            _t += Time.deltaTime / _seconds;
            var d = Mathf.Lerp(0.2f, _size, Mathf.Sqrt(Mathf.Clamp01(_t)));
            transform.localScale = new Vector3(d, 0.01f, d);
            if (_t >= 1) Destroy(gameObject);
        }
    }
}
