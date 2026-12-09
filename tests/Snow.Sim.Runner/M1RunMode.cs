// Runner mode "m1": the scripted M1 bot for N seeds. Exit 1 if any seed misses the stage-2 gate inside the cap.
// Usage: dotnet run --project tests/Snow.Sim.Runner -- m1 [--seeds 10] [--first 1] [--minutes 45]
using System;
using System.Globalization;
using System.IO;

namespace Snow.Sim.Runner
{
  public static class M1RunMode
  {
    public static int Run(string[] args)
    {
      int seeds = 10; ulong first = 1; double minutes = 45; bool trace = false;
      for (int i = 1; i < args.Length; i++)
      {
        if (args[i] == "--seeds" && i + 1 < args.Length) seeds = int.Parse(args[++i], CultureInfo.InvariantCulture);
        else if (args[i] == "--first" && i + 1 < args.Length) first = ulong.Parse(args[++i], CultureInfo.InvariantCulture);
        else if (args[i] == "--trace") trace = true;
        else if (args[i] == "--minutes" && i + 1 < args.Length) minutes = double.Parse(args[++i], CultureInfo.InvariantCulture);
      }
      string dataDir = FindDataDir();
      if (dataDir == null) { Console.Error.WriteLine("m1: Assets/SNOW/Resources/Data not found"); return 2; }
      GameDefs defs = DefsLoader.Load(n => { string p = Path.Combine(dataDir, n + ".json"); return File.Exists(p) ? File.ReadAllText(p) : null; });
      if (!defs.Ok) { Console.Error.WriteLine("m1: " + string.Join("; ", defs.Errors)); return 2; }

      int reached = 0; double sum = 0, worst = 0;
      for (int k = 0; k < seeds; k++)
      {
        var bot = new M1Bot(defs, first + (ulong)k);
        if (trace) bot.Trace = Console.WriteLine;
        M1BotReport r = bot.Play(minutes * 60);
        Console.WriteLine("  " + r);
        if (r.ReachedGate) { reached++; sum += r.GateSec; worst = Math.Max(worst, r.GateSec); }
      }
      bool ok = reached == seeds;
      Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "m1: {0}/{1} seeds reached the stage-2 gate inside {2} min (mean {3:0.0} min, worst {4:0.0} min)",
        reached, seeds, minutes, reached > 0 ? sum / reached / 60 : 0, worst / 60));
      Console.WriteLine(ok ? "m1: PASS" : "m1: FAIL");
      return ok ? 0 : 1;
    }

    static string FindDataDir()
    {
      var d = new DirectoryInfo(AppContext.BaseDirectory);
      while (d != null)
      {
        string p = Path.Combine(d.FullName, "Assets", "SNOW", "Resources", "Data");
        if (Directory.Exists(p)) return p;
        d = d.Parent;
      }
      return null;
    }
  }
}
