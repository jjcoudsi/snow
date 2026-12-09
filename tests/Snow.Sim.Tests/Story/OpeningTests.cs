// M1-04: the opening and beats 0-17 (GAME_PLAN 4.3), the story-text gap, the M1 opening jobs and the stage-2
// gate (GAME_PLAN 2). The scripted run plays a whole first stage through the real modules and checks every beat
// fires once, in table order, with the first sale inside 90 real seconds.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Customers;
using Snow.Sim.Story;

namespace Snow.Sim.Tests.Story
{
  /// <summary>A scripted first stage over the real Sim modules (no Runtime).</summary>
  sealed class OpeningScript
  {
    public const string SC = "street_cut", BP = "beach_powder", Jo = "skater_jo";
    public readonly GameDefs Defs = DexRig.Defs();
    public readonly GameClock Clock;
    public readonly WorldState World = new WorldState();
    public readonly StoryState Story = new StoryState();
    public readonly EventQueue Events = new EventQueue();
    public readonly List<SimEvent> Log = new List<SimEvent>();
    public readonly Opening Opening;
    public readonly Inbox Inbox;
    public readonly Dex Dex;
    public readonly Regulars Regs;
    public readonly OrderBoard Board;
    public readonly EconomyRules Econ;
    public readonly Wallet Wallet;
    public readonly Inventory Bag;
    public readonly StageGate Gate;
    public double FirstSaleSec = -1;

    public OpeningScript(ulong seed = 1)
    {
      Econ = EconomyRules.FromDefs(Defs);
      Clock = GameClock.StartAt(Defs.Start.Day, Defs.Start.TimeMinute);
      Inbox = new Inbox(Story);
      Opening = new Opening(new OpeningState(), OpeningRules.FromDefs(Defs), World, Inbox);
      var dr = DexRig.PayAnyTime(DexRules.FromDefs(Defs)); // script pays on Day 1 (window: DexTests.PaybackWindow*)
      Dex = new Dex(Dex.NewState(dr), dr, Econ);
      var rng = new SimRandom(seed).Street;
      Regs = new Regulars(new RegularsState(), RegularsRules.FromDefs(Defs), rng);
      Board = new OrderBoard(new CustomersState(), OrderRules.FromDefs(Defs), rng, World, Regs) { Econ = Econ };
      Wallet = new Wallet(new WalletState { Dirty = Defs.Start.Dirty, Clean = Defs.Start.Clean, LimitsDay = 1 }, Econ);
      Bag = new Inventory(new InventoryState { PackCapacity = 6, LooseCanCapacity = 24 });
      Gate = new StageGate(StageGateRules.FromDefs(Defs));
    }

    public double T => Opening.PlaySec(Clock);
    public void Drain() => Events.Drain(Log);
    public IEnumerable<int> Beats => Log.Where(e => e.Kind == SimEventKind.BeatFired).Select(e => e.Value);

    /// <summary>Plays <paramref name="realSec"/> real seconds, one Opening tick per real second.</summary>
    public void Play(double realSec)
    {
      for (int i = 0; i < (int)realSec; i++)
      {
        Clock.Skip((long)Opening.Rules.GameSecPerRealSec);
        Tick();
      }
    }

    public void Tick()
    {
      Opening.Tick(Clock, Events);
      Dex.Tick(Clock, Events);
      Board.Tick(0.05, Clock, Events);
      Opening.OnOrdersOpen(Board.Open.Count, Events);
      Gate.Check(Opening, Dex.State, Regs, Clock, Events);
      Drain();
    }

    public void JumpTo(int day, int minute)
    {
      Assert.That(Clock.SkipToAbsolute(GameClock.AbsoluteSeconds(day, minute)), Is.True);
      Tick();
    }

    /// <summary>One street sale of a carried pack (the panel itself is M1-06's): bank the P0 price.</summary>
    public bool StreetSale(string zone)
    {
      var taken = new List<PackItem>();
      if (Bag.TakeUpTo(p => p.IsProduct, 1, taken) != 1) return false;
      Wallet.Earn(Prices.PackPrice(Econ, taken[0].ProductId, taken[0].Mix));
      Opening.OnApproach(Clock, Events);
      Opening.OnSale(Clock, Events);
      Opening.OnRegularUnlocked(Regs.OnStreetSale(zone, T, Clock.TotalSeconds), Clock, Events);
      Drain();
      return true;
    }

