using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MusicTowers
{
    /// <summary>
    /// Prototype HUD in IMGUI (it gets replaced by real UI once the loop is fun): level status, the build panel for
    /// the selected pad, and the beat-track bar along the bottom that shows each tower's upcoming hits.
    /// </summary>
    public sealed class PrototypeHud : MonoBehaviour
    {
        public bool ShowHelp = true;

        LevelRunner _runner;
        Pad _selected;
        GameObject _marker;
        readonly List<Rect> _blocking = new();
        GUIStyle _box, _label, _title, _small, _button;
        Texture2D _white;
        const int BarSteps = 64;

        public void Init(LevelRunner runner)
        {
            _runner = runner;
            _marker = Look.Shape(PrimitiveType.Cylinder, null, Vector3.zero, new Vector3(2.1f, 0.02f, 2.1f), Color.white, name: "Selection");
            _marker.GetComponent<Renderer>().sharedMaterial = Look.GlowMaterial(new Color(1f, 0.9f, 0.5f) * 0.6f);
            _marker.SetActive(false);
        }

        public void Select(Pad pad)
        {
            if (_selected != null && _selected != pad && _selected.Tower != null) _selected.Tower.EndPreview();
            _selected = pad;
            _marker.SetActive(pad != null);
            if (pad) _marker.transform.position = pad.transform.position + Vector3.up * 0.04f;
        }

        public bool PointerOverHud(Vector2 screenPos)
        {
            var gui = new Vector2(screenPos.x, Screen.height - screenPos.y);
            foreach (var r in _blocking)
                if (r.Contains(gui)) return true;
            return false;
        }

        void Styles()
        {
            if (_box != null) return;
            _white = Texture2D.whiteTexture;
            _box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 8, 8), alignment = TextAnchor.UpperLeft };
            _label = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            _small = new GUIStyle(_label) { fontSize = 11 };
            _title = new GUIStyle(_label) { fontSize = 18, fontStyle = FontStyle.Bold };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 13, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 4, 4) };
        }

        void OnGUI()
        {
            Styles();
            _blocking.Clear();

            if (PrototypeBootstrap.LoadError != null)
            {
                var r = new Rect(20, 20, 640, 120);
                GUI.Box(r, "", _box);
                GUI.Label(new Rect(32, 28, 616, 110), "Couldn't load the level data:\n" + PrototypeBootstrap.LoadError, _label);
                return;
            }
            if (_runner == null || _runner.Data == null) return;

            StatusPanel();
            if (_selected != null) BuildPanel();
            BeatTrack();
            if (ShowHelp) Help();
            if (_runner.State is LevelState.Won or LevelState.Lost) EndPanel();
        }

        Rect Panel(Rect r)
        {
            _blocking.Add(r);
            GUI.Box(r, "", _box);
            return new Rect(r.x + 12, r.y + 8, r.width - 24, r.height - 16);
        }

        void StatusPanel()
        {
            var lv = _runner.Data.Level;
            var inner = Panel(new Rect(16, 16, 300, 168));
            GUILayout.BeginArea(inner);
            GUILayout.Label(lv.name, _title);
            GUILayout.Label($"{lv.key} {lv.scale} · {lv.bpm} BPM{(_runner.Hard ? " · Hard" : "")}", _small);
            var wave = Mathf.Min(_runner.WaveIndex + 1, _runner.WaveCount);
            GUILayout.Label($"Wave {wave}/{_runner.WaveCount}   Groove {_runner.Groove}   Fans {_runner.Fans}/{_runner.StartFans}", _label);

            var c = _runner.Conductor;
            if (_runner.State == LevelState.Build && _runner.WaveIndex < _runner.WaveCount)
            {
                var bars = Mathf.CeilToInt((_runner.NextWaveStep - c.CurrentStep) / (float)BeatClock.StepsPerBar);
                GUILayout.Label($"Build break: wave {_runner.WaveIndex + 1} in {Mathf.Max(0, bars)} bar{(bars == 1 ? "" : "s")}", _label);
                if (GUILayout.Button("Start the wave on the next bar", _button)) _runner.CallWaveNow();
            }
            else
            {
                GUILayout.Label(_runner.Message ?? "", _label);
                var bar = c.CurrentStep >= 0 ? c.CurrentStep / BeatClock.StepsPerBar + 1 : 0;
                var beat = c.CurrentStep >= 0 ? c.CurrentStep / BeatClock.StepsPerBeat % BeatClock.BeatsPerBar + 1 : 0;
                GUILayout.Label($"Bar {bar} · beat {beat}", _small);
            }
            GUILayout.EndArea();
        }

        void BuildPanel()
        {
            var x = Screen.width - 336;
            var inner = Panel(new Rect(x, 16, 320, 520));
            GUILayout.BeginArea(inner);
            var pad = _selected;
            GUILayout.Label($"Pad {pad.Index + 1}{(pad.Def.speaker ? " · speaker stone (+15%)" : "")}", _title);

            if (pad.Tower == null)
            {
                GUILayout.Label("Pick a track to play here. It joins the song on the next beat.", _small);
                foreach (var pair in _runner.Data.SegmentsByInstrument)
                {
                    if (pair.Key == Instrument.Synth) continue; // unlocked later in the campaign
                    GUILayout.Space(4);
                    GUILayout.Label(pair.Key.ToString(), _label);
                    foreach (var seg in pair.Value)
                    {
                        GUI.enabled = _runner.CanAfford(seg.cost);
                        if (GUILayout.Button($"{seg.name}  ·  {seg.cost}", _button))
                        {
                            _runner.Place(pad, seg);
                        }
                        GUI.enabled = true;
                    }
                }
            }
            else
            {
                var t = pad.Tower;
                GUILayout.Label($"{t.Instrument}: {t.Segment.name}  ·  tier {t.Tier}/{Mathf.Min(Tower.MaxTier, t.Segment.tiers.Length)}", _label);
                GUILayout.Label(t.Segment.description, _small);
                if (t.Buffed) GUILayout.Label("Buffed by keys", _small);

                var up = LevelRunner.UpgradeCost(t);
                var options = t.NextOptions;
                if (up >= 0 && options != null)
                {
                    // Pick a combo to hear it in the live mix (sound only), then accept it to buy the tier.
                    GUILayout.Space(4);
                    GUILayout.Label($"Upgrade to tier {t.Tier + 1}  ·  {up}", _label);
                    GUILayout.Label("Pick a combo to add. It plays in the mix from the next beat so you can hear it.", _small);
                    for (var i = 0; i < options.Length; i++)
                    {
                        var on = t.PreviewOption == i;
                        var picked = GUILayout.Toggle(on, (on ? "> " : "") + options[i].name, _button);
                        if (picked != on)
                        {
                            if (picked) t.Preview(i);
                            else t.EndPreview();
                        }
                    }
                    if (t.PreviewOption >= 0)
                    {
                        var o = options[t.PreviewOption];
                        GUILayout.Label(o.description, _small);
                        GUILayout.BeginHorizontal();
                        GUI.enabled = _runner.CanAfford(up);
                        if (GUILayout.Button($"Accept {o.name}  ·  {up}", _button)) _runner.Upgrade(t, t.PreviewOption);
                        GUI.enabled = true;
                        if (GUILayout.Button("Cancel", _button, GUILayout.Width(70))) t.EndPreview();
                        GUILayout.EndHorizontal();
                        if (!_runner.CanAfford(up)) GUILayout.Label($"Need {up - _runner.Groove} more Groove.", _small);
                    }
                }
                else GUILayout.Label("Max tier", _small);

                // The combos picked so far.
                for (var tier = 2; tier <= t.Tier; tier++)
                {
                    var name = t.Segment.tiers[tier - 1].OptionName(t.Choices[tier - 1]);
                    if (!string.IsNullOrEmpty(name)) GUILayout.Label($"Tier {tier}: {name}", _small);
                }

                GUILayout.Space(6);
                GUILayout.Label(_runner.CanSwap ? $"Swap segment (keeps tier)  ·  {_runner.Data.Level.swapFee}" : "Swap segments during build breaks", _small);
                foreach (var seg in _runner.Data.SegmentsByInstrument[t.Instrument])
                {
                    if (seg == t.Segment) continue;
                    GUI.enabled = _runner.CanSwap && _runner.CanAfford(_runner.Data.Level.swapFee);
                    if (GUILayout.Button("Swap to " + seg.name, _button))
                    {
                        t.EndPreview();
                        _runner.Swap(t, seg);
                    }
                    GUI.enabled = true;
                }
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close", _button)) Select(null);
            GUILayout.EndArea();
        }

        /// <summary>One row per tower: the next <see cref="BarSteps"/> 16ths, hits filled, chords taller, bar lines marked.</summary>
        void BeatTrack()
        {
            var towers = _runner.Towers;
            var rows = Mathf.Max(1, Mathf.Min(towers.Count, 8));
            const float rowH = 18, labelW = 130;
            var h = rows * rowH + 22;
            var w = Mathf.Min(Screen.width - 32, 900);
            var r = new Rect((Screen.width - w) / 2, Screen.height - h - 12, w, h);
            Panel(r);
            var cellW = (w - labelW - 24) / BarSteps;
            var now = _runner.Conductor.CurrentStep;
            var start = Mathf.Max(0, (int)now);

            if (towers.Count == 0)
            {
                GUI.Label(new Rect(r.x + 12, r.y + 6, w - 24, 20), "Beat track: click a pad to place your first tower.", _small);
                return;
            }

            for (var row = 0; row < rows; row++)
            {
                var t = towers[row];
                var y = r.y + 10 + row * rowH;
                var color = Look.InstrumentColor(t.Instrument);
                GUI.Label(new Rect(r.x + 10, y - 2, labelW, rowH), $"{t.Instrument} · {t.Segment.name} {t.Tier}", _small);
                for (var i = 0; i < BarSteps; i++)
                {
                    var step = start + i;
                    var cx = r.x + labelW + 12 + i * cellW;
                    if (BeatClock.IsBar(step)) Fill(new Rect(cx, y - 2, 1, rowH), new Color(1, 1, 1, 0.35f));
                    var hit = t.PatternFor(step)?.HitAt(step);
                    if (hit == null)
                    {
                        Fill(new Rect(cx + cellW * 0.4f, y + rowH * 0.4f, 2, 2), new Color(1, 1, 1, 0.15f));
                        continue;
                    }
                    var tall = hit.ChordSize >= 3 ? 1f : hit.Accent ? 0.8f : 0.6f;
                    var hh = (rowH - 4) * tall;
                    var cw = Mathf.Max(2, cellW * Mathf.Min(hit.HoldSteps, BarSteps - i) - 1);
                    Fill(new Rect(cx, y + (rowH - 4 - hh) / 2, cw, hh), i == 0 ? Color.white : color);
                }
            }
        }

        void Help()
        {
            var inner = Panel(new Rect(16, 196, 300, 150));
            GUI.Label(inner,
                "Click a pad to place or upgrade a tower. Each tower plays its track and fires only on its own notes.\n" +
                "Drums hit one enemy, bass splashes and slows, guitar chords burst, keys buff nearby towers. " +
                "Hushbells dodge on the off-beats.\nScroll: zoom · Q/E: rotate · H: hide help", _small);
        }

        void EndPanel()
        {
            var w = 360f;
            var inner = Panel(new Rect((Screen.width - w) / 2, Screen.height / 2f - 90, w, 150));
            GUILayout.BeginArea(inner);
            GUILayout.Label(_runner.State == LevelState.Won ? "Encore!" : "Gig over", _title);
            if (_runner.State == LevelState.Won)
                GUILayout.Label($"{_runner.Stars} of 3 stars   ·   {_runner.Fans}/{_runner.StartFans} fans kept", _label);
            else
                GUILayout.Label($"Reached wave {_runner.WaveIndex + 1} of {_runner.WaveCount}.", _label);
            GUILayout.Label($"{_runner.Kills} enemies stopped, {_runner.Leaks} got through.", _small);
            if (GUILayout.Button("Play again", _button)) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            GUILayout.EndArea();
        }

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }
    }
}
