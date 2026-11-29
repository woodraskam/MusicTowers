using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MusicTowers.EditorTools
{
    /// <summary>
    /// Builds the tower art prefabs from the Meshy family B models (the "living instrument" look), the same way Secret of
    /// Woodana's "Rebuild &lt;Name&gt;" scripts build its enemies. For every tower (drums, bass, guitar, keys, synth) and
    /// every model stage (base, t1, t2, t3) it:
    ///  1. imports <c>Towers/Models/&lt;tower&gt;_b[_tN].fbx</c> mesh-only and bakes it into one mesh asset that stands on
    ///     the ground at its centre, faces the camera (-Z) and is scaled to a height for its stage, with smoothed normals
    ///     in UV3 for the toon outline;
    ///  2. makes a Woodana/Toon material from the model's Meshy base colour texture;
    ///  3. saves <c>Resources/Towers/&lt;tower&gt;_&lt;stage&gt;.prefab</c>, which <see cref="Tower"/> loads per upgrade tier
    ///     (see <see cref="TowerArt"/> for which stage each tier shows);
    ///  4. renders a review sheet, one row per tower and one column per stage, to Design/Art/Towers/review.
    /// Menu: Music Towers &gt; Rebuild Tower Prefabs. Batch:
    /// <c>Unity.exe -batchmode -projectPath . -executeMethod MusicTowers.EditorTools.TowerSetup.BatchBuild -logFile towers.log</c>
    /// </summary>
    public static class TowerSetup
    {
        const string Dir = "Assets/MusicTowers/Towers";
        const string ModelDir = Dir + "/Models";
        const string MeshDir = Dir + "/Meshes";
        const string MatDir = Dir + "/Materials";
        const string PrefabDir = "Assets/MusicTowers/Resources/" + TowerArt.ResourcesFolder;
        const string RenderPath = "Design/Art/Towers/review/tower_prefabs_review.png";

        static readonly string[] Towers = { "drums", "bass", "guitar", "keys", "synth" };

        // Height (m) and widest footprint (m) per stage. A pad is 1.7 m across; the maxed tower may spill over it a little.
        static readonly float[] Heights = { 2.0f, 2.3f, 2.6f, 3.1f };
        static readonly float[] Footprints = { 1.8f, 2.1f, 2.4f, 2.8f };

        /// <summary>
        /// Extra yaw per tower so the face looks down -Z (toward the game camera). Meshy exports face +Z, so 180 by default;
        /// a tower whose review render shows its back can be turned here.
        /// </summary>
        static readonly Dictionary<string, float> Yaw = new() { };
        const float DefaultYaw = 180f;

        /// <summary>
        /// Models re-exported from Blender without the Y-up conversion (the t3 clean-ups) come in lying on their back;
        /// this pitch (degrees about X, after the yaw) stands them up.
        /// </summary>
        static readonly Dictionary<string, float> Pitch = new() { ["drums_b_t3"] = 90f, ["keys_b_t3"] = 90f };

        [MenuItem("Music Towers/Rebuild Tower Prefabs")]
        public static void Build()
        {
            foreach (var d in new[] { MeshDir, MatDir, PrefabDir }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
            var log = new System.Text.StringBuilder("[Towers] rebuilt:\n");
            foreach (var tower in Towers)
            {
                for (var stage = 0; stage < TowerArt.Stages.Length; stage++)
                {
                    var file = $"{tower}_b{(stage == 0 ? "" : "_t" + stage)}";
                    var fbx = $"{ModelDir}/{file}.fbx";
                    if (!File.Exists(fbx))
                    {
                        log.AppendLine($"- {file}: missing {fbx}, skipped");
                        continue;
                    }
                    var mesh = BakeMesh(fbx, file, Yaw.TryGetValue(tower, out var y) ? y : DefaultYaw, Heights[stage], Footprints[stage], out var raw,
                        Pitch.TryGetValue(file, out var p) ? p : 0f);
                    var mat = MakeMaterial(file, tower);
                    var prefabPath = $"{PrefabDir}/{TowerArt.PrefabName(tower, stage)}.prefab";
                    var root = new GameObject(TowerArt.PrefabName(tower, stage));
                    try
                    {
                        var model = new GameObject("Model");
                        model.transform.SetParent(root.transform, false);
                        model.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var r = model.AddComponent<MeshRenderer>();
                        r.sharedMaterial = mat;
                        r.shadowCastingMode = ShadowCastingMode.On;
                        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    }
                    finally { Object.DestroyImmediate(root); }
                    log.AppendLine($"- {file}: raw size {raw.x:0.00}x{raw.y:0.00}x{raw.z:0.00}, now {mesh.bounds.size.x:0.00}x{mesh.bounds.size.y:0.00}x{mesh.bounds.size.z:0.00}, " +
                                   $"{mesh.triangles.Length / 3} tris -> {prefabPath}");
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
            RenderReview();
        }

        public static void BatchBuild()
        {
            var code = 0;
            try { Build(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        // ---------------------------------------------------------------- mesh

        static Mesh BakeMesh(string fbx, string file, float yaw, float height, float footprint, out Vector3 rawSize, float pitch)
        {
            if (AssetImporter.GetAtPath(fbx) is not ModelImporter mi) throw new FileNotFoundException(fbx);
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.isReadable = true;
            mi.SaveAndReimport();

            // Meshy exports one mesh, but combine every filter in case a model was split in Blender.
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var filters = model.GetComponentsInChildren<MeshFilter>();
            if (filters.Length == 0) throw new InvalidDataException($"{fbx} has no mesh");
            var combine = new CombineInstance[filters.Length];
            var turn = Matrix4x4.Rotate(Quaternion.Euler(pitch, 0, 0) * Quaternion.Euler(0, yaw, 0));
            for (var i = 0; i < filters.Length; i++)
                combine[i] = new CombineInstance
                {
                    mesh = filters[i].sharedMesh,
                    transform = turn * model.transform.worldToLocalMatrix * filters[i].transform.localToWorldMatrix,
                };
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(combine, true, true);
            mesh.RecalculateBounds();

            // Stand it on the ground at its centre and scale it to the stage's height (narrowed to the footprint).
            var b = mesh.bounds;
            rawSize = b.size;
            var scale = Mathf.Min(height / Mathf.Max(b.size.y, 1e-4f), footprint / Mathf.Max(Mathf.Max(b.size.x, b.size.z), 1e-4f));
            var offset = new Vector3(b.center.x, b.min.y, b.center.z);
            var v = mesh.vertices;
            for (var i = 0; i < v.Length; i++) v[i] = (v[i] - offset) * scale;
            mesh.vertices = v;
            mesh.RecalculateBounds();
            if (mesh.normals.Length != v.Length) mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            SmoothNormalsToUV3(mesh);
            mesh.name = file;

            var path = $"{MeshDir}/{file}_mesh.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Average the normals of vertices that share a position into UV3 so the toon outline hull stays closed.</summary>
        static void SmoothNormalsToUV3(Mesh mesh)
        {
            var v = mesh.vertices;
            var n = mesh.normals;
            var sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => new(Mathf.RoundToInt(p.x * 4000f), Mathf.RoundToInt(p.y * 4000f), Mathf.RoundToInt(p.z * 4000f));
            for (var i = 0; i < v.Length; i++)
            {
                var k = Key(v[i]);
                sum[k] = (sum.TryGetValue(k, out var s) ? s : Vector3.zero) + n[i];
            }
            var uv3 = new List<Vector3>(v.Length);
            for (var i = 0; i < v.Length; i++)
            {
                var s = sum[Key(v[i])];
                uv3.Add(s.sqrMagnitude > 1e-8f ? s.normalized : n[i]);
            }
            mesh.SetUVs(3, uv3);
        }

        // ---------------------------------------------------------------- material

        static Material MakeMaterial(string file, string tower)
        {
            var tex = $"{ModelDir}/{file}_base_color.png";
            if (AssetImporter.GetAtPath(tex) is TextureImporter t && (t.maxTextureSize != 2048 || !t.mipmapEnabled || t.crunchedCompression))
            {
                t.maxTextureSize = 2048;
                t.mipmapEnabled = true;
                t.filterMode = FilterMode.Trilinear;
                t.textureCompression = TextureImporterCompression.CompressedHQ;
                t.crunchedCompression = false;
                t.SaveAndReimport();
            }
            var path = $"{MatDir}/{file}_Toon.mat";
            var shader = Shader.Find("Woodana/Toon");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_ShadeColor", new Color(0.72f, 0.66f, 0.72f));
            mat.SetColor("_OutlineColor", new Color(0.14f, 0.09f, 0.08f));
            mat.SetFloat("_OutlineWidth", 1.6f);
            mat.SetFloat("_OutlineNormalsUV3", 1f);
            mat.SetColor("_EmissionColor", Color.black);
            mat.SetTexture("_EmissionMap", null);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- review render

        /// <summary>One sheet: a row per tower (drums at the top), a column per stage (base on the left), seen as the game camera sees them.</summary>
        public static void RenderReview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.42f, 0.5f);

            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.15f, 0.2f);
            cam.orthographic = true;
            cam.orthographicSize = 1.9f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 40f;

            const int S = 384;
            var stages = TowerArt.Stages.Length;
            var sheet = new Texture2D(S * stages, S * Towers.Length, TextureFormat.RGB24, false);
            for (var row = 0; row < Towers.Length; row++)
            {
                for (var col = 0; col < stages; col++)
                {
                    var fab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{TowerArt.PrefabName(Towers[row], col)}.prefab");
                    if (!fab) continue;
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(fab);
                    // The game camera: 52 degrees down, from -Z.
                    var center = new Vector3(0, 1.4f, 0);
                    cam.transform.position = center + Quaternion.Euler(40f, 0f, 0f) * new Vector3(0, 0, -12f);
                    cam.transform.LookAt(center);
                    var rt = new RenderTexture(S, S, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, S, S), col * S, (Towers.Length - 1 - row) * S);
                    RenderTexture.active = prev;
                    rt.Release();
                    Object.DestroyImmediate(rt);
                    Object.DestroyImmediate(inst);
                }
            }
            sheet.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(RenderPath));
            File.WriteAllBytes(RenderPath, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            Debug.Log("[Towers] review render " + RenderPath);
        }
    }
}
