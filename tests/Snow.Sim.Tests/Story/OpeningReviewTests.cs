// M1-04 opening review (narrative-director). Adversarial tests for Sim/Story/Opening.cs and StageGate.cs
// (commit 894c4b8) against GAME_PLAN 2 (stage-2 gate), 4.3 (beats 0-17), 6.2 (autosave) and 7.4 (Dex's tab).
// Findings: docs/studio/wave3/M1-04.md (code) and M1-05-review.md (text).
// Tests [Ignore]d with an F-id are required fixes; remove the Ignore when the fix lands.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Snow.Sim.Customers;
using Snow.Sim.Save;
using Snow.Sim.Story;

namespace Snow.Sim.Tests.Story
{
  /// <summary>The opening wired over a real GameState, so it can be saved and loaded mid-run.</summary>
  sealed class SavedOpeningRig
  {
    public readonly GameDefs Defs = DexRig.Defs();
    public GameState Game;
    public Opening Opening;
    public Inbox Inbox;
    public Dex Dex;
    public Regulars Regs;
    public Wallet Wallet;
    public Inventory Bag;
    public StageGate Gate;
    public EconomyRules Econ;
    public readonly EventQueue Events = new EventQueue();
    public readonly List<SimEvent> Log = new List<SimEvent>();

    public SavedOpeningRig(ulong seed = 3)
    {
      Game = GameState.NewGame(seed, Defs);
      Bind();
    }

    void Bind()
    {
      Econ = EconomyRules.FromDefs(Defs);
      Inbox = new Inbox(Game.Story);
      Opening = new Opening(Game.Opening, OpeningRules.FromDefs(Defs), Game.World, Inbox);
      var dr = DexRules.FromDefs(Defs);
      Dex = new Dex(Game.Dex ?? (Game.Dex = Dex.NewState(dr)), dr, Econ);
      Regs = new Regulars(Game.Customers.Regulars, RegularsRules.FromDefs(Defs), Game.Rng.Street);
      Wallet = new Wallet(Game.Player(0).Wallet, Econ);
      Bag = new Inventory(Game.Player(0).Inventory);
      Gate = new StageGate(StageGateRules.FromDefs(Defs));
    }

    public GameClock Clock => Game.Clock;
    public double T => Opening.PlaySec(Clock);
    public void Drain() => Events.Drain(Log);
    public IEnumerable<int> Beats => Log.Where(e => e.Kind == SimEventKind.BeatFired).Select(e => e.Value);
    public IEnumerable<string> Texts() => Log.Where(e => e.Kind == SimEventKind.Text).Select(e => e.Text);

    public void Play(int realSec)
    {
      for (int i = 0; i < realSec; i++)
      {
        Clock.Skip((long)Opening.Rules.GameSecPerRealSec);
        Tick();
      }
    }

    public void Tick()
    {
      Opening.Tick(Clock, Events);
      Dex.Tick(Clock, Events);
      Gate.Check(Opening, Dex.State, Regs, Clock, Events);
      Drain();
    }

    /// <summary>Save to text, load it back, rebind every module to the loaded state.</summary>
    public string SaveAndLoad()
    {
      string text = SaveCodec.Write(SaveCodec.Capture(Game), out string err);
      Assert.That(text, Is.Not.Null, "save: " + err);
      LoadResult r = SaveCodec.Load(text, Defs.Clock.DaySec);
      Assert.That(r.Ok, Is.True, "load: " + r.ReasonKey + " " + r.Detail);
      Game = r.Data.State;
      Bind();
      return text;
    }
  }

  public class OpeningReviewTests
  {
    static readonly string[] OpeningTextIds =
    {
      "vince.open.01", "vince.open.02", "dex.open.01", "dex.open.02", "tess.open.01", "dex.firstSale.01",
      "dex.tut.approach", "dex.tut.haggle", "tess.tip.01", "dex.firstCop", "dex.sleep.01", "jo.convert.01",
      "jo.convert.02", "dex.firstStar", "dex.lostStars", "pike.known.01", "tess.known.01", "tess.payback.01",
      "brenda.meet.01", "walt.meet.01", "dex.pistol",
    };

