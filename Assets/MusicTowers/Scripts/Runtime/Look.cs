using System.Collections.Generic;
using UnityEngine;

namespace MusicTowers
{
    /// <summary>Placeholder geometry and materials until the towers come through the Meshy pipeline.</summary>
    public static class Look
    {
        static readonly Dictionary<Color, Material> Toon = new();
        static readonly Dictionary<Color, Material> Glow = new();
        static Shader _toon, _fx;

        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        public static readonly int TintId = Shader.PropertyToID("_TintColor");

        /// <summary>Woodana's cel shader (Resources/Shaders), or URP Lit if it is missing.</summary>
        public static Material ToonMaterial(Color c)
        {
            if (Toon.TryGetValue(c, out var m)) return m;
            _toon ??= Shader.Find("Woodana/Toon") ?? Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(_toon) { name = "Toon " + ColorUtility.ToHtmlStringRGB(c), enableInstancing = true };
            m.SetColor(BaseColorId, c);
            Toon[c] = m;
            return m;
        }

        /// <summary>Additive unlit material (Woodana/Fx) for beams and rings.</summary>
        public static Material GlowMaterial(Color c)
        {
            if (Glow.TryGetValue(c, out var m)) return m;
            _fx ??= Shader.Find("Woodana/Fx") ?? Shader.Find("Universal Render Pipeline/Unlit");
            m = new Material(_fx) { name = "Glow " + ColorUtility.ToHtmlStringRGB(c) };
            m.SetColor(TintId, c);
            m.SetColor(BaseColorId, c);
            Glow[c] = m;
            return m;
        }

        public static GameObject Shape(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Color color,
            bool keepCollider = false, string name = null)
        {
            var go = GameObject.CreatePrimitive(type);
            if (name != null) go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = ToonMaterial(color);
            if (!keepCollider) Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        public static Color Hex(string hex) => DesignData.ParseColor(hex, Color.white);

        public static Color InstrumentColor(Instrument i) => i switch
        {
            Instrument.Drums => Hex("#e8553d"),
            Instrument.Bass => Hex("#3d7be8"),
            Instrument.Guitar => Hex("#f2b233"),
            Instrument.Keys => Hex("#46c47a"),
            Instrument.Synth => Hex("#c45ce0"),
            _ => Color.white,
        };
    }

    /// <summary>The enemies' route: straight runs between waypoints on the ground plane, walked by distance.</summary>
    public sealed class PathLine
    {
        readonly Vector3[] _points;
        readonly float[] _cumulative;

        public float Length { get; }
        public IReadOnlyList<Vector3> Points => _points;

        public PathLine(float[] flatXZ)
        {
            var n = flatXZ.Length / 2;
            _points = new Vector3[n];
            for (var i = 0; i < n; i++) _points[i] = new Vector3(flatXZ[i * 2], 0, flatXZ[i * 2 + 1]);
            _cumulative = new float[n];
            for (var i = 1; i < n; i++) _cumulative[i] = _cumulative[i - 1] + Vector3.Distance(_points[i - 1], _points[i]);
            Length = n > 0 ? _cumulative[n - 1] : 0;
        }

        public Vector3 PointAt(float d, out Vector3 direction)
        {
            if (_points.Length < 2)
            {
                direction = Vector3.forward;
                return _points.Length == 1 ? _points[0] : Vector3.zero;
            }
            d = Mathf.Clamp(d, 0, Length);
            var i = 1;
            while (i < _points.Length - 1 && _cumulative[i] < d) i++;
            var a = _points[i - 1];
            var b = _points[i];
            var seg = _cumulative[i] - _cumulative[i - 1];
            direction = (b - a).normalized;
            return seg > 0 ? Vector3.Lerp(a, b, (d - _cumulative[i - 1]) / seg) : b;
        }

        public Vector3 End => _points.Length > 0 ? _points[^1] : Vector3.zero;
    }
}