    /// <summary>Runs the whole stage. Returns false (with Assert messages) if a step could not happen.</summary>
    public void RunStage()
    {
      Opening.Start(Clock, Events);
      Play(12);                                                   // beat 1 texts land at 0:01-0:09
      Assert.That(Opening.TalkToDex(Events), Is.SameAs(Conversation.Intro));
      Play(3);                                                    // the five-line talk
      Assert.That(Opening.FinishIntro(1, Dex, Bag, Clock, Events), Is.EqualTo(DexResult.Ok));
      Drain();
      Play(Opening.Rules.SteveDelaySec + 1);                      // Steve walks up
      Play(10);                                                   // the offer panel
      Assert.That(Opening.SellToSteve(Bag, Wallet, Econ, null, "motel", Clock, Events), Is.GreaterThan(0));
      FirstSaleSec = T;
      Drain();
      Play(20);
      Assert.That(StreetSale("strip"), Is.True);                  // 2nd approach: the haggler
      Play(30);
      Opening.OnCopNoticed(false, Clock, Events);
      Play(30);
      Opening.OnRiskyBuyer(true, Events);
      Drain();
      JumpTo(1, 20 * 60);                                         // 20:00: bed = save
      // Boardwalk sales until Jo converts (guaranteed by the 3rd after 6:00 of play).
      for (int k = 0; k < 4 && !Opening.Fired(Beat.FirstRegular); k++)
      {
        if (Bag.PackCount == 0) Bag.TryAdd(new PackItem(SC, 3));
        Assert.That(StreetSale("boardwalk"), Is.True);
        Play(20);
      }
      Opening.OnStars(1, Clock, Events);
      Play(40);
      Opening.OnStars(0, Clock, Events);
      Drain();
      Play(5);
      DexPayResult paid = Dex.Pay(Wallet, Dex.State.Owed, Clock, World, Events);
      Assert.That(paid.FirstRepaid, Is.True, "dirty " + Wallet.Dirty);
      Assert.That(Opening.OnDexPaid(paid, Regs, Clock, Events), Is.SameAs(Conversation.Payback));
      Drain();
      // Keep hustling Street Cut (bench packs, M1-02's) until a Beach Powder bag is affordable.
      for (int k = 0; k < 20 && Wallet.Dirty < Econ.Product(BP).BagCost; k++)
      {
        if (Bag.PackCount == 0) Bag.TryAdd(new PackItem(SC, 3));
        Assert.That(StreetSale("strip"), Is.True);
        Play(15);
      }
      Assert.That(Dex.BuyBag(BP, Wallet, Bag, Clock, Events), Is.EqualTo(DexResult.Ok), "dirty " + Wallet.Dirty);
      Opening.OnBagBought(BP, Events);
      Play(5);                                                    // Vince's cameo on the next tick

      // Day 2: regulars text; play the day hour by hour, delivering what is due, until two orders are open.
      int day = 2;
      for (int guard = 0; guard < 40 && !Opening.Fired(Beat.StageGate); guard++)
      {
        for (int h = 8; h <= 21 && !Opening.Fired(Beat.StageGate); h++)
        {
          JumpTo(day, h * 60);
          if (Opening.Fired(Beat.SchedulingSqueeze) && !Opening.Fired(Beat.Pistol) && Wallet.Dirty >= 400)
          {
            Assert.That(Wallet.TrySpend(400), Is.EqualTo(MoneyResult.Ok));   // Lefty's counter (M1-10's)
            Opening.OnPistolBought(Clock, Events);
            Drain();
          }
          if (!Opening.Fired(Beat.SchedulingSqueeze)) continue;            // let orders pile up first
          foreach (Order o in Board.Open.ToList())
          {
            if (Clock.TotalSeconds < o.OpenAt) continue;
            Bag.State.Packs.Clear();
            for (int i = 0; i < o.Packs; i++) Bag.TryAdd(new PackItem(o.ProductId, 3));
            Board.Deliver(o.Id, Bag, Wallet, Econ, Clock.TotalSeconds, false, Events);
          }
          Tick();
        }
        day++;
      }
      if (Opening.Fired(Beat.StageGate)) Opening.FinishGate(1, Events);
      Drain();
    }
  }

