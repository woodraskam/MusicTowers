using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace MusicTowers
{
    /// <summary>
    /// The gameplay HUD in the "carved rune frame" look Mark picked (Design/Art/HUD/hud_rune.png): carved timber,
    /// rune stone and brass, drawn in IMGUI from the kit pieces in Resources/HUD (cut by Tools/Art/cut_hud_kit.py).
    /// Laid out on a 1080-pixel-tall reference screen and scaled to the real one.
    ///  - top: Groove, the fans meter (the mosh pit's health), wave counter with the next-wave button;
    ///  - left: the tower palette (drums, bass, guitar, keys, locked synth);
    ///  - right: the build / upgrade panel for the selected pad, with three combo cards, preview, accept and cancel;
    ///  - bottom: the beat track, one lane per instrument in play with its towers' upcoming hits scrolling into the playhead.
    /// Same entry points as <see cref="PrototypeHud"/>, which stays as the fallback for load errors.
    /// </summary>
    public sealed class RuneHud : MonoBehaviour
    {
        public bool ShowHelp = true;

        const float RefH = 1080f;
        const int PastSteps = 4, AheadSteps = 28;
        static readonly Instrument[] Palette = { Instrument.Drums, Instrument.Bass, Instrument.Guitar, Instrument.Keys, Instrument.Synth };

        LevelRunner _runner;
        Pad _selected;
        Instrument? _building;   // the palette slot picked for an empty pad
        int _buildPick = -1;     // the segment card picked for it
        string _hint;
        float _hintUntil;
        GameObject _marker;
        float _scale = 1, _w = 1920;
        readonly List<Rect> _blocking = new();
        readonly Dictionary<string, Texture2D> _tex = new();
        GUIStyle _head, _body, _small, _cardName, _cardBody;
        Texture2D _white;
        double _smoothStep = double.NaN;

        static readonly Color Parchment = new(0.98f, 0.92f, 0.78f);
        static readonly Color Gold = new(1f, 0.83f, 0.42f);
        static readonly Color Ink = new(0.27f, 0.17f, 0.09f);
        static readonly Color Muted = new(0.75f, 0.72f, 0.68f);

        /// <summary>Lane colours, matched to the towers' glow (not <see cref="Look.InstrumentColor"/>).</summary>
        public static Color LaneColor(Instrument i) => i switch
        {
            Instrument.Drums => new Color(1f, 0.48f, 0.24f),
            Instrument.Bass => new Color(0.64f, 0.36f, 1f),
            Instrument.Guitar => new Color(1f, 0.76f, 0.24f),
            Instrument.Keys => new Color(0.24f, 0.85f, 0.77f),
            Instrument.Synth => new Color(1f, 0.31f, 0.85f),
            _ => Color.white,
        };

        public void Init(LevelRunner runner)
        {
            _runner = runner;
            _runner.Unlocked += OnUnlocked;
            _marker = BuildMarker();
            _marker.SetActive(false);
        }

        /// <summary>Opens the build panel on a pad with one track card picked (as a click would), for the autopilot.</summary>
        public void PickBuild(Pad pad, Instrument instrument, int card)
        {
            Select(pad);
            _building = instrument;
            _buildPick = card;
        }

        public void Select(Pad pad)
        {
            if (_selected != null && _selected != pad && _selected.Tower != null) _selected.Tower.EndPreview();
            if (_selected != pad) { _building = null; _buildPick = -1; }
            _selected = pad;
            _marker.SetActive(pad != null);
            if (pad) _marker.transform.position = new Vector3(pad.transform.position.x, 0.16f, pad.transform.position.z); // just above the pad top
        }

        public bool PointerOverHud(Vector2 screenPos)
        {
            var gui = new Vector2(screenPos.x / _scale, (Screen.height - screenPos.y) / _scale);
            foreach (var r in _blocking)
                if (r.Contains(gui)) return true;
            return false;
        }

        // ------------------------------------------------------------------ setup

        GameObject BuildMarker()
        {
            // The kit's glowing rune ring, laid flat under the selected tower. The art is drawn already squashed by
            // perspective, so the quad is stretched back into a circle.
            var shader = Shader.Find("Woodana/Fx"); // the project's own additive shader, known to render in builds
            var ring = T("select_ring");
            if (shader == null || ring == null)
            {
                var m = Look.Shape(PrimitiveType.Cylinder, null, Vector3.zero, new Vector3(2.1f, 0.02f, 2.1f), Color.white, name: "Selection");
                m.GetComponent<Renderer>().sharedMaterial = Look.GlowMaterial(new Color(1f, 0.9f, 0.5f) * 0.6f);
                return m;
            }
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Selection";
            Destroy(q.GetComponent<Collider>());
            q.transform.rotation = Quaternion.Euler(90, 0, 0);
            q.transform.localScale = new Vector3(2.6f, 2.6f * ring.height / ring.width * 2f, 1f);
            var mat = new Material(shader) { name = "Selection Ring", renderQueue = 3100 };
            mat.SetTexture("_MainTex", ring);
            mat.SetColor(Look.TintId, new Color(1.4f, 1.3f, 1.1f, 1f));
            q.GetComponent<Renderer>().sharedMaterial = mat;
            return q;
        }

        Texture2D T(string name)
        {
            if (!_tex.TryGetValue(name, out var t))
            {
                t = Resources.Load<Texture2D>("HUD/" + name);
                if (t == null) Debug.LogWarning("[RuneHud] missing HUD/" + name);
                _tex[name] = t;
            }
            return t;
        }

        void Styles()
        {
            if (_head != null) return;
            _white = Texture2D.whiteTexture;
            var cinzel = Resources.Load<Font>("HUD/Fonts/Cinzel-Bold");
            var nunito = Resources.Load<Font>("HUD/Fonts/Nunito-Bold");
            GUIStyle S(Font f, int size, TextAnchor a, bool wrap = false) =>
                new() { font = f, fontSize = size, alignment = a, wordWrap = wrap, richText = false, clipping = TextClipping.Overflow };
            _head = S(cinzel, 26, TextAnchor.MiddleLeft);
            _body = S(nunito, 18, TextAnchor.MiddleLeft, true);
            _small = S(nunito, 15, TextAnchor.UpperLeft, true);
            _cardName = S(cinzel, 15, TextAnchor.UpperCenter, true);
            _cardBody = S(nunito, 14, TextAnchor.UpperCenter, true);
        }

        // ------------------------------------------------------------------ frame

        void Update()
        {
            // Picking a track card for a new tower plays it in the live mix (sound only) until it's built or dropped.
            if (_runner)
            {
                SegmentDef preview = null;
                if (_selected != null && _selected.Tower == null && _building is { } inst && _buildPick >= 0)
                {
                    var offer = _runner.BuildOffer(inst);
                    if (_buildPick < offer.Count) preview = offer[_buildPick];
                }
                _runner.PreviewBuild(preview);
            }

            // A smooth song position for the scrolling beat track (dspTime moves in audio-buffer jumps).
            var c = _runner ? _runner.Conductor : null;
            if (c == null || !c.Running) { _smoothStep = double.NaN; return; }
            var target = c.Clock.StepAt(AudioSettings.dspTime);
            var perSec = 1.0 / c.Clock.SecondsPerStep;
            if (double.IsNaN(_smoothStep) || System.Math.Abs(target - _smoothStep) > 2) _smoothStep = target;
            else _smoothStep = System.Math.Max(_smoothStep, _smoothStep + Time.unscaledDeltaTime * perSec + (target - _smoothStep) * 0.1);
        }

        void OnGUI()
        {
            Styles();
            _blocking.Clear();
            _scale = Screen.height / RefH;
            _w = Screen.width / _scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1));

            if (PrototypeBootstrap.LoadError != null)
            {
                Box(new Rect(20, 20, 760, 160));
                Text(new Rect(50, 40, 700, 120), "Couldn't load the level data:\n" + PrototypeBootstrap.LoadError, _body, Parchment);
                return;
            }
            if (_runner == null || _runner.Data == null) return;

            TopBar();
            PalettePanel();
            if (_selected != null) SidePanel();
            BeatTrack();
            if (ShowHelp) Help();
            if (_unlocked != null && Time.time < _unlockedUntil)
            {
                // The unlock banner: big, gold, pulsing for a few seconds.
                var pulse = 1f + 0.08f * Mathf.Sin(Time.time * 9f);
                Text(new Rect(_w / 2 - 500, 230, 1000, 70), $"{_unlocked.Value.ToString().ToUpperInvariant()} UNLOCKED!", _head, Gold,
                    TextAnchor.MiddleCenter, Mathf.RoundToInt(46 * pulse));
                Text(new Rect(_w / 2 - 500, 296, 1000, 36), "Held notes stun and knock enemies back. Find it in the tower palette.", _body, Parchment, TextAnchor.MiddleCenter);
            }
            if (_hint != null && Time.time < _hintUntil)
                Text(new Rect(_w / 2 - 400, 196, 800, 40), _hint, _body, Gold, TextAnchor.MiddleCenter);
            if (_runner.State is LevelState.Won or LevelState.Lost) EndPanel();
            GUI.matrix = Matrix4x4.identity;
        }

        // ------------------------------------------------------------------ top bar

        void TopBar()
        {
            // Groove
            var g = new Rect(28, 18, 310, 64);
            Block(g);
            Slice(g, T("plaque"), 60, 60, 0, 0, g.height / 109f);
            Img(new Rect(g.x - 14, g.y - 7, 78, 78), T("icon_groove"));
            Text(new Rect(g.x + 74, g.y, 120, g.height), "GROOVE", _head, Parchment, size: 22);
            Text(new Rect(g.x + 190, g.y, 110, g.height), _runner.Groove.ToString(), _head, Gold, size: 30);

            // Fans: the mosh pit is the health bar.
            var fw = 560f;
            var f = new Rect((_w - fw) / 2, 14, fw, fw * 120f / 809f);
            Block(f);
            Img(f, T("plaque_meter"));
            Img(new Rect(f.x - 36, f.y - 6, 130, 130 * 210f / 339f), T("icon_fans"));
            Text(new Rect(f.x + 96, f.y, 200, f.height), $"FANS  {_runner.Fans} / {_runner.StartFans}", _head, Parchment, size: 22);
            var slot = new Rect(f.x + f.width * 0.508f, f.y + f.height * 0.37f, f.width * 0.4f, f.height * 0.3f);
            var frac = _runner.StartFans > 0 ? Mathf.Clamp01(_runner.Fans / (float)_runner.StartFans) : 0;
            if (frac > 0)
            {
                var fill = new Rect(slot.x, slot.y, slot.width * frac, slot.height);
                var tint = frac > 0.5f ? Color.white : frac > 0.25f ? new Color(1f, 0.85f, 0.4f) : new Color(1f, 0.45f, 0.4f);
                Slice(fill, T("meter_fill"), 18, 18, 0, 0, fill.height / 42f, tint);
            }

            // Wave counter and the next-wave button.
            var waveShown = Mathf.Min(_runner.WaveIndex + 1, _runner.WaveCount);
            var nb = new Rect(_w - 28 - 132, 22, 132, 132 * 106f / 316f);
            var wv = new Rect(nb.x - 12 - 250, 18, 250, 64);
            Block(wv);
            Slice(wv, T("plaque"), 60, 60, 0, 0, wv.height / 109f);
            Text(wv, $"WAVE  {waveShown} / {_runner.WaveCount}", _head, Parchment, TextAnchor.MiddleCenter, 24);
            Block(nb);
            var c = _runner.Conductor;
            var canCall = _runner.State == LevelState.Build && _runner.WaveIndex < _runner.WaveCount;
            if (Button(nb, "btn_next", canCall)) _runner.CallWaveNow();

            // One status line under the wave counter.
            string status;
            if (canCall)
            {
                var bars = Mathf.Max(0, Mathf.CeilToInt((_runner.NextWaveStep - c.CurrentStep) / (float)BeatClock.StepsPerBar));
                status = $"Build break · wave {_runner.WaveIndex + 1} in {bars} bar{(bars == 1 ? "" : "s")}";
            }
            else status = _runner.Message ?? "";
            if (!string.IsNullOrEmpty(status))
                Text(new Rect(wv.x - 200, wv.yMax + 4, wv.width + nb.width + 212, 28), status, _body, Parchment, TextAnchor.MiddleRight, 17);
        }

        // ------------------------------------------------------------------ palette

        void PalettePanel()
        {
            const float slot = 96, gap = 10;
            var r = new Rect(16, 118, 262, Palette.Length * (slot + gap) + 44);
            Block(r);
            Slice(r, T("panel_side"), 44, 44, 70, 70, 0.55f);
            var empty = _selected != null && _selected.Tower == null;
            for (var i = 0; i < Palette.Length; i++)
            {
                var inst = Palette[i];
                var sr = new Rect(r.x + 20, r.y + 22 + i * (slot + gap), slot, slot * 195f / 207f);
                var locked = !_runner.IsUnlocked(inst);
                var cheapest = Cheapest(inst);
                var affordable = cheapest >= 0 && _runner.CanAfford(cheapest);
                var chosen = empty && _building == inst;
                var ok = !locked && cheapest >= 0;
                if (Button(sr, "btn_slot", ok, chosen) && ok)
                {
                    if (!empty) Hint("Click an empty pad by the path, then pick a tower.");
                    else { _building = inst; _buildPick = -1; }
                }
                var pr = new Rect(sr.x + 9, sr.y + 7, sr.width - 18, sr.height - 16);
                Img(pr, T("portrait_" + inst.ToString().ToLowerInvariant()), locked ? new Color(0.45f, 0.45f, 0.45f, 0.9f) : Color.white);
                var tx = sr.xMax + 10;
                Text(new Rect(tx, sr.y + 10, 130, 30), locked ? "LOCKED" : inst.ToString().ToUpperInvariant(), _head,
                    locked ? Muted : Parchment, size: 19);
                if (locked) Img(new Rect(tx + 2, sr.y + 48, 30, 33), T("icon_lock"));
                else if (cheapest >= 0)
                {
                    Img(new Rect(tx, sr.y + 46, 32, 31), T("icon_groove"));
                    Text(new Rect(tx + 38, sr.y + 44, 90, 34), cheapest.ToString(), _head, affordable ? Gold : new Color(1f, 0.5f, 0.45f), size: 22);
                }
            }
        }

        int Cheapest(Instrument inst)
        {
            if (!_runner.Data.SegmentsByInstrument.TryGetValue(inst, out var list) || list.Count == 0) return -1;
            var min = int.MaxValue;
            foreach (var s in list) min = Mathf.Min(min, s.cost);
            return min;
        }

        // ------------------------------------------------------------------ build / upgrade panel

        void SidePanel()
        {
            var r = new Rect(_w - 16 - 600, 150, 600, 600 * 525f / 636f);
            Block(r);
            Img(r, T("panel_upgrade"));
            var inner = new Rect(r.x + 48, r.y + 78, r.width - 96, r.height - 120);
            if (_selected.Tower == null) BuildContent(inner);
            else UpgradeContent(inner, _selected.Tower);
        }

        void BuildContent(Rect inner)
        {
            var pad = _selected;
            var speaker = pad.Def.speaker ? "  ·  speaker stone +15%" : "";
            if (_building == null)
            {
                Title(inner, $"BUILD ON PAD {pad.Index + 1}");
                Text(new Rect(inner.x, inner.y + 46, inner.width, 60),
                    "Pick a tower from the palette on the left. It joins the song on the next beat." + speaker, _body, Parchment, TextAnchor.UpperCenter);
                if (Button(new Rect(inner.center.x - 85, inner.yMax - 62, 170, 56), "btn_cancel", true, label: "CLOSE")) Select(null);
                return;
            }

            var inst = _building.Value;
            var segs = _runner.BuildOffer(inst);
            Title(inner, $"BUILD: {inst.ToString().ToUpperInvariant()}");
            Text(new Rect(inner.x, inner.y + 38, inner.width, 26), "Pick a track to hear it in the mix, then build it" + speaker, _small, Parchment, TextAnchor.UpperCenter);
            var names = new string[segs.Count];
            var costs = new int[segs.Count];
            for (var i = 0; i < segs.Count; i++) { names[i] = segs[i].name; costs[i] = segs[i].cost; }
            Cards(inner, names, costs, _buildPick, inst, out var clicked);
            if (clicked >= 0) _buildPick = clicked == _buildPick ? -1 : clicked;
            if (_buildPick >= segs.Count) _buildPick = -1;
            if (_buildPick >= 0) Description(inner, segs[_buildPick].description);
            var seg = _buildPick >= 0 ? segs[_buildPick] : null;
            var afford = seg != null && _runner.CanAfford(seg.cost);
            if (AcceptCancel(inner, seg != null, afford, seg?.cost ?? 0, out var cancel))
            {
                _runner.Place(pad, seg);
                _building = null;
                _buildPick = -1;
            }
            if (cancel)
            {
                if (_buildPick >= 0) _buildPick = -1;
                else _building = null;
            }
        }

        void UpgradeContent(Rect inner, Tower t)
        {
            var max = t.MaxTierForSegment;
            var up = LevelRunner.UpgradeCost(t);
            var options = t.NextOptions;
            var inst = t.Instrument.ToString().ToUpperInvariant();
            Title(inner, up >= 0 && options != null ? $"UPGRADE: {inst}  TIER {t.Tier + 1}" : $"{inst}  ·  MAX TIER");

            var info = $"{t.Segment.name}  ·  tier {t.Tier}/{max}";
            for (var tier = 2; tier <= t.Tier; tier++)
            {
                var n = t.Segment.tiers[tier - 1].OptionName(t.Choices[tier - 1]);
                if (!string.IsNullOrEmpty(n)) info += "  ·  " + n;
            }
            if (t.Buffed) info += "  ·  buffed by keys";
            Text(new Rect(inner.x, inner.y + 38, inner.width, 26), info, _small, Parchment, TextAnchor.UpperCenter);

            if (up >= 0 && options != null)
            {
                var names = new string[options.Length];
                for (var i = 0; i < options.Length; i++) names[i] = options[i].name;
                Cards(inner, names, null, t.PreviewOption, t.Instrument, out var clicked);
                if (clicked >= 0)
                {
                    // Picking a combo plays it in the live mix from the next beat (sound only) until it's accepted.
                    if (clicked == t.PreviewOption) t.EndPreview();
                    else t.Preview(clicked);
                }
                if (t.PreviewOption >= 0) Description(inner, options[t.PreviewOption].description);
                else Description(inner, "Pick a combo to hear it in the mix, then accept it.");
                var afford = _runner.CanAfford(up);
                if (AcceptCancel(inner, t.PreviewOption >= 0, afford, up, out var cancel)) _runner.Upgrade(t, t.PreviewOption);
                if (cancel)
                {
                    if (t.PreviewOption >= 0) t.EndPreview();
                    else Select(null);
                }
            }
            else
            {
                Text(new Rect(inner.x, inner.y + 80, inner.width, 80), t.Segment.description, _body, Parchment, TextAnchor.UpperCenter);
                if (Button(new Rect(inner.center.x - 85, inner.yMax - 62, 170, 56), "btn_cancel", true, label: "CLOSE")) Select(null);
            }

            // Swapping the segment keeps the tier; only during build breaks.
            var others = _runner.BuildOffer(t.Instrument);
            var fee = _runner.Data.Level.swapFee;
            var x = inner.x + 10;
            var y = inner.y + 266;
            foreach (var seg in others)
            {
                if (seg == t.Segment) continue;
                var br = new Rect(x, y, 240, 32);
                var ok = _runner.CanSwap && _runner.CanAfford(fee);
                if (Button(br, "btn_next", ok, label: $"Swap to {seg.name}  ·  {fee}", style: _small, arrowless: true))
                {
                    t.EndPreview();
                    _runner.Swap(t, seg);
                }
                x += 250;
                if (x + 240 > inner.xMax) break;
            }
            if (!_runner.CanSwap && others.Count > 1)
                Text(new Rect(x, y, inner.xMax - x, 34), "Swap tracks in build breaks", _small, Muted, TextAnchor.MiddleLeft);
        }

        void Title(Rect inner, string s) => Text(new Rect(inner.x, inner.y, inner.width, 36), s, _head, Gold, TextAnchor.MiddleCenter, 26);

        /// <summary>Up to three parchment cards in a row; returns the selected index, and which card was clicked.</summary>
        int Cards(Rect inner, string[] names, int[] costs, int selected, Instrument inst, out int clicked)
        {
            clicked = -1;
            var n = Mathf.Min(names.Length, 3);
            if (n == 0) return -1;
            const float cw = 152, ch = 138, gap = 14;
            var total = n * cw + (n - 1) * gap;
            var x0 = inner.center.x - total / 2;
            var y = inner.y + 70;
            for (var i = 0; i < n; i++)
            {
                var r = new Rect(x0 + i * (cw + gap), y, cw, ch);
                var on = i == selected;
                var hover = r.Contains(Event.current.mousePosition);
                var tex = on ? T("card_selected") : T("card_normal");
                var draw = on ? new Rect(r.x - 6, r.y - 2, r.width + 12, r.height + 4) : r;
                Img(draw, tex, hover && !on ? new Color(1.08f, 1.05f, 0.95f) : Color.white);
                Text(new Rect(r.x + 18, r.y + 26, r.width - 36, 40), names[i].ToUpperInvariant(), _cardName, Ink, shadow: false);
                Img(new Rect(r.center.x - 30, r.y + 66, 60, 41), ComboIcon(names[i], i), on ? Color.white : new Color(0.75f, 0.6f, 0.45f));
                if (costs != null)
                    Text(new Rect(r.x, r.yMax - 34, r.width, 22), costs[i].ToString(), _cardBody, Ink, shadow: false);
                else if (on)
                    Img(new Rect(r.center.x - 19, r.yMax - 30, 38, 38), T("btn_preview_hover"));
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) clicked = i;
            }
            return selected;
        }

        Texture2D ComboIcon(string name, int i)
        {
            var n = name.ToLowerInvariant();
            if (n.Contains("arp") || n.Contains("run") || n.Contains("walk")) return T("icon_arpeggio");
            if (n.Contains("harm") || n.Contains("pad") || n.Contains("swell")) return T("icon_harmony");
            if (n.Contains("chord") || n.Contains("power") || n.Contains("fill")) return T("icon_chord");
            return T(i % 3 == 0 ? "icon_chord" : i % 3 == 1 ? "icon_arpeggio" : "icon_harmony");
        }

        void Description(Rect inner, string text) =>
            Text(new Rect(inner.x + 10, inner.y + 216, inner.width - 20, 46), text ?? "", _small, Parchment, TextAnchor.UpperCenter);

        /// <summary>The accept (with price) and cancel buttons along the bottom of the panel.</summary>
        bool AcceptCancel(Rect inner, bool picked, bool afford, int cost, out bool cancel)
        {
            var y = inner.yMax - 62;
            var acc = new Rect(inner.center.x - 236, y, 260, 58);
            var can = new Rect(inner.center.x + 40, y, 196, 58);
            var accepted = Button(acc, "btn_accept", picked && afford, label: picked ? $"ACCEPT  ·  {cost}" : "ACCEPT");
            cancel = Button(can, "btn_cancel", true, label: "CANCEL");
            if (picked && !afford)
                Text(new Rect(acc.x, acc.yMax + 2, acc.width, 22), $"Need {cost - _runner.Groove} more Groove", _small, new Color(1f, 0.55f, 0.45f), TextAnchor.UpperCenter);
            return accepted;
        }

        // ------------------------------------------------------------------ beat track

        readonly List<Instrument> _laneInst = new();
        readonly List<int> _laneCount = new();

        /// <summary>
        /// The beat track: one lane per instrument in play (at most five), not one per tower, so the panel stays short
        /// however many towers are built. Towers of the same instrument share a lane and their hits are merged.
        /// </summary>
        void BeatTrack()
        {
            var towers = _runner.Towers;
            _laneInst.Clear();
            _laneCount.Clear();
            foreach (var inst in Palette)
            {
                var n = 0;
                foreach (var t in towers) if (t.Instrument == inst) n++;
                if (n == 0) continue;
                _laneInst.Add(inst);
                _laneCount.Add(n);
            }
            var rows = Mathf.Max(1, _laneInst.Count);
            const float rowH = 30, labelW = 176;
            var h = rows * rowH + 60;
            var r = new Rect(12, RefH - h - 6, _w - 24, h);
            Block(r);
            Slice(r, T("panel_beat"), 120, 120, 44, 44, Mathf.Min(0.62f, h / 265f));

            var laneX = r.x + labelW + 44;
            var laneW = r.xMax - 56 - laneX;
            var top = r.y + 30;
            if (towers.Count == 0)
            {
                Text(new Rect(r.x + 60, top - 4, r.width - 120, rowH + 8), "Beat track: click a pad by the path to place your first tower.", _body, Parchment, TextAnchor.MiddleCenter);
                return;
            }

            var c = _runner.Conductor;
            var now = double.IsNaN(_smoothStep) ? System.Math.Max(0, c.CurrentStep) : _smoothStep;
            var span = PastSteps + AheadSteps;
            var cellW = laneW / span;
            var first = (long)System.Math.Floor(now) - PastSteps;
            float X(double step) => laneX + (float)((step - now + PastSteps) * cellW);

            // Bar and beat lines across all lanes.
            for (var s = first; s <= first + span + 1; s++)
            {
                if (s < 0 || !BeatClock.IsBeat(s)) continue;
                var x = X(s);
                if (x < laneX || x > laneX + laneW) continue;
                var bar = BeatClock.IsBar(s);
                Fill(new Rect(x, top - 4, bar ? 2 : 1, rows * rowH + 6), bar ? new Color(1f, 0.82f, 0.45f, 0.55f) : new Color(1f, 1f, 1f, 0.12f));
            }

            for (var row = 0; row < _laneInst.Count; row++)
            {
                var inst = _laneInst[row];
                var count = _laneCount[row];
                var y = top + row * rowH;
                var col = LaneColor(inst);
                // Lane tag (instrument and how many towers play it) and line.
                var tag = new Rect(r.x + 40, y + 1, labelW, rowH - 3);
                Slice(tag, T("plaque"), 40, 40, 0, 0, tag.height / 109f);
                var label = inst.ToString().ToUpperInvariant() + (count > 1 ? $"  ×{count}" : "");
                Text(new Rect(tag.x + 18, tag.y, tag.width - 24, tag.height), label, _head, Color.Lerp(col, Color.white, 0.35f), size: 16);
                Fill(new Rect(laneX, y + rowH / 2 - 1, laneW, 2), new Color(col.r, col.g, col.b, 0.55f));

                var note = T("note_" + inst.ToString().ToLowerInvariant());
                for (var s = first; s <= first + span; s++)
                {
                    if (s < 0) continue;
                    // Merge this step's hits from every tower of the instrument: the biggest note, the longest hold.
                    var size = 0f;
                    var hold = 0;
                    foreach (var t in towers)
                    {
                        if (t.Instrument != inst) continue;
                        var hit = t.PatternFor(s)?.HitAt(s);
                        if (hit == null) continue;
                        size = Mathf.Max(size, hit.ChordSize >= 3 ? rowH : hit.Accent ? rowH - 4 : rowH - 8);
                        hold = Mathf.Max(hold, hit.HoldSteps);
                    }
                    if (size == 0) continue;
                    var x = X(s);
                    if (x < laneX - 4 || x > laneX + laneW) continue;
                    var past = s < now - 0.5;
                    if (hold > 1)
                    {
                        var hx = Mathf.Min(X(s + hold), laneX + laneW);
                        Fill(new Rect(x, y + rowH / 2 - 3, hx - x, 6), new Color(col.r, col.g, col.b, past ? 0.2f : 0.5f));
                    }
                    Img(new Rect(x - size / 2, y + (rowH - size) / 2, size, size), note, past ? new Color(1, 1, 1, 0.35f) : Color.white);
                }
            }

            // The playhead: hits fire as they cross it.
            var px = X(now);
            Img(new Rect(px - 9, top - 22, 18, rows * rowH + 40), T("playhead"));
        }

        // ------------------------------------------------------------------ help and end

        void Help()
        {
            var lv = _runner.Data.Level;
            var r = new Rect((_w - 620) / 2, 104, 620, 92);
            Block(r);
            Slice(r, T("panel_side"), 44, 44, 70, 70, 0.4f, new Color(1, 1, 1, 0.92f));
            Text(new Rect(r.x + 28, r.y + 12, r.width - 56, r.height - 20),
                $"{lv.name}: {lv.key} {lv.scale}{(_runner.Data.Progression != null ? ", chords " + _runner.Data.Progression.name : "")}, {lv.bpm} BPM{(_runner.Hard ? ", hard" : "")}.  Click a pad to build or upgrade; each tower fires on its own notes. " +
                "Scroll to zoom, Q/E to rotate, H hides this.", _small, Parchment, TextAnchor.UpperCenter);
        }

        void EndPanel()
        {
            var w = 620f;
            var r = new Rect((_w - w) / 2, RefH / 2 - 300, w, w * 525f / 636f);
            Block(r);
            Img(r, T("panel_upgrade"));
            var inner = new Rect(r.x + 50, r.y + 86, r.width - 100, r.height - 130);
            var won = _runner.State == LevelState.Won;
            Text(new Rect(inner.x, inner.y, inner.width, 60), won ? "ENCORE!" : "GIG OVER", _head, Gold, TextAnchor.MiddleCenter, 46);
            var line = won ? $"{_runner.Stars} of 3 stars   ·   {_runner.Fans} / {_runner.StartFans} fans kept"
                           : $"Reached wave {_runner.WaveIndex + 1} of {_runner.WaveCount}";
            Text(new Rect(inner.x, inner.y + 80, inner.width, 34), line, _body, Parchment, TextAnchor.MiddleCenter, 22);
            Text(new Rect(inner.x, inner.y + 120, inner.width, 30), $"{_runner.Kills} enemies stopped, {_runner.Leaks} got through", _body, Muted, TextAnchor.MiddleCenter);
            if (Button(new Rect(inner.center.x - 140, inner.yMax - 70, 280, 62), "btn_accept", true, label: "PLAY AGAIN"))
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        Instrument? _unlocked;
        float _unlockedUntil;

        void OnUnlocked(Instrument instrument)
        {
            _unlocked = instrument;
            _unlockedUntil = Time.time + 5f;
            // A crash and a held synth chord for the fanfare.
            var cam = Camera.main ? Camera.main.transform.position : Vector3.zero;
            foreach (var clip in new[] { "Samples/Drums/crash", "Samples/Synth/pad" })
                if (Resources.Load<AudioClip>(clip) is { } c) AudioSource.PlayClipAtPoint(c, cam, 0.8f);
        }

        void OnDestroy()
        {
            if (_runner) _runner.Unlocked -= OnUnlocked;
        }

        void Hint(string s)
        {
            _hint = s;
            _hintUntil = Time.time + 3f;
        }

        // ------------------------------------------------------------------ drawing helpers

        void Block(Rect r) => _blocking.Add(r);

        void Box(Rect r) => Slice(r, T("panel_side"), 44, 44, 70, 70, 0.55f);

        /// <summary>A kit button: picks the normal / hover / pressed / disabled art, draws an optional label, returns clicks.</summary>
        bool Button(Rect r, string prefix, bool enabled, bool selected = false, string label = null, GUIStyle style = null, bool arrowless = false)
        {
            var hover = enabled && r.Contains(Event.current.mousePosition);
            var pressed = hover && Mouse.current != null && Mouse.current.leftButton.isPressed;
            var state = !enabled ? "disabled" : pressed ? "pressed" : hover || selected ? "hover" : "normal";
            var tex = T($"{prefix}_{state}");
            if (arrowless)
            {
                // A small text button: the timber plaque, brighter on hover, grey when it can't be used.
                var tint = !enabled ? new Color(0.55f, 0.55f, 0.55f) : pressed ? new Color(0.8f, 0.75f, 0.7f) : hover ? new Color(1.15f, 1.1f, 1f) : Color.white;
                Slice(r, T("plaque"), 40, 40, 0, 0, r.height / 109f, tint);
            }
            else if (prefix is "btn_accept" or "btn_cancel") Slice(r, tex, 46, 46, 0, 0, r.height / 112f);
            else Img(r, tex);
            if (label != null)
                Text(r, label, style ?? _head, enabled ? Parchment : Muted, TextAnchor.MiddleCenter, style == null ? 22 : 0);
            return GUI.Button(r, GUIContent.none, GUIStyle.none) && enabled;
        }

        void Text(Rect r, string s, GUIStyle st, Color c, TextAnchor? align = null, int size = 0, bool shadow = true)
        {
            if (Event.current.type != EventType.Repaint) return;
            var oldSize = st.fontSize;
            var oldAlign = st.alignment;
            if (size > 0) st.fontSize = size;
            if (align.HasValue) st.alignment = align.Value;
            if (shadow)
            {
                st.normal.textColor = new Color(0.08f, 0.04f, 0.02f, 0.85f * c.a);
                GUI.Label(new Rect(r.x + 1.5f, r.y + 2f, r.width, r.height), s, st);
            }
            st.normal.textColor = c;
            GUI.Label(r, s, st);
            st.fontSize = oldSize;
            st.alignment = oldAlign;
        }

        void Img(Rect r, Texture2D t, Color? tint = null)
        {
            if (t == null || Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            if (tint.HasValue) GUI.color = tint.Value;
            GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        void Fill(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }

        /// <summary>
        /// Nine-slice draw: the corners keep their shape (borders in texture pixels, drawn at <paramref name="scale"/>),
        /// the edges and the middle stretch. A zero top/bottom border gives a horizontal three-slice.
        /// </summary>
        void Slice(Rect r, Texture2D t, float l, float rt, float tp, float b, float scale, Color? tint = null)
        {
            if (t == null || Event.current.type != EventType.Repaint) return;
            float tw = t.width, th = t.height;
            float dl = Mathf.Min(l * scale, r.width / 2), dr = Mathf.Min(rt * scale, r.width / 2);
            float dt = Mathf.Min(tp * scale, r.height / 2), db = Mathf.Min(b * scale, r.height / 2);
            float[] xs = { r.x, r.x + dl, r.xMax - dr, r.xMax };
            float[] ys = { r.y, r.y + dt, r.yMax - db, r.yMax };
            float[] us = { 0, l / tw, 1 - rt / tw, 1 };
            float[] vs = { 1, 1 - tp / th, b / th, 0 }; // texture v runs bottom-up
            var old = GUI.color;
            if (tint.HasValue) GUI.color = tint.Value;
            for (var iy = 0; iy < 3; iy++)
            for (var ix = 0; ix < 3; ix++)
            {
                var dst = new Rect(xs[ix], ys[iy], xs[ix + 1] - xs[ix], ys[iy + 1] - ys[iy]);
                if (dst.width <= 0.01f || dst.height <= 0.01f) continue;
                var uv = new Rect(us[ix], vs[iy + 1], us[ix + 1] - us[ix], vs[iy] - vs[iy + 1]);
                GUI.DrawTextureWithTexCoords(dst, t, uv, true);
            }
            GUI.color = old;
        }
    }
}
