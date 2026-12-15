using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Snow.Sim.Tests.Text;

namespace Snow.Sim.Tests
{
  public class GameVersionTests
  {
    [Test]
    public void VersionMatchesProjectSettingsBundleVersion()
    {
      var path = Path.Combine(LocTestPaths.RepoRoot, "ProjectSettings", "ProjectSettings.asset");
      Assert.That(File.Exists(path), Is.True, "ProjectSettings.asset not found: " + path);
      var m = Regex.Match(File.ReadAllText(path), @"^\s*bundleVersion:\s*(\S+)\s*$", RegexOptions.Multiline);
      Assert.That(m.Success, Is.True, "bundleVersion line missing");
      Assert.That(m.Groups[1].Value, Is.EqualTo(GameVersion.Version));
    }

    [Test]
    public void FullIsVersionPlusChannelAndSavesUseIt()
    {
      Assert.That(GameVersion.Full, Is.EqualTo(GameVersion.Version + GameVersion.Channel));
      Assert.That(global::Snow.Sim.Save.SaveData.CurrentGameVersion, Is.EqualTo("0.1.0-dev"));
    }
  }
}