    static void ToFront(OpeningScript s)
    {
      s.Opening.Start(s.Clock, s.Events);
      s.Play(12);
      Assert.That(s.Opening.TalkToDex(s.Events), Is.SameAs(Conversation.Intro));
      Assert.That(s.Opening.FinishIntro(1, s.Dex, s.Bag, s.Clock, s.Events), Is.EqualTo(DexResult.Ok));
      s.Drain();
    }

    // ---- out-of-order hooks --------------------------------------------------------------------------

    [Test]
    public void HooksBeforeTheFront_FireNoBeats()
    {
      var s = new OpeningScript();
      s.Opening.Start(s.Clock, s.Events);
      s.Play(12);
      s.Opening.OnApproach(s.Clock, s.Events);
      s.Opening.OnApproach(s.Clock, s.Events);
      s.Opening.OnSale(s.Clock, s.Events);
      s.Opening.OnCopNoticed(true, s.Clock, s.Events);
      s.Opening.OnRiskyBuyer(true, s.Events);
      s.Opening.OnBagBought(OpeningScript.BP, s.Events);
      s.Opening.OnOrdersOpen(3, s.Events);
      Assert.That(s.Opening.OnDexPaid(new DexPayResult(DexResult.Ok, 0, 0, false), s.Regs, s.Clock, s.Events), Is.Null);
      s.JumpTo(1, 20 * 60);                                      // 20:00 before the front: no sleep hint yet
      s.Drain();
      Assert.That(s.Beats.ToArray(), Is.EqualTo(new[] { 0, 1 }));
      Assert.That(s.Opening.State.Pending, Is.Empty);
    }

    [Test]
    public void StarsBeforeTheFront_DoNotBlockTheRestOfTheOpening()
    {
      var s = new OpeningScript();
      s.Opening.Start(s.Clock, s.Events);
      s.Play(12);
      s.Opening.OnStars(1, s.Clock, s.Events);                    // punched someone in front of a cop
      s.Play(20);
      s.Opening.OnStars(0, s.Clock, s.Events);
      s.Drain();
      Assert.That(s.Opening.TalkToDex(s.Events), Is.SameAs(Conversation.Intro));
      Assert.That(s.Opening.FinishIntro(1, s.Dex, s.Bag, s.Clock, s.Events), Is.EqualTo(DexResult.Ok));
      s.Play(10);
      Assert.That(s.Opening.SellToSteve(s.Bag, s.Wallet, s.Econ, null, "motel", s.Clock, s.Events), Is.GreaterThan(0));
      s.Drain();
      Assert.That(s.Opening.Fired(Beat.FirstSale), Is.True);
      Assert.That(s.Texts().Count(t => t == "dex.firstStar"), Is.EqualTo(1));
    }

    [Test]
    [Ignore("F2: a street sale inside Steve's 5 s window still spawns Steve afterwards, with a dead offer panel")]
    public void FirstSaleBeforeSteve_SteveIsNotSpawnedAfterTheSale()
    {
      var s = new OpeningScript();
      ToFront(s);
      Assert.That(s.StreetSale("motel"), Is.True);                // a forced buyer walks up first
      s.Drain();
      int afterSale = s.Log.Count;
      s.Play(10);
      var later = s.Log.Skip(afterSale).ToList();
      Assert.That(later.Any(e => e.Cue == Opening.CueSpawnSteve), Is.False, "Steve spawned after the first sale");
      Assert.That(later.Any(e => e.Text == "hint.firstSale"), Is.False, "'Offer a six-pack' after the first sale");
    }

    [Test]
    public void HagglerAtThirtySeconds_TessStillWaitsForFourMinutes()
    {
      var s = new OpeningScript();
      ToFront(s);
      s.Play(6);
      s.Opening.SellToSteve(s.Bag, s.Wallet, s.Econ, null, "motel", s.Clock, s.Events);
      s.Play(10);
      s.Opening.OnApproach(s.Clock, s.Events);                    // 2nd approach: beat 6 now
      s.Drain();
      Assert.That(s.Opening.Fired(Beat.StreetHustle), Is.True);
      Assert.That(s.Texts().Count(t => t == "dex.tut.haggle"), Is.EqualTo(1));
      while (s.T < s.Opening.Rules.TessTipSec - 1) s.Play(1);
      Assert.That(s.Texts(), Has.No.Member("tess.tip.01"));
      s.Play(130);
      Assert.That(s.Texts().Count(t => t == "tess.tip.01"), Is.EqualTo(1));
    }

