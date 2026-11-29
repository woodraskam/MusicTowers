using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MusicTowers
{
    /// <summary>
    /// Builds the whole prototype level from Design/Levels/&lt;levelId&gt;.level.json at Play: ground, path, pads,
    /// speaker stones, the mosh pit, camera, light, conductor, level runner and HUD. The scene holds only this
    /// component, so the level stays data and the scene file never needs merging.
    /// </summary>
    public sealed class PrototypeBootstrap : MonoBehaviour
    {
        public string levelId = "rock_01";
        public bool hard;

        public static string LoadError { get; private set; }

        Camera _camera;
        LevelRunner _runner;
        PrototypeHud _hud;
        float _yaw, _zoom = 1;
        Vector3 _focus;

        void Start()
        {
            LoadError = null;
            DesignData data;
            try
            {
                data = DesignData.Load(levelId);
            }
            catch (Exception e)
            {
                LoadError = e.Message;
                Debug.LogException(e);
                BuildCameraAndLight(Vector3.zero);
                gameObject.AddComponent<PrototypeHud>();
                return;
            }

            var level = data.Level;
            var path = new PathLine(level.path);
            BuildCameraAndLight(Vector3.zero);
            BuildGround(path);

            var conductor = new GameObject("Conductor").AddComponent<Conductor>();
            var bank = new SampleBank(data);

            var crowd = new GameObject("Mosh Pit").AddComponent<MoshCrowd>();
            path.PointAt(path.Length, out var endDir);
            _runner = new GameObject("Level").AddComponent<LevelRunner>();
            crowd.Init(_runner, path.End, endDir);

            BuildPads(level, _runner);
            _runner.Init(data, conductor, path, crowd, hard);

            _hud = gameObject.AddComponent<PrototypeHud>();
            _hud.Init(_runner);
            if (PrototypeAutopilot.Requested) gameObject.AddComponent<PrototypeAutopilot>().Init(_runner);

            conductor.Begin(level.bpm, data, bank);
            Debug.Log($"[MusicTowers] {level.name}: {level.key} {level.scale}, {level.bpm} BPM, {level.waves.Length} waves, " +
                      $"{data.Segments.Count} segments");
        }

        void BuildCameraAndLight(Vector3 focus)
        {
            _focus = focus;
            _camera = Camera.main;
            if (_camera == null)
            {
                var cam = new GameObject("Main Camera") { tag = "MainCamera" };
                _camera = cam.AddComponent<Camera>();
                cam.AddComponent<AudioListener>();
            }
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Look.Hex("#1d1a24");
            _camera.fieldOfView = 40;
            PlaceCamera();

            if (FindAnyObjectByType<Light>() == null)
            {
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.2f;
                sun.color = Look.Hex("#fff1dc");
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(52, -35, 0);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Look.Hex("#5a5068");
        }

        /// <summary>Fixed 3/4 top-down view; light zoom (scroll) and rotate (Q/E) only.</summary>
        void PlaceCamera()
        {
            var dist = 46f * _zoom;
            var rot = Quaternion.Euler(52, _yaw, 0);
            _camera.transform.position = _focus + rot * new Vector3(0, 0, -dist);
            _camera.transform.rotation = rot;
        }

        void Update()
        {
            if (_camera == null) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var changed = false;
            if (kb != null)
            {
                var turn = (kb.eKey.isPressed ? 1 : 0) - (kb.qKey.isPressed ? 1 : 0);
                if (turn != 0)
                {
                    _yaw = Mathf.Clamp(_yaw + turn * 60 * Time.deltaTime, -35, 35);
                    changed = true;
                }
                if (kb.hKey.wasPressedThisFrame && _hud) _hud.ShowHelp = !_hud.ShowHelp;
            }
            if (mouse != null)
            {
                var scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    _zoom = Mathf.Clamp(_zoom - Mathf.Sign(scroll) * 0.06f, 0.65f, 1.15f);
                    changed = true;
                }
                if (mouse.leftButton.wasPressedThisFrame && _hud && !_hud.PointerOverHud(mouse.position.ReadValue()))
                    Click(mouse.position.ReadValue());
            }
            if (changed) PlaceCamera();
        }

        void Click(Vector2 screen)
        {
            var ray = _camera.ScreenPointToRay(screen);
            Pad pad = null;
            if (Physics.Raycast(ray, out var hit, 200f))
                pad = hit.collider.GetComponentInParent<Pad>() ?? hit.collider.GetComponentInParent<Tower>()?.Pad;
            if (pad != null)
                _hud.Select(pad);
            else
                _hud.Select(null);
        }

        // ------------------------------------------------------------------ world

        void BuildGround(PathLine path)
        {
            var root = new GameObject("World").transform;
            Look.Shape(PrimitiveType.Cube, root, new Vector3(0, -0.5f, 0), new Vector3(52, 1, 36), Look.Hex("#4f7a4a"), name: "Ground");

            // Path: one slab per straight run plus a round joint at each corner.
            var pathColor = Look.Hex("#b49a74");
            var pts = path.Points;
            for (var i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1];
                var b = pts[i];
                var mid = (a + b) * 0.5f;
                var len = Vector3.Distance(a, b);
                var slab = Look.Shape(PrimitiveType.Cube, root, mid + Vector3.up * 0.02f, new Vector3(2, 0.06f, len), pathColor, name: "Path");
                slab.transform.rotation = Quaternion.LookRotation(b - a);
            }
            for (var i = 0; i < pts.Count; i++)
                Look.Shape(PrimitiveType.Cylinder, root, pts[i] + Vector3.up * 0.02f, new Vector3(2, 0.031f, 2), pathColor, name: "Corner");

            // Spawn gate at the start.
            path.PointAt(0, out var startDir);
            var gate = Look.Shape(PrimitiveType.Cube, root, pts[0] - startDir * 0.6f + Vector3.up * 1.1f, new Vector3(3, 2.2f, 0.4f), Look.Hex("#3b2e4a"), name: "Gate");
            gate.transform.rotation = Quaternion.LookRotation(startDir);
        }

        void BuildPads(LevelDef level, LevelRunner runner)
        {
            var root = new GameObject("Pads").transform;
            for (var i = 0; i < level.pads.Length; i++)
            {
                var def = level.pads[i];
                var go = Look.Shape(PrimitiveType.Cylinder, root, new Vector3(def.x, 0.06f, def.z), new Vector3(1.7f, 0.06f, 1.7f),
                    def.speaker ? Look.Hex("#d9b8ff") : Look.Hex("#8c8796"), keepCollider: true, name: "Pad " + i);
                var pad = go.AddComponent<Pad>();
                pad.Index = i;
                pad.Def = def;
                runner.Pads.Add(pad);

                if (def.speaker)
                {
                    // Speaker stone beside the pad, on the side away from the path.
                    var outward = new Vector3(def.x, 0, def.z).normalized;
                    if (outward == Vector3.zero) outward = Vector3.right;
                    var stonePos = new Vector3(def.x, 0, def.z) + Quaternion.Euler(0, 90, 0) * outward * 1.4f;
                    var stone = Look.Shape(PrimitiveType.Cube, root, stonePos + Vector3.up * 0.7f, new Vector3(0.7f, 1.4f, 0.6f), Look.Hex("#2b2433"), name: "Speaker Stone");
                    Look.Shape(PrimitiveType.Cylinder, stone.transform, new Vector3(0, 0.15f, -0.51f), new Vector3(0.7f, 0.02f, 0.55f), Look.Hex("#9a7bd0"))
                        .transform.localRotation = Quaternion.Euler(90, 0, 0);
                }
            }
        }
    }
}
