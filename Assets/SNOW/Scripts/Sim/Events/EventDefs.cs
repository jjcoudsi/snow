// Snow.Sim events (M1-22): street event director tuning and event definitions, read from events.json
// (GAME_PLAN 11.1). Plain data; missing keys keep the defaults below.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Events
{
  /// <summary>Event tone tags (live-ops-designer wave 1). An event can carry several.</summary>
  [Flags]
  public enum EventCategory { None = 0, Funny = 1, Tense = 2, Opportunity = 4, Cover = 8 }

  /// <summary>Director pacing numbers (events.json "director"). All times are real play seconds.</summary>
  public sealed class DirectorTuning
  {
    /// <summary>Quiet this long and the director starts rolling.</summary>
    public double RollAfterQuietSec = 75;
    public double RollEverySec = 5;
    public float RollChance = 0.15f;
    /// <summary>Quiet this long and the best eligible event is forced.</summary>
    public double ForceAfterQuietSec = 120;
    /// <summary>No director events this long after a chase ends.</summary>
    public double PostChaseSilentSec = 30;
    /// <summary>Then only light (funny/opportunity) events for this long.</summary>
    public double PostChaseLightOnlySec = 30;
    public EventCategory LightCategories = EventCategory.Funny | EventCategory.Opportunity;
    public int MaxLive = 1;
    /// <summary>The same event never fires twice within this.</summary>
    public double NoRepeatSec = 480;
    /// <summary>No tense event before this much play time (new save).</summary>
    public double NoTenseBeforeSec = 300;
    /// <summary>No director event at all before this (the opening).</summary>
    public double NoEventsBeforeSec = 60;
    /// <summary>When forcing finds nothing, retry with only per-event cooldowns (ignores NoRepeatSec).</summary>
    public bool ForceRelaxesNoRepeat;
    /// <summary>Highest event milestone that can fire.</summary>
    public int Milestone = 1;
  }

  /// <summary>One street event (events.json "events"[i]). Needs are AND-ed; 0 / -1 means "no need".</summary>
  public sealed class StreetEventDef
  {
    public string Id;
    public string NameKey;
    public int Milestone = 1;
    public bool Enabled = true;
    public EventCategory Categories;
    public double CooldownSec = 300;
    /// <summary>Roll weight; the forced pick takes the highest.</summary>
    public double Weight = 1;
    /// <summary>How long the event stays live before it ends on its own.</summary>
    public double DurationSec = 60;

    // needs
    /// <summary>-1 = any star level.</summary>
    public int NeedMaxStars = -1;
    public double NeedNoEventForSec;
    /// <summary>"food" = a patrol cop must be near a food spot (StreetContext.PatrolNearFood).</summary>
    public string NeedPatrolNear;
    public double NeedNearMachineM;
    public double NeedNearBeachM;
    public bool NeedHoldingPack;
    public int NeedMinDay;
    public int NeedFreeCops;

    // text ids (strings/en.json)
    public string TitleKey;
    /// <summary>Note (or Dex text, when StartFrom is set) when the event fires.</summary>
    public string StartKey;
    /// <summary>Phone sender id for StartKey; null = HUD note.</summary>
    public string StartFrom;
    public string EndKey;
    /// <summary>Variants; one is picked for the half-way bark.</summary>
    public string[] BarkKeys = Array.Empty<string>();
    /// <summary>Place string ids the event can happen at (one is picked when it fires).</summary>
    public string[] Places = Array.Empty<string>();

    // effects (read by StreetEventRules; the Runtime does the world side)
    public int Buyers;
    public double PriceMul = 1;
    public double SaleWithinM;
    public float LookUpChancePerSale;
    public int LookUpStars;
    public long CoffeeCost;
    public double CoffeeKnownFadeSec;
    public string CoffeeWallet = "dirty";
    public bool LeaveTipsCopPosition;
    public int PropCansDropped;
    public bool GrantsItems;
    public int Cops;
    public bool CarryingSearchGuaranteed;
    public double CleanKnownFadeSec;
    public int PacksTaken;
    public float CopHatChance;

    public bool Has(EventCategory c) => (Categories & c) != 0;
  }

  /// <summary>The director tuning plus every event, in file order (file order breaks ties).</summary>
  public sealed class EventCatalog
  {
    public readonly DirectorTuning Director = new DirectorTuning();
    public readonly List<StreetEventDef> Events = new List<StreetEventDef>();
    public readonly List<string> Errors = new List<string>();

    public StreetEventDef Find(string id)
    {
      if (id == null) return null;
      for (int i = 0; i < Events.Count; i++) if (Events[i].Id == id) return Events[i];
      return null;
    }

    public int IndexOf(string id)
    {
      if (id == null) return -1;
      for (int i = 0; i < Events.Count; i++) if (Events[i].Id == id) return i;
      return -1;
    }

    /// <summary>From the loaded defs (events.json); defaults only when the file is missing.</summary>
    public static EventCatalog FromDefs(GameDefs defs) =>
      defs != null && defs.Data.HasFile("events") ? FromJson(defs.Data.Root("events")) : new EventCatalog();

    /// <summary>Parses an events.json root. Never throws; problems go to <see cref="Errors"/>.</summary>
    public static EventCatalog FromJson(JsonNode root)
    {
      var c = new EventCatalog();
      if (root == null || !root.IsObject) { c.Errors.Add("events: not an object"); return c; }

      JsonNode d = root["director"];
      DirectorTuning t = c.Director;
      t.RollAfterQuietSec = d["rollAfterQuietSec"].AsDouble(t.RollAfterQuietSec);
      t.RollEverySec = Math.Max(0.05, d["rollEverySec"].AsDouble(t.RollEverySec));
      t.RollChance = d["rollChance"].AsFloat(t.RollChance);
      t.ForceAfterQuietSec = d["forceAfterQuietSec"].AsDouble(t.ForceAfterQuietSec);
      t.PostChaseSilentSec = d["postChaseSilentSec"].AsDouble(t.PostChaseSilentSec);
      t.PostChaseLightOnlySec = d["postChaseLightOnlySec"].AsDouble(t.PostChaseLightOnlySec);
      if (d["lightCategories"].IsArray) t.LightCategories = ParseCategories(d["lightCategories"], c.Errors, "director");
      t.MaxLive = d["maxLive"].AsInt(t.MaxLive);
      t.NoRepeatSec = d["noRepeatSec"].AsDouble(t.NoRepeatSec);
      t.NoTenseBeforeSec = d["noTenseBeforeSec"].AsDouble(t.NoTenseBeforeSec);
      t.NoEventsBeforeSec = d["noEventsBeforeSec"].AsDouble(t.NoEventsBeforeSec);
      t.ForceRelaxesNoRepeat = d["forceRelaxesNoRepeat"].AsBool(t.ForceRelaxesNoRepeat);
      t.Milestone = d["milestone"].AsInt(t.Milestone);
      if (t.RollAfterQuietSec > t.ForceAfterQuietSec) c.Errors.Add("events.director: rollAfterQuietSec > forceAfterQuietSec");

      JsonNode list = root["events"];
      for (int i = 0; i < list.Count; i++)
      {
        JsonNode n = list[i];
        string id = n["id"].AsString();
        if (string.IsNullOrEmpty(id)) { c.Errors.Add("events[" + i + "]: id missing"); continue; }
        if (c.Find(id) != null) { c.Errors.Add("events: duplicate id " + id); continue; }
        var e = new StreetEventDef { Id = id };
        e.NameKey = n["nameKey"].AsString();
        e.Milestone = n["milestone"].AsInt(e.Milestone);
        e.Enabled = n["enabled"].AsBool(e.Enabled);
        e.Categories = ParseCategories(n["categories"], c.Errors, id);
        e.CooldownSec = n["cooldownSec"].AsDouble(e.CooldownSec);
        e.Weight = n["weight"].AsDouble(e.Weight);
        e.DurationSec = n["durationSec"].AsDouble(e.DurationSec);

        JsonNode needs = n["needs"];
        e.NeedMaxStars = needs["maxStars"].AsInt(e.NeedMaxStars);
        e.NeedNoEventForSec = needs["noEventForSec"].AsDouble(e.NeedNoEventForSec);
        e.NeedPatrolNear = needs["patrolNear"].AsString(e.NeedPatrolNear);
        e.NeedNearMachineM = needs["nearMachineM"].AsDouble(e.NeedNearMachineM);
        e.NeedNearBeachM = needs["nearBeachM"].AsDouble(e.NeedNearBeachM);
        e.NeedHoldingPack = needs["holdingPack"].AsBool(e.NeedHoldingPack);
        e.NeedMinDay = needs["minDay"].AsInt(e.NeedMinDay);
        e.NeedFreeCops = needs["freeCops"].AsInt(e.NeedFreeCops);

        JsonNode text = n["text"];
        e.TitleKey = text["title"].AsString();
        e.StartKey = text["start"].AsString();
        e.StartFrom = text["startFrom"].AsString();
        e.EndKey = text["end"].AsString();
        e.BarkKeys = Strings(text["barks"]);
        e.Places = Strings(n["places"]);

        e.Buyers = n["buyers"].AsInt(e.Buyers);
        e.PriceMul = n["priceMul"].AsDouble(e.PriceMul);
        e.SaleWithinM = n["saleWithinM"].AsDouble(e.SaleWithinM);
        e.LookUpChancePerSale = n["lookUpChancePerSale"].AsFloat(e.LookUpChancePerSale);
        e.LookUpStars = n["lookUpStars"].AsInt(e.LookUpStars);
        e.CoffeeCost = n["coffeeCost"].AsLong(e.CoffeeCost);
        e.CoffeeKnownFadeSec = n["coffeeKnownFadeSec"].AsDouble(e.CoffeeKnownFadeSec);
        e.CoffeeWallet = n["coffeeWallet"].AsString(e.CoffeeWallet);
        e.LeaveTipsCopPosition = n["leaveTipsCopPosition"].AsBool(e.LeaveTipsCopPosition);
        e.PropCansDropped = n["propCansDropped"].AsInt(e.PropCansDropped);
        e.GrantsItems = n["grantsItems"].AsBool(e.GrantsItems);
        e.Cops = n["cops"].AsInt(e.Cops);
        e.CarryingSearchGuaranteed = n["carryingSearchGuaranteed"].AsBool(e.CarryingSearchGuaranteed);
        e.CleanKnownFadeSec = n["cleanKnownFadeSec"].AsDouble(e.CleanKnownFadeSec);
        e.PacksTaken = n["packsTaken"].AsInt(e.PacksTaken);
        e.CopHatChance = n["copHatChance"].AsFloat(e.CopHatChance);

        if (e.Enabled && e.DurationSec <= 0) c.Errors.Add("events." + id + ": durationSec must be > 0");
        if (e.Enabled && e.Weight <= 0) c.Errors.Add("events." + id + ": weight must be > 0");
        c.Events.Add(e);
      }
      return c;
    }

    static string[] Strings(JsonNode n)
    {
      if (!n.IsArray || n.Count == 0) return Array.Empty<string>();
      var l = new List<string>(n.Count);
      for (int i = 0; i < n.Count; i++) if (n[i].TryGetString(out string s) && !string.IsNullOrEmpty(s)) l.Add(s);
      return l.ToArray();
    }

    static EventCategory ParseCategories(JsonNode n, List<string> errors, string owner)
    {
      EventCategory c = EventCategory.None;
      for (int i = 0; i < n.Count; i++)
      {
        switch (n[i].AsString())
        {
          case "funny": c |= EventCategory.Funny; break;
          case "tense": c |= EventCategory.Tense; break;
          case "opportunity": c |= EventCategory.Opportunity; break;
          case "cover": c |= EventCategory.Cover; break;
          default: errors.Add("events." + owner + ": unknown category " + n[i].AsString()); break;
        }
      }
      return c;
    }
  }
}
