// M1Run (M1 switch-on, Sim side): start kit, tick order and the cross-module wiring, plus the scripted bot
// (tests/Snow.Sim.Runner/M1Bot.cs, linked in) reaching the stage-2 gate inside 45 real minutes.
using NUnit.Framework;
using Snow.Sim.Events;
using Snow.Sim.Police;
using Snow.Sim.Runner;
using Snow.Sim.Save;
using Snow.Sim.Story;

namespace Snow.Sim.Tests.Story
{
  public class M1RunTests
  {
    static GameDefs _defs;
    static GameDefs Defs() => _defs ??= DefsLoader.Load(Snow.Sim.Tests.Core.TuningTests.ReadData);

    static M1Run NewRun(ulong seed = 7)
    {
      GameState g = M1Run.NewGame(seed, Defs());
      return new M1Run(g, Defs());
    }

    static M1Input Calm(string zone = "boardwalk") => new M1Input
    {
      Police = new PolicePlayerInput { Pos = new V3(0, 0, 0), Still = true },
      ZoneId = zone, MachineDistM = 100, BeachDistM = 100,
    };

    [Test]
    public void NewGame_StartKit_NoPistol_M1RulesOn()
    {
      M1Run r = NewRun();
      Assert.That(r.Wallet.Dirty, Is.EqualTo(200));
      Assert.That(r.Player.Pistol.Owned, Is.False);
      Assert.That(r.Player.Stars, Is.EqualTo(0));
      Assert.That(r.PoliceState.Known, Is.EqualTo(0f));
      Assert.That(r.Clock.Day, Is.EqualTo(1));
      Assert.That(r.Clock.MinuteOfDay, Is.EqualTo(8 * 60));
      Assert.That(r.Orders.M1, Is.True, "orders come from the regulars");
      Assert.That(r.HoldsProduct, Is.False);
    }

    static M1Run Fronted(out EventQueue q)
    {
      M1Run r = NewRun();
      q = new EventQueue();
      r.Start(q);
      for (int i = 0; i < 20 * 12; i++) r.Tick(Calm(), q);
      r.TalkToDex(q);
      Assert.That(r.FinishIntro(1, q), Is.EqualTo(DexResult.Ok));
      return r;
    }

    /// <summary>M1-24 ruling: Dex takes no payment (full or partial) before Day 2 13:00 (data), and says so.</summary>
    [Test]
    public void DexRefusesPaymentBeforePaybackTime()
    {
      M1Run r = Fronted(out var q);
      r.Wallet.Earn(500);
      long owed = r.Dex.State.Owed, dirty = r.Wallet.Dirty;
      var log = new System.Collections.Generic.List<SimEvent>();
      q.Drain(log); log.Clear();
      foreach (long amount in new[] { owed, 10L })
      {
        Assert.That(r.PayDex(amount, q, out var talk).Result, Is.EqualTo(DexResult.TooEarly));
        Assert.That(talk, Is.Null);
      }
      q.Drain(log);
      Assert.That(log.FindAll(e => e.Text == Dex.TooEarlyNoteId && e.From == "dex").Count, Is.EqualTo(2));
      Assert.That((r.Dex.State.Owed, r.Wallet.Dirty), Is.EqualTo((owed, dirty)), "nothing moved");

      Assert.That(r.Clock.SkipToAbsolute(GameClock.AbsoluteSeconds(2, r.Dex.Rules.PaybackFromMinute - 1)), Is.True);
      Assert.That(r.PayDex(10, q, out _).Result, Is.EqualTo(DexResult.TooEarly), "a minute before, Day 2");
      Assert.That(r.Clock.SkipToAbsolute(GameClock.AbsoluteSeconds(2, r.Dex.Rules.PaybackFromMinute)), Is.True);
      Assert.That(r.PayDex(10, q, out _).Result, Is.EqualTo(DexResult.Ok), "partial at the payback time, Day 2");
      DexPayResult full = r.PayDex(r.Dex.State.Owed, q, out var payback);
      Assert.That(full.FirstRepaid, Is.True);
      Assert.That(payback, Is.SameAs(Conversation.Payback));
    }