  public class OpeningScriptTests
  {
    [Test]
    public void ScriptedStageReachesEveryBeatInOrder([Values(1UL, 2UL, 7UL, 42UL)] ulong seed)
    {
      var s = new OpeningScript(seed);
      s.RunStage();
      Assert.That(s.Beats.ToArray(), Is.EqualTo(Enumerable.Range(0, StoryBeats.Count).ToArray()), "seed " + seed);
      Assert.That(StoryBeats.Latest(s.World), Is.EqualTo((int)Beat.StageGate));
      Assert.That(s.Log.Any(e => e.Text == "note.stage.complete"), Is.True);
    }

    [Test]
    public void FirstSaleInsideNinetySeconds()
    {
      var s = new OpeningScript();
      s.RunStage();
      Assert.That(s.FirstSaleSec, Is.GreaterThan(0).And.LessThanOrEqualTo(90));
    }

    [Test]
    public void OpeningTextsArriveInOrderThenTheCompassHint()
    {
      var s = new OpeningScript();
      s.Opening.Start(s.Clock, s.Events);
      s.Play(11);
      var texts = s.Log.Where(e => e.Kind == SimEventKind.Text).Select(e => e.Text).ToArray();
      Assert.That(texts, Is.EqualTo(new[] { "vince.open.01", "vince.open.02", "dex.open.01", "dex.open.02", "tess.open.01" }));
      Assert.That(s.Inbox[4].TextId, Is.EqualTo("vince.open.01"));
      Assert.That(s.Inbox[4].TryGet("amount", out long debt) && debt == 8000, Is.True);
      Assert.That(s.Log.Count(e => e.Text == "hint.open.compass" && e.From == Opening.FromHint), Is.EqualTo(1));
    }

    [Test]
    public void BeatsNeedTheirPrerequisites()
    {
      var s = new OpeningScript();
      Assert.That(s.Opening.TalkToDex(s.Events), Is.Null);                     // before the texts
      Assert.That(s.Opening.FinishIntro(1, s.Dex, s.Bag, s.Clock, s.Events), Is.EqualTo(DexResult.NotYet));
      Assert.That(s.Opening.SellToSteve(s.Bag, s.Wallet, s.Econ, null, "motel", s.Clock, s.Events), Is.EqualTo(0));
      s.Opening.OnSale(s.Clock, s.Events);
      s.Opening.OnBagBought(OpeningScript.BP, s.Events);
      s.Drain();
      Assert.That(s.Beats, Is.Empty);
      Assert.That(s.Gate.Check(s.Opening, s.Dex.State, s.Regs, s.Clock, s.Events), Is.Null);
    }

    [Test]
    public void AmbientStoryTextsAreSpacedByTheGap()
    {
      var s = new OpeningScript();
      s.RunStage();
      double gap = s.Opening.Rules.StoryTextGapSec;
      Assert.That(gap, Is.EqualTo(120));
      // Queued (ambient) texts: Dex's approach tip, Tess's tip, Pike, Tess Known, Tess payback.
      string[] ambient = { "dex.tut.approach", "tess.tip.01", "pike.known.01", "tess.known.01", "tess.payback.01" };
      var sent = s.Inbox.Count;
      var times = new List<long>();
      for (int i = s.Story.Inbox.Count - 1; i >= 0; i--)
      {
        InboxMessage m = s.Story.Inbox[i];
        if (ambient.Contains(m.TextId)) times.Add(GameClock.AbsoluteSeconds(m.Day, m.Minute));
      }
      Assert.That(times.Count, Is.GreaterThanOrEqualTo(3), "inbox " + sent);
      for (int i = 1; i < times.Count; i++)
        Assert.That(times[i] - times[i - 1], Is.GreaterThanOrEqualTo((long)(gap * s.Opening.Rules.GameSecPerRealSec) - 60));
      Assert.That(s.Opening.State.Pending, Is.Empty);
      Assert.That(s.Inbox.Find(s.Story.Inbox[0].Id).TextId, Is.Not.Null);
      Assert.That(s.Story.Inbox.Single(m => m.TextId == "pike.known.01").TryGet("amount", out long fee) && fee > 0, Is.True);
    }