    [Test]
    [Ignore("F3: squaring the tab through Dex's take cut never fires beat 12 (no Brenda/Walt), yet the gate opens")]
    public void SquaredByTheTakeCut_PaybackBeatComesBeforeTheGate()
    {
      var s = new OpeningScript();
      ToFront(s);
      s.JumpTo(2, 23 * 60);                                       // late
      s.JumpTo(3, 6 * 60 + 1);                                    // vig 1
      s.JumpTo(4, 6 * 60 + 1);                                    // vig 2, the take cut starts
      s.JumpTo(4, 9 * 60);
      Assert.That(s.Dex.TakeCutActive, Is.True);
      s.Wallet.Earn(1000);
      DexPayResult part = s.Dex.Pay(s.Wallet, s.Dex.State.Owed - 5, s.Clock, s.World, s.Events);
      Assert.That(part.FirstRepaid, Is.False);
      s.Dex.TakeStreetCut(100, s.Clock.TotalSeconds, s.World, s.Events);   // the cut squares the tab
      Assert.That(s.Dex.State.FirstFrontRepaid, Is.True);
      s.Regs.Unlock(OpeningScript.Jo, s.Clock.TotalSeconds);
      s.Regs.Get(OpeningScript.Jo).Trust = 40;
      s.Tick();
      s.Play(5);
      Assert.That(!s.Opening.Fired(Beat.StageGate) || s.Opening.Fired(Beat.PayDex), Is.True,
        "beat 17 fired with beat 12 never fired: Brenda and Walt were never unlocked");
    }

    // ---- sleeping and time skips -----------------------------------------------------------------------

    [Test]
    public void SkippingTheWholeEvening_SleepHintComesTheNextEvening()
    {
      var s = new OpeningScript();
      ToFront(s);
      s.JumpTo(2, 9 * 60);                                        // one skip over 20:00-04:00, no tick inside
      Assert.That(s.Opening.Fired(Beat.SleepHint), Is.False);
      s.JumpTo(2, 20 * 60);
      Assert.That(s.Opening.Fired(Beat.SleepHint), Is.True);
      Assert.That(s.Texts().Count(t => t == "dex.sleep.01"), Is.EqualTo(1));
      s.JumpTo(3, 20 * 60);
      Assert.That(s.Texts().Count(t => t == "dex.sleep.01"), Is.EqualTo(1));
    }

    [Test]
    public void SleepingWithQueuedTexts_TheyArriveOneAtATimeAfterWaking()
    {
      var s = new OpeningScript();
      ToFront(s);
      s.Play(6);
      s.Opening.SellToSteve(s.Bag, s.Wallet, s.Econ, null, "motel", s.Clock, s.Events);   // queues dex.tut.approach
      s.Opening.OnStars(1, s.Clock, s.Events);
      s.Opening.OnStars(0, s.Clock, s.Events);                     // queues pike + tess
      s.Drain();
      int queued = s.Opening.State.Pending.Count;
      Assert.That(queued, Is.GreaterThanOrEqualTo(3));
      var ambient = new[] { "dex.tut.approach", "tess.tip.01", "pike.known.01", "tess.known.01" };
      int textsBefore = s.Texts().Count(ambient.Contains);
      s.JumpTo(2, 8 * 60);                                         // slept the night (the wake tick also queues Tess's tip)
      Assert.That(s.Texts().Count(ambient.Contains) - textsBefore, Is.EqualTo(1), "one text on waking, not a burst");
      queued = s.Opening.State.Pending.Count;
      double wake = s.T;
      while (s.Opening.State.Pending.Count > 0 && s.T - wake < 1000) s.Play(1);
      Assert.That(s.Opening.State.Pending, Is.Empty);
      Assert.That(s.T - wake, Is.GreaterThanOrEqualTo(queued * s.Opening.Rules.StoryTextGapSec - 2));
    }

