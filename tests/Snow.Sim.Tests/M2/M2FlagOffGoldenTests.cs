// M2a (docs/studio/wave8/M2A_APPOINTMENTS.md §5 "Flag off", §7.4 test 1): with tuning.features.m2 false the M1
// regulars behave byte-for-byte as before M2 code landed. The goldens were captured from the pre-M2 code.
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Snow.Sim.Runner;
using Snow.Sim.Tests.Customers;

namespace Snow.Sim.Tests.M2
{
  public class M2FlagOffGoldenTests
  {
    // Captured from the M1 code before any M2 hook existed (scenario below, seed 11).
    const string RegularsGolden = "bf0dfdb64e6b9baa";
    const string BotGolden = "dde670b4ec94a0df"; // seed 7: GATE at 34.9 min, day 5, deliveries 9

    /// <summary>FNV-1a 64 over the UTF-8 text: a stable digest of an event stream.</summary>
    internal static string Digest(string s)
    {
      ulong h = 14695981039346656037UL;
      foreach (byte b in Encoding.UTF8.GetBytes(s)) { h ^= b; h *= 1099511628211UL; }
      return h.ToString("x16");
    }

    /// <summary>Four game days of the three M1 regulars: every 5 game minutes the board ticks; two orders
    /// in three are filled at their minimum mix once open, the rest expire (misses, snitch rolls, leaving).</summary>
    internal static string RegularsScenario(GameDefs defs, out int events)
    {
      var rig = Reg.Make(11, RegularsRules.FromDefs(defs));
      long t0 = GameClock.AbsoluteSeconds(1, 8 * 60);
      foreach (var d in rig.Regs.Rules.Regulars) rig.Regs.Unlock(d.Id, t0);
      var log = new StringBuilder();
      events = 0;
      for (long t = t0; t < GameClock.AbsoluteSeconds(5, 8 * 60); t += 5 * GameClock.SecondsPerMinute)
      {
        GameClock c = GameClock.FromSave(t, 0);
        rig.Tick(c);
        foreach (Order o in rig.Board.Open.ToList())
        {
          if (o.Id % 3 == 0 || t < o.OpenAt) continue;
          rig.Give(o.ProductId, o.MinMix, o.Packs);
          rig.Board.Deliver(o.Id, rig.Bag, rig.Wallet, rig.Econ, t, false, rig.Events);
        }
        foreach (SimEvent e in rig.Drain()) { log.Append(t).Append(' ').Append(e).Append('\n'); events++; }
      }
      foreach (var s in rig.Regs.State.List) log.Append(s.Id).Append(' ').Append(s.Trust).Append(' ').Append(s.Left).Append('\n');
      log.Append("wallet ").Append(rig.Wallet.Dirty).Append('\n');
      return log.ToString();
    }

    [Test]
    public void FlagOff_M1RegularsOnly_EventStreamMatchesGolden()
    {
      GameDefs defs = Reg.Defs();
      string log = RegularsScenario(defs, out int n);
      Assert.That(n, Is.GreaterThan(20), "the scenario must exercise orders");
      Assert.That(Digest(log), Is.EqualTo(RegularsGolden), log);
    }

    [Test]
    public void FlagOff_M1Bot_Seed7_ReportMatchesGolden()
    {
      M1BotReport rep = new M1Bot(Reg.Defs(), 7).Play(45 * 60);
      string r = rep.ToString() + " deliveries " + rep.Deliveries + " beats " + string.Join(",", rep.BeatOrder);
      Assert.That(Digest(r), Is.EqualTo(BotGolden), r);
    }
  }
}