    /// <summary>M1-24 ruling: Street Cut bags from the front on; Beach Powder still waits for the repayment.</summary>
    [Test]
    public void StreetCutBagsOnSaleFromTheFront()
    {
      M1Run before = NewRun();
      before.Wallet.Earn(1000);
      Assert.That(before.BuyBag("street_cut", null), Is.EqualTo(DexResult.ShopLocked), "no front yet");

      M1Run r = Fronted(out var q);
      r.Wallet.Earn(1000);
      Assert.That(r.Dex.SellsBag("street_cut") && !r.Dex.SellsBag("beach_powder"), Is.True);
      Assert.That(r.BuyBag("beach_powder", q), Is.EqualTo(DexResult.ShopLocked));
      int cans = r.Bag.LooseCans;
      Assert.That(r.BuyBag("street_cut", q), Is.EqualTo(DexResult.Ok));
      Assert.That(r.Bag.LooseCans, Is.GreaterThan(cans));
      Assert.That(r.Dex.IsSelling(r.Clock), Is.True, "feeds Regulars.SupplyAvailable");
    }

    [Test]
    public void ChangeOutfit_UnseenCutsKnownOncePerEpisode()
    {
      M1Run r = NewRun();
      var q = new EventQueue();
      Assert.That(r.ChangeOutfit(0, false, q).Outcome, Is.EqualTo(OutfitOutcome.Same));
      Assert.That(r.ChangeOutfit(3, false, q).Outcome, Is.EqualTo(OutfitOutcome.Invalid));
      r.PoliceState.Known = 0.5f;
      Assert.That(r.ChangeOutfit(1, true, q).KnownCut, Is.False, "seen: no cut");
      Assert.That(r.Player.Outfit, Is.EqualTo(1));
      OutfitResult o = r.ChangeOutfit(2, false, q);
      Assert.That(o.Outcome == OutfitOutcome.Changed && o.KnownCut, Is.True);
      Assert.That(r.PoliceState.Known, Is.EqualTo(0.15f).Within(1e-4f));
      Assert.That(r.Player.Known, Is.EqualTo(r.PoliceState.Known), "mirrored");
      Assert.That(r.ChangeOutfit(0, false, q).KnownCut, Is.False, "once per Known episode");
    }

    /// <summary>M1-26 review F1: the patrol top-up respects the cop cap (KO'd bodies count) and waits for
    /// stars to clear, so a KO mid-chase never grows the pool past 9.</summary>
    [Test]
    public void PatrolTopUp_RespectsCopCapAndWaitsForStarsToClear()
    {
      M1Run r = new M1Run(M1Run.NewGame(7, Defs()), Defs(), new SidewalkCopNav(Snow.Sim.Nav.SidewalkGraph.BuildTown()));
      int cap = r.Brain.Tuning.CopCap, baseline = r.Brain.Tuning.Baseline(r.Clock.Day);
      PoliceState ps = r.PoliceState;
      ps.Cops.Clear();
      int id = 100;
      for (int i = 0; i < baseline; i++) r.AddCop(id++, new V3(i * 40, 0, 0), false);
      while (ps.Cops.Count < cap) r.AddCop(id++, new V3(0, 0, id * 40), true);
      ps.Cops[0].Mode = CopMode.Down; // a KO'd patrol: its body still counts

      ps.StarLevel = 3;
      Assert.That(M1Run.PatrolTopUp(ps, baseline, cap), Is.EqualTo(0), "mid-chase: no top-up");
      ps.StarLevel = 0;
      Assert.That(M1Run.PatrolTopUp(ps, baseline, cap), Is.EqualTo(0), "at the cap (KO'd body counts)");
      ps.Cops.RemoveAt(ps.Cops.Count - 1); // a backup cop left
      Assert.That(M1Run.PatrolTopUp(ps, baseline, cap), Is.EqualTo(1), "room for one: the KO'd patrol is replaced");
      ps.Cops.Clear();
      Assert.That(M1Run.PatrolTopUp(ps, baseline, cap), Is.EqualTo(baseline));

      ps.Cops.Clear();
      for (int i = 0; i < cap; i++) r.AddCop(id++, new V3(i * 40, 0, 0), i >= baseline);
      ps.Cops[0].Mode = CopMode.Down;
      ps.StarLevel = 0;
      Assert.That(r.Tick(Calm(), new EventQueue()).PatrolsMissing, Is.EqualTo(0), "through Tick");
    }

    [Test]
    public void Load_KeepsSavedHealth()
    {
      GameState g = M1Run.NewGame(7, Defs());
      g.Player(0).Health = 37;
      var r = new M1Run(g, Defs());
      Assert.That(r.Fighter.HealthInt, Is.EqualTo(37));
      r.Tick(Calm(), new EventQueue());
      Assert.That(r.Player.Health, Is.GreaterThanOrEqualTo(37), "mirrored back, regen may add");
      Assert.That(NewRun().Fighter.HealthInt, Is.EqualTo(NewRun().CombatRules.PlayerHp), "new game: full");
    }

