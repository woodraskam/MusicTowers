using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MusicTowers.EditorTools
{
    /// <summary>
    /// Player builds read the level data from StreamingAssets/Design, so Design/ is copied there right before a
    /// build and removed again afterwards (the editor always reads Design/ directly; there is only one copy in git).
    /// </summary>
    public sealed class DesignDataBuildStep : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        static string Source => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Design"));
        static string Target => Path.Combine(Application.dataPath, "StreamingAssets", "Design");

        public void OnPreprocessBuild(BuildReport report)
        {
            Clean();
            Copy(Source, Target);
            AssetDatabase.Refresh();
            Debug.Log("[MusicTowers] Copied Design/ to StreamingAssets/Design for the build");
        }

        public void OnPostprocessBuild(BuildReport report) => Clean();

        static void Clean()
        {
            if (Directory.Exists(Target)) Directory.Delete(Target, true);
            var meta = Target + ".meta";
            if (File.Exists(meta)) File.Delete(meta);
            var parent = Path.GetDirectoryName(Target);
            if (Directory.Exists(parent) && Directory.GetFileSystemEntries(parent).Length == 0)
            {
                Directory.Delete(parent);
                if (File.Exists(parent + ".meta")) File.Delete(parent + ".meta");
            }
            AssetDatabase.Refresh();
        }

        static void Copy(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from, "*.json", SearchOption.AllDirectories))
            {
                var dest = Path.Combine(to, Path.GetRelativePath(from, f));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Copy(f, dest, true);
            }
        }
    }
}
