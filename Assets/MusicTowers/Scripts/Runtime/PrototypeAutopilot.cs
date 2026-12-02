using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MusicTowers
{
    /// <summary>
    /// Plays the level by itself, for smoke tests of a build: start the player with <c>-autoplay</c>. It places a band
    /// (drums, bass, guitar, keys, round robin) on the empty pads nearest the path, upgrades the lowest tower when it can't
    /// place, calls each wave early once Groove runs dry, logs every wave, saves a few screenshots next to the log
    /// (<c>-autoplay-shots &lt;folder&gt;</c>) and quits when the level is won or lost. Adds nothing to normal play.
    /// </summary>
    public sealed class PrototypeAutopilot : MonoBehaviour
    {
        static readonly Instrument[] Band = { Instrument.Drums, Instrument.Bass, Instrument.Guitar, Instrument.Keys };

        LevelRunner _runner;
        string _shots;
        float _next;
        int _placed, _lastWave = -1, _shotCount;
        LevelState _lastState;
        bool _done;

        public static bool Requested => Environment.GetCommandLineArgs().Contains("-autoplay");

        public void Init(LevelRunner runner)
        {
            _runner = runner;
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-autoplay-shots");
            _shots = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.Combine(Application.persistentDataPath, "autoplay");
            Directory.CreateDirectory(_shots);
            Application.runInBackground = true; // keep playing when the window loses focus
            Debug.Log($"[Autopilot] on, screenshots to {_shots}");
        }

        void Update()
        {
            if (_runner == null || _done) return;
            if (_runner.WaveIndex != _lastWave || _runner.State != _lastState)
            {
                Debug.Log($"[Autopilot] t={Time.time:0}s fps={Time.frameCount / Mathf.Max(1f, Time.realtimeSinceStartup):0} {_runner.State} wave {_runner.WaveIndex + 1}/{_runner.WaveCount}, groove {_runner.Groove}, " +
                          $"fans {_runner.Fans}/{_runner.StartFans}, kills {_runner.Kills}, leaks {_runner.Leaks}, " +
                          $"towers [{string.Join(", ", _runner.Towers.Select(t => $"{t.Instrument} t{t.Tier}"))}]");
                if (_runner.State == LevelState.Wave && _runner.WaveIndex is 1 or 4 or 7) Shot($"wave{_runner.WaveIndex + 1}");
                _lastWave = _runner.WaveIndex;
                _lastState = _runner.State;
            }

            if (_runner.State is LevelState.Won or LevelState.Lost)
            {
                _done = true;
                Shot("result");
                Debug.Log($"[Autopilot] RESULT {(_runner.State == LevelState.Won ? "WON" : "LOST")}: fans {_runner.Fans}/{_runner.StartFans}, " +
                          $"kills {_runner.Kills}, leaks {_runner.Leaks}");
                Invoke(nameof(Quit), 2f);
                return;
            }

            if (Time.time < _next) return;
            _next = Time.time + 0.6f;
            if (!TryPlace() && !TryUpgrade() && _runner.State == LevelState.Build && _runner.Towers.Count > 0)
                _runner.CallWaveNow();
        }

        bool TryPlace()
        {
            var instrument = Band[_placed % Band.Length];
            // When the synth is open, every other keys slot goes to a synth.
            if (instrument == Instrument.Keys && _runner.IsUnlocked(Instrument.Synth) && _placed / Band.Length % 2 == 1) instrument = Instrument.Synth;
            var segments = _runner.BuildOffer(instrument);
            if (segments.Count == 0) return false;
            var segment = segments[_placed / Band.Length % segments.Count];
            if (!_runner.CanAfford(segment.cost)) return false;
            var pad = _runner.Pads.Where(p => p.Tower == null)
                .OrderBy(p => DistanceToPath(p.transform.position)).FirstOrDefault();
            if (pad == null) return false;
            if (_previewing) return true;
            StartCoroutine(PreviewThenPlace(pad, instrument, _placed / Band.Length % segments.Count, segment));
            return true;
        }

        // Like a player: pick a track card (it plays in the mix), listen for a moment, then build it.
        System.Collections.IEnumerator PreviewThenPlace(Pad pad, Instrument instrument, int card, SegmentDef segment)
        {
            _previewing = true;
            var hud = GetComponent<RuneHud>();
            if (hud) hud.PickBuild(pad, instrument, card);
            yield return new WaitForSeconds(1.5f);
            if (_buildShots++ < 1) Shot($"build_preview_{instrument}");
            yield return new WaitForSeconds(0.5f);
            if (_runner.Place(pad, segment) != null)
            {
                Debug.Log($"[Autopilot] placed {instrument}: {segment.name}");
                _placed++;
            }
            if (hud) hud.Select(null);
            _previewing = false;
        }

        int _buildShots;

        bool TryUpgrade()
        {
            if (_previewing) return true;
            var t = _runner.Towers.Where(x => LevelRunner.UpgradeCost(x) >= 0).OrderBy(x => x.Tier).ThenBy(x => LevelRunner.UpgradeCost(x)).FirstOrDefault();
            if (t == null || !_runner.CanAfford(LevelRunner.UpgradeCost(t))) return false;
            // Like a player: open the tower, preview a combo in the mix for a couple of seconds, then accept it.
            StartCoroutine(PreviewThenAccept(t, UnityEngine.Random.Range(0, t.NextOptions.Length)));
            return true;
        }

        bool _previewing;

        System.Collections.IEnumerator PreviewThenAccept(Tower t, int option)
        {
            _previewing = true;
            var hud = GetComponent<RuneHud>();
            if (hud) hud.Select(t.Pad);
            t.Preview(option);
            yield return new WaitForSeconds(1.5f);
            if (_upgradeShots++ < 2) Shot($"combo_{t.Instrument}_t{t.Tier + 1}");
            yield return new WaitForSeconds(1.5f);
            if (t && !_runner.Upgrade(t, option)) t.EndPreview();
            else if (t) Debug.Log($"[Autopilot] upgraded {t.Instrument} to tier {t.Tier}: {t.Segment.tiers[t.Tier - 1].OptionName(option)}");
            if (hud) hud.Select(null);
            _previewing = false;
        }

        int _upgradeShots;

        float DistanceToPath(Vector3 p)
        {
            var best = float.MaxValue;
            for (var d = 0f; d <= _runner.Path.Length; d += 1f)
                best = Mathf.Min(best, Vector3.Distance(p, _runner.Path.PointAt(d, out _)));
            return best;
        }

        void Shot(string label)
        {
            var file = Path.Combine(_shots, $"{++_shotCount:00}_{label}.png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log("[Autopilot] screenshot " + file);
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(_runner.State == LevelState.Won ? 0 : 2);
#endif
        }
    }
}
