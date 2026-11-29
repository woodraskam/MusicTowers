using System.Collections.Generic;
using UnityEngine;

namespace MusicTowers
{
    /// <summary>
    /// The mosh pit at the end of the path: one fan per life. Fans jump on the beat, higher and wilder as the song
    /// fills out; a leak scares fans off (they run away and vanish). No fans left = the gig is over.
    /// </summary>
    public sealed class MoshCrowd : MonoBehaviour
    {
        sealed class Fan
        {
            public Transform T;
            public Vector3 Home;
            public float Phase;
            public float Height;
            public Vector3 FleeDir;
            public float Fleeing = -1;
        }

        readonly List<Fan> _fans = new();
        readonly List<Fan> _leaving = new();
        LevelRunner _runner;
        Vector3 _awayFromPath;

        public void Init(LevelRunner runner, Vector3 pathEnd, Vector3 pathDir)
        {
            _runner = runner;
            _awayFromPath = pathDir.normalized;
            transform.position = pathEnd + _awayFromPath * 3.2f;

            // Stage lip and pit floor.
            Look.Shape(PrimitiveType.Cylinder, transform, new Vector3(0, 0.02f, 0), new Vector3(6.5f, 0.02f, 6.5f), Look.Hex("#3a2f3f"));
            Look.Shape(PrimitiveType.Cube, transform, _awayFromPath * 4.2f + Vector3.up * 0.4f, new Vector3(6, 0.8f, 1.5f), Look.Hex("#2a2530"))
                .transform.rotation = Quaternion.LookRotation(_awayFromPath);
        }

        public void SetFans(int count)
        {
            var rng = new System.Random(7);
            var palette = new[] { "#ff7b9c", "#ffd166", "#06d6a0", "#118ab2", "#ef476f", "#f4a261", "#e9c46a", "#9b5de5" };
            for (var i = 0; i < count; i++)
            {
                // Sunflower spiral: an even, round pit at any size.
                var r = 0.5f + 2.6f * Mathf.Sqrt((i + 0.5f) / count);
                var a = i * 2.39996f;
                var home = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                var c = Look.Hex(palette[rng.Next(palette.Length)]);
                var fan = new GameObject("Fan " + i).transform;
                fan.SetParent(transform, false);
                fan.localPosition = home;
                var h = 0.55f + (float)rng.NextDouble() * 0.25f;
                Look.Shape(PrimitiveType.Capsule, fan, new Vector3(0, h, 0), new Vector3(0.38f, h, 0.38f), c);
                Look.Shape(PrimitiveType.Sphere, fan, new Vector3(0, h * 2 + 0.12f, 0), Vector3.one * 0.32f, Look.Hex("#f1c9a5"));
                _fans.Add(new Fan { T = fan, Home = home, Phase = (float)rng.NextDouble(), Height = h });
            }
        }

        public void ScareOff(int count)
        {
            for (var i = 0; i < count && _fans.Count > 0; i++)
            {
                // The fans nearest the path go first.
                var idx = 0;
                for (var j = 1; j < _fans.Count; j++)
                    if (Vector3.Dot(_fans[j].Home, _awayFromPath) < Vector3.Dot(_fans[idx].Home, _awayFromPath)) idx = j;
                var f = _fans[idx];
                _fans.RemoveAt(idx);
                var side = Vector3.Cross(Vector3.up, _awayFromPath) * (f.Home.x >= 0 ? 1 : -1);
                f.FleeDir = (side + _awayFromPath * 0.4f).normalized;
                f.Fleeing = 0;
                _leaving.Add(f);
            }
        }

        void Update()
        {
            var c = _runner ? _runner.Conductor : null;
            if (c == null || !c.Running) return;

            var beats = c.Clock.StepAt(AudioSettings.dspTime) / BeatClock.StepsPerBeat;
            var fullness = _runner.SongFullness;
            var jump = 0.08f + 0.5f * fullness;
            foreach (var f in _fans)
            {
                // Everyone lands on the beat; a bit of personal offset keeps it from looking robotic at low energy.
                var phase = (float)((beats + f.Phase * (1 - fullness) * 0.5f) % 1.0);
                var y = Mathf.Abs(Mathf.Sin(phase * Mathf.PI)) * jump;
                var sway = Mathf.Sin((float)beats * Mathf.PI * 0.5f + f.Phase * 6) * 0.15f * fullness;
                f.T.localPosition = f.Home + new Vector3(sway, y, 0);
            }

            for (var i = _leaving.Count - 1; i >= 0; i--)
            {
                var f = _leaving[i];
                f.Fleeing += Time.deltaTime;
                f.T.localPosition += f.FleeDir * (Time.deltaTime * 6);
                f.T.localScale = Vector3.one * Mathf.Clamp01(1.5f - f.Fleeing);
                if (f.Fleeing > 1.5f)
                {
                    Destroy(f.T.gameObject);
                    _leaving.RemoveAt(i);
                }
            }
        }
    }
}
