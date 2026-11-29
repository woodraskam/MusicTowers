using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace MusicTowers.EditorTools
{
    /// <summary>
    /// Brings Secret of Woodana enemy art into Music Towers, art only. For each enemy it:
    ///  1. copies <c>Assets/Woodana/Enemies/&lt;Name&gt;/</c> from a local SecretOfWoodana checkout to
    ///     <c>Assets/MusicTowers/Enemies/&lt;Name&gt;/</c>, .meta files included, so the materials still find the
    ///     Woodana/Toon shader (same GUID, in Resources/Shaders) and the prefab still finds its meshes;
    ///  2. opens the copied prefab, strips Woodana's gameplay (its scripts are not in this project, plus physics),
    ///     and saves the art as <c>Assets/MusicTowers/Resources/Enemies/&lt;Name&gt;.prefab</c>, which
    ///     <see cref="Enemy"/> loads by the <c>art</c> name in Design/Enemies.json;
    ///  3. deletes the copied original prefab and writes a short report.
    /// Rigged enemies keep their Animator and controller; the game plays a Walk state if there is one.
    /// The meshes and textures are Git LFS files, so commit the result from the PC (cloud sessions can't push LFS).
    /// Menu: Music Towers &gt; Import Woodana Enemy Art. Batch:
    /// <c>Unity.exe -batchmode -quit -projectPath . -executeMethod MusicTowers.EditorTools.WoodanaEnemyImporter.BatchImport -woodana ..\SecretOfWoodana</c>
    /// </summary>
    public static class WoodanaEnemyImporter
    {
        /// <summary>The prototype's three: swarm, tank (and the boss, scaled up), off-beat dodger.</summary>
        public static readonly string[] Prototype = { "Shardling", "RunestoneRam", "Hushbell" };

        /// <summary>Other Woodana enemies that could join later (Lanternwisp swarm, InkBeast tank, Ripplemaw dodger).</summary>
        public static readonly string[] Candidates = { "Lanternwisp", "InkBeast", "Ripplemaw" };

        const string PrefKey = "MusicTowers.WoodanaPath";
        const string CopyRoot = "Assets/MusicTowers/Enemies";
        const string ResourcesRoot = "Assets/MusicTowers/Resources/Enemies";

        [MenuItem("Music Towers/Import Woodana Enemy Art (prototype three)")]
        public static void ImportPrototype() => Run(Prototype);

        [MenuItem("Music Towers/Import Woodana Enemy Art (all six)")]
        public static void ImportAll() => Run(Prototype.Concat(Candidates).ToArray());

        [MenuItem("Music Towers/Set SecretOfWoodana Folder...")]
        public static void PickFolder()
        {
            var picked = EditorUtility.OpenFolderPanel("SecretOfWoodana checkout", WoodanaRoot() ?? "..", "");
            if (!string.IsNullOrEmpty(picked)) EditorPrefs.SetString(PrefKey, picked);
        }

        public static void BatchImport()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-woodana");
            if (i >= 0 && i + 1 < args.Length) EditorPrefs.SetString(PrefKey, Path.GetFullPath(args[i + 1]));
            Run(Prototype);
        }

        /// <summary>The saved folder, else a sibling SecretOfWoodana next to this project.</summary>
        static string WoodanaRoot()
        {
            var saved = EditorPrefs.GetString(PrefKey, "");
            if (IsWoodana(saved)) return saved;
            var project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            foreach (var name in new[] { "SecretOfWoodana", "secretofwoodana", "Secret-of-Woodana" })
            {
                var sibling = Path.GetFullPath(Path.Combine(project, "..", name));
                if (IsWoodana(sibling)) return sibling;
            }
            return null;
        }

        static bool IsWoodana(string root) =>
            !string.IsNullOrEmpty(root) && Directory.Exists(Path.Combine(root, "Assets", "Woodana", "Enemies"));

        static void Run(string[] names)
        {
            var root = WoodanaRoot();
            if (root == null)
            {
                if (Application.isBatchMode)
                    throw new DirectoryNotFoundException("SecretOfWoodana checkout not found; pass -woodana <path>");
                PickFolder();
                root = WoodanaRoot();
                if (root == null) return;
            }

            var report = new StringBuilder($"Woodana enemy import from {root} at {DateTime.Now:yyyy-MM-dd HH:mm}\n");
            Directory.CreateDirectory(CopyRoot);
            Directory.CreateDirectory(ResourcesRoot);

            // 1. Copy the folders (with .meta files) and import them in one go.
            foreach (var name in names)
            {
                var src = Path.Combine(root, "Assets", "Woodana", "Enemies", name);
                if (!Directory.Exists(src))
                {
                    report.AppendLine($"- {name}: not found in Woodana, skipped");
                    continue;
                }
                var dst = Path.Combine(CopyRoot, name);
                if (Directory.Exists(dst)) FileUtil.DeleteFileOrDirectory(dst);
                FileUtil.CopyFileOrDirectory(src, dst);
                var srcMeta = src + ".meta";
                if (File.Exists(srcMeta)) File.Copy(srcMeta, dst + ".meta", true);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 2. Art-only prefabs under Resources.
            foreach (var name in names)
            {
                var copied = $"{CopyRoot}/{name}/{name}.prefab";
                if (!File.Exists(copied)) continue;
                var target = $"{ResourcesRoot}/{name}.prefab";
                var rootGo = PrefabUtility.LoadPrefabContents(copied);
                try
                {
                    var removed = Strip(rootGo);
                    rootGo.name = name;
                    PrefabUtility.SaveAsPrefabAsset(rootGo, target);
                    var renderers = rootGo.GetComponentsInChildren<Renderer>(true).Length;
                    var animated = rootGo.GetComponentInChildren<Animator>(true) != null;
                    report.AppendLine($"- {name}: {renderers} renderers{(animated ? ", Animator kept" : "")}, removed {removed} gameplay components -> {target}");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(rootGo);
                }
                AssetDatabase.DeleteAsset(copied);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            var reportPath = Path.Combine(CopyRoot, "IMPORT.md");
            File.WriteAllText(reportPath, report.ToString());
            AssetDatabase.ImportAsset(reportPath);
            Debug.Log("[MusicTowers] " + report);
        }

        /// <summary>Removes missing (Woodana) scripts, physics and audio from the whole hierarchy. Returns how many.</summary>
        static int Strip(GameObject root)
        {
            var count = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                count += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);

            foreach (var c in root.GetComponentsInChildren<Component>(true))
            {
                if (c is Rigidbody or Collider or CharacterController or AudioSource or UnityEngine.AI.NavMeshAgent)
                {
                    UnityEngine.Object.DestroyImmediate(c, true);
                    count++;
                }
            }
            return count;
        }
    }
}
