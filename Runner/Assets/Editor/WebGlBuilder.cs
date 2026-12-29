using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class WebGlBuilder
{
    const string ScenePath = "Assets/Scenes/CoastalFront.unity";

    [MenuItem("Tools/Coastal Front/Build WebGL (GitHub Pages)")]
    public static void BuildGitHubPages()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
        string outDir = Path.Combine(repoRoot, "docs");
        Directory.CreateDirectory(outDir);

        // GitHub Pages serves .br without Content-Encoding headers, so enable JS decompression fallback.
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.nameFilesAsHashes = false;

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        Debug.Log($"[WebGlBuilder] Building WebGL to {outDir} ...");
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            // Copy zero-Wi-Fi second-screen booth leaderboard next to index.html
            string boardSrc = Path.Combine(repoRoot, "Web", "board.html");
            string boardDst = Path.Combine(outDir, "board.html");
            if (File.Exists(boardSrc))
                File.Copy(boardSrc, boardDst, true);

            // Prevent GitHub Pages Jekyll from ignoring any files
            File.WriteAllText(Path.Combine(outDir, ".nojekyll"), "");

            double mb = summary.totalSize / (1024.0 * 1024.0);
            Debug.Log($"[WebGlBuilder] SUCCEEDED ({mb:0.1f} MB) -> {outDir}. Push docs/ to GitHub main and open GitHub Pages!");
        }
        else
        {
            Debug.LogError($"[WebGlBuilder] FAILED: {summary.result} ({summary.totalErrors} errors)");
        }
    }
}
