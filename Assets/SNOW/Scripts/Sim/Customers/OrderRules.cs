// Snow.Sim customers: the numbers the order board runs on (W2-05).
// Legacy() = today's prototype (SnowConfig defaults, SnowGame.MakeOrder and the order timer in
// SnowGame.Play), plus two fixes: orders expire 2 game hours after due with one miss penalty (OJ-01),
// and a customer never has two open orders (G-08, OJ-02).
using System.Collections.Generic;

namespace Snow.Sim
{
  public sealed class OrderRules
  {
    /// <summary>True: today's spawn rules. False: M1 rules; with a Regulars object the board takes orders from
    /// the regulars (M1-07).</summary>
    public bool LegacyRules = true;

    /// <summary>SnowConfig.maxOrders.</summary>
    public int MaxOpenTotal = 3;
    /// <summary>G-08: one open order per customer.</summary>
    public int MaxOpenPerCustomer = 1;

    // Spawn timer, real seconds (SnowConfig.orderGapMin/Max; new game 4 s, first pack → 1 s, new day 3 s).
    public double GapMinSec = 10, GapMaxSec = 20;
    public double FirstDelaySec = 4;
    public double AfterFirstPackSec = 1;
    public double DayStartDelaySec = 3;
    /// <summary>Gap × max(GapRepFloor, 1 − rep × GapPerRep).</summary>
    public double GapPerRep = 0.03, GapRepFloor = 0.5;
    /// <summary>No new orders from this minute of the day (20:30).</summary>
    public int LastSpawnMinute = 20 * 60 + 30;

    // Due time (SnowConfig.orderHours 3.5 h, capped at 22:00 the day it was placed).
    public int DueMinutes = 210;
    /// <summary>Due is capped at this minute of the placing day; -1 = no cap.</summary>
    public int DueCapMinute = 22 * 60;
    /// <summary>OJ-01: an order stays open this long after due (late delivery allowed), then expires.</summary>
    public int LateGraceMinutes = 120;

    // Order size: packs = 1 + floor(r × min(PacksCap, 1 + rep/5 + (day−1)/3)); min mix = min(6, 1 + floor(r × (2 + rep/4))).
    public double PacksCap = 3;
    public double PacksPerRep = 1.0 / 5, PacksPerDay = 1.0 / 3;
    public double MinMixBase = 2, MinMixPerRep = 1.0 / 4;
    public int MinMixMax = 6;

    // Reputation (today's rep: +1 per delivery, −1 per miss, never below 0).
    public int RepPerDelivery = 1, RepPerMiss = 1;

    /// <summary>Who orders (customers.json ids; today's eight).</summary>
    public readonly List<string> Customers = new List<string>
      { "brenda", "lil_tony", "gus", "dr_feld", "skater_jo", "mrs_pham", "chad", "old_walt" };
    /// <summary>Drop spot ids (today's eight, in SnowGame.MakeDrops order).</summary>
    public readonly List<string> Drops = new List<string>
      { "diner", "apts", "laundro", "apts2", "arcade", "shops", "park", "beach" };

    /// <summary>Text id a customer sends when an order expires.</summary>
    public string MissTextId = "cust.leave";

    public static OrderRules Legacy() => new OrderRules();

    /// <summary>Today's rules with the numbers customers.json has (orders block); the rest stay legacy.</summary>
    public static OrderRules FromDefs(GameDefs defs)
    {
      var r = new OrderRules { LegacyRules = false };
      if (defs == null) return r;
      OrderDefs o = defs.Orders;
      if (o.MaxOpenTotal > 0) r.MaxOpenTotal = o.MaxOpenTotal;
      if (o.MaxOpenPerCustomer > 0) r.MaxOpenPerCustomer = o.MaxOpenPerCustomer;
      if (o.DueGameHours > 0) r.DueMinutes = (int)System.Math.Round(o.DueGameHours * 60);
      r.DueCapMinute = -1; // open-ended 24 h clock (GAME_PLAN 6.1)
      if (o.TrustLateWindowGameHours > 0) r.LateGraceMinutes = (int)System.Math.Round(o.TrustLateWindowGameHours * 60); // M1: late ≤ 1 game hour
      return r;
    }
  }
}