    [Test]
    public void GateConditionsMetOvernight_FiresOnceOnDayTwoNotBefore()
    {
      var s = new OpeningScript();
      ToFront(s);
      s.Dex.State.FirstFrontRepaid = true;
      s.Regs.Unlock(OpeningScript.Jo, 0);
      s.Regs.Get(OpeningScript.Jo).Trust = 40;
      s.JumpTo(1, 23 * 60 + 59);
      Assert.That(s.Opening.Fired(Beat.StageGate), Is.False, "Day 1");
      s.JumpTo(2, 8 * 60);
      s.Play(30);
      Assert.That(s.Beats.Count(b => b == (int)Beat.StageGate), Is.EqualTo(1));
    }

    [Test]
    public void GateNeedsTrustFortyFromAnUnlockedRegularWhoHasNotLeft()
    {
      var s = new OpeningScript();
      s.Dex.State.FrontGiven = true;
      s.Dex.State.FirstFrontRepaid = true;
      s.Clock.SkipToAbsolute(GameClock.AbsoluteSeconds(3, 12 * 60));
      s.Regs.Unlock(OpeningScript.Jo, 0);
      s.Regs.Get(OpeningScript.Jo).Trust = 40;
      s.Regs.Get(OpeningScript.Jo).Left = true;
      Assert.That(s.Gate.IsOpen(s.Dex.State, s.Regs, s.Clock), Is.False, "a regular who left");
      s.Regs.Get(OpeningScript.Jo).Left = false;
      Assert.That(s.Gate.IsOpen(s.Dex.State, s.Regs, s.Clock), Is.True);
    }

    // ---- save / load mid-opening ---------------------------------------------------------------------

    [Test]
    public void SaveBetweenOpeningTexts_RemainingTextsArriveOnceInOrder()
    {
      var g = new SavedOpeningRig();
      g.Opening.Start(g.Clock, g.Events);
      g.Play(4);                                                   // two Vince texts out
      g.SaveAndLoad();
      g.Play(12);
      Assert.That(g.Texts().ToArray(), Is.EqualTo(new[] { "vince.open.01", "vince.open.02", "dex.open.01", "dex.open.02", "tess.open.01" }));
      Assert.That(g.Log.Count(e => e.Text == "hint.open.compass"), Is.EqualTo(1));
      Assert.That(g.Beats.ToArray(), Is.EqualTo(new[] { 0, 1 }));
    }

