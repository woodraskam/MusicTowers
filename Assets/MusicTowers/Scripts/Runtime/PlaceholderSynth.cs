using System;
using UnityEngine;

namespace MusicTowers
{
    /// <summary>
    /// Tiny procedural voices so the prototype makes sound before any FM-1 samples are recorded. Each one is
    /// rendered once, at the sample's root note, and pitch-shifted by the conductor exactly like a recording
    /// would be, so swapping in real samples later changes nothing else.
    /// </summary>
    public static class PlaceholderSynth
    {
        public static AudioClip Render(string voice, int rootMidi, string clipName)
        {
            var rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            var freq = 440.0 * Math.Pow(2.0, (rootMidi - 69) / 12.0);
            float[] data = voice switch
            {
                "kick" => Kick(rate),
                "snare" => Snare(rate),
                "hat" => Hat(rate),
                "tom" => Tom(rate),
                "crash" => Crash(rate),
                "bass" => Bass(rate, freq),
                "guitar" => Guitar(rate, freq),
                "keys" => Keys(rate, freq),
                "lead" => Lead(rate, freq),
                _ => Beep(rate, freq),
            };
            Normalize(data, 0.9f);
            var clip = AudioClip.Create(clipName, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float[] Buffer(int rate, double seconds) => new float[(int)(rate * seconds)];

        // A fixed seed: every run sounds the same, which matters when comparing mixes.
        static System.Random _rng = new(1234);
        static float Noise() => (float)(_rng.NextDouble() * 2 - 1);

        static float[] Kick(int rate)
        {
            var d = Buffer(rate, 0.45);
            double phase = 0;
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (double)rate;
                var f = 45 + 110 * Math.Exp(-t * 28);
                phase += 2 * Math.PI * f / rate;
                d[i] = (float)(Math.Sin(phase) * Math.Exp(-t * 7.5) + (t < 0.004 ? Noise() * 0.4 : 0));
            }
            return d;
        }

        static float[] Snare(int rate)
        {
            var d = Buffer(rate, 0.3);
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (double)rate;
                var body = Math.Sin(2 * Math.PI * 185 * t) * Math.Exp(-t * 30);
                d[i] = (float)(body * 0.6 + Noise() * Math.Exp(-t * 16) * 0.8);
            }
            return d;
        }

        static float[] Hat(int rate)
        {
            var d = Buffer(rate, 0.09);
            float prev = 0;
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (double)rate;
                var n = Noise();
                d[i] = (float)((n - prev) * Math.Exp(-t * 55)); // first difference = cheap high-pass
                prev = n;
            }
            return d;
        }

        static float[] Tom(int rate)
        {
            var d = Buffer(rate, 0.5);
            double phase = 0;
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (double)rate;
                phase += 2 * Math.PI * (110 + 90 * Math.Exp(-t * 18)) / rate;
                d[i] = (float)(Math.Sin(phase) * Math.Exp(-t * 6) + Noise() * Math.Exp(-t * 40) * 0.2);
            }
            return d;
        }

        static float[] Crash(int rate)
        {
            var d = Buffer(rate, 1.6);
            float prev = 0;
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (double)rate;
                var n = Noise();
                d[i] = (float)((n - prev * 0.5f) * Math.Exp(-t * 2.4));
                prev = n;
            }
            return d;
        }

        static float[] Bass(int rate, double f)
        {
            var d = Buffer(rate, 2.0);
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (double)rate;
                var w = 2 * Math.PI * f * t;
                // Bright attack that darkens: upper harmonics decay faster than the fundamental.
                var s = Math.Sin(w) + 0.5 * Math.Sin(2 * w) * Math.Exp(-t * 6) + 0.3 * Math.Sin(3 * w) * Math.Exp(-t * 10);
                d[i] = (float)(s * Math.Min(1, t * 400) * Math.Exp(-t * 1.6));
            }
            return d;
        }

        static float[] Guitar(int rate, double f)
        {
            // Karplus-Strong pluck, then soft clipping for a crunchy amp tone.
            var d = Buffer(rate, 2.5);
            var period = Math.Max(2, (int)Math.Round(rate / f));
            var ring = new float[period];
            for (var i = 0; i < period; i++) ring[i] = Noise();
            var idx = 0;
            for (var i = 0; i < d.Length; i++)
            {
                var next = (idx + 1) % period;
                var v = 0.4985f * (ring[idx] + ring[next]);
                ring[idx] = v;
                idx = next;
                d[i] = (float)Math.Tanh(v * 4.0);
            }
            return d;
        }

        static float[] Keys(int rate, double f)
        {
            var d = Buffer(rate, 3.0);
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (double)rate;
                var w = 2 * Math.PI * f * t;
                // Electric-piano-ish: a sine with a short FM "tine" at the start.
                var s = Math.Sin(w + 1.2 * Math.Exp(-t * 9) * Math.Sin(w * 2)) + 0.15 * Math.Sin(4 * w) * Math.Exp(-t * 14);
                d[i] = (float)(s * Math.Min(1, t * 300) * Math.Exp(-t * 0.9));
            }
            return d;
        }

        static float[] Lead(int rate, double f)
        {
            var d = Buffer(rate, 2.0);
            double phase = 0;
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (double)rate;
                var vib = 1 + 0.006 * Math.Sin(2 * Math.PI * 5.5 * t) * Math.Min(1, t * 2);
                phase += 2 * Math.PI * f * vib / rate;
                var sq = Math.Sin(phase) + Math.Sin(3 * phase) / 3 + Math.Sin(5 * phase) / 5;
                d[i] = (float)(sq * Math.Min(1, t * 200) * (t > 1.9 ? (2.0 - t) * 10 : 1));
            }
            return d;
        }

        static float[] Beep(int rate, double f)
        {
            var d = Buffer(rate, 0.3);
            for (var i = 0; i < d.Length; i++)
            {
                var t = i / (double)rate;
                d[i] = (float)(Math.Sin(2 * Math.PI * f * t) * Math.Exp(-t * 10));
            }
            return d;
        }

        static void Normalize(float[] d, float peak)
        {
            float max = 0;
            foreach (var v in d) max = Math.Max(max, Math.Abs(v));
            if (max <= 0) return;
            var g = peak / max;
            for (var i = 0; i < d.Length; i++) d[i] *= g;
        }
    }
}