    [Test]
    public void Tick_MovesClock_AndRunsOpening()
    {
      M1Run r = NewRun();
      var q = new EventQueue();
      r.Start(q);
      long t0 = r.Clock.TotalSeconds;
      for (int i = 0; i < 20 * 10; i++) r.Tick(Calm(), q); // 10 real s
      Assert.That(r.Clock.TotalSeconds - t0, Is.InRange(950, 970), "96 game s per real s");
      Assert.That(r.Opening.Fired(Beat.Wake), Is.True);
      Assert.That(r.Opening.Fired(Beat.OpeningTexts), Is.True, "opening texts arrive in the first seconds");
    }

    [Test]
    public void Snitch_RaisesKnownToFloor()
    {
      M1Run r = NewRun();
      r.Notify(new SimEvent(SimEventKind.Note, 0, text: Known.SnitchNoteId, value: 6000), new EventQueue());
      Assert.That(r.PoliceState.Known, Is.EqualTo(0.6f).Within(1e-4f));
    }

    [Test]
    public void Caught_ClearsStars_FloorsKnown()
    {
      M1Run r = NewRun();
      r.PoliceState.StarLevel = 2;
      r.PoliceState.Known = 0.2f;
      CaughtResult c = r.ApplyCaught(CaughtKind.Arrest, new EventQueue());
      Assert.That(r.PoliceState.StarLevel, Is.EqualTo(c.StarsAfter));
      Assert.That(r.PoliceState.StarLevel, Is.EqualTo(0));
      Assert.That(r.PoliceState.Known, Is.GreaterThanOrEqualTo(0.7f - 1e-4f));
    }

    [Test]
    public void Sleep_HalvesKnown_RefusedWithStars()
    {
      M1Run r = NewRun();
      r.Game.Clock = GameClock.StartAt(1, 20 * 60 + 30, DayRules.FromDefs(Defs()).DaySec);
      r.PoliceState.Known = 0.8f;
      r.PoliceState.StarLevel = 1;
      Assert.That(r.Sleep(new EventQueue()).Ok, Is.False, "no sleeping with stars");
      r.PoliceState.StarLevel = 0;
      Assert.That(r.Sleep(new EventQueue()).Ok, Is.True);
      Assert.That(r.PoliceState.Known, Is.EqualTo(0.4f).Within(1e-4f));
      Assert.That(r.AutosaveDue, Is.True);
    }

    [Test]
    public void SupplyAvailable_FollowsDexOrProduct()
    {
      M1Run r = NewRun();
      r.Game.Clock = GameClock.StartAt(1, 3 * 60, DayRules.FromDefs(Defs()).DaySec); // Dex is not selling at 03:00
      r.Tick(Calm(), new EventQueue());
      Assert.That(r.Dex.IsSelling(r.Clock), Is.False);
      Assert.That(r.Regulars.SupplyAvailable, Is.EqualTo(r.HoldsProduct));
    }

    [Test]
    public void StarsChanged_FiresChaseBeat_AndEndsQuietOnZero()
    {
      M1Run r = NewRun();
      var q = new EventQueue();
      r.Notify(new SimEvent(SimEventKind.StarsChanged, 0, value: 1), q);
      Assert.That(r.Opening.Fired(Beat.FirstChase), Is.True, "beat 11 on the first star");
      r.Notify(new SimEvent(SimEventKind.StarsChanged, 0, value: 0), q);
      Assert.That(r.Game.Customers.Events.QuietUntil, Is.GreaterThan(r.PlaySec), "OnChaseEnded keeps events quiet");
    }

    /// <summary>Analytics review of M1-22: no street event may start on the tick the player passes out (or is caught).</summary>
    [Test]
    public void NoEventStarts_OnPassOutTick()
    {
      // Control: an eager director starts an event on the first tick at 03:55.
      M1Run a = EagerRun(3 * 60 + 55);
      M1TickResult ra = a.Tick(Calm(), new EventQueue());
      Assert.That(ra.PassedOut, Is.False);
      Assert.That(ra.EventStarted, Is.Not.Null, "control: the director is ready to start an event");

      // Same director, but this tick crosses 04:00 (pass out).
      M1Run b = EagerRun(3 * 60 + 59);
      for (int i = 0; i < 12; i++) b.Clock.Tick(); // 03:59:57.6; the next tick (4.8 game s) crosses 04:00
      M1TickResult rb = b.Tick(Calm(), new EventQueue());
      Assert.That(rb.PassedOut, Is.True);
      Assert.That(rb.EventStarted, Is.Null);
      Assert.That(b.Game.Customers.Events.HasLive, Is.False);
    }