    [Test]
    public void SaveAfterTheFirstChase_BeatsPendingTextsAndTimersSurvive()
    {
      var g = new SavedOpeningRig();
      g.Opening.Start(g.Clock, g.Events);
      g.Play(12);
      g.Opening.TalkToDex(g.Events);
      Assert.That(g.Opening.FinishIntro(2, g.Dex, g.Bag, g.Clock, g.Events), Is.EqualTo(DexResult.Ok));
      g.Play(6);
      Assert.That(g.Opening.SellToSteve(g.Bag, g.Wallet, g.Econ, null, "motel", g.Clock, g.Events), Is.GreaterThan(0));
      g.Opening.OnStars(1, g.Clock, g.Events);
      g.Play(10);
      g.Opening.OnStars(0, g.Clock, g.Events);
      g.Drain();
      OpeningState before = g.Opening.State;
      var pendingBefore = before.Pending.Select(p => (p.From, p.TextId, p.ArgName, p.ArgNum, p.NotBeforeSec)).ToArray();
      Assert.That(pendingBefore.Length, Is.GreaterThanOrEqualTo(2));
      double tBefore = g.T;
      int packs = g.Bag.PackCount;
      long owed = g.Dex.State.Owed;

      g.SaveAndLoad();
      OpeningState after = g.Opening.State;
      Assert.That(after.Started, Is.True);
      Assert.That(after.StartSec, Is.EqualTo(before.StartSec));
      Assert.That(after.IntroChoice, Is.EqualTo(2));
      Assert.That(after.Approaches, Is.EqualTo(before.Approaches));
      Assert.That((after.LostStarsSent, after.StarsUp, after.CompassHintSent, after.OpeningTextsSent),
        Is.EqualTo((before.LostStarsSent, before.StarsUp, before.CompassHintSent, before.OpeningTextsSent)));
      Assert.That(after.LastStoryTextSec, Is.EqualTo(before.LastStoryTextSec).Within(1e-6));
      Assert.That(after.Pending.Select(p => (p.From, p.TextId, p.ArgName, p.ArgNum, p.NotBeforeSec)).ToArray(), Is.EqualTo(pendingBefore));
      Assert.That(g.T, Is.EqualTo(tBefore).Within(1e-6));
      Assert.That((g.Bag.PackCount, g.Dex.State.Owed), Is.EqualTo((packs, owed)));
      foreach (Beat b in new[] { Beat.Wake, Beat.OpeningTexts, Beat.MeetDex, Beat.DexFront, Beat.FirstBuyer, Beat.FirstSale, Beat.FirstChase })
        Assert.That(g.Opening.Fired(b), Is.True, b.ToString());

      // Carry on: nothing refires, the front is not given twice, every queued text lands exactly once.
      int logFrom = g.Log.Count;
      Assert.That(g.Opening.TalkToDex(g.Events), Is.Null);
      Assert.That(g.Opening.FinishIntro(1, g.Dex, g.Bag, g.Clock, g.Events), Is.EqualTo(DexResult.NotYet));
      g.Opening.OnStars(0, g.Clock, g.Events);
      g.Play(600);
      var later = g.Log.Skip(logFrom).ToList();
      var refired = later.Where(e => e.Kind == SimEventKind.BeatFired).Select(e => e.Value).ToList();
      foreach (Beat b in new[] { Beat.Wake, Beat.OpeningTexts, Beat.MeetDex, Beat.DexFront, Beat.FirstBuyer, Beat.FirstSale, Beat.FirstChase })
        Assert.That(refired, Has.No.Member((int)b), b.ToString());
      foreach (var p in pendingBefore)
        Assert.That(later.Count(e => e.Kind == SimEventKind.Text && e.Text == p.TextId), Is.EqualTo(1), p.TextId);
      Assert.That(later.Count(e => e.Text == "dex.lostStars"), Is.Zero);
      Assert.That(g.Bag.PackCount, Is.EqualTo(packs));
    }

    [Test]
    [Ignore("F1: walking away from (or loading a save during) Dex's intro talk softlocks the opening: TalkToDex returns null forever")]
    public void IntroTalkAbandonedOrSavedMidTalk_DexOffersItAgain()
    {
      var g = new SavedOpeningRig();
      g.Opening.Start(g.Clock, g.Events);
      g.Play(12);
      Assert.That(g.Opening.TalkToDex(g.Events), Is.SameAs(Conversation.Intro));
      g.Play(3);                                                   // player walks off mid-talk (no camera lock)
      Assert.That(g.Opening.TalkToDex(g.Events), Is.SameAs(Conversation.Intro), "walked away: talk again");
      g.SaveAndLoad();
      Assert.That(g.Opening.TalkToDex(g.Events), Is.SameAs(Conversation.Intro), "after load: talk again");
      Assert.That(g.Opening.FinishIntro(1, g.Dex, g.Bag, g.Clock, g.Events), Is.EqualTo(DexResult.Ok));
      g.Drain();
      Assert.That(g.Beats.Count(b => b == (int)Beat.MeetDex), Is.EqualTo(1));
    }

