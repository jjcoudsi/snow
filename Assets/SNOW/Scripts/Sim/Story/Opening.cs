// Snow.Sim story (M1-04): the opening and beats 0-17 of GAME_PLAN 4.3. Beats fire from the clock (Tick) and
// from hooks the other modules / the Runtime call when something happens (talk to Dex, a sale, a cop's eye,
// stars, payback, a bag bought, the pistol). Fired beats are world flags (StoryBeats), so they save.
// All text is string ids: phone texts go through the Inbox, HUD hints and notes are Note events
// (From = "hint" for hints). Ambient story texts are spaced at least tuning.story.minSecBetweenStoryTexts
// (120 real s) apart through a saved queue; direct reactions to the player (talks, barks, first sale, first
// star) are not delayed. Autosave triggers (beats 3, 12, 16, 17) raise AutosaveDue for the Runtime.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Story
{
  /// <summary>A short talk (≤ 5 lines, at most 2 replies; GAME_PLAN 4). Lines are string ids.</summary>
  public sealed class Conversation
  {
    public string Id;
    public string Speaker;
    public string[] Lines;
    /// <summary>Reply choices (null = no choice) and the line each one gets back.</summary>
    public string ChoiceA, ChoiceB, ReplyA, ReplyB;

    public bool HasChoice => ChoiceA != null;

    public static readonly Conversation Intro = new Conversation
    {
      Id = "dex.intro", Speaker = "dex",
      Lines = new[] { "dex.intro.01", "dex.intro.02", "dex.intro.03", "dex.intro.04", "dex.intro.05" },
      ChoiceA = "dex.intro.choice.a", ChoiceB = "dex.intro.choice.b", ReplyA = "dex.intro.06a", ReplyB = "dex.intro.06b",
    };

    public static readonly Conversation Payback = new Conversation
    {
      Id = "dex.payback", Speaker = "dex",
      Lines = new[] { "dex.payback.01", "dex.payback.02", "dex.payback.03", "dex.payback.04" },
    };

    public static readonly Conversation Gate = new Conversation
    {
      Id = "dex.gate", Speaker = "dex",
      Lines = new[] { "dex.gate.01", "dex.gate.02", "dex.gate.03" },
      ChoiceA = "dex.gate.choice.a", ChoiceB = "dex.gate.choice.b", ReplyA = "dex.gate.04a", ReplyB = "dex.gate.04b",
    };
  }

  /// <summary>One placeholder value for a talk line (review F5): Loc arg name and the number (money in dollars).</summary>
  public readonly struct TalkArg
  {
    public readonly string Line, Name;
    public readonly long Value;
    public TalkArg(string line, string name, long value) { Line = line; Name = name; Value = value; }
  }

  /// <summary>Opening timings (real seconds since New Game unless noted).</summary>
  public sealed class OpeningRules
  {
    /// <summary>Beat 1: Vince ×2, Dex ×2, Tess ×1 at these times, then the compass hint.</summary>
    public double[] OpeningTextSec = { 1, 3, 5, 7, 9 };
    public double CompassHintSec = 10;
    /// <summary>Beat 4: Sandals Steve walks up this long after the front.</summary>
    public double SteveDelaySec = 5;
    /// <summary>Beat 6: Tess's tip no earlier than this.</summary>
    public double TessTipSec = 240;
    /// <summary>Minimum real seconds between ambient story texts (tuning.story).</summary>
    public double StoryTextGapSec = 120;
    /// <summary>Game seconds per real second (86,400 / daySec; 96 at 900 s days).</summary>
    public double GameSecPerRealSec = 96;
    /// <summary>Beat 9 fires once the clock reads this (20:00) or later, before SleepTo.</summary>
    public int SleepHintMinute = 20 * 60, SleepTo = 4 * 60;
    public long UncleRayDebt = 8000;
    public long PikeFee = 150;
    public string FrontProduct = "street_cut";

    public static OpeningRules FromDefs(GameDefs defs)
    {
      var r = new OpeningRules();
      if (defs == null) return r;
      Tuning t = defs.Data;
      r.StoryTextGapSec = t.Double("tuning.story.minSecBetweenStoryTexts", r.StoryTextGapSec);
      r.UncleRayDebt = t.Long("tuning.story.uncleRayDebt", r.UncleRayDebt);
      if (defs.Clock.DaySec > 0) r.GameSecPerRealSec = GameClock.SecondsPerDay / defs.Clock.DaySec;
      if (defs.Rest.SleepFrom > 0) r.SleepHintMinute = defs.Rest.SleepFrom;
      if (defs.Rest.SleepTo > 0) r.SleepTo = defs.Rest.SleepTo;
      if (defs.Police.PikeBribeCost > 0) r.PikeFee = defs.Police.PikeBribeCost;
      return r;
    }
  }

  /// <summary>A text waiting for the story-text gap.</summary>
  [Serializable]
  public struct PendingText
  {
    public string From, TextId, ArgName;
    public long ArgNum;
    /// <summary>Real play seconds before which it must not go out.</summary>
    public double NotBeforeSec;
  }

  /// <summary>Saved opening state. GameState needs one field (owned by GameState's owner):
  /// <c>public Snow.Sim.Story.OpeningState Opening = new Snow.Sim.Story.OpeningState();</c></summary>
  [Serializable]
  public sealed class OpeningState
  {
    public bool Started;
    /// <summary>Game seconds at New Game (play time = (now − StartSec) / GameSecPerRealSec).</summary>
    public long StartSec;
    /// <summary>Beat-1 texts sent so far (0..5) and the compass hint.</summary>
    public int OpeningTextsSent;
    public bool CompassHintSent;
    public int IntroChoice;
    public long FrontAtSec;
    public int Approaches;
    public bool LostStarsSent, StarsUp;
    public int GateChoice;
    /// <summary>Dex's payback talk (beat 12) has been handed to the player (saved, so a load before the talk
    /// still offers it; wiring review L1).</summary>
    public bool PaybackTalkShown;
    /// <summary>Real play seconds of the last ambient story text (−1e9 = none).</summary>
    public double LastStoryTextSec = -1e9;
    public List<PendingText> Pending = new List<PendingText>();
  }

  /// <summary>Opening director. Holds no game state of its own except the transient AutosaveDue.</summary>
  public sealed class Opening
  {
    public const string FromHint = "hint";
    public const string CueSpawnSteve = "spawn.steve";

    public readonly OpeningState State;
    public readonly OpeningRules Rules;
    readonly WorldState _world;
    readonly Inbox _inbox;
    readonly int _player;

    /// <summary>Transient: an autosave trigger fired (beats 3, 12, 16, 17). The Runtime saves when calm and clears it.</summary>
    public bool AutosaveDue;

    public Opening(OpeningState state, OpeningRules rules, WorldState world, Inbox inbox, int player = 0)
    {
      State = state ?? throw new ArgumentNullException(nameof(state));
      Rules = rules ?? throw new ArgumentNullException(nameof(rules));
      _world = world ?? throw new ArgumentNullException(nameof(world));
      _inbox = inbox ?? throw new ArgumentNullException(nameof(inbox));
      _player = player;
    }

    public bool Fired(Beat b) => StoryBeats.HasFired(_world, b);

    public double PlaySec(GameClock clock) =>
      clock == null || !State.Started ? 0 : Math.Max(0, (clock.TotalSeconds - State.StartSec) / Rules.GameSecPerRealSec);

    bool Fire(Beat b, EventQueue events) => StoryBeats.Fire(_world, b, events, _player);

    void Hint(string id, EventQueue events) => events?.Push(new SimEvent(SimEventKind.Note, _player, FromHint, id));
    void Note(string id, EventQueue events, int value = 0, string from = null) =>
      events?.Push(new SimEvent(SimEventKind.Note, _player, from, id, value: value));
    InboxMessage Text(string from, string id, GameClock clock, EventQueue events) => _inbox.Send(from, id, clock, events);

    void Queue(string from, string id, double notBefore, string argName = null, long argNum = 0) =>
      State.Pending.Add(new PendingText { From = from, TextId = id, NotBeforeSec = notBefore, ArgName = argName, ArgNum = argNum });

    // ---- clock ------------------------------------------------------------------------------------

    /// <summary>Beat 0: New Game, in control in Room 7. Call once at the start of a run.</summary>
    public void Start(GameClock clock, EventQueue events)
    {
      if (State.Started || clock == null) return;
      State.Started = true;
      State.StartSec = clock.TotalSeconds;
      Fire(Beat.Wake, events);
    }

    /// <summary>Timed beats: opening texts (1), Steve (4), the hustle tip (6), the sleep hint (9), Vince's
    /// cameo (14), and one queued ambient text when the gap allows.</summary>
    public void Tick(GameClock clock, EventQueue events)
    {
      if (!State.Started || clock == null) return;
      double t = PlaySec(clock);

      // Beat 1: opening texts on their schedule (exempt from the gap: it is the opening).
      while (State.OpeningTextsSent < Rules.OpeningTextSec.Length && t >= Rules.OpeningTextSec[State.OpeningTextsSent])
      {
        int i = State.OpeningTextsSent++;
        if (i == 0) Fire(Beat.OpeningTexts, events);
        switch (i)
        {
          case 0: Text("vince", "vince.open.01", clock, events).With("amount", Rules.UncleRayDebt); break;
          case 1: Text("vince", "vince.open.02", clock, events); break;
          case 2: Text("dex", "dex.open.01", clock, events); break;
          case 3: Text("dex", "dex.open.02", clock, events); break;
          default: Text("tess", "tess.open.01", clock, events); break;
        }
        State.LastStoryTextSec = t;
      }
      if (!State.CompassHintSent && State.OpeningTextsSent >= Rules.OpeningTextSec.Length && t >= Rules.CompassHintSec)
      {
        State.CompassHintSent = true;
        Hint("hint.open.compass", events);
      }

      // Beat 4: Sandals Steve after the front. If a street buyer already made the first sale, beat 4 is marked
      // silently (review F2: no Steve walking up to a dead offer panel).
      if (Fired(Beat.DexFront) && !Fired(Beat.FirstBuyer) && Fired(Beat.FirstSale)) Fire(Beat.FirstBuyer, events);
      if (Fired(Beat.DexFront) && !Fired(Beat.FirstBuyer) && clock.TotalSeconds - State.FrontAtSec >= Rules.SteveDelaySec * Rules.GameSecPerRealSec)
      {
        Fire(Beat.FirstBuyer, events);
        events?.Push(new SimEvent(SimEventKind.Note, _player, "steve", "steve.approach.01", CueSpawnSteve));
        Hint("hint.firstSale", events);
      }

      // Beat 6: street hustle (second approach, or Tess's tip time).
      if (Fired(Beat.FirstSale) && !Fired(Beat.StreetHustle) && t >= Rules.TessTipSec)
      {
        Fire(Beat.StreetHustle, events);
        Queue("tess", "tess.tip.01", t);
      }

      // Beat 9: 20:00, bed = save.
      int m = clock.MinuteOfDay;
      if (Fired(Beat.DexFront) && !Fired(Beat.SleepHint) && (m >= Rules.SleepHintMinute || m < Rules.SleepTo))
      {
        Fire(Beat.SleepHint, events);
        Text("dex", "dex.sleep.01", clock, events);
        events?.Push(new SimEvent(SimEventKind.Note, _player, FromHint, "hint.sleep", value: Rules.SleepHintMinute, count: Rules.SleepTo));
      }

      // Beat 14: Vince's diner cameo (world; the Runtime places him on BeatFired 14).
      if (Fired(Beat.SecondProduct) && !Fired(Beat.VinceCameo)) Fire(Beat.VinceCameo, events);

      FlushOne(clock, t, events);
    }

    /// <summary>Sends the oldest due ambient text if the story-text gap has passed.</summary>
    void FlushOne(GameClock clock, double t, EventQueue events)
    {
      if (State.Pending.Count == 0 || t - State.LastStoryTextSec < Rules.StoryTextGapSec) return;
      for (int i = 0; i < State.Pending.Count; i++)
      {
        PendingText p = State.Pending[i];
        if (t < p.NotBeforeSec) continue;
        State.Pending.RemoveAt(i);
        InboxMessage msg = Text(p.From, p.TextId, clock, events);
        if (p.ArgName != null) msg.With(p.ArgName, p.ArgNum);
        State.LastStoryTextSec = t;
        return;
      }
    }

    // ---- beats 2-3: Dex in the motel lot ----------------------------------------------------------

    /// <summary>Beat 2: the player talks to Dex (after the opening texts). Returns the intro conversation until
    /// the front is given (again after walking off or loading), or null when it is not time.</summary>
    public Conversation TalkToDex(EventQueue events)
    {
      if (!Fired(Beat.OpeningTexts) || Fired(Beat.DexFront)) return null;
      // Review F1: no camera lock, so a talk walked away from (or saved mid-talk) is offered again until the
      // front is given. Beat 2 fires only the first time.
      if (!Fired(Beat.MeetDex)) Fire(Beat.MeetDex, events);
      return Conversation.Intro;
    }

    /// <summary>Beat 3: the intro talk ended with reply 1 or 2. Dex fronts the bag (4 packs, mix 3, owe $150);
    /// the job becomes "sell, pay Dex". Autosave.</summary>
    public DexResult FinishIntro(int choice, Dex dex, Inventory bag, GameClock clock, EventQueue events)
    {
      if (!Fired(Beat.MeetDex) || Fired(Beat.DexFront)) return DexResult.NotYet;
      if (dex == null || bag == null || clock == null) return DexResult.InvalidAmount;
      DexResult r = dex.GiveFront(bag, clock, events);
      if (r != DexResult.Ok) return r;
      State.IntroChoice = choice == 2 ? 2 : 1;
      State.FrontAtSec = clock.TotalSeconds;
      Fire(Beat.DexFront, events);
      AutosaveDue = true;
      return DexResult.Ok;
    }

    // ---- beats 4-8: the street ----------------------------------------------------------------------

    /// <summary>
    /// Beat 4's offer-only panel: Steve takes the cheapest product pack at its full street price (current
    /// zone saturation, Deal 1.0), guaranteed. Returns the price (0 = nothing to sell / not his time).
    /// </summary>
    public long SellToSteve(Inventory bag, Wallet wallet, EconomyRules econ, Saturation saturation, string zoneId,
      GameClock clock, EventQueue events)
    {
      if (!Fired(Beat.FirstBuyer) || Fired(Beat.FirstSale) || bag == null || wallet == null || econ == null || clock == null) return 0;
      var taken = new List<PackItem>(1);
      if (bag.TakeUpTo(p => p.IsProduct, 1, taken) != 1) return 0;
      PackItem pack = taken[0];
      long now = clock.TotalSeconds;
      int sat = saturation != null ? saturation.Ppm(zoneId, pack.ProductId, now) : EconomyRules.FullPpm;
      long price = Prices.PackPrice(econ, pack.ProductId, pack.Mix, sat);
      if (price > 0 && wallet.Earn(price) != MoneyResult.Ok) { bag.TryAdd(pack); return 0; }
      saturation?.RecordSale(zoneId, pack.ProductId, now);
      events?.Push(new SimEvent(SimEventKind.Note, _player, "steve", "steve.accept.01", value: (int)Math.Min(int.MaxValue, price)));
      State.Approaches++; // Steve is approach 1; the next walk-up (a haggler) is beat 6
      OnSale(clock, events);
      return price;
    }

    /// <summary>Any finished street sale. Beat 5 on the first: Dex's bark.</summary>
    public void OnSale(GameClock clock, EventQueue events)
    {
      if (!Fired(Beat.DexFront) || Fired(Beat.FirstSale)) return;
      Fire(Beat.FirstSale, events);
      Text("dex", "dex.firstSale.01", clock, events);
      Queue("dex", "dex.tut.approach", PlaySec(clock));
    }

    /// <summary>A pedestrian walked up to deal. The 2nd approach (a forced haggler) starts beat 6.</summary>
    public void OnApproach(GameClock clock, EventQueue events)
    {
      State.Approaches++;
      if (State.Approaches >= 2 && Fired(Beat.FirstSale) && !Fired(Beat.StreetHustle))
      {
        Fire(Beat.StreetHustle, events);
        Text("dex", "dex.tut.haggle", clock, events);
        Queue("tess", "tess.tip.01", Rules.TessTipSec);
      }
    }

    /// <summary>Beat 7: a cop's eye started filling for the first time (police glue calls it).</summary>
    public void OnCopNoticed(bool productInHand, GameClock clock, EventQueue events)
    {
      if (!Fired(Beat.FirstSale) || Fired(Beat.PatrolCrosses)) return;
      Fire(Beat.PatrolCrosses, events);
      Hint(productInHand ? "hint.productInHand" : "hint.copEye", events);
      Text("dex", "dex.firstCop", clock, events);
    }

    /// <summary>Beat 8: the first robber or caller from the normal rolls.</summary>
    public void OnRiskyBuyer(bool robber, EventQueue events)
    {
      if (!Fired(Beat.FirstSale) || Fired(Beat.FirstRisk)) return;
      Fire(Beat.FirstRisk, events);
      Hint(robber ? "hint.robber" : "hint.caller", events);
    }

    // ---- beats 10-11 --------------------------------------------------------------------------------

    /// <summary>Beat 10: a regular converted from a street sale (Regulars.OnStreetSale returned an id).</summary>
    public void OnRegularUnlocked(string regularId, GameClock clock, EventQueue events)
    {
      if (regularId == null || Fired(Beat.FirstRegular)) return;
      Fire(Beat.FirstRegular, events);
      string prefix = RegularDef.PrefixOf(regularId);
      Text(regularId, prefix + ".convert.01", clock, events);
      Text(regularId, prefix + ".convert.02", clock, events);
      events?.Push(new SimEvent(SimEventKind.Note, _player, regularId, "note.regular.new"));
      Hint("hint.orders", events);
    }

    /// <summary>Stars changed. Beat 11 on the first star (Dex: run); when they fall back to 0 the first time,
    /// Dex's "lay low", then Pike's and Tess's Known texts (spaced).</summary>
    public void OnStars(int stars, GameClock clock, EventQueue events)
    {
      if (stars > 0)
      {
        State.StarsUp = true;
        if (!Fired(Beat.FirstChase))
        {
          Fire(Beat.FirstChase, events);
          Text("dex", "dex.firstStar", clock, events);
          Hint("hint.hide", events);
        }
        return;
      }
      if (!State.StarsUp || State.LostStarsSent || !Fired(Beat.FirstChase)) return;
      State.LostStarsSent = true;
      State.StarsUp = false;
      Text("dex", "dex.lostStars", clock, events);
      Hint("hint.known", events);
      double t = PlaySec(clock);
      Queue("pike", "pike.known.01", t, "amount", Rules.PikeFee);
      Queue("tess", "tess.known.01", t);
    }

    // ---- beats 12-16 ----------------------------------------------------------------------------------

    /// <summary>
    /// After a payment to Dex. On the first square (beat 12): the payback talk, Brenda and Walt unlock and
    /// text, Lefty is mentioned, Tess follows up later. Autosave. Returns the talk, or null.
    /// </summary>
    public Conversation OnDexPaid(in DexPayResult paid, Regulars regulars, GameClock clock, EventQueue events) =>
      paid.FirstRepaid ? OnTabSquared(regulars, clock, events) : null;

    /// <summary>Beat 12 by any route that squared the first front: a payment, or Dex's take cut on a street sale
    /// (review F3). Call when DexState.FirstFrontRepaid holds; fires once. Returns the payback talk, or null.</summary>
    public Conversation OnTabSquared(Regulars regulars, GameClock clock, EventQueue events)
    {
      if (Fired(Beat.PayDex) || clock == null) return null;
      Fire(Beat.PayDex, events);
      if (regulars != null)
      {
        List<string> ids = regulars.UnlockByRule("dex_repaid", clock.TotalSeconds);
        foreach (string id in ids) Text(id, RegularDef.PrefixOf(id) + ".meet.01", clock, events);
        if (ids.Count > 0) events?.Push(new SimEvent(SimEventKind.Note, _player, ids[0], "note.contacts.added",
          cue: ids.Count > 1 ? ids[1] : null));
      }
      Queue("tess", "tess.payback.01", PlaySec(clock));
      AutosaveDue = true;
      return Conversation.Payback;
    }

    /// <summary>Beat 13: the first bag of a second product bought (or packed) after payback.</summary>
    public void OnBagBought(string productId, EventQueue events)
    {
      if (productId == null || productId == Rules.FrontProduct || !Fired(Beat.PayDex) || Fired(Beat.SecondProduct)) return;
      Fire(Beat.SecondProduct, events);
      Hint("hint.pack", events);
    }

    /// <summary>Beat 15: two or more regular orders open at once (after the cameo).</summary>
    public void OnOrdersOpen(int openOrders, EventQueue events)
    {
      if (openOrders < 2 || !Fired(Beat.VinceCameo) || Fired(Beat.SchedulingSqueeze)) return;
      Fire(Beat.SchedulingSqueeze, events);
      events?.Push(new SimEvent(SimEventKind.Note, _player, FromHint, "hint.orderWindow", value: 9 * 60));
    }

    /// <summary>Beat 16: the pistol bought from Lefty. Dex reacts; autosave.</summary>
    public void OnPistolBought(GameClock clock, EventQueue events)
    {
      if (Fired(Beat.Pistol)) return;
      Fire(Beat.Pistol, events);
      Note("note.pistol.bought", events);
      Text("dex", "dex.pistol", clock, events);
      Hint("hint.pistol", events);
      AutosaveDue = true;
    }

    /// <summary>Beat 17 (called by StageGate when the gate opens): the sunset talk; autosave.</summary>
    internal Conversation FireGate(EventQueue events)
    {
      if (Fired(Beat.StageGate)) return null;
      Fire(Beat.StageGate, events);
      AutosaveDue = true;
      return Conversation.Gate;
    }

    /// <summary>The gate talk ended with reply 1 or 2: chapter one done.</summary>
    public void FinishGate(int choice, EventQueue events)
    {
      if (!Fired(Beat.StageGate) || State.GateChoice != 0) return;
      State.GateChoice = choice == 2 ? 2 : 1;
      Note("note.stage.complete", events);
    }
  }
}