    static M1Run EagerRun(int minute)
    {
      M1Run r = NewRun(11);
      r.Game.Clock = GameClock.StartAt(1, minute, DayRules.FromDefs(Defs()).DaySec);
      DirectorTuning t = r.Director.Tuning;
      t.NoEventsBeforeSec = 0; t.RollAfterQuietSec = 0; t.ForceAfterQuietSec = 0; t.NoTenseBeforeSec = 0;
      t.ForceRelaxesNoRepeat = true;
      return r;
    }

    /// <summary>Wiring review C2: beat 17 autosaves at once; after a load the sunset talk is still offered and
    /// FinishGate completes chapter one. L1: the payback talk is offered once, even across a load.</summary>
    [Test]
    public void GateAndPaybackTalks_SurviveSaveAndLoad()
    {
      M1Run r = NewRun();
      var q = new EventQueue();
      r.Start(q);
      for (int i = 0; i < 20 * 12; i++) r.Tick(Calm(), q);       // opening texts
      r.TalkToDex(q);
      Assert.That(r.FinishIntro(1, q), Is.EqualTo(DexResult.Ok));
      // Square the tab, a trusted regular, Day 2 at 17:30: the gate opens on the next tick.
      r.Dex.State.Owed = 0; r.Dex.State.OpeningOwed = 0; r.Dex.State.FirstFrontRepaid = true;
      r.Regulars.Unlock("skater_jo", r.Clock.TotalSeconds);
      r.Regulars.Get("skater_jo").Trust = 45;
      Assert.That(r.Clock.SkipToAbsolute(GameClock.AbsoluteSeconds(2, 17 * 60 + 30)), Is.True);
      r.Tick(Calm(), q);
      Assert.That(r.StageTwoReached, Is.True);
      Assert.That(r.GateTalkPending && r.PaybackTalkPending, Is.True);

      string text = SaveCodec.Write(SaveCodec.Capture(r.Game), out string err);
      Assert.That(err, Is.Null);
      LoadResult lr = SaveCodec.Load(text, DayRules.FromDefs(Defs()).DaySec);
      Assert.That(lr.Ok, Is.True, lr.ReasonKey + " " + lr.Detail);
      var loaded = new M1Run(lr.Data.State, Defs());

      Assert.That(loaded.GateTalkPending, Is.True, "gate talk lost on load");
      Assert.That(loaded.TalkToDex(q), Is.SameAs(Conversation.Payback), "payback talk first, once");
      Assert.That(loaded.TalkToDex(q), Is.SameAs(Conversation.Gate));
      Assert.That(loaded.TalkToDex(q), Is.SameAs(Conversation.Gate), "offered again until finished");
      loaded.FinishGate(1, q);
      Assert.That(loaded.GateTalkPending, Is.False);
      Assert.That(loaded.TalkToDex(q), Is.Null);
      Assert.That(loaded.Opening.State.GateChoice, Is.EqualTo(1));
    }

    /// <summary>
    /// M1-24 re-run (payback from Day 2 13:00): over seeds 1-20 the scripted bot never soft-locks, and at least
    /// 16 of 20 (80%) reach the stage-2 gate inside 45 min. Why 80%: the 50-seed run (runner `m1`) gives 47/50
    /// (94%) at 45 min and 49/50 at 60; the misses are slow runs (busts, mercy loops), not locks. 80% leaves room
    /// for bot and tuning drift while a real regression (gate out of reach, pacing doubling) still fails.
    /// </summary>
    [Test]
    public void ScriptedBot_NoSoftLock_MostSeedsReachStageTwoGateInside45Minutes()
    {
      const int Seeds = 20, NeedGate = 16;
      int gates = 0;
      var misses = new System.Text.StringBuilder();
      for (ulong seed = 1; seed <= Seeds; seed++)
      {
        M1BotReport rep = new M1Bot(Defs(), seed).Play(45 * 60);
        Assert.That(rep.SoftLock, Is.Null, "soft lock: " + rep);
        if (rep.ReachedGate)
        {
          gates++;
          Assert.That(rep.BeatSec[(int)Beat.StageGate], Is.GreaterThan(0), rep.ToString());
          Assert.That(rep.FirstSaleSec, Is.InRange(0, 120), "first sale inside the opening minutes: " + rep);
        }
        else misses.AppendLine(rep.ToString());
      }
      Assert.That(gates, Is.GreaterThanOrEqualTo(NeedGate), "gate inside 45 min; misses: " + System.Environment.NewLine + misses);
    }
  }
}