    [Test]
    public void SaveAfterTheGate_FinishGateStillWorksAndNothingRefires()
    {
      var g = new SavedOpeningRig();
      g.Opening.Start(g.Clock, g.Events);
      g.Play(12);
      g.Opening.TalkToDex(g.Events);
      g.Opening.FinishIntro(1, g.Dex, g.Bag, g.Clock, g.Events);
      g.Dex.State.Owed = 0;
      g.Dex.State.OpeningOwed = 0;
      g.Dex.State.FirstFrontRepaid = true;
      g.Regs.Unlock(OpeningScript.Jo, 0);
      g.Regs.Get(OpeningScript.Jo).Trust = 45;
      Assert.That(g.Clock.SkipToAbsolute(GameClock.AbsoluteSeconds(2, 18 * 60)), Is.True);
      g.Tick();
      Assert.That(g.Opening.Fired(Beat.StageGate), Is.True);
      g.SaveAndLoad();
      Assert.That(g.Opening.AutosaveDue, Is.False, "AutosaveDue is transient (advisory A3)");
      int from = g.Log.Count;
      g.Play(30);
      g.Opening.FinishGate(2, g.Events);
      g.Drain();
      Assert.That(g.Log.Skip(from).Count(e => e.Kind == SimEventKind.BeatFired), Is.Zero);
      Assert.That(g.Opening.State.GateChoice, Is.EqualTo(2));
      Assert.That(g.Log.Count(e => e.Text == "note.stage.complete"), Is.EqualTo(1));
    }

    // ---- repeated triggers ---------------------------------------------------------------------------

    [Test]
    public void EveryHookAgainAfterTheStage_NothingFiresTwice([Values(1UL, 9UL)] ulong seed)
    {
      var s = new OpeningScript(seed);
      s.RunStage();
      Assert.That(s.Opening.Fired(Beat.StageGate), Is.True);
      s.Opening.AutosaveDue = false;
      int from = s.Log.Count;
      long dirty = s.Wallet.Dirty;
      int packs = s.Bag.PackCount;
      long startSec = s.Opening.State.StartSec;
      int gateChoice = s.Opening.State.GateChoice;

      for (int round = 0; round < 2; round++)
      {
        s.Opening.Start(s.Clock, s.Events);
        Assert.That(s.Opening.TalkToDex(s.Events), Is.Null);
        Assert.That(s.Opening.FinishIntro(1, s.Dex, s.Bag, s.Clock, s.Events), Is.EqualTo(DexResult.NotYet));
        Assert.That(s.Opening.SellToSteve(s.Bag, s.Wallet, s.Econ, null, "motel", s.Clock, s.Events), Is.Zero);
        s.Opening.OnSale(s.Clock, s.Events);
        s.Opening.OnApproach(s.Clock, s.Events);
        s.Opening.OnCopNoticed(true, s.Clock, s.Events);
        s.Opening.OnRiskyBuyer(false, s.Events);
        s.Opening.OnRegularUnlocked(OpeningScript.Jo, s.Clock, s.Events);
        s.Opening.OnStars(2, s.Clock, s.Events);
        s.Opening.OnStars(0, s.Clock, s.Events);
        Assert.That(s.Opening.OnDexPaid(new DexPayResult(DexResult.Ok, 1, 0, true), s.Regs, s.Clock, s.Events), Is.Null);
        s.Opening.OnBagBought(OpeningScript.BP, s.Events);
        s.Opening.OnOrdersOpen(3, s.Events);
        s.Opening.OnPistolBought(s.Clock, s.Events);
        Assert.That(s.Gate.Check(s.Opening, s.Dex.State, s.Regs, s.Clock, s.Events), Is.Null);
        s.Opening.FinishGate(gateChoice == 1 ? 2 : 1, s.Events);
        s.Play(300);
      }
      s.Drain();
      var later = s.Log.Skip(from).ToList();
      Assert.That(later.Where(e => e.Kind == SimEventKind.BeatFired), Is.Empty);
      Assert.That(later.Where(e => e.Kind == SimEventKind.Text && OpeningTextIds.Contains(e.Text)).Select(e => e.Text), Is.Empty);
      Assert.That(later.Any(e => e.Text == "note.stage.complete" || e.Text == "note.pistol.bought"), Is.False);
      Assert.That(s.Opening.AutosaveDue, Is.False, "no autosave from a repeated trigger");
      Assert.That((s.Opening.State.StartSec, s.Opening.State.GateChoice), Is.EqualTo((startSec, gateChoice)));
      Assert.That(s.Opening.State.Pending, Is.Empty);
      Assert.That(s.Bag.PackCount, Is.EqualTo(packs));
      Assert.That(s.Wallet.Dirty, Is.GreaterThanOrEqualTo(dirty), "no hook spent money");
    }

