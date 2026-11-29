using System;
using System.Collections.Generic;
using UnityEngine;

namespace MusicTowers
{
    /// <summary>Anything that plays a looping pattern on the song clock (a tower, the metronome).</summary>
    public interface IBeatPlayer
    {
        /// <summary>The pattern to play at this song step, or null to stay silent (not placed yet, between swaps).</summary>
        CompiledPattern PatternAt(long step);

        Instrument Instrument { get; }

        /// <summary>Called on the main thread when the hit's sound actually starts (dspTime has reached it).</summary>
        void OnHit(StepHit hit, long step);
    }

    /// <summary>
    /// The song clock. Time comes from AudioSettings.dspTime, never Time.time, so the music cannot drift from the
    /// frame rate. Every frame it schedules the sounds of the next <see cref="LookAhead"/> seconds sample-accurately
    /// with AudioSource.PlayScheduled, and remembers each hit; when dspTime reaches a hit it calls the player's
    /// <see cref="IBeatPlayer.OnHit"/>, so a tower fires on the very note you hear. The same compiled pattern drives
    /// both, so sound and gameplay can't disagree.
    /// </summary>
    public sealed class Conductor : MonoBehaviour
    {
        /// <summary>How far ahead sounds are scheduled. Bigger survives frame hitches; smaller reacts faster to new towers.</summary>
        public const double LookAhead = 0.12;
        const double StartDelay = 0.25;
        const int VoiceCount = 128;
        const double Release = 0.08;

        public BeatClock Clock { get; private set; }
        public bool Running { get; private set; }
        /// <summary>The last step whose start time has passed (-1 before the song starts).</summary>
        public long CurrentStep { get; private set; } = -1;
        public double SongTime => Running ? AudioSettings.dspTime - Clock.StartTime : 0;

        /// <summary>Fired once per 16th as it starts, before that step's tower hits.</summary>
        public event Action<long> StepStarted;

        /// <summary>A soft hat on each beat, so the first build break isn't silent.</summary>
        public bool Metronome = true;
        public float MasterVolume = 0.8f;

        readonly List<IBeatPlayer> _players = new();
        readonly Queue<PendingHit> _pending = new();
        readonly AudioSource[] _voices = new AudioSource[VoiceCount];
        readonly double[] _busyUntil = new double[VoiceCount];
        DesignData _data;
        SampleBank _bank;
        long _nextScheduleStep;

        struct PendingHit
        {
            public double Time;
            public long Step;
            public IBeatPlayer Player;
            public StepHit Hit;
        }

        public void Begin(double bpm, DesignData data, SampleBank bank)
        {
            _data = data;
            _bank = bank;
            for (var i = 0; i < VoiceCount; i++)
            {
                var go = new GameObject("Voice " + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0;
                _voices[i] = src;
            }
            Clock = new BeatClock(bpm, AudioSettings.dspTime + StartDelay);
            _nextScheduleStep = 0;
            CurrentStep = -1;
            Running = true;
        }

        public void Stop()
        {
            Running = false;
            foreach (var v in _voices) if (v) v.Stop();
            _pending.Clear();
        }

        public void Register(IBeatPlayer p)
        {
            if (!_players.Contains(p)) _players.Add(p);
        }

        public void Unregister(IBeatPlayer p) => _players.Remove(p);

        void Update()
        {
            if (!Running) return;
            var now = AudioSettings.dspTime;

            // 1. Schedule the sounds for every step that starts inside the look-ahead window.
            while (Clock.TimeOfStep(_nextScheduleStep) < now + LookAhead)
            {
                ScheduleStep(_nextScheduleStep);
                _nextScheduleStep++;
            }

            // 2. Announce the steps that have started (waves, crowd, beat bar).
            var current = Clock.StepIndexAt(now);
            while (CurrentStep < current)
            {
                CurrentStep++;
                StepStarted?.Invoke(CurrentStep);
            }

            // 3. Fire the hits whose sound is now playing.
            while (_pending.Count > 0 && _pending.Peek().Time <= now)
            {
                var h = _pending.Dequeue();
                if (_players.Contains(h.Player))
                    h.Player.OnHit(h.Hit, h.Step);
            }
        }

        void ScheduleStep(long step)
        {
            var time = Clock.TimeOfStep(step);
            var any = false;
            foreach (var p in _players)
            {
                var hit = p.PatternAt(step)?.HitAt(step);
                if (hit == null) continue;
                any = true;
                var inst = _data.Instruments[p.Instrument];
                foreach (var n in hit.Notes)
                    PlayNote(_bank.Get(p.Instrument, n.Sample), time, n, inst);
                _pending.Enqueue(new PendingHit { Time = time, Step = step, Player = p, Hit = hit });
            }

            if (Metronome && !any && BeatClock.IsBeat(step))
            {
                var accent = BeatClock.IsBar(step);
                PlayNote(_bank.Get(Instrument.Drums, "hat"), time,
                    new NoteEvent { Sample = "hat", Velocity = accent ? 0.35f : 0.2f }, _data.Instruments[Instrument.Drums]);
            }
        }

        void PlayNote(AudioClip clip, double time, NoteEvent n, InstrumentDef inst)
        {
            if (clip == null) return;
            var pitch = MusicTheory.PitchRatio(n.Semitones);
            var natural = clip.length / pitch;
            // Pitched notes stop at the end of their hold (plus a short release); drums ring out.
            var length = inst.pitched ? Math.Min(natural, n.DurationSteps * Clock.SecondsPerStep + Release) : natural;

            var v = PickVoice(AudioSettings.dspTime);
            var src = _voices[v];
            src.Stop();
            src.clip = clip;
            src.pitch = pitch;
            src.volume = n.Velocity * inst.volume * MasterVolume;
            src.PlayScheduled(time);
            if (length < natural)
                src.SetScheduledEndTime(time + length);
            _busyUntil[v] = time + length;
        }

        /// <summary>A voice that is silent now and has nothing scheduled, else the one that frees up soonest.</summary>
        int PickVoice(double now)
        {
            var best = 0;
            for (var i = 0; i < VoiceCount; i++)
            {
                if (_busyUntil[i] <= now) return i;
                if (_busyUntil[i] < _busyUntil[best]) best = i;
            }
            return best;
        }
    }
}
