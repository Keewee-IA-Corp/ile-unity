using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Build WebGL pour GitHub Pages.
///   unity build . --target WebGL --execute-method WebGLBuild.Build --output docs
/// GitHub Pages n'envoie pas d'en-tête Content-Encoding pour les fichiers .gz : on compresse en Gzip
/// et on active le Decompression Fallback (le loader décompresse lui-même en JavaScript).
/// </summary>
public static class WebGLBuild
{
    const string DefaultOutput = "docs";

    [MenuItem("Build/WebGL (GitHub Pages)")]
    public static void BuildFromMenu() => Run(DefaultOutput);

    public static void Build()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-buildOutput");
        string output = i >= 0 && i + 1 < args.Length ? args[i + 1] : DefaultOutput;
        var report = Run(output);
        if (Application.isBatchMode)
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    public static BuildReport Run(string output)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);

        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.nameFilesAsHashes = false;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.productName = "Ile";

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0 || scenes[0] != "Assets/Scenes/Ile.unity")
            scenes = new[] { "Assets/Scenes/Ile.unity" };

        // Nettoie la sortie, sans toucher à .nojekyll
        string full = Path.GetFullPath(output);
        if (Directory.Exists(full))
            foreach (var entry in Directory.EnumerateFileSystemEntries(full))
            {
                if (Path.GetFileName(entry) == ".nojekyll") continue;
                if (Directory.Exists(entry)) Directory.Delete(entry, true); else File.Delete(entry);
            }

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = output,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        });

        Directory.CreateDirectory(full);
        File.WriteAllText(Path.Combine(full, ".nojekyll"), "");

        var s = report.summary;
        Debug.Log($"[WebGLBuild] {s.result} en {s.totalTime.TotalSeconds:F0} s, {s.totalSize / (1024f * 1024f):F1} Mo, {s.totalErrors} erreur(s) → {full}");
        return report;
    }
}
