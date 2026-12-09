// Runner mode "m1": the scripted M1 bot for N seeds, per play style, with balance stats (M1-24).
// Usage: dotnet run --project tests/Snow.Sim.Runner -- m1 [--seeds 10] [--first 1] [--minutes 45]
//          [--style default|cautious|greedy|fighter|all] [--full] [--cadence fast|real] [--quiet] [--csv path] [--trace]
// --full keeps playing after the gate until the cap (net worth at fixed minutes). Exit 1 if any run soft-locks,
// or (without --full) if any seed misses the stage-2 gate inside the cap.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Snow.Sim.Runner
{
  public static class M1RunMode
  {
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static int Run(string[] args)
    {
      int seeds = 10; ulong first = 1; double minutes = 45; bool trace = false, full = false, quiet = false, real = false;
      string styleArg = "default", csv = null;
      for (int i = 1; i < args.Length; i++)
      {
        if (args[i] == "--seeds" && i + 1 < args.Length) seeds = int.Parse(args[++i], Inv);
        else if (args[i] == "--first" && i + 1 < args.Length) first = ulong.Parse(args[++i], Inv);
        else if (args[i] == "--trace") trace = true;
        else if (args[i] == "--full") full = true;
        else if (args[i] == "--cadence" && i + 1 < args.Length) real = args[++i] != "fast";
        else if (args[i] == "--quiet") quiet = true;
        else if (args[i] == "--style" && i + 1 < args.Length) styleArg = args[++i].ToLowerInvariant();
        else if (args[i] == "--csv" && i + 1 < args.Length) csv = args[++i];
        else if (args[i] == "--minutes" && i + 1 < args.Length) minutes = double.Parse(args[++i], Inv);
      }
      string dataDir = FindDataDir();
      if (dataDir == null) { Console.Error.WriteLine("m1: Assets/SNOW/Resources/Data not found"); return 2; }
      GameDefs defs = DefsLoader.Load(n => { string p = Path.Combine(dataDir, n + ".json"); return File.Exists(p) ? File.ReadAllText(p) : null; });
      if (!defs.Ok) { Console.Error.WriteLine("m1: " + string.Join("; ", defs.Errors)); return 2; }

      var styles = new List<M1Style>();
      if (styleArg == "all") styles.AddRange(new[] { M1Style.Default, M1Style.Cautious, M1Style.Greedy, M1Style.Fighter });
      else if (Enum.TryParse(styleArg, true, out M1Style one)) styles.Add(one);
      else { Console.Error.WriteLine("m1: unknown style " + styleArg); return 2; }

      var all = new List<M1BotReport>();
      bool ok = true;
      foreach (M1Style style in styles)
      {
        var reps = new List<M1BotReport>();
        for (int k = 0; k < seeds; k++)
        {
          var bot = new M1Bot(defs, first + (ulong)k, style) { PastGate = full, RealCadence = real };
          if (trace) bot.Trace = Console.WriteLine;
          M1BotReport r = bot.Play(minutes * 60);
          if (!quiet || r.SoftLock != null) Console.WriteLine("  " + style + " " + r);
          reps.Add(r);
        }
        all.AddRange(reps);
        Summary(style, reps, minutes);
        if (reps.Any(r => r.SoftLock != null)) ok = false;
        if (!full && reps.Any(r => !r.ReachedGate)) ok = false;
      }
      if (csv != null) WriteCsv(csv, all);
      Console.WriteLine(ok ? "m1: PASS" : "m1: FAIL");
      return ok ? 0 : 1;
    }

    static void Summary(M1Style style, List<M1BotReport> reps, double minutes)
    {
      int n = reps.Count;
      int reached = reps.Count(r => r.ReachedGate);
      Console.WriteLine(string.Format(Inv, "m1 [{0}]: {1}/{2} seeds reached the stage-2 gate inside {3} min", style, reached, n, minutes));
      Console.WriteLine("  gate min       " + Stat(reps.Where(r => r.ReachedGate).Select(r => r.GateSec / 60)));
      Console.WriteLine("  dex repaid min " + Stat(reps.Where(r => r.DexRepaidSec >= 0).Select(r => r.DexRepaidSec / 60))
        + string.Format(Inv, "  repaid {0:0.0}%  on time {1:0.0}%", Pct(reps, r => r.DexRepaidSec >= 0), Pct(reps, r => r.RepaidOnTime)));
      Console.WriteLine("  pistol min     " + Stat(reps.Where(r => r.PistolSec >= 0).Select(r => r.PistolSec / 60))
        + string.Format(Inv, "  by 35 {0:0.0}%  by 45 {1:0.0}%", Pct(reps, r => r.PistolSec >= 0 && r.PistolSec <= 35 * 60), Pct(reps, r => r.PistolSec >= 0 && r.PistolSec <= 45 * 60)));
      int samples = reps.Max(r => r.NetWorth.Count);
      for (int s = 1; s < samples; s++)
      {
        int idx = s;
        var v = reps.Where(r => r.NetWorth.Count > idx).Select(r => (double)r.NetWorth[idx]).ToList();
        if (v.Count > 0) Console.WriteLine(string.Format(Inv, "  net worth @{0,2} min ", idx * 5) + Stat(v, true) + string.Format(Inv, "  (n {0})", v.Count));
      }
      Console.WriteLine(string.Format(Inv,
        "  per run: busted {0:0.00} ({1:0.0}% runs), caught {2:0.00} ({3:0.0}%), KO {4:0.00} ({5:0.0}%), passed out {6:0.00} ({7:0.0}%), robbed {8:0.00} ({9:0.0}%), chases {10:0.00}, mercy fronts {11:0.00} ({12:0.0}%)",
        reps.Average(r => r.Busted), Pct(reps, r => r.Busted > 0), reps.Average(r => r.Caught), Pct(reps, r => r.Caught > 0),
        reps.Average(r => r.KnockedOut), Pct(reps, r => r.KnockedOut > 0), reps.Average(r => r.PassedOut), Pct(reps, r => r.PassedOut > 0),
        reps.Average(r => r.Robbed), Pct(reps, r => r.Robbed > 0), reps.Average(r => r.StarEpisodes), reps.Average(r => r.MercyFronts), Pct(reps, r => r.MercyFronts > 0)));
      var locks = reps.Where(r => r.SoftLock != null).ToList();
      Console.WriteLine(string.Format(Inv, "  soft locks: {0}{1}", locks.Count, locks.Count > 0 ? " seeds " + string.Join(",", locks.Select(r => r.Seed.ToString(Inv))) : ""));
    }

    static double Pct(List<M1BotReport> reps, Func<M1BotReport, bool> f) => reps.Count == 0 ? 0 : 100.0 * reps.Count(f) / reps.Count;

    static string Stat(IEnumerable<double> src, bool money = false)
    {
      var v = src.OrderBy(x => x).ToList();
      if (v.Count == 0) return "n/a";
      string f = money ? "0" : "0.0";
      return string.Format(Inv, "min {0} p10 {1} median {2} p90 {3} max {4}",
        v[0].ToString(f, Inv), Q(v, 0.10).ToString(f, Inv), Q(v, 0.5).ToString(f, Inv), Q(v, 0.9).ToString(f, Inv), v[v.Count - 1].ToString(f, Inv));
    }

    static double Q(List<double> sorted, double q)
    {
      double pos = q * (sorted.Count - 1);
      int lo = (int)Math.Floor(pos), hi = Math.Min(sorted.Count - 1, lo + 1);
      return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo);
    }

    static void WriteCsv(string path, List<M1BotReport> reps)
    {
      var sb = new StringBuilder("style,seed,gate,gate_min,dex_repaid_min,on_time,pistol_min,busted,caught,ko,passed_out,robbed,recovered,chases,mercy,sales,deliveries,dirty,clean,softlock,nw0,nw5,nw10,nw15,nw20,nw25,nw30,nw35,nw40,nw45\n");
      foreach (M1BotReport r in reps)
      {
        sb.Append(string.Format(Inv, "{0},{1},{2},{3:0.00},{4:0.00},{5},{6:0.00},{7},{8},{9},{10},{11},{12},{13},{14},{15},{16},{17},{18},{19}",
          r.Style, r.Seed, r.ReachedGate ? 1 : 0, r.GateSec / 60, r.DexRepaidSec / 60, r.RepaidOnTime ? 1 : 0, r.PistolSec / 60,
          r.Busted, r.Caught, r.KnockedOut, r.PassedOut, r.Robbed, r.Recovered, r.StarEpisodes, r.MercyFronts, r.StreetSales, r.Deliveries,
          r.Dirty, r.Clean, r.SoftLock != null ? 1 : 0));
        for (int i = 0; i < 10; i++) sb.Append(',').Append(i < r.NetWorth.Count ? r.NetWorth[i].ToString(Inv) : "");
        sb.Append('\n');
      }
      File.WriteAllText(path, sb.ToString());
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
