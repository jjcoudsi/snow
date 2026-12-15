using System;
using System.IO;
using System.Linq;
using System.Text;
using Snow.Sim;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Snow.EditorTools
{
  /// <summary>
  /// One-command player builds (M1-25). Batch: -executeMethod Snow.EditorTools.SnowBuild.BuildWindows
  /// (or BuildMac); add -snowDev for a development build. Output: Builds/&lt;platform&gt;/SNOW-&lt;version&gt;/.
  /// Exit code 0 on success, 1 on failure. Driven by Tools/Build/build.cmd and build.sh.
  /// </summary>
  public static class SnowBuild
  {
    const string DevFlag = "-snowDev";

    [MenuItem("SNOW/Build/Windows (64-bit)")]
    public static void BuildWindowsMenu() { Run(BuildTarget.StandaloneWindows64, false, false); }

    [MenuItem("SNOW/Build/Windows (64-bit, development)")]
    public static void BuildWindowsDevMenu() { Run(BuildTarget.StandaloneWindows64, true, false); }

    [MenuItem("SNOW/Build/macOS")]
    public static void BuildMacMenu() { Run(BuildTarget.StandaloneOSX, false, false); }

    [MenuItem("SNOW/Build/macOS (development)")]
    public static void BuildMacDevMenu() { Run(BuildTarget.StandaloneOSX, true, false); }

    /// <summary>-executeMethod entry point.</summary>
    public static void BuildWindows() { Run(BuildTarget.StandaloneWindows64, HasArg(DevFlag), true); }

    /// <summary>-executeMethod entry point.</summary>
    public static void BuildMac() { Run(BuildTarget.StandaloneOSX, HasArg(DevFlag), true); }

    static bool HasArg(string name)
    {
      return Environment.GetCommandLineArgs().Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
    }

    static void Run(BuildTarget target, bool development, bool exitWhenDone)
    {
      int code;
      try { code = Build(target, development); }
      catch (Exception e)
      {
        Debug.LogError("SNOW build: exception: " + e);  // loc-ok: log text
        code = 1;
      }
      if (exitWhenDone) EditorApplication.Exit(code);
    }

    static int Build(BuildTarget target, bool development)
    {
      var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
      if (scenes.Length == 0)
      {
        Debug.LogError("SNOW build: no enabled scenes in Build Settings.");  // loc-ok: log text
        return 1;
      }

      PlayerSettings.bundleVersion = GameVersion.Version;

      var projectRoot = Path.GetDirectoryName(Application.dataPath);
      var platformDir = target == BuildTarget.StandaloneOSX ? "Mac" : "Windows";
      var outDir = Path.Combine(projectRoot, "Builds", platformDir, "SNOW-" + GameVersion.Full);
      // Build into a sibling temp folder so a failed build never destroys the last good one.
      var tmpDir = outDir + ".tmp";
      if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true);
      Directory.CreateDirectory(tmpDir);
      var exeName = target == BuildTarget.StandaloneOSX ? "SNOW.app" : "SNOW.exe";

      var options = new BuildPlayerOptions
      {
        scenes = scenes,
        locationPathName = Path.Combine(tmpDir, exeName),
        target = target,
        options = development ? BuildOptions.Development : BuildOptions.None,
      };

      Debug.Log("SNOW build: " + target + (development ? " (development)" : "") + " -> " + outDir + " (via " + tmpDir + ")");  // loc-ok: log text
      var report = BuildPipeline.BuildPlayer(options);
      var summary = report.summary;

      string finalOutput = summary.outputPath;
      if (summary.result == BuildResult.Succeeded)
      {
        try
        {
          if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
          Directory.Move(tmpDir, outDir);
          finalOutput = Path.Combine(outDir, exeName);
        }
        catch (Exception e)
        {
          Debug.LogError("SNOW build: could not move " + tmpDir + " into place: " + e.Message);  // loc-ok: log text
          return 1;
        }
      }
      else
      {
        try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); }
        catch (Exception e) { Debug.LogWarning("SNOW build: could not delete " + tmpDir + ": " + e.Message); }  // loc-ok: log text
      }

      var sb = new StringBuilder();
      sb.AppendLine("SNOW build report");  // loc-ok: log text
      sb.AppendLine("  result:   " + summary.result);
      sb.AppendLine("  version:  " + GameVersion.Full + (development ? " (development)" : ""));
      sb.AppendLine("  platform: " + summary.platform);
      sb.AppendLine("  output:   " + finalOutput);
      sb.AppendLine("  size:     " + (summary.totalSize / (1024.0 * 1024.0)).ToString("F1") + " MiB");
      sb.AppendLine("  time:     " + summary.totalTime.TotalSeconds.ToString("F1") + " s");
      sb.AppendLine("  errors:   " + summary.totalErrors + ", warnings: " + summary.totalWarnings);
      if (summary.result != BuildResult.Succeeded)
      {
        foreach (var step in report.steps)
          foreach (var msg in step.messages)
            if (msg.type == LogType.Error || msg.type == LogType.Exception)
              sb.AppendLine("  ERROR: " + msg.content);
      }
      Debug.Log(sb.ToString());  // loc-ok: log text
      return summary.result == BuildResult.Succeeded ? 0 : 1;
    }
  }
}
