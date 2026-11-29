using System.Collections.Generic;
using UnityEngine;

namespace MusicTowers
{
    /// <summary>
    /// A tower plays one segment (at one tier) and fires only on that segment's notes. The conductor schedules the
    /// sound and calls <see cref="OnHit"/> when it plays, so every shot lands on a note you hear. Roles:
    /// Drums steady single-target hits; Bass splash plus slow; Guitar bursts on chords (one target per chord note);
    /// Keys buff nearby towers while their chords ring; Synth (later) stuns on held notes.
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
        CompiledPattern _pattern, _pending;
        long _activeFrom, _pendingFrom;
        float _buffMult = 1, _buffUntil, _pulse;
        Transform _head;
        Renderer[] _renderers;
        MaterialPropertyBlock _mpb;
        Color _color;

        public const int MaxTier = 3;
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
            var from = runner.NextBarForChanges();
            _activeFrom = from;
            SetPattern(segment, 1, from);
            runner.Conductor.Register(this);
        }

        void OnDestroy()
        {
            if (_runner && _runner.Conductor) _runner.Conductor.Unregister(this);
        }

        /// <summary>New segment or tier. It takes over on the next bar line, so the loop never breaks mid-bar.</summary>
        public void SetPattern(SegmentDef segment, int tier, long fromStep)
        {
            Segment = segment;
            Tier = Mathf.Clamp(tier, 1, Mathf.Min(MaxTier, segment.tiers.Length));
            _pending = _runner.Data.Compile(segment, Tier);
            _pendingFrom = fromStep;
            UpdateTierLook();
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
            var target = _runner.FirstInRange(transform.position, Range, step);
            if (target == null) return;
            Beam(target.transform.position, 0.1f);
            if (target.Damage(2f * mult, step) && hit.HoldSteps > 1)
                target.Stun(hit.HoldSteps * (float)_runner.Conductor.Clock.SecondsPerStep);
        }

        public void Buff(float mult, float seconds)
        {
            if (!Buffed || mult >= _buffMult) _buffMult = mult;
            _buffUntil = Mathf.Max(_buffUntil, Time.time + seconds);
        }

        // ------------------------------------------------------------------ look

        void BuildLook()
        {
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
            _mpb = new MaterialPropertyBlock();
        }

        readonly List<GameObject> _tierPips = new();

        void UpdateTierLook()
        {
            foreach (var p in _tierPips) Destroy(p);
            _tierPips.Clear();
            for (var i = 0; i < Tier; i++)
            {
                var angle = (i - (Tier - 1) / 2f) * 0.5f;
                var pos = new Vector3(Mathf.Sin(angle) * 0.75f, 0.52f, -Mathf.Cos(angle) * 0.75f);
                _tierPips.Add(Look.Shape(PrimitiveType.Sphere, transform, pos, Vector3.one * 0.16f, Look.Hex("#fff3b0")));
            }
        }

        void Update()
        {
            // Pulse and glow on each hit; a soft green glow while buffed by keys.
            _pulse = Mathf.MoveTowards(_pulse, 0, Time.deltaTime * 6);
            var s = 1 + 0.18f * _pulse;
            _head.localScale = new Vector3(s, 1 + 0.25f * _pulse, s);
            var glow = _color * (_pulse * 1.2f) + (Buffed ? new Color(0.1f, 0.35f, 0.15f) : Color.clear);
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
            lr.SetPosition(0, transform.position + Vector3.up * 1.2f);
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
