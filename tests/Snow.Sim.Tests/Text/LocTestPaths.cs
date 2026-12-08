using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace Snow.Sim.Tests.Text
{
  // Repo paths for the Loc tests, derived from the SimSourceDir metadata the test csproj bakes in.
  static class LocTestPaths
  {
    public static string SimDir
    {
      get
      {
        var attr = typeof(LocTestPaths).Assembly
          .GetCustomAttributes<AssemblyMetadataAttribute>()
          .FirstOrDefault(a => a.Key == "SimSourceDir");
        Assert.That(attr, Is.Not.Null, "SimSourceDir metadata missing from the test assembly");
        return attr.Value;
      }
    }

    public static string ScriptsDir => Path.GetFullPath(Path.Combine(SimDir, ".."));
    public static string RepoRoot => Path.GetFullPath(Path.Combine(SimDir, "..", "..", "..", ".."));
    public static string EnJson => Path.Combine(RepoRoot, "Assets", "SNOW", "Resources", "Data", "strings", "en.json");
    public static string Baseline => Path.Combine(RepoRoot, "tests", "Snow.Sim.Tests", "Text", "loc-baseline.txt");

    public static string ReadEnJson()
    {
      Assert.That(File.Exists(EnJson), Is.True, "en.json not found: " + EnJson);
      return File.ReadAllText(EnJson, System.Text.Encoding.UTF8);
    }
  }
}