    [Test]
    public void AutosaveRaisedOnFrontPaybackPistolAndGate()
    {
      var s = new OpeningScript();
      s.Opening.Start(s.Clock, s.Events);
      s.Play(12);
      s.Opening.TalkToDex(s.Events);
      Assert.That(s.Opening.AutosaveDue, Is.False);
      s.Opening.FinishIntro(2, s.Dex, s.Bag, s.Clock, s.Events);
      Assert.That(s.Opening.AutosaveDue, Is.True);
      Assert.That(s.Opening.State.IntroChoice, Is.EqualTo(2));
      Assert.That(s.Bag.PackCount, Is.EqualTo(4));
      s.Opening.AutosaveDue = false;
      s.Opening.OnPistolBought(s.Clock, s.Events);
      Assert.That(s.Opening.AutosaveDue, Is.True);
    }
  }

  public class M1JobBoardTests
  {
    [Test]
    public void MeetDexThenSellPayDexThenOrders()
    {
      var s = new OpeningScript();
      var jobs = new JobBoard();
      Assert.That(jobs.BuildM1(s.Opening, s.Dex.State, s.Board), Is.Empty);
      s.Opening.Start(s.Clock, s.Events);
      s.Play(12);
      var j = jobs.BuildM1(s.Opening, s.Dex.State, s.Board);
      Assert.That(j.Select(x => (x.Kind, x.TitleId, x.TargetId)), Is.EqualTo(new[] { (JobKind.MeetDex, "job.meetDex.title", JobBoard.DexSpot) }));
      s.Opening.TalkToDex(s.Events);
      s.Opening.FinishIntro(1, s.Dex, s.Bag, s.Clock, s.Events);
      j = jobs.BuildM1(s.Opening, s.Dex.State, s.Board);
      Assert.That(j.Count, Is.EqualTo(1));
      Assert.That((j[0].Kind, j[0].SubId, j[0].Amount, j[0].Day, j[0].TimeMinute), Is.EqualTo((JobKind.SellPayDex, "job.sellPayDex.sub", 150L, 2, 22 * 60)));
      var args = j[0].FillArgs(new Snow.Sim.Text.LocArgs());
      Assert.That(args, Is.Not.Null);
      Assert.That(jobs.ActiveTarget(s.Story).Kind, Is.EqualTo(JobKind.SellPayDex));
    }

    [Test]
    public void JobKindNumbersAreAppendOnly()
    {
      Assert.That((int)JobKind.Debt, Is.EqualTo(8));
      Assert.That(((int)JobKind.MeetDex, (int)JobKind.SellPayDex), Is.EqualTo((9, 10)));
    }
  }

  public class StageGateTests
  {
    [Test]
    public void GateNeedsAllThreeAndFiresOnce()
    {
      var s = new OpeningScript();
      s.Opening.Start(s.Clock, s.Events);
      s.Dex.State.FrontGiven = true;
      s.Dex.State.FirstFrontRepaid = true;
      s.Regs.Unlock(OpeningScript.Jo, 0);
      s.Regs.Get(OpeningScript.Jo).Trust = 40;
      Assert.That(s.Gate.IsOpen(s.Dex.State, s.Regs, s.Clock), Is.False);        // Day 1
      s.JumpTo(2, 9 * 60);                                                     // Tick runs the check
      s.Drain();
      Assert.That(s.Opening.Fired(Beat.StageGate), Is.True);
      Assert.That(s.Opening.AutosaveDue, Is.True);
      Assert.That(s.Gate.Check(s.Opening, s.Dex.State, s.Regs, s.Clock, s.Events), Is.Null);
      Assert.That(s.Beats.Count(b => b == (int)Beat.StageGate), Is.EqualTo(1));
    }

    [Test]
    public void TrustBelowFortyKeepsTheGateShut()
    {
      var s = new OpeningScript();
      s.Dex.State.FrontGiven = true;
      s.Dex.State.FirstFrontRepaid = true;
      s.Regs.Unlock(OpeningScript.Jo, 0);
      s.Regs.Get(OpeningScript.Jo).Trust = 39;
      s.Clock.SkipToAbsolute(GameClock.AbsoluteSeconds(3, 9 * 60));
      Assert.That(s.Gate.IsOpen(s.Dex.State, s.Regs, s.Clock), Is.False);
      s.Regs.Get(OpeningScript.Jo).Trust = 40;
      s.Dex.State.FirstFrontRepaid = false;
      Assert.That(s.Gate.IsOpen(s.Dex.State, s.Regs, s.Clock), Is.False);
    }
  }
}