    [Test]
    public void SecondChaseAndSecondPistol_NoRepeatTextsOrAutosave()
    {
      var s = new OpeningScript();
      ToFront(s);
      for (int i = 0; i < 3; i++)
      {
        s.Opening.OnStars(1, s.Clock, s.Events);
        s.Opening.OnStars(3, s.Clock, s.Events);
        s.Play(5);
        s.Opening.OnStars(0, s.Clock, s.Events);
        s.Play(5);
      }
      s.Opening.OnPistolBought(s.Clock, s.Events);
      s.Opening.AutosaveDue = false;
      s.Opening.OnPistolBought(s.Clock, s.Events);
      s.Play(800);
      Assert.That(s.Opening.AutosaveDue, Is.False);
      var texts = s.Texts().ToList();
      foreach (string id in new[] { "dex.firstStar", "dex.lostStars", "pike.known.01", "tess.known.01", "dex.pistol" })
        Assert.That(texts.Count(t => t == id), Is.EqualTo(1), id);
    }

    [Test]
    public void ManyTicksAtOneInstant_SendEachTextOnce()
    {
      var s = new OpeningScript();
      s.Opening.Start(s.Clock, s.Events);
      s.Clock.Skip((long)(30 * s.Opening.Rules.GameSecPerRealSec));
      for (int i = 0; i < 50; i++) s.Tick();
      Assert.That(s.Texts().Count(), Is.EqualTo(5));
      Assert.That(s.Log.Count(e => e.Text == "hint.open.compass"), Is.EqualTo(1));
    }

    // ---- text ids the opening relies on ---------------------------------------------------------------

    static JsonNode En()
    {
      string path = Path.Combine(Snow.Sim.Tests.Core.TuningTests.DataDir(), "strings", "en.json");
      Assert.That(JsonReader.TryParse(File.ReadAllText(path), out JsonNode en, out string err), Is.True, err);
      return en;
    }

    [Test]
    public void EveryOpeningIdHasText()
    {
      JsonNode en = En();
      var ids = new List<string>(OpeningTextIds)
      {
        "hint.open.compass", "hint.firstSale", "steve.approach.01", "steve.accept.01", "hint.productInHand",
        "hint.copEye", "hint.robber", "hint.caller", "hint.sleep", "hint.orders", "hint.hide", "hint.known",
        "hint.pack", "hint.orderWindow", "hint.pistol", "note.regular.new", "note.contacts.added",
        "note.pistol.bought", "note.stage.complete", "prop.funeralCard.01", "vince.diner.look",
        "job.meetDex.title", "job.meetDex.sub", "job.sellPayDex.title", "job.sellPayDex.sub",
      };
      foreach (Conversation c in new[] { Conversation.Intro, Conversation.Payback, Conversation.Gate })
      {
        ids.AddRange(c.Lines);
        if (c.HasChoice) ids.AddRange(new[] { c.ChoiceA, c.ChoiceB, c.ReplyA, c.ReplyB });
      }
      var missing = ids.Where(id => !en.Has(id) || string.IsNullOrWhiteSpace(en[id].AsString())).ToArray();
      Assert.That(missing, Is.Empty);
    }

    [Test]
    [Ignore("T1: walt.wrong uses {mix}/{min}, but Regulars sends the .wrong text with no args (and for short/wrong product too)")]
    public void RegularRefusalTextsNeedNoArgs()
    {
      JsonNode en = En();
      foreach (string p in new[] { "jo", "brenda", "walt" })
        Assert.That(en[p + ".wrong"].AsString(), Does.Not.Contain("{"), p + ".wrong");
    }
  }

  static class OpeningScriptExt
  {
    public static IEnumerable<string> Texts(this OpeningScript s) =>
      s.Log.Where(e => e.Kind == SimEventKind.Text).Select(e => e.Text);
  }
}
