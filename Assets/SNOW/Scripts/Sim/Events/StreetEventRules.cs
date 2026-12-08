// Snow.Sim events (M1-22): what the 5 M1 street events do once live. The Runtime calls these when the
// player acts (a sale, buying the coffee, walking through the checkpoint...) and applies the result to
// the world (wallet, stars, Known, inventory). Numbers come from events.json; text is string ids.
namespace Snow.Sim.Events
{
  /// <summary>The 5 M1 event ids (events.json). Ids are never renamed once shipped.</summary>
  public static class StreetEventIds
  {
    public const string HotTip = "dex_hot_tip";
    public const string LunchBreak = "cop_lunch_break";
    public const string Jackpot = "snowcap_jackpot";
    public const string Checkpoint = "stop_and_frisk_corner";
    public const string GullHeist = "seagull_heist";
  }

  /// <summary>String ids the rules push beyond each event's start/end/bark keys (strings/en.json).</summary>
  public static class StreetEventText
  {
    public const string LunchSpotted = "event.lunch.spotted";
    public const string LunchCoffee = "event.lunch.coffee";
    public const string JackpotTip = "event.jackpot.tip";
    public const string JackpotGrab = "event.jackpot.grab";
    public const string CheckpointNod = "event.frisk.nod";
    public const string GullRecovered = "note.gull.recovered";
    public const string GullLost = "note.gull.lost";
  }

  /// <summary>A sale made while Cop on Lunch Break is live.</summary>
  public struct LunchSaleResult
  {
    /// <summary>Price multiplier for this sale (1 when out of range).</summary>
    public double PriceMul;
    /// <summary>Stars to raise to (0 = he didn't look up).</summary>
    public int Stars;
  }

  /// <summary>Walking through the Stop-and-Frisk Corner checkpoint.</summary>
  public struct CheckpointResult
  {
    /// <summary>Start a stop-and-search right away (carrying product).</summary>
    public bool Search;
    /// <summary>Seconds to take off the player's Known timer (walked through clean).</summary>
    public double KnownFadeSec;
  }

  public static class StreetEventRules
  {
    static StreetEventDef LiveDef(EventDirector d, EventsState s, string id) =>
      d != null && s != null && s.LiveId == id ? d.Catalog.Find(id) : null;

    // ---- Dex Hot Tip ------------------------------------------------------------------------------

    /// <summary>Price multiplier for a sale at <paramref name="placeId"/> (1 unless the tip is live there).</summary>
    public static double HotTipPriceMul(EventDirector d, EventsState s, string placeId)
    {
      StreetEventDef e = LiveDef(d, s, StreetEventIds.HotTip);
      return e != null && placeId != null && placeId == s.LivePlace ? e.PriceMul : 1.0;
    }

    /// <summary>Extra buyers the Runtime spawns at the tip's place when it fires.</summary>
    public static int HotTipBuyers(EventDirector d, EventsState s) => LiveDef(d, s, StreetEventIds.HotTip)?.Buyers ?? 0;

    // ---- Cop on Lunch Break -----------------------------------------------------------------------

    /// <summary>
    /// A sale <paramref name="distToCopM"/> metres from the lunching cop. In range it pays more, and he
    /// may look up (one draw on the events stream per in-range sale), which ends his lunch.
    /// </summary>
    public static LunchSaleResult LunchSale(EventDirector d, EventsState s, double distToCopM, double playSec, Pcg32 rng, EventQueue events)
    {
      var r = new LunchSaleResult { PriceMul = 1.0 };
      StreetEventDef e = LiveDef(d, s, StreetEventIds.LunchBreak);
      if (e == null || distToCopM < 0 || distToCopM > e.SaleWithinM) return r;
      r.PriceMul = e.PriceMul;
      if (rng != null && rng.Chance(e.LookUpChancePerSale))
      {
        r.Stars = e.LookUpStars;
        d.End(s, EventEnd.Resolved, playSec, events, StreetEventText.LunchSpotted);
      }
      return r;
    }

    /// <summary>The coffee offer (once per lunch). False when not live or already bought.</summary>
    public static bool CanBuyCoffee(EventDirector d, EventsState s, out long cost, out bool fromDirty)
    {
      StreetEventDef e = LiveDef(d, s, StreetEventIds.LunchBreak);
      cost = e?.CoffeeCost ?? 0;
      fromDirty = e == null || e.CoffeeWallet != "clean";
      return e != null && !s.LiveChoiceUsed && cost > 0;
    }

    /// <summary>Call after the Runtime has taken the coffee money. Returns seconds to take off Known.</summary>
    public static double CoffeeBought(EventDirector d, EventsState s, EventQueue events, int player = 0)
    {
      StreetEventDef e = LiveDef(d, s, StreetEventIds.LunchBreak);
      if (e == null || s.LiveChoiceUsed) return 0;
      s.LiveChoiceUsed = true;
      events?.Push(SimEvent.Note(player, StreetEventText.LunchCoffee));
      return e.CoffeeKnownFadeSec;
    }

    // ---- Snowcap Jackpot --------------------------------------------------------------------------

    /// <summary>
    /// The player leaves the cans to the kids (true: a kid tips a cop position, returned true so the
    /// Runtime can mark the nearest cop) or grabs them (props only, no items in M1). Ends the event.
    /// </summary>
    public static bool JackpotChoice(EventDirector d, EventsState s, bool grab, double playSec, EventQueue events)
    {
      StreetEventDef e = LiveDef(d, s, StreetEventIds.Jackpot);
      if (e == null) return false;
      bool tip = !grab && e.LeaveTipsCopPosition;
      d.End(s, EventEnd.Resolved, playSec, events, grab ? StreetEventText.JackpotGrab : tip ? StreetEventText.JackpotTip : null);
      return tip;
    }

    // ---- Stop-and-Frisk Corner (checkpoint) -------------------------------------------------------

    /// <summary>The player walks through the checkpoint block.</summary>
    public static CheckpointResult CheckpointPass(EventDirector d, EventsState s, bool carrying, EventQueue events, int player = 0)
    {
      var r = new CheckpointResult();
      StreetEventDef e = LiveDef(d, s, StreetEventIds.Checkpoint);
      if (e == null) return r;
      if (carrying) { r.Search = e.CarryingSearchGuaranteed; return r; }
      if (!s.LiveChoiceUsed && e.CleanKnownFadeSec > 0)
      {
        s.LiveChoiceUsed = true;
        r.KnownFadeSec = e.CleanKnownFadeSec;
        events?.Push(SimEvent.Note(player, StreetEventText.CheckpointNod));
      }
      return r;
    }

    // ---- Seagull Heist ----------------------------------------------------------------------------

    /// <summary>Packs the gull takes from the player's hand when the event fires (Runtime removes them).</summary>
    public static int GullPacksTaken(EventDirector d, EventsState s) => LiveDef(d, s, StreetEventIds.GullHeist)?.PacksTaken ?? 0;

    /// <summary>The player reached the gull in time: the packs come back. Ends the event.</summary>
    public static int GullRecovered(EventDirector d, EventsState s, double playSec, EventQueue events)
    {
      StreetEventDef e = LiveDef(d, s, StreetEventIds.GullHeist);
      if (e == null) return 0;
      d.End(s, EventEnd.Resolved, playSec, events, StreetEventText.GullRecovered);
      return e.PacksTaken;
    }
  }
}
