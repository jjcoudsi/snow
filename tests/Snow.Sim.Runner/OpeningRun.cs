// Runner mode "opening" (M1-04): plays beats 0-5 with a scripted player at real-time pacing and prints the
// beat timeline. Fails (exit 1) if the first sale lands after 90 real seconds (GAME_PLAN 4.3 beat 5: ~1:30).
// Player pacing (assumed, not data): reads the texts, walks to Dex, reads each talk line, walks to Steve.
// Usage: dotnet run --project tests/Snow.Sim.Runner -- opening [--walk 20] [--line 3]
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Snow.Sim.Story;

namespace Snow.Sim.Runner
{
  public static class OpeningRun
  {
    public const double FirstSaleBudgetSec = 90;

    public static int Run(string[] args)
    {
      double walk = 20, line = 3, offer = 4;
      for (int i = 1; i < args.Length; i++)
      {
        if (args[i] == "--walk" && i + 1 < args.Length) walk = double.Parse(args[++i], CultureInfo.InvariantCulture);
        else if (args[i] == "--line" && i + 1 < args.Length) line = double.Parse(args[++i], CultureInfo.InvariantCulture);
      }
      string dataDir = FindDataDir();
      if (dataDir == null) { Console.Error.WriteLine("opening: Assets/SNOW/Resources/Data not found"); return 2; }
      GameDefs defs = DefsLoader.Load(n => { string p = Path.Combine(dataDir, n + ".json"); return File.Exists(p) ? File.ReadAllText(p) : null; });
      if (!defs.Ok) { Console.Error.WriteLine("opening: " + string.Join("; ", defs.Errors)); return 2; }

      var econ = EconomyRules.FromDefs(defs);
      var clock = GameClock.StartAt(defs.Start.Day, defs.Start.TimeMinute);
      var world = new WorldState();
      var story = new StoryState();
      var events = new EventQueue();
      var log = new List<SimEvent>();
      var opening = new Opening(new OpeningState(), OpeningRules.FromDefs(defs), world, new Inbox(story));
      var dr = DexRules.FromDefs(defs);
      var dex = new Dex(Dex.NewState(dr), dr, econ);
      var wallet = new Wallet(new WalletState { Dirty = defs.Start.Dirty, Clean = defs.Start.Clean, LimitsDay = 1 }, econ);
      var bag = new Inventory(new InventoryState { PackCapacity = 6, LooseCanCapacity = 24 });
      long step = (long)opening.Rules.GameSecPerRealSec;

      void Print()
      {
        events.Drain(log);
        foreach (var e in log)
        {
          if (e.Kind == SimEventKind.BeatFired)
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  {0,6:0.0}s  beat {1,2} ({2})", opening.PlaySec(clock), e.Value, (Beat)e.Value));
        }
        log.Clear();
      }
      void Play(double sec)
      {
        for (int i = 0; i < (int)Math.Ceiling(sec); i++) { clock.Skip(step); opening.Tick(clock, events); Print(); }
      }

      Console.WriteLine("opening: scripted player, walk " + walk + "s, " + line + "s per talk line");
      opening.Start(clock, events);
      Print();
      Play(opening.Rules.OpeningTextSec[opening.Rules.OpeningTextSec.Length - 1] + 1); // reads the five texts
      Play(walk);                                                                        // to the motel lot
      Conversation c = opening.TalkToDex(events);
      Print();
      if (c == null) { Console.WriteLine("opening: FAIL (Dex talk not available)"); return 1; }
      Play(line * (c.Lines.Length + 1));
      if (opening.FinishIntro(1, dex, bag, clock, events) != DexResult.Ok) { Console.WriteLine("opening: FAIL (no front)"); return 1; }
      Print();
      while (!opening.Fired(Beat.FirstBuyer) && opening.PlaySec(clock) < 600) Play(1);
      Play(offer);                                                                       // Steve's offer panel
      long price = opening.SellToSteve(bag, wallet, econ, null, "motel", clock, events);
      double t = opening.PlaySec(clock);
      Print();
      bool ok = price > 0 && t <= FirstSaleBudgetSec;
      Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "opening: first sale ${0} at {1:0.0}s (budget {2}s)", price, t, FirstSaleBudgetSec));
      Console.WriteLine(ok ? "opening: PASS" : "opening: FAIL");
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
