using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Debug = UnityEngine.Debug;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Local command line builds. CI uses game-ci's default builder; these do the same
/// thing on your own machine (scenes from Build Settings, output under Builds/).
///
///   Unity.exe -batchmode -quit -projectPath . -executeMethod BuildCommands.BuildWindows -logFile build.log
///
/// Tools/Build/build-local.ps1 wraps this for both platforms and then publishes the zips to the
/// woodcasa share with Tools/Build/publish-latest.ps1. Every successful build writes
/// build-info.txt (commit, branch, time) next to its output so a published zip says what it is.
/// </summary>
public static class BuildCommands
{
    [MenuItem("Build/Windows (Builds/Windows)")]
    public static void BuildWindows() =>
        Build(BuildTarget.StandaloneWindows64, Path.Combine("Builds", "Windows", "MusicTowers.exe"));

    [MenuItem("Build/macOS (Builds/macOS)")]
    public static void BuildMac()
    {
        SetMacUniversal();
        Build(BuildTarget.StandaloneOSX, Path.Combine("Builds", "macOS", "MusicTowers.app"));
    }

    /// <summary>
    /// One .app for both Apple Silicon and Intel Macs. UserBuildSettings lives in the Mac Build
    /// Support module, so it's set by reflection: the editor scripts still compile on machines
    /// (and CI images) that don't have that module.
    /// </summary>
    static void SetMacUniversal()
    {
        var settings = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("UnityEditor.OSXStandalone.UserBuildSettings", false))
            .FirstOrDefault(t => t != null);
        var arch = settings?.GetProperty("architecture", BindingFlags.Public | BindingFlags.Static);
        if (arch == null || !arch.PropertyType.IsEnum || !Enum.IsDefined(arch.PropertyType, "x64ARM64"))
        {
            Debug.LogWarning("Mac Build Support not found; building the macOS player with the default architecture.");
            return;
        }
        arch.SetValue(null, Enum.Parse(arch.PropertyType, "x64ARM64"));
        Debug.Log($"macOS architecture: {arch.GetValue(null)}");
    }

    static void Build(BuildTarget target, string outputPath)
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
            throw new InvalidOperationException("No enabled scenes in Build Settings.");

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputPath,
            target = target,
            options = BuildOptions.None,
        });

        var summary = report.summary;
        Debug.Log($"Build {summary.result}: {target} -> {outputPath}, {summary.totalSize / (1024 * 1024)} MB, " +
                  $"{summary.totalErrors} errors, {summary.totalTime.TotalSeconds:F0}s");

        if (summary.result == BuildResult.Succeeded)
            WriteBuildInfo(target, outputPath);

        if (Application.isBatchMode)
            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    /// <summary>build-info.txt next to the build output, read by Tools/Build/publish-latest.ps1.</summary>
    static void WriteBuildInfo(BuildTarget target, string outputPath)
    {
        try
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            var lines = new[]
            {
                "product=" + PlayerSettings.productName,
                "platform=" + (target == BuildTarget.StandaloneOSX ? "macOS" : "Windows"),
                "commit=" + Git("rev-parse HEAD"),
                "branch=" + Git("rev-parse --abbrev-ref HEAD"),
                "dirty=" + (string.IsNullOrEmpty(Git("status --porcelain --untracked-files=no")) ? "false" : "true"),
                "version=" + PlayerSettings.bundleVersion,
                "unity=" + Application.unityVersion,
                "built=" + DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ssK"),
            };
            File.WriteAllLines(Path.Combine(dir, "build-info.txt"), lines);
        }
        catch (Exception e)
        {
            Debug.LogWarning("Couldn't write build-info.txt: " + e.Message);
        }
    }

    static string Git(string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo("git", arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Directory.GetCurrentDirectory(),
            };
            using var p = Process.Start(psi);
            var output = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit(10000);
            return p.ExitCode == 0 ? output : "";
        }
        catch
        {
            return "";
        }
    }
}