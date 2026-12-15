namespace Snow.Sim
{
  /// <summary>Single source of the game version. ProjectSettings bundleVersion must equal <see cref="Version"/> (a test enforces it); SnowBuild stamps it at build time.</summary>
  public static class GameVersion
  {
    /// <summary>Semantic version, no suffix. Matches ProjectSettings bundleVersion.</summary>
    public const string Version = "0.1.0";
    /// <summary>Channel suffix ("-dev" until a release is cut; empty for a release).</summary>
    public const string Channel = "-dev";
    /// <summary>Version plus channel; what saves record and build folders are named after.</summary>
    public const string Full = Version + Channel;
  }
}
