using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace Snow.Sim.Tests
{
  // Guards the Sim/ rules: plain C#, no engine types, no unseeded randomness.
  public class PurityTests
  {
    static readonly string[] Forbidden = { "UnityEngine", "System.Random(", "UnityEngine.Random" };

    static string SimDir()
    {
      var attr = typeof(PurityTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == "SimSourceDir");
      Assert.That(attr, Is.Not.Null, "SimSourceDir metadata missing from the test assembly");
      return attr.Value;
    }

    [Test]
    public void SimFolderHasSources()
    {
      var dir = SimDir();
      Assert.That(Directory.Exists(dir), Is.True, "Sim folder not found: " + dir);
      Assert.That(Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories), Is.Not.Empty,
        "No .cs files under " + dir);
    }

    [Test]
    public void NoUnityOrSystemRandomInSim()
    {
      var dir = SimDir();
      var hits = new List<string>();
      foreach (var file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
      {
        var lines = File.ReadAllLines(file);
        for (int i = 0; i < lines.Length; i++)
          foreach (var bad in Forbidden)
            if (lines[i].IndexOf(bad, StringComparison.Ordinal) >= 0)
              hits.Add(Path.GetRelativePath(dir, file) + ":" + (i + 1) + " contains '" + bad + "'");
      }
      Assert.That(hits, Is.Empty, "Sim/ must stay engine-free and seeded:\n" + string.Join("\n", hits));
    }
  }
}
